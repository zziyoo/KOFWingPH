using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19MNativeButtonVariantTests
{
    static InputBits Physical(int mask)=>(mask&1)!=0?InputBits.LightPunch|Physical(mask&~1):
        (mask&2)!=0?InputBits.LightKick|Physical(mask&~2):
        (mask&4)!=0?InputBits.HeavyPunch|Physical(mask&~4):
        (mask&8)!=0?InputBits.HeavyKick:InputBits.None;
    static SourceNativeButtonCommand Definition(JsonElement e)=>new(e.GetProperty("id").GetString()!,
        Physical(e.GetProperty("press").GetInt32()),Physical(e.GetProperty("hold").GetInt32()),
        Physical(e.GetProperty("release").GetInt32()),e.GetProperty("any").GetBoolean(),
        e.GetProperty("buffer").GetInt32(),e.GetProperty("hitpause").GetBoolean(),e.GetProperty("pauseend").GetBoolean());

    [Fact]
    public void NativeSameNameGroupKeepsEachVariantBufferAndQueriesTheirUnion()
    {
        using var receipt=JsonDocument.Parse(File.ReadAllText(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "../../../../../tools/R19F/helper_button_variant_reference_evidence.json"))));
        var doc=receipt.RootElement;
        Assert.Equal("native-function-measured",doc.GetProperty("evidenceGrade").GetString());
        var defs=doc.GetProperty("definitions").EnumerateArray().Select(Definition).ToArray();
        Assert.Contains(defs.GroupBy(d=>d.Id),g=>g.Count()>1);
        var profile=new SourceNativeButtonCommands(defs,allowSameNameVariants:true);
        var state=profile.Empty();var unrelated=profile.Empty();
        int observations=0;
        foreach(var row in doc.GetProperty("samples").EnumerateArray()){
            var saved=JsonSerializer.Deserialize<SourceNativeButtonCommandState>(JsonSerializer.SerializeToUtf8Bytes(state))!;
            var mask=Physical(row.GetProperty("held").GetInt32());var hp=row.GetProperty("hp").GetBoolean();var pause=row.GetProperty("pause").GetBoolean();var extra=row.GetProperty("extra").GetInt32();
            state=profile.Sample(state,mask,hp,pause,extra);
            Assert.Equal(state,new SourceNativeButtonCommands(defs,allowSameNameVariants:true).Sample(saved,mask,hp,pause,extra));
            Assert.Equal(row.GetProperty("timers").EnumerateArray().Select(x=>x.GetInt32()),state.Remaining);
            Assert.Equal(row.GetProperty("active").EnumerateArray().Select(x=>x.GetBoolean()),defs.Select(d=>profile.IsActive(state,d.Id)));
            Assert.All(defs,d=>Assert.False(profile.IsActive(unrelated,d.Id)));
            observations+=defs.Length;
        }
        Assert.Equal(117*defs.Length,observations);
    }

    [Fact]
    public void RepeatedNamesAreExplicitAndProfilesCannotSubstituteVariantLayout()
    {
        SourceNativeButtonCommand a=new("edge",InputBits.LightPunch,0,0,false,3,true,true);
        SourceNativeButtonCommand b=new("edge",InputBits.HeavyPunch,0,0,false,1,true,true);
        Assert.Throws<ArgumentException>(()=>new SourceNativeButtonCommands(new[]{a,b}));
        var group=new SourceNativeButtonCommands(new[]{a,b},allowSameNameVariants:true);
        var reordered=new SourceNativeButtonCommands(new[]{b,a},allowSameNameVariants:true);
        var single=new SourceNativeButtonCommands(new[]{a},allowSameNameVariants:true);
        var state=group.Sample(group.Empty(),InputBits.LightPunch);
        Assert.True(group.IsActive(state,"edge"));Assert.Equal(new[]{3,0},state.Remaining);
        state=group.Sample(state,InputBits.HeavyPunch);
        Assert.Equal(new[]{2,1},state.Remaining);Assert.True(group.IsActive(state,"edge"));
        state=group.Sample(state,0);Assert.Equal(new[]{1,0},state.Remaining);Assert.True(group.IsActive(state,"edge"));
        state=group.Sample(state,0);Assert.False(group.IsActive(state,"edge"));
        Assert.Throws<ArgumentException>(()=>reordered.IsActive(state,"edge"));
        Assert.Throws<ArgumentException>(()=>single.IsActive(state,"edge"));
        Assert.Throws<ArgumentException>(()=>group.IsActive(state,"unknown"));
    }
}
