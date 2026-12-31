using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

// Post-contact origin supplied by a future authoritative collision host.
// This isolated program does not admit the preceding physical command, nor
// execute the receiver's native common hit/landing state after interruption.
public sealed record SourceBoundCaptureRoot(uint IssuerX,uint IssuerY,uint ReceiverX,uint ReceiverY,int IssuerFacing,int ReceiverFacing,int PriorReceiverAnimation,int ReceiverLife);
public sealed record SourceBoundCaptureCursor(string Identity,SourceBoundCaptureRoot Root,int Age,uint IssuerX,uint IssuerY,uint ReceiverX,uint ReceiverY,
    BorrowedBodyPeerCursor Body,int LastBindLine,bool Interrupted,int Damage);

public sealed class SourceBoundCaptureProgram
{
    private readonly string _identity;
    private readonly SourceBorrowedBody _body;
    private readonly JsonElement[] _frames;
    private readonly int _owner,_borrowed,_contactAge,_attack,_defense;
    private static uint B(float f)=>BitConverter.SingleToUInt32Bits(f);
    private static float F(uint b)=>BitConverter.UInt32BitsToSingle(b);
    private static uint Add(uint a,float b)=>SourceFloat32.Add(a,B(b));
    private static int I(JsonElement e,string k)=>e.GetProperty(k).GetInt32();
    private static string S(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    private static void Need(bool ok,string reason){if(!ok)throw new ArgumentException(reason);}
    private static bool Inside(uint x)=>SourceFloat32.Finite(x)&&F(x) is >=-160 and <=160;

    private SourceBoundCaptureProgram(JsonElement row,SourceBorrowedBody body,string identity)
    {
        _identity=identity;_body=body;_owner=I(row,"owner");_borrowed=I(row,"borrowed");_contactAge=I(row,"contactAge");
        _attack=I(row,"attack");_defense=I(row,"defense");
        _frames=row.GetProperty("frames").EnumerateArray().Select(f=>f.Clone()).ToArray();
        Need(_owner>=0&&_borrowed>=0&&_attack>0&&_attack<=10000&&_defense>0&&_defense<=10000&&
            _contactAge is >=0 and <600&&_frames.Length==_contactAge+1&&_frames.Select(f=>I(f,"age")).SequenceEqual(Enumerable.Range(0,_frames.Length)),"Invalid capture schedule.");
    }
    public static SourceBoundCaptureProgram Parse(byte[] product,string expectedDigest,byte[] body,string expectedBodyDigest)
    {
        Need(Convert.ToHexString(SHA256.HashData(product)).Equals(expectedDigest,StringComparison.OrdinalIgnoreCase),"Capture program source identity mismatch.");
        using var doc=JsonDocument.Parse(product);var row=doc.RootElement;
        using var b=JsonDocument.Parse(body);var source=b.RootElement;
        Need(S(row,"schema")=="source-bound-capture-v1"&&S(row,"sourceBody").Equals(expectedBodyDigest,StringComparison.OrdinalIgnoreCase)&&
             S(source,"schema")=="borrowed-body-v2"&&S(row,"issuer")==S(source,"issuer")&&S(row,"receiver")==S(source,"receiver")&&I(row,"borrowed")==I(source,"entry"),"Capture and borrowed body sources disagree.");
        return new(row,SourceBorrowedBody.Parse(body,expectedBodyDigest),expectedDigest.ToUpperInvariant());
    }
    public SourceBoundCaptureCursor Start(SourceBoundCaptureRoot root)
    {
        ArgumentNullException.ThrowIfNull(root);
        Need(root.IssuerFacing is -1 or 1&&root.ReceiverFacing==-root.IssuerFacing&&Inside(root.IssuerX)&&Inside(root.ReceiverX)&&
             SourceFloat32.Finite(root.IssuerY)&&SourceFloat32.Finite(root.ReceiverY)&&F(root.IssuerY)==0&&root.ReceiverLife>0,"Unproved capture origin.");
        var body=_body.EnterPeer(root.ReceiverX,root.ReceiverY,root.ReceiverFacing,root.PriorReceiverAnimation,0,true,0,0);
        Need(body.Body.State==_borrowed,"Wrong borrowed entry.");
        return new(_identity,root,0,root.IssuerX,root.IssuerY,root.ReceiverX,root.ReceiverY,body,-1,false,0);
    }
    internal SourceBoundCaptureCursor ResolveInterruption(SourceBoundCaptureRoot root)
    {
        var cursor=Start(root);
        while(!cursor.Interrupted)cursor=Advance(cursor);
        return cursor;
    }
    public SourceBoundCaptureCursor Step(SourceBoundCaptureCursor c)
    {
        ArgumentNullException.ThrowIfNull(c);
        Need(c.Identity==_identity&&!c.Interrupted&&c.Age>=0&&c.Age<=_contactAge,"Invalid capture cursor.");
        var expected=Start(c.Root);
        for(int i=0;i<c.Age;i++){Need(!expected.Interrupted,"Capture crosses ordinary hit.");expected=Advance(expected);}
        Need(expected==c,"Capture replay mismatch.");return Advance(c);
    }
    private static (float Left,float Top,float Right,float Bottom) Box(JsonElement raw,uint x,uint y,int facing)
    {
        Need(raw.GetArrayLength()==4,"Invalid AIR rectangle.");
        int a=raw[0].GetInt32(),b=raw[1].GetInt32(),c=raw[2].GetInt32(),d=raw[3].GetInt32();
        Need(a<=c&&b<=d,"Inverted AIR rectangle.");
        return (F(Add(x,facing==1?a:-c)),F(Add(y,b)),F(Add(x,facing==1?c:-a)),F(Add(y,d)));
    }
    private static bool Intersects(JsonElement frame,SourceBoundCaptureCursor c)
    {
        foreach(var strike in frame.GetProperty("strike").EnumerateArray())
        foreach(var hurt in frame.GetProperty("hurt").EnumerateArray())
        {
            var a=Box(strike,c.IssuerX,c.IssuerY,c.Root.IssuerFacing);var b=Box(hurt,c.ReceiverX,c.ReceiverY,c.Root.ReceiverFacing);
            if(MathF.Min(a.Right,b.Right)>=MathF.Max(a.Left,b.Left)&&MathF.Min(a.Bottom,b.Bottom)>=MathF.Max(a.Top,b.Top))return true;
        }
        return false;
    }
    private SourceBoundCaptureCursor Advance(SourceBoundCaptureCursor c)
    {
        var frame=_frames[c.Age];int? bindX=null,bindY=null,damage=null;int line=-1;
        foreach(var op in frame.GetProperty("ops").EnumerateArray())
        {
            switch(S(op,"kind"))
            {
                case "posadd":
                    var delta=op.GetProperty("pos");c=c with{IssuerX=Add(c.IssuerX,delta[0].GetInt32()*c.Root.IssuerFacing),IssuerY=Add(c.IssuerY,delta[1].GetInt32())};break;
                case "targetbind":
                    var pos=op.GetProperty("pos");bindX=pos[0].GetInt32();bindY=pos[1].GetInt32();line=I(op,"line");break;
                case "hitdef":Need(damage==null,"Repeated capture HitDef.");damage=I(op,"damage");break;
                default:throw new ArgumentException("Unlinked capture effect.");
            }
        }
        Need(bindX.HasValue&&bindY.HasValue&&Inside(c.IssuerX)&&F(c.IssuerY)==0,"Unproved bound pose.");
        uint rx=Add(c.IssuerX,bindX.GetValueOrDefault()*c.Root.IssuerFacing),ry=Add(c.IssuerY,bindY.GetValueOrDefault());
        Need(Inside(rx)&&SourceFloat32.Finite(ry),"Unproved stage-bound correction.");
        var body=_body.AdvancePeerAuthenticated(c.Body,_owner);
        Need(!body.Body.Returned&&body.Body.State==_borrowed&&body.Body.ScreenBound==new BorrowedBodyScreenBound(true,true,false)&&body.Body.Mask==0,
             "Unproved capture receiver policy.");
        c=c with{ReceiverX=rx,ReceiverY=ry,LastBindLine=line,Body=body};
        if(damage.HasValue)
        {
            Need(c.Age==_contactAge&&damage.Value>0&&Intersects(frame,c),"Unproved ordinary hit overlap in capture.");
            // Only the original, unmodified root multipliers in this proof.
            int debit=checked((int)Math.Round(Math.Max(1d,(double)damage.Value*_attack/_defense),MidpointRounding.AwayFromZero));
            Need(debit<c.Root.ReceiverLife,"Unproved lethal capture interruption.");
            return c with{Age=c.Age+1,Interrupted=true,Damage=debit};
        }
        Need(c.Age<_contactAge,"Missing interrupted capture HitDef.");return c with{Age=c.Age+1};
    }
}
