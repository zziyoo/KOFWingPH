using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
string[] names=["battle","root","motion","mixed","peer","session","roll","match","knockout","victory","jump","air","owned_ko","peer_victory","commands","normals","crouch"];
var f=names.Select(n=>File.ReadAllBytes(Path.Combine(args[0],n+".json"))).ToArray();
var extended=File.ReadAllBytes(args[1]);
SourceActualNeutralProgram Load(bool use)=>SourceActualNeutralProgram.ParseGroundNormalSession(
    f[0],f[1],f[2],f[3],f[4],f[5],f[6],f[7],f[8],f[9],f[10],f[11],f[12],f[13],f[14],f[15],f[16],
    multiWhiff:use?extended:null);
var stage=new StageDefinition(-160,160,0,0);
BattleSimulation Host(int z,bool use=true)=>BattleSimulation.ForMixedOwnedBattle(Load(use),z,stage);
void Require(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
int routes=0,restores=0,rejects=0,entries=0,activations=0;
void Reject(Action action){try{action();}catch(ArgumentException){rejects++;return;}throw new InvalidDataException("Expected scope refusal");}
foreach(var z in new[]{0,1})
foreach(var face in new[]{1,-1})
foreach(var seed in new[]{1,191702})
foreach(var gap in new[]{138,160,180,200})
{
    var sim=Host(z);var replay=Host(z);var legacy=Host(z,false);
    int peer=1-z;
    var state=sim.CreateOwnedBattleStart(-gap/2f*face,gap/2f*face,seed);
    var old=legacy.CreateOwnedBattleStart(-gap/2f*face,gap/2f*face,seed);
    var initial=state;
    Reject(()=>legacy.Step(initial,FrameInput.Empty(0)));
    Reject(()=>sim.Step(old,FrameInput.Empty(0)));
    var hits=new List<int>();int current=-1;int starts=0,returns=0;
    for(int tick=0;tick<275;tick++)
    {
        var raw=tick==209?InputBits.HeavyKick:InputBits.None;
        var input=new FrameInput(state.Frame,peer==0?raw:0,peer==1?raw:0);
        if(tick<=209)
        {
            if(tick==209)Reject(()=>legacy.Step(old,input));
            else old=legacy.Step(old,input).State;
        }
        var a=sim.Step(state,input);
        var b=replay.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input);
        Require(BattleCheckpoint.Write(a.State).SequenceEqual(BattleCheckpoint.Write(b.State))&&a.Events.SequenceEqual(b.Events),"checkpoint/event drift");
        restores++;
        var h=a.State.Fighter(peer).SourceActualNeutralHost!;
        var oth=a.State.Fighter(z).SourceActualNeutralHost!;
        if(tick==209){Require(h.Root.State==240&&h.Root.Time==1,"original far kick not entered");starts++;}
        if(h.Root.State==240&&h.Root.Attack?.ActivatedFrame is int frame&&frame!=current)
        {
            hits.Add(frame);current=frame;
            Require(h.Root.Attack.HitDefActive,"fresh activation");
        }
        if(tick==235){Require(h.Root.State==0&&h.Root.PreviousState==240,"source terminal return");returns++;}
        Require(h.OwnedRound!.Damage==0&&oth.OwnedRound!.Damage==0&&h.OwnedRound.Hits==0&&oth.OwnedRound.Hits==0,"whiff must not pay");
        state=a.State;
    }
    Require(starts==1&&returns==1&&hits.SequenceEqual(new[]{213,215,218}),"actual source multi-HitDef activation "+string.Join(",",hits));
    routes++;entries+=starts;activations+=hits.Count;
}
foreach(var z in new[]{0,1})
{
    var sim=Host(z);var state=sim.CreateOwnedBattleStart(-68,69,1);
    for(int i=0;i<209;i++)state=sim.Step(state,FrameInput.Empty(state.Frame)).State;
    var raw=new FrameInput(state.Frame,z==1?InputBits.HeavyKick:0,z==0?InputBits.HeavyKick:0);
    Reject(()=>sim.Step(state,raw));
}
int controlSteps=0,controlHits=0;
foreach(var z in new[]{0,1})
foreach(var seed in new[]{1,191702})
{
    var sim=Host(z);var old=Host(z,false);
    var x=sim.CreateOwnedBattleStart(-35,35,seed);var y=old.CreateOwnedBattleStart(-35,35,seed);
    for(int tick=0;tick<320;tick++)
    {
        var raw=tick==209?InputBits.LightKick:0;
        var input=new FrameInput(x.Frame,z==1?raw:0,z==0?raw:0);
        var a=sim.Step(x,input);var b=old.Step(y,input);
        Require(a.Events.SequenceEqual(b.Events),"old Q92 event drift");
        for(int seat=0;seat<2;seat++)
        {
            var u=a.State.Fighter(seat).SourceActualNeutralHost!.Root;
            var v=b.State.Fighter(seat).SourceActualNeutralHost!.Root;
            Require(System.Text.Json.JsonSerializer.Serialize(u)==System.Text.Json.JsonSerializer.Serialize(v),"old root drift");
        }
        x=a.State;y=b.State;controlSteps++;
    }
    controlHits+=x.Fighter(1-z).SourceActualNeutralHost!.OwnedRound!.Hits;
}
Require(controlHits==4,"legacy contact controls");
Console.WriteLine($"Legacy Q92: {controlSteps} identical root/events and {controlHits} ordinary payments.");
Console.WriteLine($"{routes} actual mixed whiff routes, {restores} step/restores, {entries} starts, {activations} actual multi-HitDef activations, {rejects} refusals");
