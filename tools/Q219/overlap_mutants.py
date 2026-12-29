"""Isolate each overlapping-recovery error with real RouteCheck inputs."""
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q211'))
from kill_mutants import exercise
from native_wall import OVERLAP,BOUNDARY

EDITS=(
    ('require an extra idle tick','edge',910,'RecoveryOverlap',
     'hit.Clock.Hit+1<=FirstStrike().Tick','hit.Clock.Hit+1<FirstStrike().Tick'),
    ('miss the final return slot','same',912,'RecoveryOverlap',
     'hit.Clock.Hit>=-1 &&','hit.Clock.Hit>=0 &&'),
    ('apply the new attack profile to the old hit','recovering',911,'RecoveryOverlap',
     'SelectHistorical(ref priorLeft,ref priorRight,hit.Boundary);',''),
    ('leak previous MoveHit into startup','recovering',911,'CastSession',
     'current.EntryFrame>preceding.Boundary.Frame','current.EntryFrame>int.MaxValue'),
    ('reopen paid target','near',911,'RecoveryOverlap',
     'd=receiver.ActRoot(d,a,','d=receiver.ActRoot(d with{Hit=hit with{Paid=false}},a,'),
    ('drop return receipt','recovering',912,'RecoveryOverlap',
     'd=d with{Session=ledger,Hit=null};','d=d with{Hit=null};'),
    ('suppress first eligible collision','edge',912,'RecoveryOverlap',
     'random,trace,true,true,true,true,null);','random,trace,false,true,true,true,null);'),
    ('invent a contact beyond reach','whiff',913,'Mixed',
     'if(o.X>=0&&o.Y>=0)return new(frame,seat,',
     'if(o.X>=(owner.HasRecoveryOverlap && from.Session?.Count>=2?-10:0)&&o.Y>=0)return new(frame,seat,')
)


if __name__=='__main__':
    cases=OVERLAP|BOUNDARY
    exercise(sys.argv[1:],EDITS,'--recovering-overlap',lambda case:cases[case][3][1],wall_cases=True)
