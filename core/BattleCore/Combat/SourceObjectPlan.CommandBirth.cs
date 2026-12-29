using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Commands;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

// Output of the private, pinned importer review. Never an exportable character,
// arbitrary expression loader, selection by digest or replay of native events.
internal sealed record CommandBirthSlice(int SchemaVersion, string ActorSha256, string PeerSha256,
    string PrefixSha256, int SetOrdinal, int IdSlot, int IdValue, int HelperOrdinal, int IdBase,
    int HelperState, int ParentSlot, int ParentValue, int Timeout, int BufferFrames, int CommandOrdinal,
    int TargetState, bool DependencyClosed, bool FinalLinked, bool IgnoreHitPause, int PauseMoveTime,
    int SuperMoveTime, int CommandTime, int SoundGroup, int SoundNumber, int SoundChannel, int BodyStopTime,
    int OpeningPauseTicks);

public sealed partial class SourceObjectPlan
{
    // Separate from the public literal-target scheduler. Only the two direct,
    // logic-only objects live here. In particular this cannot see or substitute
    // for the AI helper, other target relations or arbitrary global writers.
    internal sealed class CommandBirth
    {
        public CommandBirthSlice Slice { get; }
        internal CommandShotPlan? Launch { get; }
        internal CommandImpactPlan? Impact { get; }
        public int StartWait { get; }
        public int IntroTicks { get; }
        private readonly SourceOpeningTimeline _opening;
        internal int Phase(int frame) => frame < _opening.TotalTicks ? _opening.PhaseAt(frame) : 2;
        internal const string Motion = "motion";
        private const string Definition = "root-command";
        private const string IdCell = "var(27)", Parent = "var(12)", Local = "var(1)", Timer = "var(2)";

        internal CommandBirth(ReadOnlySpan<byte> json, int startWait, int introTicks, byte[]? launch = null,
            byte[]? impact = null, CommandBranch? branch = null)
        {
            var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
            var tree = JsonNode.Parse(json) as JsonObject ?? throw new JsonException("Expected one source slice.");
            var s = tree.Deserialize<CommandBirthSlice>(options) ?? throw new JsonException();
            if (!JsonNode.DeepEquals(tree, JsonSerializer.SerializeToNode(s, options)) ||
                s is not { SchemaVersion: 1, SetOrdinal: 21, IdSlot: 27, IdValue: 21250,
                    HelperOrdinal: 153, IdBase: 10000, HelperState: 12000, ParentSlot: 12, ParentValue: 30,
                    Timeout: 10, BufferFrames: 10, CommandOrdinal: 19, TargetState: 1100,
                    DependencyClosed: false, FinalLinked: false, IgnoreHitPause: true,
                    PauseMoveTime: int.MaxValue, SuperMoveTime: int.MaxValue, CommandTime: 15,
                    SoundGroup: 1, SoundNumber: 3, SoundChannel: -1, BodyStopTime: 13, OpeningPauseTicks: SourceCommandState.IntroPause } ||
                s.ActorSha256 != "1b5ba6c1281bb735c9a939be18cc5f79e7964c0a4ac9ba4981a3c34b3a19a390" ||
                s.PeerSha256 != "1fa306b8cf7d74721b6ce294f4696a2e25b0fd5ad743d8c479b333b010bfa4e4" ||
                s.PrefixSha256 != "fb6fba7ad0d228961bb179fb3ab89e613887530ff57be65058b01d52905234ac")
                throw new ArgumentException("Incomplete, unreviewed or linked command-birth input.");
            // Ikemen starts at start.waittime + ctrl.time + 1 and steps BEFORE
            // actionRun. Both 1 and 2 allow #21. Intro duration is a host
            // parameter, not a prediction of the character's AssertSpecial.
            if (startWait is < 2 or > SourceOpeningTimeline.MaxPreIntroTicks + 1 ||
                introTicks is < 1 or > SourceOpeningTimeline.MaxOrderedIntroTicks)
                throw new ArgumentOutOfRangeException(nameof(startWait));
            Slice = s;
            if (launch != null)
            {
                if (startWait != 30 || introTicks != 356)
                    throw new NotSupportedException("The launch audit requires the measured opening.");
                Launch = new(launch, s);
            }
            if (impact != null)
                Impact = new(impact, launch ?? throw new ArgumentException("Impact requires the launch plan."), branch);
            else if (branch != null) throw new ArgumentException("A first-hit branch requires both reviewed programs.");
            StartWait = startWait;
            IntroTicks = introTicks;
            _opening = new(startWait - 1, introTicks, 1, 0, 0);
        }

        internal CommandDefinition Command() => new(Motion,
            [CommandDirection.Down, CommandDirection.DownForward, CommandDirection.Forward], InputBits.LightPunch,
            maxSequenceFrames: Slice.CommandTime, buttonToleranceFrames: 0, bufferLifetimeFrames: Slice.BufferFrames,
            matchHeldMotion: true, matchCompletedMotion: true, matchInitialCardinalRelease: true);

        internal SourceCommandState Begin(string key, int seat, int frame, Facing facing, bool hitPause,
            bool recognized, SourceCommandState? last, out CommandBirthRead read)
        {
            var old = last?.Objects;
            var banks = CopyBanks(old);
            var bank = banks[seat];
            int phase = Phase(frame);
            // The importer proves the single non-mirror opponent branch. No
            // partner, alternate ID writer, root AI or other v27 writers here.
            bool assign = !hitPause && phase is 1 or 2 && bank.GetValueOrDefault(IdCell) == 0;
            if (assign) WriteBank(bank, IdCell, Slice.IdValue, false);

            // Negative lists have no persistent counter in the pinned compiler.
            // Query with the post-write selector, including during root hitstop.
            int id = checked(Slice.IdBase + bank.GetValueOrDefault(IdCell));
            int count = old?.CountOwned(seat, id) ?? 0;
            int pause = last?.OpeningPauseRemaining ?? 0;
            read = new(phase, assign, id, count, pause);
            if (recognized && (last?.LastRecognitionFrame >= 0 || !hitPause))
                throw new NotSupportedException("Only a single motion recognized during root hitstop is proved.");
            int next = old?.NextInstanceId ?? 1;
            IReadOnlyList<SourceObjectInstance> instances = old?.Instances ?? [];
            if (count == 0)
            {
                if (instances.Count >= 2) throw new InvalidOperationException("Unproved third command helper.");
                var action = new SourceActionState(null, frame, new Dictionary<string,int>(), [], -1, "I", "S");
                var child = new SourceObjectInstance(next++, id, Definition, seat, seat, null,
                    Slice.HelperState, frame, 0, facing, action,
                    PauseClock: new(Slice.PauseMoveTime, Slice.SuperMoveTime), SpawnSite: 0);
                instances = [.. instances, child];
            }
            var objects = new SourceObjectsState(key, next, instances, rootVariables: banks, pauseClockModel: true);
            int remaining = RootCommandHelperPlan.SampleBuffer(last?.CommandRemaining ?? 0,
                Slice.BufferFrames, recognized, hitPause);
            return new(objects, remaining, recognized ? frame : last?.LastRecognitionFrame ?? -1, pause)
            {
                Impact = last?.Impact,
                Launch = last?.Launch,
                LaunchHold = last?.LaunchHold
            };
        }

        // Existing instances and newborns have one late action in allocator
        // order. All parent reads see earlier writes in this same transaction.
        internal SourceCommandState Execute(SourceCommandState state, int seat, int frame, bool ctrl,
            bool firstBody, List<RootParentWrite> writes, SourceObjectPause freeze = SourceObjectPause.None)
        {
            var domain = state.Objects;
            var banks = CopyBanks(domain);
            var bank = banks[seat];
            var actors = domain.Instances.ToArray();
            var pause = state.OpeningPauseRemaining > 0 ? SourceObjectPause.Scripted : freeze;
            for (int index = 0; index < actors.Length; index++)
            {
                var item = actors[index];
                var grant = HelperGrant(item.PauseClock!.Value, pause, item.CreatedFrame == frame);
                if (!grant.MayRun) throw new NotSupportedException("Unproved object pause.");
                var local = new Dictionary<string,int>(item.Execution.Variables);
                void SetParent(int value)
                {
                    WriteBank(bank, Parent, value, false);
                    writes.Add(new(item.SourceId, value));
                }
                if (!ctrl && bank.GetValueOrDefault(Parent) == 0 && state.CommandRemaining > 0)
                    SetParent(Slice.ParentValue); // #20
                int current = bank.GetValueOrDefault(Parent);
                if (local.GetValueOrDefault(Local) != current) local[Local] = current; // #23
                if (local.GetValueOrDefault(Local) != 0) local[Timer] = checked(local.GetValueOrDefault(Timer) + 1);
                if (local.GetValueOrDefault(Timer) > Slice.Timeout)
                {
                    local[Local] = 0;
                    SetParent(0);
                    local[Timer] = 0;
                }
                actors[index] = item with { StateTicks = checked(item.StateTicks + 1), PauseClock = grant.Next,
                    Execution = new(null, item.CreatedFrame, local, [], -1, "I", "S") };
            }
            // First-round palette 12: 5900 -> 190 -> 192, whose #4 requests
            // equal pause and root movetime. It takes effect on the next tick.
            return state with {
                OpeningPauseRemaining = firstBody ? Slice.OpeningPauseTicks : Math.Max(0, state.OpeningPauseRemaining - 1),
                Objects = new(domain.PlanFingerprint, domain.NextInstanceId, actors, rootVariables: banks, pauseClockModel: true)
            };
        }

        internal void Require(RootReversalState root, int frame)
        {
            var state = root.SourceCommands!;
            int seat = root.Seat;
            // Admission check only. Runtime creation is exclusively by the
            // reached selector and CountOwned above, never by this invariant.
            bool second = Phase(frame - 1) != 0;
            var domain = state.Objects;
            if ((Impact == null) != (state.Impact == null) || Impact?.Branch != state.Impact?.Branch?.Kind)
                throw new ArgumentException("Impact program mismatch.");
            if (Launch == null && (state.Launch != null || state.LaunchHold != null))
                throw new ArgumentException("Unbound command projectile.");
            if (Phase(frame - 1) != 2 && (root.Number != 0 || root.Contact != RootContact.Fresh ||
                    root.Pose != RootPose.Standing || root.Time != frame || !root.Ctrl) ||
                domain.Instances.Count != (second ? 2 : 1) ||
                domain.RootVariables![seat].ContainsKey(IdCell) != second ||
                second && domain.Instances[1].CreatedFrame != _opening.PreIntroTicks ||
                state.LastRecognitionFrame >= 0 && Phase(state.LastRecognitionFrame) != 2)
                throw new ArgumentException("Inconsistent opening or source ID writer.");
        }
    }
}
