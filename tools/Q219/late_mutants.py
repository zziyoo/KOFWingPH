"""Isolate each clock error using the same physical --late-wall inputs."""
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q211'))
from kill_mutants import exercise
from native_wall import LATE

EDITS=(
    ('use a one-unit corner zone','free',899,'Wall',
     'Math.Abs(next)<Screen','Math.Abs(next)<Screen-1'),
    ('skip one free decay','free',902,'Wall',
     'i<elapsed && Math.Abs(dx)','i<elapsed-1 && Math.Abs(dx)'),
    ('ignore target travel','delay',902,'Wall',
     'dx-Math.Sign(dx)*travel','dx'),
    ('reverse on excess travel','cut',902,'Wall',
     'if(travel>=Math.Abs(dx))return x;', 'if(travel>Screen)return x;'),
    ('skip predictive step','delay',902,'Wall',
     'float next=F(y)+facing*F(localVelocity);','float next=F(y);'),
    ('block first recovered edge','repeat',913,'Reselect',
     'sequence is {CanLateWall:true,Wall.PeerStop:not null}',
     'sequence is {CanLateWall:true,Wall.PeerStop:null}')
)


if __name__=='__main__':
    exercise(sys.argv[1:],EDITS,'--late-wall',lambda case:602+LATE[case][0],wall_cases=True)
