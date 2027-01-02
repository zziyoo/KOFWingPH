import tempfile,unittest,zipfile
from pathlib import Path
from mugen_importer.combat import archive_inputs

class RepeatedLegacyStateMember(unittest.TestCase):
    def inputs(self,extra='',repeat='st4=own.cns'):
        with tempfile.TemporaryDirectory() as t:
            p=Path(t)/'role.zip'
            with zipfile.ZipFile(p,'w') as z:
                z.writestr('actor.def','[Info]\nmugenversion=04,14,2002\n'+extra+'\n[Files]\ncmd=own.cmd\ncns=own.cns\nst3=own.cns\n'+repeat+'\nstcommon=common.cns\nanim=own.air\n')
                z.writestr('own.cmd','[Statedef -1]\n')
                z.writestr('own.cns','[Statedef -2]\n[State -2]\ntype=Null\ntrigger1=1\n')
                z.writestr('common.cns','[Statedef 0]\ntype=S\nmovetype=I\nphysics=S\n')
                z.writestr('own.air','[Begin Action 0]\n0,0,0,0,1\n')
            src,_,gaps,_=archive_inputs(p)
            self.assertEqual([],gaps)
            return src.source_info

    def test_legacy_same_st_member_repeated_at_distinct_native_ranks(self):
        info=self.inputs()
        self.assertIn('stateCompilerMembers',info)
        self.assertEqual(['own.cmd','own.cns','common.cns'],info['stateCompilerMembers'])
        self.assertEqual(['own.cns','own.cmd','common.cns'],info['stateCompilerOrder'])

    def test_same_member_in_other_scope_or_ikemen_does_not_claim_order(self):
        for info in (self.inputs(extra='ikemenversion=1.0'),self.inputs(repeat='st4=own.cmd')):
            self.assertNotIn('stateCompilerMembers',info)
            self.assertNotIn('stateCompilerOrder',info)
