using System.Collections;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Numerics;
using NewKOF.BattleCore.Combat;
namespace NewKOF.BattleCore.State;

/// <summary>Only for extended root snapshots. Hex bitmaps are exact in JSON and distinguish a declared zero from no cell.</summary>
public sealed record SourceRootPresence(string IntegerCells,string FloatCells);

internal sealed class SourceSparseRootBank : IReadOnlyDictionary<string,int>
{
    private const int Window=60;
    private readonly ulong _ints,_floats;
    internal SourceRootPresence Presence {get;}
    internal IReadOnlyDictionary<string,int> Storage {get;}
    internal static bool Cell(string key,out bool floating,out int index){
        floating=key.StartsWith("fvar(",StringComparison.Ordinal);int start=floating?5:4;
        index=-1;
        return (floating || key.StartsWith("var(",StringComparison.Ordinal)) && key.EndsWith(')') && key.Length>start+1 &&
            int.TryParse(key.AsSpan(start,key.Length-start-1),NumberStyles.None,CultureInfo.InvariantCulture,out index) &&
            index is >=0 and <Window && key==Name(floating,index);
    }
    private static readonly string[] IntKeys=Enumerable.Range(0,Window).Select(i=>FormattableString.Invariant($"var({i})")).ToArray();
    private static readonly string[] FloatKeys=Enumerable.Range(0,Window).Select(i=>FormattableString.Invariant($"fvar({i})")).ToArray();
    private static string Name(bool f,int i)=>(f?FloatKeys:IntKeys)[i];
    private static ulong Parse(string s){
        if(s is null || s.Length!=15 || !ulong.TryParse(s,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out var value) ||
            value.ToString("X15",CultureInfo.InvariantCulture)!=s)throw new ArgumentException("Invalid persistent root presence bitmap.");
        return value;
    }
    internal static bool High(string key)=>key.Length==8 && key[5] is '4' or '5' && key[6] is >='0' and <='9' && key[7]==')' && key.StartsWith("fvar(",StringComparison.Ordinal);
    internal SourceSparseRootBank(IReadOnlyDictionary<string,int> bank,SourceRootPresence? supplied){
        if(supplied is not null){_ints=Parse(supplied.IntegerCells);_floats=Parse(supplied.FloatCells);}
        if(bank.Count>120)throw new ArgumentException("Oversized persistent root storage.");
        var physical=new SortedDictionary<string,int>(StringComparer.Ordinal);
        foreach(var (key,value) in bank){
            bool canonical=Cell(key,out bool f,out int i);
            if(!SourceControllerProgram.IsSourceVariable(key) && !canonical || SourceControllerProgram.ExactVariable(key,value)!=value)
                throw new ArgumentException("Invalid persistent root cell.");
            if(canonical){
                ulong bit=1UL<<i;
                if(supplied is not null && ((f?_floats:_ints)&bit)==0)
                    throw new ArgumentException("Stored root value has no declared cell.");
                if(f)_floats|=bit;else _ints|=bit;
            }
            if(!canonical || value!=0)physical.Add(key,value);
        }
        if((_floats>>40)==0)throw new ArgumentException("Compact root storage requires at least one extended float cell.");
        int alias=physical.Keys.Count(k=>!Cell(k,out _,out _));
        Count=BitOperations.PopCount(_ints)+BitOperations.PopCount(_floats)+alias;
        if(Count>100+BitOperations.PopCount(_floats>>40))throw new ArgumentException("Invalid native root capacity.");
        Presence=new(_ints.ToString("X15",CultureInfo.InvariantCulture),_floats.ToString("X15",CultureInfo.InvariantCulture));
        Storage=new ReadOnlyDictionary<string,int>(physical);
    }
    public int Count {get;}
    private IEnumerable<string> Known(){
        for(int i=0;i<Window;i++){
            ulong bit=1UL<<i;
            if((_ints&bit)!=0)yield return Name(false,i);
            if((_floats&bit)!=0)yield return Name(true,i);
        }
        foreach(var k in Storage.Keys)if(!Cell(k,out _,out _))yield return k;
    }
    public IEnumerable<string> Keys=>Known().Order(StringComparer.Ordinal);
    public IEnumerable<int> Values=>Keys.Select(k=>this[k]);
    public bool TryGetValue(string key,out int value){
        if(Storage.TryGetValue(key,out value))return true;
        value=0;return Cell(key,out bool f,out int i) && (((f?_floats:_ints)>>i)&1)!=0;
    }
    public bool ContainsKey(string key)=>TryGetValue(key,out _);
    public int this[string key]=>TryGetValue(key,out int v)?v:throw new KeyNotFoundException(key);
    public IEnumerator<KeyValuePair<string,int>> GetEnumerator()=>Keys.Select(k=>new KeyValuePair<string,int>(k,this[k])).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
}
