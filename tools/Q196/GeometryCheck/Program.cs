using NewKOF.BattleCore.Combat;
using System.Security.Cryptography;
using System.Text.Json;

var product=File.ReadAllBytes(args[0]);
var geometry=SourceCrouchGeometry.Parse(product,SourceCrouchGeometry.Fingerprint);
int checks=0,frames=0,overlaps=0,hits=0,guards=0,noContact=0,rects=0,terminal=0;
void Eq<T>(T a,T b,string why){if(!EqualityComparer<T>.Default.Equals(a,b))throw new Exception($"{why}: expected {b}, got {a}");checks++;}
void Refuse(Action a,string why){try{a();}catch(ArgumentException){checks++;return;}throw new Exception("Accepted "+why);}
Eq(geometry.Probe(400,0,0,0,1,-1,0,0,30,0).Overlap,false,"before actual attack box");
Eq(geometry.Probe(400,3,0,0,1,-1,0,0,30,0).Overlap,true,"near synthetic geometric overlap");
Eq(geometry.Probe(400,3,0,0,-1,1,0,0,-30,0).Overlap,true,"mirrored synthetic overlap");
Eq(geometry.Probe(400,3,0,0,1,-1,0,0,300,0).Overlap,false,"far synthetic geometry");
Refuse(()=>geometry.Probe(400,-1,0,0,1,-1,0,0,0,0),"negative attack clock");
Refuse(()=>geometry.Probe(400,100,0,0,1,-1,0,0,0,0),"unknown clock");
Refuse(()=>geometry.Probe(400,3,0,100,1,-1,0,0,0,0),"unknown receiver element");
Refuse(()=>geometry.Probe(400,3,200,0,1,-1,0,0,0,0),"foreign receiver action");
Refuse(()=>geometry.Probe(400,3,0,0,0,-1,0,0,0,0),"unknown facing");
Refuse(()=>geometry.Probe(400,3,0,0,1,-1,float.NaN,0,0,0),"nonfinite origin");
var modified=(byte[])product.Clone();modified[^2]^=1;
Refuse(()=>SourceCrouchGeometry.Parse(modified,SourceCrouchGeometry.Fingerprint),"foreign geometry product");
if(args.Length==5)
{
    var selector=SourceCrouchNormalSelector.Parse(File.ReadAllBytes(args[1]),SourceCrouchNormalSelector.Fingerprint);
    var body=SourceGroundNormalBodyProgram.ParseCrouch(File.ReadAllBytes(args[2]),SourceGroundNormalBodyProgram.CrouchFingerprint);
    var posture=SourceAuthoredPostureBodyProgram.Parse(File.ReadAllBytes(args[3]));
    var clock=new SourceCrouchAttackClock(selector,body,new SourceAuthoredPostureHost(posture));
    byte[] bytes=File.ReadAllBytes(args[4]);
    Eq(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),"9572c93f6d7b0d6a5936dce6763b059eaad9b8bd7f25b5c03b9a5b60a637e0f5","exact native geometry projection");
    using var doc=JsonDocument.Parse(bytes);var d=doc.RootElement;
    int N(JsonElement e,string k)=>e.GetProperty(k).GetInt32();string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    bool B(JsonElement e,string k)=>e.GetProperty(k).GetBoolean();
    int[] Ints(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(x=>x.GetInt32()).ToArray();
    uint[] Uints(JsonElement e,string k)=>e.GetProperty(k).EnumerateArray().Select(x=>x.GetUInt32()).ToArray();
    string Bits(IEnumerable<float> arr)=>string.Join(',',arr.Select(BitConverter.SingleToUInt32Bits));
    void BoxEq(SourceCrouchGeometryRect[] box,JsonElement expected,string id)
    {
        Eq(box.Length,expected.GetArrayLength(),id+" box count");
        for(int i=0;i<box.Length;i++){var b=box[i];Eq(Bits([b.Left,b.Top,b.Right,b.Bottom]),Bits(expected[i].EnumerateArray().Select(n=>n.GetSingle())),id+" source rectangle "+i);rects++;}
    }
    Eq(S(d,"nativeDigest"),"2a8db25523aee4b7ee8008b3ebe0e7aee92f2ddae67f97511ee12b5fbb6528d1","authentic native matrix");
    Eq(S(d,"parentEpoch"),"601891100ec7d3b901294c8bfe8c93f78c02199deb16ff47316f837c6625a9ca","authentic epoch projection");
    foreach(var epoch in d.GetProperty("epochs").EnumerateArray())
    {
        var e=epoch.GetProperty("entry");
        var facts=new SourceCrouchSelectorFacts(N(e,"state"),S(e,"type"),B(e,"control"),N(e,"roundState"),N(e,"var59"),N(e,"var2"),B(e,"hitpause"),B(e,"prefixAccepted"),
            e.GetProperty("commands").EnumerateArray().Select(x=>x.GetString()!).ToArray(),e.GetProperty("helperBank").ValueKind==JsonValueKind.Null?null:Ints(e,"helperBank"));
        SourceCrouchAttackCursor? cursor=clock.Begin(facts,N(e,"facing"));
        foreach(var frame in epoch.GetProperty("frames").EnumerateArray())
        {
            var c=frame.GetProperty("native");var g=frame.GetProperty("geometry");string id=$"{S(c,"route")}:{N(c,"seat")}:{N(c,"tick")}";
            if(cursor==null)throw new Exception(id+" missing actual attack clock");
            var ext=new SourceCrouchAttackExternal(N(c,"seed"),new SourceOpeningBank(Ints(c,"vars"),Uints(c,"fvarBits").Select(BitConverter.UInt32BitsToSingle).ToArray()),
                0,N(c,"roundState"),S(c,"peerMove"),B(c,"hitpause"),N(c,"contact"),N(c,"hit"),N(c,"guarded"),N(c,"reversed"));
            var step=clock.Step(cursor,ext);
            if(g.ValueKind==JsonValueKind.Null)
            {
                Eq(step.Attack,null,id+" actual return");terminal++;
            }
            else
            {
                Eq(step.Body.Anim,N(g,"attackAnim"),id+" owned displayed animation");
                var ap=Uints(g,"attackPos").Select(BitConverter.UInt32BitsToSingle).ToArray();
                var pp=Uints(g,"peerPos").Select(BitConverter.UInt32BitsToSingle).ToArray();
                var r=geometry.Probe(step.Body.Anim,step.Body.Air,N(g,"peerAnim"),N(g,"peerDraw"),N(g,"attackFace"),N(g,"peerFace"),ap[0],ap[1],pp[0],pp[1]);
                Eq(r.AttackDraw,N(g,"attackDraw"),id+" internally selected displayed frame");
                BoxEq(r.AttackLocal,g.GetProperty("attackBoxes"),id+" attack");
                BoxEq(r.OwnHurt,g.GetProperty("ownHurt"),id+" own hurt");
                BoxEq(r.PeerHurt,g.GetProperty("peerHurt"),id+" peer hurt");
                var want=g.GetProperty("overlap");
                Eq(r.Overlap,want[0].GetBoolean(),id+" native-rectangle overlap");
                Eq(r.OverlapX,want[1].GetUInt32(),id+" overlap binary32 x");Eq(r.OverlapY,want[2].GetUInt32(),id+" overlap binary32 y");
                int outcome=N(g,"nativeResult");
                if(outcome!=0)Eq(r.Overlap,true,id+" native real contact has geometry");
                if(outcome==1)hits++;if(outcome==2)guards++;
                if(r.Overlap){overlaps++;if(outcome==0)noContact++;}
                frames++;
            }
            cursor=step.Attack;
        }
        Eq(cursor,null,"actual epoch ends");
    }
    Eq(frames,1016,"native geometry frames");Eq(terminal,32,"real return exclusions");
    Eq(hits,12,"native actual hits");Eq(guards,12,"native actual guards");Eq(overlaps,376,"raw geometric overlaps");Eq(noContact,352,"unsettled geometric overlaps");
}
Console.WriteLine(JsonSerializer.Serialize(new{checks,frames,overlaps,hits,guards,noContact,rects,terminal,geometryOnly=true,settlement=false}));
