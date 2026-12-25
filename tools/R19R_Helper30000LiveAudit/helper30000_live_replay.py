#!/usr/bin/env python3
"""Run the R19R helper 30000 live replay suite and build desensitized evidence.

Prerequisites (supplied through CLI paths / environment, never committed):
  * A disposable runtime copy of pinned Ikemen-GO 5dac5caf built with the
    observation-only probe (instrumentation.patch + r19q_probe.go).
  * The authorized character archive (unpacked read-only into the runtime).
  * The runtime needs the MSYS2 MINGW64 DLL directory on PATH for FFmpeg/SDL
    DLLs used by the Windows build.

This tool modifies only the disposable runtime copy: it unpacks the archive
character, installs original fixture characters, sets ButtonAssist=0 and
shortens only non-gameplay fight-screen display delays so scenarios finish in
a bounded number of frames. It never committed raw assets or raw command names.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time
import zipfile
from pathlib import Path

TOOL_DIR = Path(__file__).resolve().parent
sys.path.insert(0, str(TOOL_DIR))
import helper30000_trace_analysis as analysis  # noqa: E402

FIXTURE_NAMES = ("r19q_pause", "r19q_passive")
FIGHT_DEF_OVERRIDES = {
    "start.waittime": 3,
    "round.default.displaytime": 1,
    "round.single.displaytime": 1,
    "round.final.displaytime": 1,
    "fight.sndtime": 0,
    "callfight.time": 2,
    "ctrl.time": 3,
}


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(65536), b""):
            h.update(chunk)
    return h.hexdigest()


def unpack_character(archive: Path, runtime: Path) -> str:
    """Unpack authorized archive into runtime/chars/terry; return def basename."""
    chars_dir = runtime / "chars"
    target = chars_dir / "terry"
    if not chars_dir.is_dir():
        raise RuntimeError("runtime chars directory missing")
    with zipfile.ZipFile(archive) as z:
        names = [n for n in z.namelist() if not n.endswith("/")]
        defs = [n for n in names if n.lower().endswith(".def")]
        if len(defs) != 1:
            raise RuntimeError("expected exactly one .def member, found %d" % len(defs))
        def_member = defs[0]
        prefix = def_member.rsplit("/", 1)[0] + "/" if "/" in def_member else ""
        if target.exists():
            shutil.rmtree(target)
        target.mkdir(parents=True)
        for member in names:
            if prefix and not member.startswith(prefix):
                continue
            rel = member[len(prefix):]
            if not rel or rel.endswith("/"):
                continue
            dst = (target / rel)
            dst.parent.mkdir(parents=True, exist_ok=True)
            dst.write_bytes(z.read(member))
        def_name = def_member.rsplit("/", 1)[-1]
        if not (target / def_name).is_file():
            raise RuntimeError("def member was not extracted")
    return def_name


def prepare_fixtures(runtime: Path, fixtures_src: Path) -> None:
    chars = runtime / "chars"
    base = chars / "kfm"
    if not base.is_dir():
        raise RuntimeError("runtime chars/kfm assets missing")
    for name in FIXTURE_NAMES:
        dst = chars / name
        if dst.exists():
            shutil.rmtree(dst)
        shutil.copytree(base, dst)
        shutil.copy2(fixtures_src / "r19q_def.def", dst / "r19q_def.def")
        shutil.copy2(fixtures_src / "r19q_dummy.cmd", dst / "r19q_dummy.cmd")
        cns = "r19q_pause.cns" if name == "r19q_pause" else "r19q_passive.cns"
        shutil.copy2(fixtures_src / cns, dst / "r19q_dummy.cns")
        shutil.copy2(dst / "kfm.air", dst / "r19q_dummy.air")


def configure_runtime_config(runtime: Path) -> None:
    cfg = runtime / "save" / "config.ini"
    if not cfg.is_file():
        raise RuntimeError("runtime save/config.ini missing")
    lines = cfg.read_text(encoding="utf-8", errors="surrogateescape").splitlines()
    changed = False
    section = None
    inserted = False
    out = []
    for line in lines:
        m = re.match(r"^\s*\[([^\]]+)\]\s*$", line)
        if m:
            section = m.group(1).strip()
            out.append(line)
            if section.lower() == "input" and not inserted:
                pass
            continue
        if section and section.lower() == "input" and re.match(r"^\s*ButtonAssist\s*=", line):
            out.append("ButtonAssist               = 0")
            changed = True
            inserted = True
            continue
        out.append(line)
    if not changed:
        raise RuntimeError("ButtonAssist key not found in [Input] section")
    cfg.write_text("\n".join(out) + "\n", encoding="utf-8", errors="surrogateescape")


def configure_fight_def(runtime: Path) -> None:
    fd = runtime / "data" / "fight.def"
    if not fd.is_file():
        raise RuntimeError("runtime data/fight.def missing")
    text = fd.read_text(encoding="utf-8", errors="surrogateescape")
    for key, val in FIGHT_DEF_OVERRIDES.items():
        pat = re.compile(r"(?m)^" + re.escape(key) + r"\s*=\s*-?\d+")
        text, n = pat.subn("%s = %s" % (key, val), text, count=1)
        if n != 1:
            raise RuntimeError("fight.def key replacement failed for %s" % key)
    fd.write_text(text, encoding="utf-8", errors="surrogateescape")


def write_name_map(archive: Path, path: Path) -> dict[str, str]:
    mapping = analysis.extract_name_map(archive)
    path.write_text(json.dumps(mapping, ensure_ascii=True, sort_keys=True) + "\n", encoding="utf-8")
    return mapping


def _fixture_path(runtime: Path, spec: str, terry_def: str) -> str:
    if spec == "terry":
        return "terry/" + terry_def
    return spec


def run_scenario(runtime: Path, scenario: dict, terry_def: str, name_map_path: Path,
                 raw_dir: Path, dll_dir: str | None, timeout: int) -> dict:
    name = scenario["name"]
    raw_path = raw_dir / (name + ".ndjson")
    if raw_path.exists():
        raw_path.unlink()
    scen_cli = {
        "name": name,
        "maxFrames": scenario["maxFrames"],
        "seed": scenario.get("seed", 1337),
        "inputs": scenario.get("inputs", []),
        "assertInputs": scenario.get("assertInputs", []),
    }
    scen_path = raw_dir / (name + ".scenario.json")
    scen_path.write_text(json.dumps(scen_cli, ensure_ascii=True), encoding="utf-8")
    env = dict(os.environ)
    if dll_dir:
        env["PATH"] = dll_dir + os.pathsep + env.get("PATH", "")
    env["R19Q_TRACE"] = str(raw_path)
    env["R19Q_SCENARIO"] = str(scen_path)
    env["R19Q_NAME_MAP"] = str(name_map_path)
    fighters = scenario.get("fighters", ["terry", "terry"])
    p1 = _fixture_path(runtime, fighters[0], terry_def)
    p2 = _fixture_path(runtime, fighters[1], terry_def)
    argv = [
        str(runtime / "Ikemen_GO.exe"),
        "-p1", p1, "-p2", p2, "-s", "stages/kfm.def",
        "-time", "99", "-rounds", "1", "-windowed", "-nojoy", "-nosound",
    ]
    t0 = time.time()
    proc = subprocess.Popen(argv, cwd=str(runtime), env=env,
                            stdout=subprocess.DEVNULL, stderr=subprocess.PIPE)
    try:
        _, stderr = proc.communicate(timeout=timeout)
    except subprocess.TimeoutExpired:
        proc.kill()
        _, stderr = proc.communicate()
        raise RuntimeError("scenario %s timed out after %ds" % (name, timeout))
    elapsed = round(time.time() - t0, 2)
    err_text = stderr.decode("utf-8", errors="replace")
    marker = "R19Q_PROBE_DONE " + name
    if proc.returncode != 0 or marker not in err_text:
        tail = "\n".join(err_text.strip().splitlines()[-8:])
        raise RuntimeError("scenario %s failed rc=%s:\n%s" % (name, proc.returncode, tail))
    if not raw_path.is_file() or raw_path.stat().st_size == 0:
        raise RuntimeError("scenario %s produced no trace" % name)
    return {"name": name, "elapsedSeconds": elapsed, "rawBytes": raw_path.stat().st_size}


def build_metadata(archive: Path, runtime: Path, scenarios_path: Path) -> dict:
    return {
        "audit": "R19R helper 30000 live replay audit",
        "evidenceGrade": analysis.EVIDENCE_GRADE,
        "referenceEngineCommit": "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0",
        "archiveSha256": sha256_file(archive),
        "probeSourceSha256": sha256_file(TOOL_DIR / "r19q_probe.go"),
        "instrumentationPatchSha256": sha256_file(TOOL_DIR / "instrumentation.patch"),
        "scenariosSha256": sha256_file(scenarios_path),
        "runtimeHarness": {
            "engineBinary": "Ikemen_GO.exe built from pinned 5dac5caf + instrumentation.patch + r19q_probe.go",
            "buttonAssist": 0,
            "fightDefOverrides": FIGHT_DEF_OVERRIDES,
            "cli": ["-time", "99", "-rounds", "1", "-windowed", "-nojoy", "-nosound"],
            "inputInjectionPoint": (
                "CommandList.InputUpdate after local device sampling and before AssertInput, ShiftInput and command Step; "
                "the physical button vector is applied to both root and helper characters of the seat. "
                "assertInputs use the native root.inputFlag (AssertInput-style) channel for the root only."
            ),
            "note": (
                "Only observation hooks were added to engine source; no game-logic branches were changed. "
                "The runtime copy is disposable and ignored by git; no archive asset is committed."
            ),
        },
        "nameMapLabels": analysis.LABELS,
    }


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--runtime", required=True, help="disposable probe runtime directory")
    ap.add_argument("--archive", required=True, help="authorized character archive zip")
    ap.add_argument("--raw-dir", required=True, help="directory for raw NDJSON traces and temp files")
    ap.add_argument("--output", required=True, help="output desensitized evidence JSON")
    ap.add_argument("--fixtures", default=str(TOOL_DIR / "fixtures"))
    ap.add_argument("--scenarios", default=str(TOOL_DIR / "scenarios.json"))
    ap.add_argument("--dll-dir", default=os.environ.get("R19R_DLL_DIR"))
    ap.add_argument("--timeout", type=int, default=90)
    ap.add_argument("--skip-run", action="store_true", help="analyze existing raw traces without running engine")
    args = ap.parse_args()

    runtime = Path(args.runtime).resolve()
    archive = Path(args.archive).resolve()
    raw_dir = Path(args.raw_dir).resolve()
    output = Path(args.output).resolve()
    fixtures = Path(args.fixtures).resolve()
    scenarios_path = Path(args.scenarios).resolve()
    raw_dir.mkdir(parents=True, exist_ok=True)
    scenarios_doc = json.loads(scenarios_path.read_text(encoding="utf-8"))
    scenarios = scenarios_doc["scenarios"]

    terry_def = None
    name_map_path = raw_dir / "name_map.json"
    run_summary = []
    if not args.skip_run:
        if not (runtime / "Ikemen_GO.exe").is_file():
            raise RuntimeError("runtime Ikemen_GO.exe missing")
        terry_def = unpack_character(archive, runtime)
        prepare_fixtures(runtime, fixtures)
        configure_runtime_config(runtime)
        configure_fight_def(runtime)
        write_name_map(archive, name_map_path)
        for sc in scenarios:
            res = run_scenario(runtime, sc, terry_def, name_map_path, raw_dir, args.dll_dir, args.timeout)
            run_summary.append(res)
            print("scenario %s ok %.2fs raw=%d" % (sc["name"], res["elapsedSeconds"], res["rawBytes"]))
    else:
        # Need only terry def name for metadata; skip-run never launches engine.
        pass

    evidence = build_metadata(archive, runtime, scenarios_path)
    analyzed = analysis.analyze_raw_dir(raw_dir, scenarios)
    evidence["scenarios"] = analyzed["scenarios"]
    violations = analysis.check_sanitized(evidence)
    if violations:
        raise RuntimeError("evidence sanitization failed: %s" % ", ".join(violations))

    # Compact deterministic summary.
    summary = {
        "scenariosRun": len(scenarios),
        "evidenceScenarios": sorted(evidence["scenarios"].keys()),
        "positivePlus1VarSetObserved": any(
            s["var59WriteCounts"]["positivePlus1Observed"] for s in evidence["scenarios"].values()
        ),
        "fixedSourceAnchorNotes": [
            "Ikemen-GO 5dac5caf: StateBytecode/StateBlock run returns on a controller result true, so a State -1 ChangeState stops later State -1 controllers in the same tick (src/bytecode.go:5059-5215,16966-16985).",
            "CharList.action runs commandUpdate before actionPrepare/actionRun/actionFinish; Char.command checks keyctrl[0] then same-name variant curbuftime or built-in automatic cheat (src/char.go:5686-5719,14003-14032).",
            "Helper creation copies parent controller/teamside/playerNo and applies keyctrl/pauseMovetime/superMovetime; keyctrl=1 gives the helper its own cmd slice and InputBuffer on first tick (src/char.go:7171-7268,13034-13046).",
            "DestroySelf marks CSF_destroy; CharList.update removes marked helpers in the same tick after actionFinish (src/char.go:7140-7170,14044-14054).",
        ],
    }
    evidence["summary"] = summary
    text = json.dumps(evidence, ensure_ascii=False, indent=2, sort_keys=True) + "\n"
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_bytes(text.encode("utf-8"))
    print("wrote %s bytes=%d scenarios=%d plus1=%s" % (
        output.name, len(text.encode("utf-8")), len(scenarios), summary["positivePlus1VarSetObserved"]))
    return 0


if __name__ == "__main__":
    sys.exit(main())
