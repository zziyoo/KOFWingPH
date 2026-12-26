"""Small, offline GLB compiler for the fixed Poly Haven source set.

Input primitives use the Blender glTF exporter's non-interleaved float/uint
accessors. Placement uses the assets' module pivots, not catalog transforms.
"""

import hashlib
import json
import struct
from collections import defaultdict
from io import BytesIO

import fast_simplification
import numpy as np
from PIL import Image


def sha(data):
    return hashlib.sha256(data).hexdigest()


def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-8)


def srgb_to_linear(rgb):
    return np.where(rgb > 0.04045, ((rgb + 0.055) / 1.055) ** 2.4, rgb / 12.92)


def decimate(p, n, uv, f, target):
    """Transfer normals and UVs along the original seam-separated edge collapses."""
    _, _, collapses = fast_simplification.simplify(p, f, target_count=target, return_collapses=True)
    verts, faces, mapping = fast_simplification.replay_simplification(p, f, collapses)
    weights = 1 / (0.0001 + np.linalg.norm(p - verts[mapping], axis=1))
    attrs = np.zeros((len(verts), 6))
    np.add.at(attrs, mapping, np.column_stack((n, uv, np.ones(len(uv)))) * weights[:, None])
    return verts, unit(attrs[:, :3]), attrs[:, 3:5] / attrs[:, 5:6], faces


class Geometry:
    def __init__(self, folder):
        self.folder = folder
        self.textures = {}
        self.used = {}
        self.models = {}
        self.modules = {}
        self.objects = defaultdict(list)

    def read(self, path):
        data = (self.folder / path).read_bytes()
        self.used[path] = sha(data)
        return data

    def model(self, name):
        if name not in self.models:
            self.models[name] = json.loads(self.read(f"{name}/{name}.gltf")), self.read(f"{name}/{name}.bin")
        return self.models[name]

    def module(self, name, part, target):
        key = (name, part, target)
        if key in self.modules:
            return self.modules[key]
        data, buf = self.model(name)

        def array(i):
            a = data["accessors"][i]
            v = data["bufferViews"][a["bufferView"]]
            assert not v.get("byteStride") and v["buffer"] == 0
            dtype = {5123: "<u2", 5125: "<u4", 5126: "<f4"}[a["componentType"]]
            fields = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[a["type"]]
            offset = a.get("byteOffset", 0) + v.get("byteOffset", 0)
            return np.frombuffer(buf, dtype, a["count"] * fields, offset).reshape(-1, fields)

        node = next(n for n in data["nodes"] if n["name"] == part)
        shapes = []
        for item in data["meshes"][node["mesh"]]["primitives"]:
            p, n, uv = (array(item["attributes"][k]) for k in ("POSITION", "NORMAL", "TEXCOORD_0"))
            f = array(item["indices"]).reshape(-1, 3).astype(np.int32)
            mat = data["materials"][item["material"]]
            tex = mat["pbrMetallicRoughness"]["baseColorTexture"]["index"]
            path = name + "/" + data["images"][data["textures"][tex]["source"]]["uri"]
            if target and len(f) > target:
                p, n, uv, f = decimate(p.copy(), n, uv, f, target)
            shapes.append((p, n, uv, f, path, mat["name"]))
        self.modules[key] = shapes
        return shapes

    def surface(self, path):
        if path not in self.textures:
            size = 1024 if "brick" in path or "plaster" in path or "graffiti" in path else 512
            img = Image.open(BytesIO(self.read(path))).convert("RGB")
            img = img.resize((size, size), Image.Resampling.LANCZOS)
            self.textures[path] = img
        return path

    def add(self, p, n, uv, f, texture=None, tint=1, emission=None):
        p = np.asarray(p, float)
        color = np.broadcast_to(np.array(tint if emission is None else emission), p.shape)
        self.objects[texture].append(
            (
                p,
                np.broadcast_to(n, p.shape),
                np.broadcast_to(uv, (len(p), 2)),
                np.asarray(f).reshape(-1, 3),
                color,
                emission is not None,
            )
        )

    def place(self, asset, part, pos, yaw=0, scale=1, tint=1, glass=(37, 60, 79), target=None):
        c, s = np.cos(yaw), np.sin(yaw)
        rot = np.array([[c, 0, -s], [0, 1, 0], [s, 0, c]])
        for p, n, uv, f, path, mat in self.module(asset, part, target):
            xyz = (p * scale) @ rot + pos
            normal = unit((n / scale) @ rot)
            if mat.endswith(("_glass", "_bulb")):
                if "lamp" in mat:
                    rgb = (255, 234, 175)
                else:
                    # Gradient in the glazing from dark sill to reflected sky.
                    height = (p[:, 1] - p[:, 1].min()) / (np.ptp(p[:, 1]) + 1e-5)
                    rgb = np.array(glass) * (0.52 + height[:, None] * 0.48)
                self.add(xyz, normal, uv, f, emission=rgb)
            else:
                self.add(xyz, normal, uv, f, self.surface(path), tint)

    def merged(self):
        for key, group in self.objects.items():
            p, n, uv, f, rgb, emissive = zip(*group)
            offsets = np.cumsum([0] + [len(x) for x in p[:-1]])
            faces = np.concatenate([indices + start for indices, start in zip(f, offsets)])
            mask = np.repeat(emissive, list(map(len, p)))
            yield key, np.vstack(p), np.vstack(n), np.vstack(uv), faces, np.vstack(rgb), mask


class GLB:
    def __init__(self):
        self.buf = bytearray()
        self.doc = {
            "asset": {"version": "2.0", "generator": "NewKOF | Hidden Alley"},
            "extensionsUsed": ["KHR_materials_unlit"],
            "scene": 0,
            "scenes": [{"nodes": [0]}],
            "nodes": [{"mesh": 0, "name": "HiddenAlley"}],
            "meshes": [{"primitives": []}],
            "materials": [],
            "images": [],
            "textures": [],
            "accessors": [],
            "bufferViews": [],
        }

    def append(self, key, obj):
        self.doc[key].append(obj)
        return len(self.doc[key]) - 1

    def view(self, data):
        offset = len(self.buf)
        self.buf.extend(data)
        self.buf.extend(bytes(-len(self.buf) % 4))
        return self.append("bufferViews", {"buffer": 0, "byteOffset": offset, "byteLength": len(data)})

    def accessor(self, a, kind=5126, bounds=False):
        a = np.asarray(a, {5123: "<u2", 5125: "<u4", 5126: "<f4"}[kind])
        acc = {
            "bufferView": self.view(a.tobytes()),
            "componentType": kind,
            "count": len(a),
            "type": "SCALAR" if a.ndim == 1 else f"VEC{a.shape[1]}",
        }
        if bounds:
            acc.update(min=a.min(0).tolist(), max=a.max(0).tolist())
        return self.append("accessors", acc)

    def primitive(self, name, p, n, uv, faces, rgb, texture):
        attrs = {
            "POSITION": self.accessor(p, bounds=True),
            "NORMAL": self.accessor(n),
            "COLOR_0": self.accessor(srgb_to_linear(np.clip(rgb / 255, 0, 1))),
        }
        pbr = {"metallicFactor": 0, "roughnessFactor": 1}
        mat = {
            "name": name,
            "extensions": {"KHR_materials_unlit": {}},
            "pbrMetallicRoughness": pbr,
            "doubleSided": True,
        }
        if texture is not None:
            binary = BytesIO()
            if texture.mode == "RGBA":
                texture.save(binary, format="PNG")
                mat["alphaMode"] = "BLEND"
                mime = "image/png"
            else:
                texture.save(binary, format="JPEG", quality=90, subsampling=0)
                mime = "image/jpeg"
            image = self.append(
                "images", {"name": name, "mimeType": mime, "bufferView": self.view(binary.getvalue())}
            )
            pbr["baseColorTexture"] = {"index": self.append("textures", {"source": image})}
            attrs["TEXCOORD_0"] = self.accessor(uv)
        self.doc["meshes"][0]["primitives"].append(
            {
                "attributes": attrs,
                "indices": self.accessor(faces.ravel(), 5123 if len(p) < 65535 else 5125),
                "material": self.append("materials", mat),
            }
        )

    def save(self, path):
        self.doc["buffers"] = [{"byteLength": len(self.buf)}]
        raw = json.dumps(self.doc, separators=(",", ":")).encode()
        raw += b" " * (-len(raw) % 4)
        header = struct.pack("<4sIII4s", b"glTF", 2, 28 + len(raw) + len(self.buf), len(raw), b"JSON")
        path.write_bytes(header + raw + struct.pack("<I4s", len(self.buf), b"BIN\0") + self.buf)
