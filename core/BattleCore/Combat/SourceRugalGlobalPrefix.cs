using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Combat;

/// <summary>Persistent owned screen-effect receipt. This is not sprite playback.</summary>
public sealed record SourceRugalPrefixHud(int Id,int Animation,int Site,string Anchor,int X,int Y,int Facing,int Priority,int OnTop,int OwnPal,int Pause,int SuperPause,uint ScaleX,uint ScaleY);
public sealed record SourceRugalPrefixRequest(int Site,string Kind,int Id,string? Flag=null);
public sealed record SourceRugalPrefixFrame(string Product,int Phase,SourceCommandSliceFrame Command,IReadOnlyList<int> IntBank,IReadOnlyList<uint> FloatBank,SourceRandomState Random,IReadOnlyList<SourceRugalPrefixHud> Hud);
public sealed record SourceRugalPrefixStep(SourceRugalPrefixFrame After,SourceCommandSliceStep Command,int Visited,IReadOnlyList<SourceRugalPrefixRequest> Requests);

/// <summary>Contiguous actual -2 prefix through the command-helper creator.
/// Quiet human, single owner, first-round, ordinary palettes, no contact
/// or other owned effects. The root/child phases are still a bounded
/// standalone composition, not the full match scheduler.</summary>
public sealed class SourceRugalGlobalPrefix
{
    private const string Digest="57195d7cbc6549c52cc084029d9655ca1095e4b7f5a0a92c3c7a45c0ae84e03c";
    private readonly SourceRugalCommandSlice _slice;
    private readonly SourceDynamicHelperIds _ids;
    private readonly JsonElement[] _rows;
    private readonly int _life;
    private SourceRugalGlobalPrefix(JsonElement d,SourceRugalCommandSlice slice,SourceDynamicHelperIds ids)
    {
        _slice=slice;_ids=ids;_rows=d.GetProperty("rows").EnumerateArray().Select(x=>x.Clone()).ToArray();_life=d.GetProperty("ownerLife").GetInt32();
        if(d.GetProperty("wholeGlobalProven").GetBoolean()||_rows.Length!=153||_life<=0||
           _rows.Where((x,i)=>x.GetProperty("index").GetInt32()!=i).Any())
            throw new ArgumentException("Unproved contiguous prefix.");
    }
    public static SourceRugalGlobalPrefix Parse(byte[] source,byte[] slice,byte[] identities)
    {
        if(Convert.ToHexString(SHA256.HashData(source)).ToLowerInvariant()!=Digest)throw new ArgumentException("Unproved actual prefix source.");
        using var d=JsonDocument.Parse(source);
        if(d.RootElement.GetProperty("sliceSha256").GetString()!=Convert.ToHexString(SHA256.HashData(slice)).ToLowerInvariant())
            throw new ArgumentException("Foreign child source.");
        return new(d.RootElement,SourceRugalCommandSlice.Parse(slice,identities),SourceDynamicHelperIds.Parse(identities));
    }
    public SourceRugalPrefixFrame Start(int seat,int root,int enemy,string name,string author,int seed)
        =>new(Digest,-1,_slice.Start(seat,root,enemy,name,author),Array.AsReadOnly(new int[60]),Array.AsReadOnly(new uint[60]),SourceRandomState.Begin(seed),Array.AsReadOnly(Array.Empty<SourceRugalPrefixHud>()));
    private static uint Bits(float f)=>BitConverter.SingleToUInt32Bits(f);
    private static float Float(uint f)=>BitConverter.UInt32BitsToSingle(f);
    public SourceRugalPrefixStep Step(SourceRugalPrefixFrame f,SourceCommandSliceInput i,int rootState)
    {
        if(f.Product!=Digest||f.IntBank is null||f.IntBank.Count!=60||f.FloatBank is null||f.FloatBank.Count!=60||
           f.FloatBank.Any(x=>!SourceFloat32.Finite(x))||f.Hud is null||f.Hud.Count>4||
           f.Hud.Select(h=>h.Id).Distinct().Count()!=f.Hud.Count||f.IntBank[27]!=(f.Command.Var27??0)||
           f.IntBank[12]!=(f.Command.Parent12??0)||i.Phase is not(0 or 1 or 2)||i.Palette is <1 or >11||
           i.Var59!=0||i.Posture!="S"||rootState is not(0 or 20)||f.Phase is <-1 or >2||i.Phase<f.Phase||f.Random.Draws!=2L*f.Command.Frame)
            throw new ArgumentException("Unproved quiet first-round root frame.");
        // Quiet scope owns only these finite bank cells. The source has
        // other writers outside this prefix; do not import their histories
        // via an arbitrary snapshot.
        for(int n=0;n<60;n++)
        {
            int v=f.IntBank[n];bool ok=n switch
            {
                12 or 27=>true,50=>v==0||v is >=95 and <=105,57=>v is 0 or 3000,58=>v is >=0 and <=3,
                _=>v==0
            };
            float fv=Float(f.FloatBank[n]);bool fok=n switch{20 or 21 or 30 or 31 or 32=>fv is 0 or 1,35 or 36 or 37 or 38=>fv is 0 or 100,_=>fv==0};
            if(!ok||!fok)throw new ArgumentException("Unproved quiet prefix bank.");
        }
        foreach(var hud in f.Hud)
            if(hud.Site<0||hud.Site>=_rows.Length||
               _rows[hud.Site].GetProperty("kind").GetString()!="explod"||
               hud.Anchor!=(f.Command.Seat==0?"left":"right")||!SourceFloat32.Finite(hud.ScaleX)||!SourceFloat32.Finite(hud.ScaleY))
                throw new ArgumentException("Unproved retained HUD identity.");
        var bank=f.IntBank.ToArray();var fl=f.FloatBank.ToArray();bank[58]=i.Var58;bank[59]=0;
        var random=new SourceRandomFrame(f.Random);var huds=f.Hud.ToList();var requests=new List<SourceRugalPrefixRequest>();
        int Flag(bool yes)=>yes?1:0;
        float Num(object x)=>x switch{int n=>n,float v=>v,_=>throw new ArgumentException("Expected source number.")};
        int Int(object x)=>x is int n?n:checked((int)Num(x));
        bool Truth(object x)=>Num(x)!=0;
        int Slot(object x){int n=Int(x);return n>=0&&n<60?n:throw new ArgumentException("Unproved variable slot.");}
        object Eval(JsonElement e,bool enemy=false)
        {
            string kind=e.GetProperty("kind").GetString()!,key=e.GetProperty("value").GetString()!;
            var a=e.GetProperty("args");object E(int n)=>Eval(a[n],enemy);
            if(kind=="number")return key.Contains('.')?(object)float.Parse(key,CultureInfo.InvariantCulture):int.Parse(key,CultureInfo.InvariantCulture);
            if(kind=="string")return key;
            if(kind=="symbol")return key switch
            {
                "id"=>enemy?f.Command.EnemyId:f.Command.RootId,
                "name" when enemy=>f.Command.EnemyName,"authorname" when enemy=>f.Command.EnemyAuthor,
                "life"=>enemy?1:_life,"ctrl"=>enemy?1:Flag(i.Control),
                "roundstate"=>i.Phase,"roundsexisted"=>0,"teamside"=>f.Command.Seat+1,
                "stateno"=>enemy?0:rootState,"p2stateno"=>0,"statetype" or "p2statetype"=>"S",
                "movetype" or "p2movetype"=>"I","teammode"=>"single","turns"=>"turns",
                "palno"=>i.Palette,"power"=>0,"time"=>0,
                "numenemy"=>1,"numpartner" or "numtarget"=>0,
                "movehit" or "movecontact" or "movereversed" or "projhit" or "win" or "winko" or "lose" or "ishelper"=>0,
                "random" when !enemy=>random.Next(),
                _=>throw new ArgumentException("Unproved prefix symbol: "+key)
            };
            if(kind=="redirect")
            {
                var who=a[0];var name=who.GetProperty("value").GetString();
                if(name is not("enemy" or "enemynear"))throw new ArgumentException("Unproved prefix redirect.");
                if(who.GetProperty("kind").GetString()=="call"&&Int(Eval(who.GetProperty("args")[0],enemy))!=0)
                    throw new ArgumentException("Unproved indexed enemy.");
                return Eval(a[1],true);
            }
            if(kind=="call")
            {
                if(key=="var"&&!enemy)return bank[Slot(E(0))];
                if(key=="fvar"&&!enemy)return Float(fl[Slot(E(0))]);
                if(key=="numtarget"){_=Int(E(0));return 0;}
                if(key is "projhittime" or "projcontacttime"){_=Int(E(0));return -1;}
                if(key=="numexplod"&&!enemy){int id=Int(E(0));return huds.Count(h=>h.Id==id);}
                if(key=="numhelper"&&!enemy)return _ids.Count(f.Command.Pool,f.Command.Seat,Int(E(0)));
                if(key=="gethitvar"&&a[0].GetProperty("value").GetString()=="damage")return 0;
                if(key=="floor")return checked((int)MathF.Floor(Num(E(0))));
                if(key=="ifelse"){var c=E(0);var yes=E(1);var no=E(2);return Truth(c)?yes:no;}
                throw new ArgumentException("Unproved prefix call: "+key);
            }
            if(kind=="unary"){if(key=="!")return Flag(!Truth(E(0)));if(key=="-"){var x=E(0);return x is int n?(object)checked(-n):-Num(x);}}
            if(kind=="interval")
            {
                float n=Num(E(0)),lo=Num(E(1)),hi=Num(E(2));
                bool inside=(key.Contains('[')?n>=lo:n>lo)&&(key.Contains(']')?n<=hi:n<hi);
                return Flag(key.StartsWith('!')?!inside:inside);
            }
            if(kind=="binary")
            {
                var x=E(0);var y=E(1);
                bool Equal()=>x is string xs&&y is string ys?StringComparer.OrdinalIgnoreCase.Equals(xs,ys):
                    x is string||y is string?false:Num(x)==Num(y);
                if(key=="="||key=="!=")return Flag(Equal()==(key=="="));
                if(key=="&&")return Flag(Truth(x)&Truth(y));
                if(key=="||")return Flag(Truth(x)|Truth(y));
                float l=Num(x),r=Num(y);
                if(key=="<")return Flag(l<r);if(key==">")return Flag(l>r);if(key=="<=")return Flag(l<=r);if(key==">=")return Flag(l>=r);
                if(x is int n&&y is int m)return key switch{"+"=>checked(n+m),"-"=>checked(n-m),"*"=>checked(n*m),"/" when m!=0=>n/m,"%" when m!=0=>n%m,_=>throw new ArgumentException("Unproved integer operator.")};
                float z=key switch{"+"=>l+r,"-"=>l-r,"*"=>l*r,"/" when r!=0=>l/r,_=>throw new ArgumentException("Unproved prefix float operator.")};
                if(!float.IsFinite(z))throw new ArgumentException("Nonfinite prefix float.");return z;
            }
            throw new ArgumentException("Unproved reached prefix expression: "+kind);
        }
        // A persistent HUD receipt must still match the exact admitted
        // authored creation site in this quiet constant-power domain.
        foreach(var h in huds)
        {
            var effect=_rows[h.Site].GetProperty("effect");
            if(effect.ValueKind==JsonValueKind.Null)throw new ArgumentException("Unproved retained effect source.");
            var pos=effect.GetProperty("position");
            if(h.Id!=Int(Eval(effect.GetProperty("id")))||h.Animation!=Int(Eval(effect.GetProperty("animation")))||
               h.X!=Int(Eval(pos[0]))||h.Y!=Int(Eval(pos[1]))||h.Anchor!=effect.GetProperty("anchor").GetString()||
               h.Facing!=effect.GetProperty("facing").GetInt32()||h.Priority!=effect.GetProperty("priority").GetInt32()||
               h.OnTop!=effect.GetProperty("onTop").GetInt32()||h.OwnPal!=effect.GetProperty("ownPal").GetInt32()||
               h.Pause!=effect.GetProperty("pause").GetInt32()||h.SuperPause!=effect.GetProperty("superPause").GetInt32()||
               h.ScaleX!=Bits(h.Id==4530?0:1)||h.ScaleY!=Bits(1))
                throw new ArgumentException("Unproved retained HUD creation receipt.");
        }
        bool All(JsonElement xs){foreach(var e in xs.EnumerateArray())if(!Truth(Eval(e)))return false;return true;}
        int birth=0,visited=0;
        foreach(var c in _rows)
        {
            int site=c.GetProperty("index").GetInt32();visited++;
            if(i.RootHitPause&&!c.GetProperty("ignoreHitPause").GetBoolean())continue;
            if(!All(c.GetProperty("all"))||!c.GetProperty("groups").EnumerateArray().Any(All))continue;
            var effect=c.GetProperty("effect");
            if(effect.ValueKind==JsonValueKind.Null)throw new ArgumentException("Reached unproved prefix effect at "+site);
            string kind=c.GetProperty("kind").GetString()!;
            int Operand(string key)=>Int(Eval(effect.GetProperty(key)));
            int Literal(string key)=>effect.GetProperty(key).GetInt32();
            switch(kind)
            {
                case "varset":case "varadd":
                    int slot=Literal("slot");var value=Eval(effect.GetProperty("value"));
                    if(effect.GetProperty("bank").GetString()=="var")bank[slot]=kind=="varset"?Int(value):checked(bank[slot]+Int(value));
                    else fl[slot]=Bits(kind=="varset"?Num(value):Float(fl[slot])+Num(value));break;
                case "varrandom":
                    var ends=effect.GetProperty("range");bank[Literal("slot")]=random.NextRange(ends[0].GetInt32(),ends[1].GetInt32());break;
                case "assertspecial":requests.Add(new(site,kind,0,effect.GetProperty("flag").GetString()));break;
                case "stopsnd":requests.Add(new(site,kind,Operand("channel")));break;
                case "explod":
                    int id=Operand("id"),anim=Operand("animation");var pos=effect.GetProperty("position");string anchor=effect.GetProperty("anchor").GetString()!;
                    if(anchor!=(f.Command.Seat==0?"left":"right")||huds.Any(h=>h.Id==id)||Literal("removeTime")!=-1||Literal("bindTime")!=-1)
                        throw new ArgumentException("Unproved HUD effect lifetime.");
                    huds.Add(new(id,anim,site,anchor,Int(Eval(pos[0])),Int(Eval(pos[1])),Literal("facing"),Literal("priority"),Literal("onTop"),Literal("ownPal"),Literal("pause"),Literal("superPause"),Bits(1),Bits(1)));
                    requests.Add(new(site,kind,id));break;
                case "modifyexplod":
                    int modify=Operand("id"),index=huds.FindIndex(h=>h.Id==modify);
                    // Pinned engine resolves matches before scale evaluation.
                    if(index>=0){var scale=effect.GetProperty("scale");huds[index]=huds[index] with{ScaleX=Bits(Num(Eval(scale[0]))),ScaleY=Bits(Num(Eval(scale[1])))};requests.Add(new(site,kind,modify));}break;
                case "removeexplod":
                    int remove=Operand("id");if(huds.RemoveAll(h=>h.Id==remove)>0)requests.Add(new(site,kind,remove));break;
                case "helper":
                    if(site!=152||Operand("id")!=10000+bank[27]||Literal("target")!=12000)throw new ArgumentException("Foreign reached creator.");
                    birth++;break;
                default:throw new ArgumentException("Unproved prefix effect: "+kind);
            }
        }
        // The existing selected child host independently evaluates the same
        // pure bank writes and creator gate from the original checkpoint.
        // Only its one committed identity allocation/child phase survives;
        // this prefix does not allocate or execute that helper a second time.
        var child=_slice.Step(f.Command,i);
        if((child.After.Var27??0)!=bank[27]||child.Births!=birth)
            throw new ArgumentException("Contiguous source/selected child order mismatch.");
        bank[12]=child.After.Parent12??0;
        return new(new(Digest,i.Phase,child.After,Array.AsReadOnly(bank),Array.AsReadOnly(fl),random.State,huds.AsReadOnly()),child,visited,requests.AsReadOnly());
    }
}
