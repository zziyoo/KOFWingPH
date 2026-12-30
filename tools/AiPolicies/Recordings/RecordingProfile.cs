using System.Text;
using NewKOF.AiExchange;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
using NewKOF.Game;

namespace NewKOF.AiPolicies;

// Only the named public examples. Never resolve a path or a roster from imported data.
internal sealed partial class RecordingProfile
{
    internal const string Tower = "wing-twin-dragon-tower";
    // Pinned StageCatalog projection: ±75 camera + 320/2, worldScale 1.
    private readonly int _halfDistance = 70;
    internal StageDefinition Stage { get; } = StageDefinition.CreatePlayerArena(-235, 235, 60, scroll: true);
    internal FightRoster Roster { get; }
    internal LocalMatchHeader Header { get; }
    internal string FirstHash { get; }
    internal string SecondHash { get; }

    private static string Resource(Type owner, string name)
    {
        using var stream = owner.Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidDataException("Missing bundled fighter.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static (FighterDefinition Fighter, string Digest) Load(string id)
    {
        string json = id switch
        {
            "SegmentedStrike" or "ContactGroupExample" => Resource(typeof(RecordingProfile), $"audit.{id}.fighter.json"),
            "R17EditorExample" => Resource(typeof(RecordingProfile), "audit.R17.json"),
            "Audit0" or "Audit1" => ReflectionStudy.FighterJson(ReflectionStudy.Scenario.Boost, id == "Audit0" ? 0 : 1),
            "Kai" or "Rei" => Resource(typeof(Exchange), $"fighters/{id}.json"),
            _ => throw new InvalidDataException("Not a bundled example.")
        };
        var fighter = FighterDataLoader.Load(json);
        if (fighter.FighterId != id) throw new InvalidDataException("Fighter identity mismatch.");
        return (fighter, Wire.Hash(Encoding.UTF8.GetBytes(json)));
    }

    internal RecordingProfile(LocalMatchHeader h)
    {
        if (h.Stage == PriorityArena)
        {
            (_halfDistance, Stage) = (30, StageDefinition.CreatePlayerArena(-250, 250, 60, scroll: true));
            (FirstHash, SecondHash, Roster) = PriorityPair(h);
            Header = h.Bind(FirstHash, SecondHash, Roster, _halfDistance, Stage);
            if (Header != h) throw new InvalidDataException("Priority configuration mismatch.");
            return;
        }
        if (h.Stage != Tower) throw new InvalidDataException("Unrecognized stage.");
        var first = Load(h.Player1);
        var second = Load(h.Player2);
        (FirstHash, SecondHash) = (first.Digest, second.Digest);
        Roster = new(first.Fighter, second.Fighter, h.ActionBuffer, usePlayerRecoveryRules: true);
        Header = h.Bind(FirstHash, SecondHash, Roster, _halfDistance, Stage);
    }

    // Managed local 1v1 has KO outro, full HP and carry power. The clock
    // and per-fighter damage RNG restart at the beginning of each round.
    internal MatchSession Session(Action<PresentationFrame> observe)
    {
        MatchSession match = null!;
        BattleState Initial(MatchRules rules)
        {
            var distance = FixedPoint.FromInt(_halfDistance);
            FighterState Start(int seat)
            {
                var fighter = FighterState.Create(seat, 1000, 0, seat == 0 ? Facing.Right : Facing.Left) with
                {
                    PositionX = seat == 0 ? -distance : distance,
                    Power = match.CurrentBattleState?.Fighter(seat).Power ?? 0
                };
                return Roster.Fighter(seat).DamageRules == null ? fighter :
                    fighter with { DamageScript = DamageScriptState.FromSeed(Header.DamageSeed, seat) };
            }
            return new(0, [Start(0), Start(1)], BattleState.CurrentStateVersion, nextProjectileId: 1,
                roundTimerRemainingFrames: rules.RoundTimerFrames);
        }
        match = new(new MatchRules(Header.Wins, Header.MaxRounds, Header.Seconds), (_, _) => Roster,
            Initial, framePresented: observe, stageFactory: _ => Stage, roundEndOutro: true);
        match.SelectFighters(Header.Player1, Header.Player2);
        match.StartMatch();
        return match;
    }
}
