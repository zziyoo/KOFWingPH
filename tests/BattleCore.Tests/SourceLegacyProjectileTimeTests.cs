using System.Text.Json;
using NewKOF.BattleCore.Combat;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class SourceLegacyProjectileTimeTests
{
    static object Number(int n)=>new{kind="number",value=n.ToString(System.Globalization.CultureInfo.InvariantCulture),args=Array.Empty<object>()};
    static object Binary(string op,object a,object b)=>new{kind="binary",value=op,args=new[]{a,b}};
    static object Trigger(bool negate,string op,int age)
    {
        object time=new{kind="call",value="projhittime",args=new[]{Number(12)}};
        object both=Binary("&&",Binary(">=",time,Number(0)),Binary(op,time,Number(age)));
        return negate?new{kind="unary",value="!",args=new[]{both}}:both;
    }
    static SourceRouteChoice Run(int? time,bool negate,string op,int age)
    {
        var row=new{line=1,ignoreHitPause=false,gap=(string?)null,all=Array.Empty<object>(),groups=new[]{new[]{Trigger(negate,op,age)}},effect=new{kind="varset",index=Number(0),value=Number(1)}};
        using var doc=JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(new[]{row}));
        var ints=new Dictionary<string,int>();
        if(time.HasValue)ints["projhittime(12)"]=time.Value;
        SourceOrderedSelection.ValidateRows(doc.RootElement.EnumerateArray().ToArray());
        return SourceOrderedSelection.EvaluateRows(doc.RootElement.EnumerateArray().ToArray(),new HashSet<string>(),new(ints,new Dictionary<string,float>(),new Dictionary<string,string>(),false,true,true,false),false,-2);
    }
    [Theory]
    [InlineData(-1,false,"<=",4,false)]
    [InlineData(-1,true,"<=",4,true)]
    [InlineData(0,false,"=",1,false)]
    [InlineData(1,false,"=",1,true)]
    [InlineData(4,false,"<=",4,true)]
    [InlineData(5,false,"<=",4,false)]
    [InlineData(5,true,"<=",4,true)]
    public void LegacyCommaPredicateChecksNonnegativeTimerBeforeNegation(int time,bool negate,string op,int age,bool fired)
    {
        var result=Run(time,negate,op,age);
        Assert.Equal(SourceRouteStatus.None,result.Status);
        Assert.Equal(fired,result.VariableWrites.ContainsKey(0));
    }
    [Fact]
    public void NoInventedProjectileHistory()
    {
        var result=Run(null,false,"=",1);
        Assert.Equal(SourceRouteStatus.Refused,result.Status);
        Assert.Empty(result.VariableWrites);
    }
}
