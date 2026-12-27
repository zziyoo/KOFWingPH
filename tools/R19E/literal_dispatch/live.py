"""Generate only the five witnessed no-contact fighter documents on stdout."""
import json

from lower import NORMAL, PIN, d, emit


def document(case):
    # Physical x edge and an immobile 12-tick carrier for AIR 701. No HitDef
    # is exported: the host must reject contact range before dispatch.
    policy = d.read("tests/fixtures/generic-import/policy.json")
    command = dict(commandId="launch", directions=[], buttons=[policy["buttons"]["x"]],
                   exactButtons=True, maxSequenceFrames=1, priority=1, bufferLifetimeFrames=0,
                   buttonToleranceFrames=0, chargeHoldFrames=0, chargeReleaseToleranceFrames=0)
    program = emit(case, True)
    move = dict(commandId="launch", moveId=str(program["Origin"]), displayName="Launch",
                allowedFrom="Standing", startupFrames=1, activeFrames=1, recoveryFrames=10,
                attacks=[], throws=[], projectiles=[], cancels=[])
    fighter = dict(**policy["fighter"], schemaVersion=2, fighterId="LiteralRoot",
                   displayName="Literal Root", commands=[command], moves=[move])
    return dict(engine=PIN, version="1.0", team="single", fighter=fighter, program=program)


if __name__ == "__main__":
    print(json.dumps({name: document(name) for name in NORMAL}, separators=(",", ":")))
