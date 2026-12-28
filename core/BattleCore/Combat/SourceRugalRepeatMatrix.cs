using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceRugalOwnedSession
{
    public static SourceRugalOwnedSession ParseWideRepeatMatrix(byte[] global,byte[] slice,byte[] ids,byte[] motion,byte[] horizontal,
        byte[] normals,byte[] geometry,byte[] peer,byte[] crouch,byte[] idle,byte[] reactionGeometry,byte[] trip)
    {
        var p=ParseWideRepeatedNormal(global,slice,ids,motion,horizontal,normals,geometry,peer,crouch,idle,reactionGeometry,trip);
        p._wideRepeatMatrix=true;return p;
    }
    private static bool IsMatrixAttack(InputBits raw)=>(raw&~InputBits.Down) is InputBits.LightPunch or InputBits.HeavyPunch or InputBits.LightKick or InputBits.HeavyKick;
    private sealed record MatrixPath(int Tick,int AttackElement,int ReceiverElement);
    private static MatrixPath RequireMatrixPath(int first,SourceRugalNormalSetFrame cursor)
    {
        int second=cursor.OriginalState;bool down=first>=400;
        InputBits button=second switch{200 or 400=>InputBits.LightPunch,210 or 410=>InputBits.HeavyPunch,220 or 420=>InputBits.LightKick,_=>InputBits.None};
        if(button==InputBits.None||cursor.Raw!=(button|(down?InputBits.Down:0))||(second>=400)!=down)
            throw new ArgumentException("Unproved original physical matrix path.");
        return (first,second) switch
        {
        (200,200)=>new(7,4,3),
        (200,210)=>new(20,8,4),
        (200,220)=>new(8,4,3),
        (205,200)=>new(7,4,3),
        (205,210)=>new(18,7,4),
        (205,220)=>new(8,4,3),
        (210,200)=>new(7,4,4),
        (210,210)=>new(20,8,5),
        (215,200)=>new(7,4,3),
        (215,210)=>new(20,8,4),
        (220,200)=>new(7,4,3),
        (220,210)=>new(20,8,4),
        (220,220)=>new(8,4,3),
        (225,200)=>new(7,4,3),
        (225,210)=>new(18,7,4),
        (225,220)=>new(8,4,3),
        (230,210)=>new(20,8,5),
        (235,210)=>new(20,8,4),
        (400,400)=>new(4,2,3),
        (400,410)=>new(10,5,3),
        (400,420)=>new(5,2,3),
        (420,400)=>new(4,2,3),
        (420,410)=>new(10,5,3),
        (420,420)=>new(5,2,3),
        (430,410)=>new(10,5,3),
        (430,420)=>new(5,2,3),
            _=>throw new ArgumentException("Unproved independent matrix pair.")
        };
    }
    private static void RequireMatrixEntry(SourceRugalOwnedFrame e)
    {
        var t=e.WideNormalSet;
        if(t is not{RepeatMatrix:true,RepeatOwned:true,Unified:true,Continuous:true,Repeat:null,Tail:{Ticks:16,WakeBody:0,WakeThrow:0},Cursor:{Returned:true}}||!HasContinuousTerminal(t)||
           e.Motion.State!=(t.Cursor.OriginalState>=400?11:0)||e.Motion.VelocityX!=0||e.Global.Command.Frame>500||TerminalObservation(t).Seen.Life<=100)
            throw new ArgumentException("Unproved initial matrix source scope.");
        float initial=t.Cursor.OriginalState switch{200 or 210 or 220=>70,230=>60,205 or 215 or 225 or 235 or 400 or 410 or 420 or 430=>40,_=>0};
        if(t.Cursor.BodyGap+33!=initial||Float(Gap(e)) is <40 or >380)
            throw new ArgumentException("Unproved matrix original separation.");
    }
}
