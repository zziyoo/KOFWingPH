"""Use the same 22 private arguments as RouteCheck --partial-wall (Linux)."""
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q211'))
from kill_mutants import exercise

# First verify that the Q219 parser still refuses the actual release.
# The first Q221 case has two equal shares, then partial travel on braking.
EDITS=(
    ('premature full transfer','brake',777,'Wall',
     'if(stuckR && left>0)', 'if((stuckR || earlyRelease) && left>0)'),
    ('ignore partial clamp','brake',779,'Wall',
     'if(stuckR && left>0)', 'if(stuckR && right==0 && left>0)'),
    ('split only the remaining overlap','brake',779,'Wall',
     'Math.Max(0,overlap-left)', 'Math.Max(0,overlap-left-right)'),
    ('wrong corner tolerance','brake',779,'Wall',
     'stuckR=right+.0001f<half', 'stuckR=right+.05f<half'),
    ('drop the residual gap at selection','brake',888,'Reselect',
     'near=actor.AtDistance(F(b.PositionX)-F(a.PositionX),',
     'near=actor.AtDistance(F(b.PositionX)-F(a.PositionX)-(sequence.Wall?.PeerStop!=null?1:0),')
)


if __name__=='__main__':
    exercise(sys.argv[1:],EDITS,'--partial-wall',lambda _:776)
