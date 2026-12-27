using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Simulation;

// Finite, non-overlapping AIR clock windows. Each execution binds a single
// already-acquired target for one tick; no move admission or target lookup.
internal sealed record RootBindWindow(int Ordinal,int Start,int End,int X,int Y);
internal sealed record RootBindPosition(int Ordinal,FixedPoint X,FixedPoint Y);

internal sealed class RootBindSchedule
{
    internal const string NormalImageSha256="33E5344D4EC64F10D8BF6215E58441B80FAFC67B90206271E787FB96843901D2";
    private sealed record Image(int Format,bool Hidden,int Issuer,int Receiver,int Duration,RootBindWindow[] Windows);
    private readonly RootBindWindow[] _windows;
    internal int Issuer { get; }
    internal int Receiver { get; }
    internal int Duration { get; }
    internal RootBindSchedule(int issuer,int receiver,int duration,RootBindWindow[] windows)
    {
        if (issuer<0 || receiver<0 || issuer==receiver || duration is <1 or >10000 ||
            windows.Length==0 || windows.Any(w=>w is null||w.Ordinal<0||w.Start<0||w.End<=w.Start||
                w.End>duration||w.X is <short.MinValue or >short.MaxValue||w.Y is <short.MinValue or >short.MaxValue) ||
            windows.Zip(windows.Skip(1),(a,b)=>a.Ordinal>=b.Ordinal||a.End>b.Start).Any(x=>x))
            throw new ArgumentException("Invalid binding instruction order or finite window.");
        Issuer=issuer;Receiver=receiver;Duration=duration;_windows=windows.ToArray();
    }

    // Only a verified compiler image can expose the 800 sub-program. This
    // cannot register it in the roster or extend the 1500 full-image loader.
    internal static RootBindSchedule LinkNormal(ReadOnlySpan<byte> bytes)
    {
        if (Convert.ToHexString(SHA256.HashData(bytes))!=NormalImageSha256)
            throw new InvalidDataException("Recompile the pinned normal throw source.");
        var i=JsonSerializer.Deserialize<Image>(bytes);
        if (i is not {Format:1,Hidden:true,Issuer:810,Receiver:820})
            throw new InvalidDataException("Unexpected binding program.");
        return new(i.Issuer,i.Receiver,i.Duration,i.Windows);
    }

    internal RootBindWindow? At(int state,int receiverState,int tick)
    {
        if (state!=Issuer||receiverState!=Receiver) return null;
        if (tick<0||tick>=Duration) return null;
        return _windows.FirstOrDefault(w=>w.Start<=tick&&tick<w.End);
    }

    internal static RootBindPosition Position(RootBindWindow operation,FixedPoint x,FixedPoint y,int facing)
    {
        if (facing is not (1 or -1)) throw new ArgumentException("Invalid binding direction.");
        return new(operation.Ordinal,x+facing*operation.X,y+operation.Y);
    }
}
