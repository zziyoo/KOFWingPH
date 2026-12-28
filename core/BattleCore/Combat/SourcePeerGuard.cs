using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NewKOF.BattleCore.Numerics;

namespace NewKOF.BattleCore.Combat;

/// <summary>Selected public guard, native contact clocks and the receiver's
/// AIR. The enclosing human scheduler owns the ordered globals, input history,
/// threat, attack owner, collision, payment and world position.</summary>
internal sealed class SourcePeerGuard
{
    private const string Digest = "9FD153E38A1D98B14AC95DC0B7DCED40B05BF5B41C3A29873F2AAB1B523C666B";
    private readonly SourceCommonGuardProgram _guard;
    private readonly SourceCommonGuardHitProgram _normalHit;
    private readonly Dictionary<int,int[]> _durations = new();
    private readonly Dictionary<int,JsonElement> _crouch = new();
    private readonly Dictionary<uint,SourceCommonGuardContactProgram> _contacts = new();
    private readonly Dictionary<(uint Velocity,int Facing),Lazy<HashSet<SourceGuardClockFrame>>> _reachable = new();
    private readonly uint _stand, _low, _threshold;

    private static uint Bits(float value) => BitConverter.SingleToUInt32Bits(value);
    private static uint Local(uint world,int facing) => facing==1 ? world : SourceFloat32.Negate(world);

    internal SourcePeerGuard(JsonElement document)
    {
        if (document.ValueKind!=JsonValueKind.Object ||
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(document.GetRawText())))!=Digest)
            throw new ArgumentException("Unverified public receiver guard product.");
        _guard=SourceCommonGuardProgram.Parse(document.GetProperty("guard"));
        _normalHit=SourceCommonGuardHitProgram.Parse(document.GetProperty("guardHit"));
        foreach (var a in document.GetProperty("animations").EnumerateArray())
            _durations.Add(a.GetProperty("action").GetInt32(),a.GetProperty("durations").Deserialize<int[]>()!);
        var crouch=document.GetProperty("crouch");
        _threshold=crouch.GetProperty("threshold").GetUInt32();
        foreach (var row in crouch.GetProperty("states").EnumerateArray())
            _crouch.Add(row.GetProperty("state").GetInt32(),row.Clone());

        // The host checks the active HitDef and supplies the actual evaluated
        // values. The normal and its re-entry have distinct motion receipts.
        foreach (var receipt in document.GetProperty("receipts").EnumerateArray())
        {
            var doc=JsonSerializer.SerializeToElement(new {
                format=1, charSha256=document.GetProperty("engine").GetProperty("src/char.go"),
                guardHit=document.GetProperty("guardHit"), receipt, dependencyClosed=false, finalLinked=false
            });
            var contact=SourceCommonGuardContactProgram.Parse(doc);
            var initial=contact.Enter(false,1).Reaction.Contact;
            _stand=initial.StandFriction;
            _low=initial.CrouchFriction;
            _contacts.Add(initial.GroundHitVelocityX,contact);
            foreach (int facing in new[]{-1,1})
                _reachable.Add((initial.GroundHitVelocityX,facing),new(()=>Reachable(contact,facing)));
        }
    }

    private int[] Times(int animation) => _durations.TryGetValue(animation,out var t) ? t :
        throw new ArgumentException("Unowned receiver AIR.");
    internal int Duration(int animation) => Times(animation).Sum();
    internal int Elements(int animation) => Times(animation).Length;
    internal int AnimTime(int animation,int controlTick)
    {
        int length=Duration(animation);
        if (controlTick<0 || length>0 && controlTick>length)
            throw new ArgumentException("Receiver AIR clock drift.");
        return controlTick-length;
    }
    internal int ElementTime(int animation,int controlTick,int element)
    {
        _=AnimTime(animation,controlTick);
        if (element<1 || element>Elements(animation)) throw new ArgumentException("Receiver AIR element drift.");
        return controlTick-Times(animation).Take(element-1).Sum();
    }

    internal SourceCommonGuardFrame Enter(bool crouching=false,bool inheritedControl=true) =>
        _guard.Enter(crouching,inheritedControl);

    internal void Validate(SourceCommonGuardFrame f)
    {
        if (!_crouch.ContainsKey(f.State)) { _guard.Validate(f); return; }
        // stateChange1 queues the body. Its header is not installed until
        // stateChange2, after the global pass (char.go:12465).
        string posture=(f.State==12) != (f.Time==0) ? "S" : "C";
        if (!f.Control || f.TerminalRequested || f.Time<0 || f.Posture!=posture || f.Physics!=posture ||
            (f.Time==0 ? f.State==11 || f.ControlTick<1 || !_durations.ContainsKey(f.Animation) ||
                f.ControlTick>Math.Max(1,Duration(f.Animation)) :
                f.Animation!=f.State || f.ControlTick!=(f.State==11 ? 1 : f.Time) ||
                f.ControlTick>Duration(f.Animation)))
            throw new ArgumentException("Unproved public crouch cursor.");
    }

    // char.go:12242-12275. With inherited ctrl the hardcoded stand/crouch
    // transitions run BEFORE -3. Keep the old posture and AIR until the header.
    internal SourceCommonGuardFrame Prepare(SourceCommonGuardFrame f,bool holdBack,bool inGuardDist,bool holdDown=false)
    {
        Validate(f);
        if (!f.Control || f.Time==0) return f;
        if (_crouch.ContainsKey(f.State) && holdBack && inGuardDist)
            throw new ArgumentException("Guard re-entry needs the host's previous guard flag.");
        if (f.Posture=="C" && !holdDown) return f with {State=12,Time=0};
        if (f.Posture=="S" && holdDown) return f with {State=10,Time=0};
        if (holdBack && !inGuardDist && f.Posture=="S")
            throw new ArgumentException("Standing back outside guard distance requires walk.");
        return f;
    }

    internal SourceCommonGuardStep Step(SourceCommonGuardFrame f,bool holdBack,bool inGuardDist,bool holdDown=false)
    {
        var prepared=Prepare(f,holdBack,inGuardDist,holdDown);
        if (_crouch.ContainsKey(prepared.State))
        {
            var pose=Crouch(prepared,prepared.State!=f.State ? prepared.State : null);
            if (!holdBack || !inGuardDist) return pose;
            // char.go:12473-12491 recomputes the guard flag AFTER the
            // queued 10/12 body. A held back input under threat can thus
            // re-enter 120 before posUpdate. No intermediate AIR advance.
            if (prepared.Time!=0 || prepared.State is not (10 or 12) || pose.ReturnState!=null)
                throw new ArgumentException("Unproved late guard re-entry.");
            var start=_guard.Step(Enter(pose.After.Posture=="C",pose.After.Control),true,holdDown,true);
            if (start.After.State!=120) throw new ArgumentException("Unexpected late guard transfer.");
            return prepared.State==f.State ? new(start.After,120,null,null) :
                new(start.After,prepared.State,120,null);
        }
        return Finish(_guard.Step(prepared,holdBack,holdDown,inGuardDist));
    }

    private SourceCommonGuardStep Finish(SourceCommonGuardStep step)
    {
        // Native guard-end goes to 11 for C, with this tick's one position
        // update still outstanding. Standing state 0 is authored by the peer.
        if (step.ReturnState!=11) return step;
        return Crouch(new(11,0,"C","C",11,0,true),11);
    }

    // The selected AIR 11 loops a finite one-tick element, unlike the held
    // element accepted by SourceCommonCrouchProgram. Its sole changeAnim(11)
    // condition is false on this route (there is no turn animation). The
    // threshold comes from char.go, and hardcoded 10 entry clears vel X.
    private SourceCommonGuardStep Crouch(SourceCommonGuardFrame frame,int? first)
    {
        var f=frame;
        for (int pass=0;pass<2;pass++)
        {
            var row=_crouch[f.State];
            if (f.Time==0)
            {
                string posture=row.GetProperty("posture").GetString()!;
                f=f with {Posture=posture,Physics=posture,Animation=row.GetProperty("animation").GetInt32(),ControlTick=0};
            }
            int? target=null;
            float Read(JsonElement e)
            {
                float A(int i)=>Read(e[i]);
                return (e[0].GetString(),e[1].GetString()) switch
                {
                    ("number",var n)=>float.Parse(n!,CultureInfo.InvariantCulture),
                    ("symbol","time")=>f.Time,
                    ("symbol","anim")=>f.Animation,
                    ("symbol","animtime")=>AnimTime(f.Animation,f.ControlTick),
                    ("call","const") when e[2][1].GetString()=="movement.crouch.friction.threshold" =>
                        BitConverter.UInt32BitsToSingle(_threshold),
                    ("call","abs") when e[2][1].GetString()=="vel x" && _threshold==0 =>
                        0, // nonnegative abs(vel x) < 0 is always false
                    ("binary","=")=>A(2)==A(3)?1:0,
                    ("binary","<")=>A(2)<A(3)?1:0,
                    ("binary","&&")=>A(2)!=0 && A(3)!=0?1:0,
                    _=>throw new ArgumentException("Unexpected public crouch expression.")
                };
            }
            void Run(JsonElement code)
            {
                foreach (var op in code.EnumerateArray())
                {
                    switch (op[1].GetString())
                    {
                        case "if": Run(Read(op[2])!=0 ? op[3] : op[4]); break;
                        case "velmul" when f.State==10 && f.Time==0 && Read(op[2][0][1])==.75f:
                            break; // char.go:12259 already cleared the velocity; checked in PoseVelocity
                        case "changestate": target=checked((int)Read(op[2][0][1])); break;
                        default: throw new ArgumentException("Unlinked crouch instruction.");
                    }
                    if (target.HasValue) return;
                }
            }
            Run(row.GetProperty("instructions"));
            if (target==0 && f.State==12) return new(f with {TerminalRequested=true},first,null,0);
            if (target==11 && f.State==10)
            {
                first=11;
                f=new(11,0,"C","C",11,0,true);
                continue;
            }
            if (target.HasValue) throw new ArgumentException("Unproved crouch transfer.");
            var next=f with {Time=checked(f.Time+1),ControlTick=f.State==11 ? 1 : f.ControlTick+1};
            Validate(next);
            return new(next,first,null,null);
        }
        throw new ArgumentException("Crouch transfer cycle.");
    }

    // World displacement is the incoming local velocity times facing. Apply
    // friction once afterwards. At unit origin scale only S has the cutoff.
    internal uint PoseVelocity(SourceCommonGuardFrame guard,uint velocityX)
    {
        Validate(guard);
        if (guard.State==10 && guard.Time==1 && velocityX!=0)
            throw new ArgumentException("Hardcoded crouch must clear walking velocity before movement.");
        uint next=SourceFloat32.Multiply(velocityX,guard.Physics=="S" ? _stand : _low);
        return guard.Physics=="S" && SourceFloat32.Compare(next&0x7fffffffu,Bits(1))<0 ? 0 : next;
    }

    private SourceCommonGuardContactProgram Contact(uint velocity) =>
        _contacts.TryGetValue(velocity,out var c) ? c : throw new ArgumentException("Unlinked guard velocity.");

    internal SourceGuardClockFrame EnterHit(SourceCommonGuardFrame guard,int facing,uint localVelocityX,
        int slideTime,int ctrlTime,int shakeTime=1)
    {
        Validate(guard);
        if (guard.State is not (130 or 131)) throw new ArgumentException("Guard hit before the proved hold.");
        var first=Contact(localVelocityX).Enter(guard.State==131,facing);
        var c=first.Reaction.Contact;
        if (c.SlideTime!=slideTime || c.CtrlTime!=ctrlTime || first.Shake!=shakeTime)
            throw new ArgumentException("Guard contact timer drift.");
        return first;
    }

    // Derive all admissible snapshots once per contact and facing. Replaying
    // both down inputs checks every intermediate binary32 velocity, without
    // maintaining a second mutable copy of the current actor or input tape.
    private static HashSet<SourceGuardClockFrame> Reachable(SourceCommonGuardContactProgram program,int facing)
    {
        var initial=program.Enter(false,facing);
        var current=new HashSet<SourceGuardClockFrame>{initial,program.Enter(true,facing)};
        var all=new HashSet<SourceGuardClockFrame>(current);
        for (int i=0;i<=initial.Shake+initial.Hit;i++)
        {
            var next=new HashSet<SourceGuardClockFrame>();
            foreach (var f in current)
            {
                if (f.Reaction.TerminalRequested) continue;
                if (!f.Reaction.Control || f.Reaction.Posture=="S") next.Add(program.Step(f,false,false).After);
                if (!f.Reaction.Control || f.Reaction.Posture=="C") next.Add(program.Step(f,false,true).After);
            }
            all.UnionWith(next);
            current=next;
        }
        return all;
    }

    internal void ValidateHit(SourceGuardClockFrame frame)
    {
        var c=frame.Reaction.Contact;
        if (!_reachable.TryGetValue((Local(c.GroundHitVelocityX,c.Facing),c.Facing),out var clocks) ||
            !clocks.Value.Contains(frame))
            throw new ArgumentException("Receiver guard trajectory drift.");
    }

    internal SourceGuardClockStep StepHit(SourceGuardClockFrame frame,bool holdDown=false)
    {
        ValidateHit(frame);
        var r=frame.Reaction;
        if (r.TerminalRequested || r.Control && holdDown!=(r.Posture=="C"))
            throw new ArgumentException("Released guard after ctrl requires native stand/crouch entry.");
        var c=r.Contact;
        // Guard shake is a running receiver body, not an external pause.
        return Contact(Local(c.GroundHitVelocityX,c.Facing)).Step(frame,false,holdDown);
    }

    internal SourceCommonGuardStep FromHitReturn(SourceGuardClockFrame terminal,bool holdBack,
        bool inGuardDist,bool holdDown=false)
    {
        ValidateHit(terminal);
        var r=terminal.Reaction;
        return Finish(_guard.FromHitReturn(r,r.State==151?130:131,holdBack,holdDown,inGuardDist));
    }

    // The pinned Q74 projection verifies these public bodies and this
    // receiver's friction. A new guard clock binds the evaluated normal.
    private SourceCommonGuardContactProgram Normal(SourceGroundHit hit,bool low)=>
        new(_normalHit,Digest,_stand,_low,hit,low);

    internal SourceGuardClockFrame EnterHit(SourceCommonGuardFrame guard,int facing,SourceGroundHit hit)
    {
        Validate(guard);
        if(guard.State is not (130 or 131))
            throw new ArgumentException("Public normal guard needs a committed hold.");
        bool low=guard.State==131;
        var entry=Normal(hit,low).Enter(low,facing);
        return entry with{ReceiptFingerprint=entry.ReceiptFingerprint+(low?".1":".0")};
    }

    // Save the initial posture and one bit per observed Down decision. A
    // replay checks the entire trajectory without enumerating a branching
    // set of synthetic input histories for long guard/slide durations.
    private SourceCommonGuardContactProgram RestoreNormal(SourceGuardClockFrame f,SourceGroundHit hit)
    {
        string token=f.ReceiptFingerprint;
        if(f.ActiveTicks is <0 or >104 || token==null || token.Length!=66+f.ActiveTicks+
            (f.Reaction.TerminalRequested?1:0) || token[64]!='.' || token[65..].Any(c=>c is not ('0' or '1')))
            throw new ArgumentException("Invalid normal guard history.");
        bool low=token[65]=='1';
        var model=Normal(hit,low);
        var current=model.Enter(low,f.Reaction.Contact.Facing);
        if(current.ReceiptFingerprint!=token[..64])
            throw new ArgumentException("Wrong normal guard identity.");
        foreach(char direction in token.AsSpan(66))
        {
            if(current.Reaction.TerminalRequested ||
               current.Reaction.Control && (direction=='1')!=(current.Reaction.Posture=="C"))
                throw new ArgumentException("Expired guard trajectory or missing posture transfer.");
            current=model.Step(current,false,direction=='1').After;
        }
        if((current with{ReceiptFingerprint=token})!=f)
            throw new ArgumentException("Drifting normal guard reaction.");
        return model;
    }

    internal void ValidateHit(SourceGuardClockFrame frame,SourceGroundHit hit)=>_=RestoreNormal(frame,hit);

    internal SourceGuardClockStep StepHit(SourceGuardClockFrame frame,bool holdDown,SourceGroundHit hit)
    {
        var model=RestoreNormal(frame,hit);
        var r=frame.Reaction;
        if(r.TerminalRequested || r.Control && holdDown!=(r.Posture=="C"))
            throw new ArgumentException("Guard recovery requires a posture transfer.");
        var step=model.Step(frame with{ReceiptFingerprint=frame.ReceiptFingerprint[..64]},false,holdDown);
        string history=frame.ReceiptFingerprint+(holdDown?"1":"0");
        return step with{After=step.After with{ReceiptFingerprint=history}};
    }

    internal SourceCommonGuardStep FromHitReturn(SourceGuardClockFrame terminal,bool holdBack,
        bool inGuardDist,bool holdDown,SourceGroundHit hit)
    {
        ValidateHit(terminal,hit);
        var r=terminal.Reaction;
        return Finish(_guard.FromHitReturn(r,r.State==151?130:131,holdBack,holdDown,inGuardDist));
    }
}
