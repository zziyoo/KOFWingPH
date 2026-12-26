using System.Text.Json;
using System.Text.Json.Serialization;
using NewKOF.BattleCore.Authoring;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Presentation;
using NewKOF.BattleCore.Simulation;

namespace NewKOF.Game;

// All hints and hit identities come from the actual move rows. The file describes
// what to perform and a replay of ordinary inputs, never an alternate recognizer.
internal sealed record TrainingLesson(string Id, string Category, MoveListRow[] Steps,
    int LimitFrames, InputBits[] Demo)
{
    public static readonly string[] Categories = { "basics", "specials", "trials" };

    private sealed record Clip(int Frames, InputBits Input);
    private sealed record Course(string Id, string FighterId, string Mode, string Category,
        string[] Moves, int LimitFrames, Clip[] Demo);
    private sealed record Document(int SchemaVersion, Course[] Courses);

    public static TrainingLesson[] Load(string json, string fighterId, string mode, IReadOnlyList<MoveListRow> rows)
    {
        var data = JsonSerializer.Deserialize<Document>(json, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new JsonStringEnumConverter<InputBits>(allowIntegerValues: false) }
        });
        if (data is not { SchemaVersion: 1, Courses: not null }) return [];

        var lessons = new List<TrainingLesson>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in data.Courses)
        {
            if (item is null || item.FighterId != fighterId || item.Mode != mode ||
                string.IsNullOrWhiteSpace(item.Id) || !Categories.Contains(item.Category) ||
                item.Moves is not { Length: > 0 } || item.Demo is not { Length: > 0 } ||
                item.LimitFrames is < 1 or > 3600)
                continue;
            var steps = new List<MoveListRow>();
            foreach (string id in item.Moves)
            {
                var row = rows.FirstOrDefault(r => r.Move.MoveId == id);
                if (row is null) break;
                steps.Add(row);
            }
            if (steps.Count != item.Moves.Length || item.Demo.Any(c => c is null || c.Frames <= 0)
                || item.Demo.Sum(c => (long)c.Frames) > item.LimitFrames || !ids.Add(item.Id)) continue;
            lessons.Add(new(item.Id, item.Category, steps.ToArray(), item.LimitFrames,
                item.Demo.SelectMany(c => Enumerable.Repeat(c.Input, c.Frames)).ToArray()));
        }
        return lessons.ToArray();
    }
}

internal enum LessonResult { Active, Complete, WrongMove, Dropped, Timeout }

internal sealed class LessonAttempt(TrainingLesson lesson, bool demo)
{
    public TrainingLesson Lesson => lesson;
    public bool IsDemo => demo;
    public LessonResult Result { get; private set; }
    public int Completed { get; private set; }
    public bool Recognized { get; private set; }
    public string? LastMove { get; private set; }
    public int Elapsed { get; private set; }
    public InputBits LastInput { get; private set; }
    public int LastInputFrame { get; private set; }
    public Queue<InputBits> Recent { get; } = new();

    // The round restarts at frame 0. Index by requested frame, not render calls
    // or Prepare calls (which can repeat before the input is committed).
    public FrameInput Prepare(FrameInput input)
    {
        var bits = !demo ? input.Player1 :
            input.Frame < lesson.Demo.Length ? lesson.Demo[input.Frame] : InputBits.None;
        return new(input.Frame, Result == LessonResult.Active ? bits : InputBits.None, InputBits.None);
    }

    public void Observe(PresentationFrame frame, FrameInput input)
    {
        if (Result != LessonResult.Active) return;
        Elapsed++;
        if (LastInput != input.Player1 && input.Player1 != InputBits.None)
        {
            if (Recent.Count == 8) Recent.Dequeue();
            Recent.Enqueue(input.Player1);
            LastInputFrame = Elapsed;
        }
        LastInput = input.Player1;
        int combo = frame.StateAfter.Fighter(1).Combo.Count;
        foreach (var e in frame.Events)
        {
            if (e.SourceFighterId != 0) continue;
            var target = lesson.Steps[Completed].Move;
            if (e.Type == BattleEventType.MoveStarted)
            {
                LastMove = e.MoveId;
                if (target.MoveId != e.MoveId)
                {
                    Result = LessonResult.WrongMove;
                    return;
                }
                Recognized = true;
            }
            if (!Recognized || e.TargetFighterId != 1) continue;
            // ProjectileHit carries the projectile type, not the originating move ID.
            bool connected = e.Type switch
            {
                BattleEventType.Hit or BattleEventType.ThrowHit => e.MoveId == target.MoveId,
                BattleEventType.ProjectileHit => target.Projectiles.Any(p => p.ProjectileTypeId == e.MoveId),
                _ => false
            };
            if (!connected) continue;
            if (Completed > 0 && combo <= Completed)
            {
                Result = LessonResult.Dropped;
                return;
            }
            Recognized = false;
            if (++Completed == lesson.Steps.Length)
            {
                Result = LessonResult.Complete;
                return;
            }
        }
        if (Completed > 0 && combo == 0) Result = LessonResult.Dropped;
        else if (Elapsed >= lesson.LimitFrames) Result = LessonResult.Timeout;
    }
}
