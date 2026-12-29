using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Simulation;

public sealed record NormalThrowSettings(int Issuer,int TargetLife=1500,int Round=1)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Pursue { get; init; }
}
public sealed record NormalThrowRoot(int State,int Owner,int Time,int Direction,bool Control,
    float X,float Y=0,float VX=0,float VY=0);
public readonly record struct NormalCursor(int Number,int Element,int Age);

public sealed record NormalThrowRound(string ImageId,NormalThrowSettings Settings,string Inputs,
    NormalThrowRoot Actor,NormalThrowRoot Target,int? Contact=null,int? BindOrdinal=null,
    RootLifePayment? Payment=null,bool Released=false,RootWakeupMask Mask=default)
{
    public bool Pending => Contact.HasValue && Target.Time==0;
    internal bool Dead => Payment is {} p && p.Damage==p.Before;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public NormalPursuit? Pursuit {get;init;}
    internal int Before => Pursuit?.History is {} last ? last.Paid.Before-last.Paid.Damage : Settings.TargetLife;

    // The stamp references one immutable frame without its own stamp. It is
    // never serialized or inherited by the next frame. It prevents reusing
    // an otherwise valid receipt on different fighters, links or balances.
    internal BattleState? Stamp {get;init;}
    internal void Validate(BattleState state)
    {
        if (Stamp==null || state with { NormalThrow=this with { Stamp=null } } != Stamp)
            throw new ArgumentException("Unverified normal throw state.");
    }
}

public sealed partial class BattleSimulation
{
    private NormalThrowProgram? _normalThrow {get;init;}
    internal static BattleSimulation ForNormal(NormalThrowProgram program) => new() { _normalThrow=program };
}

/// <summary>Opt-in two-root simulator for the single observed forward+y route.</summary>
public sealed partial class NormalThrowProgram
{
    public const string ImageSha256="16AF1097DC69F81DE44A98F2D54F1FCBAB113C5BDBCC92B502DD5933321F492D";
    private sealed record Hit(int Entry,int Attr,int Id,string Flag,int Priority,int Distance,int Facing,
        int GuardDistance,int Fall,int Recover,int Hits,int Issuer,int Receiver,int[] Attack,int[][] Standing);
    private sealed record Motion(int Life,int Defense,int Walk256,int Front,int Back);
    private sealed record Band(int MinLife,int Percent);
    private sealed record Debit(int Element,int Base,int Bonus,float Scale,int Numerator,int Divisor,
        bool Kill,bool Absolute,Band[] Defense);
    private sealed record ActionClock(int Number,int[] Ticks);
    private sealed record Cue(int Ordinal,string Kind,int At);
    private sealed record Image(int Format,bool Hidden,Hit Hit,Motion Motion,string Schedule,int Width,
        Debit Payment,int DebitAt,int TurnAt,int ThrowX,int ThrowY,int Next,int SpeedX,int SpeedY,
        float Gravity,int Landing,RootRecovery Recovery,Cue[] Cues,Dictionary<string,ActionClock> Air);
    private readonly Image _image;
    private readonly RootBindSchedule _bind;
    private const int MaxTicks=600; // one round, one acquisition, short fixed opening
    // Initial 320-wide view minus the 15-unit screen margin. This only
    // constrains a straight approach and the fixed standing Width body.
    private const int OpeningEdge=145;

    public static NormalThrowProgram Link(ReadOnlySpan<byte> image)
    {
        if(Convert.ToHexString(SHA256.HashData(image))!=ImageSha256)
            throw new InvalidDataException("Expected a pinned hidden normal throw image.");
        return new(JsonSerializer.Deserialize<Image>(image) ?? throw new InvalidDataException("Empty program."));
    }

    private NormalThrowProgram(Image image)
    {
        _image=image;
        _bind=RootBindSchedule.LinkNormal(Encoding.UTF8.GetBytes(image.Schedule));
        if (!image.Hidden || image.Format!=1 ||
            image.Hit is not { Attr:129, Flag:"M-", Priority:1, Id:0, Facing:1, Fall:1, Recover:0, Hits:0, GuardDistance:0 } ||
            image.Hit.Issuer!=_bind.Issuer || image.Hit.Receiver!=_bind.Receiver ||
            _bind.Duration!=image.Air["Issuer"].Ticks.Sum() || image.Payment is not {Kill:true,Absolute:false} ||
            image.DebitAt!=image.Air["Issuer"].Ticks.Take(image.Payment.Element-1).Sum())
            throw new InvalidDataException("Inconsistent normal throw linkage.");
    }

    private BattleState Start(NormalThrowSettings settings)
    {
        if (settings is not { Issuer:0 or 1, Round:>0 } ||
            !(settings.Pursue ? settings is {Round:1,TargetLife:1500 or 200 or 187 or 188} or
                {Round:2,TargetLife:1500} : settings.TargetLife is 1 or 200 or 1500))
            throw new ArgumentException("Unobserved normal throw settings.");
        int a=settings.Issuer, dir=a==0 ? 1 : -1;
        var roots=new FighterState[2];
        for(int i=0;i<2;i++)
            roots[i]=FighterState.Create(i,_image.Motion.Life,i==0 ? -70 : 70,i==0 ? Facing.Right : Facing.Left)
                with { Health=i==a ? _image.Motion.Life : settings.TargetLife };
        // On a native rematch idle starts afresh but keeps 5900's AIR cursor.
        int idle=settings is {Pursue:true,Round:2} ? 0 : 7;
        return Stamp(new BattleState(0,roots,BattleState.CurrentStateVersion),
            new(ImageSha256,settings,"",new(0,a,idle,dir,true,-70*dir),new(0,1-a,idle,-dir,true,70*dir))
                {Pursuit=settings.Pursue ? new() : null});
    }

    private static BattleState Stamp(BattleState state,NormalThrowRound round)
    {
        var clean=round with { Stamp=null };
        return state with { NormalThrow=clean with { Stamp=state with { NormalThrow=clean } } };
    }

    public BattleSession Open(bool hidden,NormalThrowSettings settings,BattleState? restore=null)
    {
        if (!hidden) throw new ArgumentException("Hidden sessions only.");
        if (restore==null && settings is {Pursue:true,Round:2})
            throw new ArgumentException("Start the next playable round from the verified KO.");
        var state=restore ?? Start(settings);
        if(state.NormalThrow is not {} r || r.ImageId!=ImageSha256 || r.Settings!=settings)
            throw new ArgumentException("Wrong normal throw round or program.");
        r.Validate(state);
        return new BattleSession(state,simulation:BattleSimulation.ForNormal(this));
    }

    public BattleState Restore(ReadOnlySpan<byte> bytes) => BattleCheckpoint.ReadLinked(bytes,null,this);

    internal BattleState Attach(BattleState parsed,NormalThrowRound round,JsonNode tree)
    {
        if (round.ImageId!=ImageSha256 || round.Inputs==null || round.Inputs.Length!=parsed.Frame ||
            parsed.Frame>MaxTicks) throw new ArgumentException("Invalid normal throw receipt.");
        // Check the entire closed input prefix on import only. Continue from
        // the deserialized clocks, relations and fighters, not the verifier.
        var check=Start(round.Settings);
        try
        {
            foreach(char key in round.Inputs)
                check=Step(check,Decode(check.Frame,round.Settings.Issuer,key)).State;
        }
        catch(NotSupportedException err) { throw new ArgumentException("Unproved input receipt.",err); }
        // Compare the complete replay in the incoming protocol. ReadLinked
        // independently checks ownership, schema, base format and all fields.
        var expected = tree.AsObject().ContainsKey("RootSchema")
            ? BattleCheckpoint.Write(check) : BattleCheckpoint.WriteHistorical(check);
        if (!JsonNode.DeepEquals(tree,JsonNode.Parse(expected)))
            throw new ArgumentException("Unreachable normal throw checkpoint.");
        return Stamp(parsed,round);
    }

    private static FrameInput Decode(int frame,int a,char code)
    {
        var forward=a==0 ? InputBits.Right : InputBits.Left;
        if(code=='T')
        {
            var attempt=(a==0 ? InputBits.Left : InputBits.Right)|InputBits.HeavyPunch;
            return new(frame,a==0 ? 0 : attempt,a==1 ? 0 : attempt);
        }
        var key=code switch {
            '.'=>InputBits.None, '>'=>forward, 'Y'=>forward|InputBits.HeavyPunch,
            '<'=>a==0 ? InputBits.Left : InputBits.Right,
            'B'=>(a==0 ? InputBits.Left : InputBits.Right)|InputBits.HeavyPunch,
            _=>throw new ArgumentException("Unknown normal throw input.")
        };
        return new(frame,a==0 ? key : 0,a==1 ? key : 0);
    }

    public NormalCursor Animation(BattleState state,int seat)
    {
        var r=state.NormalThrow ?? throw new ArgumentException("Missing normal throw.");
        if (seat is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(seat));
        bool actor=seat==r.Settings.Issuer;
        var root=actor ? r.Actor : r.Target;
        var b=_image.Recovery;
        int t=root.Time;
        string action;
        if(r.Pending)
        {
            action=actor ? "Entry" : "Idle";
            t=actor ? 0 : r.Pursuit?.PendingIdle ?? state.Frame+7;
        }
        else if(root.State==_image.Hit.Entry) action="Entry";
        else if(root.State==0)
        {
            action="Idle";
            if (r.Settings is {Pursue:true,Round:2} && r.Contact==null &&
                (!actor || !r.Inputs.Contains('>'))) t+=8;
            if (actor && r.Contact!=null)
            {
                int delay=r.Dead ? 1 : 0;
                int turn=_image.Air["Turn"].Ticks.Sum();
                if (t>delay && t<=delay+turn) { action="Turn"; t-=delay; }
                else if(t>delay+turn) t-=delay+turn;
            }
        }
        else if(root.State==20 && r.Contact!=null)
        {
            // The first step is backward before auto-turn. Only its first tick is linked.
            if(t==1) return new(21,1,1);
            t--;
            int duration=_image.Air["Turn"].Ticks.Sum();
            action=t<=duration ? "Turn" : "Walk";
            if(t>duration) t-=duration;
        }
        else if(root.State==20) action="Walk";
        else if(root.State==_bind.Issuer) action="Issuer";
        else if(root.State==_bind.Receiver) action="Receiver";
        else if(root.State==_image.Next) action="Follow";
        else if(root.State==_image.Landing) action="Landing";
        else if(root.State==b.Bounce) action="Bounce";
        else if(root.State==b.Knockdown) action=t<=b.DeadTicks ? "Impact" : "Down";
        else if(root.State==b.Rise) action="Rise";
        else if(root.State==b.Knockout) action="Knockout";
        else throw new InvalidOperationException("Unknown normal action.");
        var air=_image.Air[action];
        if (air.Ticks[^1]>0) t%=air.Ticks.Sum();
        int i=0;
        while (air.Ticks[i]>0 && t>=air.Ticks[i]) t-=air.Ticks[i++];
        return new(air.Number,i+1,t);
    }

    public IEnumerable<(int Ordinal,string Kind)> Cues(BattleState state)
    {
        var r=state.NormalThrow ?? throw new ArgumentException("Missing normal throw.");
        if(r.Actor.State==_bind.Issuer)
            foreach(var cue in _image.Cues)
                if (cue.At+1==r.Actor.Time) yield return (cue.Ordinal,cue.Kind);
    }
}
