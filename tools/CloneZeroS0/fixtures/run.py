"""Exercise Ikemen's real DEF/command/CNS compiler with original micro-fixtures."""
import argparse
import hashlib
import json
import os
import shutil
from pathlib import Path
import subprocess
import tempfile

CMD = '[Command]\nname = "probe"\ncommand = x\n'
TURN = '[State 190]\ntype = Turn\ntrigger1 = 1\n'
BAD = TURN.replace("trigger1 = 1", "trigger1 = (1 + )")
WARNING = "State 190 already defined in this file. Skipping duplicate"


def state(n, kind):
    return f"[Statedef {n}]\ntype = {kind}\n"


def files(slots):
    # Present the pairs in reverse order in the DEF.
    # Every case supplies a CMD symbol even when CMD has no states.
    text = "[Info]\nname = \"S0\"\n[Files]\n"
    result = {}
    members = slots.copy()
    members.setdefault("cmd", "")
    for slot, body in reversed(members.items()):
        name = slot + (".cmd" if slot == "cmd" else ".cns")
        text += f"{slot} = {name}\n"
        result[name] = CMD + body if slot == "cmd" else body
    result["fixture.def"] = text
    return result


def cases():
    # Distinct sentinels in the two files prove that neither file was dropped.
    a = state(190, "S") + TURN + state(191, "C") + state(701, "A")
    ctrl_set = TURN.replace("Turn", "CtrlSet") + "value = 1\n"
    b = state(190, "C") + ctrl_set + state(191, "S") + state(702, "L")
    win_a = {"190": "S/main.turn", "191": "C", "701": "A", "702": "L"}
    win_b = win_a | {"190": "C/main.ctrlSet", "191": "S"}
    for left, right in (("st", "st1"), ("st0", "st1"), ("st1", "st2"),
                        ("st2", "st10"), ("st2", "cmd"), ("cmd", "stcommon"),
                        ("st", "stcommon")):
        yield f"{left}-{right}", {left: a, right: b}, [win_a]
    yield "st-st0", {"st": a, "st0": b}, [win_a, win_b]
    yield "swapped-members", {"st": b, "stcommon": a}, [win_b]
    yield "cns-is-not-st", {"cns": b, "st": a}, [{"190": "S/main.turn", "191": "C", "701": "A"}]

    for n in (190, 191):
        late = state(n, "C") + BAD.replace("190", str(n))
        yield f"late-bad-{n}", {"st": a, "stcommon": late}, "stcommon.cns:5:\nInvalid data: )"
    yield "late-bad-controller", {"st": a, "cmd": state(190, "C") +
                                  TURN.replace("Turn", "NoController")}, "cmd.cmd:7:\nInvalid state controller: NoController"
    yield "first-bad", {"st": state(190, "C") + BAD + a}, "st.cns:5:\nInvalid data: )"
    for name, tail in (("valid", TURN), ("bad", BAD)):
        s = state(190, "S") + state(190, "C") + tail + state(191, "A")
        yield "duplicate-" + name, {"st": s}, [{"190": "S", "191": "A"}]
        yield "strict-duplicate-" + name, {"st": s}, WARNING

    # A command name must already exist during ST compilation.
    check = state(190, "A") + TURN.replace("trigger1 = 1", 'trigger1 = command = "probe"')
    yield "early-name", {"st": check}, [{"190": "A/*main.StateBlock"}]
    yield "missing-name", {"st": check.replace("probe", "absent")}, "st.cns:5:\nCommand doesn't exist: absent"
    neg = "[Statedef -1]\n[State -1]\ntrigger1 = 1\ntype = "
    yield "mugen-negative", {"st": neg + "Turn\n", "cmd": neg + "CtrlSet\nvalue = 1\n"}, [
        {"-1": "S/main.turn"}]


def compile_case(exe, inputs, strict):
    if shutil.disk_usage(tempfile.gettempdir()).free < 3 * 1024 ** 3:
        raise RuntimeError("less than 3 GiB available for fixtures")
    with tempfile.TemporaryDirectory(prefix="s0-") as work:
        for name, text in inputs.items():
            (Path(work) / name).write_bytes(text.encode("ascii"))
        proc = subprocess.run([exe], cwd=work, timeout=30, capture_output=True, text=True,
                              encoding="utf-8", env=dict(os.environ, S0_FIXTURES="strict" if strict else "default"),
                              creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
    if proc.returncode:
        raise RuntimeError((proc.returncode, proc.stdout, proc.stderr))
    result = json.loads(proc.stdout)
    # Keep all diagnostics except the observer startup banner.
    banner = "Ikemen, GO!\nVersion: 5dac5ca-s0 Build Time:"
    diagnostic = proc.stderr.strip().removeprefix(banner).strip()
    if diagnostic:
        result["warning"] = diagnostic
    return result


def run(exe):
    rows = {}
    for name, slots, expected in cases():
        inputs = files(slots)
        strict = name.startswith("strict-")
        # ST and ST0 can compare equal. Keep the observed set, never demand
        # a frequency distribution or infer the order from DEF spelling.
        multiple = name == "st-st0"
        observed = []
        for _ in range(128 if multiple else 1):
            result = compile_case(exe, inputs, strict)
            if result["ignoreMostErrors"] == strict or result["commands"] != ["probe"]:
                raise ValueError((name, result))
            if isinstance(expected, str):
                if result.get("error") != expected or "states" in result:
                    raise ValueError((name, result, expected))
            elif result.get("states") not in expected or "error" in result:
                raise ValueError((name, result, expected))
            wanted = "WARNING: S0's state 190 in st.cns, line 3: " + WARNING
            if result.get("warning") != (wanted if name.startswith("duplicate-") else None):
                raise ValueError((name, result))
            if result not in observed:
                observed.append(result)
            if not multiple or len(observed) == 2:
                break
        if multiple and len(observed) != 2:
            raise ValueError((name, "did not witness both orders", observed))
        rows[name] = {"inputsSha256": hashlib.sha256(json.dumps(inputs, sort_keys=True).encode()).hexdigest(),
                      "observed": sorted(observed, key=lambda r: r.get("states", {}).get("190", ""))}
    return rows


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("observer", type=Path)
    parser.add_argument("--out", type=Path)
    args = parser.parse_args()
    report = json.dumps(run(args.observer.resolve(strict=True)), indent=2, sort_keys=True) + "\n"
    if args.out:
        args.out.write_bytes(report.encode())
    else:
        print(report, end="")
