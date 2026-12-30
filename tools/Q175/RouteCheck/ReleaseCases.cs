using System.Text.Json;
using NewKOF.BattleCore.Input;

internal static partial class WallCases
{
    // Independent component check for physical scripts outside the session
    // input contract too. The observer is only read for post-step comparison.
    internal static void CheckReleaseCases(string folder,byte[] cast,Func<InputBits,int> code)
    {
        using var doc=JsonDocument.Parse(cast);
        var spec=doc.RootElement.GetProperty("command");
        int window=int.Parse(spec.GetProperty("time").GetString()!);
        string name=spec.GetProperty("name").GetString()!.Trim('"');
        var extras=new[]{"stock","below","turn24","turn25","turn26",
            "time24","time25","time26","tail24","tail25","tail26"};
        int samples=0,commands=0;
        foreach(string key in RestartCases.Keys.Concat(extras))
        for(int seat=0;seat<2;seat++)
        {
            var forward=seat==0?InputBits.Right:InputBits.Left;
            var back=seat==0?InputBits.Left:InputBits.Right;
            var data=Lines(Path.Combine(folder,$"{key}-{seat}.log")).Select(l=>l.Split(' '))
                .Where(r=>r.Length>2 && int.TryParse(r[1],out _)).ToLookup(r=>(r[0],int.Parse(r[1])));
            int turn=key.StartsWith("turn")?481+int.Parse(key[4..]):493;
            int press=key.StartsWith("time")?481+int.Parse(key[4..]):
                key.StartsWith("tail")?turn+int.Parse(key[4..]):turn+1;
            var clock=SourceReleaseClock.Begin(window,1-2*seat,480);
            for(int t=480;t<540;t++)
            {
                var input=t==480 || t==turn?forward:t<turn?back:t==press?InputBits.LightPunch:0;
                if(RestartCases.TryGetValue(key,out var route) && t>=route.Advance)
                    input=NewEdge(key,route,t,forward,back);
                clock=clock.Advance(t,input,out bool found);
                string id=(56+seat).ToString();
                if(code(input)!=int.Parse(data[("STEP",t)].Single()[2]) ||
                   data[("BUFFER",t)].Count(r=>r[2]==id+"/"+name)!=(found?1:0))
                    throw new InvalidDataException($"Command drift {key} seat{seat} t{t}");
                if(found)commands++;
                samples++;
            }
        }
        if(samples!=3120)throw new InvalidDataException("Missing command controls.");
        var first=SourceReleaseClock.Begin(window,1,0);
        void Reject(int frame,InputBits key)
        {
            try {first.Advance(frame,key,out _);}
            catch(ArgumentException){return;}
            throw new InvalidDataException("Invalid sample accepted.");
        }
        Reject(1,InputBits.None);
        Reject(0,InputBits.Right|InputBits.Left);
        Reject(0,InputBits.Down);
        Reject(0,InputBits.LightPunch|InputBits.Right);
        Console.WriteLine($"Q233 command scans={samples} completions={commands} invalid=4");
    }

    private static InputBits NewEdge(string name,Route route,int t,InputBits forward,InputBits back)
    {
        if(name=="back" && t==route.Advance ||
            (name is "changed" or "repeat") && t==route.Advance+1)return back;
        return t<route.Later![0]?forward:route.Press(t)?InputBits.LightPunch:0;
    }
}
