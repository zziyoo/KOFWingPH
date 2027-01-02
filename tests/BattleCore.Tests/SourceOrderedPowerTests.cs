using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class SourceOrderedPowerTests
{
    static object Number(int n)=>new{kind="number",value=n.ToString(System.Globalization.CultureInfo.InvariantCulture),args=Array.Empty<object>()};
    static object Symbol(string name)=>new{kind="symbol",value=name,args=Array.Empty<object>()};
    static object Row(int line,object effect,object? guard=null)=>new{line,ignoreHitPause=false,gap=(string?)null,all=Array.Empty<object>(),groups=new[]{new[]{guard??Number(1)}},effect};
    static object Add(int value)=>new{kind="poweradd-root",value=Number(value)};
    static object Record(int slot)=>new{kind="varset",index=Number(slot),value=Symbol("power")};
    static object IsPower(int value)=>new{kind="binary",value="=",args=new[]{Symbol("power"),Number(value)}};
    static string Digest(byte[] wire)=>Convert.ToHexString(SHA256.HashData(wire));
    static SourceRouteFacts Facts(bool admit=true)=>new(new Dictionary<string,int>{{"power",2999},{"powermax",3000}},new Dictionary<string,float>(),new Dictionary<string,string>(),false,true,true,false){AcceptRootPower=admit};
    static SourceRouteChoice RunRows(SourceRouteFacts facts,params object[] rows)
    {
        using var doc=JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(rows));
        return SourceOrderedSelection.EvaluateRows(doc.RootElement.EnumerateArray().ToArray(),new HashSet<string>(),facts,false,-2);
    }
    static SourceCommandBank Bank()
    {
        var wire=JsonSerializer.SerializeToUtf8Bytes(new{schema="source-command-bank-v1",engine="5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0",
            inputSource="8a821ba893daf35e31c0cec032f83e7d63f29cda193baa74cf3d2decac6c7d37",compilerSource="34d82a65dac5e51077781833ef0c76f3a6790216dfd71a7afcb9237dc2adf6fb",legacy=true,
            archive=new string('a',64),commandSource=new string('b',64),commonSource=(string?)null,
            commands=new[]{new{name="a",time=15,stepTime=15,buffer=1,hitpause=true,pauseEnd=true,shared=true,steps=Array.Empty<object>(),order=Array.Empty<int>()}}});
        return SourceCommandBank.Parse(wire,Digest(wire));
    }
    [Fact]
    public void RepeatedCommandInventoryValidationDoesNotAllocatePerRow()
    {
        var wire=JsonSerializer.SerializeToUtf8Bytes(new{schema="source-command-bank-v1",engine="5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0",
            inputSource="8a821ba893daf35e31c0cec032f83e7d63f29cda193baa74cf3d2decac6c7d37",compilerSource="34d82a65dac5e51077781833ef0c76f3a6790216dfd71a7afcb9237dc2adf6fb",legacy=true,
            archive=new string('a',64),commandSource=new string('b',64),commonSource=(string?)null,
            commands=Enumerable.Range(0,250).Select(i=>new{name="command"+i,time=15,stepTime=15,buffer=1,hitpause=true,pauseEnd=true,shared=true,
                steps=new[]{new{greater=false,keys=new[]{new{key="a",held=false,release=false,lenient=false,charge=0}}}},order=new[]{0}}).ToArray()});
        var bank=SourceCommandBank.Parse(wire,Digest(wire));var idle=bank.Begin();
        Assert.Empty(bank.ActiveNames(idle));
        long before=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<100;i++)Assert.Empty(bank.ActiveNames(idle));
        long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
        Assert.True(allocated<250_000,$"Repeated inventory allocated {allocated} bytes.");
        var pressed=bank.Step(idle,new(SourceCommandKeys.A,1));Assert.Equal(250,bank.ActiveNames(pressed).Length);
    }
    static SourceOrderedNegative Negative(SourceCommandBank b,object[] first,object[] second)
    {
        string source=new('c',64),member="own.cns";
        var wire=JsonSerializer.SerializeToUtf8Bytes(new{schema="source-ordered-negative-v1",engine="5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0",archive=b.Archive,commandBank=b.Identity,commandSource=b.CommandSource,commonSource=(string?)null,
            executableMembers=new[]{new{member,source}},phases=new[]{new{state=-3,member,source,line=1,controllers=first},new{state=-2,member,source,line=10,controllers=second}}});
        return SourceOrderedNegative.Parse(wire,Digest(wire),b);
    }
    [Fact]
    public void NegativeScriptReadsAuthoritativeSystemVariable()
    {
        var facts=Facts() with {Integers=new Dictionary<string,int>{{"power",2999},{"powermax",3000},{"sysvar(1)",2}}};
        var call=new{kind="call",value="sysvar",args=new[]{Number(1)}};
        var row=Row(2,new{kind="varset",index=Number(0),value=call});
        var result=RunRows(facts,row);
        Assert.Equal(SourceRouteStatus.None,result.Status);
        Assert.Equal(2,result.VariableWrites[0]);
        Assert.Equal(SourceRouteStatus.Refused,RunRows(Facts(),row).Status);
    }
    [Fact]
    public void RepeatedSourcePredicatesDoNotAllocatePerExpressionTree()
    {
        var guard=new{kind="binary",value="=",args=new[]{Symbol("power"),Number(0)}};
        var fixture=Enumerable.Range(1,250).Select(i=>Row(i,Add(1),guard)).ToArray();
        using var doc=JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(fixture));
        var rows=doc.RootElement.EnumerateArray().ToArray();var active=new HashSet<string>();var facts=Facts();
        for(int i=0;i<3;i++)Assert.Equal(SourceRouteStatus.None,SourceOrderedSelection.EvaluateRows(rows,active,facts,false,-2).Status);
        long before=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<20;i++)Assert.Null(SourceOrderedSelection.EvaluateRows(rows,active,facts,false,-2).PowerWrite);
        long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
        Assert.True(allocated<1_000_000,$"Repeated identical predicates allocated {allocated} bytes.");
    }
    [Fact]
    public void PowerClampsPerControllerAndSubsequentTriggersSeeCurrentValue()
    {
        var result=RunRows(Facts(),Row(2,Add(50)),Row(3,Record(0),IsPower(3000)),Row(4,Add(-10)),Row(5,Record(1),IsPower(2990)));
        Assert.Equal(SourceRouteStatus.None,result.Status);
        Assert.Equal(2990,result.PowerWrite);
        Assert.Equal(3000,result.VariableWrites[0]);
        Assert.Equal(2990,result.VariableWrites[1]);
    }
    [Fact]
    public void NativeIntegerSaturationCannotWrapMeter()
    {
        var result=RunRows(Facts(),Row(2,Add(int.MaxValue)),Row(3,Record(0)),Row(4,Add(int.MinValue)));
        Assert.Equal(SourceRouteStatus.None,result.Status);
        Assert.Equal(3000,result.VariableWrites[0]);
        Assert.Equal(0,result.PowerWrite);
    }
    [Fact]
    public void NegativePhasesCarryPowerAndDiscardItOnLaterRefusal()
    {
        var bank=Bank();
        var first=new[]{Row(2,Add(1)),Row(3,Record(0))};
        var second=new[]{Row(11,Add(-17),IsPower(3000)),Row(12,Record(1))};
        var result=Negative(bank,first,second).Run(bank,bank.Begin(),Facts());
        Assert.Equal(SourceRouteStatus.None,result.Status);
        Assert.Equal(2983,result.PowerWrite);
        Assert.Equal(3000,result.VariableWrites[0]);
        Assert.Equal(2983,result.VariableWrites[1]);
        var refused=Negative(bank,first,[..second,Row(13,new{kind="unsupported",sourceKind="unknown"})]).Run(bank,bank.Begin(),Facts());
        Assert.Equal(SourceRouteStatus.Refused,refused.Status);
        Assert.Null(refused.PowerWrite);
        Assert.Empty(refused.VariableWrites);
    }
    [Fact]
    public void SelectionSeesCurrentPowerAndReturnsItsDebitWithSelectedState()
    {
        using var doc=JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(new[]{Row(2,Add(1)),Row(3,Add(-1000),IsPower(3000)),Row(4,new{kind="changestate",destination=Number(3000)},IsPower(2000))}));
        var result=SourceOrderedSelection.EvaluateRows(doc.RootElement.EnumerateArray().ToArray(),new HashSet<string>(),Facts(),false,-1);
        Assert.Equal(SourceRouteStatus.Selected,result.Status);
        Assert.Equal(3000,result.State);
        Assert.Equal(2000,result.PowerWrite);
    }
    [Fact]
    public void UnlinkedHostAndSuppressedConditionsNeverWritePower()
    {
        var refused=RunRows(Facts(false),Row(2,Add(1)));
        Assert.Equal(SourceRouteStatus.Refused,refused.Status);
        Assert.Null(refused.PowerWrite);
        var untouched=RunRows(Facts(),Row(2,Add(1),Number(0)));
        Assert.Equal(SourceRouteStatus.None,untouched.Status);
        Assert.Null(untouched.PowerWrite);
    }

    static object Set(int value)=>new{kind="powerset-root",value=Number(value)};

    [Fact]
    public void AbsolutePowerWriteIsOrderedClampedAndVisibleToLaterController()
    {
        var r=RunRows(Facts(),Row(1,Set(1000)),Row(2,Record(0),IsPower(1000)),
            Row(3,Add(50)),Row(4,Record(1),IsPower(1050)),Row(5,Set(int.MaxValue)),
            Row(6,Record(2),IsPower(3000)),Row(7,Set(int.MinValue)));
        Assert.Equal(SourceRouteStatus.None,r.Status);
        Assert.Equal(0,r.PowerWrite);
        Assert.Equal(1000,r.VariableWrites[0]);
        Assert.Equal(1050,r.VariableWrites[1]);
        Assert.Equal(3000,r.VariableWrites[2]);
    }

    [Fact]
    public void AbsolutePowerWriteNeedsAuthoritativeHostAndCrossPhaseRead()
    {
        var refused=RunRows(Facts(false),Row(1,Set(10)));
        Assert.Equal(SourceRouteStatus.Refused,refused.Status);
        Assert.Null(refused.PowerWrite);
        var bank=Bank();
        var negative=Negative(bank,new[]{Row(2,Set(2000))},new[]{Row(11,Record(0),IsPower(2000)),Row(12,Add(-100))});
        var result=negative.Run(bank,bank.Begin(),Facts());
        Assert.Equal(SourceRouteStatus.None,result.Status);
        Assert.Equal(1900,result.PowerWrite);
        Assert.Equal(2000,result.VariableWrites[0]);
    }

    [Fact]
    public void StaleNegativeBankReportsUncompiledPowerButAdmittedBankDoesNot()
    {
        var bank=Bank();
        Assert.True(Negative(bank,[],[Row(12,new{kind="unsupported",sourceKind="powerset"})]).HasUncompiledRootPowerWrites);
        Assert.True(Negative(bank,[],[Row(12,new{kind="unsupported",sourceKind="poweradd"})]).HasUncompiledRootPowerWrites);
        Assert.False(Negative(bank,[],[Row(12,Set(1000))]).HasUncompiledRootPowerWrites);
        Assert.False(Negative(bank,[],[Row(12,new{kind="unsupported",sourceKind="unknown"})]).HasUncompiledRootPowerWrites);
    }
}
