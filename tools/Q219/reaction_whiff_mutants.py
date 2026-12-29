"""Kill false touches, lost active frames and broken receiver clocks."""
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q211'))
from kill_mutants import exercise
from native_wall import WHIFF

# This line is reached in the live action pass only after a missed
# intersection. Successful controls and the parent RED run stay intact.
SLOT='''                    return InterruptReaction(first,second,pair,a,d,random,trace);
                }'''


def missed(label,when,code):
    return label,'outside',when,'RecoveryOverlap',SLOT,SLOT+'\n                '+code


EDITS=(
    ('archive without a touch','outside',873,'RecoveryOverlap',
     'if(!actor.CanMissReaction ||','if(actor.HasReactionWhiff || !actor.CanMissReaction ||'),
    ('extend the reaction box one unit','edge-miss',856,'Mixed',
     'if(o.X>=0&&o.Y>=0)return new(frame,seat,',
     'if(o.X>=(receiver.HasReactionWhiff && to.State==5001?-1:0)&&o.Y>=0)return new(frame,seat,'),
    missed('open the paid debit again',873,'d=d with{Hit=updated with{Paid=false}};'),
    missed('duplicate previous power',873,'a=a with{Power=a.Power+hit.AttackPower};'),
    missed('brake the old slide early',873,'d=d with{VelocityX=0};'),
    missed('retire HitDef after first miss',874,
           'if(a.Time==actor.FirstStrike().Tick+2)a=a with{Attack=a.Attack with{HitDefActive=false}};'),
    missed('delay the 5005 display',875,'if(d.Animation!=5000)d=d with{Animation=5000};'),
    ('restore the preceding slot','outside',874,'ReactionWhiff',
     'cursor=bound.Step(cursor,false).After;', 'if(t!=first)cursor=bound.Step(cursor,false).After;'),
)


if __name__=='__main__':
    exercise(sys.argv[1:],EDITS,'--reaction-whiff',lambda case:WHIFF[case][3][-1]+2,wall_cases=True)
