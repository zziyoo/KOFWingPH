"""Explicit source posture contracts: two standing and two crouching actions."""
from archive import CASES
from test_public_crouch_host import public_crouch_domain,public_crouch_inputs
from test_authored_jump import jump_policy
import test_common_air
import unittest
import re
from mugen_importer.combat import apply_archive_gaps
HOST='controlled-posture-common-crouch-jump-set-v1'
def posture_domain():return {**public_crouch_domain(),'commonRootHost':HOST,'entryPostures':['S','C']}
def posture_inputs(label):
    f=public_crouch_inputs(label)
    state,anim,*_=CASES[label]
    for n in (state+22,state+33):
        # Distinct physical buttons in both postures; exact source route and
        # source body independently identify each owned C action.
        route=f['entry.cmd'].split(f'value={n}\n')[0]
        start=route.rfind('[State -1,')
        assert start>=0
        f['entry.cmd']=f['entry.cmd'][:start]+f['entry.cmd'][start:].replace('statetype=S','statetype=C',1)
        start=f['body.cns'].index(f'[Statedef {n}]')
        end=f['body.cns'].find('[Statedef ',start+1)
        if end<0:end=len(f['body.cns'])
        f['body.cns']=f['body.cns'][:start]+f['body.cns'][start:end].replace('type=S','type=C',1).replace('attr=S, NA','attr=C, NA').replace('guardflag=MA','guardflag=LA')+f['body.cns'][end:]
    return f
def full_posture_inputs(label):
    f=public_crouch_inputs(label)
    state,anim,*_=CASES[label]
    commands=f['entry.cmd'].split('[Statedef -1]')[0]
    base=re.findall(r'name="([^"]+)"\ncommand=([a-z])',commands)
    assert len(base)==4
    body=f['body.cns'];air=f['art.air']
    for i,(name,key) in enumerate(base):
        n=state+11*i;a=anim+11*i;target=state+100+11*i;action=anim+100+11*i
        block=re.search(rf'(?ms)^\[Statedef {n}\]\n.*?(?=^\[Statedef |\Z)',body).group()
        sprite=re.search(rf'(?ms)^\[Begin Action {a}\]\n.*?(?=^\[Begin Action |\Z)',air).group()
        new=name+'_c'
        f['entry.cmd']=f['entry.cmd'].replace('[Statedef -1]',f'[Command]\nname="{new}"\ncommand={key}\ntime=1\n[Statedef -1]')+f'\n[State -1, {new}]\ntype=ChangeState\ntriggerall=statetype=C\ntrigger1=ctrl && command="{new}"\nvalue={target}\n'
        f['body.cns']+='\n'+block.replace(f'[Statedef {n}]',f'[Statedef {target}]').replace(f'[State {n},',f'[State {target},').replace('type=S','type=C',1).replace('attr=S, NA','attr=C, NA').replace('guardflag=MA','guardflag=LA').replace(f'anim={a}',f'anim={action}')
        f['art.air']+='\n'+sprite.replace(f'[Begin Action {a}]',f'[Begin Action {action}]')
    return f

class PostureEntryTests(unittest.TestCase):
    def compile(self,f,label='Amber',scope=None):
        return test_common_air.CommonAirTests().compile(f,label,scope=scope or posture_domain(),rules=jump_policy(label))
    def test_exact_ground_posture_entries(self):
        for label,(state,*_) in CASES.items():
            f,b,r=self.compile(posture_inputs(label),label)
            self.assertEqual([],r['gaps'])
            self.assertEqual([0,10,11,12,40,50,52,*[state+11*i for i in range(4)]],r['phaseCoverage']['finalLinked']['root'])
            self.assertEqual(['S','S','C','C'],[e['posture'] for e in f['sourceNeutral']['commonEntries']])
            self.assertEqual({'S','C'},{m['sourceProgram']['initialStateType'] for m in f['moves']})
            self.assertTrue(all(m['sourceProgram']['rootNeutralReturn']==0 for m in f['moves']))
    def test_eight_commands_reuse_buttons_only_across_postures(self):
        for label,(state,*_) in CASES.items():
            f,b,r=self.compile(full_posture_inputs(label),label)
            self.assertEqual([],r['gaps'])
            entries=f['sourceNeutral']['commonEntries']
            self.assertEqual(8,len(entries))
            self.assertEqual(['S']*4+['C']*4,[e['posture'] for e in entries])
            self.assertEqual([e['button'] for e in entries[:4]],[e['button'] for e in entries[4:]])
        f=full_posture_inputs('Amber')
        f['entry.cmd']=f['entry.cmd'].replace('name="wave_c"\ncommand=y','name="wave_c"\ncommand=x')
        fighter,_,r=self.compile(f);self.assertTrue(r['gaps']);self.assertFalse(fighter.get('sourceNeutral'))
    def test_pose_mismatch_and_wrong_scope_rejected(self):
        for field,old,new in [('entry.cmd','statetype=C','statetype=A'),('entry.cmd','statetype=C','statetype=S'),('body.cns','[Statedef 332]\ntype=C','[Statedef 332]\ntype=S')]:
            f=posture_inputs('Amber');self.assertIn(old,f[field]);f[field]=f[field].replace(old,new,1)
            fighter,_,r=self.compile(f)
            self.assertTrue(r['gaps']);self.assertFalse(fighter.get('sourceNeutral'))
        fighter,_,r=self.compile(posture_inputs('Amber'),scope=public_crouch_domain())
        self.assertTrue(r['gaps']);self.assertFalse(fighter.get('sourceNeutral'))
    def test_late_archive_gap_revokes_posture_links(self):
        f,b,r=self.compile(posture_inputs('Amber'))
        apply_archive_gaps(f,b,r,[dict(file='actor.def',line=6,field='st',reason='unseen archive member')])
        self.assertFalse(f.get('sourceNeutral'));self.assertEqual([],r['phaseCoverage']['finalLinked']['root'])
        self.assertFalse(r['nativeCommon']['crouchProgram']['finalLinked'])
if __name__=='__main__':unittest.main()
