using NewKOF.BattleCore.Input;

namespace NewKOF.BattleCore.State;

// Physical edges for the paired kick commands. The released button is
// independent of the last normal, which can be the source of a cancel.
public sealed record SourceBackCommand(int Progress=0,int Start=-1,int Edge=-1,
    InputBits Button=0,int Buffer=0);

public sealed record SourceCaptureReceipt(int Entry,int Origin,int Activation=-1,int Acquired=-1,
    int Paid=-1,int Damage=0,int Released=-1,int Returned=-1,int Width=0,int Effect=-1,
    int Edge=-1,InputBits Button=0,uint OriginX=0);

public sealed record SourceCaptureFrame(string Owner,SourceBackCommand Input)
{
    public SourceCaptureReceipt? Receipt {get;init;}
    public int BorrowedTicks {get;init;}
    public int Landing {get;init;}=-1;
    public int ThrowImmune {get;init;}
    public uint FallDefense {get;init;}=0x3f800000;
    public int HelperAllowance {get;init;}
}
