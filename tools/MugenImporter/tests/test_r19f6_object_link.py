import json
from pathlib import Path
import unittest

from mugen_importer.combat import compile_character

ROOT = Path(__file__).resolve().parents[3]
FIX = ROOT / "tests/fixtures/r19-f6"
SOURCE = (FIX / "objects.cns").read_text(encoding="utf-8")
AIR = (FIX / "objects.air").read_text(encoding="utf-8")
POLICY = json.loads((ROOT / "tests/fixtures/generic-import/policy.json").read_text(encoding="utf-8"))
DOMAIN = json.loads((FIX / "domain.json").read_text(encoding="utf-8"))


def compile_owned(source=SOURCE):
    return compile_character({"objects.cns": source}, AIR, POLICY, "F6Owned", "f6-owned", source_domain=DOMAIN)


class ObjectLinkTests(unittest.TestCase):
    def test_unified_entry_generates_two_root_moves_and_two_distinct_providers(self):
        fighter, _, report = compile_owned()
        self.assertEqual([], report["gaps"])
        self.assertEqual([181, 188], report["coverage"]["linked"])
        self.assertEqual([801, 802], report["coverage"]["objectDependencyClosed"])
        self.assertEqual([181, 188, 801, 802, 5901], report["coverage"]["parsedAllSourceStates"])
        self.assertEqual([], report["coverage"]["coreVerified"])
        self.assertEqual([], report["coverage"]["windowsVerified"])
        self.assertFalse(report["releaseAccepted"])
        plan = report["sourceObjectPlan"]
        self.assertEqual(2, len(fighter["moves"]))
        self.assertEqual([61, 62], [d["sourceId"] for d in plan["definitions"]])
        self.assertEqual(["RoundStart", "RootMoveEntry"], [r["phase"] for r in plan["spawnRules"]])
        attack = next(m for m in fighter["moves"] if m.get("sourceProgram",{}).get("state") == 188)
        self.assertEqual(attack["commandId"], plan["commandRoutes"][0]["commandId"])
        hit = next(c for c in attack["sourceProgram"]["controllers"] if c["kind"] == "hitdef")
        self.assertEqual("objectvar", hit["values"]["damage"]["args"][1]["kind"])
        self.assertEqual("objectvar", hit["values"]["hitpauseattacker"]["kind"])
        self.assertEqual([{"kind":"number","value":str(n),"args":[]} for n in (61,2,0,4)],
                         hit["values"]["hitpauseattacker"]["args"])
        self.assertTrue(any(e["kind"] == "reads-object-variable" and e["site"]["file"] == "objects.cns"
                            for e in report["objectGraph"]["edges"]))

    def test_dynamic_creator_does_not_fall_back_to_same_value_or_other_owner(self):
        fighter, _, report = compile_owned(SOURCE.replace("id=61", "id=var(8)"))
        self.assertEqual([], fighter["moves"])
        self.assertEqual([], report["coverage"]["linked"])
        self.assertIsNone(report.get("sourceObjectPlan"))
        self.assertTrue(any("dynamic source ID" in gap["reason"] and gap["file"] == "objects.cns"
                            for gap in report["gaps"]))

    def test_duplicate_creation_is_not_counted_as_unique(self):
        source = SOURCE.replace("id=62", "id=61")
        _, _, report = compile_owned(source)
        self.assertFalse(report["coverage"]["linked"])
        self.assertTrue(any("ambiguous" in gap["reason"] for gap in report["gaps"]))

    def test_missing_original_variable_has_field_diagnostic(self):
        _, _, report = compile_owned(SOURCE.replace("12+(helper(61),var(2))", "12+(helper(61),var(4))"))
        self.assertFalse(report["coverage"]["linked"])
        self.assertTrue(any(gap.get("field") == "damage" and "slot" in gap["reason"]
                            for gap in report["gaps"]))

    def test_missing_runtime_route_does_not_install_a_partial_plan(self):
        _, _, report = compile_owned(SOURCE.replace('command=/F+x', 'command=/B+x'))
        self.assertEqual([], report["coverage"]["linked"])
        self.assertIsNone(report.get("sourceObjectPlan"))
        self.assertTrue(any("physical" in gap["reason"] for gap in report["gaps"]))

    def test_same_closed_character_contains_real_combat_body_and_visual_binding(self):
        source=(FIX / "combat.cns").read_text(encoding="utf-8")
        air=(FIX / "combat.air").read_text(encoding="utf-8")
        fighter,binding,report=compile_character({"combat.cns":source},air,POLICY,"F6Owned","f6-owned",source_domain=DOMAIN)
        self.assertEqual([], report["gaps"])
        self.assertEqual(2,len(fighter["moves"]))
        self.assertEqual([801,802],report["coverage"]["objectDependencyClosed"])
        definitions=report["sourceObjectPlan"]["definitions"]
        body=next(d["combat"] for d in definitions if d["sourceId"]==62)
        self.assertEqual({"numerator":53,"denominator":1},body["spawnX"])
        self.assertEqual(24,body["maxHealth"])
        phase=body["phases"][0]
        self.assertEqual(1804,phase["animation"])
        self.assertEqual(2,phase["attacks"][0]["firstActiveFrame"])
        self.assertEqual(4,phase["attacks"][0]["lastActiveFrame"])
        self.assertEqual(18,phase["attacks"][0]["damage"])
        self.assertEqual(1,len(phase["hurtboxes"]))
        self.assertEqual(1804,binding["clips"]["sourceObject_1804"]["action"])

    def test_archive_missing_dependency_invalidates_final_object_plan(self):
        from mugen_importer.combat import apply_archive_gaps
        fighter,binding,report=compile_owned()
        apply_archive_gaps(fighter,binding,report,[{"file":"unknown.cns","line":1,"field":"DEF","reason":"missing DEF dependency"}])
        self.assertIsNone(report.get("sourceObjectPlan"))
        self.assertEqual([],report["coverage"]["objectDependencyClosed"])
        self.assertEqual([],report["coverage"]["linked"])
        self.assertEqual([],fighter["moves"])
        self.assertEqual([801,802],report["coverage"]["objectGenerated"])
        self.assertEqual("missing DEF dependency",report["objectGraph"]["unresolved"][-1]["reason"])

    def test_hurtbox_scope_cannot_be_discarded_to_link_combat(self):
        source=(FIX / "combat.cns").read_text(encoding="utf-8")
        air=(FIX / "combat.air").read_text(encoding="utf-8").replace(
            "Clsn2Default:1\nClsn2[0]=-11,-35,9,0","Clsn2:1\nClsn2[0]=-11,-35,9,0")
        _,_,report=compile_character({"combat.cns":source},air,POLICY,"F6Owned","f6-owned",source_domain=DOMAIN)
        self.assertEqual([],report["coverage"]["linked"])
        self.assertTrue(any(g["field"]=="anim" and "hurtbox" in g["reason"] for g in report["gaps"]))

    def test_parent_destroy_blocks_scheduled_child_before_any_link(self):
        helper="""
[State 802, scheduled child]
type=Helper
trigger1=time=5
persistent=0
helpertype=normal
id=93
stateno=803
"""
        # DestroySelf publishes no survivor at tick 5; a child may not be scheduled after that.
        body="""
[Statedef 803]
type=S
movetype=I
physics=N
anim=1804
[State 803, terminal]
type=DestroySelf
trigger1=time=11
"""
        source=SOURCE.replace("[State 802, retire]",helper+"[State 802, retire]").replace("trigger1=time=11","trigger1=time=4")+body
        _,_,report=compile_owned(source)
        self.assertEqual([],report["coverage"]["linked"])
        self.assertTrue(any(g["field"]=="parent" and "nonterminal" in g["reason"] for g in report["gaps"]))

    def test_object_state_cannot_be_entered_in_root_cmd(self):
        _,_,report=compile_owned(SOURCE.replace("value=188","value=801"))
        self.assertEqual([],report["coverage"]["linked"])
        self.assertIsNone(report.get("sourceObjectPlan"))
        self.assertTrue(any("object/lifecycle state cannot be" in g["reason"] for g in report["gaps"]))

    def test_out_of_range_attacker_pause_is_not_a_safe_link(self):
        source=SOURCE.replace("pausetime=(helper(61),var(2)),3","pausetime=59+(helper(61),var(2)),3")
        _,_,report=compile_owned(source)
        self.assertEqual([],report["coverage"]["linked"])
        self.assertTrue(any(g["field"]=="pausetime" and "range" in g["reason"] for g in report["gaps"]))
