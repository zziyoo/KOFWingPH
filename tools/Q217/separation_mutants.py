"""Invoke with the 22 RouteCheck --ground-separation arguments on Linux."""
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q211'))
from kill_mutants import exercise

EDITS=(
    ('premature competing motion','ff-split',747,'GroundSeparation',
     'sequence.Push==null && run==null ||',''),
    ('ignore defender displacement','ff-split',750,'ThirdScan',
     'uint move=strideBack.LocalDisplacementX;', 'uint move=0;'),
    ('miss the release reset','ff-split',770,'ThirdScan',
     'peerSpeed=0;\n                peerState=', 'peerState='),
    ('accept a longer hold','ff-split',769,'GroundSeparation',
     'LongestWithdrawal=20;', 'LongestWithdrawal=21;'),
    ('wrong near distance','ff-near',800,'Reselect',
     'near=actor.AtDistance(F(b.PositionX)-F(a.PositionX),',
     'near=actor.AtDistance(F(b.PositionX)-F(a.PositionX)+(sequence.Withdrawal==null?0:2),')
)


if __name__=='__main__':
    exercise(sys.argv[1:],EDITS,'--ground-separation',lambda _:749)
