using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
uint Bits(float v)=>BitConverter.SingleToUInt32Bits(v);
string Read(string label)=>File.ReadAllText(Path.Combine(args[0],label+".json"));
int steps=0,restores=0,sequences=0,pauses=0,shakeTicks=0,knockTicks=0,feedbacks=0,stand=0,crouch=0,returns=0,immediate=0,zeroSlide=0,ctrls=0,rejects=0,poseSwitch=0,zeroContact=0;
foreach(var label in new[]{"Amber","Slate"})
{
    var model=SourceCommonGuardHitProgram.Parse(JsonDocument.Parse(Read(label)).RootElement);
    foreach(bool initialC in new[]{false,true})
    foreach(int face in new[]{-1,1})
    foreach(int shake in new[]{0,1,4})
    foreach(int slide in new[]{0,2,5})
    foreach(int ctrl in new[]{0,3})
    {
        float world=label=="Amber"?3.5f:-4.5f,sf=.75f,cf=.5f;
        var c=new SourceCommonGuardHitContact(Bits(world),face,slide,ctrl,Bits(sf),Bits(cf));
        var f=model.Enter(initialC,c);sequences++;
        int state=initialC?152:150,time=0,anim=initialC?131:130,clock=0;
        string pose=initialC?"C":"S",physics="N";bool control=false;float vx=0;
        int shakes=0,knocks=0;bool finished=false;
        for(int t=0;t<32&&!finished;t++)
        {
            bool paused=t is 0 or 2 or 7,down=t%3==0,shakeOver=shakes>=shake,hitOver=shakeOver&&knocks>=6;
            // A separate immediate HitOver route at zero shake/slide/ctrl.
            if(shake==0&&slide==0&&ctrl==0)hitOver=shakeOver;
            var o=new SourceCommonGuardHitObservation(paused,shakeOver,hitOver,down);
            var step=model.Step(f,o,Bits(1));
            Check(step==model.Step(JsonSerializer.Deserialize<SourceCommonGuardHitFrame>(JsonSerializer.Serialize(f)),o,Bits(1)),"guard hit restore");
            steps++;restores++;
            if(paused){Check(step.After==f&&step.Feedback is null&&step.AnimationWrites==0&&step.LocalDisplacementX==0,"pause advanced guard hit");pauses++;continue;}
            SourceCommonFeedbackRequest? request=null;int writes=0;int? knock=null,ret=null;
            if(state%2==0)
            {
                anim=state==150?150:151;clock=0;writes++;
                if(shakeOver)
                {
                    state=down?153:151;time=0;pose=down?"C":"S";physics=pose;anim=down?151:150;clock=0;writes++;knock=state;
                    if(state==151)stand++;else crouch++;
                }
                else
                {
                    string next=down?"C":"S";if(next!=pose){pose=next;physics=next;poseSwitch++;}
                    if(time==0){request=new(state,0,"square",state==150?3:4);feedbacks++;}
                    shakes++;shakeTicks++;
                }
            }
            if(state%2==1)
            {
                if(time==0)vx=world*face;
                if(time==slide||hitOver)vx=0;
                if(time==ctrl){control=true;ctrls++;}
                string next=down?"C":"S";if(next!=pose){pose=next;physics=next;poseSwitch++;}
                if(hitOver){control=true;ret=state==151?130:131;finished=true;returns++;if(knock.HasValue)immediate++;}
                else{knocks++;knockTicks++;if(time==0&&slide==0)zeroSlide++;}
            }
            Check(step.KnockbackState==knock&&step.ReturnState==ret&&step.Feedback==request&&step.AnimationWrites==writes,"ordered guard hit controller receipt");
            float dx=finished?0:vx;
            Check(step.LocalDisplacementX==Bits(dx),"guard hit local X");
            if(!finished)
            {
                if(physics=="S"){vx*=sf;if(Math.Abs(vx)<1)vx=0;}
                if(physics=="C")vx*=cf;
                int total=anim==150?3:4;time++;clock=Math.Min(clock+1,total);
            }
            var expected=new SourceCommonGuardHitFrame(state,time,pose,physics,anim,clock,control,Bits(vx),c,finished);
            Check(step.After==expected,$"guard hit state {label} {initialC} {face} {shake} {slide} {ctrl} {t}");
            f=step.After;
        }
        Check(finished,"guard hit did not finish");
    }
}
// Explicit raw +0 with mirrored facing: hitVelSet writes -0,
// crouch friction preserves the sign; standing cutoff erases it.
foreach(bool crouching in new[]{false,true})
{
    var model=SourceCommonGuardHitProgram.Parse(JsonDocument.Parse(Read("Amber")).RootElement);
    var c=new SourceCommonGuardHitContact(0,-1,3,0,Bits(.75f),Bits(.5f));
    var f=model.Enter(crouching,c);
    var step=model.Step(f,new(false,true,false,crouching),Bits(1));
    Check(step.LocalDisplacementX==0x80000000u&&step.After.VelocityX==(crouching?0x80000000u:0u),"signed zero HitVelSet/friction");
    Check(step==model.Step(JsonSerializer.Deserialize<SourceCommonGuardHitFrame>(JsonSerializer.Serialize(f)),new(false,true,false,crouching),Bits(1)),"zero contact restore");
    zeroContact++;
}
void Reject(Action<JsonNode> edit){var j=JsonNode.Parse(Read("Amber"))!;edit(j);try{SourceCommonGuardHitProgram.Parse(JsonDocument.Parse(j.ToJsonString()).RootElement);}catch(ArgumentException){rejects++;return;}throw new InvalidOperationException("tampered guard hit product accepted");}
Reject(j=>j["finalLinked"]=true);Reject(j=>j["program"]!["functions"]![1]!["parameter"]="fake");
Reject(j=>j["program"]!["states"]![0]!["entryVelocity"]![0]=1);
Reject(j=>j["program"]!["states"]![1]!["animation"]=151);
Reject(j=>j["program"]!["animations"]![0]!["durations"]![1]=1);
Reject(j=>j["program"]!["functions"]![2]!["instructions"]![0]![0]=359);
var m=SourceCommonGuardHitProgram.Parse(JsonDocument.Parse(Read("Amber")).RootElement);
var frame=m.Enter(false,new(Bits(4),1,2,3,Bits(.75f),Bits(.5f)));
void RejectCursor(Action action){try{action();}catch(ArgumentException){rejects++;return;}throw new InvalidOperationException("bad guard hit cursor accepted");}
RejectCursor(()=>m.Step(frame,new(false,false,true,false),Bits(1)));
RejectCursor(()=>m.Step(frame,new(false,false,false,false),Bits(.5f)));
RejectCursor(()=>m.Step(frame with{Control=true},new(false,false,false,false),Bits(1)));
RejectCursor(()=>m.Step(frame with{Contact=frame.Contact with{Facing=0}},new(false,false,false,false),Bits(1)));
RejectCursor(()=>m.Step(frame with{Contact=frame.Contact with{CtrlTime=-1}},new(false,false,false,false),Bits(1)));
Check(sequences==144&&returns==sequences&&steps==restores&&feedbacks>0&&immediate>0&&zeroSlide>0&&poseSwitch>0&&stand>0&&crouch>0&&ctrls>0&&zeroContact==2&&rejects==11,"incomplete guard hit matrix");
Console.WriteLine(JsonSerializer.Serialize(new{steps,restores,sequences,pauses,shakeTicks,knockTicks,feedbacks,stand,crouch,returns,immediate,zeroSlide,ctrls,rejects,poseSwitch,zeroContact}));
