using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
string Read(string label)=>File.ReadAllText(Path.Combine(args[0],label+".json"));
int steps=0,restores=0,hops=0,airTicks=0,landings=0,landingTicks=0,returns=0,neutralTicks=0,ctrl2=0,dusts=0,crossings=0,overshoots=0,zeroLandings=0,loops=0,rejects=0;
foreach(var label in new[]{"Amber","Slate","AmberVariant","SlateVariant"})
{
    var model=SourceCommonBackdashProgram.Parse(JsonDocument.Parse(Read(label)).RootElement);
    bool amber=label.StartsWith("Amber"),variant=label.EndsWith("Variant");
    float vx0=amber?-6:-4.5f,vy0=amber?(variant?-2.75f:-3):(variant?-2.25f:-2),friction=amber?.75f:.5f;
    float gravity=variant?(amber?.75f:.375f):.5f,threshold=variant&&!amber?7:2;
    foreach(int sysvar in new[]{-1,0,1})
    {
        var f=model.Enter(sysvar);hops++;float vx=vx0,vy=vy0,y=0;
        int t=0;
        // Independent binary32 arithmetic oracle. A contact after physics
        // remains in State105 until its next positive-state controller.
        while(true)
        {
            bool contact=vy>0&&y>=0&&t>0;
            var step=model.Step(f,Bits(1));
            Check(step==model.Step(JsonSerializer.Deserialize<SourceCommonBackdashFrame>(JsonSerializer.Serialize(f)),Bits(1)),"air restore");
            steps++;restores++;
            if(contact)
            {
                Check(step.Entered106&&step.After is {State:106,Time:1,Animation:47,Control:false}&&
                      step.PositionYBeforePhysics==0&&step.LocalDisplacementY==0&&step.After.PositionY==0,"same-tick 106 body");
                float dx=Math.Abs(vx)<threshold?0:vx;
                Check(step.LocalDisplacementX==Bits(dx),"106 threshold before position");if(dx==0)zeroLandings++;
                vx=dx*friction;if(Math.Abs(vx)<1)vx=0;
                Check(step.After.VelocityX==Bits(vx),"106 friction");
                landings++;landingTicks++;f=step.After;break;
            }
            Check(!step.Entered106&&!step.Entered0&&step.Dust is null&&step.After.State==105,
                "premature native backdash transfer");
            Check(step.LocalDisplacementX==Bits(vx)&&step.LocalDisplacementY==Bits(vy)&&step.PositionYBeforePhysics==Bits(y),"air displacement");
            y+=vy;vy+=gravity;t++;
            Check(step.After.PositionY==Bits(y)&&step.After.VelocityY==Bits(vy)&&step.After.VelocityX==Bits(vx)&&step.After.Control==(t>=3),"native air physics/control");
            int total=model.AnimationDuration(105),draw=t<total?t:1+(t-total)%(total-1);
            Check(step.After.AnimationTick==draw,"105 AIR loop");
            if(t>=total&&draw==1)loops++;
            if(t==3)ctrl2++;
            if(y>=0&&vy>0){crossings++;if(y>0)overshoots++;}
            airTicks++;f=step.After;
        }
        Check(t==model.FlightTicks,"flight length drift");
        for(int local=1;local<=7;local++)
        {
            var step=model.Step(f,Bits(1));
            Check(step==model.Step(JsonSerializer.Deserialize<SourceCommonBackdashFrame>(JsonSerializer.Serialize(f)),Bits(1)),"landing restore");
            steps++;restores++;
            float dx=Math.Abs(vx)<threshold?0:vx;
            Check(step.LocalDisplacementX==Bits(dx)&&step.LocalDisplacementY==0,"landing displacement/threshold");
            vx=dx*friction;if(Math.Abs(vx)<1)vx=0;
            Check(step.After.VelocityX==Bits(vx)&&step.After.PositionY==0&&step.After.SystemVariable1==sysvar,"landing physics/owner");
            if(local==2)
            {Check(step.Dust==new SourceCommonDustRequest(106,2,0,0,1),"dust request timing");dusts++;}
            else Check(step.Dust is null,"repeated dust request");
            if(local==7)
            {Check(step.Entered0&&step.After is {State:0,Time:1,Animation:0,Control:true},"same-tick 0 return");returns++;}
            else{Check(step.After.State==106&&step.After.Time==local+1&&!step.After.Control,"landing lock");landingTicks++;}
            f=step.After;
        }
        for(int local=1;local<=6;local++)
        {
            var step=model.Step(f,Bits(1));
            Check(step==model.Step(JsonSerializer.Deserialize<SourceCommonBackdashFrame>(JsonSerializer.Serialize(f)),Bits(1)),"neutral restore");
            steps++;restores++;neutralTicks++;
            float dx=local==4||Math.Abs(vx)<threshold?0:vx;
            Check(step.LocalDisplacementX==Bits(dx)&&step.Dust is null&&step.After.State==0&&step.After.Control,"public0 cutoff");
            vx=dx*friction;if(Math.Abs(vx)<1)vx=0;
            Check(step.After.VelocityX==Bits(vx),"post-return friction");f=step.After;
        }
        Check(f.VelocityX==0,"backdash residual not stopped");
    }
}
void Reject(Action<JsonNode> edit){var j=JsonNode.Parse(Read("Amber"))!;edit(j);try{SourceCommonBackdashProgram.Parse(JsonDocument.Parse(j.ToJsonString()).RootElement);}catch(ArgumentException){rejects++;return;}throw new InvalidOperationException("tampered backdash product accepted");}
Reject(j=>j["finalLinked"]=true);
Reject(j=>j["dependencies"]![0]!["target"]=52);
Reject(j=>j["program"]!["states"]![1]!["control"]=true);
Reject(j=>j["program"]!["constants"]!["velocity.run.back.y"]=0);
Reject(j=>j["program"]!["animations"]![0]!["loopStart"]=99);
Reject(j=>j["program"]!["states"]![1]!["instructions"]![0]![0]=206);
Reject(j=>j["program"]!["movement"]!["yaccel"]=Bits(1));
var m=SourceCommonBackdashProgram.Parse(JsonDocument.Parse(Read("Amber")).RootElement);var flight=m.Step(m.Enter(),Bits(1)).After;
void RejectCursor(Action action){try{action();}catch(ArgumentException){rejects++;return;}throw new InvalidOperationException("tampered backdash cursor accepted");}
RejectCursor(()=>m.Step(flight with{Control=true},Bits(1)));
RejectCursor(()=>m.Step(flight with{PositionY=0},Bits(1)));
RejectCursor(()=>m.Step(flight with{VelocityX=0},Bits(1)));
RejectCursor(()=>m.Step(flight,Bits(.5f)));
var land=flight;while(land.State==105)land=m.Step(land,Bits(1)).After;
RejectCursor(()=>m.Step(land with{Time=9},Bits(1)));
RejectCursor(()=>m.Step(land with{VelocityY=Bits(1)},Bits(1)));
Check(hops==12&&landings==12&&returns==12&&dusts==12&&crossings==12&&ctrl2==12&&landingTicks==84&&neutralTicks==72&&overshoots>0&&zeroLandings==3&&steps==restores&&rejects==13&&loops>0,"incomplete backdash matrix");
Console.WriteLine(JsonSerializer.Serialize(new{steps,restores,hops,airTicks,landings,landingTicks,returns,neutralTicks,ctrl2,dusts,crossings,overshoots,zeroLandings,loops,rejects}));
