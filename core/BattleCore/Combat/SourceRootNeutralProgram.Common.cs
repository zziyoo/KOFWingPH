using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceRootNeutralProgram
{
    private readonly SourceCommonStateProgram? _common;
    private readonly string? _owner;
    private readonly IReadOnlyDictionary<int, InputBits> _commonEntries = new ReadOnlyDictionary<int, InputBits>(new Dictionary<int, InputBits>());
    private readonly HashSet<int> _commonCrouchEntries=[];
    private readonly bool _postureEntries;
    private readonly bool _crouchReturnHost;
    private readonly bool _motionHost;
    private readonly SourceCommonRunProgram? _publicRun;
    private readonly SourceCommonBackdashProgram? _publicBackdash;
    private readonly SourceCommonGuardProgram? _publicGuard;
    private readonly int _guardDistance;
    internal SourceGuardContactOwner? GuardContactOwner {get;}
    internal SourceGroundHitContactOwner? GroundHitContactOwner {get;}
    internal bool HasPublicGuard => _publicGuard is not null;
    private readonly int _backdashWindow;
    internal bool HasPublicBackdash=>_publicBackdash is not null;
    private readonly int _runWindow;
    internal bool HasPublicRun => _publicRun is not null;
    private readonly Dictionary<int,(CommandDirection[] Directions,int Time)> _ownedMotions=new();
    private readonly Dictionary<int,int> _returnStates=new();
    internal bool IsCommon => _common != null;
    private readonly int? _landingAir;
    private readonly SourceCommonStateProgram? _commonFlight;
    internal bool HasDescendingFlight {get;}
    internal bool HasCommonFlight => _commonFlight is not null;
    private readonly int _authoredJumpTicks;
    private readonly int _authoredJumpVelocity;
    private readonly SourceCommonJumpStartProgram? _publicJump;
    internal bool HasPublicJump => _publicJump is not null;
    private readonly SourceCommonCrouchProgram? _publicCrouch;
    internal bool HasPublicCrouch => _publicCrouch is not null;
    private readonly SourceCommonWalkProgram? _publicWalk;
    internal bool HasPublicWalk => _publicWalk is not null;
    internal bool HasAuthoredJump => _authoredJumpTicks>0;

    // Disjoint wire dialect. The ZSS body itself executes, with no fabricated
    // neutral CNS instructions or fallback when an external transfer fails.
    private SourceRootNeutralProgram(JsonElement row, JsonElement common)
    {
        string? host = row.GetProperty("commonHost").GetString();
        bool jumpSetHost = host == "controlled-standing-authored-jump-set-v1";
        bool normalHost=host=="controlled-motion-common-ground-combat-v1";
        bool guardContactHost=normalHost||host=="controlled-motion-common-ground-guard-contact-v1";
        bool guardHost=guardContactHost||host=="controlled-motion-common-ground-guard-v1";
        bool bbHost=guardHost||host=="controlled-motion-common-run-backdash-v1";
        HasDescendingFlight=bbHost||host=="controlled-motion-common-run-descent-v1";
        bool runHost=HasDescendingFlight||host=="controlled-motion-common-run-v1";
        _motionHost=runHost||host=="controlled-motion-common-crouch-return-v1";
        _crouchReturnHost=_motionHost||host=="controlled-posture-common-crouch-return-v1";
        bool walkHost=_crouchReturnHost||host=="controlled-posture-common-walk-crouch-jump-set-v1";
        _postureEntries=walkHost||host=="controlled-posture-common-crouch-jump-set-v1";
        bool crouchHost = _postureEntries || host == "controlled-standing-common-crouch-jump-set-v1";
        bool publicJumpHost = crouchHost || host == "controlled-standing-common-jump-set-v1";
        bool setHost = publicJumpHost || jumpSetHost || host == "controlled-standing-set-v1";
        bool jumpHost = jumpSetHost || host == "controlled-standing-authored-jump-v1";
        bool airHost = publicJumpHost || jumpHost || host == "controlled-standing-air-v1";
        string[] fields = ["state", "initialAnimation", "inheritAnimation", "sourceAirClock", "animations",
            "commonProgram", "commonHost", "commonOwner", setHost ? "commonEntries" : "commonEntry"];
        bool landing = row.TryGetProperty("commonLanding", out var landingBody);
        if (airHost) fields = [..fields, "commonFlight"];
        if (jumpHost) fields = [..fields,"authoredJump"];
        if (publicJumpHost) fields = [..fields,"commonJumpStart"];
        if (crouchHost) fields = [..fields,"commonCrouch"];
        if (walkHost) fields = [..fields,"commonWalk"];
        if(runHost)fields=[..fields,"commonRun","commonRunEntry"];
        if(bbHost)fields=[..fields,"commonBackdash","commonBackdashEntry"];
        if(guardHost)fields=[..fields,"commonGuard","commonGuardDistance"];
        if(guardContactHost)fields=[..fields,"commonGuardContacts"];
        if(normalHost)fields=[..fields,"commonGroundHitContacts"];
        Fields(row, landing ? [.. fields, "commonLanding"] : fields);
        if (airHost)
        {
            if (!landing) throw new ArgumentException("Common flight needs its owned authored landing.");
            _commonFlight = SourceCommonStateProgram.Parse(row.GetProperty("commonFlight"),HasDescendingFlight);
            if (_commonFlight.State != 50) throw new ArgumentException("Wrong common flight program.");
        }
        _common = SourceCommonStateProgram.Parse(common);
        _owner = row.GetProperty("commonOwner").GetString();
        JsonElement[] entries = setHost ? row.GetProperty("commonEntries").EnumerateArray().ToArray() :
            [row.GetProperty("commonEntry")];
        if (setHost && (entries.Length<2 || entries.Length>(_postureEntries?8:4)))
            throw new ArgumentException("Common entry set requires a bounded distinct posture/button inventory.");
        var bindings = new Dictionary<int, InputBits>();
        var seenButtons = new HashSet<(string Pose,InputBits Button)>();
        foreach (var entry in entries)
        {
            if(_motionHost)Fields(entry,"state","button","posture","returnState","directions","time");
            else if(_crouchReturnHost)Fields(entry,"state","button","posture","returnState");
            else if(_postureEntries)Fields(entry,"state","button","posture");
            else Fields(entry, "state", "button");
            int action = entry.GetProperty("state").GetInt32();
            var button = entry.GetProperty("button").GetString() switch {
                "LightPunch" => InputBits.LightPunch, "HeavyPunch" => InputBits.HeavyPunch,
                "LightKick" => InputBits.LightKick, "HeavyKick" => InputBits.HeavyKick,
                _ => throw new ArgumentException("Invalid common root button.")
            };
            string? posture=_postureEntries?entry.GetProperty("posture").GetString():"S";
            if(posture is not ("S" or "C"))throw new ArgumentException("Unsupported common command posture.");
            if (action is <= 0 or > 9_999_999 or 40 or 50 or 52 or 5900 ||
                !bindings.TryAdd(action, button) || !seenButtons.Add((posture,button)))
                throw new ArgumentException("Ambiguous or unproved common root entry.");
            if(_motionHost)
            {
                var dirs=entry.GetProperty("directions").EnumerateArray().Select(d=>d.GetString() switch
                {
                    "Down"=>CommandDirection.Down,"DownForward"=>CommandDirection.DownForward,
                    "DownBack"=>CommandDirection.DownBack,"Forward"=>CommandDirection.Forward,
                    "Back"=>CommandDirection.Back,_=>throw new ArgumentException("Unproved controlled motion.")
                }).ToArray();
                int time=entry.GetProperty("time").GetInt32();
                if(dirs.Length==0?time!=1:posture!="S"||time<2||time>120||
                    !(dirs is [CommandDirection.Down,CommandDirection.DownForward,CommandDirection.Forward] or
                        [CommandDirection.Down,CommandDirection.DownBack,CommandDirection.Back]))
                    throw new ArgumentException("Unproved controlled motion shape or time.");
                _ownedMotions.Add(action,(dirs,time));
            }
            if(_postureEntries)
            {
                if(posture=="C")_commonCrouchEntries.Add(action);
            }
            if(_crouchReturnHost)
            {
                int target=entry.GetProperty("returnState").GetInt32();
                if(target!=0&&(target!=11||posture!="C"))throw new ArgumentException("Unproved source posture return target.");
                _returnStates.Add(action,target);
            }
        }
        if(_motionHost&&!_ownedMotions.Values.Any(m=>m.Directions.Length>0))throw new ArgumentException("Missing owned controlled motion.");
        if(_postureEntries&&(_commonCrouchEntries.Count==0||_commonCrouchEntries.Count==bindings.Count))
            throw new ArgumentException("Both controlled ground postures are required.");
        if (setHost && !bindings.Keys.SequenceEqual(bindings.Keys.Order()))
            throw new ArgumentException("Common entry set must use canonical state order.");
        _commonEntries = new ReadOnlyDictionary<int, InputBits>(bindings);
        State = row.GetProperty("state").GetInt32();
        InitialAnimation = row.GetProperty("initialAnimation").GetInt32();
        InheritAnimation = row.GetProperty("inheritAnimation").GetBoolean();
        SourceAirClock = row.GetProperty("sourceAirClock").GetBoolean();
        if (host is not ("controlled-standing-v1" or "controlled-standing-set-v1" or "controlled-standing-air-v1" or "controlled-standing-authored-jump-v1" or "controlled-standing-authored-jump-set-v1" or "controlled-standing-common-jump-set-v1" or "controlled-standing-common-crouch-jump-set-v1" or "controlled-posture-common-crouch-jump-set-v1" or "controlled-posture-common-walk-crouch-jump-set-v1" or "controlled-posture-common-crouch-return-v1" or "controlled-motion-common-crouch-return-v1" or "controlled-motion-common-run-v1" or "controlled-motion-common-run-descent-v1" or "controlled-motion-common-run-backdash-v1" or "controlled-motion-common-ground-guard-v1" or "controlled-motion-common-ground-guard-contact-v1" or "controlled-motion-common-ground-combat-v1") ||
            string.IsNullOrEmpty(_owner) || State != 0 || _common.State != State || InitialAnimation is not (0 or 5) ||
            !InheritAnimation || !SourceAirClock)
            throw new ArgumentException("Unsupported external root host or entry.");
        RootModeSlots = [];
        Automatic = [];
        PrefixCopies = [];
        if(crouchHost)
        {
            _publicCrouch=SourceCommonCrouchProgram.Parse(row.GetProperty("commonCrouch"));
            if(_publicCrouch.HasAnimation(6))throw new ArgumentException("The stationary crouch host does not admit guard recovery.");
            if(_commonEntries.Keys.Any(x=>x is 10 or 11 or 12))throw new ArgumentException("Crouch states cannot be command actions.");
        }
        if(walkHost)
        {
            _publicWalk=SourceCommonWalkProgram.Parse(row.GetProperty("commonWalk"));
            if(!_publicWalk.ExactHostVelocities||_common.StandFrictionBits!=_publicWalk.StandFrictionBits||_commonEntries.ContainsKey(20))
                throw new ArgumentException("Unproved exact public walk velocity or ownership.");
        }
        if(guardHost)
        {
            _publicGuard=SourceCommonGuardProgram.Parse(row.GetProperty("commonGuard"));
            var receipt=row.GetProperty("commonGuardDistance");
            Fields(receipt,"front","back","file","line","bytecodeSha256");
            _guardDistance=receipt.GetProperty("front").GetInt32();
            if(_guardDistance is <1 or >512||receipt.GetProperty("back").GetInt32()!=0||
                receipt.GetProperty("bytecodeSha256").GetString()!="919cedce3dcd2ca81bdf7da261873ecffecfe7bc2727ed5bb7024fb0d78a25b8"||
                string.IsNullOrEmpty(receipt.GetProperty("file").GetString())||receipt.GetProperty("line").GetInt32()<1||
                _commonEntries.Keys.Any(n=>n is 120 or 130 or 131 or 140))
                throw new ArgumentException("Unproved owned source guard distance.");
        }
        if(guardContactHost)GuardContactOwner=new(row.GetProperty("commonGuardContacts"),_common.StandFrictionBits,
            row.GetProperty("commonCrouch").GetProperty("movement").GetProperty("crouch.friction").GetUInt32());
        if(normalHost)GroundHitContactOwner=new(row.GetProperty("commonGroundHitContacts"),_common.StandFrictionBits,
            row.GetProperty("commonCrouch").GetProperty("movement").GetProperty("crouch.friction").GetUInt32());
        var air = ReadAir(row);
        if(guardHost)
        {
            foreach(var a in row.GetProperty("commonGuard").GetProperty("program").GetProperty("animations").EnumerateArray())
            {
                int id=a.GetProperty("action").GetInt32();var durations=a.GetProperty("durations");
                if(!air.TryGetValue(id,out var timeline)||timeline.Held!=(id is 130 or 131)||timeline.LoopStart.HasValue||
                    timeline.Total!=_publicGuard!.Duration(id)||timeline.Starts.Length!=durations.GetArrayLength())
                    throw new ArgumentException("Unproved guard AIR owner.");
                int tick=0;for(int i=0;i<timeline.Starts.Length;i++){if(timeline.Starts[i]!=tick)throw new ArgumentException("Guard AIR drift.");tick+=durations[i].GetInt32()==-1?1:durations[i].GetInt32();}
            }
        }
        if(runHost)
        {
            var run=row.GetProperty("commonRun");
            _publicRun=SourceCommonRunProgram.Parse(run);
            if(!_publicRun.ExactHostVelocities||_commonEntries.ContainsKey(100)||
                JsonSerializer.Serialize(run.GetProperty("standingProgram"))!=JsonSerializer.Serialize(common)||
                !air.TryGetValue(100,out var runAir)||runAir.Held||
                runAir.Total!=_publicRun.Duration||runAir.LoopStart!=_publicRun.LoopStartTick)
                throw new ArgumentException("Unproved owned public run clock, standing or velocity.");
            var runDurations=run.GetProperty("program").GetProperty("animation").GetProperty("durations");
            int runTick=0;
            if(runDurations.GetArrayLength()!=runAir.Starts.Length)throw new ArgumentException("Run AIR element drift.");
            for(int i=0;i<runDurations.GetArrayLength();i++){if(runAir.Starts[i]!=runTick)throw new ArgumentException("Run AIR element drift.");runTick+=runDurations[i].GetInt32();}
            var entry=row.GetProperty("commonRunEntry");
            Fields(entry,"name","directions","time","file","commandLine","routeLine");
            _runWindow=entry.GetProperty("time").GetInt32();
            if(_runWindow is <2 or >120||string.IsNullOrWhiteSpace(entry.GetProperty("name").GetString())||
                string.IsNullOrWhiteSpace(entry.GetProperty("file").GetString())||entry.GetProperty("commandLine").GetInt32()<1||
                entry.GetProperty("routeLine").GetInt32()<1||
                !entry.GetProperty("directions").EnumerateArray().Select(x=>x.GetString()).SequenceEqual(new[]{"Forward","Neutral","Forward"}))
                throw new ArgumentException("Unproved public run entry.");
        }
        if(bbHost)
        {
            var bb=row.GetProperty("commonBackdash");_publicBackdash=SourceCommonBackdashProgram.Parse(bb);
            if(!_publicBackdash.ExactHostVelocities||_commonEntries.Keys.Any(x=>x is 105 or 106)||
                JsonSerializer.Serialize(bb.GetProperty("standingProgram"))!=JsonSerializer.Serialize(common))
                throw new ArgumentException("Unproved backdash source owner or velocity.");
            foreach(var a in bb.GetProperty("program").GetProperty("animations").EnumerateArray())
            {
                int id=a.GetProperty("action").GetInt32();var durations=a.GetProperty("durations");
                int? loop=a.GetProperty("loopStart").ValueKind==JsonValueKind.Null?null:_publicBackdash.AnimationLoopTick(id);
                if(!air.TryGetValue(id,out var timeline)||timeline.Held||timeline.LoopStart!=loop||
                    timeline.Total!=_publicBackdash.AnimationDuration(id)||timeline.Starts.Length!=durations.GetArrayLength())
                    throw new ArgumentException("Unproved backdash AIR.");
                int tick=0;for(int i=0;i<timeline.Starts.Length;i++){if(timeline.Starts[i]!=tick)throw new ArgumentException("Backdash AIR element drift.");tick+=durations[i].GetInt32();}
            }
            var entry=row.GetProperty("commonBackdashEntry");
            Fields(entry,"name","directions","time","file","commandLine","routeLine");
            _backdashWindow=entry.GetProperty("time").GetInt32();
            if(_backdashWindow is <2 or >120||string.IsNullOrWhiteSpace(entry.GetProperty("name").GetString())||
                entry.GetProperty("name").GetString()==row.GetProperty("commonRunEntry").GetProperty("name").GetString()||
                string.IsNullOrWhiteSpace(entry.GetProperty("file").GetString())||entry.GetProperty("commandLine").GetInt32()<1||entry.GetProperty("routeLine").GetInt32()<1||
                !entry.GetProperty("directions").EnumerateArray().Select(x=>x.GetString()).SequenceEqual(new[]{"Back","Neutral","Back"}))
                throw new ArgumentException("Unproved public backdash entry.");
        }
        foreach (var a in common.GetProperty("animations").EnumerateArray())
        {
            int id = a.GetProperty("action").GetInt32();
            var times = a.GetProperty("durations");
            if (!air.TryGetValue(id, out var timeline) || timeline.LoopStart.HasValue ||
                times.GetArrayLength() != timeline.Starts.Length)
                throw new ArgumentException("Missing or borrowed common AIR.");
            int tick = 0;
            for (int i = 0; i < timeline.Starts.Length; i++)
            {
                if (timeline.Starts[i] != tick) throw new ArgumentException("Common AIR element drift.");
                tick += times[i].GetInt32();
            }
            if (tick != timeline.Total) throw new ArgumentException("Common AIR length drift.");
        }
        if (airHost)
        {
            foreach (var a in row.GetProperty("commonFlight").GetProperty("animations").EnumerateArray())
            {
                int id = a.GetProperty("action").GetInt32();
                var times = a.GetProperty("durations");
                if (!air.TryGetValue(id, out var timeline) || !timeline.Held || timeline.LoopStart.HasValue ||
                    times.GetArrayLength() != timeline.Starts.Length)
                    throw new ArgumentException("Missing owned held flight AIR.");
                int tick = 0;
                for (int i = 0; i < timeline.Starts.Length; i++)
                {
                    if (timeline.Starts[i] != tick) throw new ArgumentException("Flight AIR element drift.");
                    tick += times[i].GetInt32() == -1 ? 1 : times[i].GetInt32();
                }
                if (tick != timeline.Total) throw new ArgumentException("Flight AIR length drift.");
            }
        }
        if (jumpHost)
        {
            var prep = row.GetProperty("authoredJump");
            Fields(prep,"state","animation","ticks","velocity","target");
            var velocity = prep.GetProperty("velocity");
            _authoredJumpTicks=prep.GetProperty("ticks").GetInt32();
            if(prep.GetProperty("state").GetInt32()!=40 || prep.GetProperty("animation").GetInt32()!=40 ||
                prep.GetProperty("target").GetInt32()!=50 || _authoredJumpTicks is <1 or >30 ||
                velocity.GetArrayLength()!=2 || velocity[0].GetInt32()!=0 ||
                velocity[1].GetInt32() is >=0 or <-64 || !air.TryGetValue(40,out var timeline) ||
                timeline.Held || timeline.LoopStart.HasValue || timeline.Total!=_authoredJumpTicks)
                throw new ArgumentException("Unproved authored jump clock or literal launch.");
            _authoredJumpVelocity=-velocity[1].GetInt32();
        }
        if(publicJumpHost)
        {
            var prep=row.GetProperty("commonJumpStart");
            _publicJump=SourceCommonJumpStartProgram.Parse(prep);
            _authoredJumpTicks=_publicJump.Duration;
            var durations=prep.GetProperty("durations");
            if(!_publicJump.ExactHostVelocities || !air.TryGetValue(40,out var timeline) || timeline.Held ||
                timeline.LoopStart.HasValue || timeline.Total!=_authoredJumpTicks ||
                timeline.Starts.Length!=durations.GetArrayLength())
                throw new ArgumentException("Public jump requires exact owned clock and representable velocity.");
            int clock=0;
            for(int i=0;i<timeline.Starts.Length;i++)
            {
                if(timeline.Starts[i]!=clock)throw new ArgumentException("Public jump AIR element drift.");
                clock+=durations[i].GetInt32();
            }
        }
        if(crouchHost)
        {
            foreach(var action in row.GetProperty("commonCrouch").GetProperty("animations").EnumerateArray())
            {
                int id=action.GetProperty("action").GetInt32();
                var durations=action.GetProperty("durations");
                if(!air.TryGetValue(id,out var timeline)||timeline.Held!=(id==11)||timeline.LoopStart.HasValue||
                    timeline.Starts.Length!=durations.GetArrayLength())
                    throw new ArgumentException("Missing owned public crouch AIR.");
                int clock=0;
                for(int i=0;i<timeline.Starts.Length;i++)
                {
                    if(timeline.Starts[i]!=clock)throw new ArgumentException("Public crouch AIR element drift.");
                    clock+=durations[i].GetInt32()==-1?1:durations[i].GetInt32();
                }
                if(timeline.Total!=clock)throw new ArgumentException("Public crouch AIR duration drift.");
            }
        }
        if(walkHost)
        {
            foreach(var action in row.GetProperty("commonWalk").GetProperty("animations").EnumerateArray())
            {
                int id=action.GetProperty("action").GetInt32();var durations=action.GetProperty("durations");
                if(!air.TryGetValue(id,out var timeline)||timeline.Held||timeline.Total!=_publicWalk!.Duration(id)||
                    timeline.LoopStart!=_publicWalk.LoopStartTick(id)||timeline.Starts.Length!=durations.GetArrayLength())
                    throw new ArgumentException("Unproved owned walk AIR loop or clock.");
                int clock=0;
                for(int i=0;i<timeline.Starts.Length;i++)
                {
                    if(timeline.Starts[i]!=clock)throw new ArgumentException("Public walk AIR element drift.");
                    clock+=durations[i].GetInt32();
                }
            }
        }
        if (landing)
        {
            Fields(landingBody, "state", "animation", "entryCtrl", "velocity", "onAnimEnd");
            var velocity = landingBody.GetProperty("velocity");
            var exit = landingBody.GetProperty("onAnimEnd");
            Fields(exit, "target", "ctrl");
            _landingAir = landingBody.GetProperty("animation").GetInt32();
            if (landingBody.GetProperty("state").GetInt32() != 52 ||
                landingBody.GetProperty("entryCtrl").ValueKind != JsonValueKind.False ||
                velocity.GetArrayLength() != 2 || velocity[0].GetInt32() != 0 || velocity[1].GetInt32() != 0 ||
                exit.GetProperty("target").GetInt32() != State || exit.GetProperty("ctrl").ValueKind != JsonValueKind.True ||
                _landingAir is 0 or 5 || !air.TryGetValue(_landingAir.Value, out var a) || a.LoopStart.HasValue)
                throw new ArgumentException("Unproved landing owner, clock, control or return.");
        }
        _air = new ReadOnlyDictionary<int, Air>(air);
        _fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(row))));
    }

    internal static SourceRootNeutralProgram Parse(JsonElement row,bool allowNativeOpeningRandom=false) =>
        !allowNativeOpeningRandom && row.TryGetProperty("commonProgram", out var common)
            ? new(row, common) : new(row, allowNativeOpeningRandom);

    internal void ValidateCommonOwner(string fighterId, IReadOnlyList<CommandDefinition> commands,
        IReadOnlyList<MoveDefinition> moves, MovementDefinition movement,FixedPoint? guardDistance=null)
    {
        if (!IsCommon) return;
        if (_owner != fighterId || moves.Count != _commonEntries.Count || commands.Count != _commonEntries.Count)
            throw new ArgumentException("Common root needs exactly the owned actions and commands.");
        if(HasPublicRun&&_runWindow>commands.Max(c=>c.MaxSequenceFrames)||HasPublicBackdash&&_backdashWindow>commands.Max(c=>c.MaxSequenceFrames))throw new ArgumentException("Run time exceeds owned direction history.");
        if(HasPublicGuard&&guardDistance!=FixedPoint.FromInt(_guardDistance))throw new ArgumentException("Unproved definition guard distance.");
        var seen = new HashSet<int>();
        var seenCommands = new HashSet<string>(StringComparer.Ordinal);
        var expectedAir = new HashSet<int> { 0, 5, _landingAir ?? 0 };
        if (HasCommonFlight)
        {
            if (SourceFloat32.FromFixed(movement.JumpGravity) != _commonFlight!.GravityBits)
                throw new ArgumentException("Common flight requires exactly matching authored and host gravity.");
            expectedAir.UnionWith(_commonFlight!.AnimationIds);
            if(HasAuthoredJump)
            {
                if(movement.PreJumpFrames!=_authoredJumpTicks || movement.AdvancedMovement is not null)
                    throw new ArgumentException("Authored AIR 40 does not match host preparation.");
                expectedAir.Add(40);
            }
        }
        if(HasPublicCrouch)expectedAir.UnionWith([10,11,12]);
        if(HasPublicWalk)expectedAir.UnionWith([20,21]);
        if(HasPublicRun)expectedAir.Add(100);
        if(HasPublicBackdash)expectedAir.UnionWith([105,47]);
        if(HasPublicGuard)expectedAir.UnionWith([120,121,130,131,140,141]);
        foreach (var move in moves)
        {
            if (move.SourceProgram is not {} p || !_commonEntries.TryGetValue(p.State, out var button) ||
                !seen.Add(p.State) || !AcceptsRootReturn(move) ||
                p.InitialMoveType != "A" || p.InitialPhysics != "N" || p.InitialStateType != (_commonCrouchEntries.Contains(p.State)?"C":"S") ||
                p.Controllers.Any(c => c.Kind is not ("hitdef" or "null")) || move.Attacks.Count == 0 ||
                !_air.TryGetValue(p.Animation, out var action) || action.Total != move.TotalFrames ||
                !p.FrameStarts.SequenceEqual(action.Starts) || action.LoopStart.HasValue ||
                move.MoveId != fighterId + "State" + p.State.ToString(System.Globalization.CultureInfo.InvariantCulture) ||
                move.AllowedFrom != (_commonCrouchEntries.Contains(p.State)?MoveAllowedStates.Crouching:MoveAllowedStates.Standing) || move.CommandId != move.MoveId ||
                move.Cancels.Count != 0 || move.ReservedCancels.Count != 0 || move.IsFollowUp ||
                move.ControlReturnsAt.HasValue || move.ContactTransition != null || move.InputFollowUp != null ||
                move.GuardCancel != null || move.SuperPause != null || move.AirMotion != null ||
                move.Throws.Count != 0 || move.Projectiles.Count != 0 || move.Reversals.Count != 0 ||
                !move.ExcludeFromActionBuffer || move.ActionBufferFrames.HasValue)
                throw new ArgumentException("Unproved external root action, input permission or return.");
            if(HasPublicGuard&&(move.GuardThreatFrames!=move.TotalFrames||move.GuardThreatBox.HasValue||p.ZeroAttackDistanceController.HasValue))throw new ArgumentException("Unproved source guard threat lifetime.");
            expectedAir.Add(p.Animation);
            var matching = commands.Where(cmd => cmd.CommandId == move.CommandId).ToArray();
            if (matching.Length != 1 || !seenCommands.Add(move.CommandId))
                throw new ArgumentException("Missing or duplicated owned common command.");
            var cmd = matching[0];
            var (directions,time)=_motionHost?_ownedMotions[p.State]:(Array.Empty<CommandDirection>(),1);
            if(_motionHost&&(cmd.MatchHeldMotion||cmd.MatchHeldDirection||cmd.MatchCompletedMotion||
                cmd.ChargeHoldFrames!=0||cmd.ChargeReleaseToleranceFrames!=0||cmd.ChargeDownDiagonals||
                cmd.KeyboardOverlapDirections||cmd.KeyboardWing246||cmd.KeyboardWing426||cmd.KeyboardNeutralGapFrames!=0||
                cmd.NeutralGapFrames!=0||cmd.NeutralGapEntries!=0||cmd.TransitionGapFrames!=0||cmd.TransitionGapEntries!=0||cmd.ChordWindowFrames!=0||cmd.RollingChordFrames!=0||
                cmd.Priority!=0||cmd.ReserveOnEdgeDirection||cmd.MatchInitialCardinalRelease))
                throw new ArgumentException("Unproved controlled motion recognizer policy.");
            if (cmd.AliasOf != null || cmd.RequiredButtons != button || !cmd.ExactButtons ||
                !cmd.DirectionSequence.SequenceEqual(directions) || cmd.MatchHeldChord || cmd.MaxSequenceFrames != time ||
                cmd.BufferLifetimeFrames != 0 || cmd.ButtonToleranceFrames != 0 || cmd.BufferPolicy != null ||
                cmd.ReserveGroundInput)
                throw new ArgumentException("Unproved external root action, input permission or return.");
        }
        GuardContactOwner?.ValidateMoves(moves);
        GroundHitContactOwner?.ValidateMoves(moves);
        if (!_air.Keys.ToHashSet().SetEquals(expectedAir))
            throw new ArgumentException("Unowned common root AIR inventory.");
    }

    // Check permission before the FSM advances recovery. A button pressed on
    // the outgoing action's final boundary cannot steal the returning Time=0.
    internal bool AcceptsRootReturn(MoveDefinition move)
    {
        if(move.SourceProgram is not {} program)return false;
        if(!_crouchReturnHost)return program.RootNeutralReturn==State;
        return _returnStates.TryGetValue(program.State,out int target) && program.RootNeutralReturn==target &&
            (target==0||target==11&&_commonCrouchEntries.Contains(program.State)&&program.InitialPhysics=="N"&&program.InitialStateType=="C");
    }
    internal bool ReturnsToPublicCrouch(MoveDefinition? move) =>
        _crouchReturnHost && move is not null && move.SourceProgram?.RootNeutralReturn==11 && AcceptsRootReturn(move);

    internal SourceRootNeutralState ReturnToPublicCrouch(FighterState actor,int frame)
    {
        if(!_crouchReturnHost)throw new ArgumentException("Unproved source crouch return.");
        // Source header 11 selects its own AIR, even if Down was released
        // during the outgoing action. Host release to 12 may occur next tick.
        return StepPublicCrouch(SeedPublicCrouch(11,frame),actor,frame,true);
    }

    internal bool HasCrouchCommand(MoveDefinition? move) =>
        _postureEntries && move?.SourceProgram is {} program && _commonCrouchEntries.Contains(program.State);

    internal bool AllowsCommonInput(FighterState fighter, int frame, InputBits bits)
    {
        if(fighter.MoveId!=null||!AdmitsMotion(fighter)||(fighter.SourceNeutral?.CommonWalkVelocityBits.HasValue==true||fighter.SourceNeutral?.CommonRunVelocityBits.HasValue==true||fighter.SourceNeutral?.CommonBackdashCursor.HasValue==true||fighter.SourceNeutral?.CommonGuardCursor.HasValue==true))return false;
        if(_postureEntries&&fighter.SourceNeutral is {State:11,Ticks:>0}&&fighter.LogicState==FighterLogicState.Crouching)
            return _commonEntries.Any(e=>_commonCrouchEntries.Contains(e.Key)&&bits==(InputBits.Down|e.Value));
        return fighter.LogicState==FighterLogicState.Standing && (frame==0||fighter.SourceNeutral is {State:0,Ticks:>0}) &&
            _commonEntries.Any(e=>!_commonCrouchEntries.Contains(e.Key)&&MatchesStandingInput(e.Key,e.Value,bits,fighter.Facing));
    }
    private bool MatchesStandingInput(int action,InputBits button,InputBits bits,Facing facing)
    {
        if(!_motionHost||_ownedMotions[action].Directions.Length==0)return bits==button;
        bool forward=_ownedMotions[action].Directions[^1]==CommandDirection.Forward;
        return bits==(button|((facing==Facing.Right)==forward?InputBits.Right:InputBits.Left));
    }
    internal bool HasMotionCommand(MoveDefinition? move) =>
        _motionHost && move?.SourceProgram is {} p && _ownedMotions.TryGetValue(p.State,out var motion) && motion.Directions.Length>0;

    internal bool HasCommonLanding => _landingAir.HasValue;

    private bool ValidCommonClock(SourceRootNeutralState active)
    {
        if (active.NativeOpeningExitReceipt != null || active.NativeOpeningBranchReceipt != null)
            return false;
        if(active.CommonGuardCursor is {} guard)
        {
            if(!HasPublicGuard||guard.State!=active.State||guard.Time!=active.Ticks||guard.Time<1||
                guard.Animation!=active.Animation||active.CommonBackdashCursor.HasValue||active.CommonRunVelocityBits.HasValue||active.CommonWalkVelocityBits.HasValue)return false;
            try{_publicGuard!.Validate(guard);}
            catch(ArgumentException){return false;}
            return active.AnimationTick==guard.ControlTick-1&&active.AirControlTick==guard.ControlTick;
        }
        if(active.State is 120 or 130 or 131 or 140)return false;
        if(active.CommonBackdashCursor is {} bb)
        {
            if(!HasPublicBackdash||active.CommonWalkVelocityBits.HasValue||active.CommonRunVelocityBits.HasValue||
                bb.State!=active.State||bb.Time!=active.Ticks||bb.Time<1||bb.Animation!=active.Animation||
                bb.SystemVariable1!=0||active.State==0&&bb.Time>5)return false;
            try{_publicBackdash!.Validate(bb);}
            catch(ArgumentException){return false;}
            return active.AnimationTick==_publicBackdash!.Tick(bb.Animation,bb.Time-1)&&
                active.CommonBackdashDust==(bb.State==106&&bb.Time==3?new SourceCommonDustRequest(106,2,0,0,1):(SourceCommonDustRequest?)null);
        }
        if(active.State is 105 or 106||active.CommonBackdashDust.HasValue)return false;
        if(active.CommonRunVelocityBits is uint r)
        {
            if(!HasPublicRun||active.CommonWalkVelocityBits.HasValue||active.Ticks<1||
                !SourceFloat32.Finite(r)||SourceFloat32.FromFixed(SourceFloat32.Project(r))!=r)return false;
            try
            {
                if(active.State==100)
                {
                    _publicRun!.Validate(new(active.Ticks,_publicRun.RunTick(active.Ticks),r,true,0,true,true));
                    return active.Animation==100&&active.AnimationTick==_publicRun.RunTick(active.Ticks-1);
                }
                if(active.State!=0||active.Animation!=0||active.Ticks>5)return false;
                _publicRun!.ValidateExit(RunExit(active));
                return active.AnimationTick==(active.Ticks-1)%_publicRun.StandDuration;
            }
            catch(ArgumentException){return false;}
        }
        if(active.State==100)return false;
        if(active.CommonWalkVelocityBits is uint v)
        {
            if(!HasPublicWalk||!SourceFloat32.Finite(v)||SourceFloat32.FromFixed(SourceFloat32.Project(v))!=v||
                !_publicWalk!.MatchesCommittedVelocity(v,active.State,active.Ticks)|| 
                SourceFloat32.Compare(v&0x7fffffffu,SourceFloat32.FromFixed(FixedPoint.FromInt(32)))>0)return false;
            if(active.State==20)return active.Animation is 0 or 5 or 20 or 21;
            if(active.State!=0||active.Ticks>5)return false;
        }
        else if(active.State==20)return false;
        if(HasPublicCrouch && active.State is 10 or 11 or 12)
            return active.Animation==active.State && _air.TryGetValue(active.Animation,out var crouch) &&
                (active.State==11 ? active.AnimationTick==Math.Min(Math.Max(0,active.Ticks-1),crouch.Total-1) :
                    active.Ticks<=crouch.Total && active.AnimationTick==Math.Max(0,active.Ticks-1)) &&
                active.AirControlTick==Math.Min(active.Ticks,crouch.Total);
        if(active.State==40)
            return HasAuthoredJump && active.Animation==40 && active.Ticks>=0 && active.Ticks<=_authoredJumpTicks &&
                active.AirControlTick==active.Ticks && active.AnimationTick==Math.Max(0,active.Ticks-1) &&
                (HasPublicJump ? active.CommonJumpDirection is >=-1 and <=1 : active.CommonJumpDirection is null);
        if (active.State == 50)
        {
            if(!HasCommonFlight||!_air.TryGetValue(active.Animation,out var flight)||!flight.Held)return false;
            if(active.CommonDescentStartTick is int start)
                return HasDescendingFlight&&active.Animation is 44 or 45 or 46&&_commonFlight!.AnimationIds.Contains(active.Animation)&&
                    start>=1&&start<=active.Ticks&&active.AnimationTick==Math.Min(active.Ticks-start,flight.Total-1);
            return active.Animation is 41 or 42 or 43&&active.AnimationTick==Math.Min(Math.Max(0,active.Ticks-1),flight.Total-1);
        }
        if (active.State == 52)
            return active.Animation == _landingAir && active.Ticks == active.AirControlTick &&
                active.AnimationTick == Math.Max(0, active.Ticks - 1);
        return active.State == State && (active.Ticks == 0 || active.Animation is 0 or 5);
    }

    internal bool AdmitsAuthoredPrep(FighterState actor) =>
        HasAuthoredJump && actor.SourceNeutral is {State:40,Ticks:>0} prep &&
        actor.Health>0 && actor.LogicState==FighterLogicState.PreJump && actor.MoveId is null &&
        actor.PositionY==FixedPoint.Zero && actor.VelocityX==FixedPoint.Zero && actor.VelocityY==FixedPoint.Zero &&
        actor.SourceVelocityX==FixedPoint.Zero && actor.SourceVelocityY==FixedPoint.Zero && !actor.SourceVelocitySet &&
        actor.PhaseRemainingFrames==_authoredJumpTicks-prep.Ticks+1;

    internal SourceRootNeutralState StepAuthoredPrep(SourceRootNeutralState? prior,int frame,int remaining,bool holdBack=false,bool holdForward=false)
    {
        if(!HasAuthoredJump) throw new ArgumentException("Missing authored preparation.");
        var prep=prior is {State:40} ? prior : new SourceRootNeutralState(_fingerprint,40,0,40,0,frame){AirControlTick=0,CommonJumpDirection=HasPublicJump?0:null};
        Validate(prep);
        if(prep.Ticks>=_authoredJumpTicks || remaining!=_authoredJumpTicks-prep.Ticks)
            throw new InvalidOperationException("Authored AIR 40 and host preparation clock diverged.");
        if(_publicJump is not null)
        {
            var local=_publicJump.Execute(new(prep.Ticks,prep.CommonJumpDirection!.Value,0),holdBack,holdForward);
            if(local.RequestedState.HasValue||local.Control||local.Time!=prep.Ticks+1)
                throw new InvalidOperationException("Public preparation requested an early transfer.");
            prep=prep with {CommonJumpDirection=local.Direction};
        }
        return CommitPreparedFinite(prep,new(40,prep.AnimationTick,prep.AirControlTick!.Value,true)).State;
    }

    internal JumpLaunch AuthoredDeparture(FighterState before,JumpLaunch proposed,bool holdBack=false,bool holdForward=false)
    {
        if(!AdmitsAuthoredPrep(before) || before.SourceNeutral!.Ticks!=_authoredJumpTicks)
            throw new ArgumentException("Authored departure requires the committed AIR-end boundary.");
        Validate(before.SourceNeutral);
        if(_publicJump is not null)
        {
            var prep=before.SourceNeutral!;
            var local=_publicJump.Execute(new(prep.Ticks,prep.CommonJumpDirection!.Value,0),holdBack,holdForward);
            if(local.RequestedState!=50||!local.Control)throw new InvalidOperationException("Public jump did not request owned flight.");
            var x=SourceFloat32.Project(local.VelocityX);
            var y=SourceFloat32.Project(local.VelocityY);
            return new JumpLaunch(proposed.Kind,before.Facing==Facing.Right?x:-x,-y);
        }
        return new JumpLaunch(proposed.Kind,FixedPoint.Zero,FixedPoint.FromInt(_authoredJumpVelocity));
    }

    private SourceRootNeutralState SeedPublicCrouch(int state,int frame) =>
        new(_fingerprint,state,0,state,0,frame){AirControlTick=0};

    internal SourceRootNeutralState StepPublicCrouch(SourceRootNeutralState? prior,FighterState actor,int frame,bool down)
    {
        if(_publicCrouch is null || actor.Health<=0 || actor.PositionY!=FixedPoint.Zero ||
            actor.VelocityX!=FixedPoint.Zero || actor.VelocityY!=FixedPoint.Zero || actor.MoveId is not null)
            throw new ArgumentException("Public crouch requires its stationary host.");
        var current=prior is {State:10 or 11 or 12} ? prior : SeedPublicCrouch(10,frame);
        if(current.State==11&&!down)current=SeedPublicCrouch(12,frame);
        Validate(current);
        SourceCommonCrouchTick Execute(SourceRootNeutralState s) =>
            _publicCrouch.Execute(new(s.State,s.Ticks,s.Animation,
                s.State==11?checked(s.Ticks+1):s.AirControlTick!.Value-_air[s.Animation].Total,0,true));
        var tick=Execute(current);
        if(tick.RequestedState==11)
        {
            current=SeedPublicCrouch(11,frame);
            tick=Execute(current);
        }
        else if(tick.RequestedState==0)
            return StepCommon(Seed(frame,current.Animation,current.AnimationTick),actor,frame).State;
        if(tick.RequestedState.HasValue||!tick.After.Control||tick.After.VelocityX!=0||tick.After.Animation!=current.Animation||
            _publicCrouch.AdvanceClock(tick).VelocityX!=0)
            throw new InvalidOperationException("Unproved public crouch controller result.");
        return CommitPreparedFinite(current,new(current.Animation,current.AnimationTick,current.AirControlTick!.Value,true)).State;
    }

    internal bool OwnsPublicGuard(FighterState fighter,RelativeInput input,bool threat)
    {
        if(!HasPublicGuard||fighter.MoveId is not null)return false;
        if(fighter.SourceNeutral?.CommonGuardCursor.HasValue==true)return true;
        return threat&&input.Back&&!input.Up&&input.Attacks==InputBits.None&&
            fighter.SourceNeutral is {State:0 or 11,Ticks:>0,CommonWalkVelocityBits:null,CommonRunVelocityBits:null,CommonBackdashCursor:null}&&
            fighter.LogicState is FighterLogicState.Standing or FighterLogicState.Crouching&&AdmitsMotion(fighter);
    }
    internal bool AdmitsGuardCursor(FighterState actor)
    {
        if(!HasPublicGuard||actor.SourceNeutral?.CommonGuardCursor is not {} guard)return false;
        return actor.Health>0&&actor.MoveId is null&&actor.LogicState==(guard.Posture=="C"?FighterLogicState.Crouching:FighterLogicState.Standing)&&
            actor.PositionY==FixedPoint.Zero&&actor.VelocityX==FixedPoint.Zero&&actor.VelocityY==FixedPoint.Zero&&
            actor.SourceVelocityX==FixedPoint.Zero&&actor.SourceVelocityY==FixedPoint.Zero&&!actor.SourceVelocitySet;
    }
    internal SourceRootNeutralState StepPublicGuard(FighterState actor,int frame,RelativeInput input,bool threat)
    {
        if(!HasPublicGuard||actor.SourceNeutral is not {} prior||!AdmitsMotion(actor)||actor.MoveId is not null)
            throw new ArgumentException("Invalid source guard owner.");
        Validate(prior);
        var before=prior.CommonGuardCursor??_publicGuard!.Enter(actor.LogicState==FighterLogicState.Crouching,true);
        var step=_publicGuard!.Step(before,input.Back,input.Down,threat);var g=step.After;
        if(step.ReturnState is int target)
        {
            if(target==11)return ReturnToPublicCrouch(actor,frame);
            if(target==0)return StepCommon(Seed(frame,g.Animation,Math.Max(0,g.ControlTick-1)),actor,frame).State;
            throw new ArgumentException("Unproved ground guard return.");
        }
        var next=new SourceRootNeutralState(_fingerprint,g.State,g.Time,g.Animation,g.ControlTick-1,
            prior.CommonGuardCursor.HasValue&&prior.State==g.State&&step.FirstTransfer is null?prior.EntryFrame:frame)
            {AirControlTick=g.ControlTick,CommonGuardCursor=g};
        Validate(next);return next;
    }

    internal SourceRootNeutralState StepGuardHitReturn(FighterState actor,int frame,RelativeInput input,
        bool threat,SourceCommonGuardHitFrame terminal,int target)
    {
        if(!HasPublicGuard||GuardContactOwner is null||actor.SourceGuardReaction is null||
            actor.LogicState!=FighterLogicState.Blockstun||actor.SourceNeutral is not null||
            actor.MoveId is not null||actor.PositionY!=FixedPoint.Zero||actor.VelocityX!=FixedPoint.Zero||
            actor.VelocityY!=FixedPoint.Zero)
            throw new ArgumentException("Unproved guard hit return owner.");
        var step=_publicGuard!.FromHitReturn(terminal,target,input.Back,input.Down,threat);
        // 130/131 and a possible same-tick 140 run here. A nonempty
        // finite 140 AIR cannot finish on its very first executed tick.
        if(step.ReturnState.HasValue)
            throw new ArgumentException("Unproved immediate guard-end completion.");
        var g=step.After;
        var next=new SourceRootNeutralState(_fingerprint,g.State,g.Time,g.Animation,g.ControlTick-1,frame)
            {AirControlTick=g.ControlTick,CommonGuardCursor=g};
        Validate(next);return next;
    }

    internal SourceRootNeutralState StepGroundHitReturn(FighterState actor,int frame,SourceGroundHitFrame terminal,int target)
    {
        if(GroundHitContactOwner is null||actor.SourceGroundHitReaction is null||!terminal.TerminalRequested||!terminal.Control||
            actor.LogicState!=FighterLogicState.Hitstun||actor.SourceNeutral is not null||!AdmitsMotion(actor)||
            terminal.VelocityX!=0||actor.MoveId is not null)
            throw new ArgumentException("Unproved ordinary source return owner.");
        if(target==11&&terminal.Posture=="C")return ReturnToPublicCrouch(actor,frame);
        if(target!=0||terminal.Posture!="S"||terminal.Animation is <5000 or >5027)
            throw new ArgumentException("Unproved ordinary source return.");
        // State 0's actual body selects 0 from the incoming non-5 AIR.
        // The branch does not read AnimTime on that input. Commit exactly
        // one new AIR tick, rather than a preseeded idle approximation.
        var tick=_common!.Execute(new(0,terminal.Animation,0,0,0,true,true,0));
        if(tick.RequestedState.HasValue||!tick.After.Control||tick.After.Animation!=0||tick.After.VelocityX!=0||tick.After.VelocityY!=0)
            throw new ArgumentException("Unproved ordinary standing return body.");
        var seed=Seed(frame,null,0);
        return CommitPreparedFinite(seed,new(0,0,0,true)).State;
    }

    internal bool OwnsPublicBackdash(FighterState fighter,RecognitionState recognition,InputBits raw,int frame)
    {
        if(!HasPublicBackdash||fighter.MoveId is not null)return false;
        if(fighter.SourceNeutral?.CommonBackdashCursor.HasValue==true)return true;
        if(fighter.LogicState!=FighterLogicState.Standing||
            fighter.SourceNeutral is not {State:0,Ticks:>0,CommonWalkVelocityBits:null,CommonRunVelocityBits:null}||
            raw!=(fighter.Facing==Facing.Right?InputBits.Left:InputBits.Right))return false;
        var d=recognition.Directions;
        return d.Count>=3&&d[^1].Direction==CommandDirection.Back&&d[^1].Frame==frame&&
            d[^2].Direction==CommandDirection.Neutral&&d[^3].Direction==CommandDirection.Back&&frame-d[^3].Frame<=_backdashWindow;
    }
    internal bool AdmitsBackdashCursor(FighterState actor)
    {
        if(!HasPublicBackdash||actor.SourceNeutral?.CommonBackdashCursor is not {} bb)return false;
        var height=SourceFloat32.Project(bb.PositionY);
        var posture=bb.State==105?FighterLogicState.BackDash:bb.State==106?FighterLogicState.BackDashLanding:FighterLogicState.Standing;
        return actor.Health>0&&actor.MoveId is null&&actor.LogicState==posture&&
            actor.PositionY==(height<FixedPoint.Zero?-height:FixedPoint.Zero)&&actor.VelocityX==FixedPoint.Zero&&actor.VelocityY==FixedPoint.Zero&&
            actor.SourceVelocityX==FixedPoint.Zero&&actor.SourceVelocityY==FixedPoint.Zero&&!actor.SourceVelocitySet&&
            actor.StunRemainingFrames==(bb.State==106?8-bb.Time:0);
    }
    internal (SourceRootNeutralState State,FixedPoint Displacement,FixedPoint Height) StepPublicBackdash(FighterState actor,int frame)
    {
        if(!HasPublicBackdash||actor.SourceNeutral is not {} prior||!AdmitsMotion(actor)||actor.MoveId is not null)
            throw new ArgumentException("Invalid source backdash owner.");
        Validate(prior);
        var before=prior.CommonBackdashCursor??_publicBackdash!.Enter();
        var step=_publicBackdash!.Step(before,SourceFloat32.FromFixed(FixedPoint.One));var bb=step.After;
        int draw=_publicBackdash.Tick(bb.Animation,bb.Time-1);
        var next=new SourceRootNeutralState(_fingerprint,bb.State,bb.Time,bb.Animation,draw,
            prior.CommonBackdashCursor.HasValue&&prior.State==bb.State?prior.EntryFrame:frame)
            {AirControlTick=draw+1,CommonBackdashCursor=bb.State!=0||bb.Time==1||bb.VelocityX!=0?bb:null,CommonBackdashDust=step.Dust};
        Validate(next);
        var dx=SourceFloat32.Project(step.LocalDisplacementX);var y=SourceFloat32.Project(bb.PositionY);
        if(SourceFloat32.FromFixed(dx)!=step.LocalDisplacementX||SourceFloat32.FromFixed(y)!=bb.PositionY)
            throw new ArgumentException("Lossy backdash projection.");
        return (next,actor.Facing==Facing.Right?dx:-dx,(y<FixedPoint.Zero?-y:FixedPoint.Zero));
    }

    internal bool OwnsPublicRun(FighterState fighter,RecognitionState recognition,InputBits raw,int frame)
    {
        if(!HasPublicRun||fighter.LogicState!=FighterLogicState.Standing||fighter.MoveId is not null)return false;
        if(fighter.SourceNeutral?.CommonBackdashCursor.HasValue==true)return false;
        if(fighter.SourceNeutral?.CommonRunVelocityBits.HasValue==true)return true;
        if(fighter.SourceNeutral is not {State:0,Ticks:>0,CommonWalkVelocityBits:null}||
            raw!=(fighter.Facing==Facing.Right?InputBits.Right:InputBits.Left))return false;
        var d=recognition.Directions;
        return d.Count>=3&&d[^1].Direction==CommandDirection.Forward&&d[^1].Frame==frame&&
            d[^2].Direction==CommandDirection.Neutral&&d[^3].Direction==CommandDirection.Forward&&
            frame-d[^3].Frame<=_runWindow;
    }

    private SourceCommonRunExit RunExit(SourceRootNeutralState current) =>
        new(new SourceCommonFrame(current.Ticks,0,
            -(_publicRun!.StandDuration-current.Ticks%_publicRun.StandDuration),
            current.CommonRunVelocityBits!.Value,0,true,true,0),current.Ticks==1,current.Ticks==1);

    internal (SourceRootNeutralState State,FixedPoint Displacement) StepPublicRun(FighterState actor,int frame,bool forward)
    {
        if(!HasPublicRun||actor.SourceNeutral is not {} prior||!AdmitsMotion(actor)||
            actor.LogicState!=FighterLogicState.Standing||actor.MoveId is not null||prior.CommonWalkVelocityBits.HasValue)
            throw new ArgumentException("Invalid source run owner.");
        Validate(prior);
        uint scale=SourceFloat32.FromFixed(FixedPoint.One);
        SourceCommonRunStep step;
        if(prior.State==100)
            step=_publicRun!.Step(new(prior.Ticks,_publicRun.RunTick(prior.Ticks),prior.CommonRunVelocityBits!.Value,true,0,true,true),forward,scale);
        else if(prior.CommonRunVelocityBits.HasValue)
            step=_publicRun!.StepNeutral(RunExit(prior),scale);
        else
        {
            if(prior.State!=0||!forward)throw new ArgumentException("Invalid source FF entry.");
            step=_publicRun!.Step(_publicRun.Enter(0,true,0),true,scale);
        }
        SourceRootNeutralState next;
        if(step.Run is {} run)
        {
            int draw=_publicRun!.RunTick(run.Time-1);
            next=new(_fingerprint,100,run.Time,100,draw,prior.State==100?prior.EntryFrame:frame)
                {AirControlTick=draw+1,CommonRunVelocityBits=run.VelocityX};
        }
        else
        {
            var stop=step.Exit!.Value.Standing;int draw=(stop.Time-1)%_publicRun!.StandDuration;
            next=new(_fingerprint,0,stop.Time,0,draw,prior.State==100?frame:prior.EntryFrame)
                {AirControlTick=draw+1,CommonRunVelocityBits=stop.Time==1||stop.VelocityX!=0?stop.VelocityX:null};
        }
        var dx=SourceFloat32.Project(step.LocalDisplacementX);
        if(SourceFloat32.FromFixed(dx)!=step.LocalDisplacementX)throw new ArgumentException("Lossy run displacement.");
        Validate(next);
        return (next,actor.Facing==Facing.Right?dx:-dx);
    }

    internal bool OwnsPublicWalk(FighterState fighter,bool back,bool forward) =>
        HasPublicWalk && fighter.LogicState==FighterLogicState.Standing &&
        (fighter.SourceNeutral?.CommonWalkVelocityBits.HasValue==true ||
         fighter.SourceNeutral is {State:0} && back!=forward);

    internal (SourceRootNeutralState State,FixedPoint Displacement) StepPublicWalk(FighterState actor,int frame,bool back,bool forward)
    {
        if(_publicWalk is null || _common is null || actor.SourceNeutral is not {} prior || prior.State is not (0 or 20) ||
            actor.LogicState!=FighterLogicState.Standing || actor.MoveId is not null||actor.PositionY!=FixedPoint.Zero ||
            actor.VelocityX!=FixedPoint.Zero||actor.VelocityY!=FixedPoint.Zero)
            throw new ArgumentException("Public walking requires its stationary source owner.");
        uint velocity=prior.CommonWalkVelocityBits??0;
        SourceRootNeutralState current=prior;
        bool moving=back!=forward;
        if(moving && prior.State!=20)
            current=new(_fingerprint,20,0,prior.Animation,prior.AnimationTick,frame)
                {AirControlTick=prior.AirControlTick,CommonWalkVelocityBits=velocity};
        if(!moving&&prior.State==20)
            current=Seed(frame,prior.Animation,prior.AnimationTick) with {CommonWalkVelocityBits=velocity};
        Validate(current);
        int raw=current.AirControlTick!.Value;
        SourceCommonWalkFrame projected;
        if(moving)
            projected=_publicWalk.Execute(new(current.Ticks,current.Animation,raw-_air[current.Animation].Total,velocity,true),back,forward);
        else
        {
            var stop=_common.Execute(new(current.Ticks,current.Animation,raw-_air[current.Animation].Total,velocity,0,true,true,0));
            if(stop.RequestedState.HasValue||!stop.After.Control||stop.After.VelocityY!=0)throw new InvalidOperationException("Unproved public stand stop.");
            projected=new(stop.After.Time,stop.After.Animation,stop.After.AnimTime,stop.After.VelocityX,stop.After.Control);
        }
        var result=_publicWalk.AdvanceStandPhysics(projected,SourceFloat32.FromFixed(FixedPoint.One));
        var displacement=SourceFloat32.Project(result.LocalDisplacementX);
        if(SourceFloat32.FromFixed(displacement)!=result.LocalDisplacementX)throw new ArgumentException("Lossy public walk displacement.");
        bool changed=projected.Animation!=current.Animation;
        var updated=CommitPreparedFinite(current,new(projected.Animation,changed?0:current.AnimationTick,changed?0:raw,false)).State;
        updated=updated with {CommonWalkVelocityBits=moving||result.VelocityAfterX!=0?result.VelocityAfterX:null};
        Validate(updated);
        return (updated,actor.Facing==Facing.Right?displacement:-displacement);
    }

    internal SourceRootNeutralState SeedCommonFlight(int frame) => HasCommonFlight
        ? new SourceRootNeutralState(_fingerprint,50,0,41,0,frame) { AirControlTick=0 }
        : throw new ArgumentException("Missing owned flight.");

    internal bool AdmitsDescendingFlightCursor(FighterState actor)
    {
        if(!HasDescendingFlight)return true;
        if(actor.SourceNeutral is not {State:50,Ticks:>0} flight)return false;
        int ascent=flight.Animation>=44?flight.Animation-3:flight.Animation;
        if(ascent is <41 or >43)return false;
        if(!_commonFlight!.AnimationIds.Contains(ascent+3))return !flight.CommonDescentStartTick.HasValue;
        // Committed host velocity includes this tick's gravity. Reconstruct
        // the first pre-physics source Y and the exact strict threshold edge
        // in the already admitted fixed-point free-flight clock.
        long g=SourceFloat32.Project(_commonFlight.GravityBits).RawValue;
        if(g<=0)return false;
        Int128 initial=-(Int128)actor.VelocityY.RawValue-(Int128)g*flight.Ticks;
        Int128 threshold=FixedPoint.FromInt(-2).RawValue;
        Int128 first=initial>threshold?1:(threshold-initial)/g+2;
        if(first>flight.Ticks)return !flight.CommonDescentStartTick.HasValue;
        return first>=1&&flight.CommonDescentStartTick==first;
    }

    internal SourceRootNeutralState StepCommonFlight(SourceRootNeutralState current, FighterState actor,
        FixedPoint hostGravity)
    {
        Validate(current);
        if (_commonFlight is null || actor.LogicState != FighterLogicState.Airborne || actor.MoveId is not null ||
            actor.PositionY <= FixedPoint.Zero || actor.Health <= 0)
            throw new ArgumentException("Flight body is outside its live host.");
        // Free-jump takeoff was selected by the existing host. Its position
        // uses old velocity, then gravity, as in the pinned source posUpdate.
        // This controller owns AIR selection and clock, not a second physics tick.
        var localX=actor.Facing==Facing.Right?actor.VelocityX:-actor.VelocityX;
        var localY=-actor.VelocityY-hostGravity;
        var frame=new SourceCommonFrame(current.Ticks,current.Animation,
            checked(current.CommonDescentStartTick is int start?current.Ticks-start+2:current.Ticks+1),
            SourceFloat32.FromFixed(localX),SourceFloat32.FromFixed(localY),true,true,0,
            current.CommonDescentStartTick.HasValue?2:0);
        var tick=_commonFlight.Execute(frame);
        var advanced=_commonFlight.AdvanceClock(tick);
        bool descended=tick.After.Animation is 44 or 45 or 46;
        if(tick.RequestedState.HasValue || tick.After.Fired != (descended?2:0) || tick.After.SystemVariable1 != 0 ||
           !tick.After.Control || !_commonFlight.AnimationIds.Contains(tick.After.Animation) ||
           (descended&&(!HasDescendingFlight||!current.CommonDescentStartTick.HasValue&&tick.After.Animation!=current.Animation+3)) ||
           advanced.VelocityX!=SourceFloat32.FromFixed(localX) ||
           advanced.VelocityY!=SourceFloat32.FromFixed(-actor.VelocityY))
            throw new InvalidOperationException("Unproved source common flight transition or host physics.");
        bool changed=tick.After.Animation!=current.Animation;
        var committed=CommitPreparedFinite(current,new(tick.After.Animation,changed?0:current.AnimationTick,
            changed?0:current.AirControlTick!.Value,false)).State;
        if(descended)committed=committed with{CommonDescentStartTick=current.CommonDescentStartTick??committed.Ticks};
        Validate(committed);return committed;
    }

    internal SourceRootNeutralState SeedCommonLanding(int frame) =>
        new(_fingerprint, 52, 0, _landingAir ?? throw new ArgumentException("Missing owned landing."), 0, frame)
            { AirControlTick = 0 };

    internal (SourceRootNeutralState State, bool StopVelocity) StepCommon(
        SourceRootNeutralState current, FighterState actor, int frameNumber)
    {
        Validate(current);
        if (_common == null || !AdmitsMotion(actor) || !current.AirControlTick.HasValue)
            throw new ArgumentException("Common entry outside the live stationary root host.");
        int raw = current.AirControlTick.Value;
        if (current.State == 52)
        {
            // The selected StateDef sets ctrl=0 and velset=0,0. The host
            // already committed floor contact. No extra physics or AIR tick.
            if (raw < _air[current.Animation].Total)
                return CommitPreparedFinite(current, new(current.Animation, current.AnimationTick, raw, true));
            // AnimTime=0 gives ctrl=1 and immediately runs the selected ZSS
            // with the outgoing finite cursor, before the next input phase.
            current = Seed(frameNumber, current.Animation, current.AnimationTick);
        }
        var frame = new SourceCommonFrame(current.Ticks, current.Animation, raw - _air[current.Animation].Total,
            SourceFloat32.FromFixed(actor.VelocityX), SourceFloat32.FromFixed(actor.VelocityY),
            Control: true, Alive: actor.Health > 0, SystemVariable1: 0);
        var tick = _common.Execute(frame);
        if (tick.RequestedState.HasValue || !tick.After.Control || tick.After.VelocityX != 0 || tick.After.VelocityY != 0)
            throw new InvalidOperationException("Unlinked common root transfer or motion.");
        bool changed = tick.After.Animation != current.Animation;
        return CommitPreparedFinite(current, new(tick.After.Animation,
            changed ? 0 : current.AnimationTick, changed ? 0 : raw, true));
    }
}
