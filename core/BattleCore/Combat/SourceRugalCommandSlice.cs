using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

/// <summary>Observed root facts and already-recognized commands supplied by
/// the caller. Root hitpause is separate from the child action clock.</summary>
public sealed record SourceCommandSliceInput(int Phase,bool RootHitPause,bool Control,string Posture,int Palette,int Var58,int Var59,IReadOnlyList<string> Commands,bool ConsumeParent=false);
public sealed record SourceCommandSliceChild(int InstanceId,int Time,int? Var1,int? Var2);
public sealed record SourceCommandSliceFrame(string Product,int Frame,int Seat,int RootId,int EnemyId,string EnemyName,string EnemyAuthor,int? Var27,int? Parent12,SourceHelperIdentityPool Pool,IReadOnlyList<SourceCommandSliceChild> Children)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public SourceRugalAiSwitch? AiSwitch{get;init;}
}
public sealed record SourceCommandParentWrite(int InstanceId,int Ordinal,int Value);
public sealed record SourceCommandSliceStep(SourceCommandSliceFrame After,int BankWrites,int Births,int Retired,int? ParentBeforeChildren,IReadOnlyList<SourceCommandParentWrite> ParentWrites);

/// <summary>Executes the exact selected source bank writers, human creator and
/// 12000 child body. Does not execute the remaining negative state table, raw
/// command recognition, root collision or native interleaved match schedule.</summary>
public sealed class SourceRugalCommandSlice
{
    private const string Digest="c44cf92c9eacd0ec35d044fe05da045f587ccf63a131cdfbb9dd18a544bc33f8";
    private readonly SourceDynamicHelperIds _identities;
    private readonly JsonElement[] _init,_body;
    private readonly JsonElement _creator;
    private readonly HashSet<string> _commands;
    private readonly HashSet<int> _bank,_parent;
    private readonly string _ownName,_ownAuthor;
    private readonly int _soloFirst,_soloSecond;
    private SourceRugalCommandSlice(JsonElement d,SourceDynamicHelperIds ids)
    {
        if(d.GetProperty("format").GetInt32()!=1||d.GetProperty("wholeGlobalProven").GetBoolean()||d.GetProperty("finalLinked").GetBoolean())
            throw new ArgumentException("Unproved selected source product.");
        _identities=ids;
        _init=d.GetProperty("initializer").EnumerateArray().Select(x=>x.Clone()).ToArray();
        _body=d.GetProperty("body").EnumerateArray().Select(x=>x.Clone()).ToArray();
        _creator=d.GetProperty("creator").Clone();
        _commands=d.GetProperty("commands").EnumerateArray().Select(x=>x.GetString()!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _bank=_init.Select(x=>int.Parse(x.GetProperty("effect").GetProperty("value").GetProperty("value").GetString()!,CultureInfo.InvariantCulture)).ToHashSet();
        _bank.Add(0);
        _ownName=d.GetProperty("ownerName").GetString()!;_ownAuthor=d.GetProperty("ownerAuthor").GetString()!;
        // Independent admission check for the selected one-enemy, no-partner
        // domain; the actual write is still ordered AST evaluation below.
        _soloFirst=int.Parse(_init[0].GetProperty("effect").GetProperty("value").GetProperty("value").GetString()!,CultureInfo.InvariantCulture);
        _soloSecond=int.Parse(_init[1].GetProperty("effect").GetProperty("value").GetProperty("value").GetString()!,CultureInfo.InvariantCulture);
        _parent=_body.Where(x=>x.GetProperty("kind").GetString()=="parentvarset").Select(x=>
            int.Parse(x.GetProperty("effect").GetProperty("value").GetProperty("value").GetString()!,CultureInfo.InvariantCulture)).ToHashSet();
        _parent.Add(0);
        if(_init.Length!=4||_body.Length!=27||_commands.Count!=22||!_creator.GetProperty("ignoreHitPause").GetBoolean())
            throw new ArgumentException("Unproved selected source scope.");
    }
    public static SourceRugalCommandSlice Parse(byte[] source,byte[] identities)
    {
        if(Convert.ToHexString(SHA256.HashData(source)).ToLowerInvariant()!=Digest)throw new ArgumentException("Unproved exact command slice.");
        using var d=JsonDocument.Parse(source);
        if(d.RootElement.GetProperty("identitySha256").GetString()!=Convert.ToHexString(SHA256.HashData(identities)).ToLowerInvariant())
            throw new ArgumentException("Unproved paired identity source.");
        return new(d.RootElement,SourceDynamicHelperIds.Parse(identities));
    }
    public SourceCommandSliceFrame Start(int seat,int root,int enemy,string name,string author)
    {
        if(seat is not(0 or 1))throw new ArgumentException("Invalid owner seat.");
        var f=new SourceCommandSliceFrame(Digest,0,seat,root,enemy,name,author,null,null,
            _identities.Start(seat==0?root:enemy,seat==0?enemy:root),Array.AsReadOnly(Array.Empty<SourceCommandSliceChild>()));
        Validate(f);return f;
    }
    private void Validate(SourceCommandSliceFrame f,bool specialOpening=false)
    {
        if(f.Product!=Digest||f.Frame<0||f.Frame>=1000000||f.Seat is not(0 or 1)||f.EnemyName is null||f.EnemyAuthor is null||
           f.EnemyName.Length>256||f.EnemyAuthor.Length>256||!_bank.Contains(f.Var27??0)||!_parent.Contains(f.Parent12??0)||
           f.Pool is null||f.Pool.Root0!=(f.Seat==0?f.RootId:f.EnemyId)||f.Pool.Root1!=(f.Seat==0?f.EnemyId:f.RootId)||
           f.Pool.Frame>Math.Max(0,f.Frame-1)||f.Children is null)
            throw new ArgumentException("Unproved command slice frame.");
        _identities.Validate(f.Pool);
        bool mirror=StringComparer.OrdinalIgnoreCase.Equals(f.EnemyName,_ownName)&&StringComparer.OrdinalIgnoreCase.Equals(f.EnemyAuthor,_ownAuthor);
        int solo=mirror&&f.RootId>f.EnemyId?_soloSecond:_soloFirst;
        if((f.Var27??0)!=0&&f.Var27!=solo||f.Pool.Instances.Any(x=>x.BirthBank!=0&&x.BirthBank!=solo)||
           f.Pool.Instances.Select(x=>x.SourceId).Distinct().Count()!=f.Pool.Instances.Count)
            throw new ArgumentException("Unproved solo identity sequence.");
        if(f.Children.Count+(f.AiSwitch==null?0:1)!=f.Pool.Instances.Count||f.Children.Count>2)throw new ArgumentException("Unproved selected helper population.");
        if(f.AiSwitch is {} ai)
        {
            var item=f.Pool.Instances[^1];
            if(item.InstanceId!=ai.InstanceId||item.TargetState!=20000||item.Site!=(specialOpening?13:12)||item.OwnerSeat!=f.Seat||
               ai.Time!=f.Frame-item.CreatedFrame||ai.Time<1||ai.Var59 is <0 or >1)
                throw new ArgumentException("Unproved AI switch slot.");
        }
        for(int j=0;j<f.Children.Count;j++)
        {
            var c=f.Children[j];var instance=f.Pool.Instances[j];
            if(c is null||c.InstanceId!=instance.InstanceId||instance.OwnerSeat!=f.Seat||instance.TargetState!=12000||
               instance.Site!=_creator.GetProperty("site").GetInt32()||c.Time!=f.Frame-instance.CreatedFrame||
               c.Time<1||!_parent.Contains(c.Var1??0)||(c.Var2??0) is <0 or >10)
                throw new ArgumentException("Unproved child local clock/bank.");
        }
    }
    public SourceCommandSliceStep Step(SourceCommandSliceFrame f,SourceCommandSliceInput i)
        =>StepCore(f,i,null,null);
    internal SourceCommandSliceStep StepOpening(SourceCommandSliceFrame f,SourceCommandSliceInput i,
        Func<SourceCommandSliceFrame,SourceCommandSliceFrame> root,Func<SourceCommandSliceFrame,SourceCommandSliceFrame> ai,bool specialOpening=false)
        =>StepCore(f,i,root,ai,specialOpening);
    private SourceCommandSliceStep StepCore(SourceCommandSliceFrame f,SourceCommandSliceInput i,
        Func<SourceCommandSliceFrame,SourceCommandSliceFrame>? root,Func<SourceCommandSliceFrame,SourceCommandSliceFrame>? ai,bool specialOpening=false)
    {
        Validate(f,specialOpening);
        if(f.AiSwitch!=null&&root==null)throw new ArgumentException("AI switch requires its source scheduler.");
        if(i.Phase is not(0 or 1 or 2)||i.Posture is not("S" or "C" or "A" or "L")||
           i.Palette is <1 or >12||i.Var58 is <0 or >3||i.Var59 is <0 or >11||i.Commands is null||
           i.Commands.Any(x=>x is null||!_commands.Contains(x)))
            throw new ArgumentException("Unproved root observation.");
        var commands=i.Commands.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var pool=f.Pool;var children=f.Children.ToList();
        SourceCommandSliceChild? current=null;
        int Num(object x)=>x is int n?n:throw new ArgumentException("Expected source integer.");
        int Flag(bool b)=>b?1:0;
        bool Truth(object x)=>Num(x)!=0;
        int Variable(int index,int scope)=>scope switch
        {
            0=>index switch{27=>f.Var27??0,12=>f.Parent12??0,58=>i.Var58,59=>i.Var59,_=>throw new ArgumentException("Unproved root slot.")},
            2 when current!=null=>index switch{1=>current.Var1??0,2=>current.Var2??0,_=>throw new ArgumentException("Unproved child slot.")},
            _=>throw new ArgumentException("Unproved variable owner.")
        };
        object Eval(JsonElement e,int scope)
        {
            var kind=e.GetProperty("kind").GetString();var key=e.GetProperty("value").GetString();
            var args=e.GetProperty("args");object E(int n)=>Eval(args[n],scope);
            if(kind=="number")return int.Parse(key!,CultureInfo.InvariantCulture);
            if(kind=="string")return key!;
            if(kind=="symbol")return (scope,key) switch
            {
                (0,"id")=>f.RootId,(1,"id")=>f.EnemyId,(1,"name")=>f.EnemyName,(1,"authorname")=>f.EnemyAuthor,
                (0,"numenemy")=>1,(0,"numpartner")=>0,(0,"roundstate")=>i.Phase,(0,"ctrl")=>Flag(i.Control),
                (0,"statetype")=>i.Posture,(0,"palno")=>i.Palette,(0,"command")=>commands,
                (2,"time") when current!=null=>current.Time,_=>throw new ArgumentException("Unproved reached symbol: "+key)
            };
            if(kind=="redirect")
            {
                var target=args[0];string who=target.GetProperty("value").GetString()!;
                int to=who switch{"root"=>0,"enemy"=>1,_=>throw new ArgumentException("Unproved reached redirect.")};
                if(target.GetProperty("kind").GetString()=="call"&&
                   (who!="enemy"||target.GetProperty("args").GetArrayLength()!=1||Num(Eval(target.GetProperty("args")[0],scope))!=0))
                    throw new ArgumentException("Unproved indexed enemy.");
                return Eval(args[1],to);
            }
            if(kind=="call"&&key=="var")return Variable(Num(E(0)),scope);
            if(kind=="call"&&key=="numhelper"&&scope==0)return _identities.Count(pool,f.Seat,Num(E(0)));
            if(kind=="unary"&&key=="!")return Flag(!Truth(E(0)));
            if(kind=="interval")
            {
                int v=Num(E(0)),lo=Num(E(1)),hi=Num(E(2));
                bool inside=(key!.Contains('[')?v>=lo:v>lo)&&(key.Contains(']')?v<=hi:v<hi);
                return Flag(key.StartsWith('!')?!inside:inside);
            }
            if(kind=="binary")
            {
                // Eager operators inside one trigger. Separate ordered
                // trigger fields/groups are tested below with short circuit.
                var l=E(0);var r=E(1);
                bool Equal()=>l is HashSet<string> set&&r is string cmd?set.Contains(cmd):
                    l is string ls&&r is string rs?StringComparer.OrdinalIgnoreCase.Equals(ls,rs):Equals(l,r);
                return key switch
                {
                    "="=>Flag(Equal()),"!="=>Flag(!Equal()),"&&"=>Flag(Truth(l)&Truth(r)),"||"=>Flag(Truth(l)|Truth(r)),
                    "+"=>checked(Num(l)+Num(r)),"<"=>Flag(Num(l)<Num(r)),">"=>Flag(Num(l)>Num(r)),
                    "<="=>Flag(Num(l)<=Num(r)),">="=>Flag(Num(l)>=Num(r)),
                    _=>throw new ArgumentException("Unproved reached expression.")
                };
            }
            throw new ArgumentException("Unproved reached expression: "+kind);
        }
        bool All(JsonElement es,int scope){foreach(var e in es.EnumerateArray())if(!Truth(Eval(e,scope)))return false;return true;}
        bool Fires(JsonElement c,int scope)=>All(c.GetProperty("all"),scope)&&c.GetProperty("groups").EnumerateArray().Any(g=>All(g,scope));
        int bankWrites=0,births=0,retired=0;
        foreach(var c in _init)
            if(!i.RootHitPause&&Fires(c,0))
            {
                var effect=c.GetProperty("effect");
                if(effect.GetProperty("slot").GetInt32()!=27)throw new ArgumentException("Unproved initializer writer.");
                f=f with{Var27=Num(Eval(effect.GetProperty("value"),0))};bankWrites++;
            }
        // Negative-state persistent=0 is not a run-once gate in the pinned
        // compiler. This actual source creator is eligible even in hitpause.
        if(Fires(_creator,0))
        {
            var born=_identities.Birth(pool,f.Seat,f.RootId,_creator.GetProperty("site").GetInt32(),-2,f.Var27??0,f.Frame);
            pool=born.After;children.Add(new(born.Instance.InstanceId,0,null,null));births++;
        }
        if(root!=null)
        {
            f=root(f with{Pool=pool,Children=children.AsReadOnly()});
            pool=f.Pool;children=f.Children.ToList();
        }
        int? parentBefore=f.Parent12;
        // An externally observed root action may consume the buffered command
        // before child actions. This does NOT assert root route execution.
        if(i.ConsumeParent)f=f with{Parent12=0};
        var survivors=new List<SourceCommandSliceChild>();
        var writes=new List<SourceCommandParentWrite>();
        foreach(var c in children)
        {
            current=c;bool destroyed=false;
            foreach(var op in _body)
            {
                if(!Fires(op,2))continue;
                string? kind=op.GetProperty("kind").GetString();
                if(kind=="destroyself")
                {
                    pool=_identities.Retire(pool,f.Seat,current.InstanceId,f.Frame);destroyed=true;retired++;break;
                }
                var effect=op.GetProperty("effect");int slot=effect.GetProperty("slot").GetInt32();
                int value=Num(Eval(effect.GetProperty("value"),2));
                if(kind=="parentvarset"&&slot==12)
                {
                    f=f with{Parent12=value};writes.Add(new(current.InstanceId,op.GetProperty("ordinal").GetInt32(),value));
                }
                else if(kind is "varset" or "varadd")
                {
                    int v=kind=="varadd"?checked(Variable(slot,2)+value):value;
                    current=slot switch{1=>current with{Var1=v},2=>current with{Var2=v},_=>throw new ArgumentException("Unproved local writer.")};
                }
                else throw new ArgumentException("Unproved reached child effect.");
            }
            if(!destroyed)survivors.Add(current with{Time=checked(current.Time+1)});
        }
        f=f with{Pool=pool,Children=survivors.AsReadOnly()};
        if(ai!=null)f=ai(f);
        f=f with{Frame=checked(f.Frame+1)};
        Validate(f,specialOpening);return new(f,bankWrites,births,retired,parentBefore,writes.AsReadOnly());
    }
}
