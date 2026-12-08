"""Apply the read-only D5 throw audit hooks to a *copy* of the Stage 27 research engine.

Usage:
  python tools/MvpDValidation/apply_d5_audit_trace.py <engine-copy-directory>

The hooks only add observation: throw scenario prefixes, var(10/17/18/21/53),
hold direction commands, helper var(2), the opponent's state, and state-change rows
for 800/805/810/815/820/825. No combat rule or original character is changed.
"""

from __future__ import annotations

import sys
from pathlib import Path


def main() -> None:
    if len(sys.argv) != 2:
        raise SystemExit(__doc__)
    path = Path(sys.argv[1]) / "src" / "combat_research.go"
    source = path.read_text(encoding="utf-8")

    def replace(old: str, new: str) -> None:
        nonlocal source
        if source.count(old) != 1:
            raise SystemExit(f"unexpected anchor count {source.count(old)}: {old[:60]!r}")
        source = source.replace(old, new)

    replace(
        'var researchStage27 = strings.HasPrefix(researchScenario, "standing-heavy-kick-")\n'
        'var researchPhysicalTrace = researchStage25 || researchStage26 || researchStage27\n',
        'var researchStage27 = strings.HasPrefix(researchScenario, "standing-heavy-kick-")\n'
        'var researchThrowScenario = strings.TrimPrefix(researchScenario, "mirror-")\n'
        'var researchThrowTrace = strings.HasPrefix(researchThrowScenario, "standing-heavy-punch-throw-") || '
        'strings.HasPrefix(researchThrowScenario, "standing-heavy-kick-throw-")\n'
        'var researchPhysicalTrace = researchStage25 || researchStage26 || researchStage27 || researchThrowTrace\n')

    replace(
        '\tresearchStage27 && strings.HasPrefix(strings.TrimPrefix(researchScenario, "standing-heavy-kick-"), "mirror-")\n',
        '\tresearchStage27 && strings.HasPrefix(strings.TrimPrefix(researchScenario, "standing-heavy-kick-"), "mirror-") ||\n'
        '\tresearchThrowTrace && strings.HasPrefix(researchScenario, "mirror-")\n')

    replace(
        '\t\tfor _, name := range []string{"x", "y", "holdback", "holddown", "Grant"} {\n'
        '\t\t\tif idx, ok := cl.Names[name]; ok {\n'
        '\t\t\t\tfor _, command := range cl.Commands[idx] {\n'
        '\t\t\t\t\tcommands[name] = append(commands[name], command.curbuftime)\n'
        '\t\t\t\t}\n'
        '\t\t\t}\n'
        '\t\t}\n',
        '\t\tcommandNames := []string{"x", "y", "holdback", "holddown", "Grant"}\n'
        '\t\tif researchThrowTrace {\n'
        '\t\t\tcommandNames = append(commandNames, "holdfwd", "holdup", "fwd", "back", "up", "down")\n'
        '\t\t}\n'
        '\t\tfor _, name := range commandNames {\n'
        '\t\t\tif idx, ok := cl.Names[name]; ok {\n'
        '\t\t\t\tfor _, command := range cl.Commands[idx] {\n'
        '\t\t\t\t\tcommands[name] = append(commands[name], command.curbuftime)\n'
        '\t\t\t\t}\n'
        '\t\t\t}\n'
        '\t\t}\n')

    replace(
        '\t\tif researchStage20 || researchStage21 || researchStage22 || researchStage23 {\n'
        '\t\t\tchar["vars"].(map[string]interface{})["var23"] = c.varGet(23).ToI()\n',
        '\t\tif researchThrowTrace {\n'
        '\t\t\tp2 := sys.chars[1-pn][0]\n'
        '\t\t\tchar["vars"].(map[string]interface{})["var17"] = c.varGet(17).ToI()\n'
        '\t\t\tchar["vars"].(map[string]interface{})["var18"] = c.varGet(18).ToI()\n'
        '\t\t\tchar["vars"].(map[string]interface{})["var53"] = c.varGet(53).ToI()\n'
        '\t\t\tchar["p2State"], char["p2Time"] = p2.ss.no, p2.ss.time\n'
        '\t\t\tchar["p2StateType"], char["p2MoveType"] = p2.ss.stateType, p2.ss.moveType\n'
        '\t\t\tchar["p2BodyDistX"], char["p2Facing"] = p2.p2BodyDistX(p2).ToF(), p2.facing\n'
        '\t\t\tchar["holdfwd"], char["holdback"], char["holddown"] = c.commandByName("holdfwd"), '
        'c.commandByName("holdback"), c.commandByName("holddown")\n'
        '\t\t\tchar["helper99999var2"] = researchThrowHelper(c)\n'
        '\t\t}\n'
        '\t\tif researchStage20 || researchStage21 || researchStage22 || researchStage23 {\n'
        '\t\t\tchar["vars"].(map[string]interface{})["var23"] = c.varGet(23).ToI()\n')

    replace(
        '\tif researchWaveTrace {\n'
        '\t\trelevant = relevant || c.ss.no == 1000 || c.ss.no == 1050 || next == 1000 || next == 1050 || next == 300\n'
        '\t}\n',
        '\tif researchWaveTrace {\n'
        '\t\trelevant = relevant || c.ss.no == 1000 || c.ss.no == 1050 || next == 1000 || next == 1050 || next == 300\n'
        '\t}\n'
        '\tif researchThrowTrace {\n'
        '\t\trelevant = relevant || c.ss.no == 800 || c.ss.no == 805 || c.ss.no == 215 || next == 800 || next == 805 ||\n'
        '\t\t\tnext == 810 || next == 815 || next == 820 || next == 825 || next == 215\n'
        '\t}\n')

    replace(
        '\tif researchKickTrace {\n'
        '\t\trow["bBuffer"], row["recoveryBuffer"] = c.commandByName("b"), c.commandByName("recovery")\n',
        '\tif researchThrowTrace {\n'
        '\t\tp2 := sys.chars[1-c.playerNo][0]\n'
        '\t\trow["holdfwd"], row["holdback"], row["holddown"] = c.commandByName("holdfwd"), '
        'c.commandByName("holdback"), c.commandByName("holddown")\n'
        '\t\trow["fwd"], row["back"], row["up"], row["down"] = c.commandByName("fwd"), c.commandByName("back"), '
        'c.commandByName("up"), c.commandByName("down")\n'
        '\t\trow["var10"], row["var17"], row["var18"], row["var21"], row["var53"] = '
        'c.varGet(10).ToI(), c.varGet(17).ToI(), c.varGet(18).ToI(), c.varGet(21).ToI(), c.varGet(53).ToI()\n'
        '\t\trow["helper99999var2"] = researchThrowHelper(c)\n'
        '\t\trow["p2State"], row["p2StateType"], row["p2MoveType"] = p2.ss.no, p2.ss.stateType, p2.ss.moveType\n'
        '\t\trow["p2BodyDistX"], row["p2Facing"] = p2.p2BodyDistX(p2).ToF(), p2.facing\n'
        '\t}\n'
        '\tif researchKickTrace {\n'
        '\t\trow["bBuffer"], row["recoveryBuffer"] = c.commandByName("b"), c.commandByName("recovery")\n')

    replace(
        'func researchPowerWaveHelper(c *Char) int32 {\n',
        'func researchThrowHelper(c *Char) int32 {\n'
        '\tfor _, helper := range sys.chars[c.playerNo][1:] {\n'
        '\t\tif helper.helperId == 99999 {\n'
        '\t\t\treturn helper.varGet(2).ToI()\n'
        '\t\t}\n'
        '\t}\n'
        '\treturn -1\n'
        '}\n\n'
        'func researchPowerWaveHelper(c *Char) int32 {\n')

    path.write_text(source, encoding="utf-8")
    print(f"patched {path}")


if __name__ == "__main__":
    main()
