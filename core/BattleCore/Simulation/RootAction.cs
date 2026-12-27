using System.Text.Json.Serialization;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

internal readonly record struct RootGate(int List, int Index, string Result, int? Read);
internal readonly record struct RootEntry(int Owner, int Number, int Animation, int Clock, RootContact Contact);

// Diagnostics are outputs of the transaction, never replay inputs.
internal sealed record RootTrace(IReadOnlyList<string> Path, IReadOnlyList<RootGate> Gates,
    IReadOnlyList<RootEntry> Headers, IReadOnlyList<string> Clocks,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<RootParentWrite>? ParentWrites=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] CommandBirthRead? Creation=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] RootSoundRequest? Sound=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] CommandLaunchCheck? LaunchCheck=null);

// One invocation per actor per Step. Nothing on this object survives a commit.
internal sealed partial class RootAction
{
    private readonly RootReversalPlan _plan;
    private readonly int _seat;
    private readonly int _frame;
    private readonly bool _hitPause;
    private readonly bool _paused;
    private readonly List<string> _path = [];
    private readonly List<RootGate> _gates = [];
    private readonly List<RootEntry> _headers = [];
    private readonly List<string> _clocks = [];
    private RootReversalState _s;
    private readonly List<RootParentWrite> _parentWrites=[];
    private bool _commandSelected;
    private bool _firstBody;
    private CommandBirthRead? _creation;
    private RootSoundRequest? _sound;
    private CommandLaunchCheck? _launchCheck;
    internal RootFreeze? Freeze { get; private set; }
    internal RootTrace Trace => new(_path.AsReadOnly(), _gates.AsReadOnly(), _headers.AsReadOnly(), _clocks.AsReadOnly(),
        Own.CommandHelpers is null && Own.SourceBirth is null ? null : _parentWrites.AsReadOnly(), _creation, _sound, _launchCheck);
    private RootBank Own => _plan.Bank(_seat);
    private bool Owned => _s.CodeOwner == _seat;
    internal bool Interrupt => _commandSelected || _s.Pending && Owned && _s.Contact.MoveReversed > 0;
    internal bool LocksAction => Interrupt || !Owned ||
        !_s.Ctrl && _s.Number > 0 && !_s.Pending && !(_opponent == CommandBranch.Jump && _s.Number == 40);

    internal RootAction(RootReversalPlan plan, BattleState state, FrameInput input, int seat)
    {
        _plan = plan;
        _seat = seat;
        _frame = state.Frame;
        var actor = state.Fighter(seat);
        _received = state.Fighter(1-seat).RootReversal?.SourceCommands?.Impact?.Reaction;
        _s = actor.RootReversal ?? RootReversalState.Birth(plan.Key, seat);
        _hitPause = actor.HitstopRemainingFrames > 0;
        _paused = state.SuperPause.Frozen(seat);
        if (Own.SourceBirth is { Launch: not null } && Own.SourceBirth.Impact?.Branch == null && _s.Number == 1100 &&
            (input.ForPlayer(0) != 0 || input.ForPlayer(1) != 0))
            throw new NotSupportedException("Only neutral continuation of the command body is proved.");
        if (_paused) return;
        var bits = input.ForPlayer(seat);

        bool recognized = false;
        if (Own.CommandHelpers != null || Own.SourceBirth != null)
        {
            var definition=plan.Roster.Fighter(seat);
            var sampled=actor.RecognitionState.Advance(bits,actor.Facing,state.Frame,seat,definition.Commands,
                useCommandPriority:definition.UseCommandPriority,inHitPause:_hitPause, sourceHistory: true);
            string command = Own.CommandHelpers?.CommandId ?? SourceObjectPlan.CommandBirth.Motion;
            recognized = sampled.Buffer.Any(b => b.Match.CommandId == command && b.Match.RecognizedFrame == _frame);
            if (Own.CommandHelpers is {} helper)
                _s = _s with { CommandHelpers = helper.Sample(_s.CommandHelpers ?? RootCommandHelperState.Fresh,
                    _frame, recognized, _hitPause) };
        }
        var live = Own.SourceBirth?.Impact?.Begin(state, input, seat, Own.SourceBirth.Phase(_frame));
        if (Owned) Run(-3, bits);
        Run(-2, bits);
        if (Own.SourceBirth is {} birth)
        {
            if (!Owned || _s.Contact.MoveReversed > 0 || state.Projectiles.Count != 0 ||
                birth.Phase(_frame) != 2 && (input.ForPlayer(0) != 0 || input.ForPlayer(1) != 0 || _hitPause))
                throw new NotSupportedException("Outside the witnessed human opening and contact domain.");
            var source = birth.Begin(plan.Key, seat, _frame, actor.Facing, _hitPause, recognized,
                _s.SourceCommands, out var read);
            if (live != null) source = source with { Impact = live };
            _creation = read;
            _s = _s with { SourceCommands = source };
            if (!_hitPause) _gates.Add(new(-2, birth.Slice.SetOrdinal, read.Assigned ? "write" : "no", null));
            _gates.Add(new(-2, birth.Slice.HelperOrdinal, read.Count == 0 ? "create" : "exists", read.Count));
        }
        if (Owned) Run(-1, bits);
        ObservePeer(state, bits);
    }

    private void Run(int list, InputBits bits)
    {
        _path.Add(list.ToString());
        foreach (var rule in Own.List(list))
        {
            if (_hitPause && _s.HitPauseJumpIndex == rule.Index)
            {
                _gates.Add(new(list, rule.Index, "repeat", null));
                continue;
            }
            if (_hitPause && !rule.IgnoreHitPause) continue;
            switch (rule)
            {
                case RootRead reader:
                    _gates.Add(new(list, rule.Index, "read", reader.Read(_s.Contact)));
                    break;
                case RootSelf route:
                    int? read = route.Palette == Own.Palette ? _s.Contact.MoveReversed : null;
                    _gates.Add(new(list, rule.Index, read > 0 ? "yes" : "no", read));
                    if (read is > 0)
                    {
                        Select(_seat, RootBank.Destination(route, _s.Pose), list, rule.Index);
                        return; // Only this list is short-circuited.
                    }
                    break;
                case RootOverride command:
                    if (_s.Pending && _s.Contact.MoveReversed > 0 && (bits & command.Button) != 0)
                    {
                        Select(_seat, command.Number, list, command.Index);
                        return;
                    }
                    break;
                case RootBufferedRoute route:
                    var source = _s.SourceCommands;
                    bool live = (source?.CommandRemaining ?? _s.CommandHelpers!.CommandRemaining) > 0;
                    int parent = source?.Parent(_seat) ?? _s.CommandHelpers!.ParentValue;
                    int expected = Own.SourceBirth?.Slice.ParentValue ?? Own.CommandHelpers!.Value;
                    // The pinned command expression reads both operands even when live.
                    _gates.Add(new(list, rule.Index, live ? "command-live" : "command-expired", parent));
                    bool cancel = source?.Impact?.Branch?.Kind == CommandBranch.Near && _s.Number == 205 &&
                        _s.Contact.MoveContact is >= 1 and <= 5 && source.Launch == null;
                    if ((_s.Ctrl || cancel) && _s.Pose != RootPose.Air && (live || parent == expected))
                    {
                        if (source != null && !cancel && (live || _s.Number != 0))
                            throw new NotSupportedException("Only the expired, grounded parent latch has a proved destination.");
                        Select(_seat,route.Number,list,route.Index);
                        _commandSelected=true;
                        return;
                    }
                    break;
                case RootFreeze p:
                    if (_s.Contact.MoveHit == 1 && (bits & p.Button) != 0)
                    {
                        if (Freeze != null) throw new NotSupportedException("Competing pauses.");
                        Freeze = p;
                    }
                    break;
                default: throw new NotSupportedException("Unproved global controller.");
            }
        }
    }

    private void Mark(string code) => _clocks.Add($"{code}@{_s.Animation}/{_s.AnimationTime}");

    private void BodyCall()
    {
        _path.Add(_s.Number.ToString());
        Mark($"P{_s.Number}");
    }

    private void Select(int owner, int number, int? from, int index = -1)
    {
        Mark($"S{from ?? 0}>{number}");
        _path.Add(from.HasValue ? $"S{from}>{number}" : $"engine>{number}");
        _s = _s with { CodeOwner = owner, Previous = _s.Number, Number = number, Time = 0,
            Pending = true, Ctrl = false, HitPauseJumpIndex = _hitPause ? index : -1 };
    }

    private void Initialize(bool ctrl, int? animation, bool persist)
    {
        Mark($"I{_s.Number}");
        _s = _s with { AnimationOwner = animation.HasValue ? _s.CodeOwner : _s.AnimationOwner,
            Pending = false, Ctrl = ctrl, Contact = persist ? _s.Contact : _s.Contact.Clear(),
            Animation = animation ?? _s.Animation, AnimationTime = animation.HasValue ? 0 : _s.AnimationTime };
        _path.Add($"I{_s.Number}");
        _headers.Add(new(_s.CodeOwner, _s.Number, _s.Animation, _s.AnimationTime, _s.Contact));
    }

    // After actual input selection, before collision. A frozen call can enter
    // the new list, but none of the admitted headers/body rules can run yet.
    internal void Body(FighterState before, FighterState candidate)
    {
        if (_paused) return;
        _firstBody = before.RootReversal == null;
        if (_hitPause)
        {
            BodyCall();
            if (_s.Pending) BodyCall();
            return;
        }

        if (_received != null)
        {
            ReceiveBody(_received);
            return;
        }
        if (PeerBody(candidate)) return;
        if (candidate.MoveId is string id)
        {
            if (!Owned || _s.Pending) throw new NotSupportedException("Unexpected competing command.");
            var move = Own.Move(id);
            if (candidate.MoveStartedFrame == _frame)
            {
                Select(_seat, move.Number, -1);
                var posture = _plan.Roster.Fighter(_seat).FindMoveById(id)!.AllowedFrom;
                _s = _s with { Pose = posture switch {
                    MoveAllowedStates.Standing => RootPose.Standing,
                    MoveAllowedStates.Crouching => RootPose.Crouching,
                    MoveAllowedStates.Airborne => RootPose.Air,
                    _ => throw new NotSupportedException("Missing action posture.")
                }};
                Initialize(false, move.Animation, false);
            }
            BodyCall();
            if (_plan.Roster.Fighter(_seat).FindMoveById(id)!.ContactResetTicks.Contains(candidate.MoveElapsedFrames))
                _s = _s with { Contact = _s.Contact.Clear() };
        }
        else if (!_s.Pending && (before.IsInMove || _s.Number == 0))
        {
            if (before.IsInMove)
            {
                Select(_seat, 0, null);
                Initialize(true, 0, false);
            }
            // With no authored reaction bank, Core alone owns basic stun.
            // This seat cannot start a root command during that stun.
            _s = _s with { Ctrl = candidate.StunRemainingFrames == 0 && candidate.Health > 0,
                Pose = candidate.IsAirborne ? RootPose.Air :
                candidate.LogicState == FighterLogicState.Crouching ? RootPose.Crouching : RootPose.Standing };
            BodyCall();
        }
        else
        {
            if (!Owned && candidate.LogicState is not (FighterLogicState.Hitstun or FighterLogicState.AirHitstun))
                throw new NotSupportedException("Borrowed body exit not proved.");
            while (true)
            {
                var h = _plan.Bank(_s.CodeOwner).Header(_s.Number);
                if (_s.Pending) Initialize(h.Ctrl, h.Animation, h.MoveHitPersist);
                BodyCall();
                if (Own.SourceBirth?.Slice is {} slice && _s.Number == slice.TargetState)
                {
                    if (_s.AnimationTime != _s.Time ||
                        _s.Time >= slice.BodyStopTime && Own.SourceBirth.Launch == null)
                        throw new NotSupportedException("Unlinked projectile and effect boundary in the command body.");
                    if (_s.Time == 0)
                    {
                        _sound = new(_seat, _s.Number, 1, slice.SoundGroup, slice.SoundNumber, slice.SoundChannel);
                        if (Own.SourceBirth.Launch != null) _path.Add("1100#1");
                    }
                    if (Own.SourceBirth.Launch is {} plan && _s.AnimationTime == plan.Trigger)
                    {
                        _sound = plan.Sound(_seat);
                        _path.Add("1100#2");
                        var commands = _s.SourceCommands!;
                        var projectile = plan.Projectile(_s, candidate, _frame);
                        if (commands.Impact is {} live)
                            commands = commands with { Impact = live with { Payload = CommandImpactPlan.Latch(live.Random.V50) } };
                        _path.Add("1100#3");
                        _s = _s with { SourceCommands = commands with { Launch = plan.WithEffect(projectile, candidate) } };
                        _path.Add("1100#4");
                    }
                }
                if (_s.Time != 0) break;
                int? change = h.Alternate is {} alt && alt.Previous == _s.Previous ? alt.Animation : h.ChangeAnimation;
                if (change is int action)
                    _s = _s with { AnimationOwner = _s.CodeOwner, Animation = action, AnimationTime = 0 };
                if (h.Next is not int next || h.ExceptPrevious == _s.Previous) break;
                Select(_s.CodeOwner, next, h.Number);
            }
        }
        _s = _s with { Time = checked(_s.Time + 1) };
    }

    internal void ExecuteCommandHelpers()
    {
        if (_paused && Own.SourceBirth?.Launch != null) return;
        if (Own.SourceBirth is {} birth)
        {
            _s = _s with { SourceCommands = birth.Execute(_s.SourceCommands!, _seat, _frame, _s.Ctrl, _firstBody, _parentWrites) };
            foreach (var item in _s.SourceCommands.Objects.Instances) _path.Add($"helper:{item.SourceId}");
            if (_s.SourceCommands.Impact is {} live)
                _s = _s with { SourceCommands = _s.SourceCommands with {
                    Impact = live with { Random = live.Random.AfterBody(_s) }
                } };
        }
        if(Own.CommandHelpers is {} helper)
            _s=_s with {CommandHelpers=helper.Execute(_s.CommandHelpers!,_frame,_s.Ctrl,_parentWrites)};
    }

    // Both roots and the two command children have already acted. Never
    // expose an event or commit the pending objects if contact is unproved.
    internal void CheckCommandLaunch(FighterState[] fighters, RootAction other)
    {
        if (_s.SourceCommands is not { Launch: {} launch } commands) return;
        if (Own.SourceBirth?.Launch is not {} plan || _paused || _hitPause)
            throw new NotSupportedException("Unproved command projectile context.");
        if (commands.Impact is { Branch: {} lane } active)
        {
            CheckBranch(plan, launch, commands, active, lane, fighters, other);
            return;
        }
        if (commands.Impact is { Receipt: not null } live)
        {
            Retire(launch, commands, live);
            return;
        }
        var next = plan.Advance(launch, fighters[_seat], fighters[1 - _seat], out var check);
        _launchCheck = check;
        _s = _s with { SourceCommands = commands with { Launch = next } };
        _path.Add("projectile:check");
    }

    internal void Settle(FighterState[] fighters, RootContactKind? contact, string? incoming, bool guarded)
    {
        var f = fighters[_seat];
        var age = _s.Contact.Advance(!_hitPause && !_paused);
        if ((_paused || _hitPause) && (incoming != null || contact.HasValue))
            throw new NotSupportedException("Collision during a stopped root tick.");
        if (contact.HasValue) age = new(contact.Value, _frame, -1, 1);
        if (incoming != null) _s = _s with { Ctrl = false };
        // In the admitted pair the direct hit transfer precedes the animation
        // tick. The engine's ordinary guard selection follows it.
        var strike = incoming != null && f.Health > 0 ? _plan.Bank(1 - _seat).Move(incoming) : null;
        if (!guarded && strike?.BorrowOnHit is int target) Select(1 - _seat, target, null);
        else if (strike != null && !(guarded && strike.OwnOnGuard.HasValue) && _s.Number != 0)
            throw new NotSupportedException("Unbound receiving state.");
        if (!_hitPause && !_paused)
            _s = _s with { AnimationTime = _plan.Bank(_s.AnimationOwner).AdvanceAnimation(_s.Animation, _s.AnimationTime) };
        if (guarded && strike?.OwnOnGuard is int guard) Select(_seat, guard, null);
        if (f.HitstopRemainingFrames == 0) _s = _s with { HitPauseJumpIndex = -1 };
        fighters[_seat] = f with { RootReversal = _s with { Contact = age } };
    }
}
