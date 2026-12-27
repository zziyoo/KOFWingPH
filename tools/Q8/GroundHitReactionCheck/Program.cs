using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
string Read(string id)=>File.ReadAllText(Path.Combine(args[0],id,"out","fighter.json"));
var actors=new[]{"Amber","Slate"}.Select(id=>FighterDataLoader.LoadDocument(Read(id),id).Definition).ToArray();
int contacts=0,paid=0,restores=0,returns=0,steps=0,attacks=0,rejects=0;
for(int first=0;first<2;first++)
for(int seat=0;seat<2;seat++)
for(int variant=0;variant<2;variant++)
for(int cap=0;cap<2;cap++)
{
    int other=1-seat,id=first^other;
    var a=actors[id];int damage=a.Moves[0].Attacks[0].Damage;
    int power=cap==0?0:FighterState.MaxPower-2;
    BattleSimulation Make()=>new(new FightRoster(actors[first],actors[1-first]),new StageDefinition(-640,640,0,1));
    var sim=Make();var state=new BattleState(0,[FighterState.Create(0,1000,-20,Facing.Right) with{Power=power},FighterState.Create(1,1000,20,Facing.Left) with{Power=power}],BattleState.CurrentStateVersion);
    bool contacted=false,returned=false;
    int b=0,contactFrame=-1;
    for(int t=0;t<70;t++)
    {
        var bits=variant==1&&t>=1?InputBits.Down:0;
        var atk=t==5?a.Commands[0].RequiredButtons:0;
        if(returned&&++b==2)bits|=actors[first^seat].Commands[0].RequiredButtons;
        var input=new FrameInput(t,seat==0?bits:atk,seat==1?bits:atk);
        var bytes=BattleCheckpoint.Write(state);
        var result=sim.Step(state,input);
        var replay=Make().Step(BattleCheckpoint.Read(bytes),input);
        Check(BattleCheckpoint.Write(result.State).AsSpan().SequenceEqual(BattleCheckpoint.Write(replay.State))&&result.Events.SequenceEqual(replay.Events),"restore drift");
        restores++;steps++;
        var f=result.State.Fighter(seat);var enemy=result.State.Fighter(other);
        if(!contacted&&f.SourceGroundHitReaction is {} p)
        {
            Check(p.Clock.ActiveTicks==0&&p.Clock.Hit==13&&p.Clock.Shake==(id==0?3:0)&&p.Clock.Reaction.State==(variant==0?5000:5010),"entry clocks");
            Check(f.Health==1000&&f.Power==power&&enemy.Power==power&&f.HitstopRemainingFrames==0&&enemy.HitstopRemainingFrames==(id==0?2:0),"contact paid prematurely");
            Check(result.Events.Count(e=>e.Type==BattleEventType.Hit&&e.Amount==0)==1,"contact event");
            Check(p.Payment.Damage==damage&&p.HitDefSite==0,"payment ownership");
            contacted=true;contacts++;contactFrame=t;
            void Reject(Action<JsonNode> edit)
            {
                var j=JsonNode.Parse(BattleCheckpoint.Write(result.State))!;edit(j);
                try
                {
                    var restored=BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(j.ToJsonString()));
                    Make().Step(restored,new FrameInput(restored.Frame,seat==0?bits:0,seat==1?bits:0));
                }
                catch(ArgumentException){rejects++;return;}
                catch(System.Text.Json.JsonException){rejects++;return;}
                catch(InvalidOperationException){rejects++;return;}
                throw new Exception("tampered ordinary snapshot accepted");
            }
            JsonNode P(JsonNode j)=>j["Fighters"]![seat]!["State"]!["SourceGroundHitReaction"]!;
            Check(JsonNode.Parse(BattleCheckpoint.Write(result.State))!["RootSchema"]!.GetValue<string>()=="Q38/C/SourceGroundHitReaction","root tag");
            Reject(j=>j.AsObject().Remove("RootSchema"));
            Reject(j=>j["Fighters"]![seat]!["State"]!.AsObject().Remove("SourceGroundHitReaction"));
            Reject(j=>P(j)["Clock"]!["Hit"]=14);
            Reject(j=>P(j)["Clock"]!["Owner"]=new string('0',64));
            Reject(j=>P(j)["Payment"]!["Damage"]=damage+1);
            Reject(j=>P(j)["HitDefSite"]=1);
            Reject(j=>P(j)["ContactFrame"]=t+1);
            try{Make().Step(result.State,new FrameInput(result.State.Frame,seat==0?InputBits.LightPunch:0,seat==1?InputBits.LightPunch:0));throw new Exception("unproved continuation input");}
            catch(ArgumentException){rejects++;}
        }
        else if(contacted&&!returned)
        {
            Check(f.Health==1000-damage&&f.Power==Math.Min(FighterState.MaxPower,power+5)&&enemy.Power==Math.Min(FighterState.MaxPower,power+10),"paid state");
            if(state.Fighter(seat).SourceGroundHitReaction?.Clock.ActiveTicks==0)
            {Check(result.Events.Count(e=>e.Type==BattleEventType.SourceGroundHitDamage&&e.Amount==damage)==1,"debit event");paid++;}
            else Check(!result.Events.Any(e=>e.Type==BattleEventType.SourceGroundHitDamage),"duplicate payment");
            int n=t-contactFrame;
            int shake=id==0?3:0;
            if(f.SourceGroundHitReaction is {} q)
            {
                int expectedHit=Math.Max(-1,13-Math.Max(0,n-Math.Max(0,shake-1)));
                Check(q.Clock.ActiveTicks==n&&q.Clock.Shake==Math.Max(0,shake-n)&&q.Clock.Hit==expectedHit&&
                    enemy.HitstopRemainingFrames==Math.Max(0,(id==0?2:0)-n),"native phase drift");
                if(n>shake)Check(q.Clock.Reaction.State==(variant==0?5001:5011),"native knockback transfer");
            }
            if(f.SourceGroundHitReaction is null)
            {
                Check(f.SourceNeutral?.State==(variant==0?0:11)&&f.SourceNeutral.Ticks==1&&f.StunRemainingFrames==0,"source return");
                returned=true;returns++;
            }
            else Check(f.LogicState==FighterLogicState.Hitstun&&f.HitstopRemainingFrames==0,"legacy hurt cursor");
        }
        else if(returned&&f.MoveId!=null){attacks++;break;}
        state=result.State;
    }
    Check(returned,"never returned");
}
Check(contacts==16&&paid==16&&returns==16&&attacks==16&&rejects==128,"counts");
Console.WriteLine($"contacts={contacts} paid={paid} returns={returns} attacks={attacks} steps={steps} restores={restores} rejects={rejects}");
