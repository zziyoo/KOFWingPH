"""Object diagnostics never confer executable or release status on a partial character."""
import json
from pathlib import Path
import unittest

from mugen_importer.combat import compile_character, apply_archive_gaps


ROOT = Path(__file__).resolve().parents[3]
FIX = ROOT / "tests/fixtures/r19-f6"
CNS = (FIX / "objects.cns").read_text(encoding="utf8")
AIR = (FIX / "objects.air").read_text(encoding="utf8")
POLICY = json.loads((ROOT / "tests/fixtures/generic-import/policy.json").read_text(encoding="utf8"))
DOMAIN = json.loads((FIX / "domain.json").read_text(encoding="utf8"))


def build(src, policy=POLICY):
    return compile_character({"owned.cns": src}, AIR, policy, "F9Audit", "f9-audit", source_domain=DOMAIN)


def unrelated(target=803, source_id="var(8)"):
    return f"""
[Statedef -2]
[State -2, independent unsupported site]
type=Helper
trigger1=time=0
persistent=0
helpertype=normal
id={source_id}
stateno={target}

[Statedef {target}]
type=S
movetype=I
physics=N
anim=1804
[State {target}, done]
type=DestroySelf
trigger1=time=11
"""


class IndependentDiagnosticsTests(unittest.TestCase):
    def assert_not_linked(self, f, b, r):
        self.assertEqual("incomplete",r["status"])
        self.assertFalse(r["releaseAccepted"])
        self.assertEqual([],f["moves"])
        self.assertEqual([],f["commands"])
        self.assertEqual({},b["moves"])
        self.assertNotIn("sourceObjectPlan",r)
        for name in ("dependencyClosed","finalLinked","coreVerified","windowsVerified"):
            for role in ("root","object"):
                self.assertEqual([],r["phaseCoverage"][name][role])

    def test_unrelated_invalid_creator_keeps_independent_lowering_not_runnable(self):
        for src in (unrelated()+CNS, CNS+unrelated()):
            with self.subTest(first=src.startswith(unrelated())):
                f,b,r=build(src)
                self.assert_not_linked(f,b,r)
                p=r["phaseCoverage"]
                self.assertEqual([181,188],p["parsed"]["root"])
                self.assertEqual([801,802,803],p["parsed"]["object"])
                self.assertEqual([181,188],p["locallyGenerated"]["root"])
                self.assertEqual([801,802],p["locallyGenerated"]["object"])
                self.assertEqual([801,802],p["localSemantics"]["object"])
                self.assertEqual([181,188],p["blockedUpstream"]["root"])
                self.assertTrue(any(g.get("file")=="owned.cns" and "dynamic source ID" in g["reason"]
                                    for g in r["objectGraph"]["unresolved"]))

    def test_multiple_unrelated_errors_do_not_truncate_registration(self):
        src=unrelated()+CNS.replace("value=4","value=enemynear, life")+unrelated(804,"var(7)")
        f,b,r=build(src)
        self.assert_not_linked(f,b,r)
        p=r["phaseCoverage"]
        self.assertEqual([802],p["locallyGenerated"]["object"])
        reasons=[g["reason"] for g in r["objectGraph"]["unresolved"]]
        self.assertEqual(2,len({g["line"] for g in r["gaps"] if g.get("stage")=="creator-identity"
                                  and "dynamic source ID" in g["reason"]}))
        self.assertTrue(any("dynamic object write" in s for s in reasons))
        self.assertTrue(any("physical input slot" in s for s in reasons))

    def test_failed_parent_body_does_not_raise_or_hide_valid_child_body(self):
        child_creator="""
[State 802, child]
type=Helper
trigger1=time=3
persistent=0
helpertype=normal
id=65
stateno=803
"""
        child_body=unrelated().split("[Statedef 803]",1)[1]
        source=CNS.replace("[State 802, retire]",child_creator+"[State 802, retire]").replace("value=6","value=time*9")
        f,b,r=build(source+"\n[Statedef 803]"+child_body)
        self.assert_not_linked(f,b,r)
        self.assertIn(803,r["phaseCoverage"]["locallyGenerated"]["object"])
        self.assertTrue(any(g["reason"]=="parent body was not generated" for g in r["gaps"]))

    def test_intrinsic_lowering_does_not_bypass_asset_namespace_conflict(self):
        from copy import deepcopy
        _,binding,original=build(CNS)
        first=next(iter(binding["moves"]["F9AuditState181"].values()))
        policy=deepcopy(POLICY)
        policy["binding"]=deepcopy(binding)
        policy["binding"]["clips"][first]={"action":98765}
        f,b,r=build(CNS,policy)
        self.assert_not_linked(f,b,r)
        self.assertIn(181,r["phaseCoverage"]["localSemantics"]["root"])
        self.assertNotIn(181,r["phaseCoverage"]["locallyGenerated"]["root"])

    def test_ordered_route_planning_error_is_reported_without_masking_object_products(self):
        source="[Size]\nground.front=12\nground.front=18\n"+CNS
        f,b,r=compile_character({"owned.cns":source},AIR,POLICY,"F9Audit","f9-audit",
                                source_domain={**DOMAIN,"routeModel":"E3"})
        self.assert_not_linked(f,b,r)
        self.assertTrue(any("duplicate source constant" in g["reason"] for g in r["gaps"]))
        self.assertEqual([801,802],r["phaseCoverage"]["locallyGenerated"]["object"])

    def test_unknown_competing_ordered_cmd_blocks_real_link_not_independent_body_proof(self):
        route="""
[State -1, uncertain competitor]
type=ChangeState
trigger1=ctrl && sin(time)>0
value=299
"""
        source=CNS.replace("[Statedef 5901]",route+"\n[Statedef 5901]")
        f,b,r=compile_character({"owned.cns":source},AIR,POLICY,"F9Audit","f9-audit",
                                source_domain={**DOMAIN,"routeModel":"E3"})
        self.assert_not_linked(f,b,r)
        self.assertIn(188,r["phaseCoverage"]["locallyGenerated"]["root"])
        self.assertIn(188,r["phaseCoverage"]["blockedUpstream"]["root"])
        self.assertTrue(any("sin" in g["reason"] for g in r["gaps"]))

    def test_duplicate_identity_never_chooses_first_creator(self):
        f,b,r=build(CNS.replace("id=62","id=61"))
        self.assert_not_linked(f,b,r)
        self.assertEqual([],r["phaseCoverage"]["locallyGenerated"]["object"])
        self.assertTrue(any("ambiguous" in g["reason"] for g in r["gaps"]))

    def test_closed_sample_and_missing_def_revoke_link_not_local_coverage(self):
        f,b,r=build(CNS)
        p=r["phaseCoverage"]
        for label in ("parsed","localSemantics","locallyGenerated","dependencyClosed","finalLinked"):
            self.assertEqual({"root":[181,188],"object":[801,802]},p[label])
        self.assertEqual([],p["coreVerified"]["root"])
        self.assertEqual([],p["windowsVerified"]["object"])
        self.assertEqual([],p["blockedUpstream"]["root"])
        apply_archive_gaps(f,b,r,[{"file":"missing.cmd","line":0,"field":"DEF","reason":"missing upstream file"}])
        self.assert_not_linked(f,b,r)
        self.assertEqual([801,802],r["phaseCoverage"]["locallyGenerated"]["object"])
        self.assertEqual([801,802],r["phaseCoverage"]["blockedUpstream"]["object"])
