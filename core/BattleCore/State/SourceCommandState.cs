namespace NewKOF.BattleCore.State;

// Isolated population. It must not also appear in the ordinary round object
// domain, where it would be ticked a second time by an unrelated plan.
internal sealed record SourceCommandState(SourceObjectsState Objects, int CommandRemaining, int LastRecognitionFrame, int OpeningPauseRemaining)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CommandLaunchState? Launch { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CommandImpactState? Impact { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CommandLaunchHold? LaunchHold { get; init; }

    internal const int Hitstop = 10;
    internal const int IntroPause = 120;
    internal int Parent(int seat) => Objects.RootVariables![seat].GetValueOrDefault("var(12)");

    internal void Validate(BattleState battle, RootReversalState root)
    {
        int seat = root.Seat;
        var o = Objects;
        Impact?.Validate(battle, root);
        if (Impact?.Branch == null) Launch?.Validate(battle, root);
        bool close = Impact?.Branch?.Kind == Combat.CommandBranch.Near;
        LaunchHold?.Validate(battle, root);
        if (o == null || root.CommandHelpers != null || o.PlanFingerprint != root.Program ||
            o.RootVariables is not {} banks || banks[1-seat].Count != 0 ||
            o.NextInstanceId != o.Instances.Count + 1 || o.Instances.Count is < 1 or > 2 ||
            !o.PauseClockModel || o.InputModel || o.CombatModel || o.SpaceModel || o.MachineModel ||
            o.FloatMotionModel || o.PhaseModel || o.Explods != null || o.RootPresence != null ||
            o.Assertions != null || o.BarAssertion != null || o.Signals != null ||
            banks[seat].Any(p => p.Key switch {
                "var(27)" => p.Value != 21250, "var(12)" => p.Value is not (0 or 30), _ => true }) ||
            banks[seat].ContainsKey("var(27)") != (o.Instances.Count == 2) ||
            root.Pending || root.CodeOwner != seat || root.AnimationOwner != seat ||
            root.Number != 0 && root.Number != 1100 && root.Number != (close ? 205 : 200) ||
            root.Number == 1100 && (root.Previous != (close ? 205 : 0) || root.Ctrl || root.Animation != 1100 ||
                root.Time < 1 || root.Time > 13 && Launch == null ||
                root.Pose != RootPose.Standing || root.Contact.Count != 0 || !close && Parent(seat) != 0 ||
                root.AnimationTime != root.Time || LastRecognitionFrame < 0 ||
                root.Time > battle.Frame - LastRecognitionFrame || !close && CommandRemaining != 0) ||
            OpeningPauseRemaining != Math.Max(0, IntroPause - (o.Instances[0].StateTicks - 1)) ||
            CommandRemaining is < 0 or > 12 || LastRecognitionFrame < -1 || LastRecognitionFrame >= battle.Frame ||
            CommandRemaining > 0 && LastRecognitionFrame < 0)
            throw new ArgumentException("Invalid source command population, clock or root cells.");
        // One ordinary contact starts the measured root stop. Its frame
        // survives header Clear(). The recognizer can fire only inside that
        // stop, and only the subsequent active ticks spend the buffer.
        int age = LastRecognitionFrame < 0 ? 0 : o.Instances[0].StateTicks - LastRecognitionFrame;
        if ((age > 0) != banks[seat].ContainsKey("var(12)") ||
            LastRecognitionFrame >= 0 && (age < 1 || root.Contact.Kind != RootContactKind.Hit ||
                root.Contact.Frame < 0 || LastRecognitionFrame <= root.Contact.Frame ||
                LastRecognitionFrame - root.Contact.Frame > Hitstop ||
                CommandRemaining != Math.Max(0, 12 - Math.Max(0, o.Instances[0].StateTicks - root.Contact.Frame - 1 - Hitstop))))
            throw new ArgumentException("Inconsistent command recognition and hitstop age.");
        o.ValidateFrame(battle.Frame, battle.Fighters);
        for (int i = 0; i < o.Instances.Count; i++)
        {
            var item = o.Instances[i];
            var cells = item.Execution.Variables;
            int value = cells.GetValueOrDefault("var(1)"), timer = cells.GetValueOrDefault("var(2)");
            int spent = Math.Max(0, IntroPause - OpeningPauseRemaining - Math.Max(0, item.CreatedFrame - 1));
            if (item.InstanceId != i+1 || item.SourceId != (i == 0 ? 10000 : 31250) ||
                item.OwnerSeat != seat || item.RootFighterId != seat || item.ParentInstanceId != null ||
                item.StateNumber != 12000 || item.DefinitionId != "root-command" || item.SpawnSite != 0 ||
                item.PauseClock != new SourceHelperClock(int.MaxValue - spent - (LaunchHold is { Super: false } h ? h.Spent : 0),
                    int.MaxValue - (LaunchHold is { Super: true } sh ? sh.Spent : 0)) ||
                (item.CreatedFrame == 0) != (i == 0) || item.StateTicks < 1 ||
                !battle.Round.IsFinished && item.StateTicks != battle.Frame - item.CreatedFrame ||
                item.Execution.StateType != "S" || item.Execution.FiredTicks.Count != 0 ||
                item.Execution.RangeTeamAge != null || item.Execution.RepeatCounters != null ||
                cells.Keys.Any(k => k is not ("var(1)" or "var(2)")) ||
                cells.ContainsKey("var(1)") != cells.ContainsKey("var(2)") ||
                cells.ContainsKey("var(1)") != banks[seat].ContainsKey("var(12)") ||
                Impact != null && !close && root.Number == 1100 && timer != (i == 0 ? 0 : 10) ||
                value != Parent(seat) || timer is < 0 or > 10 || timer > item.StateTicks || timer > age ||
                value != 0 && timer == 0 || cells.Count != 0 && LastRecognitionFrame < 0)
                throw new ArgumentException("Invalid ordered command helper identity, age or local cells.");
        }
    }
}

internal sealed record CommandBirthRead(int Phase, bool Assigned, int Id, int Count, int Pause);
internal sealed record RootSoundRequest(int Seat, int State, int Controller, int Group, int Number, int Channel);
