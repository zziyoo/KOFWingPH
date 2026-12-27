"""Selected public ground guard functions and start/switch/end states."""
import os,tempfile,unittest,shutil
from pathlib import Path
from archive import CASES,package
from test_public_backdash_host import host_inputs
from mugen_importer.combat import archive_inputs

def guard_inputs(label):
    f=host_inputs(label)
    for n in (120,121,130,131,140,141):
        held=n in (130,131);first=2 if (n+int(label=='Slate'))%2==0 else 3
        end=-1 if held else 2
        f['art.air']+=f'\n[Begin Action {n}]\nClsn2Default:1\nClsn2[0]=-12,-50,12,0\n7,0,0,0,{first}\n7,0,0,2,{end}\n'
    return f

def product(f,root=None):
    from mugen_importer.common_states import compile_guard
    root=root or Path(os.environ['Q8_IKEMEN'])
    with tempfile.TemporaryDirectory() as d:
        p=Path(d)/'actor.zip';package(p,f)
        src,air,gaps,_=archive_inputs(p,ikemen_root=root)
        assert not gaps
        return compile_guard(src,air,root)
class GuardTests(unittest.TestCase):
    def test_ground_guard_real_source_and_functions(self):
        for label in CASES:
            q=product(guard_inputs(label));p=q['program']
            self.assertFalse(q['finalLinked'] or q['dependencyClosed'])
            self.assertEqual([254,264],[x['line'] for x in p['functions']])
            self.assertEqual([120,130,131,140],[s['state'] for s in p['states']])
            self.assertEqual([271,291,303,334],[s['line'] for s in p['states']])
            self.assertEqual([273,274,284,287],[op[0] for op in p['states'][0]['instructions']])
            self.assertEqual([120,121,130,131,140,141],[a['action'] for a in p['animations']])
            self.assertEqual([130,131],[a['action'] for a in p['animations'] if a['durations'][-1]==-1])
    def test_additional_bytecode_pin(self):
        with tempfile.TemporaryDirectory() as tmp:
            source=Path(os.environ['Q8_IKEMEN']);root=Path(tmp)
            for name in ('data/common1.cns.zss','src/compiler.go','src/char.go','src/bytecode.go'):
                target=root/name;target.parent.mkdir(parents=True,exist_ok=True);shutil.copyfile(source/name,target)
            with (root/'src/bytecode.go').open('ab') as h:h.write(b'\n')
            with self.assertRaisesRegex(ValueError,'bytecode digest'):product(guard_inputs('Amber'),root)
    def test_unproved_airs_and_shadow(self):
        for n in (120,130,131,140):
            f=guard_inputs('Amber');f['body.cns']+=f'\n[Statedef {n}]\ntype=S\n'
            with self.assertRaises(ValueError):product(f)
        for old,new in [('[Begin Action 121]','[Begin Action 999]'),('7,0,0,2,-1','7,0,0,2,3'),('[Begin Action 141]','[Begin Action 140]')]:
            f=guard_inputs('Amber');head,tail=f['art.air'].split('[Begin Action 120]');f['art.air']=head+'[Begin Action 120]'+tail.replace(old,new,1)
            with self.assertRaises(ValueError):product(f)
        f=guard_inputs('Amber');f['body.cns']+='\n[Function IkSys_StopGuarding()]\nnull{}\n'
        with self.assertRaises(ValueError):product(f)
if __name__=='__main__':unittest.main()
