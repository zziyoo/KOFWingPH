"""Preflight self-contained glTF 2.0 stage models without modifying the binary."""
import json
import struct


def inspect_glb(path):
    with path.open("rb") as stream:
        header = stream.read(20)
        if len(header) != 20:
            raise ValueError("Truncated GLB")
        magic, version, length, size, tag = struct.unpack("<4sIII4s", header)
        if (magic, version, tag) != (b"glTF", 2, b"JSON") or length != path.stat().st_size:
            raise ValueError("Expected GLB v2 with JSON first and exact file length")
        if not 0 < size <= min(length - 20, 32 << 20) or size % 4:
            raise ValueError("Invalid GLB JSON chunk")
        doc = json.loads(stream.read(size))
        binary = stream.read(8)
        if len(binary) != 8:
            raise ValueError("Missing BIN chunk")
        payload, kind = struct.unpack("<I4s", binary)
        if kind != b"BIN\x00" or payload % 4 or payload != length - size - 28:
            raise ValueError("Invalid BIN chunk")
    if doc.get("asset", {}).get("version") != "2.0":
        raise ValueError("Expected glTF asset version 2.0")
    buffers = doc.get("buffers", [])
    images = doc.get("images", [])
    if (len(buffers) != 1 or not max(0, payload - 4) < buffers[0]["byteLength"] <= payload or
            any("uri" in r for r in buffers + images)):
        raise ValueError("Requires one embedded buffer and embedded textures only")
    if any(i.get("mimeType") not in ("image/jpeg", "image/png") or "bufferView" not in i for i in images):
        raise ValueError("Convert embedded textures to PNG/JPEG first")
    if not doc.get("meshes") or len(doc.get("scenes", [])) != 1 or doc.get("scene", 0) != 0:
        raise ValueError("Requires a single visible GLB scene. Review secondary foreground scenes separately")
    if doc.get("cameras") or doc.get("skins") or doc.get("extensions", {}).get("KHR_lights_punctual"):
        raise ValueError("Separate imported cameras, skins and lights from static stage geometry")
    for n in doc.get("nodes", []):
        extra = n.get("extras")
        if not isinstance(extra, dict):
            continue
        if int(extra.get("layerNumber", 0)) != 0:
            raise ValueError("Nonzero mesh layerNumber requires separate scene compositing")
        if any(extra.get(field) not in (None, False, "0", "false", "none", 0)
               for field in ("trans", "disableZTest", "disableZWrite", "meshOutline")):
            raise ValueError("IKEMEN-specific blend, depth or outline settings require manual review")
    clips, channels = [], set()
    if len(doc.get("animations", [])) > 256:
        raise ValueError("Too many clips for the H2 stage descriptor")
    for clip in doc.get("animations", []):
        extras = clip.get("extras") if isinstance(clip.get("extras"), dict) else {}
        if str(extras.get("enabled", True)).lower() in ("0", "false") or int(extras.get("loopCount", -1)) >= 0:
            raise ValueError("Finite/disabled animation requires its own playback rule")
        if clip.get("name") == "RESET" or not clip.get("channels"):
            raise ValueError("Reserved or empty animation")
        paths = []
        for channel in clip["channels"]:
            target = channel["target"]
            if target["path"] not in ("translation", "rotation", "scale"):
                raise ValueError("Only local node transform curves are supported")
            key = target["node"], target["path"]
            if not 0 <= key[0] < len(doc.get("nodes", [])) or not 0 <= channel["sampler"] < len(clip["samplers"]):
                raise ValueError("Invalid node or animation sampler")
            if key in channels:
                raise ValueError(f"Concurrent tracks overlap at {key}")
            channels.add(key)
            paths.append(target["path"])
        clips.append(dict(paths=paths, modes=sorted({s.get("interpolation", "LINEAR") for s in clip["samplers"]})))
    primitives = [p for mesh in doc["meshes"] for p in mesh["primitives"]]
    materials = doc.get("materials", [])
    if not primitives or any(p.get("mode", 4) != 4 for p in primitives):
        raise ValueError("Expected triangle surfaces")
    return dict(nodes=len(doc.get("nodes", [])), meshes=len(doc["meshes"]), embeddedImages=len(images),
                triangles=sum(doc["accessors"][p.get("indices", p["attributes"]["POSITION"])]["count"] // 3
                              for p in primitives),
                vertexColors=any("COLOR_0" in p["attributes"] for p in primitives),
                materials=[dict(unlit="KHR_materials_unlit" in mat.get("extensions", {}),
                                alpha=mat.get("alphaMode", "OPAQUE"), doubleSided=mat.get("doubleSided", False))
                           for mat in materials],
                clips=clips, extensions=doc.get("extensionsUsed", []))
