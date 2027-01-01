namespace NewKOF.BattleCore.Combat;

/// <summary>Evaluated neutral, full-owner-movement native SuperPause operand domain.</summary>
internal static class SourceImportedSuperOperands
{
    internal static bool TryDuration(SourceActionEffect e,out int duration)=>Try(e,false,out duration);
    internal static bool TryHelperStop(SourceActionEffect e,out int duration)=>Try(e,true,out duration);
    private static bool Try(SourceActionEffect e,bool helper,out int duration)
    {
        duration=0;
        if(e.Kind!="superpause"||e.State<0||e.Time<0||e.Site<0||e.Line<=0||e.CallPath!=null||e.CallOrdinal!=0||e.ProjectileOrigin!=null||e.Values==null)return false;
        string[] fields=["time","movetime","pausebg","endcmdbuftime","darken","anim","p2defmul","poweradd","unhittable"];
        if(helper)fields=[..fields,"sound"];
        if(!e.Values.Keys.SequenceEqual(fields.Where(k=>k!="p2defmul"||e.Values.ContainsKey(k))))return false;
        try
        {
            int I(string k)=>e.Values[k].AsInt;
            bool Integer(string k)=>e.Values[k].Text==null&&!e.Values[k].LegacyUndefined&&e.Values[k].AsFloat==I(k);
            duration=I("time");
            return duration is >=1 and <=600&&fields.Where(k=>k!="p2defmul").All(Integer)&&(helper?duration==1&&I("movetime")==0&&I("darken")==0&&I("sound")==-1&&I("poweradd")==0&&
                e.Values.TryGetValue("p2defmul",out var exact)&&exact.AsFloat==1:I("movetime")==duration)&&I("pausebg")==1&&
                I("endcmdbuftime")==0&&I("darken") is 0 or 1&&I("anim")==-1&&I("unhittable")==1&&
                (!e.Values.TryGetValue("p2defmul",out var mul)||mul.Text==null&&!mul.LegacyUndefined&&mul.AsFloat is >0 and <=10);
        }
        catch(Exception x)when(x is InvalidOperationException or ArithmeticException){return false;}
    }
}
