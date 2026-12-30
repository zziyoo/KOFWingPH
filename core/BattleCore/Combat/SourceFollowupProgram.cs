using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

public readonly record struct SourceSequenceProgress(int Complete,int Age,ulong StepAges,int Buffer);
public readonly record struct SourceFollowupInputClock(int Facing,int Up,int Down,int Back,int Forward,int A,
    SourceSequenceProgress Root,SourceSequenceProgress Follow)
{
    public bool RootActive=>Root.Buffer>0;
}
/// <summary>Actor-owned free motion. If the host applies push, this X is not an authoritative final world pose.</summary>
public readonly record struct SourceFollowupSample(int Raw,int ContactId);

public sealed record SourceFollowupCursor(string Identity,SourceFollowupInputClock Input,int State,int Animation,int Time,int Element,int DrawElement,
    uint X,uint VX,int Pause,int Follow,bool Attacking,bool Contacted);

/// <summary>Bounded human-directed grounded chain. Collision notifications are discrete caller facts; no observed pose corrections.</summary>
public sealed class SourceFollowupProgram
{
    private sealed record Command(string[] Steps,int Window,int Buffer,int[] Order);
    private sealed record Motion(string Kind,int[][] Windows,uint Value);
    private sealed record Hit(int Id,int Pause,int[] Window);
    private sealed record State(int Number,int Animation,int[] Durations,bool ZeroVelocity,Motion[] Motion,int Idle,bool Reset,int[]? Latch,int[]? Gate,Hit Hit);
    private readonly Command _root,_follow;
    private readonly State[] _states;
    private readonly string _identity;
    private readonly int _mode;
    private SourceFollowupProgram(string identity,int mode,Command root,Command follow,State[] states)
    {_identity=identity;_mode=mode;_root=root;_follow=follow;_states=states;}
    static void Need(bool ok,string reason){if(!ok)throw new ArgumentException(reason);}
    static int I(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    static int[] Arr(JsonElement e,string k)=>e.GetProperty(k).Deserialize<int[]>()!;
    static uint B(float f)=>BitConverter.SingleToUInt32Bits(f);
    static bool In(int time,int[]? window)=>window!=null&&time>=window[0]&&time<window[1];
    static bool Pair(string a,string b)=>a!="a"&&(b=="a"||a.StartsWith('~')&&!b.StartsWith('~')&&a[1..]!=b);
    static Command ReadCommand(JsonElement j)
    {
        string[] keys=j.GetProperty("steps").Deserialize<string[]>()!;
        int window=I(j,"window"),buffer=I(j,"buffer");
        Need(keys.Length is >=2 and <=8&&window is >=1 and <=30&&buffer==1&&keys[^1]=="a"&&
            keys[..^1].All(k=>k is "B" or "F" or "D" or "DB" or "DF" or "~B" or "~F")&&
            !keys.Zip(keys.Skip(1)).Any(x=>x.First==x.Second),"Unsupported simple source sequence.");
        List<int> order=[];
        for(int i=keys.Length-1;i>=0;)
        {
            int start=i;
            while(start>0&&Pair(keys[start-1],keys[start]))start--;
            for(int j2=start;j2<=i;j2++)order.Add(j2);
            i=start-1;
        }
        return new(keys,window,buffer,order.ToArray());
    }
    public static SourceFollowupProgram Parse(byte[] wire,string expectedDigest)
    {
        string hash=Convert.ToHexString(SHA256.HashData(wire));
        Need(hash.Equals(expectedDigest,StringComparison.OrdinalIgnoreCase),"Wrong source chain identity.");
        using var doc=JsonDocument.Parse(wire);var d=doc.RootElement;
        Need(d.GetProperty("schema").GetString()=="source-followup-chain-v1","Unsupported source chain schema.");
        int[]? Window(JsonElement e,string k)=>e.GetProperty(k).ValueKind==JsonValueKind.Null?null:Arr(e,k);
        var states=d.GetProperty("states").EnumerateArray().Select(s=>
        {
            var h=s.GetProperty("hit");var dur=Arr(s,"durations");
            var m=s.GetProperty("motion").EnumerateArray().Select(x=>new Motion(x.GetProperty("kind").GetString()!,
                x.GetProperty("windows").Deserialize<int[][]>()!,B(x.GetProperty("value").GetSingle()))).ToArray();
            var st=new State(I(s,"state"),I(s,"animation"),dur,s.GetProperty("zeroVelocity").GetBoolean(),m,I(s,"idle"),
                s.GetProperty("reset").GetBoolean(),Window(s,"latch"),Window(s,"gate"),new(I(h,"id"),I(h,"pause"),Arr(h,"window")));
            Need(dur.Length>0&&dur.All(n=>n>0)&&dur.Sum()<=600&&st.Hit.Pause is >=1 and <=120&&m.All(x=>SourceFloat32.Finite(x.Value)&&x.Kind is "velset" or "velmul"),"Unsupported source motion product.");
            bool ValidWindow(int[]? w)=>w==null||w.Length==2&&w[0]>=0&&w[1]>w[0]&&w[1]<=dur.Sum();
            Need(ValidWindow(st.Hit.Window)&&ValidWindow(st.Latch)&&ValidWindow(st.Gate)&&m.All(x=>x.Windows.All(ValidWindow))&&st.Idle>=0&&st.Idle<dur.Sum(),"Unsupported source window.");
            return st;
        }).ToArray();
        Need(states.Length==3&&states.Select(x=>x.Number).Distinct().Count()==3&&states.Take(2).All(x=>x.Reset&&x.Latch!=null&&x.Gate!=null)&&
             !states[^1].Reset&&states[^1].Gate==null,"Incomplete source chain.");
        return new(hash,I(d,"mode"),ReadCommand(d.GetProperty("initial")),ReadCommand(d.GetProperty("follow")),states);
    }
    public SourceFollowupInputClock Empty(int facing)
    {
        Need(facing is -1 or 1,"Invalid fixed facing.");
        return new(facing,-2,-2,-2,-2,-2,default,default);
    }
    static int TickAge(int old,bool held)=>held?(old>0?Math.Min(old+1,64):1):(old>0?-1:Math.Max(old-1,-64));
    static bool Match(string key,SourceFollowupInputClock prior,SourceFollowupInputClock next)
    {
        if(key=="a")return next.A==1;
        bool release=key.StartsWith('~');string dir=release?key[1..]:key;
        int[] a=[next.Up,next.Down,next.Back,next.Forward];
        int[] p=[prior.Up,prior.Down,prior.Back,prior.Forward];
        int mask=dir switch{"B"=>4,"F"=>8,"D"=>2,"DB"=>6,"DF"=>10,_=>throw new ArgumentException("Unsupported source direction.")};
        int intended=64,conflict=-64;
        for(int i=0;i<4;i++)
        {
            if((mask&(1<<i))!=0)
            {
                if(release&&a[i]>=0&&p[i]<=0)return false;
                intended=Math.Min(intended,a[i]);
            }else conflict=Math.Max(conflict,a[i]);
        }
        int age=Math.Min(intended,-conflict);
        return (release?-age:age)==1;
    }
    static SourceSequenceProgress AdvanceCommand(Command cmd,SourceSequenceProgress p,SourceFollowupInputClock prior,SourceFollowupInputClock next)
    {
        int mask=p.Complete;ulong ages=p.StepAges;int age=p.Age,buffer=Math.Max(0,p.Buffer-1);
        int At(int i)=>(int)((ages>>(6*i))&63);
        void Set(int i,int n)=>ages=(ages&~(63UL<<(6*i)))|((ulong)n<<(6*i));
        for(int i=0;i<cmd.Steps.Length;i++)
            if((mask&(1<<i))!=0){int t=At(i)+1;if(t>cmd.Window){mask&=~(1<<i);Set(i,0);}else Set(i,t);}
        if(mask!=0)age++;else if(age>0){age=0;ages=0;}
        foreach(int i in cmd.Order)
        {
            if(i>0&&(mask&(1<<(i-1)))==0)continue;
            if(!Match(cmd.Steps[i],prior,next))continue;
            mask|=1<<i;Set(i,0);
            if(i>0){mask&=~(1<<(i-1));Set(i-1,0);}else age=0;
        }
        bool complete=(mask&(1<<(cmd.Steps.Length-1)))!=0;
        if(complete||age>=cmd.Window){mask=age=0;ages=0;}
        if(complete)buffer=Math.Max(buffer,cmd.Buffer);
        return new(mask,age,ages,buffer);
    }
    public SourceFollowupInputClock Scan(SourceFollowupInputClock p,int raw)
    {
        Need(p.Facing is -1 or 1&&(raw&~31)==0&&(raw&3)!=3&&(raw&12)!=12,"Unsupported physical input sample.");
        var n=p with{Up=TickAge(p.Up,(raw&1)!=0),Down=TickAge(p.Down,(raw&2)!=0),
            Back=TickAge(p.Back,(raw&(p.Facing==1?4:8))!=0),Forward=TickAge(p.Forward,(raw&(p.Facing==1?8:4))!=0),A=TickAge(p.A,(raw&16)!=0)};
        return n with{Root=AdvanceCommand(_root,p.Root,p,n),Follow=AdvanceCommand(_follow,p.Follow,p,n)};
    }
    int Element(State s,int t)
    {for(int i=0;i<s.Durations.Length;i++){if(t<s.Durations[i])return i+1;t-=s.Durations[i];}return 1;}
    public SourceFollowupCursor EnterFromPhysical(int facing,IReadOnlyList<int> prefix,uint entryX,bool authorizedControlledGround,int mode)
    {
        Need(prefix is { Count: >=1 and <=120 },"Unproved bounded physical input prefix.");
        var clock=Empty(facing);
        foreach(int raw in prefix)clock=Scan(clock,raw);
        Need(clock.RootActive&&authorizedControlledGround&&mode==_mode&&clock.Facing is -1 or 1&&SourceFloat32.Finite(entryX),"Rejected original root entry.");
        return new(_identity,clock,_states[0].Number,_states[0].Animation,0,1,1,entryX,0,0,0,true,false);
    }
    public SourceFollowupCursor AdvanceEntered(SourceFollowupCursor cursor,int contactId)
    {
        Need(cursor.State==_states[0].Number&&cursor.Time==0&&cursor.Input.RootActive,"Not an original root entry.");
        return Advance(cursor,contactId);
    }
    public SourceFollowupCursor Step(SourceFollowupCursor cursor,int raw,int contactId)
    {
        Need(cursor.Time>0,"Use entry boundary exactly once.");
        // This narrow host witnesses neutral hitpause inputs only; do not approximate pause-buffer semantics.
        Need(cursor.Pause==0||raw==0,"Unsupported nonneutral hitpause sample.");
        return Advance(cursor with{Input=Scan(cursor.Input,raw)},contactId);
    }
    public SourceFollowupCursor VerifyReplay(int facing,IReadOnlyList<int> prefix,uint entryX,bool authorizedControlledGround,int mode,
        IReadOnlyList<SourceFollowupSample> history,SourceFollowupCursor receipt)
    {
        Need(history is {Count:>=1 and <=600},"Unproved source chain replay history.");
        var replay=EnterFromPhysical(facing,prefix,entryX,authorizedControlledGround,mode);
        Need(history[0].Raw==prefix[^1],"Unlinked entry input.");
        replay=AdvanceEntered(replay,history[0].ContactId);
        for(int i=1;i<history.Count;i++)replay=Step(replay,history[i].Raw,history[i].ContactId);
        Need(replay==receipt,"Source chain receipt replay mismatch.");
        return replay;
    }
    private SourceFollowupCursor Advance(SourceFollowupCursor c,int contactId)
    {
        Need(c.Identity==_identity&&c.Time>=0&&c.Pause>=0&&c.Follow is 0 or 1&&SourceFloat32.Finite(c.X)&&SourceFloat32.Finite(c.VX),"Invalid source cursor.");
        int index=Array.FindIndex(_states,s=>s.Number==c.State);
        Need(index>=0&&c.Animation==_states[index].Animation,"Unknown source chain state or AIR.");
        var s=_states[index];
        if(c.Pause>0)
        {
            Need(contactId==0,"Repeated contact while paused.");
            return c with{Pause=c.Pause-1};
        }
        for(int hops=0;hops<3;hops++)
        {
            int t=c.Time;Need(t<s.Durations.Sum(),"Outside admitted action");
            if(t==0&&s.Reset)c=c with{Follow=0};
            foreach(var m in s.Motion)
                if(m.Windows.Any(w=>In(t,w)))c=c with{VX=m.Kind=="velset"?m.Value:SourceFloat32.Multiply(c.VX,m.Value)};
            if(t==s.Idle)c=c with{Attacking=false};
            if(In(t,s.Latch)&&c.Input.Follow.Buffer>0)c=c with{Follow=1};
            if(In(t,s.Gate)&&c.Follow==1)
            {
                Need(index+1<_states.Length,"Unproved source transition.");
                s=_states[++index];c=c with{State=s.Number,Animation=s.Animation,Time=0,Element=1,DrawElement=1,VX=s.ZeroVelocity?0:c.VX,
                    Attacking=true,Contacted=false};continue;
            }
            int pause=0;
            if(contactId!=0)
            {
                Need(!c.Contacted&&c.Attacking&&contactId==s.Hit.Id&&In(t,s.Hit.Window),"Unproved collision notification.");
                pause=s.Hit.Pause;
            }
            uint x=SourceFloat32.Add(c.X,c.Input.Facing==1?c.VX:SourceFloat32.Negate(c.VX));
            return c with{X=x,Time=t+1,DrawElement=Element(s,t),Element=Element(s,t+1),Pause=pause,Contacted=c.Contacted||contactId!=0};
        }
        throw new ArgumentException("Source transition budget exceeded.");
    }
}
