using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;
using Xunit;
using static NewKOF.BattleCore.Tests.R19F34ExplodTests;

namespace NewKOF.BattleCore.Tests;

public sealed class R19F59HeldExplodsTests
{
    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void SameOwnerDuplicateFiniteAndHeldEffectsUseTheirOwnSourceClocks(int seat)
    {
        var roots=Roots();var me=new SourceExplodOwner(seat,seat);
        var other=new SourceExplodOwner(1-seat,1-seat);var helper=new SourceExplodOwner(seat,seat,7);
        var f=new SourceExplodFrame(null);
        var held=Spec();held["terminalhold"]=1;held["length"]=4;
        Create(f,owner:me);Create(f,owner:me,spec:held);Create(f,owner:other,spec:held);Create(f,owner:helper,spec:held);
        Assert.Equal(2,f.Count(me,7));Assert.Equal(1,f.Count(other,7));Assert.Equal(1,f.Count(helper,7));
        var s=f.Commit(0,roots,[],0)!;
        for(int frame=1;frame<124;frame++) {
            f=new(s);Assert.Equal(frame<=3?2:1,f.Count(me,7));
            if(frame==10)f.Remove(helper,-1);
            s=f.Commit(frame,roots,[],frame is >=12 and <31?SourceObjectPause.Super:0)!;
            var live=Assert.Single(s.Instances,e=>e.Owner==me && e.InstanceId==2);
            Assert.Equal(Math.Min(3,live.Time-1),live.AnimationTick);
            if(frame==23){
                var serialized=BattleCheckpoint.Write(new BattleState(frame+1,roots,41,sourceObjects:
                    new SourceObjectsState(new string('A',64),8,[]){Explods=s}));
                var restored=BattleCheckpoint.Read(serialized);
                Assert.Equal(serialized,BattleCheckpoint.Write(restored));
                s=restored.SourceObjects!.Explods!;
            }
        }
        f=new(s);f.Remove(me,7);Assert.Equal(0,f.Count(me));Assert.Equal(1,f.Count(other));
        Assert.Equal(SourceExplodExit.Explicit,Assert.Single(f.Commit(124,roots,[],0)!.Removals).Reason);
    }

    [Theory]
    [InlineData(-1)] [InlineData(0)] [InlineData(2)]
    public void TerminationMarkerIsOmittedForFiniteAndExactlyOneForHeld(int marker)
    {
        var values=Spec();values["terminalhold"]=marker;
        Assert.Throws<InvalidOperationException>(()=>SourceExplodFrame.ValidateOperands(values));
    }

    [Theory]
    [InlineData(0)] [InlineData(4)] [InlineData(9)]
    public void ExplicitRemoveTimeStillAppliesToAHeldTail(int lifetime) {
        var f=new SourceExplodFrame(null);var held=Spec(lifetime:lifetime);held["terminalhold"]=1;
        Create(f,spec:held);var s=f.Commit(0,Roots(),[],0)!;
        int due=Math.Max(1,lifetime);
        for(int i=1;i<due;i++){s=new SourceExplodFrame(s).Commit(i,Roots(),[],0)!;Assert.Single(s.Instances);}
        f=new(s);Assert.Equal(1,f.Count(new(0,0)));
        var gone=f.Commit(due,Roots(),[],SourceObjectPause.Super)!;
        Assert.Empty(gone.Instances);Assert.Equal(SourceExplodExit.Lifetime,Assert.Single(gone.Removals).Reason);
    }
    [Theory]
    [InlineData(0,true,9,9)] [InlineData(1,true,9,9)]
    [InlineData(0,true,0,1)] [InlineData(1,false,-2,3)] [InlineData(1,false,5,5)]
    public void FrozenWorldAgeIsNotAnExtensionOfTheInstanceLifetime(int seat,bool hold,int lifetime,int maxAge)
    {
        var owner=new SourceExplodOwner(seat,seat);var f=new SourceExplodFrame(null);
        var spec=Spec(lifetime:lifetime);if(hold)spec["terminalhold"]=1;
        Create(f,owner:owner,spec:spec);
        var effects=f.Commit(0,Roots(),[],0)!;
        for(int i=1;i<maxAge;i++)effects=new SourceExplodFrame(effects).Commit(i,Roots(),[],0)!;
        var natural=new BattleState(maxAge,Roots(),41,sourceObjects:new SourceObjectsState(new string('A',64),1,[]){Explods=effects});
        var allowed=BattleCheckpoint.Write(natural);
        Assert.Equal(allowed,BattleCheckpoint.Write(BattleCheckpoint.Read(allowed)));
        var node=System.Text.Json.Nodes.JsonNode.Parse(allowed)!;node["Frame"]=14;
        node["SourceObjects"]!["Explods"]!["Instances"]![0]!["Time"]=maxAge+1;
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(node.ToJsonString())));
    }

    [Theory]
    [InlineData(0,8)] [InlineData(0,9)] [InlineData(0,10)]
    [InlineData(1,8)] [InlineData(1,9)] [InlineData(1,10)]
    public void OneEditedInRangeAgeCannotManufactureElapsedEffectTicks(int seat,int edit)
    {
        var spec=Spec(lifetime:9);spec["terminalhold"]=1;
        var frame=new SourceExplodFrame(null);Create(frame,owner:new(seat,seat),spec:spec);
        var s=frame.Commit(0,Roots(),[],0)!;
        for(int i=1;i<=9;i++)s=new SourceExplodFrame(s).Commit(i,Roots(),[],SourceObjectPause.Super)!;
        Assert.Equal(1,Assert.Single(s.Instances).Time);
        var state=new BattleState(10,Roots(),41,sourceObjects:new SourceObjectsState(new string('A',64),1,[]){Explods=s});
        var wire=BattleCheckpoint.Write(state);Assert.Equal(wire,BattleCheckpoint.Write(BattleCheckpoint.Read(wire)));
        var bad=System.Text.Json.Nodes.JsonNode.Parse(wire)!;
        bad["SourceObjects"]!["Explods"]!["Instances"]![0]!["Time"]=edit;
        Assert.Throws<ArgumentException>(()=>BattleCheckpoint.Read(System.Text.Encoding.UTF8.GetBytes(bad.ToJsonString())));
    }

    [Theory]
    [InlineData(0)] [InlineData(1)]
    public void RealAgeWitnessSurvivesFrozenBirthThenSeparatedStalls(int seat) {
        var spec=Spec(lifetime:9);spec["terminalhold"]=1;
        var frame=new SourceExplodFrame(null);Create(frame,owner:new(seat,seat),spec:spec);
        var s=frame.Commit(0,Roots(),[],SourceObjectPause.Super)!;
        var actual=new List<int>();
        for(int i=0;i<9;i++) {
            if(i>0)s=new SourceExplodFrame(s).Commit(i,Roots(),[],i is 2 or 3 or 6?0:SourceObjectPause.MaxActivation)!;
            var e=Assert.Single(s.Instances);actual.Add(e.Time);
            var w=e.HeldProgress!;Assert.Equal(e.Time,w.LastAdvanceFrame-e.CreatedFrame+1-w.SkippedBeforeAdvance);
            var bytes=BattleCheckpoint.Write(new BattleState(i+1,Roots(),41,sourceObjects:
                new SourceObjectsState(new string('A',64),1,[]){Explods=s}));
            s=BattleCheckpoint.Read(bytes).SourceObjects!.Explods!;
        }
        Assert.Equal(new[]{0,0,1,2,2,2,3,3,3},actual);
        var clock=s.Instances.Single().HeldProgress!;
        Assert.Equal(6,clock.LastAdvanceFrame);Assert.Equal(4,clock.SkippedBeforeAdvance);
    }

}
