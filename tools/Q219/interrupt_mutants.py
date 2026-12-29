"""Require the first divergence on the physical edge, impact, or new debit."""
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q211'))
from kill_mutants import exercise
from native_wall import INTERRUPT

EDITS=(
    ('require stationary local slide','first',905,'RecoveryOverlap',
     'F(target.VelocityX)<0','F(target.VelocityX)==0'),
    ('substitute idle hurt boxes','gap',907,'Mixed',
     'var hurt=toAir.Hurt[h];','var hurt=to.State==5001?receiver._contactAir[0].Hurt[0]:toAir.Hurt[h];'),
    ('omit final reaction slot','wrap',908,'InterruptReaction',
     'Append(prior).ToArray()', 'Append((left?pair.P2:pair.P1).Hit!).ToArray()'),
    ('invent a return to idle','before',911,'Mixed',
     'PreviousState=defender.State,Time=0','PreviousState=rehit?0:defender.State,Time=0'),
    ('zero velocity before contact','first',907,'Mixed',
     'PreviousState=defender.State,Time=0','PreviousState=defender.State,VelocityX=rehit?0:defender.VelocityX,Time=0'),
    ('reopen predecessor debit','near',907,'InterruptReaction',
     'Append(prior).ToArray()', 'Append(prior with{Paid=false}).ToArray()'),
    ('inherit paid bit on the new hit','switch',909,'Mixed',
     'owner._damage,owner._attackPower,owner._receivePower)',
     'owner._damage,owner._attackPower,owner._receivePower,rehit)'),
    ('reset combination on third hit','chain',856,'CastSession',
     'count++;','count=Math.Min(2,count+1);'),
    ('duplicate earned power on hitstop','first',908,'Mixed',
     'var afterA=c.Attacker==0?a:b;', '''if(hit.Origin?.RehitFrom!=null && !hit.Paid && c.Attacker==0)
            a=a with{Power=a.Power+hit.AttackPower};
        var afterA=c.Attacker==0?a:b;''')
)


if __name__=='__main__':
    exercise(sys.argv[1:],EDITS,'--interrupted-reaction',lambda case:INTERRUPT[case][3][1],wall_cases=True)
