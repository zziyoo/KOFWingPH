"""Reject one independent fault per private build. Same arguments as --reentry."""
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q211'))
from kill_mutants import exercise

EDITS=(
    ('reuse the forward stride for Back','repeat',517,'AfterWhiff',
     'back?_walk.BackBits:_walk.ForwardBits','_walk.ForwardBits'),
    ('preserve FF across the opposite edge','repeat',517,'BufferRestart',
     'pending.Advance(back,false,true','pending.Advance(back,false,false'),
    ('drop Back from the new command','repeat',518,'BufferRestart',
     't==walk.Reverse?InputBits.Left','t==walk.Reverse?InputBits.None'),
    ('discard the recognized command','repeat',518,'Release',
     'if(complete)matched=name;', 'if(complete)matched=null;'),
    ('skip the eager ratio on sub-threshold stock','below',518,('Combat','SourceActualNeutralProgram'),
     '"/" when reentryTest && r>0', '"/" when reentryTest && f.Power==0 && r>0'),
    ('grant target reach to a second miss','outside',520,'Mixed',
     'if(o.X>=0&&o.Y>=0)return new(frame,seat,',
     'if(o.X>=(owner.HasReentry?-6:0)&&o.Y>=0)return new(frame,seat,'),
    ('repeat the post-whiff payment','below',521,'Mixed',
     'var afterA=c.Attacker==0?a:b;', '''if(owner.HasReentry && !hit.Paid && c.Attacker==0)
            a=a with{Power=a.Power+hit.AttackPower};
        var afterA=c.Attacker==0?a:b;'''),
)

if __name__=='__main__':
    exercise(sys.argv[1:],EDITS,'--reentry',lambda _:516,wall_cases=True)
