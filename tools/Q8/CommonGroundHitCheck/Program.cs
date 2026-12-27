using NewKOF.BattleCore.Combat;
using System.Text.Json;
using System.Text.Json.Nodes;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);
int seq=0,ticks=0,restores=0,paused=0,feedbacks=0,knocks=0,returns=0,animationChanges=0,moves=0,defences=0,instant=0,rejects=0;
foreach(var label in new[]{"Amber","Slate"})
{
    var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(args[0],label+".json")));
    var m=SourceCommonGroundHitProgram.Parse(doc.RootElement);
    int shakeDuration=label=="Amber"?3:4,recoverDuration=shakeDuration+1;
    foreach(bool c in new[]{false,true})
    foreach(int ground in new[]{1,2})
    foreach(int anim in new[]{0,1,2})
    foreach(int face in new[]{-1,1})
    foreach(int shake in new[]{0,1,3})
    foreach(int slide in new[]{0,2,6})
    {
        float world=-4*face,sf=.75f,cf=.5f;
        var contact=new SourceGroundHitContact(ground,anim,Bits(world),face,slide,Bits(sf),Bits(cf));
        var f=m.Enter(c,contact);seq++;
        int sh=shake,kt=0,at=0,time=0,animation=c?11:0,shakeAnim=(c?5020:ground==1?5000:5010)+anim,recoverAnim=(c?5025:ground==1?5005:5015)+anim;
        bool knock=false,done=false;float velocity=0;
        for(int t=0;t<40&&!done;t++)
        {
            bool pause=t==0||t==3||t%7==6,shakeOver=sh==0,hitOver=shakeOver&&(shake==0&&slide==0||knock&&kt>=7);
            var o=new SourceGroundHitObservation(pause,shakeOver,hitOver);
            var step=m.Step(f,o);
            Check(step==m.Step(JsonSerializer.Deserialize<SourceGroundHitFrame>(JsonSerializer.Serialize(f)),o),"canonical ordinary hit restore");
            ticks++;restores++;
            if(pause){Check(step.After==f&&step.Feedback is null&&step.AnimationWrites==0&&!step.DefenceReset,"paused ordinary hit");paused++;continue;}
            int writes=0;SourceGroundHitFeedback? feedback=null;int? entering=null,terminal=null;
            if(!knock)
            {
                animation=shakeAnim;at=0;writes++;
                // Stand requests before transfer; crouch transfer short-circuits old tail.
                if(!c||!shakeOver)
                {
                    feedback=new(c?5010:5000,time,anim==0?"square":"sinesquare",anim==0?6:anim==1?8:15,
                        anim==0?null:Bits(anim==1?110:140),anim==1?Bits(-1):null,anim==1?Bits(-.3f):null);
                    feedbacks++;
                }
                if(shakeOver){knock=true;kt=0;time=0;entering=c?5011:5001;knocks++;}
                else sh--;
            }
            if(knock)
            {
                if(kt==0)velocity=world*face;
                int total=animation==shakeAnim?shakeDuration:recoverDuration;
                if(at==total){animation=recoverAnim;at=0;writes++;}
                if(kt>=slide)velocity*=.6f;
                if(hitOver){velocity=0;done=true;terminal=c?11:0;returns++;defences++;if(entering.HasValue)instant++;}
            }
            if(writes>0)animationChanges+=writes;
            Check(step.Feedback==feedback&&step.AnimationWrites==writes&&step.KnockbackState==entering&&step.ReturnState==terminal&&step.DefenceReset==done,"source controller order");
            float dx=done?0:velocity;if(dx!=0)moves++;
            Check(step.LocalDisplacementX==Bits(dx),"local displacement");
            if(!done)
            {
                if(knock){velocity*=c?cf:sf;if(!c&&Math.Abs(velocity)<1)velocity=0;kt++;}
                time++;at=Math.Min(at+1,animation==shakeAnim?shakeDuration:recoverDuration);
            }
            Check(step.After.State==(knock?(c?5011:5001):(c?5010:5000))&&step.After.Time==time&&step.After.Animation==animation&&step.After.ControlTick==at&&
                step.After.Control==done&&step.After.TerminalRequested==done&&step.After.VelocityX==Bits(velocity),"source ordinary hit cursor");
            f=step.After;
        }
        Check(done,"ordinary hit no return");
    }
}
string path=Path.Combine(args[0],"Amber.json");
void Reject(Action<JsonNode> edit)
{
    var j=JsonNode.Parse(File.ReadAllText(path))!;edit(j);
    try{SourceCommonGroundHitProgram.Parse(JsonDocument.Parse(j.ToJsonString()).RootElement);}catch(ArgumentException){rejects++;return;}throw new Exception("bad source accepted");
}
Reject(j=>j["finalLinked"]=true);Reject(j=>j["program"]!["functions"]![0]!["parameters"]![0]="fake");
Reject(j=>j["program"]!["states"]![1]!["physics"]="C");Reject(j=>j["program"]!["animations"]![0]!["durations"]![1]=-1);
var amber=SourceCommonGroundHitProgram.Parse(JsonDocument.Parse(File.ReadAllText(path)).RootElement);
var slate=SourceCommonGroundHitProgram.Parse(JsonDocument.Parse(File.ReadAllText(Path.Combine(args[0],"Slate.json"))).RootElement);
var valid=new SourceGroundHitContact(1,0,Bits(-4),1,2,Bits(.75f),Bits(.5f));
var entry=amber.Enter(false,valid);var observation=new SourceGroundHitObservation(false,false,false);
void Bad(Action action){try{action();}catch(ArgumentException){rejects++;return;}throw new Exception("bad contact/cursor accepted");}
Bad(()=>amber.Enter(false,valid with{AnimType=3}));
Bad(()=>amber.Enter(false,valid with{GroundType=3}));
Bad(()=>amber.Enter(false,valid with{SlideTime=-1}));
Bad(()=>amber.Enter(false,valid with{Facing=0}));
Bad(()=>amber.Enter(false,valid with{WorldVelocityX=0x7f800000}));
Bad(()=>amber.Step(entry with{Contact=valid with{SlideTime=1}},observation));
Bad(()=>slate.Step(entry,observation));
Bad(()=>amber.Step(entry,new(false,false,true)));
Bad(()=>amber.Step(entry with{Time=1},observation));
// Both signed zero forms preserve the raw contact; position remains 0.
int signedZero=0;
foreach(bool crouch in new[]{false,true})
foreach(uint zero in new[]{0u,0x80000000u})
{
    var z=amber.Enter(crouch,valid with{WorldVelocityX=zero,Facing=-1});
    var zstep=amber.Step(z,new(false,true,false));
    Check((zstep.After.VelocityX&0x7fffffff)==0&&(zstep.LocalDisplacementX&0x7fffffff)==0,"signed zero ground hit");
    Check(zstep==amber.Step(JsonSerializer.Deserialize<SourceGroundHitFrame>(JsonSerializer.Serialize(z)),new(false,true,false)),"zero restoration");
    signedZero++;
}
Console.WriteLine($"sequences={seq} ticks={ticks} restores={restores} pauses={paused} feedback={feedbacks} knockback={knocks} returns={returns} animationWrites={animationChanges} moving={moves} defenceReset={defences} immediate={instant} rejects={rejects} signedZero={signedZero}");
