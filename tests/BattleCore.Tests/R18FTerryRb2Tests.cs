using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R18FTerryRb2Tests
{
    static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
    static FighterDefinition Load(string mode) => FighterDataLoader.LoadDocument(
        File.ReadAllText(Path.Combine(Root, $"data/characters/terry98-mvp-d-{mode}/{mode}.fighter.json"))
            .TrimStart('\uFEFF'), mode).Definition;

    [Theory]
    [InlineData("TerryFireKick1600", 5, 1000)]
    [InlineData("TerryFireKick1610", 5, 1000)]
    [InlineData("TerryDoubleKong1700", 5, 1000)]
    [InlineData("TerryRisingTackle1200", 5, 1000)]
    [InlineData("TerryRisingTackle1210", 5, 1000)]
    [InlineData("TerryDunkGeyser3300", 0, 0)]
    [InlineData("TerryMaxDunkGeyser3350", 0, 0)]
    public void Rb2MoveIsAnAuthoredPlayerEntry(string moveId, int buffer, int nonSuper)
    {
        var fighter=Load("mode1");
        var move=Assert.Single(fighter.Moves, m => m.MoveId == moveId);
        Assert.False(move.IsFollowUp);
        Assert.Equal(buffer, move.ActionBufferFrames ?? 0);
        Assert.Equal(nonSuper > 0, move.SuperTier == SuperTier.None);
    }

    [Theory]
    [InlineData("default")]
    [InlineData("mode2")]
    public void UniqueRb2MovesNeverLeakIntoExistingModes(string mode)
    {
        var fighter=Load(mode);
        Assert.DoesNotContain(fighter.Moves,m=>m.MoveId.Contains("FireKick") ||
            m.MoveId.Contains("DoubleKong") || m.MoveId.Contains("DunkGeyser"));
    }

    [Theory]
    [InlineData(0,false)] [InlineData(1,true)] [InlineData(0,true)] [InlineData(1,false)]
    public void PhysicalPortsMirrorAndDoNotLeakOtherModeRoots(int seat, bool strong)
    {
        InputBits kick=strong?InputBits.HeavyKick:InputBits.LightKick;
        InputBits punch=strong?InputBits.HeavyPunch:InputBits.LightPunch;
        var c=new Duel(seat);
        c.Begin(4,1,2,3,6,kick);
        Assert.Equal(strong?"TerryFireKick1610":"TerryFireKick1600",c.Actor.MoveId);
        c=new Duel(seat); c.Begin(6,2,3,punch);
        Assert.Equal("TerryDoubleKong1700",c.Actor.MoveId);
        c=new Duel(seat); c.Begin(2,3,6,punch);
        Assert.Equal(strong?"TerryPowerWave1060":"TerryPowerWave1050",c.Actor.MoveId);
        c=new Duel(seat); c.Begin(2,1,4,punch);
        Assert.Equal(strong?"TerryBurnKnuckle1110":"TerryBurnKnuckle1100",c.Actor.MoveId);
        c=new Duel(seat); c.Begin(2,1,4,kick);
        Assert.Equal(strong?"TerryCrackShoot1310":"TerryCrackShoot1300",c.Actor.MoveId);
    }

    public static IEnumerable<object[]> KongInputCases() =>
        from seat in new[]{0,1} from strong in new[]{false,true}
        from variation in new[]{0,1,2,3,4,5} select new object[]{seat,strong,variation};

    [Theory]
    [MemberData(nameof(KongInputCases))]
    public void DoubleKongUsesSameMotionWindowsAsOtherDragonPunches(int seat,bool strong,int variation)
    {
        var h=new Duel(seat);
        var punch=strong?InputBits.HeavyPunch:InputBits.LightPunch;
        switch(variation) {
            case 0: h.Begin(6,2,3,punch); break;
            case 1:
                h.Step(h.Forward);
                for(int i=0;i<20;i++) h.Step(h.Forward);
                h.Step(InputBits.Down); h.Step(h.Dir(3)|punch); break;
            case 2:
                h.Step(h.Forward); h.Step(h.Dir(3)); h.Step(InputBits.Down);
                h.Step(h.Dir(3)|punch); break;
            case 3:
                h.Step(h.Forward); h.Step(InputBits.Down); h.Step(h.Dir(3));
                for(int i=0;i<5;i++) h.Step(h.Dir(3));
                h.Step(h.Dir(3)|punch); break;
            case 4:
                h.Step(h.Forward); h.Step(InputBits.Down); h.Step(h.Dir(3));
                h.Step(h.Forward); h.Step(h.Forward|punch); break;
            case 5:
                h.Step(h.Dir(3)); h.Step(InputBits.Down); h.Step(h.Dir(3)|punch); break;
        }
        Assert.Equal("TerryDoubleKong1700",h.Actor.MoveId);
    }

    [Theory]
    [InlineData(0,false)] [InlineData(1,true)] [InlineData(0,true)] [InlineData(1,false)]
    public void DoubleKongDoesNotUseIncompleteOrExpiredMotion(int seat,bool strong)
    {
        var punch=strong?InputBits.HeavyPunch:InputBits.LightPunch;
        var h=new Duel(seat);
        h.Step(InputBits.Down); h.Step(h.Dir(3)|punch);
        Assert.NotEqual("TerryDoubleKong1700",h.Actor.MoveId);

        h=new Duel(seat);
        h.Step(h.Forward); h.Step(InputBits.Down); h.Step(h.Dir(3));
        for(int i=0;i<16;i++)h.Step(h.Dir(3));
        h.Step(h.Dir(3)|punch);
        Assert.NotEqual("TerryDoubleKong1700",h.Actor.MoveId);

        h=new Duel(seat);
        h.Step(h.Forward); h.Step(InputBits.Down);
        h.Step(h.Dir(3)|InputBits.LightPunch|InputBits.HeavyPunch);
        Assert.NotEqual("TerryDoubleKong1700",h.Actor.MoveId);
    }

    [Fact]
    public void DoubleKongHeldMotionAliasesShareOneMoveAndRejectMismatchedPolicies()
    {
        var f=Load("mode1");
        Assert.Same(Assert.Single(f.FindMoves("TerryDoubleKong1700A")),
            Assert.Single(f.FindMoves("TerryDoubleKong1700C")));

        string path=Path.Combine(Root,"data/characters/terry98-mvp-d-mode1/mode1.fighter.json");
        var doc=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path).TrimStart('\uFEFF'))!;
        var alias=doc["commands"]!.AsArray().Single(c=>c!["commandId"]!.GetValue<string>()=="TerryDoubleKong1700C")!;
        alias["maxSequenceFrames"]=15;
        Assert.Throws<FighterDataException>(()=>FighterDataLoader.Load(doc.ToJsonString(),path));
    }

    [Theory]
    [InlineData(0,29,false,false)] [InlineData(0,30,false,true)]
    [InlineData(1,30,true,true)] [InlineData(1,29,true,false)]
    [InlineData(0,30,true,true)] [InlineData(1,30,false,true)]
    public void OriginalDownChargeRequiresThirtyConsecutiveDownFamilyTicks(int seat,int ticks,bool diagonal,bool yes)
    {
        var h=new Duel(seat);
        for(int i=0;i<ticks;i++)
            h.Step(diagonal?h.Dir(i<12?1:3):InputBits.Down);
        h.Step(InputBits.Up|InputBits.LightPunch);
        Assert.Equal(yes,h.Actor.MoveId=="TerryRisingTackle1200");
    }

    [Theory]
    [InlineData(0,false,0)] [InlineData(1,true,0)]
    [InlineData(0,true,1)] [InlineData(1,false,1)]
    [InlineData(0,false,2)] [InlineData(1,true,2)]
    public void FireKickSecondStateNeedsFirstStrikeHitOrLowGuard(int seat,bool strong,int outcome)
    {
        var h=new Duel(seat);
        h.Begin(4,1,2,3,6,strong?InputBits.HeavyKick:InputBits.LightKick);
        var root=h.Def.FindMoveById(h.Actor.MoveId!)!;
        for(int i=1;i<root.StartupFrames;i++) h.Step();
        if(outcome!=0) h.TargetAt(h.Actor.PositionX+h.Sign*FixedPoint.FromInt(39));
        for(int i=0;i<50 && !(h.Actor.MoveId?.EndsWith("01")??false) &&
            !(h.Actor.MoveId?.EndsWith("11")??false);i++)
            h.Step(target: outcome==2?InputBits.Down|h.Forward:0);
        Assert.Equal(outcome!=0,h.Actor.MoveId=="TerryFireKick"+(strong?"1611":"1601"));
        if(outcome!=0)Assert.Contains(h.Events,e=>e.MoveId==root.MoveId &&
            e.Type==(outcome==2?BattleEventType.Blocked:BattleEventType.Hit));
    }

    [Theory]
    [InlineData(0, false, false)] [InlineData(1,true,false)] [InlineData(0,true,true)]
    public void DunkOnlyBindsAfterDiveHitAndSpawnsRealSourceCount(int seat,bool max,bool activation)
    {
        var h=new Duel(seat,activation?1000:3000,activation?240:0);
        h.Begin(2,3,6,2,3,6,max&&!activation?InputBits.LightKick|InputBits.HeavyKick:InputBits.LightKick);
        var id=max?"TerryMaxDunkGeyser3350":"TerryDunkGeyser3300";
        Assert.Equal(activation?id+"Buffed":id,h.Actor.MoveId);
        Assert.Equal(max?0:2000,h.Actor.Power);
        Assert.Equal(0,h.Actor.MaxModeRemainingFrames);
        var move=h.Def.FindMoveById(id)!;
        for(int i=0;i<150 && h.Actor.MoveElapsedFrames<move.StrikeCapture!.FirstHitTick-1;i++)h.Step();
        h.TargetAt(h.Actor.PositionX+h.Sign*FixedPoint.FromInt(48), h.Actor.PositionY+FixedPoint.FromInt(20));
        h.Step();
        Assert.Contains(h.Events,e=>e.Type==BattleEventType.Hit && e.MoveId==(activation?id+"Buffed":id));
        for(int i=0;i<135;i++)h.Step();
        Assert.True(h.BoundFrames>2);
        Assert.Contains(id+"Landing",h.Seen);
        Assert.Equal(max?5:1,h.ProjectileSpawns);
        Assert.NotEqual(FighterLogicState.Thrown,h.Target.LogicState);
    }

    [Theory]
    [InlineData(0,false)] [InlineData(1,true)]
    public void DunkWhiffDoesNotSpawnOrStrandVictim(int seat,bool max)
    {
        var h=new Duel(seat,3000);
        h.Begin(2,3,6,2,3,6,max?InputBits.LightKick|InputBits.HeavyKick:InputBits.HeavyKick);
        Assert.Contains("DunkGeyser",h.Actor.MoveId);
        for(int i=0;i<160;i++)h.Step();
        Assert.False(h.SawBound);
        Assert.Equal(0,h.ProjectileSpawns);
        Assert.Null(h.Actor.MoveId);
        Assert.Equal(1000,h.Target.Health);
    }

    [Theory] [InlineData(0)] [InlineData(1)]
    public void TauntIsSeparateActionAndReturnsControlAtSourceTick(int seat)
    {
        var h=new Duel(seat);
        h.Step(InputBits.Taunt);
        Assert.Equal("TerryTaunt160",h.Actor.MoveId);
        for(int i=1;i<33;i++)h.Step(i==32?h.Forward:0);
        Assert.Equal("TerryTaunt160",h.Actor.MoveId);
        h.Step(h.Forward);
        Assert.Null(h.Actor.MoveId);
        Assert.Equal(0,h.Actor.Power);
    }

    [Theory]
    [InlineData(0,false)] [InlineData(1,true)]
    public void FireKickLandingLinkCanUseOnlyTheAuthoredChargeCancelWindow(int seat,bool strong)
    {
        var h=new Duel(seat);
        h.Begin(4,1,2,3,6,strong?InputBits.HeavyKick:InputBits.LightKick);
        var root=h.Def.FindMoveById(h.Actor.MoveId!)!;
        for(int i=1;i<root.StartupFrames;i++)h.Step(InputBits.Down);
        h.TargetAt(h.Actor.PositionX+h.Sign*FixedPoint.FromInt(39));
        for(int i=0;i<95 && h.Actor.MoveId==root.MoveId;i++)h.Step(InputBits.Down);
        var second=h.Def.FindMoveById(h.Actor.MoveId!)!;
        Assert.Equal(strong?"TerryFireKick1611":"TerryFireKick1601",second.MoveId);
        // Test the second kick's own cancel, not a newly recovered neutral charge.
        // A live guard/hitstop is kept in the preceding segment. Move the rival away so
        // the second strike can whiff and the specified cancel is still available.
        h.TargetX(h.Actor.PositionX+h.Sign*FixedPoint.FromInt(280));
        for (int i=0;i<40 && h.Actor.MoveElapsedFrames<second.StartupFrames+3;i++)h.Step(InputBits.Down);
        h.Step(InputBits.Up | (strong?InputBits.HeavyPunch:InputBits.LightPunch));
        Assert.Equal(strong?"TerryRisingTackle1210":"TerryRisingTackle1200",h.Actor.MoveId);
    }

    [Theory] [InlineData(0,false)] [InlineData(1,true)]
    public void ABlockedDunkDiveNeverCreatesCaptureOrWave(int seat,bool max)
    {
        var h=new Duel(seat,3000);
        h.Begin(2,3,6,2,3,6,max?InputBits.HeavyKick|InputBits.LightKick:InputBits.LightKick);
        var root=h.Def.FindMoveById(h.Actor.MoveId!)!;
        int landing=root.AirMotion!.LandingFrame;
        for (int i=0;i<150 && h.Actor.MoveElapsedFrames<landing-2;i++)h.Step();
        h.TargetAt(h.Actor.PositionX+h.Sign*FixedPoint.FromInt(48));
        for (int i=0;i<60;i++)h.Step(target:h.Forward);
        Assert.Contains(h.Events,e=>e.Type==BattleEventType.Blocked && e.MoveId==root.MoveId);
        Assert.False(h.SawBound);
        Assert.Equal(0,h.ProjectileSpawns);
        Assert.Null(h.Actor.MoveId);
    }

    [Theory] [InlineData("default")] [InlineData("mode1")] [InlineData("mode2")]
    public void TauntCannotBeCreatedByReleasingTheAttackKey(string mode)
    {
        var h=new Duel(0,mode:mode);
        h.Step(InputBits.Taunt|InputBits.LightPunch);
        Assert.NotEqual("TerryTaunt160",h.Actor.MoveId);
        for(int i=0;i<90;i++) h.Step(InputBits.Taunt);
        Assert.DoesNotContain("TerryTaunt160",h.Seen);
        h.Step();
        h.Step(InputBits.Taunt);
        Assert.Equal("TerryTaunt160",h.Actor.MoveId);
    }

    [Fact]
    public void Rb2PauseTableReadsAuthoredFramesAndListsAliases()
    {
        var h=new Duel(0);
        var roster=new FightRoster(h.Def,h.Def,usePlayerRecoveryRules:true);
        var rows=MoveListBuilder.BuildRows(roster,0);
        var charge=Assert.Single(rows,r=>r.Move.MoveId=="TerryRisingTackle1200");
        Assert.Equal(5,charge.ActionBufferFrames);
        var fire=Assert.Single(rows,r=>r.Move.MoveId=="TerryFireKick1600");
        Assert.Equal((8,8,19),(fire.StartupFrames,fire.ActiveFrames,fire.RecoveryFrames));
        var start=Assert.Single(rows,r=>r.Move.MoveId=="TerryTaunt160");
        Assert.Equal((0,0,33),(start.StartupFrames,start.ActiveFrames,start.RecoveryFrames));
        Assert.Equal(53,start.FrameData.TotalFrames);
    }

    private sealed class Duel
    {
        public readonly FighterDefinition Def;
        public readonly List<BattleEvent> Events=[];
        public readonly HashSet<string> Seen=[];
        public bool SawBound=>BoundFrames>0;
        public int BoundFrames { get; private set; }
        public int ProjectileSpawns;
        public readonly int Seat;
        public readonly InputBits Forward, Back;
        public readonly FixedPoint Sign;
        private readonly BattleSimulation _sim;
        private BattleState _state;
        public FighterState Actor=>_state.Fighter(Seat);
        public FighterState Target=>_state.Fighter(1-Seat);
        public Duel(int seat, int power=0,int max=0,string mode="mode1")
        {
            Def=Load(mode);
            Seat=seat;Forward=seat==0?InputBits.Right:InputBits.Left;Back=seat==0?InputBits.Left:InputBits.Right;
            Sign=FixedPoint.FromInt(seat==0?1:-1);
            _sim=new BattleSimulation(new FightRoster(Def,Def,usePlayerRecoveryRules:true),new StageDefinition(-2000,2000,0,32));
            var f=new[] {FighterState.Create(0,1000,-320,Facing.Right),FighterState.Create(1,1000,320,Facing.Left)};
            f[seat]=f[seat] with {Power=power,MaxModeRemainingFrames=max};
            _state=new BattleState(0,f,BattleState.CurrentStateVersion);
        }
        public InputBits Dir(int digit)=>digit switch
        {
            1=>InputBits.Down|Back,2=>InputBits.Down,3=>InputBits.Down|Forward,
            4=>Back,6=>Forward,8=>InputBits.Up,_=>0,
        };
        public void Step(InputBits actor=0, InputBits target=0)
        {
            var r=_sim.Step(_state,new FrameInput(_state.Frame,Seat==0?actor:target,Seat==0?target:actor));
            ProjectileSpawns+=r.State.NextProjectileId-_state.NextProjectileId;
            _state=r.State;Events.AddRange(r.Events);
            if(Actor.MoveId is { } n)Seen.Add(n);
            if (Target.LogicState==FighterLogicState.Thrown) BoundFrames++;
        }
        public void Begin(int a,int b,int c,InputBits button)=>Start([a,b,c],button);
        public void Begin(int a,int b,int c,int d,int e,InputBits button)=>Start([a,b,c,d,e],button);
        public void Begin(int a,int b,int c,int d,int e,int f,InputBits button)=>Start([a,b,c,d,e,f],button);
        void Start(int[] dirs, InputBits button)
        {
            for(int i=0;i<dirs.Length;i++)Step(Dir(dirs[i])|(i==dirs.Length-1?button:0));
        }
        public void TargetX(FixedPoint x)
        {
            var fs=_state.Fighters.ToArray();
            fs[1-Seat]=Target with {PositionX=x};
            _state=new BattleState(_state.Frame,fs,_state.StateVersion,_state.Round,_state.Projectiles,
                _state.NextProjectileId,_state.RoundTimerRemainingFrames,superPause:_state.SuperPause);
        }
        public void TargetAt(FixedPoint x, FixedPoint y=default)
        {
            var fs=_state.Fighters.ToArray();
            fs[1-Seat]=Target with {PositionX=x,PositionY=y,LogicState=y>FixedPoint.Zero?FighterLogicState.Airborne:FighterLogicState.Standing,
                JumpKind=y>FixedPoint.Zero?JumpKind.HighJump:JumpKind.None};
            _state=new BattleState(_state.Frame,fs,_state.StateVersion,_state.Round,_state.Projectiles,
                _state.NextProjectileId,_state.RoundTimerRemainingFrames,superPause:_state.SuperPause);
        }
    }
}
