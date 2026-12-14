"""Prove the final data delta by reconstructing the exact prior generated profile bytes."""
import copy
import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def main():
    base = ROOT/"docs/mvp-e/e5/r11"
    before = json.loads((base/"ceea9a8-component-fingerprint.json").read_text(encoding="utf-8"))
    results = {}
    for mode in ("default","mode2"):
        path = ROOT/f"data/characters/terry98-mvp-d-{mode}/{mode}.fighter.json"
        current = json.loads(path.read_text(encoding="utf-8-sig"))
        reconstructed = copy.deepcopy(current)
        keyboard_gap_commands=[]
        for command in reconstructed["commands"]:
            if "keyboardNeutralGapFrames" not in command:continue
            assert command["keyboardNeutralGapFrames"]==12
            assert command.get("keyboardOverlapDirections") and command.get("neutralGapFrames",0)>0
            assert not command.get("chargeHoldFrames",0)
            keyboard_gap_commands.append(command["commandId"])
            del command["keyboardNeutralGapFrames"]
        for move in reconstructed["moves"]:
            if "HighAngle" in move["moveId"]:
                for attack in move.get("attacks",[]):
                    attack.pop("dynamicGuardDamage",None)
                    attack["blockKnockback"]={"numerator":0,"denominator":1}
                    attack["groundKnockbackFriction"]={"numerator":0,"denominator":1}
                    if attack["contactGroup"]==2:
                        attack["hitstopByOutcome"]["block"]={"attackerFrames":32,"defenderFrames":32}
                for entity in move.get("projectiles",[]):
                    for span in entity["timeline"]["hitSpans"]:
                        span["dynamicDamage"].update(normalBase=16,counterBase=16)
                        for key in ("launchReaction","airLaunchReaction"):
                            span[key]["bounceVerticalVelocity"]={"numerator":9,"denominator":2}
            if move["moveId"]=="TerryMaxBusterWolf3250":
                for attack in move["attacks"]:attack["dynamicDamage"].update(normalBase=42,counterBase=42)
        raw=b"\xef\xbb\xbf"+(json.dumps(reconstructed,ensure_ascii=False,indent=2)+"\n").replace("\n","\r\n").encode()
        digest=hashlib.sha256(raw).hexdigest()
        assert digest==before["profiles"][mode]["file_sha256"], mode
        changed=[move["moveId"] for move in current["moves"] if hashlib.sha256(json.dumps(move,sort_keys=True,
            separators=(",",":"),ensure_ascii=False).encode()).hexdigest()!=before["profiles"][mode]["moves"][move["moveId"]]]
        assert set(changed)=={"TerryMaxBusterWolf3250","TerryMaxHighAngleGeyser3150","TerryPowerHighAngleGeyser3100","TerryPowerHighAngleGeyser3110"}
        results[mode]={"reconstructed_prior_file_sha256":digest,"prior_file_sha256_matches":True,
            "new_file_sha256":hashlib.sha256(path.read_bytes()).hexdigest(),"changed_moves":changed,
            "added_keyboard_gap_policy_commands":keyboard_gap_commands,
            "all_other_data_identical_except_listed_moves_and_command_policy":True}
    (base/"final-data-change-audit.json").write_text(json.dumps({"prior_pck_sha256":before["pck_sha256"],
        "profiles":results},indent=2)+"\n",encoding="utf-8")
    print("Verified exact prior profile bytes: four audited moves plus explicitly listed per-step keyboard gap policy")


if __name__=="__main__":main()
