using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19MNativeButtonCommandTests
{
    static InputBits Physical(int mask)=>(mask&1)!=0?InputBits.LightPunch|Physical(mask&~1):
        (mask&2)!=0?InputBits.LightKick|Physical(mask&~2):
        (mask&4)!=0?InputBits.HeavyPunch|Physical(mask&~4):
        (mask&8)!=0?InputBits.HeavyKick:InputBits.None;
    static JsonDocument Receipt()=>JsonDocument.Parse(File.ReadAllText(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
        "../../../../../tools/R19F/helper_button_command_reference_evidence.json"))));
    static SourceNativeButtonCommand Definition(JsonElement e)=>new(e.GetProperty("id").GetString()!,
        Physical(e.GetProperty("press").GetInt32()),Physical(e.GetProperty("hold").GetInt32()),Physical(e.GetProperty("release").GetInt32()),
        e.GetProperty("any").GetBoolean(),e.GetProperty("buffer").GetInt32(),e.GetProperty("hitpause").GetBoolean(),e.GetProperty("pauseend").GetBoolean());
    static SourceNativeButtonCommandState Step(SourceNativeButtonCommands profile,SourceNativeButtonCommandState s,JsonElement row)=>
        profile.Sample(s,Physical(row.GetProperty("held").GetInt32()),row.GetProperty("hp").GetBoolean(),row.GetProperty("pause").GetBoolean(),row.GetProperty("extra").GetInt32());

    [Fact]
    public void EveryNormalizedNativeObservationMatchesAfterIndependentCheckpointRestores()
    {
        using var receipt=Receipt();var root=receipt.RootElement;
        Assert.Equal("native-function-measured",root.GetProperty("evidenceGrade").GetString());
        var defs=root.GetProperty("definitions").EnumerateArray().Select(Definition).ToArray();
        var profile=new SourceNativeButtonCommands(defs);var state=profile.Empty();var other=profile.Empty();
        Assert.All(defs,d=>Assert.False(profile.IsActive(state,d.Id)));
        int observed=0;
        foreach(var row in root.GetProperty("samples").EnumerateArray()) {
            var saved=JsonSerializer.Deserialize<SourceNativeButtonCommandState>(JsonSerializer.SerializeToUtf8Bytes(state))!;
            state=Step(profile,state,row);var restored=Step(new SourceNativeButtonCommands(defs),saved,row);
            Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(state),JsonSerializer.SerializeToUtf8Bytes(restored));
            Assert.Equal(state,restored);Assert.Equal(state.GetHashCode(),restored.GetHashCode());
            Assert.Equal(row.GetProperty("timers").EnumerateArray().Select(x=>x.GetInt32()),state.Remaining);
            Assert.Equal(row.GetProperty("active").EnumerateArray().Select(x=>x.GetBoolean()),defs.Select(d=>profile.IsActive(state,d.Id)));
            Assert.All(defs,d=>Assert.False(profile.IsActive(other,d.Id)));
            observed+=defs.Length;
        }
        Assert.Equal(1053,observed);
    }

    [Fact]
    public void TheFirstNativeReleaseSampleAndIndependentHeldInputAreNotRootConsumedEdges()
    {
        var profile=new SourceNativeButtonCommands(new[]{
            new SourceNativeButtonCommand("tap",InputBits.LightPunch,0,0,false,2,true,true),
            new SourceNativeButtonCommand("release",0,0,InputBits.LightKick,false,1,true,true)});
        var root=profile.Sample(profile.Empty(),InputBits.LightPunch);
        root=profile.Sample(root,InputBits.LightPunch);
        var born=profile.Empty();Assert.False(profile.IsActive(born,"tap"));Assert.False(profile.IsActive(born,"release"));
        var first=profile.Sample(born,InputBits.LightPunch);
        Assert.Equal(new[]{2,1},first.Remaining);Assert.Equal(new[]{1,0},root.Remaining);
        Assert.Equal(new[]{1,0},profile.Sample(first,InputBits.LightPunch).Remaining);
        Assert.Equal(new[]{0,0},profile.Sample(root,InputBits.LightPunch).Remaining);
        Assert.Equal(new[]{2,1},profile.Sample(born,InputBits.LightPunch).Remaining);
    }

    [Fact]
    public void UnsupportedMasksDuplicateNamesAndForgedTimersFailClosed()
    {
        var valid=new SourceNativeButtonCommand("edge",InputBits.LightPunch,0,0,false,2,true,true);
        Assert.Throws<ArgumentException>(()=>new SourceNativeButtonCommand("bad",InputBits.Left,0,0,false,2,true,true));
        Assert.Throws<ArgumentException>(()=>new SourceNativeButtonCommand("bad",InputBits.LightPunch,InputBits.LightPunch,0,false,2,true,true));
        Assert.Throws<ArgumentException>(()=>new SourceNativeButtonCommand("bad",0,0,0,false,2,true,true));
        Assert.Throws<ArgumentException>(()=>new SourceNativeButtonCommand("bad",InputBits.LightPunch,0,0,false,0,true,true));
        Assert.Throws<ArgumentException>(()=>new SourceNativeButtonCommands(new[]{valid,valid}));
        var profile=new SourceNativeButtonCommands(new[]{valid});
        Assert.Throws<ArgumentException>(()=>new SourceNativeButtonCommandState(profile.Fingerprint,5,new[]{0}));
        Assert.Throws<ArgumentException>(()=>new SourceNativeButtonCommandState(profile.Fingerprint,1,new[]{0}));
        Assert.Throws<ArgumentException>(()=>new SourceNativeButtonCommandState(profile.Fingerprint,0,new[]{1}));
        Assert.Throws<ArgumentException>(()=>profile.Sample(new SourceNativeButtonCommandState(profile.Fingerprint,0x3333,new[]{5}),0));
        Assert.Throws<ArgumentException>(()=>profile.Sample(new SourceNativeButtonCommandState(profile.Fingerprint,0,new[]{0,0}),0));
        Assert.Throws<ArgumentException>(()=>profile.Sample(profile.Empty(),InputBits.Start));
        Assert.Throws<ArgumentException>(()=>profile.Sample(profile.Empty(),0,false,false,1));
        Assert.Throws<ArgumentException>(()=>profile.IsActive(profile.Empty(),"unknown"));
        var other=new SourceNativeButtonCommands(new[]{new SourceNativeButtonCommand("other",InputBits.LightKick,0,0,false,2,true,true)});
        Assert.Throws<ArgumentException>(()=>other.IsActive(profile.Empty(),"other"));
    }
}
