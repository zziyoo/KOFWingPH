"""Palette analysis is evidence, not an admission override."""
import tempfile
import unittest
from pathlib import Path
from test_r19f23_component_closure import FIX, compile_owned
from test_r19f27_act_selection import build, command, report

RAW=(FIX/'lantern.cns').read_text()


class PaletteObservabilityTests(unittest.TestCase):
    def first(self, report_):
        graph,=[g for g in report_['objectComponents']['components'] if 701 in g['states']]
        cases=[site for site in graph['creators'] if site['ownerState']==410 and 'paletteAudit' in site]
        self.assertTrue(cases,'missing creation-specific palette audit')
        return cases[0]['paletteAudit']

    def test_same_list_scopes_observers_and_literal_after_state_are_kept_separate(self):
        raw=RAW.replace('[State 410, first release]', '''[State 410, before]
type=PalFX
trigger1=time=2
time=3
add=7,0,0
[State 410, first release]''').replace('id=76','ownpal=1\nid=76',1)
        raw=raw.replace('[State 410, second release', '''[State 410, later]
type=RemapPal
trigger1=time=2
source=1,1
dest=1,2
[State 410, second release''')
        raw=raw.replace('[State 410, actual action exit]\ntype=ChangeState\ntrigger1=animtime=0\nvalue=0',
                        '[State 410, actual action exit]\ntype=ChangeState\ntrigger1=animtime=0\nvalue=799')
        raw += '''
[Statedef 799]
type=S
movetype=I
physics=N
anim=1810
[State 799, deliberately unresolved]
type=PalFX
trigger1=palfxvar(time)=0
trigger1=palfxvar(all.time)=0 && palfxvar(bg.time)=0
trigger1=drawpal(index)>0
time=1
[Statedef -2]
[State -2, global author]
type=AllPalFX
trigger1=1
time=7
'''
        _,_,r=compile_owned(code=raw)
        audit=self.first(r)
        self.assertEqual('independent',audit['birth']['ownpal'])
        self.assertEqual('copied-at-site',audit['birth']['parentRemap'])
        self.assertEqual('not-copied',audit['birth']['parentTransientEffect'])
        self.assertEqual('still-visible',audit['birth']['sceneGlobalEffect'])
        self.assertEqual('diagnostic-only',audit['status'])
        pairs={(w['relation'],w['operation']) for w in audit['writers']}
        self.assertTrue({('owner-before-site','local-effect'),('owner-after-site','palette-remap'),
                         ('owner-literal-successor','local-effect'),('negative-state','global-effect')}<=pairs)
        self.assertTrue(any(row['operation']=='palfxvar' and row['target']=='controller-owner'
                            for row in audit['readers']))
        observers={(r['operation'],r['target']) for r in audit['readers']}
        self.assertTrue({('palfxvar','scene'),('palfxvar','background'),
                         ('drawpal','controller-owner')}<=observers)
        self.assertFalse(audit['truncated'])
        self.assertNotIn('sourceObjectPlan',r)

    def test_owner_local_effect_can_block_even_if_helper_would_not_inherit_it(self):
        with tempfile.TemporaryDirectory() as parent:
            p=Path(parent)
            src=build(p,mutate=True)
            result=command(src,p/'dynamic','--act-selection','2')
            self.assertEqual(0,result.returncode,result.stderr)
            r=report(p/'dynamic')
            row,=[g for g in r['objectComponents']['components'] if 732 in g['states']]
            creator,=row['creators']
            self.assertIn('paletteAudit',creator)
            audit=creator['paletteAudit']
            self.assertTrue(any(w['relation']=='negative-state' and w['target']=='controller-owner'
                                and w['operation']=='local-effect' for w in audit['writers']))
            self.assertIn('parent presentation',audit['retainedObligations'])
            self.assertFalse(row['finalLinked'])
            self.assertNotIn('sourceObjectPlan',r)

    def test_object_effect_and_shared_path_do_not_claim_independence(self):
        raw=RAW.replace('id=76','ownpal=0\nid=76',1).replace('[Statedef 703]', '''[Statedef -2]
[State -2, constant false still inventory]
type=RemapPal
trigger1=0
source=1,1
dest=1,2
[Statedef 703]''')
        raw += '''
[State 703, own effect]
type=PalFX
trigger1=time=0
time=5
'''
        _,_,r=compile_owned(code=raw)
        audit=self.first(r)
        self.assertEqual('shared',audit['birth']['ownpal'])
        self.assertEqual('aliased',audit['birth']['parentTransientEffect'])
        self.assertTrue(any(w['relation']=='object-literal-corpus' and w['operation']=='local-effect' for w in audit['writers']))
        self.assertTrue(any(w['relation']=='negative-state' and w['guardStatus']=='literal-false'
                            for w in audit['writers']))
        # Proof absence/diagnostics must not accidentally relax the whole pipeline.
        self.assertFalse(r.get('sourceObjectPlan'))
