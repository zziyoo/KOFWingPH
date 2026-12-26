"""Independent E20 root-action delta probes. No archives or output packages."""
import json
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/MugenImporter"))
from mugen_importer.combat import compile_character

AIR = """[Begin Action 643]
Clsn2Default: 1
Clsn2[0] = -9,-50,9,0
17,0,0,0,1
Clsn1: 1
Clsn1[0] = 7,-41,33,-21
17,1,0,0,2
17,2,0,0,5
"""

SOURCE = """[Command]
name="capture"
command=x
time=7

[Statedef -1]
[State -1, enter]
type=ChangeState
triggerall=command="capture"
triggerall=statetype=S
trigger1=ctrl
value=641

[Statedef 641]
type=S
movetype=A
physics=N
anim=643
ctrl=0
velset=0,0
[State 641, touch]
type=HitDef
trigger1=AnimElem=2
attr=S, NA
damage=11,1
guardflag=MA
hitflag=MAF
pausetime=2,3
guard.pausetime=1,1
ground.hittime=10
guard.hittime=6
ground.velocity=-2
guard.velocity=-1
getpower=20,5
givepower=8,4
{delta}
[State 641, exit]
type=ChangeState
trigger1=AnimTime=0
value=0
ctrl=1
"""


def write(kind, fields, tick=3):
    return f"[State 641, test]\ntype={kind}\ntrigger1=time={tick}\n{fields}\n"


CASES = {
    "control": "",
    "p2": "p2stateno=646",
    "p2-own": "p2stateno=646\np2getp1state=0",
    "transfer": write("TargetState", "value=646"),
    "bind": write("TargetBind", "time=2\npos=14,-6"),
    "life": write("TargetLifeAdd", "value=-13\nkill=0"),
    "two": write("TargetLifeAdd", "value=-13\nkill=0") + write("TargetLifeAdd", "value=-3", 5),
    "self": write("SelfState", "value=0\nctrl=1"),
    "self-local": write("SelfState", "value=641"),
    "throw": "",
}


EXPECTED = {
    "p2": ("combat-profile", "unmapped controller fields: p2stateno"),
    "p2-own": ("combat-profile", "unmapped controller fields: p2getp1state,p2stateno"),
    "transfer": ("targetStateTransfer", "receiver transfer and return graph not linked"),
    "bind": ("targetBind", "requires a paired root-to-helper binding domain"),
    "life": ("combat-profile", "unmapped body controller: targetlifeadd"),
    "two": ("combat-profile", "unmapped body controller: targetlifeadd"),
    "self": ("dependency", "missing source state 0"),
    "self-local": ("combat-profile", "unmapped body controller: selfstate"),
    "throw": ("combat-profile", "unsupported HitDef attribute"),
}


def run():
    fixtures = ROOT / "tests/fixtures"
    for name, delta in CASES.items():
        source = SOURCE.format(delta=delta)
        if name == "throw":
            source = source.replace("S, NA", "S, NT")
        fighter, _, report = compile_character(
            {"probe.cns": source}, AIR,
            json.loads((fixtures / "generic-import/policy.json").read_text()),
            "CatchProbe", "catch-probe",
            source_domain=json.loads((fixtures / "whole-import/domain.json").read_text()))
        gaps = report["gaps"]
        moves = len(fighter["moves"])
        print(name, moves, gaps[:1])
        if name == "control":
            if moves != 1 or gaps or report["coverage"]["dependencyClosed"] != [641]:
                raise AssertionError("invalid control")
        else:
            field, reason = EXPECTED[name]
            if moves or not any(g.get("state") == 641 and g["field"] == field and
                                reason in g["reason"] for g in gaps):
                raise AssertionError(f"{name}: E20 rejection changed")


if __name__ == "__main__":
    run()
