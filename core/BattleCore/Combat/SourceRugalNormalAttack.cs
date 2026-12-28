using System.Security.Cryptography;
using System.Text.Json;
namespace NewKOF.BattleCore.Combat;

public sealed record SourceRugalHitReceipt(int Damage,int SoundGroup,int SoundSample,int HitPower,int GuardPower,int GivePower,int GiveGuardPower);
public sealed record SourceRugalSoundReceipt(int Group,int Sample);
public sealed record SourceRugalNormalReceipt(bool Entered,bool Returned,SourceRugalHitReceipt? Hit,IReadOnlyList<SourceRugalSoundReceipt> Sounds,int Visits);
internal sealed class SourceRugalNormalAttack
{
    internal const string Digest="28cc347919f0dd19e48b694cb1a91c4587ede211a0587598d5a9a0fb54a43c51";
    private readonly JsonElement _d;
    private readonly SourceRugalContactProgram? _contact;
    internal int State=>_d.GetProperty("routeState").GetInt32();
    internal int Route=>_d.GetProperty("routeOrdinal").GetInt32();
    internal int[] Durations{get;}
    internal int Duration=>Durations.Sum();
    internal JsonElement Controllers=>_d.GetProperty("controllers");
    internal SourceRugalNormalAttack(byte[] bytes,SourceRugalContactProgram? contact=null)
    {
        if(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()!=Digest)
            throw new ArgumentException("Unproved Rugal normal source.");
        using var d=JsonDocument.Parse(bytes);_d=d.RootElement.Clone();_contact=contact;
        Durations=_d.GetProperty("durations").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
    }
    internal float BodyGap(float gap,bool mirror)=>gap-_d.GetProperty("peers")[0].GetProperty("front").GetInt32()-
        _d.GetProperty("peers")[mirror?0:1].GetProperty("front").GetInt32();
    internal void RequireMiss(float gap,bool mirror)
    {
        if(_contact!=null){_contact.Admit(gap,mirror);return;}
        if(gap<=_d.GetProperty("reach").GetInt32()+_d.GetProperty("peers")[mirror?0:1].GetProperty("hurtReach").GetInt32())
            throw new ArgumentException("Unproved normal contact envelope.");
    }
}
