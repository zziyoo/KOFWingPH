"""Compile explicitly bound, literal CNS effects into a presentation-only sidecar."""
from __future__ import annotations

import argparse
import hashlib
import json
import math
import re
from pathlib import Path
from zipfile import ZipFile


def require(ok, reason):
    if not ok:
        raise ValueError(reason)


def integer(text):
    require(re.fullmatch(r"[+-]?[0-9]+", text), "expected an integer literal")
    value = int(text)
    require(-(2**31) <= value < 2**31, "integer out of range")
    return value


def parameters(fields, hit):
    result = dict(time=0, add=[0]*3, mul=[255 if hit else 256]*3,
                  sinadd=[0]*4, color=256, invertall=False)
    seen = {}
    for line, key, value in fields:
        if hit:
            if not key.startswith("palfx."):
                require(not key.startswith("palfx"), f"line {line}: malformed palfx prefix")
                continue
            key = key[6:]
        elif key == "type" or key.startswith("trigger"):
            continue
        require(key in result and key not in seen, f"line {line}: unknown or repeated PalFX parameter")
        seen[key] = line
        if key == "color":
            require(re.fullmatch(r"[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)", value),
                    f"line {line}: expected a decimal literal")
            number = float(value)
            require(math.isfinite(number) and abs(number) <= 3.4028234663852886e38, "color out of range")
            result[key] = number
        elif key == "time":
            result[key] = integer(value)
        elif key == "invertall":
            result[key] = integer(value) != 0
        else:
            values = [integer(x.strip()) for x in value.split(",")]
            if key == "sinadd":
                if len(values) == 3:
                    values.append(0)
                require(-(2**31) not in values, "sinadd may not overflow on negation")
            require(len(values) == len(result[key]), f"line {line}: invalid {key} length")
            result[key] = values
    if abs(result["sinadd"][3]) > 1:
        for bias, wave in zip(result["add"], result["sinadd"]):
            require(-(2**31) <= bias - abs(wave) and bias + abs(wave) < 2**31,
                    "effective additive color may overflow int32")
    return result, seen


def controllers(source, state):
    # Read only ASCII syntax. Preserve native line numbers even in legacy code pages.
    blocks = []
    found = active = False
    block = None
    for line, raw in enumerate(source.removeprefix(b"\xef\xbb\xbf").split(b"\n"), 1):
        text = raw.split(b";", 1)[0].strip().decode("latin-1").lower()
        if not text:
            continue
        if text.startswith("["):
            block = None
            if text.startswith("[statedef"):
                match = re.fullmatch(r"\[statedef\s+([+-]?[0-9]+)\s*\]", text)
                active = bool(match and int(match[1]) == state)
                if active:
                    require(not found, "duplicate statedef")
                    found = True
            elif active and re.fullmatch(r"\[state\s+.*\]", text):
                # The controller label including its number can be empty or misleading.
                block = []
                blocks.append(block)
            elif active:
                raise ValueError(f"line {line}: unsupported section")
        elif block is not None:
            key, sep, value = text.partition("=")
            require(sep, f"line {line}: malformed controller")
            block.append((line, key.strip(), value.strip()))
    require(found, "missing statedef")
    for fields in blocks:
        types = [(line, value) for line, key, value in fields if key == "type"]
        require(len(types) == 1, "missing or ambiguous controller type")
        yield types[0][0], types[0][1], fields


def compile_rule(source, spec):
    fighter, move, event, state = (spec[k] for k in ("fighter", "move", "event", "state"))
    require(all(isinstance(x, str) and x.strip() == x and x for x in (fighter, move)), "invalid IDs")
    require(type(state) is int and 0 <= state < 2**31, "expected a non-global state")
    require(event in ("MoveStarted", "Hit", "ProjectileHit"), "unsupported event")
    hit = event != "MoveStarted"
    kinds = {"hitdef", "projectile", "modifyhitdef", "modifyprojectile"} if hit else {"palfx"}
    candidates = [b for b in controllers(source, state) if b[1] in kinds]
    require(len(candidates) == 1, "missing or ambiguous controller")
    line, kind, fields = candidates[0]
    if hit:
        require(kind == "hitdef" or (kind == "projectile" and event == "ProjectileHit"),
                "not a supported hit source")
        require(not any(k == "redirectid" for _, k, _ in fields), "unsupported redirect")
    else:
        guards = [(k, v) for _, k, v in fields if k.startswith("trigger")]
        require(len(guards) == 1 and guards[0][0] == "trigger1" and
                re.fullmatch(r"time\s*=\s*0|!\s*time", guards[0][1]),
                "only entry-time PalFX is bound to MoveStarted")
    values, lines = parameters(fields, hit)
    digest = hashlib.sha256(source).hexdigest()
    require(spec.get("sha256", digest) == digest, "source SHA-256 mismatch")
    key = dict(fighter=fighter, move=move, event=event)
    proof = dict(**key, sha256=digest, state=state, controller=kind, typeLine=line, fields=lines)
    if "invertall" in lines:
        proof["invertallLiteral"] = next(integer(v) for i, _, v in fields if i == lines["invertall"])
    if hit and values["time"] <= 0:
        # Unlike a PalFX controller this cannot replace or cancel an existing effect.
        return None, dict(**proof, ignored=values)
    return dict(**key, **values), proof


def unique_fields(pairs):
    fields = dict(pairs)
    require(len(fields) == len(pairs), "duplicate manifest field")
    return fields


def compile_batch(manifest):
    specs = json.loads(manifest.read_text(encoding="utf-8-sig"), object_pairs_hook=unique_fields)
    require(isinstance(specs, list) and specs, "expected a nonempty list")
    rules, evidence, keys = [], [], set()
    cache = {}
    for i, spec in enumerate(specs, 1):
        try:
            required = {"fighter", "move", "event", "state", "file"}
            require(isinstance(spec, dict) and required <= spec.keys() <= required | {"member", "sha256"},
                    "invalid binding fields")
            path, member = manifest.parent / spec["file"], spec.get("member")
            if (path, member) not in cache:
                if member is None:
                    data = path.read_bytes()
                else:
                    with ZipFile(path) as archive:
                        require(archive.namelist().count(member) == 1, "missing or ambiguous member")
                        data = archive.read(member)
                cache[path, member] = data
            rule, proof = compile_rule(cache[path, member], spec)
            key = (spec["fighter"], spec["move"], spec["event"])
            require(key not in keys, "duplicate event binding")
            keys.add(key)
            evidence.append(proof)
            if rule is not None:
                rules.append(rule)
        except (ValueError, OSError, TypeError) as exc:
            raise ValueError(f"binding {i}: {exc}") from exc
    return {"version": 1, "rules": rules}, evidence


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("manifest", type=Path)
    parser.add_argument("output", type=Path, help="new directory for runtime and evidence files")
    args = parser.parse_args()
    config, proofs = compile_batch(args.manifest)
    args.output.mkdir(parents=True, exist_ok=False)
    for name, value in (("imported.json", config), ("evidence.json", proofs)):
        (args.output / name).write_text(json.dumps(value, indent=2) + "\n", encoding="utf-8")
