using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceAuthoredPostureFrame(int State,int Time,string StateType,string Physics,int Animation,int AnimTime,bool Control,int SpritePriority,uint VelocityX);
public sealed record SourceAuthoredPostureResult(SourceAuthoredPostureFrame Frame,int? TargetState,int? ChangeAnimation,IReadOnlyList<int> FiredSites);

/// <summary>
/// Executes the digest-bound owner-authored posture body only. Animation cursors
/// are supplied by the owner scheduler; neither movement nor clocks nor a
/// requested transition's destination is executed by this component.
/// </summary>
public sealed class SourceAuthoredPostureBodyProgram
{
    public const string Digest="5eb9a66f2a86979eadbb5b0da406dbe3484d60dc87b3eedd4fdca4544d2a2a48";
    private readonly Dictionary<int,JsonElement> _states;
    private readonly Dictionary<int,IReadOnlyList<int>> _actions;
    private SourceAuthoredPostureBodyProgram(JsonElement root)
    {
        _states=root.GetProperty("states").EnumerateArray()
            .ToDictionary(v=>v.GetProperty("state").GetInt32(),v=>v.Clone());
        _actions=root.GetProperty("actions").EnumerateObject()
            .ToDictionary(v=>int.Parse(v.Name,CultureInfo.InvariantCulture),
                v=>(IReadOnlyList<int>)Array.AsReadOnly(v.Value.GetProperty("times").EnumerateArray().Select(t=>t.GetInt32()).ToArray()));
    }
    public static SourceAuthoredPostureBodyProgram Parse(byte[] source)
    {
        if(Convert.ToHexString(SHA256.HashData(source)).ToLowerInvariant()!=Digest)
            throw new ArgumentException("Unproved owner-authored posture product.");
        using var doc=JsonDocument.Parse(source);
        return new(doc.RootElement);
    }
    public IReadOnlyList<int> AnimationDurations(int animation)=>
        _actions.TryGetValue(animation,out var durations)?durations:throw new ArgumentException("Foreign posture AIR action.");
    private JsonElement Header(int state)=>
        _states.TryGetValue(state,out var source)?source.GetProperty("header"):throw new ArgumentException("Foreign posture state.");
    private static int Number(string value)=>int.Parse(value,CultureInfo.InvariantCulture);
    public SourceAuthoredPostureFrame Enter(int state,bool control,int priority,uint velocityX)
    {
        if(!SourceFloat32.Finite(velocityX))throw new ArgumentException("Non-finite posture velocity.");
        var header=Header(state);
        string type=header.GetProperty("type").GetString()!,physics=header.GetProperty("physics").GetString()!;
        int animation=Number(header.GetProperty("anim").GetString()!);
        int sprite=header.TryGetProperty("sprpriority",out var spr)?Number(spr.GetString()!):priority;
        // The admitted headers have no Ctrl directive; do not replace inheritance.
        return new(state,0,type,physics,animation,-AnimationDurations(animation).Sum(),control,sprite,velocityX);
    }
    private void Validate(SourceAuthoredPostureFrame f)
    {
        var header=Header(f.State);
        int initial=Number(header.GetProperty("anim").GetString()!);
        if(f.Time<0||!SourceFloat32.Finite(f.VelocityX)||
            f.StateType!=header.GetProperty("type").GetString()||
            f.Physics!=header.GetProperty("physics").GetString()||
            (f.Animation!=initial&&!(f.State==11&&f.Animation==6))||
            (header.TryGetProperty("sprpriority",out var spr)&&Number(spr.GetString()!)!=f.SpritePriority)||
            f.AnimTime>0||f.AnimTime< -AnimationDurations(f.Animation).Sum())
            throw new ArgumentException("Unproved posture body cursor.");
    }
    private static int EvaluateExpression(JsonElement e,SourceAuthoredPostureFrame f)
    {
        var kind=e.GetProperty("kind").GetString();
        var value=e.GetProperty("value").GetString()!;
        if(kind=="number")return Number(value);
        if(kind=="symbol")return value switch
        {
            "time"=>f.Time,"anim"=>f.Animation,"animtime"=>f.AnimTime,
            _=>throw new ArgumentException("Foreign posture symbol.")
        };
        if(kind=="binary")
        {
            var args=e.GetProperty("args");
            int left=EvaluateExpression(args[0],f);
            return value switch
            {
                "="=>left==EvaluateExpression(args[1],f)?1:0,
                "&&"=>left!=0&&EvaluateExpression(args[1],f)!=0?1:0,
                _=>throw new ArgumentException("Foreign posture operator.")
            };
        }
        throw new ArgumentException("Foreign posture expression.");
    }
    private static bool All(JsonElement group,SourceAuthoredPostureFrame frame)=>
        group.EnumerateArray().All(e=>EvaluateExpression(e,frame)!=0);
    public SourceAuthoredPostureResult Evaluate(SourceAuthoredPostureFrame input)
    {
        Validate(input);
        var frame=input;
        int? target=null,animation=null;
        List<int> fired=[];
        foreach(var row in _states[input.State].GetProperty("rows").EnumerateArray())
        {
            if(!All(row.GetProperty("all"),frame)||!row.GetProperty("groups").EnumerateArray().Any(g=>All(g,frame)))continue;
            var parameters=row.GetProperty("params").EnumerateArray().ToDictionary(v=>v[0].GetString()!,v=>v[1].GetString()!);
            fired.Add(row.GetProperty("site").GetInt32());
            switch(row.GetProperty("kind").GetString())
            {
                case "velset":
                    frame=frame with{VelocityX=BitConverter.SingleToUInt32Bits(float.Parse(parameters["x"],CultureInfo.InvariantCulture))};
                    break;
                case "changestate":
                    target=Number(parameters["value"]);
                    break;
                case "changeanim":
                    animation=Number(parameters["value"]);
                    break;
                default:throw new ArgumentException("Foreign posture controller.");
            }
            // Explicit boundary: do not execute the target state or advance its AIR.
            if(target!=null||animation!=null)break;
        }
        return new(frame,target,animation,fired.AsReadOnly());
    }
}
