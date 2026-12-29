import json
from pathlib import Path
import os
import subprocess
import sys
import tempfile
import unittest
import zipfile

sys.path.insert(0,str(Path(__file__).resolve().parents[2]/"R19F"))
from root_palette_bootstrap_acceptance import generate


REPO=Path(__file__).resolve().parents[3]


class OwnHitEligibilityTests(unittest.TestCase):
    def test_default_one_and_explicit_one_are_the_same_actual_configuration_slot(self):
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            wire=[]
            for variant in ("default","explicit"):
                out=generate(root/variant,"input-preintro-config-not-hit-by-"+variant)
                report=json.loads((out/"import-report.json").read_text())
                self.assertEqual([],report["gaps"])
                plan=json.loads((out/"source-object-plan.json").read_text())
                obj,=(d for d in plan["definitions"] if d["sourceId"]==94)
                self.assertFalse("combat" in obj)
                self.assertEqual(9905,obj["program"]["animation"])
                ops=obj["program"]["controllers"]
                self.assertEqual("assertspecial",ops[-2]["kind"])
                hit=ops[-1]
                self.assertEqual("nothitby",hit["kind"])
                self.assertEqual("1",hit["condition"]["value"])
                self.assertEqual({"slot":"0","duration":"1","stateMask":"7","classMask":"511"},
                                 {name:v["value"] for name,v in hit["values"].items()})
                self.assertTrue(any(edge["kind"]=="contains" and edge["target"].startswith("own-hit-slot:")
                                    for edge in report["objectGraph"]["edges"]))
                wire.append(hit)
            self.assertEqual(wire[0],wire[1])

    def test_one_literal_subtype_of_each_family_keeps_its_own_bit(self):
        with tempfile.TemporaryDirectory() as tmp:
            out=generate(Path(tmp)/"case","input-preintro-config-not-hit-by-mixed")
            report=json.loads((out/"import-report.json").read_text())
            self.assertEqual([],report["gaps"])
            program=next(d["program"] for d in json.loads((out/"source-object-plan.json").read_text())["definitions"]
                         if d["sourceId"]==94)
            hit,=(op for op in program["controllers"] if op["kind"]=="nothitby")
            self.assertEqual("1",hit["values"]["stateMask"]["value"])
            self.assertEqual("266",hit["values"]["classMask"]["value"])

    def test_direct_live_logic_helper_can_use_its_exact_local_time(self):
        with tempfile.TemporaryDirectory() as tmp:
            out=generate(Path(tmp)/"case","input-preintro-config-direct-projection-timed-hit")
            report=json.loads((out/"import-report.json").read_text())
            self.assertEqual([],report["gaps"])
            plan=json.loads((out/"source-object-plan.json").read_text())
            obj,=(d for d in plan["definitions"] if d["sourceId"]==96)
            self.assertNotIn("combat",obj)
            hit,=(op for op in obj["program"]["controllers"] if op["kind"]=="nothitby")
            self.assertEqual(("binary","=","time","1"),(hit["condition"]["kind"],hit["condition"]["value"],
                *[arg["value"] for arg in hit["condition"]["args"]]))

    def test_bad_mask_unproved_time_slot_competition_and_freeze_are_structured_gaps(self):
        for variant,why in (("badattr","attribute"),("duration","one tick"),("slot","value2"),
                            ("overwrite","one"),("ignored","ignorehitpause"),("late","unconditional")):
            with self.subTest(variant=variant),tempfile.TemporaryDirectory() as tmp:
                out=generate(Path(tmp)/"case","input-preintro-config-not-hit-by-"+variant)
                report=json.loads((out/"import-report.json").read_text())
                self.assertFalse((out/"source-object-plan.json").exists())
                self.assertTrue(any(g["stage"]=="opening-palette-bootstrap" and why in g["reason"].lower()
                                    for g in report["gaps"]),report["gaps"])

    def test_ordinary_creator_must_be_in_one_actual_def_state_compiler_member(self):
        # This independent F9-derived role does not use F55's whole-corpus gate.
        # Both the genuine state body and its live creator must be executable.
        fixture=REPO/"tests/fixtures/r19-f9"
        chain=(fixture/"chain.cns").read_text()
        st,stop=chain.index("[Statedef -2]"),chain.index("[Statedef 181]")
        commands=chain[:st]+chain[stop:]
        creators=chain[st:stop]+"""[State -2, direct independently clocked logic helper]
type=Helper
triggerall=Alive && !IsHelper
trigger1=NumHelper(96)=0
helpertype=normal
id=96
stateno=714
keyctrl=0
postype=p1
pos=14,0
pausemovetime=1
supermovetime=2
"""
        body="""[Statedef 714]
type=S
movetype=I
physics=N
ctrl=0
anim=1803
[State 714, own negative attribute]
type=NotHitBy
trigger1=Time=1
value=C,NT,SP
"""
        cases=(
            ("st0","cns=constants.cns\nst0=creators.cns\nst1=body.cns",None),
            ("stcommon","cns=constants.cns\nstcommon=creators.cns\nst0=body.cns",None),
            ("data-and-one-code-alias","cns=creators.cns\nst0=creators.cns\nst1=body.cns",None),
            ("data-only-creator","cns=creators.cns\nst0=body.cns","creation site"),
            ("data-only-body","cns=body.cns\nst0=creators.cns","executable DEF-selected CNS"),
            ("two-executable-aliases","cns=constants.cns\nst0=creators.cns\nst1=Creators.cns\nst2=body.cns","executable DEF-selected CNS"),
            ("duplicate-key","cns=constants.cns\nst0=creators.cns\nst0=creators.cns\nst1=body.cns","ambiguous duplicate source"),
        )
        with tempfile.TemporaryDirectory() as tmp:
            root=Path(tmp)
            generate(root/"assets","one")
            with zipfile.ZipFile(root/"assets/owned.zip") as z:
                sprites=z.read(next(n for n in z.namelist() if n.endswith(".sff")))
            for name,roles,reason in cases:
                with self.subTest(role=name):
                    path=root/name;path.mkdir()
                    archive=path/"owned.zip"
                    with zipfile.ZipFile(archive,"x",compression=zipfile.ZIP_DEFLATED) as z:
                        z.writestr("Owned/proof.def","[Info]\nname=Owned\nmugenversion=1.0\nlocalcoord=320,240\n"
                                   "[Files]\ncmd=chain.cmd\nanim=chain.air\nsprite=chain.sff\n"+roles+"\n")
                        z.writestr("Owned/chain.cmd",commands)
                        z.writestr("Owned/chain.air",(fixture/"global.air").read_bytes())
                        z.writestr("Owned/chain.sff",sprites)
                        z.writestr("Owned/creators.cns",creators)
                        z.writestr("Owned/body.cns",body)
                        z.writestr("Owned/constants.cns","[Data]\nlife=1000\n")
                    output=path/"generated"
                    proc=subprocess.run([sys.executable,"-m","mugen_importer.combat","--archive",str(archive),
                        "--def-file","proof.def","--source-domain",str(fixture/"domain.json"),
                        "--policy",str(REPO/"tests/fixtures/generic-import/policy.json"),
                        "--fighter-id","OwnedF9","--visual-id","own-hit-provenance","--output",str(output)],
                        cwd=REPO,env={**os.environ,"PYTHONPATH":str(REPO/"tools/MugenImporter")},capture_output=True,text=True)
                    report=output/"import-report.json"
                    self.assertTrue(report.exists(),proc.stdout+proc.stderr)
                    gaps=json.loads(report.read_text())["gaps"]
                    plan=output/"source-object-plan.json"
                    if reason is None:
                        self.assertEqual([],gaps)
                        wire=json.loads(plan.read_text())
                        self.assertTrue(any(b["targetDefinitionId"]=="object-96-714" and b["phase"]=="GlobalTick"
                                            for b in wire["spawnRules"]))
                    else:
                        self.assertFalse(plan.exists())
                        self.assertTrue(any(reason.lower() in g["reason"].lower() for g in gaps),gaps)
