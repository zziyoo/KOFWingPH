using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.BattleCore.Input;

bool spatial=args.Contains("--spatial");
var f=FighterDataLoader.LoadDocument(File.ReadAllText(Path.Combine(args[0],"fighter.json")),"owned").Definition;
var r=new FightRoster(f,f);
var raw=File.ReadAllText(Path.Combine(args[0],"source-object-plan.json"));
var d=new SourceObjectPlanDocument(f,raw,"owned");
var p=SourceObjectPlanLoader.Load(d,d)!.ForRoster(r);
var sim=new BattleSimulation(r,sourceObjects:p);
var s=BattleState.CreateDefault();
if(args.Contains("--flight")){
    BattleState? restored=null;
    var airborne=new[]{4.5,5.0,4.5,3.0,0.5,-3.0};
    var objectIds=new Dictionary<int,int>();
    int exactFrames=0;
    for(int t=0;t<13;t++){
        var sample=new FrameInput(s.Frame,0,0);
        s=sim.Step(s,sample).State;
        if(restored is not null){
            restored=sim.Step(restored,sample).State;
            if(!BattleCheckpoint.Write(s).SequenceEqual(BattleCheckpoint.Write(restored)))throw new Exception("flight restore diverged");
            exactFrames++;
        }
        foreach(int seat in new[]{0,1}){
            var live=s.SourceObjects!.Instances.Where(i=>i.OwnerSeat==seat && i.SourceId==71).ToArray();
            if(t==11){if(live.Length!=0)throw new Exception("source destroy did not retire object");continue;}
            var obj=live.Single();
            var pose=obj.Space!.Value;
            double sign=seat==0?1:-1;
            if(t==0)objectIds.Add(seat,obj.InstanceId);
            if(t==12){if(obj.InstanceId==objectIds[seat])throw new Exception("authored creator did not run again");continue;}
            if(obj.InstanceId!=objectIds[seat])throw new Exception("state change replaced the object");
            if(t<6 && (obj.StateNumber!=901 || obj.Execution.StateType!="A" || pose.Y.ToDouble()!=airborne[t] ||
                (pose.X-s.Fighter(seat).PositionX).ToDouble()!=sign*1.5*(t+1)))throw new Exception($"air trajectory at {seat}/{t}: {pose}");
            if(t>=6 && (obj.StateNumber!=907 || obj.Execution.StateType!="S" || pose.Y.RawValue!=0 ||
                pose.VelocityX.RawValue!=0 || pose.VelocityY.RawValue!=0 ||
                (pose.X-s.Fighter(seat).PositionX).ToDouble()!=sign*9))throw new Exception($"same-tick landing at {seat}/{t}: {pose}");
        }
        if(t==3)restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
    }
    Console.WriteLine($"two seats, ordered flight and landing, AIR loop and destruction, {exactFrames} exact restored frames");
    return;
}
if(args.Contains("--inputs")){
    BattleState? restored=null;
    int exactFrames=0;
    for(int t=0;t<9;t++){
        var first=t switch {
            1 or 6=>InputBits.Right|InputBits.HeavyPunch,
            3 or 4=>InputBits.Right|InputBits.HeavyKick,
            _=>InputBits.None };
        var second=t switch {
            1=>InputBits.Left|InputBits.HeavyKick,
            3=>InputBits.Left|InputBits.HeavyKick|InputBits.HeavyPunch,
            4=>InputBits.Left,
            6=>InputBits.Left|InputBits.HeavyPunch,
            _=>InputBits.None };
        var sample=new FrameInput(s.Frame,first,second);
        s=sim.Step(s,sample).State;
        if(restored is not null){
            restored=sim.Step(restored,sample).State;
            if(!BattleCheckpoint.Write(s).SequenceEqual(BattleCheckpoint.Write(restored)))throw new Exception("input slots did not restore");
            exactFrames++;
        }
        foreach(int seat in new[]{0,1}){
            var obj=s.SourceObjects!.Instances.Single(o=>o.OwnerSeat==seat && o.SourceId==71);
            int hand=t switch {1 or 2 when seat==0=>3,3 when seat==0=>1,3=>2,4 or 5 when seat==1=>1,6 or 7 or 8=>3,_=>0};
            int foot=t==3?2:t>3 && seat==1?-2:0;
            var stamps=obj.Input!.Value.LatchFrames!;
            if(obj.StateNumber!=(t is 3 or 4 or 8?907:901) || obj.Execution.Variables["var(11)"]!=hand ||
                obj.Execution.Variables["var(12)"]!=foot || stamps.Count!=(hand>0?1:0)+(foot>0?1:0) ||
                hand>0 && stamps["var(11)"]!=(t<6?(seat==0?1:3):6) || foot>0 && stamps["var(12)"]!=3)
                throw new Exception($"independent input slots diverged at {seat}/{t}: state {obj.StateNumber}, values {obj.Execution.Variables["var(11)"]}/{obj.Execution.Variables["var(12)"]}");
        }
        if(t==3)restored=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
    }
    Console.WriteLine($"two seats, distinct physical inputs, cross-state slots and conditional expiry, {exactFrames} exact restored frames");
    return;
}
BattleState? copy=null;var seen=new HashSet<(int,int)>();int replay=0;var ids=new Dictionary<int,int>();
for(int t=0;t<26;t++){
    var input=new FrameInput(s.Frame,0,0);
    s=sim.Step(s,input).State;
    if(copy!=null){copy=sim.Step(copy,input).State;if(!BattleCheckpoint.Write(copy).SequenceEqual(BattleCheckpoint.Write(s)))throw new Exception("checkpoint diverged");replay++;}
    foreach(int seat in new[]{0,1}){
        var o=s.SourceObjects!.Instances.Single(i=>i.OwnerSeat==seat && i.SourceId==71);
        if(o.Execution.StateType!="C" || o.Flow?.StateOwnerSeat!=seat || o.StateTicks<1 || o.StateNumber is not (901 or 907))throw new Exception("state/owner/clock");
        if(args.Contains("--parent") && (s.SourceObjects!.RootVariables![seat]["var(7)"]!=2 || o.Execution.Variables["var(3)"]!=2))throw new Exception("live exact-parent write/add/read did not commit");
        if(args.Contains("--arithmetic")){
            int expected=o.StateTicks==1?4:5;
            if(o.Execution.Variables["var(4)"]!=expected || o.Execution.Variables["var(6)"]!=10)
                throw new Exception($"live typed arithmetic at seat={seat}, time={o.StateTicks}");
        }
        if(spatial && t==0){
            int sign=seat==0?1:-1;
            if(o.Space is not {} pose || pose.Y.ToIntTruncated()!=-117 ||
               (pose.X-s.Fighter(seat).PositionX).ToIntTruncated()!=sign*450 || o.Facing==s.Fighter(seat).Facing)
                throw new Exception($"ordered source placement/turn: seat={seat} pose={o.Space} facing={o.Facing}");
        }
        if(ids.TryGetValue(seat,out var id)&&id!=o.InstanceId)throw new Exception("identity changed across transition");
        ids[seat]=o.InstanceId;seen.Add((seat,o.StateNumber));
    }
    if(copy==null && s.SourceObjects!.Instances.Any(i=>i.StateNumber==907))copy=BattleCheckpoint.Read(BattleCheckpoint.Write(s));
}
if(seen.Count!=4||replay<15)throw new Exception("insufficient runtime evidence");
Console.WriteLine($"two seats x two real object states: {seen.Count}/4; mid-transition checkpoint {replay}/{replay} exact frames.");
