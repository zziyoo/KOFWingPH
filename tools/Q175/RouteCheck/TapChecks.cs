using NewKOF.BattleCore.Input;

internal static class TapChecks
{
    internal static void Compare(SourceDoubleTapClock clock,int frame,int seat,IEnumerable<string> observations,
        bool completed,Action<bool,string> check)
    {
        var fields=observations.Single(s=>s.StartsWith((56+seat)+"/")).Split('/');
        check(clock.Frame==frame && clock.Held==(int.Parse(fields[2])>0) &&
            clock.Window==int.Parse(fields[3]) && clock.Timer==int.Parse(fields[4]) &&
            (clock.Pending>=0 && clock.Held)==bool.Parse(fields[5]) &&
            (clock.Pending>=0 && !clock.Held)==bool.Parse(fields[6]) &&
            int.Parse(fields[8])==(completed?1:0),"native BB timer or steps");
    }

    internal static void Exercise(string native,Action<bool,string> check,Action<Action> reject)
    {
        // Independent input prefixes. Only the direction component sees a
        // completed BB here. The session must refuse the second press.
        foreach(var (name,up,next) in new[]{("before",593,601),("last",593,602),("held-last",597,602),("quick",601,602)})
        for(int seat=0;seat<2;seat++)
        {
            var rows=File.ReadLines(Path.Combine(native,$"{name}-{seat}.log"))
                .Where(x=>x.StartsWith("TAP ")).Select(x=>x.Split(' ')).ToLookup(x=>int.Parse(x[1]),x=>x[2]);
            var clock=SourceDoubleTapClock.Begin(10,592);
            for(int t=593;t<=next;t++)
            {
                clock=clock.Advance(t,t<up || t==next,false,out bool complete);
                check(complete==(t==next),"BB priority "+name);
                Compare(clock,t,seat,rows[t],complete,check);
            }
        }
        // Non-owner-specific window and translated epoch. The release
        // distance is one tick in both examples.
        var first=SourceDoubleTapClock.Begin(3,37);
        var held=first.Advance(38,true,false,out _);
        var upEarly=held.Advance(39,false,false,out _);
        upEarly.Advance(40,true,false,out bool last);
        var upLate=held.Advance(39,true,false,out _).Advance(40,false,false,out _);
        var fresh=upLate.Advance(41,true,false,out bool expired);
        check(last && !expired && fresh.Pending==41,"command epoch");
        reject(()=>first.Advance(37,true,false,out _));
        reject(()=>first.Advance(39,false,false,out _));
        reject(()=>first.Advance(38,true,true,out _));
        reject(()=>SourceDoubleTapClock.Begin(0,37));
    }
}
