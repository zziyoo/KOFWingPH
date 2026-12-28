using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceOpeningPhysicalSample(InputBits Held,int Facing);
public sealed record SourceOpeningCommandCursor(int Time,int Buffer,bool[] Completed,int[] Timers);
public sealed record SourceOpeningPhysicalState(string Program,int Seat,int Samples,int[] Ages,SourceOpeningCommandCursor[] Cursors);

/// <summary>Normal, unpaused human samples of the actual declared source CMD
/// bank, including ordered direction/release/charge and repeated-key steps.
/// Physical levels and facing are caller-owned; AI/pause/device policy is
/// outside this domain.</summary>
public sealed class SourceOpeningPhysicalCommandClock
{
    private const string Reviewed="92c476d9a2ce2cad9a613607a2a0c35946fd0494b650b44eb2adfbf00a522309";
    public string Fingerprint=>Reviewed;
    public string CommandFingerprint {get;}
    public string OpeningFingerprint {get;}
    public IReadOnlyList<string> Names=>Array.AsReadOnly(_names);
    private enum Key { U,D,B,F,L,R,UB,UF,DB,DF,UL,UR,DL,DR,N,a,b,c,x,y,z,s,d,w,m }
    private sealed record Part(Key Key,bool Hold,bool Release,bool Dollar,int Charge);
    private sealed record Step(Part[] Parts,bool Greater);
    private sealed record Definition(string Name,int Time,Step[] Steps,int[] Order);
    private readonly Definition[] _defs;
    private readonly string[] _names;
    private readonly Dictionary<string,int[]> _variants;
    private SourceOpeningPhysicalCommandClock(string cmd,string opening,Definition[] defs)
    {
        CommandFingerprint=cmd;OpeningFingerprint=opening;_defs=defs;
        _variants=defs.Select((d,i)=>(d.Name,i)).GroupBy(x=>x.Name,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.Select(x=>x.i).ToArray(),StringComparer.Ordinal);
        _names=_variants.Keys.Order(StringComparer.Ordinal).ToArray();
    }
    private static void Require([DoesNotReturnIf(false)]bool ok,string why)=>SourceOrderedActorQueue.Require(ok,why);
    private static bool Dir(Part p)=>p.Key<=Key.N;
    private static bool Button(Part p)=>p.Key>=Key.a;
    private static bool SameDir(Step a,Step b)=>a.Parts.Length==1&&b.Parts.Length==1&&Dir(a.Parts[0])&&Dir(b.Parts[0])&&a.Parts[0]==b.Parts[0]&&a.Greater==b.Greater;
    private static bool DirToButton(Step a,Step b)=>!b.Parts.Any(p=>p.Hold)&&!a.Parts.Any(Button)
        &&!a.Parts.Any(p=>b.Parts.Any(q=>p.Key==q.Key))
        &&(b.Parts.Any(p=>Button(p)&&!p.Release)||a.Parts.Any(p=>Dir(p)&&p.Release)&&b.Parts.Any(p=>!(Dir(p)&&p.Release)));
    private static Definition Compile(string name,string raw,int time)
    {
        Require(time is >=1 and <=120,"Unproved source command time.");
        var steps=new List<Step>();
        foreach(string s in raw.Split(',')){
            var parts=new List<Part>();
            foreach(string input in s.Split('+')){
                var m=Regex.Match(input.Trim(),@"^(?<p>[~/]?)(?<t>[0-9]*)(?<d>\$?)(?<k>UB|UF|DB|DF|U|D|B|F|a|b|c|x|y|z|s)$",RegexOptions.CultureInvariant);
                Require(m.Success,"Unsupported reviewed command feature.");
                string prefix=m.Groups["p"].Value;int charge=m.Groups["t"].Value.Length==0?0:int.Parse(m.Groups["t"].Value);
                var key=Enum.Parse<Key>(m.Groups["k"].Value);
                bool dollar=m.Groups["d"].Value=="$"&&key<Key.a;
                Require(charge==0||prefix=="~"&&dollar&&key==Key.D&&charge==30,"Unproved charge syntax.");
                parts.Add(new(key,prefix=="/",prefix=="~",dollar,charge));
            }
            Require(parts.Count>0&&parts.Select(p=>p.Key).Distinct().Count()==parts.Count,"Duplicate command keys.");
            // Mugen compatibility propagates slash to every key in a step.
            if(parts.Any(p=>p.Hold))parts=parts.Select(p=>p with {Hold=true}).ToList();
            steps.Add(new(parts.ToArray(),false));
        }
        var expanded=new List<Step>{steps[0]};
        for(int i=1;i<steps.Count;i++){
            var p=steps[i-1];var n=steps[i];
            if(SameDir(p,n)){
                expanded.Add(new([n.Parts[0] with {Release=!n.Parts[0].Release,Hold=false,Charge=0}],true));
                expanded.Add(n with {Greater=true});
            }else expanded.Add(n);
        }
        var order=new List<int>();
        for(int i=expanded.Count-1;i>=0;){
            if(i>0&&DirToButton(expanded[i-1],expanded[i])){
                int start=i-1;while(start>0&&DirToButton(expanded[start-1],expanded[start]))start--;
                for(int j=start;j<=i;j++)order.Add(j);i=start-1;
            }else order.Add(i--);
        }
        return new(name,time,expanded.ToArray(),order.ToArray());
    }
    private static string S(JsonElement e,string key)=>e.GetProperty(key).GetString()!;
    private static Dictionary<string,string> Fields(JsonElement e)=>e.EnumerateArray().ToDictionary(x=>x[0].GetString()!,x=>x[1].GetString()!,StringComparer.Ordinal);
    public static SourceOpeningPhysicalCommandClock Parse(byte[] product,string pin,SourceOrderedDetectorProgram detector,SourceOrderedOpeningBodyProgram opening)
    {
        Require(pin==Reviewed&&Convert.ToHexString(SHA256.HashData(product)).ToLowerInvariant()==pin,"Unreviewed complete opening CMD product.");
        using var doc=JsonDocument.Parse(product);var d=doc.RootElement;
        Require(d.GetProperty("format").GetInt32()==1&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean()
            &&S(d,"command")==detector.CommandFingerprint&&S(d,"opening")==opening.Fingerprint
            &&S(d,"inputNative")=="8a821ba893daf35e31c0cec032f83e7d63f29cda193baa74cf3d2decac6c7d37","Foreign opening CMD authority.");
        var defaults=Fields(d.GetProperty("defaults"));var remap=Fields(d.GetProperty("remap"));
        Require(defaults.Count==2&&defaults["command.time"]=="15"&&defaults["command.buffer.time"]=="1"&&remap.Count==7&&remap.All(x=>x.Key==x.Value),"Unproved CMD defaults.");
        var defs=d.GetProperty("definitions").EnumerateArray().Select(x=>{
            string name=S(x,"name");var e=Fields(x.GetProperty("entries"));
            Require(e.Count==3&&e["name"]=="\""+name+"\"","Foreign declaration.");
            return Compile(name,e["command"],int.Parse(e["time"]));
        }).ToArray();
        Require(defs.Length==88,"Source declaration count drift.");
        return new(detector.CommandFingerprint,opening.Fingerprint,defs);
    }
    public SourceOpeningPhysicalState Empty(int seat)
    {
        Require(seat is 0 or 1,"Foreign input owner.");
        return new(Fingerprint,seat,0,new int[17],_defs.Select(d=>new SourceOpeningCommandCursor(0,0,new bool[d.Steps.Length],new int[d.Steps.Length])).ToArray());
    }
    public void Validate(SourceOpeningPhysicalState s)
    {
        ArgumentNullException.ThrowIfNull(s);
        Require(s.Program==Fingerprint&&s.Seat is 0 or 1&&s.Samples>=0&&s.Ages is {Length:17}&&
            s.Ages.All(a=>s.Samples==0?a==0:a!=0&&Math.Abs((long)a)<=s.Samples)&&s.Cursors is not null&&s.Cursors.Length==_defs.Length,"Foreign physical input checkpoint.");
        for(int i=0;i<_defs.Length;i++){
            var c=s.Cursors[i];var d=_defs[i];
            Require(c is not null&&c.Time>=0&&c.Time<d.Time&&c.Buffer is 0 or 1&&c.Completed is not null&&c.Completed.Length==d.Steps.Length&&c.Timers is not null&&c.Timers.Length==d.Steps.Length&&
                c.Timers.Select((t,n)=>t>=0&&t<=d.Time&&(c.Completed[n]||t==0)).All(x=>x),"Invalid command cursor.");
            if(s.Samples==0)Require(c!.Time==0&&c.Buffer==0&&c.Completed.All(x=>!x)&&c.Timers.All(x=>x==0),"Unproved initial command state.");
        }
    }
    private static int[] NextLevels(int[] prev,SourceOpeningPhysicalSample sample)
    {
        const InputBits mask=InputBits.Up|InputBits.Down|InputBits.Left|InputBits.Right|InputBits.LightKick|InputBits.HeavyKick|InputBits.SourceC|InputBits.LightPunch|InputBits.HeavyPunch|InputBits.SourceZ|InputBits.Start;
        Require(sample.Facing is 1 or -1&&(sample.Held&~mask)==0,"Unproved physical input level.");
        bool H(InputBits b)=>(sample.Held&b)!=0;
        bool u=H(InputBits.Up),d=H(InputBits.Down),l=H(InputBits.Left),r=H(InputBits.Right),b=sample.Facing==1?l:r,f=sample.Facing==1?r:l;
        bool[] held=[u,d,b,f,l,r,!(u||d||l||r),H(InputBits.LightKick),H(InputBits.HeavyKick),H(InputBits.SourceC),H(InputBits.LightPunch),H(InputBits.HeavyPunch),H(InputBits.SourceZ),H(InputBits.Start),false,false,false];
        return prev.Select((n,i)=>held[i]!=(n>0)?held[i]?1:-1:checked(n+(held[i]?1:-1))).ToArray();
    }
    // Key matrix mirrors the reviewed native relative/absolute signed ages.
    private static int[] Components(Key k)=>k switch{
        Key.U=>[0],Key.D=>[1],Key.B=>[2],Key.F=>[3],Key.L=>[4],Key.R=>[5],
        Key.UB=>[0,2],Key.UF=>[0,3],Key.DB=>[1,2],Key.DF=>[1,3],
        Key.UL=>[0,4],Key.UR=>[0,5],Key.DL=>[1,4],Key.DR=>[1,5],Key.N=>[6],
        _=>[(int)k-(int)Key.a+7]};
    private static int State(Part p,int[] now,int[] prev)
    {
        var v=Components(p.Key);
        if(Button(p)||p.Key==Key.N){
            int i=v[0];return p.Release?(now[i]<0||prev[i]>0?-now[i]:0):now[i];
        }
        int[] group=(p.Key is Key.L or Key.R or Key.UL or Key.UR or Key.DL or Key.DR)?[0,1,4,5]:[0,1,2,3];
        int[] other=group.Where(i=>!v.Contains(i)).ToArray();
        if(!p.Release){
            if(p.Dollar)return v.All(i=>now[i]>0)?group.Min(i=>Math.Abs(now[i])):0;
            return Math.Min(v.Min(i=>now[i]),-other.Max(i=>now[i]));
        }
        if(!v.All(i=>now[i]<0||prev[i]>0))return 0;
        if(p.Dollar)return v.Any(i=>now[i]<0)?-v.Min(i=>now[i]):other.Min(i=>Math.Abs(now[i]));
        return -Math.Min(v.Min(i=>now[i]),-other.Max(i=>now[i]));
    }
    private static bool GreaterFail(Step step,int[] now,int[] prev)
    {
        Key[] keys=[Key.U,Key.D,Key.B,Key.F,Key.UF,Key.UB,Key.DF,Key.DB,Key.a,Key.b,Key.c,Key.x,Key.y,Key.z,Key.s,Key.d,Key.w,Key.m];
        foreach(var k in keys){
            bool press=State(new(k,false,false,false,0),now,prev)==1;
            if(press){if(!step.Parts.Any(p=>p.Key==k&&!p.Release))return true;}
            else if(State(new(k,false,true,false,0),now,prev)==1&&!step.Parts.Any(p=>p.Key==k&&p.Release))return true;
        }
        return false;
    }
    private static SourceOpeningCommandCursor Clear(SourceOpeningCommandCursor c)=>new(0,c.Buffer,new bool[c.Completed.Length],new int[c.Timers.Length]);
    private static (SourceOpeningCommandCursor Cursor,bool Completed) Advance(Definition d,SourceOpeningCommandCursor old,int[] now,int[] prev)
    {
        int buffer=Math.Max(0,old.Buffer-1),time=old.Time;
        bool[] done=(bool[])old.Completed.Clone();int[] timers=(int[])old.Timers.Clone();
        bool any=false;
        for(int i=0;i<done.Length;i++)if(done[i]){
            timers[i]++;
            if(timers[i]>d.Time){done[i]=false;timers[i]=0;}else any=true;
        }
        if(any)time++;else if(time>0){time=0;Array.Clear(done);Array.Clear(timers);}
        foreach(int i in d.Order){
            if(i>0&&!done[i-1])continue;
            var step=d.Steps[i];
            bool match=step.Parts.All(p=>{
                int state=State(p,now,prev);
                return (p.Hold?state>0:state==1)&&(p.Charge<=1||prev[1]>=p.Charge);
            });
            if(step.Greater&&i>0&&done[i-1]&&!done[i]&&GreaterFail(step,now,prev)){match=false;done[i-1]=false;timers[i-1]=0;}
            if(match){done[i]=true;timers[i]=0;if(i>0){done[i-1]=false;timers[i-1]=0;}else time=0;}
        }
        bool complete=done[^1];var next=new SourceOpeningCommandCursor(time,buffer,done,timers);
        if(complete||time>=d.Time)next=Clear(next);
        if(complete)next=next with {Buffer=1};
        return (next,complete);
    }
    public SourceOpeningPhysicalState Sample(SourceOpeningPhysicalState state,SourceOpeningPhysicalSample sample)
    {
        Validate(state);int[] now=NextLevels(state.Ages,sample);
        var cursors=new SourceOpeningCommandCursor[_defs.Length];var completed=new HashSet<string>(StringComparer.Ordinal);
        for(int i=0;i<_defs.Length;i++){
            var r=Advance(_defs[i],state.Cursors[i],now,state.Ages);cursors[i]=r.Cursor;
            if(r.Completed)completed.Add(_defs[i].Name);
        }
        // Native CommandList.Step clears matching duplicate names after
        // completing all variants, while preserving each buffer time.
        foreach(string name in completed)foreach(int i in _variants[name])cursors[i]=Clear(cursors[i]);
        var result=new SourceOpeningPhysicalState(Fingerprint,state.Seat,checked(state.Samples+1),now,cursors);
        Validate(result);return result;
    }
    public IReadOnlyList<string> Active(SourceOpeningPhysicalState state)
    {
        Validate(state);return _names.Where(name=>_variants[name].Any(i=>state.Cursors[i].Buffer>0)).ToArray();
    }
}
