using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;
#if D11 || D12
using NewKOF.BattleCore.Tests;
#endif

int verified = 0, total = 0;
void Run(string label, BattleState initial, int count, int[] points, Func<int,FrameInput> input,
    Func<byte[],BattleState> read, Func<BattleState,FrameInput,BattleStepResult> step)
{
    static byte[] Original(BattleState s) =>
#if Read
        BattleCheckpoint.WriteHistorical(s);
#else
        BattleCheckpoint.Write(s);
#endif
    static void Equal(byte[] a, byte[] b, string where)
    {
        if (!a.SequenceEqual(b)) throw new InvalidDataException(where);
    }
    static byte[] Outputs(BattleStepResult step)
    {
        // F8/F9 predate both dispatch diagnostics. Require absence on the
        // integrated throw route and compare the actual D diagnostics.
#if Read && (F8 || F9)
        if (step.RootTraces != null || step.ReceiverObservation != null)
            throw new InvalidDataException("Unexpected dispatch output on a throw.");
#endif
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            step.FrameBefore, step.FrameAfter, step.Input, step.Contacts, step.Events,
            step.EventAnchors, step.ContactBoxes, step.ObjectContacts, step.TargetAcquisitions,
#if D11 || D12
            step.RootTraces, step.ReceiverObservation
#endif
        });
    }
    string path = label + ".json";
    var state = initial;
    var hashes = new List<string>();
#if Read
    var expected = JsonSerializer.Deserialize<string[]>(File.ReadAllBytes(path))!;
    if (expected.Length != count) throw new InvalidDataException(path);
#endif
    for (int frame = 0; frame < count; ++frame)
    {
        var pad = input(frame);
        var next = step(state, pad);
        var outputs = Outputs(next);
        var before = Original(state);
        var after = Original(next.State);
        string row = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new { pad, before, outputs, after })));
#if Read
        if (expected[frame] != row) throw new InvalidDataException($"{label} first difference F{frame}");
#endif
        hashes.Add(row);
        if (points.Contains(frame))
        {
            string checkpoint = $"{label}-{frame}.json";
#if Write
            File.WriteAllBytes(checkpoint, before);
#endif
            var saved = File.ReadAllBytes(checkpoint);
            Equal(saved, before, checkpoint);
            var tagged = BattleCheckpoint.Write(state);
            foreach (var source in new[] { saved, tagged })
            {
                var restored = read(source);
                Equal(saved, Original(restored), checkpoint + " legacy");
                Equal(tagged, BattleCheckpoint.Write(restored), checkpoint + " tagged");
                var replay = step(restored, pad);
                Equal(outputs, Outputs(replay), checkpoint + " outputs");
                Equal(after, Original(replay.State), checkpoint + " next");
                Equal(BattleCheckpoint.Write(next.State), BattleCheckpoint.Write(replay.State), checkpoint + " recapture");
            }
            verified++;
        }
        total++;
        state = next.State;
    }
#if Write
    File.WriteAllBytes(path, JsonSerializer.SerializeToUtf8Bytes(hashes));
#endif
}

for (int seat = 0; seat < 2; seat++)
{
#if D11 || D12
#if D11
    var plan = R19CommandBirthTests.Plan(seat,
        launch: File.ReadAllBytes("docs/r19-root-command-projectile/shot.json"),
        knockback: FixedPoint.FromFraction(15, 2));
    var start = new BattleState(0, [FighterState.Create(0, 1000, -60, Facing.Right),
        FighterState.Create(1, 1000, 20, Facing.Left)], BattleState.CurrentStateVersion);
    int count = 444;
#else
    var plan = R19CommandImpactTests.Plan(seat);
    var start = R19CommandImpactTests.Start(seat);
    int count = 446;
#endif
    Run($"shot{seat}", start, count, [1, 399, 400, 424, 437, 438, 443, 444, 445],
        t => R19CommandBirthTests.Input(t,t-385,seat,true), bytes => BattleCheckpoint.Read(bytes),
        (state,input) => BattleSimulation.ForRootReversal(plan).Step(state,input));
#else
    var p = NormalThrowProgram.Link(File.ReadAllBytes(Environment.GetEnvironmentVariable("R19_NORMAL_PROGRAM")!));
    var forward = seat == 0 ? InputBits.Right : InputBits.Left;
    var back = seat == 0 ? InputBits.Left : InputBits.Right;
    FrameInput Keys(int t, InputBits key) => new(t,seat == 0 ? key : 0,seat == 1 ? key : 0);
    BattleStepResult Advance(BattleSession session, FrameInput input)
    {
        session.StepExact(1, _ => input);
        return session.LastCommittedStep!;
    }
    var settings = new NormalThrowSettings(seat);
    Run($"normal{seat}", p.Open(true,settings).CurrentState, 218, [1,51,52,101,102,133,185,215,216],
        t => Keys(t,t is >=4 and <44 ? forward : t==51 ? forward|InputBits.HeavyPunch : 0),
        bytes => p.Restore(bytes), (s,i) => Advance(p.Open(true,settings,s),i));
#if F9
    var repeat = settings with { Pursue = true };
    Run($"repeat{seat}", p.Open(true,repeat).CurrentState, 551,
        [1,51,101,130,185,215,216,217,266,298,324,381,431,463],
        t => Keys(t,t is >=4 and <44 or >=295 and <381 ? forward :
            t is 51 or 381 ? forward|InputBits.HeavyPunch : t is >=130 and <216 ? back :
            t == 216 ? back|InputBits.HeavyPunch : 0),
        bytes => p.Restore(bytes), (s,i) => Advance(p.Open(true,repeat,s),i));
    var real = RealThrowProgram.Link(File.ReadAllBytes(Environment.GetEnvironmentVariable("R19_REAL_PROGRAM")!));
    var dash = new RootThrowContract("Left","Right") { DashIssuer=seat };
    Run($"dash{seat}", real.Open(true,dash).CurrentState, 658, [1,94,196,301,330,373,375,376,477,573,626],
        t => Keys(t,t is >=4 and <44 or 301 or >=304 and <330 ? forward :
            (t<292 ? t-51 : t-330) switch {
                0=>InputBits.Down, 1=>InputBits.Down|back, 2=>back, 3=>InputBits.LightPunch, _=>0 }),
        bytes => real.Restore(bytes), (s,i) => Advance(real.Open(true,dash,s),i));
#endif
#endif
}
Console.WriteLine($"{args.Single()} matched {total} transitions, {verified} restore points");
