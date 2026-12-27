using NewKOF.BattleCore.Combat;
using System.Text.Json;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
int ticks=0,restores=0,paused=0,ends=0,zero=0,seq=0,rejects=0;
foreach(var path in Directory.GetFiles(args[0],"*.json"))
{
    string kind=Path.GetFileNameWithoutExtension(path).Split('-')[1];
    var m=SourceCommonGuardContactProgram.Parse(JsonDocument.Parse(File.ReadAllText(path)).RootElement);
    (int s0,int h0,int slide,int ctrl,float v,int ap)=kind switch
    {"default"=>(3,4,4,4,-3.5f,3),"explicit"=>(2,5,2,3,-4.25f,2),"zero"=>(0,0,0,0,0f,1),_=>(2,0,0,0,0f,2)};
    Check(m.InitialAttackerPause==ap,"attacker pause must be independent");
    foreach(bool c in new[]{false,true})foreach(int face in new[]{-1,1})foreach(int pattern in new[]{0,1,2})
    {
        var f=m.Enter(c,face);seq++;int s=s0,h=h0,n=0;bool terminal=false;
        Check(f.Reaction.Contact.GroundHitVelocityX==BitConverter.SingleToUInt32Bits(v*face)&&f.Reaction.Contact.SlideTime==slide&&f.Reaction.Contact.CtrlTime==ctrl,"owned contact");
        for(int t=0;t<64&&!terminal;t++)
        {
            bool pause=t%7==0||t%7==3,down=pattern==1||pattern==2&&t%2==0;
            Check(f.Shake==s&&f.Hit==h&&f.ActiveTicks==n,"clock before source body");
            var step=m.Step(f,pause,down);ticks++;
            Check(step==m.Step(JsonSerializer.Deserialize<SourceGuardClockFrame>(JsonSerializer.Serialize(f)),pause,down),"restoration");restores++;
            if(pause){Check(step.After==f&&step.Reaction.Feedback==null,"external freeze");paused++;continue;}
            if(s>0)Check(step.Reaction.KnockbackState==null,"shake expires too early");
            if(s==0&&n==s0){Check(step.Reaction.KnockbackState==(down?153:151),"first eligible knockback");zero++;}
            if(h<0){Check(step.Reaction.ReturnState.HasValue&&step.After.Reaction.TerminalRequested,"HitOver return");terminal=true;ends++;continue;}
            Check(!step.Reaction.ReturnState.HasValue,"hit time not yet over");
            s=Math.Max(0,s-1);if(s==0&&h>=0)h--;n++;
            f=step.After;
        }
        Check(terminal,"missing terminal");
        try{m.Step(m.Enter(c,face) with{Hit=99},false,false);}catch(ArgumentException){rejects++;continue;}
        throw new InvalidOperationException("tampered clock accepted");
    }
}
var docs=Directory.GetFiles(args[0],"*.json").Where(x=>x.EndsWith("-default.json")).Select(x=>SourceCommonGuardContactProgram.Parse(JsonDocument.Parse(File.ReadAllText(x)).RootElement)).ToArray();
try{docs[1].Step(docs[0].Enter(false,1),false,false);throw new InvalidOperationException("cross-owner restore accepted");}catch(ArgumentException){rejects++;}
Console.WriteLine($"guard contact sequences={seq} ticks={ticks} restores={restores} paused={paused} returns={ends} knockback={zero} rejects={rejects}");
