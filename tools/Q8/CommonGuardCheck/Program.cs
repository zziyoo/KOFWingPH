using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
string Read(string label)=>File.ReadAllText(Path.Combine(args[0],label+".json"));
int steps=0,restores=0,sequences=0,held=0,high=0,low=0,abort=0,doubleTransfers=0,standReturns=0,crouchReturns=0,rejects=0,latePose=0;
foreach(var label in new[]{"Amber","Slate"})
{
    var model=SourceCommonGuardProgram.Parse(JsonDocument.Parse(Read(label)).RootElement);
    foreach(bool priorCrouch in new[]{false,true})
    foreach(bool ctrl in new[]{false,true})
    foreach(bool startDown in new[]{false,true})
    foreach(int scenario in Enumerable.Range(0,6))
    {
        var f=model.Enter(priorCrouch,ctrl);sequences++;
        // Independent source-order oracle: start selection, high/low
        // switches, then stop; after an own ChangeState old tail is gone.
        var pose=priorCrouch?"C":"S";int state=120,time=0,anim=priorCrouch?11:0,clock=0;
        bool control=ctrl,finished=false;
        int startTotal=model.Duration(startDown?121:120);
        for(int t=0;t<30&&!finished;t++)
        {
            bool down=t==0?startDown:scenario==0?startDown:
                scenario==1?t%2==0:scenario==2?!startDown:scenario==3?t<startTotal:
                scenario==4?t>=startTotal:!startDown;
            bool back=scenario switch{0=>t<12,1=>t<14,2=>t!=1,3=>t<startTotal,4=>t<startTotal+4,_=>true};
            bool dist=scenario==5?t<startTotal+1:scenario==3?t<startTotal:true;
            if(scenario==2&&t>1)back=true; // no re-entry after release in this positive body scope
            int? a=null,b=null,returnState=null;
            void Transfer(int n)
            {
                if(a is null)a=n;else b=n;
                state=n;time=0;
                if(n is 130 or 131)pose=n==130?"S":"C";if(n==140)control=true;
            }
            for(int pass=0;pass<3;pass++)
            {
                if(state is 120 or 140)
                {
                    pose=down?"C":"S";
                    if(time==0){anim=state+(pose=="C"?1:0);clock=0;}
                }
                if(state==120&&clock==model.Duration(anim)){Transfer(pose=="C"?131:130);continue;}
                if(state==130)
                {
                    if(anim!=130){anim=130;clock=0;}
                    if(down){Transfer(131);continue;}
                }
                else if(state==131)
                {
                    if(anim!=131){anim=131;clock=0;}
                    if(!down){Transfer(130);continue;}
                }
                if(state!=140&&(!back||!dist)){Transfer(140);continue;}
                break;
            }
            if(state==140&&time==model.Duration(anim)){returnState=pose=="C"?11:0;finished=true;}
            else{time++;clock=Math.Min(clock+1,model.Duration(anim));}
            var expected=new SourceCommonGuardStep(new(state,time,pose,pose,anim,clock,control,finished),a,b,returnState);
            var actual=model.Step(f,back,down,dist);
            Check(actual==expected,$"guard source order {label}/{scenario}/{t} expected {expected} got {actual}");
            Check(actual==model.Step(JsonSerializer.Deserialize<SourceCommonGuardFrame>(JsonSerializer.Serialize(f)),back,down,dist),"guard cursor restore");
            steps++;restores++;
            if(actual.After.State is 130 or 131&&actual.After.ControlTick==model.Duration(actual.After.Animation))held++;
            if(a==130||b==130)high++;
            if(a==131||b==131)low++;
            if(a==140&&f.State==120)abort++;
            if(b.HasValue)doubleTransfers++;
            if(state==140&&anim!=(pose=="C"?141:140))latePose++;
            if(returnState==0)standReturns++;if(returnState==11)crouchReturns++;
            f=actual.After;
        }
        Check(finished,"guard scenario did not return");
    }
}
void Reject(Action<JsonNode> edit){var j=JsonNode.Parse(Read("Amber"))!;edit(j);try{SourceCommonGuardProgram.Parse(JsonDocument.Parse(j.ToJsonString()).RootElement);}catch(ArgumentException){rejects++;return;}throw new InvalidOperationException("tampered guard product accepted");}
Reject(j=>j["finalLinked"]=true);
Reject(j=>j["program"]!["bytecodeSha256"]="bad");
Reject(j=>j["program"]!["functions"]![0]!["name"]="fake");
Reject(j=>j["program"]!["states"]![0]!["instructions"]![0]![2]="IkSys_StopGuarding");
Reject(j=>j["program"]!["states"]![3]!["control"]=false);
Reject(j=>j["program"]!["animations"]![2]!["durations"]![1]=2);
var m=SourceCommonGuardProgram.Parse(JsonDocument.Parse(Read("Amber")).RootElement);
var start=m.Step(m.Enter(false,true),true,false,true).After;
void RejectCursor(SourceCommonGuardFrame f){try{m.Step(f,true,false,true);}catch(ArgumentException){rejects++;return;}throw new InvalidOperationException("bad guard cursor accepted");}
RejectCursor(start with{Physics="A"});
RejectCursor(start with{ControlTick=0});
RejectCursor(start with{State=131});
RejectCursor(start with{TerminalRequested=true});
Check(sequences==96&&steps==restores&&standReturns+crouchReturns==96&&held>0&&high>0&&low>0&&abort>0&&doubleTransfers>0&&latePose>0&&rejects==10,"incomplete guard matrix");
Console.WriteLine(JsonSerializer.Serialize(new{steps,restores,sequences,held,high,low,abort,doubleTransfers,standReturns,crouchReturns,rejects,latePose}));
