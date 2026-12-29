"""Run with the 22 private arguments of RouteCheck --wall-separation on Linux."""
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q211'))
from kill_mutants import exercise

# WallCases always runs pin before stop, in both seat orders. Only change
# one rule in each temporary build. The original Q217 must still reject.
EDITS=(
    ('shift screen clamp','pin',777,'Wall',
     'Math.Clamp(F(x),-Screen,Screen)', 'Math.Clamp(F(x),-Screen,Screen+1)'),
    ('discard blocked share','pin',778,'Wall',
     'if(stuckR && left>0)', 'if(stuckR && left>overlap)'),
    ('extra paired input','pin',922,'Wall',
     'MaxTogether=320,', 'MaxTogether=321,'),
    ('stale command after hold','pin',930,'Release',
     'bool isolated=HasWallWalk &&','bool isolated=!HasWallWalk &&'),
    ('wrong ground recoil','stop',899,'Wall',
     'GetSingle()*1.3f;', 'GetSingle()*1.2f;')
)


if __name__=='__main__':
    exercise(sys.argv[1:],EDITS,'--wall-separation',lambda _:590)
