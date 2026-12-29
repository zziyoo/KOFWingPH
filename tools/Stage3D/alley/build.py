"""Rebuild Hidden Alley from locked local inputs. Network access requires --fetch."""

import argparse
import json
import struct
from hashlib import sha256
from pathlib import Path
from urllib.request import Request, urlopen

HERE = Path(__file__).resolve().parent
LOCK = HERE / "manifest.json"
ROOT = HERE.parents[2]


def digest(data):
    return sha256(data).hexdigest()


def inputs(cache, manifest, fetch):
    expected = {}
    for asset in manifest["inputs"]:
        for name, entry in asset["files"].items():
            key = asset["id"] + "/" + name
            path = cache / key
            url = entry["url"]
            if not path.resolve().is_relative_to(cache) or not url.startswith(
                "https://dl.polyhaven.org/file/ph-assets/"
            ):
                raise ValueError(f"Invalid asset path or URL for {key}")
            if not path.is_file() and fetch:
                print("Downloading", key)
                request = Request(url, headers={"User-Agent": "NewKOF Stage3D local asset editing"})
                with urlopen(request, timeout=90) as response:
                    data = response.read()
                if digest(data) != entry["sha256"]:
                    raise ValueError(f"{key} download failed SHA-256 verification")
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(data)
            if not path.is_file():
                raise FileNotFoundError(f"{path} missing. Use --fetch to populate the cache")
            if digest(path.read_bytes()) != entry["sha256"]:
                raise ValueError(f"{path} failed SHA-256 verification")
            expected[key] = entry["sha256"]
    return expected


def inventory(data, output_path):
    if data[:4] != b"glTF" or len(data) != struct.unpack_from("<I", data, 8)[0]:
        raise ValueError("Broken GLB header")
    start = 20 + struct.unpack_from("<I", data, 12)[0]
    doc = json.loads(data[20:start])
    payload = memoryview(data)[start + 8 :]

    def view(index):
        item = doc["bufferViews"][index]
        offset = item["byteOffset"]
        return payload[offset : offset + item["byteLength"]]

    surfaces = {}
    for p in doc["meshes"][0]["primitives"]:
        mat = doc["materials"][p["material"]]
        h = sha256()
        for field in ("POSITION", "NORMAL", "COLOR_0", "TEXCOORD_0", "indices"):
            if field == "indices":
                index = p["indices"]
            elif field in p["attributes"]:
                index = p["attributes"][field]
            else:
                continue
            h.update(view(doc["accessors"][index]["bufferView"]))
        result = {
            "triangles": doc["accessors"][p["indices"]]["count"] // 3,
            "geometrySHA256": h.hexdigest(),
        }
        tex = mat["pbrMetallicRoughness"].get("baseColorTexture")
        if tex is not None:
            image = doc["images"][doc["textures"][tex["index"]]["source"]]
            result["imageSHA256"] = digest(view(image["bufferView"]))
        surfaces[mat["name"]] = result
    return {
        "path": output_path,
        "sha256": digest(data),
        "bytes": len(data),
        "surfaces": len(surfaces),
        "triangles": sum(s["triangles"] for s in surfaces.values()),
        "batches": surfaces,
    }


def compile_scene(cache, expected):
    from alley import assemble
    from geometry import GLB, Geometry
    from lighting import bake

    g = Geometry(cache)
    assemble(g)
    glb = GLB()
    for key, p, n, uv, faces, rgb in bake(list(g.merged()), g):
        glb.primitive(Path(key or "trim").stem, p, n, uv, faces, rgb, g.textures.get(key))
    if expected != g.used:
        raise ValueError("Asset manifest and consumed files differ")
    temporary = cache / "baked.glb"
    glb.save(temporary)
    mask = cache / "road_mask.png"
    g.road_mask.save(mask)
    return temporary.read_bytes(), mask.read_bytes()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cache", type=Path, help="External directory containing the original CC0 files")
    parser.add_argument("--fetch", action="store_true", help="Download missing originals into --cache")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--verify", action="store_true", help="Check the packaged GLB with the standard library")
    mode.add_argument("--update", action="store_true", help="Replace the packaged GLB and update output hashes")
    args = parser.parse_args()
    manifest = json.loads(LOCK.read_text(encoding="utf-8"))
    output = manifest["output"]
    path = ROOT / output["path"]
    mask_path = path.with_name("road_mask.png")
    if args.verify:
        if args.fetch:
            parser.error("--verify is offline")
        data = path.read_bytes()
        mask = mask_path.read_bytes()
    else:
        if not args.cache or args.cache.resolve().is_relative_to(ROOT):
            parser.error("--cache must point outside the repository")
        cache = args.cache.resolve()
        cache.mkdir(parents=True, exist_ok=True)
        data, mask = compile_scene(cache, inputs(cache, manifest, args.fetch))
    result = inventory(data, output["path"])
    result["wetSurface"] = {
        "path": mask_path.relative_to(ROOT).as_posix(),
        "sha256": digest(mask),
        "bytes": len(mask),
    }
    if args.update:
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)
        mask_path.write_bytes(mask)
        manifest["output"] = result
        LOCK.write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    elif result != output:
        raise ValueError(f"Output differs from manifest ({result['sha256']}). Inspect the GLB before --update")
    print(result["sha256"], result["bytes"], "bytes", result["triangles"], "triangles")


if __name__ == "__main__":
    main()
