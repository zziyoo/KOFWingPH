using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Numerics;
using NewKOF.BattleCore.State;
namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActualNeutralProgram
{
    internal const string BattleDigest="45C9AC2EB06AD2647AF2073204F4E8AC48D53DF980CB3180C8BDA4FD90AEC5A5";
    private RoundLibrary? _battle;
    internal bool HasBattle=>_battle!=null;

    private sealed class RoundLibrary
    {
        internal readonly string Name,Author,SpriteSha256;
        internal readonly SourceOwnedNormal Normal;
        internal readonly SourceOwnedReceiver Receiver;
        internal readonly SourceOwnedSwitch Switch;
        internal readonly SourceOwnedGuard Guard;
        internal readonly uint StandFriction;
        internal readonly Dictionary<int,int[]> Durations=[];
        internal readonly Dictionary<(int,int,string),JsonElement> Links=[];
        internal RoundLibrary(JsonElement source,JsonElement motion)
        {
            var resources=source.GetProperty("resources");
            Name=resources.GetProperty("name").GetString()!;
            SpriteSha256=resources.GetProperty("spriteSha256").GetString()!;
            Author=resources.GetProperty("author").GetString()!;
            var normal=source.GetProperty("normal");
            Normal=new(normal);
            Receiver=new(source.GetProperty("receiver"));
            Switch=new(source.GetProperty("switch"));
            Guard=new(source.GetProperty("guard"));
            StandFriction=motion.GetProperty("constants").GetProperty("stand.friction").GetUInt32();
            foreach(var table in new[]{source.GetProperty("actions"),motion.GetProperty("animations"),normal.GetProperty("animations")})
                foreach(var action in table.EnumerateArray())
                {
                    int key=action.GetProperty("action").GetInt32();
                    var times=action.GetProperty("durations").EnumerateArray().Select(d=>d.GetInt32()).ToArray();
                    if(!Durations.TryAdd(key,times) && !Durations[key].SequenceEqual(times))
                        throw new ArgumentException("Selected bodies disagree on the same AIR.");
                }
            foreach(var link in source.GetProperty("links").EnumerateArray())
                Links.Add((link.GetProperty("state").GetInt32(),link.GetProperty("line").GetInt32(),
                    link.GetProperty("kind").GetString()!),link.GetProperty("effect").Clone());
        }
    }

    public static SourceActualNeutralProgram ParseOwnedBattle(byte[] battle,byte[] root,byte[] motion)
    {
        if(Convert.ToHexString(SHA256.HashData(battle))!=BattleDigest)
            throw new ArgumentException("Unknown first-round body library.");
        var p=ParseOwned(root,motion);
        using var doc=JsonDocument.Parse(battle);
        using var common=JsonDocument.Parse(motion);
        var d=doc.RootElement;
        if(d.GetProperty("rootSha256").GetString()!=p.Owner.ToLowerInvariant() ||
           d.GetProperty("archiveSha256").GetString()!=p._archiveSha256)
            throw new ArgumentException("Wrong first-round library owner.");
        p._owner=BattleDigest;
        p._battle=new(d,common.RootElement);
        foreach(var b in d.GetProperty("bodies").EnumerateArray())
            p._states.Add(b.GetProperty("state").GetInt32(),b.GetProperty("controllers").Clone());
        return p;
    }

    internal void RequireBattleBirth(SourceOwnedRootBirth birth)
    {
        ArgumentNullException.ThrowIfNull(birth);
        if(_battle==null || _ownedMotion==null || !birth.Matches(_ownedMotion) ||
           _archiveSha256!=birth.ArchiveSha256 || _battle.SpriteSha256!=birth.Palette.SffSha256)
            throw new ArgumentException("Birth selection belongs to another battle source.");
    }

    internal SourceActualNeutralHostState BattleEntry(int facing,float position)
    {
        // system.go selects AIR 0 before entering 5900. Control is off.
        var f=new SourceActualNeutralFrame(Owner,5900,0,0,0,0,facing,Bits(position),0,0,new int[60])
            {Owned=SourceOwnedGlobalState.Empty};
        return new(f,0){OwnedRound=new(),Punch=new()};
    }

    private sealed partial class RoundPass
    {
        private readonly RoundLibrary lib;
        private DuelLibrary? Session=>program._session;
        private SourceOwnedNormal Normal(int state)=>Session?.Contact.Owned(state)??lib.Normal;
        private readonly SourceActualNeutralProgram program;
        private readonly int seat,frame,round;
        private readonly List<SourceActualRequest> requests;
        private readonly SourceRandomFrame random;
        private readonly Action<int,int> spawn;
        private readonly Func<SourceOwnedRound> peer;
        internal SourceOwnedRound Data;
        private int meter;
        private uint float1;
        private bool noAirGuard,noJuggle,defence;
        private uint customDefense=Bits(1);

        // The ordered globals select the last applicable DefenceMulSet.
        // char.go applies it only in H while defenseMulDelay is set. Damage
        // has already been selected on the preceding collision tick.
        internal void ApplyDefense(SourceActualNeutralFrame f)
        {
            var match=Data.Match!;
            Data=Data with{Match=match with{Defense=program._match!.Defense(f,Data)}};
        }
        internal RoundPass(SourceActualNeutralProgram p,int id,SourceActualNeutralHostState host,
            int phase,SourceRandomFrame rng,List<SourceActualRequest> events,Action<int,int> append,Func<SourceOwnedRound> other)
        {
            program=p; lib=p._battle!; seat=id; frame=host.Frame-1; round=phase; Data=host.OwnedRound!;
            random=rng;requests=events;spawn=append;peer=other;
            if(Data.Foreign)return; // The peer owns its own globals, with no local meter.
            meter=host.Root.Owned!.HelperId;
            float1=host.Root.Owned.Float1;
        }

        internal void Aux(int state,int line,string kind,int x=0,int y=0,int z=0,int w=0)=>
            requests.Add(new(seat,state,line,"aux"){Aux=new(kind,line,x,y,z,w)});

        private static float Number(object v)=>v is float n&&float.IsFinite(n)?n:
            throw new ArgumentException("Unproved round numeric operand.");

        // Bodies commit their post-tick AIR locally. During actionRun
        // redirects must still see the animation before Char.tick.
        internal int? PeerActionAir {get;set;}

        internal object? Resolve(string kind,string key,JsonElement args,Func<JsonElement,object> eval,
            SourceActualNeutralFrame f,SourceActualNeutralFrame enemy)
        {
            float N(int i)=>Number(eval(args[i]));
            bool captured=Data.Match is {Capture.Receipt.Acquired:>=0,Special.Relation:not null};
            if(kind=="symbol")
                return key switch
                {
                    "roundstate"=>(float)round,"gametime"=>(float)frame,"ctrl"=>Data.Control?1f:0f,
                    "life"=>(float)(program.SourceLife-Data.Damage),"teamside"=>(float)(seat+1),
                    "roundno"=>(float)(Data.Match?.Clock.Number??1),
                    "roundsexisted"=>(float)((Data.Match?.Clock.Number??1)-1),
                    "winko" or "win"=>round>=3&&Data.Match?.OwnedKnockout==null?1f:0f,
                    "alive" when Data.Match!=null=>Data.Damage<program.SourceLife?1f:0f,
                    "pos y" when Data.Sweep is {} sw=>F(sw.Cursor.PositionY),
                    "vel y" when Data.Sweep is {} sv=>F(sv.Cursor.VelocityY),
                    "pos y" when Data.Match?.OwnedKnockout is {} fatal=>F(fatal.PositionY),
                    "vel y" when Data.Match?.OwnedKnockout is {} ko=>F(ko.VelocityY),
                    "animtime" when GroundTime(f) is float ground=>ground,
                    "animtime" when Data.Match?.OwnedKnockout!=null&&f.Animation>=5000=>
                        (float)program._match!.OwnedKo!.AnimTime(f.Animation,f.AirTime),
                    "pos y" when (Borrowed||Data.Match?.Special?.Recovery!=null)=>F(Data.Match!.Special!.PositionY),
                    "vel y" when (Borrowed||Data.Match?.Special?.Recovery!=null)=>F(Data.Match!.Special!.VelocityY),
                    "pos y" when Data.Match?.Jump is {} jump=>F(jump.PositionY),
                    "vel y" when Data.Match?.Jump is {} leap=>F(leap.VelocityY),
                    "animtime" when Data.Match?.Jump!=null&&f.Animation is >=40 and <=47 or 600=>
                        (float)program._match!.Jump.AnimTime(f.Animation,f.AirTime),
                    "p2life" when Data.Match!=null=>(float)(program.Foreign!.SourceLife-peer().Damage),
                    "p2bodydist y" when Data.Match!=null=>(float)(int)F(peer().BorrowedNormal?.Cursor.PositionY??peer().Sweep?.Cursor.PositionY??peer().Match!.Knockout?.PositionY??peer().Match!.Special?.PositionY??0),
                    // The original global scheduler owns AI activation. A selected
                    // palette may reach a write outside the human-only domain.
                    "palno"=>(float)(Data.BirthPalette?.Slot??1),
                    "numenemy"=>1f,"numtarget"=>captured||Data.MoveContact>0&&(peer().Reaction!=null||peer().Sweep!=null||peer().BorrowedNormal!=null)?1f:0f,
                    "numpartner"=>0f,"hitpausetime"=>(float)f.ContactFreeze,
                    "inguarddist"=>Data.InGuardDistance?1f:0f,
                    "statetype" when Session!=null=>Posture(Data),
                    "p2statetype" when Session!=null=>Posture(peer()),
                    "movetype" when Session!=null=>MoveType(f,Data),
                    "movetype" when f.State is 150 or 151 or 152 or 153=>"H",
                    "p2movetype" when Session!=null=>MoveType(enemy,peer()),
                    "p2movetype" when enemy.State is 150 or 151=>"H",
                    "teammode"=>"single","turns"=>"turns",
                    "movehit"=>Data.Guarded?0f:(float)Data.MoveContact,
                    "movecontact"=>(float)Data.MoveContact,
                    "animtime" when Data.Match!=null&&f.Animation is 180 or 181=>
                        (float)program._match!.Victory.AnimTime(f.Animation,f.AirTime),
                    "animtime" when f.Animation is >=120 and <=151=>(float)(Session?.OwnGuard??lib.Guard).AnimTime(f.Animation,f.AirTime),
                    "animtime"=>(float)(f.Animation>=5000?lib.Receiver.AnimTime(f.Animation,f.AirTime):
                        f.AirTime-lib.Durations[f.Animation].Sum()),
                    _=>null
                };
            if(kind=="call")
            {
                if(key=="numhelper")
                {
                    int h=(int)N(0);
                    return h==program._match?.FlashId&&Data.Match?.FlashTime>=0||h==meter&&meter!=0 || h==lib.Switch.State&&Data.SwitchAlive?1f:0f;
                }
                if(key=="numtarget"&&captured)return N(0)==Session!.Capture!.Body.HitId?1f:0f;
                if(key=="numtarget")return N(0)==(IsNormal(f.State)?Session!.Ground!.Moves.Hit(true,f.State).Payment.Id:f.State==600?Data.Match!.Jump!.Air!.HitId:f.State==205?205:lib.Normal.Hit.Id) && Data.MoveContact>0&&(peer().Reaction!=null||peer().Sweep!=null||peer().BorrowedNormal!=null)?1f:0f;
                if(key=="gethitvar")
                    return args[0].GetProperty("value").GetString() switch
                    {
                        "damage"=>Data.Reaction is {ActiveTicks:0}||Data.Sweep is {ActiveTicks:0}||Data.Match?.OwnedKnockout is {ActiveTicks:0}?(float)(Session==null?lib.Normal.Hit.Damage:Session.Incoming(Data).Damage):0f,
                        "animtype"=>Data.Sweep!=null?3f:Data.Match?.OwnedKnockout!=null?(float)SourceOwnedKnockout.FallAnimType:
                            GroundIncoming?.AnimType switch{"hard"=>2f,"medium"=>1f,_=>0f},_=>null
                    };
                if(key=="ifelse"){float c=N(0),a=N(1),b=N(2);return c!=0?a:b;}
            }
            if(kind=="attr-mask")return key.Split(',').Contains("NA")?"NA":"other";
            if(kind=="redirect")
            {
                var target=args[0];
                string whom=target.GetProperty("value").GetString()!;
                string field=args[1].GetProperty("value").GetString()!;
                bool indexed=target.GetProperty("kind").GetString()=="call";
                if(whom=="helper" && indexed && Number(eval(target.GetProperty("args")[0]))==lib.Switch.State &&
                   Data.SwitchAlive && field=="var" && Number(eval(args[1].GetProperty("args")[0]))==59)return 0f;
                if(whom is "enemy" or "enemynear" && (!indexed||Number(eval(target.GetProperty("args")[0]))==0))
                    return field switch
                    {
                        "animtime" when peer().BorrowedNormal is {Cursor.State:5120} bw=>Session!.Ground!.Moves.BorrowReceiver!.WakeAnimTime(PeerActionAir??enemy.AirTime),
                        "animtime" when peer().Sweep is {} sweep&&enemy.Animation>=5000=>
                            Session!.Ground!.Moves.SweepReaction(peer().Foreign).AnimTime(sweep.Cursor with{AirTime=PeerActionAir??enemy.AirTime}),
                        "animtime" when Session?.Capture is {} capture&&peer().Match!.Special!.Recovery!=null=>
                            (float)capture.Landing.AnimTime(enemy.Animation,PeerActionAir??enemy.AirTime),
                        "roundsexisted"=>(float)((Data.Match?.Clock.Number??1)-1),
                        "vel y" when Data.Match!=null=>F(peer().BorrowedNormal?.Cursor.VelocityY??peer().Sweep?.Cursor.VelocityY??peer().Match!.Knockout?.VelocityY??peer().Match!.Special?.VelocityY??0),
                        "name"=>program._duel?.Name??lib.Name,"authorname"=>program._duel?.Author??lib.Author,
                        "life"=>(float)((program.Foreign??program).SourceLife-peer().Damage),"ctrl"=>peer().Control?1f:0f,
                        "statetype"=>Posture(peer()),"movetype"=>MoveType(enemy,peer()),
                        "facing"=>(float)enemy.Facing,"movehit"=>peer().Guarded?0f:(float)peer().MoveContact,
                        "hitdefattr"=>enemy.Attack!=null?"NA":"absent",
                        "backedgebodydist"=>(float)(int)(600+enemy.Facing*F(enemy.PositionX)-(program.Foreign??program).SourceBack),
                        _=>throw new ArgumentException("Unknown first-round redirect "+field)
                    };
            }
            if(kind=="legacy-animelem")
            {
                int index=(int)N(0)-1,offset=(int)N(1);
                int tick;
                if(Session?.Capture is {} cap&&f.Animation is 1500 or 1501)
                {
                    if(index<0||index>=cap.Body.Elements(f.Animation))return 0f;
                    tick=cap.Body.ElementTime(f.Animation,f.AirTime,index+1);
                }
                else if(Session?.Special is {} sp&&f.Animation==1013)
                {
                    if(index<0||index>=sp.Throw.Elements(f.Animation))return 0f;
                    tick=sp.Throw.ElementTime(f.Animation,f.AirTime,index+1);
                }
                else if(Data.Match?.Special?.Recovery!=null)
                {
                    var landing=Session!.Special!.Landing;
                    if(index<0||index>=landing.Elements(f.Animation))return 0f;
                    tick=landing.ElementTime(f.Animation,f.AirTime,index+1);
                }
                else if(Session?.Ground is {} g&&GroundTime(f)!=null)
                {
                    int id=IsNormal(f.State)?f.State:f.PreviousState;
                    if(SourceCrouch.IsPose(f.Animation))
                    {
                        if(index<0||index>=g.Crouch.Elements(false,f.Animation))return 0f;
                        tick=g.Crouch.ElementTime(false,f.Animation,f.AirTime,index+1);
                    }
                    else if(Data.Sweep is {} sweep&&f.Animation>=5000)
                    {
                        if(g.Moves.SweepReaction(Data.Foreign).ElementTime(sweep.Cursor,index) is not int element)return 0f;
                        tick=element;
                    }
                    else if(f.Animation>=5000)
                    {
                        if(index<0||index>=g.Receiver.Elements(false,f.Animation))return 0f;
                        tick=g.Receiver.ElementTime(false,f.Animation,f.AirTime,index+1);
                    }
                    else
                    {
                        if(index<0||index>=g.Moves.Elements(true,id))return 0f;
                        tick=g.Moves.ElementTime(true,id,f.AirTime,index+1);
                    }
                }
                else if(f.Animation is >=120 and <=151)
                {
                    if(index<0||index>=(Session?.OwnGuard??lib.Guard).Elements(f.Animation))return 0f;
                    tick=(Session?.OwnGuard??lib.Guard).ElementTime(f.Animation,f.AirTime,index+1);
                }
                else if(Data.Match?.Jump!=null&&f.Animation is >=40 and <=47 or 600)
                {
                    var action=program._match!.Jump;
                    if(index<0||index>=action.Elements(f.Animation))return 0f;
                    tick=action.ElementTime(f.Animation,f.AirTime,index+1);
                }
                else if(Data.Match!=null&&f.Animation is 180 or 181)
                {
                    var win=program._match!.Victory;
                    if(index<0||index>=win.Elements(f.Animation))return 0f;
                    tick=win.ElementTime(f.Animation,f.AirTime,index+1);
                }
                else if(f.Animation>=5000&&Data.Match?.OwnedKnockout!=null)
                {
                    var action=program._match!.OwnedKo!;
                    if(index<0||index>=action.Elements(f.Animation))return 0f;
                    tick=action.ElementTime(f.Animation,f.AirTime,index+1);
                }
                else if(f.Animation>=5000)
                {
                    if(index<0||index>=lib.Receiver.Elements(f.Animation))return 0f;
                    tick=lib.Receiver.ElementTime(f.Animation,f.AirTime,index+1);
                }
                else
                {
                    var times=lib.Durations[f.Animation];
                    if(index<0||index>=times.Length)return 0f;
                    tick=f.AirTime-times.Take(index).Sum();
                }
                return (key switch{"="=>tick==offset,"<"=>tick<offset,">="=>tick>=offset,
                    _=>throw new ArgumentException("Unproved element comparison.")})?1f:0f;
            }
            return null;
        }

        internal bool Apply(int state,int line,string kind,JsonElement effect,int[] bank,
            Func<JsonElement,object> eval,ref SourceActualNeutralFrame f)
        {
            if(state==-2&&line==699&&kind=="playsnd"&&Session?.Ground?.Moves.BorrowSlide is {} slide)
            {
                if(Data.Foreign||peer().BorrowedNormal is not {Cursor.State:232})
                    throw new ArgumentException("Unlinked borrowed slide owner.");
                requests.Add(new(seat,state,line,"sound",slide.Group,slide.Sample,slide.Channel)
                    {Aux=new("lowpriority",line,slide.LowPriority?1:0,0,0,0)});
                return false;
            }
            if(state==-2&&kind=="nothitby"&&Session?.Capture is {} capture&&
                capture.Flight.Exclusions.TryGetValue(line,out var exclude))
            {
                // Both authenticated controllers write legacy value (slot
                // zero). A later throw-only mask replaces the earlier SCA.
                var m=Data.Match!;
                if((peer().Sweep is {Cursor.State:5120}&&m.SweepOwner!=null||peer().BorrowedNormal is {Cursor.State:5120}&&m.BorrowOwner!=null))
                {
                    // The same original -2 exclusions fire for Trip getup.
                    // They are projected from that independent receipt, not
                    // attached to a nonexistent borrowed throw authority.
                    Aux(state,line,kind,exclude.Time,exclude.All?1:0);
                    return false;
                }
                if(peer().Match!.Special!.Recovery==null)throw new ArgumentException("Unlinked get-up exclusion.");
                Data=Data with{Match=m with{
                    Special=m.Special! with{AllImmune=exclude.All?exclude.Time:0},
                    Capture=m.Capture! with{ThrowImmune=exclude.All?0:exclude.Time}}};
                Aux(state,line,kind,exclude.Time,exclude.All?1:0);
                return false;
            }
            if(effect.ValueKind!=JsonValueKind.Object&&!lib.Links.TryGetValue((state,line,kind),out effect))
                throw new ArgumentException($"Unlinked first-round controller {state}/{line}/{kind}.");
            float Value()=>Number(eval(effect.GetProperty("expression")));
            switch(kind)
            {
                case "null":break;
                case "assertspecial":
                    if(state==190)Data=Data with{Intro=effect.GetProperty("intro").GetBoolean(),HideBar=effect.GetProperty("hideBar").GetBoolean()};
                    else switch(effect.GetProperty("flag").GetString())
                    {
                        case "noairguard":noAirGuard=true;break;
                        case "nojugglecheck":noJuggle=true;break;
                        case "nobardisplay":Data=Data with{HideBar=true};break;
                        default:throw new ArgumentException("Unproved round assertion.");
                    }
                    break;
                case "defencemulset":
                    float factor=Value();
                    if(factor<=0||factor!=1&&Data.Match?.Defense==null)
                        throw new ArgumentException("Outside the verified life range.");
                    customDefense=Bits(1f/factor);
                    defence=true;break;
                case "varrangeset":
                    if(state!=5900||frame!=0)throw new ArgumentException("Late variable reset.");
                    if(effect.GetProperty("bank").GetString()=="int")Array.Clear(bank);
                    else float1=0;
                    break;
                case "varset":case "varadd":
                    int slot=effect.GetProperty("slot").GetInt32();
                    float value=Value();
                    if(effect.GetProperty("bank").GetString()=="fvar" && slot==1 && kind=="varset")float1=Bits(value);
                    else if(effect.GetProperty("bank").GetString()=="var" &&
                            (slot is 2 or 5 or 8 or 9 or 10 or 11 or 12 or 13 or 14||slot==17&&Data.Match!=null)&&
                            value==MathF.Truncate(value))
                        bank[slot]=checked((kind=="varadd"?bank[slot]:0)+(int)value);
                    else throw new ArgumentException("Unproved global write "+slot);
                    break;
                case "nothitby":
                    if(effect.GetProperty("time").GetInt32()!=1||effect.GetProperty("mask").GetString()!="AT")
                        throw new ArgumentException("Unproved immunity.");
                    Data=Data with{ThrowImmunity=true};
                    Aux(state,line,kind,1);
                    break;
                case "stopsnd":Aux(state,line,kind,effect.GetProperty("channel").GetInt32());break;
                case "playsnd":
                    var sample=effect.GetProperty("sample");
                    int channel=effect.TryGetProperty("channel",out var ch)?ch.GetInt32():-1;
                    int index=sample.ValueKind==JsonValueKind.Number?sample.GetInt32():(int)Number(eval(sample));
                    requests.Add(new(seat,state,line,"sound",effect.GetProperty("group").GetInt32(),index,channel));
                    break;
                case "helper":
                    int id=effect.GetProperty("id").GetInt32();
                    if(id==program._match?.FlashId&&state==-2&&Data.Match?.FlashTime==-1&&round>=3)
                        Data=Data with{Match=Data.Match with{FlashTime=0}};
                    else if(frame!=(Data.Match?.MeterBirth??program.MeterBirth))throw new ArgumentException("Late round helper.");
                    else if(state==5900 && id==lib.Switch.State && !Data.SwitchAlive)Data=Data with{SwitchAlive=true};
                    else if(state==-2 && id==program._display!.State && meter==0)meter=id;
                    else throw new ArgumentException("Unproved round child.");
                    spawn(seat,id);
                    Aux(state,line,kind,id);break;
                case "changestate":
                    int target=effect.GetProperty("target").GetInt32();
                    if(state==-1&&target==600&&f.State==50&&Data.Match?.Jump is {Air:null} jump&&
                        Data.Control&&program._match!.Jump.HasAir&&F(jump.Distance)>=program._match.Jump.MinimumGap)
                    {
                        Data=Data with{Starts=Data.Starts+1,MoveContact=0,Guarded=false,Control=false};
                        requests.Add(new(seat,target,line,"start"));
                    }
                    else if(state==-1&&(target==200||target==205&&Session!=null)&&f.State is 0 or 200 or 205)
                    {
                        Data=Data with{Starts=Data.Starts+1,Cancels=Data.Cancels+(f.Attack!=null&&!Data.Control?1:0),
                            MoveContact=0,Guarded=false,Control=false,
                            Duel=Data.Match?.SweepOwner!=null?Data.Duel! with{AttackPauseTicks=0}:Data.Duel};
                        requests.Add(new(seat,target,line,"start"));
                    }
                    else if(!(state==5900&&target==190 || state==190&&target==0 ||
                        program._duel!=null&&frame==0&&(state==-2&&target==190 || state==190&&target==193)))
                        throw new ArgumentException("Unlinked round transfer.");
                    f=f with{PreviousState=f.State,State=target,Time=0};
                    return true;
                default:throw new ArgumentException("Unproved first-round effect "+kind);
            }
            return false;
        }

        internal SourceActualNeutralFrame Header(SourceActualNeutralFrame f)
        {
            if(f.State!=190||f.Time!=0)return f;
            Data=Data with{Control=false};
            return f with{Animation=190,AirTime=0,VelocityX=0};
        }

        internal SourceActualNeutralFrame Finish(SourceActualNeutralFrame f,SourceActualNeutralFrame enemy,HashSet<string> input)
        {
            var o=f.Owned!;
            // The rival transfer terminates -2 before defence and meter creation.
            if(frame==0 && program._duel!=null)
            {
                if(f.State!=193||meter!=0||Data.SwitchAlive)
                    throw new ArgumentException("Missing early rival transfer.");
                f=f with{Owned=o with{Ticks=1,Float1=float1,NoAirGuard=noAirGuard,NoJuggleCheck=noJuggle}};
            }
            else
            {
                if(defence!=(f.ContactFreeze==0)||!noAirGuard||!noJuggle||meter!=program._display!.State)
                    throw new ArgumentException("Incomplete first-round global pass.");
                f=f with{Owned=o with{Ticks=frame+1-(Data.Match?.Clock.Pause?.Frozen??0),Float1=float1,CustomDefense=defence?customDefense:o.CustomDefense,DefenseMulDelay=defence||o.DefenseMulDelay,
                    NoAirGuard=true,NoJuggleCheck=true,HelperId=meter}};
            }
            if(Data.Sweep!=null)
            {
                f=AdvanceSweep(f);
                if(f.State!=0)return f;
            }
            if(Data.Match is {} match)
            {
                if(Borrowed||match.Special?.Recovery!=null)
                {
                    f=AdvanceTarget(f,enemy);
                    if(f.State!=0)return f;
                }
                if(f.State is 1500 or 1501)
                {
                    f=AdvanceThrow(f,enemy);
                    if(f.State!=0)return f;
                }
                if(HandlesGround(f.State))
                {
                    f=AdvanceGround(f,enemy,requests);
                    if(f.State!=0)return f;
                }
                if(match.OwnedKnockout is {} fatal)
                {
                    var body=program._match!.OwnedKo!;
                    bool over=program._match.MatchOver(match.Clock);
                    var cursorKo=body.Step(ref f,fatal,seat,requests,over);
                    Data=Data with{Match=match with{OwnedKnockout=cursorKo,KoExplod=body.ExplodId(f,cursorKo,over)}};
                    return f;
                }
                if(match.Jump is {} jump)
                {
                    bool paused=f.ContactFreeze>0;
                    var next=program._match!.Jump.Step(ref f,jump,input.Contains("holdup"),seat,requests,random);
                    Data=Data with{Control=next?.Control??true,Match=match with{Jump=next},
                        MoveContact=f.State==600&&jump.Connected?Data.MoveContact+(paused?0:1):0,
                        Duel=paused?Data.Duel! with{FrozenTicks=Data.Duel.FrozenTicks+1}:Data.Duel};
                    if(next!=null)return f;
                }
                if(f.State==5900&&match.Clock.Number==2&&Data.Countdown>0)
                    return f with{Time=f.Time+1,AirTime=f.AirTime+1};
                if(f.State is 180 or 181 or 182)
                {
                    bool asserted=program._match!.Victory.Step(ref f,seat,random,requests);
                    Data=Data with{HideBar=Data.HideBar||asserted,Match=match with{Clock=match.Clock with{RoundNotOver=asserted}}};
                    return f;
                }
            }
            if(f.State==193)
            {
                int start=requests.Count;
                f=program._duel!.Opening.Step(f,seat,false,requests);
                ApplyIntro(requests.Skip(start));
                if(f.State!=0)return f;
            }
            var motion=program._ownedMotion!;
            if(f.State==190)
            {
                if(!Data.Intro||f.Time>=lib.Durations[190].Sum())throw new ArgumentException("Missing intro exit.");
                return f with{Time=f.Time+1,AirTime=f.AirTime+1};
            }
            if(f.State is 200 or 205)
            {
                var normal=Normal(f.State);
                f=normal.Step(f,frame,seat,random,requests,motion,(F(enemy.PositionX)-F(f.PositionX))*f.Facing,round>=3);
                Data=Data with{Control=f.State==0||round<3&&normal.Control(f.Time),
                    MoveContact=f.Attack==null||Data.MoveContact==0?0:Data.MoveContact+1};
                return f;
            }
            if(Data.Guard!=null || Data.GuardHit!=null)
            {
                if(Session!=null)
                {
                    f=AdvanceGuard(f,input);
                    if(f.State!=0)return f;
                }
                else
                {
                bool back=input.Contains("holdback");
                SourceCommonGuardStep pose;
                if(Data.GuardHit is {} contact)
                {
                    var hit=lib.Guard.StepHit(contact);
                    var r=hit.After.Reaction;
                    if(hit.Reaction.Feedback is {} feedback)Aux(f.State,0,"forcefeedback",feedback.Duration);
                    uint dx=hit.Reaction.LocalDisplacementX;
                    f=f with{PositionX=SourceFloat32.Add(f.PositionX,f.Facing==1?dx:SourceFloat32.Negate(dx)),
                        VelocityX=r.VelocityX,State=r.State,Time=r.Time,Animation=r.Animation,AirTime=r.ControlTick,
                        PreviousState=f.State==r.State?f.PreviousState:f.State};
                    if(hit.Reaction.ReturnState==null)
                    {
                        Data=Data with{GuardHit=hit.After,Control=r.Control};
                        return f;
                    }
                    pose=lib.Guard.FromHitReturn(hit.After,back,Data.InGuardDistance);
                    Data=Data with{GuardHit=null};
                }
                else pose=lib.Guard.Step(Data.Guard!.Value,back,Data.InGuardDistance);
                var g=pose.After;
                if(pose.ReturnState==null)
                {
                    Data=Data with{Guard=g,Control=g.Control};
                    // The body inherits the previous walk velocity. Friction
                    // is applied once, after the body, including transfer ticks.
                    uint v=f.VelocityX;
                    uint after=SourceFloat32.Multiply(v,lib.StandFriction);
                    if(Math.Abs(F(after))<1)after=0;
                    return f with{PositionX=SourceFloat32.Add(f.PositionX,f.Facing==1?v:SourceFloat32.Negate(v)),
                        VelocityX=after,State=g.State,Time=g.Time,Animation=g.Animation,AirTime=g.ControlTick,
                        PreviousState=g.State==f.State?f.PreviousState:pose.SecondTransfer.HasValue?pose.FirstTransfer!.Value:f.State};
                }
                Data=Data with{Guard=null,Control=true};
                f=f with{PreviousState=140,State=0,Time=0};
                }
            }
            if(Data.Reaction is {} rx)
            {
                var step=GroundIncoming is {} incoming?Session!.Ground!.Receiver.Step(false,rx,incoming):
                    Session==null?lib.Receiver.Step(rx):
                    lib.Receiver.Step(rx,Session.Incoming(Data).Shake,Session.Incoming(Data).GroundHitTime);
                var r=step.After.Reaction;
                if(step.Reaction.Feedback is {} feedback)Aux(f.State,0,"forcefeedback",feedback.Duration);
                uint dx=step.Reaction.LocalDisplacementX;
                uint pos=SourceFloat32.Add(f.PositionX,f.Facing==1?dx:SourceFloat32.Negate(dx));
                f=f with{State=r.State,Time=r.Time,PreviousState=f.State==r.State?f.PreviousState:f.State,
                    Animation=r.Animation,AirTime=r.ControlTick,VelocityX=r.VelocityX,PositionX=pos};
                if(step.Reaction.ReturnState==null)
                {
                    Data=Data with{Reaction=step.After};
                    return f;
                }
                if(!step.Reaction.DefenceReset || step.Reaction.ReturnState!=0)
                    throw new ArgumentException("Unproved recovery transfer.");
                Data=Data with{Reaction=null,Control=true};
                f=f with{State=0,Time=0,PreviousState=r.State,Owned=f.Owned! with{CustomDefense=Bits(1)}};
            }
            if(f.State is not(0 or 20))throw new ArgumentException("Unlinked normal successor.");
            var cursor=new SourceOwnedMotionFrame(motion.Owner,f.State,f.Time,f.Animation,f.AirTime,
                f.Facing,f.PositionX,f.VelocityX,0,0);
            int dir=input.Contains("holdfwd")?1:input.Contains("holdback")?-1:0;
            bool late=LateGuard(f,input);
            if(late)dir=0;
            int previousDuration=0;
            if(f.Time==0&&Session?.Ground is {} groundBodies)
            {
                if(f.PreviousState is 1500 or 1501&&Session.Capture!=null)previousDuration=Session.Capture.Body.Duration(f.Animation);
                else if(f.PreviousState==5120&&Session.Special!=null&&
                    !(Data.Match?.SweepHistory?.LastOrDefault() is {} retired&&retired.ContactFrame+retired.ActiveTicks==frame))previousDuration=Session.Special.Landing.Duration(f.Animation);
                else if(f.PreviousState==12&&f.Animation==12)previousDuration=groundBodies.Crouch.Duration(false,12);
                else if(IsNormal(f.PreviousState)&&groundBodies.Moves.Animation(true,f.PreviousState)==f.Animation)
                    previousDuration=groundBodies.Moves.Duration(true,f.PreviousState);
                else if(f.PreviousState==5001&&GroundIncoming!=null)
                    previousDuration=groundBodies.Receiver.Duration(false,f.Animation);
                else if(f.State==20&&f.PreviousState is 140 or 151&&GroundIncoming!=null)
                    previousDuration=Session.OwnGuard.Duration(f.Animation);
            }
            var step0=previousDuration!=0?motion.EnterGround(cursor,dir,previousDuration):
                f.State==0&&f.Time==0&&f.Animation is not(0 or 20 or 21)
                ?motion.EnterStanding(cursor):motion.StepPrepared(cursor,dir);
            var m=step0.After;
            if(step0.AfterImageTicks!=0||step0.ImmunityTicks!=0)throw new ArgumentException("Unlinked body request.");
            f=f with{Time=m.Time,Animation=m.Animation,AirTime=m.AirTime,PositionX=m.PositionX,VelocityX=m.VelocityX};
            return late?StartLateGuard(f,input):f;
        }
    }
}
