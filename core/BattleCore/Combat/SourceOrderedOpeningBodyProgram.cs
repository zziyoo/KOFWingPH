using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NewKOF.BattleCore.Combat;

public sealed record SourceOpeningBank(int[] Vars,float[] Floats);
public sealed record SourceOpeningEffect(int Id,int Animation,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? ModeSite=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] float? ScaleX=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] float? ScaleY=null);
public sealed record SourceOpeningModeRequest(int Site,string Kind,int Id,int? Animation,float? ScaleX,float? ScaleY,
    float? PositionX,float? PositionY,string? Postype,int Facing,bool Applied);
public sealed record SourceOpeningActorBody(int Id,int Seat,int Source,int Time,int[] Vars,float[] Floats,
    float X,float Y,int Facing,int[] Spent,SourceOpeningEffect[] Effects,bool Retired=false,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceOpeningWinObserverState? WinObserver=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int? AuthoredState=null);
public sealed record SourceOpeningRootBoundary(int Seat,int Phase,int Pal,int RoundsExisted,bool Alive,bool Hitpause,
    float X,float Y,int Facing,int[] Vars,float[] Floats,float? LeftEdge=null);
/// <summary>Already-owned surrounding actor facts for the quiet first round.
/// The source helper itself owns its position, variables, persistence and effects.</summary>
public sealed record SourceOpeningBodyFacts(int Phase,int Pal,int RootState,string RootType,string RootMove,
    bool RootAlive,bool RootHitOver,int RootLife,int RootLifeMax,float RootX,int PeerState,int PeerTime,string PeerMove,
    int PeerLife,float PeerX,IReadOnlyList<string> Commands,int RootPower=0,IReadOnlyList<int>? DeniedModeBirthSites=null,string PeerName="clone zero",string PeerAuthor="ikaruga",bool WalkLinked=false,bool NormalLinked=false,bool PaymentLinked=false,bool RecoveryLinked=false,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool NearNormalLinked=false,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool KickNormalLinked=false,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool FarKickLinked=false,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool HeavyLinked=false,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool NearHeavyKickLinked=false,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool FarHeavyKickLinked=false,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool NearHeavyPunchFirstLinked=false);
public sealed record SourceOpeningBodyReceipt(int Id,int Source,int Time,int Visits,int[] Fired,
    bool DestroyRequested,SourceOpeningActorBody After,SourceOpeningBank RootAfter,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] SourceOpeningModeRequest[]? ModeRequests=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] int[]? NestedFired=null);
public sealed record SourceOpeningSessionSnapshot(string Program,SourceOrderedQueueSnapshot Queue,
    Dictionary<int,SourceOpeningBank> Roots,SourceOpeningActorBody[] Bodies,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] string? WinObserver=null);

/// <summary>
/// Reviewed private compiler product for actual first-round Helper creators
/// and Config/Menu/Command/Reserve positive bodies. Unknown reached branches
/// fail closed. Logical effects are not renderer or combat collision claims.
/// </summary>
public sealed class SourceOrderedOpeningBodyProgram
{
    private const string ReviewedModes="c2ed5d7b4189afeda31dcac0eb80f1cc4c431af180c45706ae66a66b3e23e3ab";
    private const string Reviewed="88164c1cdf22a956d2d18a2fac5c5069d63d207279c008a30e219174adafecef";
    private sealed record Row(int Site,string Kind,JsonElement All,JsonElement Groups,
        Dictionary<string,string> Params,JsonElement Effect);
    private sealed record Body(int State,Row[] Rows);
    private readonly Dictionary<int,Body> _bodies;
    private readonly Row[] _creators;
    private readonly HashSet<string> _menuCommands,_commandNames;
    private SourceOpeningWinObserverProgram? _win;
    private bool _payment;
    private bool _freeze;
    private bool _thaw;
    private bool _recovery;
    private bool _continuation;
    public const string PaymentReserveFingerprint="724477f6dc6ac938dd86e060b3803291ba098190ea82cd7729eef71033b9c4f7";
    public string? WinObserver=>_win==null?null:SourceOpeningWinObserverProgram.Fingerprint;
    public string Fingerprint {get;}
    public string DetectorFingerprint {get;}
    private SourceOrderedOpeningBodyProgram(string pin,string detector,Dictionary<int,Body> bodies,Row[] creators,HashSet<string> menu,HashSet<string> commands)
    {Fingerprint=pin;DetectorFingerprint=detector;_bodies=bodies;_creators=creators;_menuCommands=menu;_commandNames=commands;}
    private static void Require(bool value,string detail)=>SourceOrderedActorQueue.Require(value,detail);
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()??throw new ArgumentException("Missing source string.");
    private static int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    private static Dictionary<string,string> Params(JsonElement v)=>v.EnumerateArray().ToDictionary(x=>x[0].GetString()!,x=>x[1].GetString()!,StringComparer.Ordinal);
    private static Row Read(JsonElement v)=>new(N(v,"site"),S(v,"kind"),v.GetProperty("all").Clone(),v.GetProperty("groups").Clone(),
        Params(v.GetProperty("params")),v.TryGetProperty("effect",out var effect)?effect.Clone():default);
    public static SourceOrderedOpeningBodyProgram Parse(byte[] bytes,string pin,SourceOrderedDetectorProgram detector)
    {
        ArgumentNullException.ThrowIfNull(bytes);ArgumentNullException.ThrowIfNull(detector);
        Require(bytes.Length<1000000&&(pin==Reviewed||pin==ReviewedModes)&&Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==pin,"Unreviewed opening helper source.");
        using var doc=JsonDocument.Parse(bytes);var d=doc.RootElement;
        bool modes=pin==ReviewedModes;
        Require(N(d,"format")== (modes?2:1)&&(!modes||S(d,"base")==Reviewed&&S(d,"mode")=="1ed909ac1b48ca9d8421c56fdefc8e8bfd4038554b3241754a70492b7d2544a1")&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean()
            &&S(d,"command")==detector.CommandFingerprint,"Foreign opening helper source.");
        var bodies=d.GetProperty("bodies").EnumerateArray().Select(x=>new Body(N(x,"state"),x.GetProperty("rows").EnumerateArray().Select(Read).ToArray())).ToDictionary(x=>x.State);
        Require(bodies.Keys.ToHashSet().SetEquals(modes?new[]{40000,7600,99999,9900,7500,7510}:new[]{40000,7600,99999,9900})&&
            bodies.Values.All(x=>x.Rows.Select(r=>r.Site).SequenceEqual(Enumerable.Range(0,x.Rows.Length)))&&
            bodies[40000].Rows.Length==42&&bodies[7600].Rows.Length==29&&bodies[99999].Rows.Length==88&&bodies[9900].Rows.Length==59&&(!modes||bodies[7500].Rows.Length==31&&bodies[7510].Rows.Length==12),
            "Opening helper source shape drift.");
        var creators=d.GetProperty("creators").EnumerateArray().Select(Read).ToArray();
        Require(creators.Select(r=>r.Site).SequenceEqual(new[]{14,15,16,18,19,20})&&creators.All(x=>x.Kind=="helper"),"Unproved creator sites.");
        var menu=d.GetProperty("menuCommands").EnumerateArray().Select(x=>S(x,"name")).ToHashSet(StringComparer.Ordinal);
        var commands=d.GetProperty("commandNames").EnumerateArray().Select(x=>x.GetString()!).ToHashSet(StringComparer.Ordinal);
        Require(menu.SetEquals(new[]{"Grant","Kain","start","fwd","back"}),"Unproved menu names.");
        return new(pin,detector.Fingerprint,bodies,creators,menu,commands);
    }
    public SourceOrderedOpeningBodyProgram WithWinObserver(SourceOpeningWinObserverProgram win){
        ArgumentNullException.ThrowIfNull(win);Require(Fingerprint==ReviewedModes&&_win==null,"Expected reviewed opening mode program.");
        var bodies=new Dictionary<int,Body>(_bodies);bodies.Add(7530,new(7530,win.HudRows.Select(Read).ToArray()));
        return new(Fingerprint,DetectorFingerprint,bodies,_creators,_menuCommands,_commandNames){_win=win};
    }
    public SourceOrderedOpeningBodyProgram WithPaymentReserve(byte[] bytes,bool freeze=false,bool thaw=false,bool recovery=false,bool continuation=false)
    {
        Require((!continuation||recovery)&&(!recovery||thaw)&&(!thaw||freeze)&&_win!=null&&!_payment&&Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==PaymentReserveFingerprint,"Unreviewed source reserve successor.");
        using var doc=JsonDocument.Parse(bytes);var d=doc.RootElement;
        var successors=d.GetProperty("states").EnumerateArray().Select(x=>new Body(N(x,"state"),x.GetProperty("rows").EnumerateArray().Select(Read).ToArray())).ToArray();
        Require(successors.Select(x=>x.State).SequenceEqual(new[]{9901,9902})&&successors.All(x=>x.Rows.Length==15&&x.Rows.Select(r=>r.Site).SequenceEqual(Enumerable.Range(0,15))),"Unproved source reserve successor rows.");
        var bodies=new Dictionary<int,Body>(_bodies);foreach(var b in successors)bodies.Add(b.State,b);
        return new(Fingerprint,DetectorFingerprint,bodies,_creators,_menuCommands,_commandNames){_win=_win,_payment=true,_freeze=freeze,_thaw=thaw,_recovery=recovery,_continuation=continuation};
    }
    internal bool PaymentReserveLinked=>_payment;
    internal bool FreezeReserveLinked=>_freeze;
    internal bool ThawReserveLinked=>_thaw;
    internal bool RecoveryReserveLinked=>_recovery;
    internal bool ContinuationLinked=>_continuation;
    public bool OwnsBody(int id)=>id is not(9901 or 9902)&&(_bodies.ContainsKey(id)||id==8100&&_win!=null);
    public static bool IsMode(int id)=>id is 7500 or 7510;
    internal bool ValidEffects(SourceOpeningActorBody b)
    {
        if(b.AuthoredState!=null&&(!_payment||b.Source!=9900||b.AuthoredState is not(9901 or 9902)||b.Time<1||b.Time>(_continuation?51:_recovery?24:_thaw?13:_freeze?11:1)))return false;
        if(b.Source==8100)return _win!=null&&SourceOpeningWinObserverProgram.Valid(b);
        if(b.WinObserver!=null)return false;
        if(b.Source==7530)return _win!=null&&b.Effects.Length==0&&b.Y==-9999&&b.Vars.All(x=>x==0)&&b.Floats.All(x=>x==0);
        if(!IsMode(b.Source))return b.Effects.All(e=>e.ModeSite is null&&e.ScaleX is null&&e.ScaleY is null);
        if(b.Retired&&b.Effects.Length!=0||b.Effects.Select(e=>e.Id).Distinct().Count()!=b.Effects.Length)return false;
        return b.Effects.All(e=>e.ModeSite is int site&&site>=0&&site<_bodies[b.Source].Rows.Length&&
            _bodies[b.Source].Rows[site] is {} r&&r.Kind=="explod"&&r.Params["id"]==e.Id.ToString(CultureInfo.InvariantCulture)
            &&r.Params["anim"]==e.Animation.ToString(CultureInfo.InvariantCulture)&&r.Params["postype"].Equals(b.Seat==0?"left":"right",StringComparison.OrdinalIgnoreCase)
            &&e.ScaleY==1&&e.ScaleX is float sx&&float.IsFinite(sx)&&
            (e.Id==(b.Source==7500?7501:7512)?sx>=0&&sx<1:sx==1));
    }
    internal bool IsPersistentOnce(int id,int site)=>id!=8100&&_bodies[id].Rows.Any(r=>r.Site==site&&r.Params.GetValueOrDefault("persistent","1")=="0");
    public IReadOnlySet<string> NamedCommands(int id)=>new HashSet<string>(id==7600?_menuCommands:id==99999?_commandNames:new HashSet<string>(),StringComparer.Ordinal);
    private static bool Is(JsonElement e,string k,string v)=>S(e,"kind")==k&&S(e,"value")==v;
    private static int I(object n)=>n switch{int i=>i,float f when float.IsFinite(f)=>checked((int)f),_=>throw new ArgumentException("Non-numeric integer conversion.")};
    private static float F(object n)=>n switch{int i=>i,float f when float.IsFinite(f)=>f,_=>throw new ArgumentException("Non-numeric float conversion.")};
    private static bool T(object n)=>n switch{int i=>i!=0,float f=>f!=0,_=>throw new ArgumentException("Non-numeric truth.")};
    private static int Bool(bool b)=>b?1:0;
    private static object Number(string v)=>v.Contains('.')?(object)float.Parse(v,CultureInfo.InvariantCulture):int.Parse(v,CultureInfo.InvariantCulture);
    private sealed class Context
    {
        public readonly SourceOrderedActorQueue Queue;
        public readonly SourceOrderedActor Actor;
        public readonly SourceOpeningBank Root;
        public readonly SourceOpeningRootBoundary? RootFacts;
        public readonly SourceOpeningBodyFacts? Facts;
        public SourceOpeningActorBody? Body;
        public readonly Func<int,SourceOpeningActorBody> ReadBody;
        public readonly HashSet<string> Commands;
        public Context(SourceOrderedActorQueue q,SourceOrderedActor a,SourceOpeningBank bank,SourceOpeningRootBoundary? rootFacts,
            SourceOpeningBodyFacts? facts,SourceOpeningActorBody? body,Func<int,SourceOpeningActorBody> read,HashSet<string> commands)
        {Queue=q;Actor=a;Root=bank;RootFacts=rootFacts;Facts=facts;Body=body;ReadBody=read;Commands=commands;}
        public int Phase=>RootFacts?.Phase??Facts!.Phase;
        public SourceOpeningActorBody Config(){
            var a=Queue.LiveHelpers(Actor.Seat,40000);
            Require(a.Length==1,"Missing/ambiguous live Config actor.");
            return ReadBody(a[0].Id);
        }
    }
    private static int Slot(JsonElement e){
        int n=I(Number(S(e,"value")));Require(n is >=0 and <60&&Is(e,"number",S(e,"value")),"Unproved variable slot.");return n;
    }
    private static object Bank(JsonElement e,int[] vars,float[] floats){
        Require(S(e,"kind")=="call"&&e.GetProperty("args").GetArrayLength()==1,"Unproved bank read.");
        int slot=Slot(e.GetProperty("args")[0]);
        return S(e,"value") switch{"var"=>(object)vars[slot],"fvar" when slot<40=>floats[slot],_=>throw new ArgumentException("Foreign bank kind.")};
    }
    private static object Compare(string op,object a,object b)
    {
        int cmp;
        if(a is string sa&&b is string sb)cmp=StringComparer.OrdinalIgnoreCase.Compare(sa,sb);
        else if(a is int ai&&b is int bi)cmp=ai.CompareTo(bi);
        else cmp=F(a).CompareTo(F(b));
        return Bool(op switch{"="=>cmp==0,"!="=>cmp!=0,"<"=>cmp<0,">"=>cmp>0,"<="=>cmp<=0,">="=>cmp>=0,_=>throw new ArgumentException("Unknown comparison.")});
    }
    private static object MathOp(string op,object a,object b)
    {
        if(a is int ai&&b is int bi){
            return op switch{"+"=>checked(ai+bi),"-"=>checked(ai-bi),"*"=>checked(ai*bi),"/"=>ai/bi,"**"=>checked((int)Math.Pow(ai,bi)),
                _=>throw new ArgumentException("Unknown arithmetic.")};
        }
        float af=F(a),bf=F(b);
        float value=op switch{"+"=>af+bf,"-"=>af-bf,"*"=>af*bf,"/"=>af/bf,"**"=>MathF.Pow(af,bf),_=>throw new ArgumentException("Unknown floating arithmetic.")};
        Require(float.IsFinite(value),"Nonfinite arithmetic.");return value;
    }
    private static object ReadRoot(JsonElement e,Context c)
    {
        if(S(e,"kind")=="call")return Bank(e,c.Root.Vars,c.Root.Floats);
        Require(S(e,"kind")=="symbol","Unproved root redirect.");
        var f=c.Facts;var root=c.RootFacts;
        return S(e,"value") switch{
            "palno"=>root?.Pal??f!.Pal,"teamside"=>c.Actor.Seat+1,"pos x"=>(object)(root?.X??f!.RootX),
            "alive"=>Bool(root?.Alive??f!.RootAlive),"life"=>f!.RootLife,"lifemax"=>f!.RootLifeMax,
            "stateno"=>f!.RootState,"statetype"=>f!.RootType,"movetype"=>f!.RootMove,"hitover"=>Bool(f!.RootHitOver),
            "power" when IsMode(c.Actor.Source)=>f!.RootPower,
            "win" or "lose" or "drawgame" when c.Phase<=2=>0,"teammode"=>"single",
            _=>throw new ArgumentException("Unproved root operand "+S(e,"value"))};
    }
    private static object Evaluate(JsonElement e,Context c,int depth=0)
    {
        Require(depth<100,"Opening AST depth.");
        string kind=S(e,"kind"),v=S(e,"value");var a=e.GetProperty("args");
        object E(int i)=>Evaluate(a[i],c,depth+1);
        switch(kind){
            case "number":return Number(v);
            case "string":return v;
            case "symbol":
                return v switch{
                    "ishelper"=>Bool(c.Actor.Slot>0),"alive"=>Bool(c.RootFacts?.Alive??c.Facts!.RootAlive),
                    "roundsexisted"=>c.RootFacts!.RoundsExisted,"roundstate"=>c.Phase,"teamside"=>c.Actor.Seat+1,
                    "teammode"=>"single","single"=>"single","turns"=>"turns","simul"=>"simul",
                    "time"=>c.Body!.Time,"palno"=>c.RootFacts?.Pal??c.Facts!.Pal,
                    "p2dist x"=>(object)((c.Facts!.PeerX-c.Body!.X)*c.Body.Facing),
                    "p2movetype"=>c.Facts!.PeerMove,"p2stateno"=>c.Facts!.PeerState,"numenemy"=>1,
                    "p2name"=>c.Facts!.PeerName,"power" when IsMode(c.Actor.Source)=>c.Facts!.RootPower,
                    _=>throw new ArgumentException("Unproved symbol "+v)};
            case "unary":
                object x=E(0);
                if(v=="!")return Bool(!T(x));
                if(v=="+")return x;
                if(v=="-")return x is int n? (object)checked(-n):-F(x);
                throw new ArgumentException("Unknown unary operand.");
            case "binary":
                if(Is(a[0],"symbol","command")){
                    string name=S(a[1],"value");Require(S(a[1],"kind")=="string"&&v is "=" or "!=","Unproved CMD query.");
                    return Bool(c.Commands.Contains(name)==(v=="="));
                }
                object left=E(0);
                if(v=="&&")return Bool(T(left)&&T(E(1)));
                if(v=="||")return Bool(T(left)||T(E(1)));
                object right=E(1);
                return v is "=" or "!=" or "<" or ">" or "<=" or ">="?Compare(v,left,right):MathOp(v,left,right);
            case "interval":
                var value=E(0);var low=E(1);var high=E(2);
                bool inside=T(Compare(v[^2]=='['?">=":">",value,low))&&T(Compare(v[^1]==']'?"<=":"<",value,high));
                return Bool(v.StartsWith("=")?inside:!inside);
            case "group":return v=="&&"?Bool(a.EnumerateArray().All(y=>T(Evaluate(y,c,depth+1)))):Bool(a.EnumerateArray().Any(y=>T(Evaluate(y,c,depth+1))));
            case "assign":
                Require(v==":="&&Is(a[0],"call","var")&&c.Body?.Source==7600,"Unproved mutable trigger.");
                int i=Slot(a[0].GetProperty("args")[0]),assigned=I(E(1));
                Require(i==3&&assigned is >=1 and <=3,"Foreign trigger assignment.");
                c.Body!.Vars[i]=assigned;return assigned;
            case "call":
                switch(v){
                    case "var":case "fvar":
                        return c.Body is {} body?Bank(e,body.Vars,body.Floats):Bank(e,c.Root.Vars,c.Root.Floats);
                    case "numhelper":return c.Queue.Count(c.Actor.Seat,I(E(0)));
                    case "numexplod":return c.Body!.Effects.Count(x=>x.Id==I(E(0)));
                    case "ifelse":case "cond":return T(E(0))?E(1):E(2);
                    case "floor":return checked((int)MathF.Floor(F(E(0))));
                    default:throw new ArgumentException("Unproved reached call "+v);
                }
            case "redirect":
                if(Is(a[0],"symbol","root")||Is(a[0],"symbol","parent"))return ReadRoot(a[1],c);
                if(Is(a[0],"call","helper")){
                    Require(I(Number(S(a[0].GetProperty("args")[0],"value")))==40000,"Foreign Helper selector.");
                    var cfg=c.Config();return Bank(a[1],cfg.Vars,cfg.Floats);
                }
                if(Is(a[0],"symbol","enemy")){
                    Require(S(a[1],"kind")=="symbol","Unproved peer accessor.");
                    return S(a[1],"value") switch{"time"=>c.Facts!.PeerTime,"life"=>c.Facts!.PeerLife,"stateno"=>c.Facts!.PeerState,
                        "movetype"=>c.Facts!.PeerMove,"authorname"=>c.Facts!.PeerAuthor,_=>throw new ArgumentException("Unproved peer operand "+S(a[1],"value"))};
                }
                throw new ArgumentException("Unproved source redirect.");
            default:throw new ArgumentException("Unproved reached AST node "+kind);
        }
    }
    private static bool Fires(Row r,Context c)=>r.All.EnumerateArray().All(x=>T(Evaluate(x,c)))&&
        r.Groups.EnumerateArray().Any(g=>g.EnumerateArray().All(x=>T(Evaluate(x,c))));
    internal IReadOnlyList<SourceOrderedActor> Birth(SourceOrderedActorQueue q,SourceOrderedActor root,
        SourceOpeningBank bank,SourceOpeningRootBoundary facts,Func<int,SourceOpeningActorBody> read,
        Action<SourceOpeningActorBody> register)
    {
        Require(root.Slot==0&&q.OwnsSource(root.Seat)&&root.Seat==facts.Seat&&facts.Phase is >=0 and <=2&&facts.RoundsExisted==0
            &&facts.Pal is >=1 and <=12&&facts.Alive&&facts.Facing is -1 or 1&&float.IsFinite(facts.X)&&float.IsFinite(facts.Y),
            "Unproved first-round creator facts.");
        var ctx=new Context(q,root,bank,facts,null,null,read,new(StringComparer.Ordinal));
        var requests=new List<SourceOrderedActor>();
        foreach(var row in _creators){
            if(facts.Hitpause&&row.Params.GetValueOrDefault("ignorehitpause")!="1")continue;
            if(!Fires(row,ctx))continue;
            var p=row.Params;int id=int.Parse(p["id"],CultureInfo.InvariantCulture);
            bool key=p.GetValueOrDefault("keyctrl","0")=="1";
            var child=q.Spawn(root.Id,id,SourceOrderedActorQueue.Idle,key);
            if(child==null)continue;
            requests.Add(child);
            if(OwnsBody(id)){
                string[] pos=p.GetValueOrDefault("pos","0,0").Split(',');
                string type=p.GetValueOrDefault("postype","p1").ToLowerInvariant();
                Require(pos.Length==2&&(type=="p1"||IsMode(id)&&type=="left"&&facts.LeftEdge is float edge&&float.IsFinite(edge)),"Unproved initial Helper coordinates.");
                float px=float.Parse(pos[0],CultureInfo.InvariantCulture),py=float.Parse(pos[1],CultureInfo.InvariantCulture);
                float x=type=="left"?facts.LeftEdge!.Value+px:facts.X+facts.Facing*px,y=type=="left"?py:facts.Y+py;
                register(new(child.Id,child.Seat,child.Source,0,new int[60],new float[40],x,y,type=="left"?1:facts.Facing,[],[]));
            }
        }
        return requests.AsReadOnly();
    }
    internal SourceOpeningBodyReceipt Run(SourceOrderedActorQueue q,SourceOrderedActor actor,
        SourceOpeningBank bank,SourceOpeningActorBody body,SourceOpeningBodyFacts f,Func<int,SourceOpeningActorBody> read,int depth=0)
    {
        Require(depth>=0&&depth<=3,"Unproved reserve transfer depth.");
        Require(OwnsBody(actor.Source)&&actor.Id==body.Id&&actor.Source==body.Source&&actor.Seat==body.Seat&&!actor.Marked&&!body.Retired
            &&f.Phase is >=0 and <=2&&f.Pal is >=1 and <=12&&f.RootAlive&&(f.RootLife==f.RootLifeMax||f.PaymentLinked&&f.RootLife>0&&f.RootLife<f.RootLifeMax)&&f.RootLifeMax>0&&f.PeerLife>0
            &&(f.RootState is (190 or 191 or 192 or 193 or 0)||f.WalkLinked&&f.RootState==20||f.NormalLinked&&SourceOpeningNormalProgram.IsLightState(f.RootState,f.NearNormalLinked,f.KickNormalLinked,f.FarKickLinked,f.HeavyLinked,f.NearHeavyKickLinked,f.FarHeavyKickLinked,f.NearHeavyPunchFirstLinked)||f.PaymentLinked&&f.RootState==5000||f.RecoveryLinked&&f.RootState==5001)&&(f.PeerState is (190 or 191 or 192 or 193 or 0)||f.WalkLinked&&f.PeerState==20||f.NormalLinked&&SourceOpeningNormalProgram.IsLightState(f.PeerState,f.NearNormalLinked,f.KickNormalLinked,f.FarKickLinked,f.HeavyLinked,f.NearHeavyKickLinked,f.FarHeavyKickLinked,f.NearHeavyPunchFirstLinked)||f.PaymentLinked&&f.PeerState==5000||f.RecoveryLinked&&f.PeerState==5001)
            &&(f.RootMove=="I"||f.NormalLinked&&f.RootMove=="A"||f.PaymentLinked&&f.RootMove=="H")&&f.RootType=="S"&&(f.PeerMove=="I"||f.NormalLinked&&f.PeerMove=="A"||f.PaymentLinked&&f.PeerMove=="H")&&f.PeerTime>=0&&float.IsFinite(f.RootX)&&float.IsFinite(f.PeerX)
            &&bank.Vars[59] is 0 or -1,"Unproved quiet helper body domain.");
        if(actor.Source==7530)Require(_win!=null&&bank.Vars[40]==0&&ValidEffects(body)&&f.Phase==2,"Unproved active MAX HUD body.");
        if(actor.Source==8100)return (_win??throw new ArgumentException("Unlinked win observer body.")).Run(q,actor,bank,body,f);
        var cmd=f.Commands.ToHashSet(StringComparer.Ordinal);
        Require(cmd.Count==f.Commands.Count&&cmd.IsSubsetOf(actor.Source==7600?_menuCommands:actor.Source==99999?_commandNames:new HashSet<string>()),
            "Unlinked named command fact.");
        var ctx=new Context(q,actor,bank,null,f,body,read,cmd);var rows=_bodies[body.AuthoredState??actor.Source].Rows;
        var fired=new List<int>();var spent=body.Spent.ToHashSet();bool destroy=false;int? transfer=null;
        bool mode=IsMode(actor.Source);
        var denied=f.DeniedModeBirthSites??Array.Empty<int>();
        var deny=denied.ToHashSet();var requests=new List<SourceOpeningModeRequest>();
        Require(mode?f.RootPower is >=0 and <=3000&&bank.Vars[37] is 0 or 1&&bank.Vars[40] is 0 or 1
            &&bank.Floats[9] is >=0 and <=3000&&deny.Count==denied.Count&&deny.All(i=>rows.Any(r=>r.Site==i&&r.Kind=="explod"&&
                r.Params["postype"].Equals(actor.Seat==0?"left":"right",StringComparison.OrdinalIgnoreCase)))
            :denied.Count==0,"Unproved mode body boundary.");
        foreach(var row in rows){
            if(spent.Contains(row.Site)||!Fires(row,ctx))continue;
            if(row.Kind=="changestate"){Require(_payment&&f.PaymentLinked&&actor.Source==9900&&(body.AuthoredState==null&&row.Site is 54 or 55||_continuation&&body.AuthoredState!=null&&row.Site is 12 or 13 or 14),"Unproved reserve transfer.");transfer=int.Parse(row.Params["value"],CultureInfo.InvariantCulture);fired.Add(row.Site);break;}
            var e=row.Effect;Require(e.ValueKind==JsonValueKind.Object,"Unproved reached body site "+actor.Source+"/"+row.Site+" "+row.Kind);
            fired.Add(row.Site);
            if(row.Params.GetValueOrDefault("persistent","1")=="0")spent.Add(row.Site);
            switch(row.Kind){
                case "varset":case "varadd":case "parentvarset":case "parentvaradd":
                    int slot=N(e,"slot");bool fl=e.GetProperty("float").GetBoolean(),parent=row.Kind.StartsWith("parent"),add=row.Kind.EndsWith("add");
                    var val=Evaluate(e.GetProperty("value"),ctx);
                    if(fl){
                        float[] arr=parent?bank.Floats:ctx.Body!.Floats;
                        Require(slot>=0&&slot<arr.Length,"Unproved float write slot.");
                        arr[slot]=add?arr[slot]+F(val):F(val);Require(float.IsFinite(arr[slot]),"Nonfinite body write.");
                    }else{
                        int[] arr=parent?bank.Vars:ctx.Body!.Vars;
                        Require(slot>=0&&slot<arr.Length&&slot!=59,"Unproved integer write slot.");
                        arr[slot]=add?checked(arr[slot]+I(val)):I(val);
                    }
                    break;
                case "posset":case "posadd":
                    var current=ctx.Body!;float x=current.X,y=current.Y;bool delta=row.Kind=="posadd";
                    if(e.TryGetProperty("x",out var ex))x=delta?x+F(Evaluate(ex,ctx))*current.Facing:F(Evaluate(ex,ctx));
                    if(e.TryGetProperty("y",out var ey))y=delta?y+F(Evaluate(ey,ctx)):F(Evaluate(ey,ctx));
                    ctx.Body=current with {X=x,Y=y};break;
                case "turn":ctx.Body=ctx.Body! with {Facing=-ctx.Body!.Facing};break;
                case "explod":
                    int eid=I(Evaluate(e.GetProperty("id"),ctx)),animation=I(Evaluate(e.GetProperty("animation"),ctx));
                    Require(eid>=0&&animation>=0,"Unproved logical effect ID.");
                    if(mode){
                        var sc=e.GetProperty("scale");var pos=e.GetProperty("position");
                        float sx=F(Evaluate(sc[0],ctx)),sy=F(Evaluate(sc[1],ctx)),px=F(Evaluate(pos[0],ctx)),py=F(Evaluate(pos[1],ctx));
                        string type=row.Params["postype"].ToLowerInvariant();
                        Require(type==(actor.Seat==0?"left":"right")&&!ctx.Body!.Effects.Any(x=>x.Id==eid),"Foreign or duplicate HUD birth.");
                        bool success=!deny.Remove(row.Site);int facing=int.Parse(row.Params.GetValueOrDefault("facing","1"),CultureInfo.InvariantCulture);
                        requests.Add(new(row.Site,row.Kind,eid,animation,sx,sy,px,py,type,facing,success));
                        if(success)ctx.Body=ctx.Body! with {Effects=[..ctx.Body!.Effects,new SourceOpeningEffect(eid,animation,row.Site,sx,sy)]};
                    }else ctx.Body=ctx.Body! with {Effects=[..ctx.Body!.Effects,new SourceOpeningEffect(eid,animation)]};break;
                case "modifyexplod":
                    Require(mode,"Unproved effect modification.");
                    int mid=I(Evaluate(e.GetProperty("id"),ctx));var scale=e.GetProperty("scale");
                    float mx=F(Evaluate(scale[0],ctx)),my=F(Evaluate(scale[1],ctx));
                    bool modified=ctx.Body!.Effects.Any(x=>x.Id==mid);
                    ctx.Body=ctx.Body! with {Effects=ctx.Body!.Effects.Select(x=>x.Id==mid?x with {ScaleX=mx,ScaleY=my}:x).ToArray()};
                    requests.Add(new(row.Site,row.Kind,mid,null,mx,my,null,null,null,0,modified));break;
                case "removeexplod":
                    int remove=I(Evaluate(e.GetProperty("id"),ctx));
                    if(mode)requests.Add(new(row.Site,row.Kind,remove,null,null,null,null,null,null,0,ctx.Body!.Effects.Any(x=>remove==-1||x.Id==remove)));
                    ctx.Body=ctx.Body! with {Effects=ctx.Body!.Effects.Where(x=>!(mode&&remove==-1)&&x.Id!=remove).ToArray()};break;
                case "destroyself":
                    Require(actor.Source==7600&&row.Site==28||actor.Source==7510&&row.Site==11&&ctx.Body!.Effects.Length==0,"Unproved body retirement.");
                    destroy=true;break;
                case "assertspecial":case "nothitby":case "ctrlset":case "playsnd":
                    // The source request itself is recorded by site. This
                    // logical opening domain does not render/play/apply hitboxes.
                    break;
                default:throw new ArgumentException("Unproved body effect "+row.Kind);
            }
            if(destroy)break;
        }
        int[]? nested=null;
        if(transfer is int to){
            if(_continuation&&body.AuthoredState!=null){
                Require(to is 9900 or 9901 or 9902&&!destroy,"Unproved reserve reentrant destination.");
                var start=ctx.Body! with{Time=0,AuthoredState=to==9900?null:to,Spent=[]};
                var next=Run(q,actor,bank,start,f,read,depth+1);
                return new(actor.Id,actor.Source,body.Time,rows.Length,fired.ToArray(),next.DestroyRequested,next.After,next.RootAfter,null,next.Fired.Concat(next.NestedFired??[]).ToArray());
            }
            Require(to is 9901 or 9902&&!destroy&&body.AuthoredState==null,"Unproved reserve successor entry.");
            var nrows=_bodies[to].Rows;ctx.Body=ctx.Body! with{Time=0,AuthoredState=to};spent.Clear();var nf=new List<int>();
            foreach(var row in nrows){
                if(!Fires(row,ctx))continue;nf.Add(row.Site);var e=row.Effect;
                switch(row.Kind){
                    case "removeexplod":int rm=I(Evaluate(e.GetProperty("id"),ctx));ctx.Body=ctx.Body! with{Effects=ctx.Body!.Effects.Where(x=>x.Id!=rm).ToArray()};break;
                    case "explod":int eid=I(Evaluate(e.GetProperty("id"),ctx)),an=I(Evaluate(e.GetProperty("animation"),ctx));ctx.Body=ctx.Body! with{Effects=[..ctx.Body!.Effects,new SourceOpeningEffect(eid,an)]};break;
                    case "varset":int slot=N(e,"slot");Require(!e.GetProperty("float").GetBoolean()&&slot>=0&&slot<60&&slot!=59,"Unproved reserve entry bank write");ctx.Body!.Vars[slot]=I(Evaluate(e.GetProperty("value"),ctx));break;
                    default:throw new ArgumentException("Unlinked reserve successor controller "+row.Site);
                }
            }
            nested=nf.ToArray();
        }
        var after=ctx.Body! with {Time=transfer==null?checked(body.Time+1):1,Spent=spent.Order().ToArray(),Retired=destroy};
        Require(deny.Count==0&&ValidEffects(after),"Unobserved allocation denial or invalid mode effects.");
        return new(actor.Id,actor.Source,body.Time,rows.Length,fired.ToArray(),destroy,after,bank,mode?requests.ToArray():null,nested);
    }
}
