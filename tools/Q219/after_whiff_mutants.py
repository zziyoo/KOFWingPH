"""Check the first divergent slot of the real walk and follow-up."""
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q211'))
from kill_mutants import exercise
from native_after_whiff import PLANS,WALL,REFUSE

EDITS=(
    ('demand a paid wall receipt','wall',829,'Wall',
     'if(s.CanAfterWhiff && owner.AfterWhiff', 'if(wall==null && s.CanAfterWhiff && owner.AfterWhiff'),
    ('drop the renewed X','fresh',519,'AfterWhiff',
     'key!=InputBits.LightPunch || !IsWhiffPress(actor)', 'key!=InputBits.LightPunch || IsWhiffPress(actor)'),
    ('add one unearned stride on restore','fresh',519,'AfterWhiff',
     'for(int i=0;i<n;i++)','for(int i=0;i<(n==0?0:n+1);i++)'),
    ('require a full unit of overlap','fresh',521,'Mixed',
     'if(o.X>=0&&o.Y>=0)return new(frame,seat,',
     'if(o.X>=(owner.HasAfterWhiff?1:0)&&o.Y>=0)return new(frame,seat,'),
    ('grow the idle target','short',523,'Mixed',
     'if(o.X>=0&&o.Y>=0)return new(frame,seat,',
     'if(o.X>=(owner.HasAfterWhiff?-1:0)&&o.Y>=0)return new(frame,seat,'),
    ('use the press clock at impact','fresh',522,'AfterWhiff',
     'for(int i=0;i<lead;i++)','for(int i=0;i<0;i++)'),
    ('duplicate payment at settlement','fresh',522,'Mixed',
     'var afterA=c.Attacker==0?a:b;', '''if(owner.HasAfterWhiff && !hit.Paid && c.Attacker==0)
            a=a with{Power=a.Power+hit.AttackPower};
        var afterA=c.Attacker==0?a:b;'''),
    ('restore a stationary receiver','fresh',533,'Wall',
     'if(!bounded && !includeFreeSlide)return x;', 'if(!bounded)return x;'),
)


if __name__=='__main__':
    exercise(sys.argv[1:],EDITS,'--after-whiff',lambda case:(PLANS|WALL|REFUSE)[case][-2],wall_cases=True)
