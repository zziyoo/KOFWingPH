using System.Security.Cryptography;
using System.Text.Json;

namespace NewKOF.BattleCore.Combat;

/// <summary>Owned hidden helper presentation/bind requests. These describe
/// the last source body result, not a native renderer or a live target bind.</summary>
public sealed record SourceOpeningWinObserverState(int Animation,int Air,int? LastBindRoot,int LastBindTime,bool NoShadow,bool Invisible);

/// <summary>Actual selected private 8100 source body, admitted only for the
/// living quiet source mirror. WinKO's destination 8101 is not linked.</summary>
public sealed class SourceOpeningWinObserverProgram
{
    public const string Fingerprint="811ba8f5738d0b147fa54f98722b3dbafed8510771ed081b8e6efb1ca150667c";
    private readonly JsonElement[] _rows;
    private SourceOpeningWinObserverProgram(JsonElement[] rows,JsonElement[] hud){_rows=rows;HudRows=hud;}
    internal JsonElement[] HudRows {get;}
    private static void Need(bool ok,string why)=>SourceOrderedActorQueue.Require(ok,why);
    private static string S(JsonElement x,string k)=>x.GetProperty(k).GetString()!;
    private static int N(JsonElement x,string k)=>x.GetProperty(k).GetInt32();
    public static SourceOpeningWinObserverProgram Parse(byte[] bytes,string pin)
    {
        Need(pin==Fingerprint&&Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()==pin,"Unreviewed win observer source.");
        using var doc=JsonDocument.Parse(bytes);var d=doc.RootElement;
        Need(N(d,"format")==1&&N(d,"line")==1736&&S(d,"ownerSha256")=="22f0112519e397f129f12318b934822006af10496a3f5c7cb29a159f5c63b9a5"&&S(d,"root")== "e90ccaa2e1e3672a757b90efddb78544a00834da477cddacecd723abf0f3f83e"&&!d.GetProperty("dependencyClosed").GetBoolean()&&!d.GetProperty("finalLinked").GetBoolean(),"Foreign win observer product.");
        var h=d.GetProperty("header");
        Need(S(h,"type")=="A"&&S(h,"movetype")=="I"&&S(h,"physics")=="N"&&S(h,"anim")=="9999"&&S(h,"velset")=="0,0"&&S(h,"poweradd")=="0"&&S(h,"ctrl")=="0"&&S(h,"sprpriority")=="-2"&&d.GetProperty("air").EnumerateArray().Select(a=>a.GetInt32()).SequenceEqual(new[]{1}),"Unproved win observer header/AIR.");
        var rows=d.GetProperty("rows").EnumerateArray().Select(r=>r.Clone()).ToArray();
        Need(rows.Select(x=>N(x,"site")).SequenceEqual(new[]{0,1,2})&&rows.Select(x=>S(x,"kind")).SequenceEqual(new[]{"assertspecial","bindtoroot","changestate"}),"Unproved win observer row order.");
        var creator=d.GetProperty("creator");Need(N(creator,"site")==135&&S(creator,"kind")=="helper","Unproved win observer creator.");
        var hud=d.GetProperty("hud");var hh=hud.GetProperty("header");
        Need(N(hud,"state")==7530&&N(hud,"line")==887&&S(hh,"type")=="A"&&S(hh,"ctrl")=="0"&&S(hh,"anim")=="9999"&&S(hh,"velset")=="0,0"&&S(hh,"movetype")=="I"&&S(hh,"physics")=="N"&&S(hh,"sprpriority")=="10"&&N(hud.GetProperty("creator"),"site")==26,"Unproved quiet MAX HUD header/creator.");
        var hr=hud.GetProperty("rows").EnumerateArray().Select(x=>x.Clone()).ToArray();
        Need(hr.Length==30&&hr.Select(x=>N(x,"site")).SequenceEqual(Enumerable.Range(0,30))&&S(hr[0],"kind")=="varset","Unproved MAX HUD body.");
        return new(rows,hr);
    }
    internal static SourceOpeningActorBody Birth(SourceOrderedActor child,SourceOpeningRootBoundary f)
    {
        Need(child.Source is 8100 or 7530&&child.Seat==f.Seat&&child.Slot>0&&child.Key0==(child.Source==8100)&&f.Phase==2&&f.Y==0,"Unproved source win observer birth.");
        return new(child.Id,child.Seat,child.Source,0,new int[60],new float[40],f.X,child.Source==8100?f.Y:f.Y-9999,f.Facing,[],[],WinObserver:child.Source==8100?new(9999,0,null,0,false,false):null);
    }
    internal static bool Valid(SourceOpeningActorBody b)
    {
        if(b.Source!=8100)return b.WinObserver==null;
        var w=b.WinObserver;
        return w!=null&&w.Animation==9999&&(b.Time==0?w.Air==0&&!w.NoShadow&&!w.Invisible&&w.LastBindRoot==null&&w.LastBindTime==0:
            w.Air==1&&w.NoShadow&&w.Invisible&&w.LastBindRoot is >0&&w.LastBindTime==1)&&b.Vars is {Length:60}&&b.Vars.All(x=>x==0)&&b.Floats is {Length:40}&&b.Floats.All(x=>x==0)&&b.Spent is {Length:0}&&b.Effects is {Length:0}&&!b.Retired&&b.Y==0;
    }
    internal SourceOpeningBodyReceipt Run(SourceOrderedActorQueue q,SourceOrderedActor a,SourceOpeningBank bank,SourceOpeningActorBody b,SourceOpeningBodyFacts f)
    {
        Need(Valid(b)&&a.Id==b.Id&&a.Source==8100&&a.Seat==b.Seat&&a.Key0&&a.Parent==q.Root(a.Seat).Id&&a.Move==SourceOrderedActorQueue.Idle&&a.Var59==0&&f.Phase==2&&
            f.RootAlive&&f.RootLifeMax==1000&&(f.RootLife==1000||f.PaymentLinked&&f.RootLife>0&&f.RootLife<1000)&&(f.PeerLife==1000||f.PaymentLinked&&f.PeerLife>0&&f.PeerLife<1000)&&(f.RootState==0||f.WalkLinked&&f.RootState==20||f.NormalLinked&&SourceOpeningNormalProgram.IsLightState(f.RootState,f.NearNormalLinked,f.KickNormalLinked,f.FarKickLinked,f.HeavyLinked,f.NearHeavyKickLinked,f.FarHeavyKickLinked,f.NearHeavyPunchFirstLinked)||f.PaymentLinked&&f.RootState==5000||f.RecoveryLinked&&f.RootState==5001)&&(f.PeerState==0||f.WalkLinked&&f.PeerState==20||f.NormalLinked&&SourceOpeningNormalProgram.IsLightState(f.PeerState,f.NearNormalLinked,f.KickNormalLinked,f.FarKickLinked,f.HeavyLinked,f.NearHeavyKickLinked,f.FarHeavyKickLinked,f.NearHeavyPunchFirstLinked)||f.PaymentLinked&&f.PeerState==5000||f.RecoveryLinked&&f.PeerState==5001)&&(f.RootMove=="I"||f.NormalLinked&&f.RootMove=="A"||f.PaymentLinked&&f.RootMove=="H")&&(f.PeerMove=="I"||f.NormalLinked&&f.PeerMove=="A"||f.PaymentLinked&&f.PeerMove=="H")&&f.Commands.Count==0&&(b.X==f.RootX||f.WalkLinked),
            "Unproved win observer quiet domain or reached WinKO.");
        var fired=new List<int>();var w=b.WinObserver!;
        foreach(var row in _rows){
            var trigger=row.GetProperty("groups")[0][0];var site=N(row,"site");
            bool fire=S(trigger,"kind") switch{"number"=>S(trigger,"value")=="1","symbol" when S(trigger,"value")=="winko"=>false,_=>throw new ArgumentException("Unproved win observer trigger.")};
            if(!fire)continue;
            var p=row.GetProperty("params").EnumerateArray().ToDictionary(x=>x[0].GetString()!,x=>x[1].GetString()!);
            switch(S(row,"kind")){
                case "assertspecial":Need(p.Count==2&&p["flag"]=="noshadow"&&p["flag2"]=="invisible","Unproved win flags.");w=w with{NoShadow=true,Invisible=true};break;
                case "bindtoroot":Need(p.Count==1&&p["pos"]=="0,0","Unproved win bind offset.");w=w with{LastBindRoot=a.Parent,LastBindTime=1};break;
                default:throw new ArgumentException("WinKO transfer remains unlinked.");
            }
            fired.Add(site);
        }
        // Single-frame AIR repeats. Bound root is stationary in this domain;
        // the one-tick bind request changes no physical position.
        var after=b with{Time=checked(b.Time+1),X=f.WalkLinked?b.X:f.RootX,WinObserver=w with{Air=1}};
        Need(Valid(after),"Unproved committed win observer state.");
        return new(a.Id,a.Source,b.Time,_rows.Length,fired.ToArray(),false,after,bank);
    }
}
