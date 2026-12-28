using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceOrderedDetectorInputState(string ProgramFingerprint,int OwnerSeat,int Samples,SourceNativeButtonCommandState Clock);
public sealed record SourceOrderedDetectorInputSample(SourceOrderedDetectorInputState State,IReadOnlyList<string> Active);

/// <summary>The actual detector's one-step named command subset, compiled from
/// the bound source product and executed by BattleCore's existing native
/// button/dollar-cardinal clock. The caller owns per-actor command sharing,
/// facing, device sampling and global pause; this scope is the normal sample.</summary>
public sealed class SourceOrderedDetectorCommandClock
{
    private static readonly string[] Names=["/command","AI","B","D","F","U","a","b","c","start","x","y","z"];
    private static readonly Dictionary<string,InputBits> Buttons=new(StringComparer.Ordinal)
    {
        ["a"]=InputBits.LightKick,["b"]=InputBits.HeavyKick,["c"]=InputBits.SourceC,
        ["x"]=InputBits.LightPunch,["y"]=InputBits.HeavyPunch,["z"]=InputBits.SourceZ,["s"]=InputBits.Start
    };
    private static readonly Dictionary<string,SourceNativeRelativeDirection> Directions=new(StringComparer.Ordinal)
    {
        ["$F"]=SourceNativeRelativeDirection.Forward,["$B"]=SourceNativeRelativeDirection.Back,
        ["$D"]=SourceNativeRelativeDirection.Down,["$U"]=SourceNativeRelativeDirection.Up
    };
    private readonly SourceNativeButtonCommands _clock;
    public string ProgramFingerprint {get;}
    public string CommandFingerprint {get;}
    private SourceOrderedDetectorCommandClock(SourceOrderedDetectorProgram p,SourceNativeButtonCommands clock)
    {ProgramFingerprint=p.Fingerprint;CommandFingerprint=p.CommandFingerprint;_clock=clock;}
    private static string Alias(string name)=>name=="/command"?"detector-held-any":name;
    private static Dictionary<string,string> Entries(JsonElement json)
    {
        var result=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var pair in json.EnumerateArray()){
            SourceOrderedActorQueue.Require(pair.GetArrayLength()==2&&result.TryAdd(pair[0].GetString()!,pair[1].GetString()!),"Duplicate or malformed CMD parameter.");
        }
        return result;
    }
    public static SourceOrderedDetectorCommandClock Parse(SourceOrderedDetectorProgram program,byte[] command)
    {
        ArgumentNullException.ThrowIfNull(program);ArgumentNullException.ThrowIfNull(command);
        SourceOrderedActorQueue.Require(Convert.ToHexString(SHA256.HashData(command)).ToLowerInvariant()==program.CommandFingerprint,"Foreign detector CMD product.");
        try{
            using var doc=JsonDocument.Parse(command);var data=doc.RootElement;
            var defaults=Entries(data.GetProperty("defaults"));var remap=Entries(data.GetProperty("remap"));
            SourceOrderedActorQueue.Require(data.GetProperty("inputNative").GetString()=="8a821ba893daf35e31c0cec032f83e7d63f29cda193baa74cf3d2decac6c7d37"
                &&defaults.Count==2&&defaults.GetValueOrDefault("command.time")=="15"&&defaults.GetValueOrDefault("command.buffer.time")=="1"
                &&remap.Count==7&&Buttons.Keys.All(k=>remap.GetValueOrDefault(k)==k),"Unproved source CMD defaults/remap.");
            var rows=new List<SourceNativeButtonCommand>();var observed=new Dictionary<string,HashSet<string>>(StringComparer.Ordinal);
            foreach(var row in data.GetProperty("definitions").EnumerateArray()){
                string name=row.GetProperty("name").GetString()!;
                if(!Names.Contains(name,StringComparer.Ordinal))continue;
                var fields=Entries(row.GetProperty("entries"));
                SourceOrderedActorQueue.Require(fields.Count==3&&fields.GetValueOrDefault("name")=="\""+name+"\""
                    &&fields.GetValueOrDefault("time")=="1"&&fields.TryGetValue("command",out _),"Unproved detector one-step CMD row.");
                string raw=fields["command"];bool held=raw.StartsWith("/",StringComparison.Ordinal);
                string key=held?raw[1..]:raw;
                if(!observed.TryGetValue(name,out var variants))observed[name]=variants=new(StringComparer.Ordinal);
                SourceOrderedActorQueue.Require(variants.Add(raw)&&held==(name=="/command"),"Unproved detector variant.");
                if(Buttons.TryGetValue(key,out var bit))
                    rows.Add(new(Alias(name),held?0:bit,held?bit:0,0,false,1,true,true,0,false,(bit&SourceNativeButtonCommand.ExtraButtons)!=0));
                else if(Directions.TryGetValue(key,out var d))
                    rows.Add(new(Alias(name),d,held,1,true,true));
                else throw new ArgumentException("Unsupported detector CMD key.");
            }
            var all=Buttons.Keys.Concat(Directions.Keys).ToHashSet(StringComparer.Ordinal);
            SourceOrderedActorQueue.Require(rows.Count==33&&observed.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(Names)
                &&observed["AI"].SetEquals(all)&&observed["/command"].SetEquals(all.Select(k=>"/"+k))
                &&Names.Where(n=>n is not("AI" or "/command")).All(n=>observed[n].SetEquals(new[]{
                    n=="start"?"s":n is "F" or "B" or "U" or "D"?"$"+n:n})), "Unproved detector command definition set.");
            return new(program,new(rows,allowSameNameVariants:true));
        }catch(Exception e)when(e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {throw new ArgumentException("Malformed detector CMD product.",e);}
    }
    public SourceOrderedDetectorInputState Empty(int ownerSeat)
    {
        SourceOrderedActorQueue.Require(ownerSeat is 0 or 1,"Foreign command owner seat.");
        return new(ProgramFingerprint,ownerSeat,0,_clock.Empty());
    }
    private void Validate(SourceOrderedDetectorInputState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        SourceOrderedActorQueue.Require(state.ProgramFingerprint==ProgramFingerprint&&state.OwnerSeat is 0 or 1&&state.Samples>=0&&state.Clock is not null&&(state.Samples==0)==(state.Clock.Ages==0),"Foreign detector input clock.");
        _clock.Validate(state.Clock!);
    }
    public IReadOnlyList<string> Active(SourceOrderedDetectorInputState state)
    {
        Validate(state);
        return Names.Where(n=>_clock.IsActive(state.Clock,Alias(n))).Order(StringComparer.Ordinal).ToArray();
    }
    public SourceOrderedDetectorInputSample Sample(SourceOrderedDetectorInputState state,InputBits held,SourceNativeRelativeDirection relative)
    {
        Validate(state);
        var next=new SourceOrderedDetectorInputState(ProgramFingerprint,state.OwnerSeat,checked(state.Samples+1),_clock.SampleRelative(state.Clock,held,relative));
        return new(next,Active(next));
    }
}
