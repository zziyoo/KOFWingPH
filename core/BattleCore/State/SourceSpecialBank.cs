using System.Text.Json.Serialization;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Combat;

namespace NewKOF.BattleCore.State;

public sealed record SourceSpecialCommand(InputBits Raw=0,int Progress=0,int Started=-1,int Edge=-1,int Buffer=0)
{
    [JsonIgnore] public bool Recognized=>Buffer>0;
}

public readonly record struct SourceSpecialContact(int Frame,int Site,int Tick,bool Guarded);

// Unlike a single-hit normal the same controller may refresh a HitDef on
// several elements. Receipts are keyed by activation, not just source line.
public sealed record SourceSpecialAttack(int Entry,int Origin,IReadOnlyList<SourceSpecialContact> Contacts,
    int Site=0,int Activated=-1,bool Available=false,int HitAdd=0,int Released=-1,int Explod=-1,int Width=0)
{
    public IReadOnlyList<SourceSpecialContact> Contacts {get;init;}=Array.AsReadOnly(Contacts.ToArray());
}

public sealed record SourceSpecialBank(string Owner,int Seat,int StateOwner,int AirOwner,SourceSpecialCommand Command)
{
    public SourceTargetRelation? Relation {get;init;}
    [JsonIgnore] public int Target=>Relation?.TargetSeat??-1;
    public SourceSpecialAttack? Attack {get;init;}
    public SourceLiveRecoveryFrame? Recovery {get;init;}
    public uint PositionY {get;init;}
    public uint VelocityY {get;init;}
    public int BindX {get;init;}
    public int BindY {get;init;}
    public bool Bound {get;init;}
    public int Shake {get;init;}
    public int Hit {get;init;}=-1;
    public int GuardSite {get;init;}
    public int AllImmune {get;init;}
}
