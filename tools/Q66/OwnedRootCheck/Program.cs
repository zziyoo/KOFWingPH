using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

static void Check(bool condition,string why) { if(!condition)throw new Exception(why); }
static uint Bits(float n)=>BitConverter.SingleToUInt32Bits(n);
if(args.Length!=3)throw new ArgumentException("OwnedRootCheck PRIVATE_OUT KYO_WALK KRIZ_WALK");
var globals=File.ReadAllBytes(Path.Combine(args[0],"root.json"));
var motion=File.ReadAllBytes(Path.Combine(args[0],"motion.json"));
var owned=SourceActualNeutralProgram.ParseOwned(globals,motion);
var files=args.Skip(1).Select(File.ReadAllBytes).ToArray();
Check(files.Select(data=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data)).ToLowerInvariant())
    .SequenceEqual(new[]{"f044ffc41f7cb13e862a2ee1904e86069a85f53f996fafe516743d37a87e3a14",
                          "9c4aaa5d97547bd49f21d8b678f5b22d1395bfbde07bf0a6fb91d03a3a05948e"}),"Q58 original fingerprints");
var peers=files.Select(data=>SourceActualNeutralProgram.Parse(JsonDocument.Parse(data).RootElement)).ToArray();
var stage=new StageDefinition(-600,600,0,60);
BattleSimulation Mirror()=>BattleSimulation.ForActualNeutral(owned,stage);
int[] Bank(int owner)
{
    var vars=new int[60];
    if(owner==1){vars[5]=6;vars[7]=9;vars[8]=vars[9]=vars[11]=vars[12]=1;}
    return vars;
}
int rejected=0;
void Reject(Action candidate,string name)
{
    try {candidate();}
    catch(Exception e) when(e is ArgumentException or JsonException or InvalidDataException){rejected++;return;}
    throw new Exception("Admitted "+name);
}

long randomDraws=0,guardFields=0,globalVisits=0,displayVisits=0,effects=0,displayFired=0;
int steps=0,restores=0,mirror=0,mixed=0,ownedTicks=0,peerWalking=0,walking=0,idles=0,releases=0;
int reversals=0,births=0,spawns=0,updates=0,stopRequests=0,sessionCount=0,displayFlags=0;
for(int opponent=-1;opponent<2;opponent++)
for(int side=0;side<(opponent<0?1:2);side++)
foreach(int seed in new[]{1,2,99,1234567})
{
    bool same=opponent<0;
    bool IsOwned(int seat)=>same||seat==side;
    BattleSimulation Make(bool reload=false)
    {
        var local=reload?SourceActualNeutralProgram.ParseOwned(globals,motion):owned;
        if(same)return BattleSimulation.ForActualNeutral(local,stage);
        return side==0?BattleSimulation.ForActualMixedNeutral(local,peers[opponent],stage)
                      :BattleSimulation.ForActualMixedNeutral(peers[opponent],local,stage);
    }
    var simulation=Make();
    var state=simulation.CreateActualNeutralStart(-240,240,seed,Bank(side==0?-1:opponent),Bank(side==1?-1:opponent));
    var rng=new SourceRandomFrame(SourceRandomState.Begin(seed));
    int[] age=[0,0],time=[0,0],prev=[0,0];
    float[] x=[-240,240];
    sessionCount++;
    int limit=same?600:112;
    for(int t=0;t<limit;t++)
    {
        int Direction(int seat)
        {
            if(same)
            {
                // Directly reverse without re-entering 20. Cross both walk
                // loops and the idle loop; the two sides use different phases.
                int frame=t-seat*2;
                return frame is >=3 and <57?1:frame is >=57 and <121?-1:0;
            }
            if(t<3||t>=96)return 0;
            return ((t+seat*2)%28) switch{>=4 and <9=>1,>=17 and <22=>-1,_=>0};
        }
        InputBits Raw(int seat)=>Direction(seat)==0?0:(Direction(seat)==1)==(seat==0)?InputBits.Right:InputBits.Left;
        var input=new FrameInput(t,Raw(0),Raw(1));
        var before=BattleCheckpoint.Write(state);
        var step=simulation.Step(state,input);
        var replay=Make(t is 0 or 1).Step(BattleCheckpoint.Read(before),input);
        var after=BattleCheckpoint.Write(step.State);
        Check(after.SequenceEqual(BattleCheckpoint.Write(replay.State))&&step.Events.SequenceEqual(replay.Events),"restore state/events");
        Check(before.SequenceEqual(BattleCheckpoint.Write(state)),"prior mutated");
        if(t<2)Check(JsonNode.Parse(after)!["RootSchema"]!.GetValue<string>()==
            (same?"Q66/C/ActualOwnedRoot":"Q66/C/ActualOwnedMixed"),"schema");
        steps++;restores++;
        int draws=2;
        if(same)mirror++;
        else
        {
            mixed++;
            var peer=state.Fighter(1-side).SourceActualNeutralHost!.Root;
            int clock=peer.State==(Direction(1-side)==0?0:20)?peer.Time:0;
            draws=1+(opponent==0?(clock==1?28:27):(clock==1?3:1));
        }
        randomDraws+=draws;
        int firstDraw=rng.Next(),lastDraw=firstDraw;
        for(int i=1;i<draws;i++)lastDraw=rng.Next();
        Check(step.OwnedSchedule is {} schedule && schedule.Count==(same?2:1) &&
              schedule.SequenceEqual(replay.OwnedSchedule!),"restored negative state schedule");
        Check(step.State.SourceRandom==rng.State,"match RNG count or seed mismatch");
        var events=step.Events;
        // The action queue runs the two existing roots, then the display
        // children in seat order. Neither inline nor one frame late.
        int firstChild=events.ToList().FindIndex(e=>e.MoveId=="source-state-8000");
        Check(firstChild>0 && events.Skip(firstChild).All(e=>e.MoveId=="source-state-8000") &&
              events.Skip(firstChild).Select(e=>e.SourceFighterId).SequenceEqual(
                  events.Skip(firstChild).Select(e=>e.SourceFighterId).Order()),"root/child queue");
        for(int seat=0;seat<2;seat++)
        {
            var fighter=step.State.Fighter(seat);
            var root=fighter.SourceActualNeutralHost!.Root;
            int dir=Direction(seat);
            if(!IsOwned(seat))
            {
                Check(root.Owned==null&&root.State==(dir==0?0:20),"peer movement or ownership");
                if(dir!=0)peerWalking++;
                continue;
            }
            var prior=state.Fighter(seat).SourceActualNeutralHost!.Root;
            var o=root.Owned!;
            var observed=step.OwnedSchedule!.Single(c=>c.Seat==seat);
            int roll=seat==0?firstDraw:lastDraw;
            int reads=420+2*(t%2==0?1:0)+2*(roll%2);
            Check(observed.MinusThree==117 && observed.MinusTwo==88 && observed.MinusOne==42 &&
                observed.RandomSite==713 && observed.RandomValue==roll &&
                observed.Effects==(t==0?8:7) && observed.GuardFields==reads,
                $"global schedule t={t} expected {reads} fields and roll {roll}, got {observed}");
            Check(observed.PreparedState==root.State && observed.PreparedTime+1==root.Time &&
                observed.PriorVelocity==prior.VelocityX,"premature StateDef reset");
            Check(observed.DisplayVisits==69 && observed.DisplayFired==(t==0?31:29) &&
                observed.DisplaySlot==2+(same?seat:0) && observed.Newborn==(t==0),"display queue coverage");
            guardFields+=observed.GuardFields;
            globalVisits+=observed.MinusThree+observed.MinusTwo+observed.MinusOne;
            displayVisits+=observed.DisplayVisits;
            displayFired+=observed.DisplayFired;
            effects+=observed.Effects;
            int facing=seat==0?1:-1;
            int anim=dir==0?0:dir==1?20:21;
            int duration=dir==0?103:dir==1?48:56;
            int expectedState=dir==0?0:20;
            if((prev[seat]==0)!=(dir==0))time[seat]=0;
            if(prev[seat]!=dir)age[seat]=0;
            if(prev[seat]!=0 && dir==0)
            {
                Check(prior.VelocityX!=0 && root.VelocityX==0 && prior.PositionX==root.PositionX &&
                    root.PreviousState==20 && root.Time==1,"release header velocity");
                releases++;
            }
            if(prev[seat]*dir<0){Check(root.Time>1 && root.AirTime==1,"direct reversal re-entered");reversals++;}
            prev[seat]=dir;
            float speed=dir*3.08203125f;
            x[seat]+=speed*facing;
            time[seat]++;age[seat]++;
            Check(root.Facing==facing && root.State==expectedState && root.Time==time[seat] &&
                root.Animation==anim && root.AirTime==(age[seat]-1)%duration+1 && o.DirectionAge==age[seat] &&
                root.PositionX==Bits(x[seat]) && root.VelocityX==Bits(speed*.85f),"owned motion/clock");
            Check(fighter.MaxHealth==1500 && fighter.Health==1500 && fighter.Power==0 &&
                root.Variables[8]==1 && root.Variables.Where((_,i)=>i!=8).All(v=>v==0) &&
                o.Float1==Bits(1) && o.CustomDefense==Bits(1) && o.DefenseMulDelay && o.NoAirGuard && o.NoJuggleCheck,"ordered globals");
            int id=4000+100*seat;
            Check(prior.Owned!.HelperTime==t && prior.Owned.HelperId==(t==0?0:8000) &&
                  o.Ticks==t+1 && o.HelperTime==t+1 && o.HelperId==8000 &&
                  o.DisplayIds.SequenceEqual(new[]{id,id+2}),"child or explod persistence");
            var requests=events.Where(e=>e.SourceFighterId==seat).ToArray();
            Check(requests.All(e=>e.Type==BattleEventType.SourceActualAuxRequested && e.Frame==t &&
                e.TargetFighterId==seat) && requests[0].MoveId=="source-state--2" &&
                requests.Length==(t==0?6:3),"extra or missing effect");
            var expected=new List<ActualSourceAuxCue>{new("stopsnd",707,30,0,0,0)};
            if(t==0)
            {
                Check(prior.Owned.CustomDefense==Bits(1) && !prior.Owned.DefenseMulDelay,"initial defence");
                Check(requests[1].MoveId=="source-state--2" && prior.Owned.DisplayIds.Count==0,"creation slot");
                expected.Add(new("helper",743,8000,0,0,0));
                births++;
            }
            expected.Add(new("assertspecial",14,1,1,0,0));
            if(t==0)
            {
                expected.Add(new("explod",seat==0?20:41,id,id,5*facing,45));
                expected.Add(new("explod",seat==0?130:150,id+2,id+2,24*facing,51));
                spawns+=2;
            }
            expected.Add(new("modifyexplod",seat==0?184:190,id+2,0,1,0));
            Check(requests.Select(e=>e.ActualAux!.Value).SequenceEqual(expected),"exact display, sound and birth requests");
            updates++;stopRequests++;displayFlags++;ownedTicks++;
            if(dir==0)idles++;else walking++;
        }
        state=step.State;
    }
    Check(rng.State.Draws==(same?1200:opponent==0?3151:254),"source RNG lane");
    Reject(()=>simulation.Step(state,FrameInput.Empty(limit)),"frame scope");
}
Check(births==24&&spawns==2*births&&peerWalking>0&&releases>0&&reversals==8&&steps==restores,"scenario coverage");
var solo=Mirror();
var init=solo.CreateActualNeutralStart(-150,150,77,Bank(-1),Bank(-1));
var started=solo.Step(init,new(0,InputBits.Right,InputBits.Left)).State;
var released=solo.Step(started,FrameInput.Empty(1)).State;
var unaltered=BattleCheckpoint.Write(released);
Reject(()=>SourceActualNeutralProgram.ParseOwned([..globals,32],motion),"unrecognized source modification");
Reject(()=>SourceActualNeutralProgram.ParseOwned(globals,[..motion,32]),"unrecognized common modification");
Reject(()=>SourceActualNeutralProgram.ParseOwned(globals,File.ReadAllBytes(args[1])),"common library substitution");
Reject(()=>BattleSimulation.ForActualMixedNeutral(owned,owned,stage),"same owner mixed");
Reject(()=>BattleSimulation.ForActualMixedWhiff(owned,peers[0],stage),"borrowed attacks");
Reject(()=>BattleSimulation.ForActualMixedNeutral(owned,peers[0],stage).Step(init,FrameInput.Empty(0)),"cross-host reuse");
Reject(()=>owned.Step(new(owned.Enter(1,-220,Bank(-1)),owned.Enter(-1,220,Bank(-1)),
    SourceRandomState.Begin(1),0),[],[]),"bypass physical host");
foreach(int slot in new[]{2,10,12,13,14,57,58,59})
{
    var bank=Bank(-1);bank[slot]=1;
    Reject(()=>solo.CreateActualNeutralStart(-150,150,17,bank,Bank(-1)),"initial bank");
}
foreach(var raw in new[]{InputBits.Up,InputBits.Down,InputBits.LightPunch,InputBits.HeavyKick,
    InputBits.Left|InputBits.Right,InputBits.Right|InputBits.LightKick})
    Reject(()=>solo.Step(released,new(2,raw,0)),"unlinked action");
Reject(()=>solo.Step(released,new(2,InputBits.Right,0)),"unlinked double forward");
Reject(()=>solo.Step(released,new(2,0,InputBits.Left)),"opponent double forward");
Reject(()=>solo.Step(released,FrameInput.Empty(3)),"bad frame");
var retreat=solo.Step(init,new(0,InputBits.Left,InputBits.Right)).State;
var wait=solo.Step(retreat,FrameInput.Empty(1)).State;
Reject(()=>solo.Step(wait,new(2,0,InputBits.Right)),"unlinked double back");
var wall=solo.CreateActualNeutralStart(-584,150,1,Bank(-1),Bank(-1));
Reject(()=>solo.Step(wall,new(0,InputBits.Left,0)),"wall");
var near=solo.CreateActualNeutralStart(-40,40,1,Bank(-1),Bank(-1));
Reject(()=>solo.Step(near,new(0,InputBits.Right,InputBits.Left)),"contact");
Check(unaltered.SequenceEqual(BattleCheckpoint.Write(released)),"failed transaction mutated the input");

static JsonNode Host(JsonNode tree,int i=0)=>tree["Fighters"]![i]!["State"]!["SourceActualNeutralHost"]!;
static JsonNode Root(JsonNode tree)=>Host(tree)["Root"]!;
static JsonNode Child(JsonNode tree)=>Root(tree)["Owned"]!;
void Forged(BattleState source, Action<JsonNode> corrupt,string why)
{
    var node=JsonNode.Parse(BattleCheckpoint.Write(source))!;
    corrupt(node);
    Reject(()=>solo.Step(BattleCheckpoint.Read(JsonSerializer.SerializeToUtf8Bytes(node)),FrameInput.Empty(source.Frame)),why);
}
Forged(init,j=>Child(j)["HelperId"]=8000,"pre-birth helper injection");
Forged(init,j=>Root(j)["Owned"]=null,"removed global bank");
Forged(started,j=>Child(j)["DisplayIds"]=new JsonArray(),"lost persistent IDs");
Forged(started,j=>Child(j)["DisplayIds"]=Host(j,1)["Root"]!["Owned"]!["DisplayIds"]!.DeepClone(),"borrowed display ids");
Forged(started,j=>Child(j)["HelperTime"]=0,"rewind birth");
Forged(started,j=>Child(j)["HelperId"]=15000,"wrong helper");
Forged(started,j=>Child(j)["Float1"]=0,"lost float write");
Forged(started,j=>Child(j)["NoAirGuard"]=false,"lost assertion");
Forged(started,j=>Child(j)["NoJuggleCheck"]=false,"lost juggle flag");
Forged(started,j=>Child(j)["CustomDefense"]=0,"bad multiplier");
Forged(started,j=>Child(j)["OtherDraws"]=0,"random provenance");
Forged(started,j=>Root(j)["Variables"]![8]=0,"lost enemy-facing result");
Forged(started,j=>Root(j)["Variables"]![59]=1,"AI bank");
Forged(started,j=>Root(j)["AirTime"]=0,"missing AIR step");
Forged(started,j=>Root(j)["VelocityX"]=0,"wrong residual motion");
Forged(started,j=>Root(j)["Owner"]=new string('A',64),"rebound program");
Forged(started,j=>j["RootSchema"]="Q41/C/ActualNeutralHost","legacy envelope");
Forged(started,j=>j["SourceRandom"]!["Seed"]=1,"random seed");
Forged(released,j=>Host(j)["LastForwardFrame"]=-1,"drop previous press");
Forged(released,j=>Child(j)["RecentDirections"]=0,"drop direction history");
Forged(released,j=>Root(j)["PreviousState"]=0,"invent standing birth");
Forged(released,j=>Root(j)["Owned"]=null,"unlinked state");
Forged(started,j=>Child(j)["DefenseMulDelay"]=false,"lost on-hit restriction");
var held=solo.Step(started,new(1,InputBits.Right,0)).State;
held=solo.Step(held,new(2,InputBits.Right,0)).State;
Forged(held,j=>Child(j)["RecentDirections"]=17,"fabricated intermediate release");
var mixedHost=BattleSimulation.ForActualMixedNeutral(owned,peers[0],stage);
var mixedInit=mixedHost.CreateActualNeutralStart(-220,220,77,Bank(-1),Bank(0));
var mixedFirst=mixedHost.Step(mixedInit,FrameInput.Empty(0)).State;
Reject(()=>BattleCheckpoint.Write(mixedFirst with{SourceRandom=started.SourceRandom}),"wrong mixed draw ledger");
Check(randomDraws==32040,"RNG coverage");

Console.WriteLine(JsonSerializer.Serialize(new {sessionCount,steps,restores,mirror,mixed,randomDraws,ownedTicks,peerWalking,
    globalVisits,guardFields,effects,displayVisits,displayFired,walking,idles,releases,reversals,
    births,spawns,updates,displayFlags,stopRequests,rejected}));
