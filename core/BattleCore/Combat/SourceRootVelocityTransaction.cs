namespace NewKOF.BattleCore.Combat;

/// <summary>Own-root signed local velocities shared across -3/-2/-1 until positive StateDef.</summary>
internal sealed class SourceRootVelocityTransaction(float x,float y,(float X,float Y)? peer)
{
    internal (float X,float Y) Current {get;private set;}=(x,y);
    internal float? Read(string key)=>key switch
    {
        "vel x"=>Current.X,"vel y"=>Current.Y,
        "enemy(0),vel x" or "enemynear(0),vel x"=>peer?.X,
        "enemy(0),vel y" or "enemynear(0),vel y"=>peer?.Y,
        _=>null
    };
    internal void Write(string kind,string axis,float value)
    {
        float previous=axis=="x"?Current.X:Current.Y;
        float next=kind switch{"velset-root"=>value,"veladd-root"=>previous+value,"velmul-root"=>previous*value,
            _=>throw new InvalidOperationException("Unknown ordered velocity operation.")};
        if(!float.IsFinite(next))throw new InvalidOperationException("Nonfinite root velocity write.");
        Current=axis=="x"?(next,Current.Y):(Current.X,next);
    }
}
