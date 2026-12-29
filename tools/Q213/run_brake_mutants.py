"""Use the same 22 arguments as RouteCheck --run-brake (Linux)."""
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q211'))
from kill_mutants import exercise

EDITS=(
    ('brake while still held','ff-brake',699,'AirIntercept',
     'p.Time>=Release && (run.Release!=null || run.Back==frame)',
     'p.Time>=Release && (run.Far?.ActiveTick>0 || run.Release!=null || run.Back==frame)'),
    ('reject delayed release','ff-coast',701,'RunWhiff',
     'releaseLag:extra','releaseLag:0'),
    ('ignore late contact','ff-three',696,'AirIntercept',
     'if(dx<0 || dy<0)continue;', 'if(run.Far?.ActiveTick==3 || dx<0 || dy<0)continue;'),
    ('lose small overlap','ff-four',695,'AirIntercept',
     'if(dx<0 || dy<0)continue;', 'if(dx<0.2f || dy<0)continue;'),
    ('underestimate gap','ff-short',800,'Reselect',
     'near=actor.AtDistance(F(b.PositionX)-F(a.PositionX),',
     'near=actor.AtDistance(F(b.PositionX)-F(a.PositionX)-(a.Pursuit?.Run==null?0:1),'),
    ('unverified seventh scan','ff-six',679,'RunWhiff',
     'ActiveLimit(bool lateBrake)=>lateBrake?3:2;', 'ActiveLimit(bool lateBrake)=>lateBrake?4:2;')
)


if __name__=='__main__':
    exercise(sys.argv[1:],EDITS,'--run-brake',lambda case:699 if case in ('ff-brake','ff-short') else 689)
