using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
JsonElement Read(string label,string kind)=>JsonDocument.Parse(File.ReadAllText(Path.Combine(args[0],label+"."+kind+".json"))).RootElement;
uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);
int sequences=0,steps=0,restores=0,heldSteps=0,heldBeyondPrefix=0,returns=0,rejects=0,guardSteps=0,guardHitSteps=0,walkSteps=0;
foreach(var label in new[]{"KyoOrochiType","Krizalid"})
{
    var doc=Read(label,"ground");var p=doc.GetProperty("program");
    var durations=p.GetProperty("animations").EnumerateArray().ToDictionary(x=>x.GetProperty("action").GetInt32(),x=>x.GetProperty("durations").EnumerateArray().Select(y=>y.GetInt32()).ToArray());
    var m=SourceCommonGroundHitProgram.Parse(doc);
    foreach(bool c in new[]{false,true})
    foreach(int ground in new[]{1,2})
    foreach(int animType in new[]{0,1,2})
    foreach(int face in new[]{-1,1})
    foreach(int shake in new[]{0,3})
    {
        var f=m.Enter(c,new(ground,animType,0,face,5,Bits(.75f),Bits(.5f)));sequences++;
        int shakeAnim=(c?5020:ground==1?5000:5010)+animType;
        int recoverAnim=(c?5025:ground==1?5005:5015)+animType;
        int animation=c?11:0,clock=0,knock=0,active=0,writes=0;
        for(int t=0;t<95;t++)
        {
            bool paused=t%9==3,shakeOver=active>=shake,hitOver=shakeOver&&knock>=45;
            var obs=new SourceGroundHitObservation(paused,shakeOver,hitOver);
            var next=m.Step(f,obs);
            Check(next==m.Step(JsonSerializer.Deserialize<SourceGroundHitFrame>(JsonSerializer.Serialize(f)),obs),"actual product restore");
            steps++;restores++;
            if(paused){Check(next.After==f,"paused source body changed");continue;}
            int expectedWrites=0;
            if(f.State%2==0){animation=shakeAnim;clock=0;expectedWrites++;}
            if(shakeOver)
            {
                if(animation==shakeAnim&&clock==durations[shakeAnim].Sum())
                {animation=recoverAnim;clock=0;expectedWrites++;}
                knock++;
            }
            Check(next.AnimationWrites==expectedWrites&&next.After.Animation==animation,"actual recovery AIR transfer");
            writes+=expectedWrites;
            if(hitOver)
            {
                Check(next.ReturnState==(c?11:0)&&next.DefenceReset&&next.After.Control&&next.After.TerminalRequested,"actual recovery return request");
                returns++;break;
            }
            if(durations[animation][^1]==-1)
            {
                clock++;heldSteps++;
                if(clock>durations[animation].Where(d=>d>0).Sum()+1)heldBeyondPrefix++;
            }
            else clock=Math.Min(clock+1,durations[animation].Sum());
            Check(next.After.ControlTick==clock&&(next.After.VelocityX&0x7fffffffu)==0&&(next.LocalDisplacementX&0x7fffffffu)==0,"real AIR action clock");
            f=next.After;active++;
        }
        Check(writes>=2,"missing shake/recover transition");
    }
    void Reject(Action<JsonNode> edit)
    {
        var j=JsonNode.Parse(doc.GetRawText())!;edit(j);
        try{SourceCommonGroundHitProgram.Parse(JsonDocument.Parse(j.ToJsonString()).RootElement);}
        catch(ArgumentException){rejects++;return;}
        throw new Exception("bad held AIR contract admitted");
    }
    Reject(j=>j["program"]!.AsObject().Remove("animationSha256"));
    Reject(j=>j["program"]!["animationSha256"]=new string('0',64));
    Reject(j=>j["program"]!["animations"]![0]!["durations"]![0]=-1);
    var guard=SourceCommonGuardProgram.Parse(Read(label,"guard"));
    foreach(bool down in new[]{false,true})
    {
        var f=guard.Enter(down,true);bool returned=false;
        for(int t=0;t<120;t++)
        {
            var o=guard.Step(f,t<45,down,true);
            Check(o==guard.Step(JsonSerializer.Deserialize<SourceCommonGuardFrame>(JsonSerializer.Serialize(f)),t<45,down,true),"actual guard restore");
            guardSteps++;if(o.ReturnState.HasValue){Check(o.ReturnState==(down?11:0),"guard return");returned=true;break;}f=o.After;
        }
        Check(returned,"real guard cursor did not retire");
    }
    var gh=SourceCommonGuardHitProgram.Parse(Read(label,"guardHit"));
    foreach(bool down in new[]{false,true})
    {
        var f=gh.Enter(down,new(0,1,3,5,Bits(.75f),Bits(.5f)));
        for(int t=0;t<20;t++)
        {
            var o=new SourceCommonGuardHitObservation(false,t>=3,t==16,down);
            var b=gh.Step(f,o,Bits(1));
            Check(b==gh.Step(JsonSerializer.Deserialize<SourceCommonGuardHitFrame>(JsonSerializer.Serialize(f)),o,Bits(1)),"actual guard hit restore");guardHitSteps++;
            if(b.ReturnState.HasValue){Check(b.ReturnState==(down?131:130),"guard hit exit");break;}f=b.After;
        }
    }
}
var walkDoc=Read("KyoOrochiType","walk");var wp=walkDoc.GetProperty("program");var walk=SourceCommonWalkProgram.Parse(wp);
var stand=SourceCommonStateProgram.Parse(walkDoc.GetProperty("standingProgram"));
foreach(bool forward in new[]{false,true})for(int n=0;n<10;n++)
{
    var f=new SourceCommonWalkFrame(n,0,-walk.Duration(0),0,true);
    var s=walk.Execute(f,!forward,forward);
    var expected=wp.GetProperty("constants").GetProperty(forward?"velocity.walk.fwd.x":"velocity.walk.back.x").GetUInt32();
    Check(s.VelocityX==expected&&s.Animation==(forward?20:21),"actual owner walk");
    Check(s==walk.Execute(JsonSerializer.Deserialize<SourceCommonWalkFrame>(JsonSerializer.Serialize(f)),!forward,forward),"walk restore");walkSteps++;
}
Check(returns==sequences&&sequences==96&&heldBeyondPrefix>0&&rejects==6,"incomplete real source corpus");
Console.WriteLine(JsonSerializer.Serialize(new{sequences,steps,restores,heldSteps,heldBeyondPrefix,returns,rejects,guardSteps,guardHitSteps,walkSteps}));
