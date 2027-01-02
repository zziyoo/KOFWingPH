using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace NewKOF.BattleCore.Input;

// Explicit source logical levels after device mapping and SOCD. Source A/X
// are intentionally not equated with NewKOF's normalized attack buttons.
[Flags]
public enum SourceCommandKeys : ushort
{
    None=0,Up=1,Down=2,Left=4,Right=8,A=16,B=32,C=64,X=128,Y=256,Z=512,Start=1024,D=2048,W=4096,M=8192
}
public readonly record struct SourceCommandSample(SourceCommandKeys Held,int Facing,bool HitPauseBuffer=false,bool PauseEndBuffer=false,int ExtraTime=0);
public sealed record SourceCommandCell(int Time,int Buffer,ulong Completed,int[] StepTimers);
public sealed record SourceCommandBankCursor(string Identity,int Frame,int[] Ages,SourceCommandCell[] Cells);

/// <summary>Deterministic command recognition for DEF-selected legacy source CMD
/// banks. No action choice or state -1 controller execution is implied.</summary>
public sealed class SourceCommandBank
{
    private sealed record KeySpec(string Key,bool Held,bool Release,bool Lenient,int Charge);
    private sealed record MotionStep(KeySpec[] Keys,bool Greater);
    private sealed record Definition(string Name,int Time,int StepTime,int Buffer,bool Hitpause,bool PauseEnd,bool Shared,MotionStep[] Steps,int[] Order);
    private const string Engine="5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0";
    private const string InputSource="8a821ba893daf35e31c0cec032f83e7d63f29cda193baa74cf3d2decac6c7d37";
    private const string CommonSource="69ff9e05bdcca58a625d5438b11e7c51ba57a7bc57b62272337d554a4020d6f1";
    private const string CompilerSource="34d82a65dac5e51077781833ef0c76f3a6790216dfd71a7afcb9237dc2adf6fb";
    private static readonly string[] Basic=["U","D","B","F","L","R","N","a","b","c","x","y","z","s","d","w","m"];
    private static readonly string[] Dir=["U","D","B","F","L","R","UB","UF","DB","DF","UL","UR","DL","DR","N"];
    private static readonly string[] Relative=["U","D","B","F"], Absolute=["U","D","L","R"];
    private static readonly string[] RelTest=["U","D","B","F","UF","UB","DF","DB"], AbsTest=["U","D","L","R","UL","UR","DL","DR"];
    private static readonly string[] Buttons=["a","b","c","x","y","z","s","d","w","m"];
    private static readonly Dictionary<string,int> Indices=Basic.Select((s,i)=>(s,i)).ToDictionary(x=>x.s,x=>x.i,StringComparer.Ordinal);
    private static readonly JsonSerializerOptions Wire=new(){PropertyNameCaseInsensitive=true};
    private readonly Definition[] _definitions;
    private readonly string _identity;
    private readonly Dictionary<string,int[]> _names;
    public IReadOnlyList<string> Names=>_names.Keys.ToArray();
    public string Archive {get;}
    public string Identity=>_identity;
    public string CommandSource {get;}
    public int RowCount=>_definitions.Length;

    private static void Need(bool value,string reason){if(!value)throw new ArgumentException(reason);}
    private static bool IsDir(string key)=>Dir.Contains(key);
    private static bool ValidKey(string k)=>IsDir(k)||Buttons.Contains(k);
    private static bool Hex(string? s)=>s is {Length:64}&&s.All(Uri.IsHexDigit);
    private SourceCommandBank(JsonElement d,string identity)
    {
        _identity=identity;
        Need(d.GetProperty("schema").GetString()=="source-command-bank-v1"&&d.GetProperty("engine").GetString()==Engine&&
            d.GetProperty("inputSource").GetString()==InputSource&&d.GetProperty("compilerSource").GetString()==CompilerSource&&
            d.GetProperty("legacy").GetBoolean(),"Unproved command bank schema/engine.");
        var common=d.GetProperty("commonSource");
        Need(common.ValueKind==JsonValueKind.Null||common.GetString()==CommonSource,"Unproved configured common command source.");
        Archive=d.GetProperty("archive").GetString()!;
        CommandSource=d.GetProperty("commandSource").GetString()!;
        Need(Hex(Archive)&&Hex(CommandSource),"Invalid source identity.");
        _definitions=d.GetProperty("commands").Deserialize<Definition[]>(Wire)!;
        Need(_definitions is {Length:>0 and <=4096},"Invalid command bank inventory.");
        foreach(var r in _definitions)
        {
            Need(r.Name is {Length:>0 and <=1024}&&r.Time is >=0 and <=3600&&r.StepTime is >=0 and <=3600&&r.Buffer is >0 and <=3600&&
                r.Steps is {Length:<=64}&&r.Order.Order().SequenceEqual(Enumerable.Range(0,r.Steps.Length)),"Invalid command definition.");
            foreach(var s in r.Steps)
                Need(s.Keys is {Length:>0 and <=10}&&s.Keys.All(k=>ValidKey(k.Key)&&k.Charge is >=0 and <=3600&&(!k.Lenient||IsDir(k.Key))),"Invalid command step.");
        }
        _names=_definitions.Select((r,i)=>(r.Name,i)).GroupBy(x=>x.Name,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.Select(x=>x.i).ToArray(),StringComparer.Ordinal);
    }
    public static SourceCommandBank Parse(byte[] wire,string digest)
    {
        Need(Hex(digest)&&wire.Length is >0 and <=16*1024*1024&&Convert.ToHexString(SHA256.HashData(wire)).Equals(digest,StringComparison.OrdinalIgnoreCase),"Source command bank digest mismatch.");
        try{using var doc=JsonDocument.Parse(wire);return new(doc.RootElement,digest.ToUpperInvariant());}
        catch(Exception e)when(e is JsonException or KeyNotFoundException or InvalidOperationException or NullReferenceException)
        {throw new ArgumentException("Invalid command bank.",e);}
    }
    public SourceCommandBankCursor Begin()=>new(_identity,0,new int[Basic.Length],_definitions.Select(r=>new SourceCommandCell(0,0,0,new int[r.Steps.Length])).ToArray());
    private void Validate(SourceCommandBankCursor c)
    {
        ArgumentNullException.ThrowIfNull(c);
        Need(c.Identity==_identity&&c.Frame is >=0 and <100_000_000&&c.Ages?.Length==Basic.Length&&c.Cells?.Length==_definitions.Length,"Invalid command bank cursor.");
        foreach(int age in c.Ages!)Need(age>=-c.Frame&&age<=c.Frame&&(c.Frame==0?age==0:age!=0),"Invalid command bank cursor.");
        for(int i=0;i<_definitions.Length;i++)
        {
            var cell=c.Cells![i];var def=_definitions[i];
            Need(cell!=null&&cell.Time>=0&&cell.Time<=def.Time&&cell.Buffer>=0&&cell.Buffer<=def.Buffer+600&&cell.StepTimers?.Length==def.Steps.Length&&
                (def.Steps.Length==64||(cell.Completed>>def.Steps.Length)==0)&&
                (c.Frame!=0||cell.Time==0&&cell.Buffer==0&&cell.Completed==0),"Invalid command cell.");
            var timers=cell!.StepTimers!;
            for(int j=0;j<timers.Length;j++)
            {
                int timer=timers[j];Need(timer>=0&&timer<=def.Time&&((cell.Completed>>j&1)!=0||timer==0),"Invalid command cell.");
            }
        }
    }
    public bool Active(SourceCommandBankCursor cursor,string name)
    {
        Validate(cursor);if(!_names.TryGetValue(name,out var rows))return false;foreach(int i in rows)if(cursor.Cells[i].Buffer>0)return true;return false;
    }
    public string[] ActiveNames(SourceCommandBankCursor cursor)
    {
        Validate(cursor);List<string>? active=null;
        foreach(var pair in _names)foreach(int i in pair.Value)if(cursor.Cells[i].Buffer>0){(active??=new()).Add(pair.Key);break;}
        return active?.ToArray()??Array.Empty<string>();
    }
    public SourceCommandBankCursor Step(SourceCommandBankCursor cursor,SourceCommandSample sample)
    {
        Validate(cursor);
        Need(sample.Facing is -1 or 1&&((int)sample.Held&~0x3fff)==0&&sample.ExtraTime is >=0 and <=600,"Invalid source physical sample.");
        bool H(SourceCommandKeys k)=>sample.Held.HasFlag(k);
        bool u=H(SourceCommandKeys.Up),d=H(SourceCommandKeys.Down),l=H(SourceCommandKeys.Left),r=H(SourceCommandKeys.Right);
        bool b=sample.Facing==1?l:r,f=sample.Facing==1?r:l;
        bool[] held=[u,d,b,f,l,r,!(u||d||l||r),H(SourceCommandKeys.A),H(SourceCommandKeys.B),H(SourceCommandKeys.C),H(SourceCommandKeys.X),
            H(SourceCommandKeys.Y),H(SourceCommandKeys.Z),H(SourceCommandKeys.Start),H(SourceCommandKeys.D),H(SourceCommandKeys.W),H(SourceCommandKeys.M)];
        var prev=cursor.Ages;var ages=prev.Select((v,i)=>held[i]!=(v>0)?held[i]?1:-1:held[i]?v+1:v-1).ToArray();
        var cells=new SourceCommandCell[_definitions.Length];var completed=new HashSet<string>(StringComparer.Ordinal);
        for(int i=0;i<cells.Length;i++)
        {
            var def=_definitions[i];var old=cursor.Cells[i];int time=old.Time,buf=old.Buffer,extra=sample.ExtraTime;
            if(!def.Hitpause||!def.PauseEnd)extra=0;
            if(buf>0&&!(def.Hitpause&&sample.HitPauseBuffer)&&!(def.PauseEnd&&sample.PauseEndBuffer))buf--;
            if(def.Steps.Length==0){cells[i]=new(0,buf,0,Array.Empty<int>());continue;}
            ulong mask=old.Completed;var timers=old.StepTimers.ToArray();
            bool Is(int j)=>(mask&(1UL<<j))!=0;
            void Clear(int j){mask&=~(1UL<<j);timers[j]=0;}
            bool any=false;
            for(int j=0;j<timers.Length;j++)if(Is(j))
            {timers[j]++;if(def.StepTime>0&&timers[j]>def.StepTime)Clear(j);else any=true;}
            if(any)time++;else if(time>0){mask=0;Array.Clear(timers);time=0;}
            foreach(int j in def.Order)
            {
                if(j>0&&!Is(j-1))continue;
                var step=def.Steps[j];
                bool match=step.Keys.All(k=>{
                    int v=KeyState(k,ages,prev);
                    return (k.Held?v>0:v==1)&&(k.Charge<=1||Charge(k,ages,prev)>=k.Charge);
                });
                if(step.Greater&&j>0&&Is(j-1)&&!Is(j)&&GreaterFails(step,ages,prev)){match=false;Clear(j-1);}
                if(!match)continue;
                mask|=1UL<<j;timers[j]=0;
                if(j>0)Clear(j-1);else time=0;
            }
            bool final=Is(def.Steps.Length-1);
            if(final||time>=def.Time){mask=0;Array.Clear(timers);time=0;}
            if(final){buf=Math.Max(buf,def.Buffer+extra);completed.Add(def.Name);}
            cells[i]=new(time,buf,mask,timers);
        }
        // Native aliases share progress invalidation, not their buffer duration.
        foreach(string name in completed)foreach(int i in _names[name])
            if(_definitions[i].Shared)cells[i]=cells[i] with{Time=0,Completed=0,StepTimers=new int[_definitions[i].Steps.Length]};
        return new(_identity,cursor.Frame+1,ages,cells);
    }

    private static string[] Components(string key)=>key.Select(ch=>ch.ToString()).ToArray();
    private static string[] Family(string key)=>key.Contains('L')||key.Contains('R')?Absolute:Relative;
    private static int KeyState(KeySpec k,int[] a,int[] p)
    {
        int A(string key)=>a[Indices[key]];
        int P(string key)=>p[Indices[key]];
        string key=k.Key;
        if(!IsDir(key))return k.Release?(A(key)<0||P(key)>0?-A(key):0):A(key);
        if(key=="N")return k.Lenient?Relative.Concat(Buttons.Take(9)).Min(x=>Math.Abs(A(x))):k.Release?-A(key):A(key);
        var parts=Components(key);var family=Family(key);var conflicts=family.Except(parts).ToArray();
        int intended=parts.Min(A);
        if(!k.Release)
            return k.Lenient?(parts.All(x=>A(x)>0)?family.Min(x=>Math.Abs(A(x))):0):
                Math.Min(-conflicts.Max(A),intended);
        if(!parts.All(x=>A(x)<0||P(x)>0))return 0;
        if(!k.Lenient)return -Math.Min(-conflicts.Max(A),intended);
        return parts.Any(x=>A(x)<0)?-intended:(key=="DR"?parts:conflicts).Min(x=>Math.Abs(A(x)));
    }
    private static int Charge(KeySpec k,int[] a,int[] p)
    {
        int A(string key)=>a[Indices[key]];
        int P(string key)=>p[Indices[key]];
        if(!IsDir(k.Key))return k.Release?P(k.Key):A(k.Key);
        if(k.Key=="N")return k.Lenient?0:k.Release?P(k.Key):A(k.Key);
        var parts=Components(k.Key);var conflicts=Family(k.Key).Except(parts);
        int values=parts.Min(k.Release?P:A);
        if(k.Lenient)return values;
        int conflict=unchecked(-conflicts.Max(x=>k.Release&&A(x)==1?int.MinValue:A(x)));
        return Math.Max(0,Math.Min(conflict,values));
    }
    private static bool GreaterFails(MotionStep step,int[] a,int[] p)
    {
        var dirs=step.Keys.Any(k=>IsDir(k.Key)&&(k.Key.Contains('L')||k.Key.Contains('R')))?AbsTest:RelTest;
        foreach(string key in dirs.Concat(Buttons))
        {
            if(KeyState(new(key,false,false,false,0),a,p)==1)
            {if(!step.Keys.Any(k=>k.Key==key&&!k.Release))return true;continue;}
            if(KeyState(new(key,false,true,false,0),a,p)==1&&!step.Keys.Any(k=>k.Key==key&&k.Release))return true;
        }
        return false;
    }
    // Stable native-comparison receipt over all command rows in original
    // declaration order, including inactive commands and prefix clocks.
    public string Digest(SourceCommandBankCursor cursor)
    {
        Validate(cursor);var s=new StringBuilder();
        s.AppendJoin(',',cursor.Ages.Select(n=>n.ToString(CultureInfo.InvariantCulture))).Append('\n');
        foreach(var c in cursor.Cells)s.Append(c.Time.ToString(CultureInfo.InvariantCulture)).Append('/').Append(c.Buffer.ToString(CultureInfo.InvariantCulture)).Append('/')
            .Append(c.Completed.ToString(CultureInfo.InvariantCulture)).Append('/').AppendJoin(',',c.StepTimers.Select(n=>n.ToString(CultureInfo.InvariantCulture))).Append('\n');
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s.ToString()))).ToLowerInvariant();
    }
}
