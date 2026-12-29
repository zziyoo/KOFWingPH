using System.Text.Json;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.State;
if(args.Length!=1)throw new ArgumentException("Pass the pinned opening-life JSON observations.");
using var document=JsonDocument.Parse(File.ReadAllText(args[0]));
void Check(bool ok,string why){if(!ok)throw new Exception(why);}
Check(document.RootElement.GetProperty("referenceCommit").GetString()=="5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0","wrong pinned reference");
int cases=0,observations=0,teamReferences=0;
foreach(var c in document.RootElement.GetProperty("cases").EnumerateArray()){
    if(c.GetProperty("sharedPeer").GetBoolean()){teamReferences++;continue;}
    bool red=c.GetProperty("redLifeEnabled").GetBoolean(),share=c.GetProperty("lifeShare").GetBoolean();
    int age=c.GetProperty("age").GetInt32(),max=c.GetProperty("maxLife").GetInt32();
    var roots=Enumerable.Range(0,2).Select(seat=>{
        int maximum=seat==1 && max>1?max+86:max;
        int initial=c.GetProperty("partial").GetBoolean() && age==0?Math.Max(1,maximum/3):maximum;
        return FighterState.Create(seat,maximum,seat==0?-100:100,seat==0?Facing.Right:Facing.Left) with {
            Health=initial,SourceEntryLife=new(initial,false,-2,0,-1,red,share)};
    }).ToArray();
    foreach(var o in c.GetProperty("observations").EnumerateArray()){
        string stage=o.GetProperty("event").GetString()!;int actor=o.GetProperty("actor").GetInt32();
        if(age==0 && stage is "between-writes" or "after-max")SourceObjectPlan.ApplyOpeningLife(roots,actor,stage=="after-max",c.GetProperty("protected").GetBoolean());
        for(int seat=0;seat<2;seat++){
            var expected=o.GetProperty("roots")[seat];var f=roots[seat];var life=f.SourceEntryLife!;
            Check(f.Health==expected.GetProperty("life").GetInt32() && f.MaxHealth==expected.GetProperty("lifeMax").GetInt32(),"configured/current life mismatch");
            Check(life.RedLife==expected.GetProperty("redLife").GetInt32() && life.GetHitPlayerNo==expected.GetProperty("getHitPlayerNo").GetInt32(),"red life/get-hit origin mismatch");
            Check(!life.KnockedOut==expected.GetProperty("alive").GetBoolean(),"Alive changed before native KO phase");
            Check(life.LastHitter==o.GetProperty("lastHitter")[seat].GetInt32() && life.WinType==o.GetProperty("winType")[seat].GetInt32(),"team-indexed life effects mismatch");
        }
        observations++;
    }
    cases++;
}
Check(cases==256 && observations==2048 && teamReferences==128,"reference case inventory changed");
Console.WriteLine($"{cases}/256 admitted ordinary 1v1 life cases, {observations} exact lifecycle observations; {teamReferences} team cases and 64 KO gates remain reference boundary evidence.");
