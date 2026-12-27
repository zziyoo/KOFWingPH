using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
if(args.Length!=1)throw new ArgumentException("CommonWalkCheck <products>");
string Read(string label)=>File.ReadAllText(Path.Combine(args[0],label+".json"));
uint Bits(float v)=>BitConverter.SingleToUInt32Bits(v);
int passes=0,restores=0,physics=0,switches=0,delayed=0,retained=0,rejects=0,stopSequences=0,stopPasses=0,stopRestores=0,driftCases=0;
foreach(var label in new[]{"Amber","Slate"})
{
    var doc=JsonDocument.Parse(Read(label)).RootElement;
    Check(!doc.GetProperty("finalLinked").GetBoolean(),"local source overclaim");
    var model=SourceCommonWalkProgram.Parse(doc.GetProperty("program"));
    float fwd=label=="Amber"?3:2.5f,back=label=="Amber"?-2.5f:-1.5f,friction=label=="Amber"?.82f:.91f;
    Check(model.Duration(20)==(label=="Amber"?5:6)&&model.Duration(21)==(label=="Amber"?6:5)&&
          model.LoopStartTick(20)==1&&model.LoopStartTick(21)==1,"walk AIR clock/loop");
    var stand=SourceCommonStateProgram.Parse(doc.GetProperty("standingProgram"));
    foreach(bool forward in new[]{false,true})
    foreach(int beats in new[]{1,4,12})
    {
        var walk=new SourceCommonWalkFrame(0,0,-model.Duration(0),0,true);
        for(int t=0;t<beats;t++)
        {
            var step=model.Execute(walk,!forward,forward);
            var movement=model.AdvanceStandPhysics(step,Bits(1));
            walk=step with{Time=t+1,VelocityX=movement.VelocityAfterX};
        }
        // Supply the host's release-to-0 event, then execute the actual
        // public 0 body and the separate unit-scale stand-physics phase.
        var f=new SourceCommonFrame(0,walk.Animation,walk.AnimTime,walk.VelocityX,0,true,true,0);
        float vx=BitConverter.UInt32BitsToSingle(walk.VelocityX);bool drift=false;
        for(int time=0;time<5;time++)
        {
            if(time==4||Math.Abs(vx)<2f)vx=0;
            var tick=stand.Execute(f);
            Check(tick.After.VelocityX==Bits(vx)&&tick.After.Animation==0&&tick.After.Control&&!tick.RequestedState.HasValue,"actual public stop controller");
            Check(stand.Execute(JsonSerializer.Deserialize<SourceCommonFrame>(JsonSerializer.Serialize(f)))==tick,"stop cursor restore");
            stopPasses++;stopRestores++;
            var motion=model.AdvanceStandPhysics(new(tick.After.Time,tick.After.Animation,tick.After.AnimTime,tick.After.VelocityX,tick.After.Control),Bits(1));
            Check(motion.LocalDisplacementX==Bits(vx),"residual position-before-friction");
            if(vx!=0)drift=true;
            vx*=friction;if(Math.Abs(vx)<1)vx=0;
            Check(motion.VelocityAfterX==Bits(vx),"stand stop physics drift");
            if(vx==0)break;
            f=tick.After with {Time=time+1,AnimTime=tick.After.AnimTime+1,VelocityX=motion.VelocityAfterX};
        }
        Check(vx==0,"stand cutoff did not retire walk momentum");
        stopSequences++;if(drift)driftCases++;
    }
    foreach(int anim in new[]{0,5,20,21})
    for(int clock=-model.Duration(anim);clock<=0;clock++)
    foreach(float prior in new[]{-4f,-1f,0f,1f,4f})
    foreach(bool control in new[]{false,true})
    for(int chord=0;chord<4;chord++)
    {
        bool holdBack=(chord&1)!=0,holdFwd=(chord&2)!=0;
        float expectedX=holdBack?back:holdFwd?fwd:prior;
        int target=expectedX>0?20:expectedX<0?21:anim;
        bool change=target!=anim&&(anim!=5||clock==0);
        var cursor=new SourceCommonWalkFrame(3,anim,clock,Bits(prior),control);
        var result=model.Execute(cursor,holdBack,holdFwd);
        Check(result.VelocityX==Bits(expectedX)&&result.Control==control&&result.Time==cursor.Time,"velocity/ctrl/time");
        Check(result.Animation==(change?target:anim)&&result.AnimTime==(change?-model.Duration(target):clock),"walk animation conditional");
        Check(model.Execute(JsonSerializer.Deserialize<SourceCommonWalkFrame>(JsonSerializer.Serialize(cursor)),holdBack,holdFwd)==result,"walk controller restore");
        passes++;restores++;if(change)switches++;
        if(anim==5&&clock<0&&expectedX!=0){Check(result.Animation==5,"AIR5 early visual switch");delayed++;}
        if(chord==0){Check(result.VelocityX==cursor.VelocityX,"implicit release stop");retained++;}
        float after=expectedX*friction;if(Math.Abs(after)<1)after=0;
        var motion=model.AdvanceStandPhysics(result,Bits(1));
        Check(motion.LocalDisplacementX==Bits(expectedX)&&motion.VelocityAfterX==Bits(after),"source position-before-friction/cutoff");
        physics++;
    }
}
void Reject(Action<JsonNode> edit)
{
    var j=JsonNode.Parse(Read("Amber"))!["program"]!;edit(j);
    try{SourceCommonWalkProgram.Parse(JsonDocument.Parse(j.ToJsonString()).RootElement);}
    catch(ArgumentException){rejects++;return;}
    throw new InvalidOperationException("tampered walk product admitted");
}
Reject(j=>j["state"]=21);
Reject(j=>j["control"]=true);
Reject(j=>j["constants"]!["velocity.walk.back.x"]=Bits(2));
Reject(j=>j["constants"]!["movement.stand.friction"]=0);
Reject(j=>j["animations"]![2]!["loopStart"]=9);
Reject(j=>j["instructions"]![0]![0]=76);
var m=SourceCommonWalkProgram.Parse(JsonDocument.Parse(Read("Amber")).RootElement.GetProperty("program"));
foreach(var bad in new[]{new SourceCommonWalkFrame(-1,20,-1,0,true),new SourceCommonWalkFrame(0,22,0,0,true),new SourceCommonWalkFrame(0,5,1,0,true),new SourceCommonWalkFrame(0,20,-1,0x7f800000,true)})
{
    try{m.Execute(bad,false,false);}
    catch(ArgumentException){rejects++;continue;}
    throw new InvalidOperationException("invalid walk cursor");
}
try{m.AdvanceStandPhysics(new SourceCommonWalkFrame(0,20,-1,Bits(1),true),Bits(.5f));throw new InvalidOperationException("unknown scale admitted");}
catch(ArgumentException){rejects++;}
Check(passes==1680&&restores==passes&&physics==passes&&rejects==11&&stopSequences==12&&stopPasses==stopRestores&&driftCases>0&&switches>0&&delayed>0&&retained>0,"incomplete walk matrix");
Console.WriteLine(JsonSerializer.Serialize(new{passes,restores,physics,switches,delayed,retained,rejects,stopSequences,stopPasses,stopRestores,driftCases}));
