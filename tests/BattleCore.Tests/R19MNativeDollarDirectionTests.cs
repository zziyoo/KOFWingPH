using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class R19MNativeDollarDirectionTests
{
    static InputBits Physical(int mask)=>(mask&1)!=0?InputBits.LightPunch|Physical(mask&~1):
        (mask&2)!=0?InputBits.LightKick|Physical(mask&~2):
        (mask&4)!=0?InputBits.HeavyPunch|Physical(mask&~4):
        (mask&8)!=0?InputBits.HeavyKick:InputBits.None;
    static SourceNativeButtonCommand Definition(JsonElement e)
    {
        string id=e.GetProperty("id").GetString()!;int b=e.GetProperty("buffer").GetInt32();
        bool hp=e.GetProperty("hitpause").GetBoolean(),pause=e.GetProperty("pauseend").GetBoolean();
        int dir=e.GetProperty("dir").GetInt32();
        return dir!=0?new(id,(SourceNativeRelativeDirection)dir,e.GetProperty("hold").GetBoolean(),b,hp,pause):
            new(id,Physical(e.GetProperty("press").GetInt32()),0,0,false,b,hp,pause);
    }
    [Fact]
    public void DollarCardinalsMatchNativeClockThroughConflictsPauseAndRollback()
    {
        using var receipt=JsonDocument.Parse(File.ReadAllText(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "../../../../../tools/R19F/helper_dollar_direction_reference_evidence.json"))));
        var doc=receipt.RootElement;
        Assert.Equal("native-function-measured",doc.GetProperty("evidenceGrade").GetString());
        var defs=doc.GetProperty("definitions").EnumerateArray().Select(Definition).ToArray();
        var p=new SourceNativeButtonCommands(defs,allowSameNameVariants:true);var state=p.Empty();var other=p.Empty();
        Assert.Equal((ushort)0,state.DirectionAges);
        int count=0;
        foreach(var row in doc.GetProperty("samples").EnumerateArray()){
            var mask=Physical(row.GetProperty("held").GetInt32());var dirs=(SourceNativeRelativeDirection)row.GetProperty("dirs").GetInt32();
            bool hp=row.GetProperty("hp").GetBoolean(),pause=row.GetProperty("pause").GetBoolean();int extra=row.GetProperty("extra").GetInt32();
            var saved=JsonSerializer.Deserialize<SourceNativeButtonCommandState>(JsonSerializer.SerializeToUtf8Bytes(state))!;
            state=p.SampleRelative(state,mask,dirs,hp,pause,extra);
            var restored=new SourceNativeButtonCommands(defs,allowSameNameVariants:true).SampleRelative(saved,mask,dirs,hp,pause,extra);
            Assert.Equal(state,restored);Assert.Equal(state.GetHashCode(),restored.GetHashCode());
            Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(state),JsonSerializer.SerializeToUtf8Bytes(restored));
            Assert.Equal(row.GetProperty("directionAges").GetUInt16(),state.DirectionAges);
            Assert.Equal(row.GetProperty("timers").EnumerateArray().Select(x=>x.GetInt32()),state.Remaining);
            Assert.Equal(row.GetProperty("active").EnumerateArray().Select(x=>x.GetBoolean()),defs.Select(d=>p.IsActive(state,d.Id)));
            Assert.All(defs,d=>Assert.False(p.IsActive(other,d.Id)));
            count+=defs.Length;
        }
        Assert.Equal(1360,count);
    }
    [Fact]
    public void HeldDollarForwardReTriggersOnChangesToOtherRelativeAxesNotOnSteadyInput()
    {
        var p=new SourceNativeButtonCommands(new[]{
            new SourceNativeButtonCommand("edge",SourceNativeRelativeDirection.Forward,false,1,true,true),
            new SourceNativeButtonCommand("hold",SourceNativeRelativeDirection.Forward,true,1,true,true)
        });
        var state=p.Empty();
        void Sample(SourceNativeRelativeDirection dir,bool edge,bool hold){
            state=p.SampleRelative(state,0,dir);
            Assert.Equal(edge,p.IsActive(state,"edge"));Assert.Equal(hold,p.IsActive(state,"hold"));
        }
        var f=SourceNativeRelativeDirection.Forward;var b=SourceNativeRelativeDirection.Back;var u=SourceNativeRelativeDirection.Up;
        Sample(0,false,false);Sample(f,true,true);Sample(f,false,true);
        Sample(f|b,true,true);Sample(f|b,false,true);Sample(f,true,true);
        Sample(f|u,true,true);Sample(f|u,false,true);Sample(f,true,true);
        Sample(b,false,false);
    }
    [Fact]
    public void DirectionAdmissionAndStateShapeFailClosedAndLegacyWireHasNoNewField()
    {
        var d=new SourceNativeButtonCommand("f",SourceNativeRelativeDirection.Forward,false,1,true,true);
        var p=new SourceNativeButtonCommands(new[]{d});var state=p.Empty();
        Assert.Throws<ArgumentException>(()=>new SourceNativeButtonCommand("invalid",0,false,1,true,true));
        Assert.Throws<ArgumentException>(()=>new SourceNativeButtonCommand("invalid",SourceNativeRelativeDirection.Up|SourceNativeRelativeDirection.Forward,false,1,true,true));
        Assert.Throws<ArgumentException>(()=>p.Sample(state,0));
        Assert.Throws<ArgumentException>(()=>p.SampleRelative(state,0,(SourceNativeRelativeDirection)16));
        Assert.Throws<ArgumentException>(()=>p.IsActive(new SourceNativeButtonCommandState(p.Fingerprint,0,new[]{0}),"f"));
        Assert.Throws<ArgumentException>(()=>new SourceNativeButtonCommandState(p.Fingerprint,0x1111,new[]{0},0));
        Assert.Throws<ArgumentException>(()=>new SourceNativeButtonCommandState(p.Fingerprint,0x1111,new[]{0},0x1115));
        var old=new SourceNativeButtonCommands(new[]{new SourceNativeButtonCommand("f",InputBits.LightPunch,0,0,false,1,true,true)});
        Assert.Null(old.Empty().DirectionAges);
        Assert.DoesNotContain("DirectionAges",JsonSerializer.Serialize(old.Empty()));
        Assert.Throws<ArgumentException>(()=>old.SampleRelative(old.Empty(),0,0));
        Assert.Throws<ArgumentException>(()=>old.IsActive(state,"f"));
    }
    [Fact]
    public void DefinitionRoundtripRetainsLegacyWireAndRejectsMixedDirectionButtonOperands()
    {
        var legacy=new SourceNativeButtonCommand("edge",InputBits.LightPunch,0,0,false,3,true,true);
        var raw=JsonSerializer.Serialize(legacy);
        Assert.DoesNotContain("DollarDirection",raw);
        Assert.DoesNotContain("DollarHold",raw);
        Assert.Equal(legacy,JsonSerializer.Deserialize<SourceNativeButtonCommand>(raw));
        var directional=new SourceNativeButtonCommand("held",SourceNativeRelativeDirection.Back,true,1,true,false);
        Assert.Equal(directional,JsonSerializer.Deserialize<SourceNativeButtonCommand>(JsonSerializer.Serialize(directional)));
        Assert.Throws<ArgumentException>(()=>JsonSerializer.Deserialize<SourceNativeButtonCommand>(
            raw[..^1]+",\"DollarDirection\":8}"));
        Assert.Throws<ArgumentException>(()=>JsonSerializer.Deserialize<SourceNativeButtonCommand>(
            raw[..^1]+",\"DollarHold\":true}"));
    }
}
