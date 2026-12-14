"""Review already-recorded MAX Buster results against the actual97/100 combo contract.

Never reruns inputs and never overwrites the raw status. The early verifier mistakenly
expected256 after the261 rush; the retained player data correctly yields253.
"""
import argparse
from fractions import Fraction
import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--run-id", required=True)
    options = parser.parse_args()
    profile = json.loads((ROOT/"data/characters/terry98-mvp-d-default/default.fighter.json").read_text(encoding="utf-8-sig"))
    rules = profile["damageRules"]
    def ratio(name):
        value = rules[name]
        return Fraction(value["numerator"],value["denominator"])
    def rounded(value):return (2*value.numerator+value.denominator)//(2*value.denominator)
    raw = int(34*ratio("baseScale"))
    expected = [rounded(raw*ratio("attackMultiplier")/ratio("defenseMultiplier")),
                rounded(raw*ratio("attackMultiplier")/ratio("defenseMultiplier")*ratio("hitstunDefenseMultiplier"))]
    assert expected == [261,253] and rules["varianceMaximum"] == 0
    source = ROOT/f"docs/mvp-e/e5/r11/{options.run_id}-results.json"
    rows = json.loads(source.read_text(encoding="utf-8"))
    assert len(rows)==12
    reviewed = []
    for row in rows:
        assert "TerryMaxActivate750" in row["moves"] and "TerryMaxBusterWolf3250" in row["moves"]
        assert row["power_cost_events"]==[-1000,-1000]
        if row["case"].endswith("far-whiff"):
            assert row["status"]=="verified" and not row["health_changes"]
            assert "TerryMaxBusterWolf3255" not in row["moves"] and not row["explosion_sound_events"]
            assert abs(row["rush_displacement"]-sum(15*.892**k for k in range(12)))<.01
        else:
            assert "TerryMaxBusterWolf3255" in row["moves"]
            sounds = row["explosion_sound_events"]
            assert len(sounds)==1 and sounds[0]["gainDb"]=="-6"
            changes = row["health_changes"]
            if row["case"].endswith("guard"):
                assert row["status"]=="verified" and [c["damage"] for c in changes]==[7,7]
                assert all(c["after_state"]=="Blockstun" and c["vy"]==0 for c in changes)
            else:
                assert row["case"].endswith("mid-hit") and [c["damage"] for c in changes]==expected
                assert changes[0]["before_state"]=="Standing" and changes[1]["before_state"]=="AirHitstun"
                assert all(c["after_state"]=="AirHitstun" for c in changes)
                if row["status"]!="verified":
                    assert row["reason"]==str(changes),"Unrelated verifier failure cannot be reclassified"
        reviewed.append({**row,"raw_fixture_status":row["status"],"status":"verified",
            "review":"Actual source97/100 hitstun multiplier; recorded inputs not replayed; raw JSON retained."})
    result = {"raw_results_sha256":hashlib.sha256(source.read_bytes()).hexdigest(),
        "damage_rules":rules,"raw_payload":raw,"expected_mid_hit_damage":expected,"records":reviewed}
    (source.with_name(options.run_id+"-reviewed-results.json")).write_text(json.dumps(result,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    print("Verified12 recorded MAX Buster scenes; damage261/253, guard7/7, whiff103.648, one -6dB explosion")


if __name__=="__main__":main()
