"""Use the same private 22 arguments as RouteCheck --push-recheck (Linux)."""
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q211'))
from kill_mutants import exercise

# Keep each candidate's frozen Q213 RED check. Only mutate the opt-in
# displacement, interval proof or predicate used by the new host.
EDITS=(
    ('lose release push','ff-slide',750,'Mixed',
     'var push=first.HasReselect?ResolvePush(first,second,ref a,ref b,wall!=null):null;',
     'var push=first.HasReselect && !(first.HasPushRecheck && a.Pursuit?.Run!=null && '
     'a.State==0 && a.PreviousState==20)?ResolvePush(first,second,ref a,ref b,wall!=null):null;'),
    ('unequal share','ff-crowd',747,'Close',
     'float delta=overlap*0.5f;',
     'float delta=overlap*(left.HasPushRecheck && a.Pursuit?.Run!=null?0.4f:0.5f);'),
    ('forget displaced idle','ff-crowd',748,'ThirdScan',
     'y=b.PositionX;', 'y=idle.X;'),
    ('accept missing receipt','ff-crowd',748,'ThirdScan',
     'sequence.Push!=push)', 'sequence.Push!=null && sequence.Push!=push)'),
    ('reuse pre-walk range','ff-crowd',800,'Reselect',
     'near=actor.AtDistance(F(b.PositionX)-F(a.PositionX),',
     'near=actor.AtDistance(F(b.PositionX)-F(a.PositionX)+(sequence.CanPushRecheck && '
     'a.Pursuit?.Run!=null?20:0),')
)


if __name__=='__main__':
    exercise(sys.argv[1:],EDITS,'--push-recheck',lambda case:750 if case=='ff-slide' else 747)
