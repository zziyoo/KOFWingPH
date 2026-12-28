using System.Globalization;
using System.Text.Json;
using NewKOF.BattleCore.State;

// Observations are read only after the independent Step and replay have
// committed. A is always Zero, D always Krizalid, regardless of player slot.
internal sealed class ReverseNative
{
    private readonly int _seat;
    private readonly string[] _rows;
    private readonly Dictionary<(bool Peer,int Action),int[]> _tracks=new();
    private int _tick,_checks;
    private long _draws;

    internal ReverseNative(string path,int seat,byte[] knockout,byte[] victory)
    {
        _seat=seat;
        _rows=File.ReadLines(path).Where(s=>s.StartsWith("Q80 ",StringComparison.Ordinal)).ToArray();
        void Read(byte[] wire,bool peer,string key)
        {
            using var src=JsonDocument.Parse(wire);
            foreach(var action in src.RootElement.GetProperty(key).EnumerateArray())
            {
                var times=action.GetProperty("durations").Deserialize<int[]>()!;
                if(times.Length==0 || times[..^1].Any(t=>t<=0) || times[^1] is 0 or < -1)
                    throw new InvalidDataException("Unsupported impact or victory clock.");
                _tracks.Add((peer,action.GetProperty("action").GetInt32()),times);
            }
        }
        Read(knockout,false,"animations");
        Read(victory,true,"actions");
    }

    private int Element(bool peer,int animation,int age)
    {
        var times=_tracks[(peer,animation)];
        if(age<0) throw new InvalidDataException("Uncommitted AIR element.");
        int index=0;
        while(times[index]>0 && age>=times[index])
        {
            age-=times[index];
            index=(index+1)%times.Length;
        }
        return index+1;
    }

    private void Is<T>(string key,T actual,T expected)
    {
        if(!EqualityComparer<T>.Default.Equals(actual,expected))
            throw new InvalidDataException(FormattableString.Invariant(
                $"Reverse seat {_seat} tick {_tick} {key} native={actual} core={expected}"));
        _checks++;
    }

    internal void Compare(BattleState previous,BattleState state)
    {
        if(_tick>=_rows.Length) throw new InvalidDataException($"Native EOF at {_tick}");
        var row=_rows[_tick].Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var values=row.Skip(2).Select(w=>w.Split('=',2)).ToDictionary(p=>p[0],p=>p[1].Split('/'));
        static int Parse(string v)=>int.Parse(v,CultureInfo.InvariantCulture);
        int I(string key,int index=0)=>Parse(values[key][index]);
        bool B(string key,int index=0)=>bool.Parse(values[key][index]);
        float F(string key,int index)=>float.Parse(values[key][index],CultureInfo.InvariantCulture);
        static float Float(uint bits)=>BitConverter.UInt32BitsToSingle(bits);

        var a=state.Fighter(_seat).SourceActualNeutralHost!;
        var d=state.Fighter(1-_seat).SourceActualNeutralHost!;
        var match=a.OwnedRound!.Match!;
        var clock=match.Clock;
        var ko=match.OwnedKnockout;
        var rng=state.SourceRandom!.Value;
        Is("observed tick",Parse(row[1]),_tick);
        Is("source tick",I("match"),state.Frame);
        Is("committed frame",_tick+1,state.Frame);
        Is("seed",I("seed"),rng.Seed);
        Is("random advances",(long)I("calls"),rng.Draws-_draws);
        _draws=rng.Draws;
        Is("round",I("r"),clock.Number);
        Is("local tick",I("t"),_tick-clock.StartFrame);
        Is("phase",I("round"),clock.Phase);
        Is("intro",I("intro"),clock.Intro);
        Is("play",I("play"),clock.PlayTime);
        Is("slow",I("speed"),clock.SlowTime);
        Is("fade",I("fade"),clock.FadeTime);
        Is("win wait",I("wait"),clock.WinWait);
        Is("win pose",I("wait",1),clock.WinPose);
        Is("round not over",B("notover"),clock.RoundNotOver);
        Is("A wins",I("wins"),clock.Wins);
        Is("D wins",I("wins",1),clock.PeerWins);
        Is("winner",I("winner"),clock.Phase>=3 ? 1-_seat : -1);
        Is("finish",I("finish"),clock.Phase>=3 ? 1 : 0);
        Is("round over",B("over"),clock.Over);
        Is("match won",B("over",1),clock.PeerWins>=2);

        for(int i=0;i<2;i++)
        {
            bool peer=i!=0;
            int seat=peer ? 1-_seat : _seat;
            var actor=state.Fighter(seat);
            var host=actor.SourceActualNeutralHost!;
            var root=host.Root;
            var round=host.OwnedRound!;
            var prior=previous.Fighter(seat).SourceActualNeutralHost!;
            var fall=peer ? null : ko;
            string key=peer ? "D" : "A";
            int pre=previous.Round.IsFinished ? 5900 : prior.Root.State;
            if(!peer && pre==5900 && clock.Phase==2) pre=0;
            if(peer && clock.WinPose==0) pre=180;
            Is(key+" before action",I(peer?"pred":"pre"),pre);
            int input=(host.LastDirection*root.Facing) switch{-1=>4,1=>8,_=>0};
            if(host.Punch!.Held) input|=128;
            Is(key+" input",I("input",i),input);
            Is(key+" state",I(key),root.State);
            Is(key+" previous",I("prev",i),root.PreviousState);
            Is(key+" time",I(key,1),root.Time);
            Is(key+" AIR",I(key,2),root.Animation);
            Is(key+" control",B(key,3),round.Control);
            int posture=(fall?.Posture??"S") switch
            {
                "S"=>1,"A"=>4,"L"=>8,_=>throw new InvalidDataException("Unknown reverse posture.")
            };
            Is(key+" posture",I(key,4),posture);
            Is(key+" X",F(key,5),Float(root.PositionX));
            Is(key+" VX",F(key,6),Float(root.VelocityX));
            Is(key+" Y",F(key,7),Float(fall?.PositionY??0));
            Is(key+" VY",F(key,8),Float(fall?.VelocityY??0));
            Is(key+" facing",I(key,9),root.Facing);
            if(fall?.ActiveTicks>0 || root.State==184)
            {
                Is(key+" current element",I(key,10),Element(peer,root.Animation,root.AirTime));
                Is(key+" draw element",I(key,11),Element(peer,root.Animation,root.AirTime-1));
            }
            Is(key+" life",I("life",i),actor.Health);
            Is(key+" power",I("pow",i),actor.Power);
            Is(key+" pause",I("pause",i),actor.HitstopRemainingFrames);
            Is(key+" shake",I(peer?"shake":"ashake"),fall?.Shake??round.Reaction?.Shake??0);
            Is(key+" hit",I(peer?"hit":"ahit"),fall?.Hit??round.Reaction?.Hit??-1);
            string fx=peer?"fxD":"fxA";
            Is(key+" anonymous sparks",values[fx].Count(s=>s=="-1"),round.Match!.Sparks.Count);
        }

        if(ko!=null)
        {
            Is("fatal age",I("aghv",6),ko.ActiveTicks);
            Is("fall animation type",I("aghv",8),3);
            Is("pending lethal damage",I("aghv",9),ko.ActiveTicks==0?30:0);
        }
        Is("A sysvar(1)",I("jump",2),ko?.GroundSpeed??0);
        Is("A var(3)",I("jump"),a.Root.Variables[3]);
        Is("A var(4)",I("jump",1),a.Root.Variables[4]);
        int[] slots=[1,14,9,17];
        for(int i=0;i<slots.Length;i++) Is($"A var({slots[i]})",I("vars",i),a.Root.Variables[slots[i]]);
        var meter=a.Root.Owned!;
        Is("custom defence",F("defence",0),Float(meter.CustomDefense));
        Is("final defence",F("defence",1),Float(match.FinalDefense));
        Is("fall defence",F("defence",2),Float(match.FallDefense));
        Is("delayed defence",B("defence",3),meter.DefenseMulDelay);
        var helpers=values.Where(x=>x.Key.Length>1 && x.Key[0]=='h' && x.Key.Skip(1).All(char.IsAsciiDigit)).ToArray();
        Is("helper count",I("helpers"),meter.HelperId==0 ? 0 : 1);
        Is("helper records",helpers.Length,I("helpers"));
        if(meter.HelperId!=0)
            Is("display lifetime",string.Join("/",helpers.Single().Value),$"{meter.HelperId}/8000/{meter.HelperTime}/8500");
        string Named(string key)=>string.Join("/",values[key].Where(s=>s!="" && s!="-1"));
        var ids=meter.DisplayIds.AsEnumerable();
        if(match.KoExplod!=0) ids=ids.Append(match.KoExplod);
        Is("A Explods",Named("fxA"),string.Join("/",ids));
        Is("D Explods",Named("fxD"),"");
        _tick++;
    }

    internal void Done()
    {
        Is("consumed rows",_rows.Length,_tick);
        Is("two rounds",5794,_tick);
        Is("draws",10501L,_draws);
        Console.WriteLine($"Reverse seat {_seat} compared {_tick} frames, {_checks} checks, {_draws} draws");
    }
}
