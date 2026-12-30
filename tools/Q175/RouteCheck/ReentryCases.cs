using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

internal static partial class WallCases
{
    private static readonly Dictionary<string,Route> ReentryCases=new()
    {
        ["repeat"]=Fresh(50,61,515,3),["early"]=Fresh(50,61,514,3),["late"]=Fresh(50,61,516,3),
        ["outside"]=Fresh(49,60,515,3),["below"]=Fresh(50,61,515,3),["below-outside"]=Fresh(49,60,515,3)
    };

    private static InputBits RepeatEdge(string name,int start,int t,InputBits forward,InputBits back)
    {
        string pattern=name switch{"reverse"=>"BFB","incomplete"=>"FB","hold"=>"FBBF",_=>"FBF"};
        int i=t-start;
        return i==pattern.Length?InputBits.LightPunch:i>pattern.Length?0:pattern[i]=='F'?forward:back;
    }

    internal static void CheckReentry(string folder,byte[] cast,Func<InputBits,int> code,
        Func<int,bool,int,BattleSimulation> load,Func<string,int,int,FrameInput> opening)
    {
        using var doc=JsonDocument.Parse(cast);
        var spec=doc.RootElement.GetProperty("command");
        int window=int.Parse(spec.GetProperty("time").GetString()!);
        string name=spec.GetProperty("name").GetString()!.Trim('"');
        int samples=0,recognized=0,refused=0;
        foreach(int seat in new[]{0,1})
        {
            foreach(int power in new[]{999,1001,2000})
            {
                try{load(seat,true,power);throw new InvalidDataException("Unverified stock accepted");}
                catch(ArgumentException e) when(e.Message=="Unsupported pre-miss stock."){refused++;}
            }
            var forward=seat==0?InputBits.Right:InputBits.Left;
            var back=seat==0?InputBits.Left:InputBits.Right;
            // The funded native comparison omits the earlier Forward. Even
            // with sub-threshold stock the existing retry requires that edge.
            var low=load(seat,true,1999);
            var state=low.CreatePublicOpeningStart(-60,60,1);
            for(int t=0;t<=480;t++)
            {
                InputBits left=t<436?forward:0,right=t>=432?back:0;
                var input=t<386?opening("near",t,seat):new FrameInput(t,seat==0?left:right,seat==0?right:left);
                state=low.Step(state,input).State;
            }
            var before=BattleCheckpoint.Write(state);
            foreach(var s in new[]{state,BattleCheckpoint.Read(before)})
            {
                try{low.Step(s,new(481,back,back));throw new InvalidDataException("Missing Forward accepted");}
                catch(ArgumentException e) when(e.Message=="Unsettled source command prefix."){refused++;}
                if(!before.SequenceEqual(BattleCheckpoint.Write(s)))throw new InvalidDataException("Rejection changed prefix");
            }
            foreach(string key in ReentryCases.Keys.Concat(new[]{"spent","saved","saved-low","incomplete","reverse","hold"}))
            {
                var rows=Lines(Path.Combine(folder,$"{key}-{seat}.log")).Select(l=>l.Split(' '))
                    .Where(r=>r.Length>2 && int.TryParse(r[1],out _)).ToLookup(r=>(r[0],int.Parse(r[1])));
                int start=ReentryCases.GetValueOrDefault(key)?.Advance??515;
                var clock=SourceReleaseClock.Begin(window,1-2*seat,480);
                for(int t=480;t<540;t++)
                {
                    var input=t==480 && key.StartsWith("saved")?0:
                        t==480 || t==493?forward:t<493?back:t==494?InputBits.LightPunch:
                        t<start?0:RepeatEdge(key,start,t,forward,back);
                    clock=clock.Advance(t,input,out bool found);
                    if(code(input)!=int.Parse(rows[("STEP",t)].Single()[2]) ||
                       rows[("BUFFER",t)].Count(r=>r[2]==$"{56+seat}/{name}")!=(found?1:0))
                        throw new InvalidDataException($"Reentry drift {key} seat{seat} t{t}");
                    if(found)recognized++;
                    samples++;
                }
            }
        }
        if(samples!=1440 || recognized!=40 || refused!=10)throw new InvalidDataException("Incomplete reentry matrix.");
        Console.WriteLine($"Q235 command scans={samples} completions={recognized} rejected stock/prefix={refused}");
    }
}
