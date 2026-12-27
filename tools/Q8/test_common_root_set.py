"""Original source packages for independently owned grounded common-root entries."""
import os
from pathlib import Path
import tempfile
import unittest

from archive import CASES, inputs, package, policy, domain, generate
from mugen_importer.combat import archive_inputs, compile_character

HOST = 'controlled-standing-set-v1'

def set_domain():
    return {**domain(), 'commonRootHost': HOST}

def set_actions(label, count=2):
    files = inputs(label)
    state, animation, first_key, damage, _, _ = CASES[label]
    body = files['body.cns'].split(f'[Statedef {state}]', 1)[1]
    air = files['art.air'].split(f'[Begin Action {animation}]', 1)[1].split('[Begin Action 41]', 1)[0]
    keys = ['y', *[key for key in ('x','a','b') if key != first_key]]
    for pos, key in enumerate(keys[:count-1], 1):
        other = state + 11 * pos
        other_anim = animation + 11 * pos
        name = 'wave' if pos == 1 else f'wave{pos}'
        files['entry.cmd'] = files['entry.cmd'].replace('[Statedef -1]', f'[Command]\nname="{name}"\ncommand={key}\ntime=1\n[Statedef -1]') + f"""\n[State -1, other{pos}]\ntype=ChangeState\ntriggerall=statetype=S\ntrigger1=ctrl && command="{name}"\nvalue={other}\n"""
        files['body.cns'] += f'\n[Statedef {other}]' + body.replace(f'[State {state},', f'[State {other},').replace(f'anim={animation}', f'anim={other_anim}').replace(f'damage={damage},1', f'damage={damage+7*pos},1')
        files['art.air'] += f'\n[Begin Action {other_anim}]' + air
    return files

def two_actions(label):
    return set_actions(label)

class CommonRootSetTests(unittest.TestCase):
    def compile(self, files, label='Amber', scope=None):
        with tempfile.TemporaryDirectory() as tmp:
            p = Path(tmp) / 'actor.zip'
            package(p, files)
            s,a,missing,_ = archive_inputs(p, ikemen_root=Path(os.environ['Q8_IKEMEN']))
            self.assertFalse(missing)
            return compile_character(s,a,policy(),label,label.lower(),source_domain=scope or set_domain())

    def test_two_owned_actions_return_through_one_common_root(self):
        for label, (state, animation, _key, *_rest) in CASES.items():
            with self.subTest(label=label):
                f,b,r = self.compile(two_actions(label),label)
                self.assertEqual([],r['gaps'])
                self.assertEqual([0,state,state+11],r['phaseCoverage']['finalLinked']['root'])
                self.assertEqual({state,state+11},{m['sourceProgram']['state'] for m in f['moves']})
                self.assertEqual(2,len(f['commands']))
                self.assertEqual({state,state+11},{e['state'] for e in f['sourceNeutral']['commonEntries']})
                self.assertNotIn('commonEntry',f['sourceNeutral'])
                self.assertTrue(all(m['sourceProgram']['rootNeutralReturn']==0 for m in f['moves']))
                self.assertEqual({0,5,animation,animation+11},{a['animation'] for a in f['sourceNeutral']['animations']})
                self.assertFalse(r['releaseAccepted'])
                self.assertFalse(r['nativeCommon']['dispatch']['wholeLibraryLinked'])

    def test_maximum_four_distinct_buttons_link_without_shared_attack_identity(self):
        for label, (state, animation, *_rest) in CASES.items():
            with self.subTest(label=label):
                f,b,r=self.compile(set_actions(label,4),label)
                self.assertEqual([],r['gaps'])
                self.assertEqual([0,*[state+11*i for i in range(4)]],r['phaseCoverage']['finalLinked']['root'])
                self.assertEqual(4,len(f['moves']))
                self.assertEqual({'LightPunch','HeavyPunch','LightKick','HeavyKick'},
                                 {e['button'] for e in f['sourceNeutral']['commonEntries']})
                self.assertEqual({0,5,*[animation+11*i for i in range(4)]},
                                 {a['animation'] for a in f['sourceNeutral']['animations']})

    def test_competing_or_unowned_routes_remain_closed_off(self):
        for file,old,new in (
            ('entry.cmd','command=y','command=x'),
            ('entry.cmd','name="wave"','name="pulse"'),
            ('entry.cmd','value=321','value=310'),
            ('entry.cmd','ctrl && command="wave"','command="wave"'),
            ('body.cns','[Statedef 321]','[Statedef 322]'),
            ('body.cns','[State 321, finish]\ntype=ChangeState','[State 321, finish]\ntype=SelfState'),
        ):
            with self.subTest(file=file,change=(old,new)):
                files=two_actions('Amber')
                self.assertIn(old,files[file]);files[file]=files[file].replace(old,new)
                f,b,r=self.compile(files)
                self.assertTrue(r['gaps']);self.assertFalse(f['moves'] or f['commands'] or f.get('sourceNeutral'))
                self.assertFalse(r['nativeCommon']['dispatch']['finalLinked'])

    def test_old_opt_in_does_not_change_scope(self):
        f,b,r=self.compile(two_actions('Amber'), scope=domain())
        self.assertTrue(r['gaps']);self.assertFalse(f['moves'] or f.get('sourceNeutral'))

if __name__ == '__main__': unittest.main()
