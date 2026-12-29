using NewKOF.BattleCore.Numerics;
namespace NewKOF.BattleCore.State;

/// <summary>Authoritative source world coordinates and velocity. Fixed space is its rounded native projection.</summary>
public readonly record struct SourceObjectFloatMotion(uint X,uint Y,uint VelocityX,uint VelocityY)
{
    internal static SourceObjectFloatMotion From(SourceObjectSpace p)=>new(SourceFloat32.FromFixed(p.X),SourceFloat32.FromFixed(p.Y),SourceFloat32.FromFixed(p.VelocityX),SourceFloat32.FromFixed(p.VelocityY));
    internal SourceObjectSpace Project()=>new(SourceFloat32.Project(X),SourceFloat32.Project(Y),SourceFloat32.Project(VelocityX),SourceFloat32.Project(VelocityY));
    internal void Validate()
    {
        SourceFloat32.Bound(X,0x49742400);SourceFloat32.Bound(Y,0x49742400); // 1,000,000 source units
        SourceFloat32.Bound(VelocityX,0x43800000);SourceFloat32.Bound(VelocityY,0x43800000); // 256 per tick
    }
}
