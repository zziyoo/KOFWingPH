namespace NewKOF.BattleCore.Combat;

[Flags]
public enum SourceCandidateHelperPresentation { None=0,NoShadow=1,Invisible=2,NoBarDisplay=4 }
internal static class SourceCandidateHelperPresentationRules
{
    internal static bool Valid(SourceCandidateHelperPresentation flags)=>(flags&~(SourceCandidateHelperPresentation.NoShadow|SourceCandidateHelperPresentation.Invisible|SourceCandidateHelperPresentation.NoBarDisplay))==0;
    internal static SourceCandidateHelperPresentation Read(IEnumerable<SourceActionEffect> effects)
    {
        var result=SourceCandidateHelperPresentation.None;
        foreach(var e in effects.Where(e=>e.Kind=="assertspecial"))
            foreach(var value in e.Values.Values)
                result|=value.Text switch{"NOSHADOW"=>SourceCandidateHelperPresentation.NoShadow,"INVISIBLE"=>SourceCandidateHelperPresentation.Invisible,
                    "NOBARDISPLAY"=>SourceCandidateHelperPresentation.NoBarDisplay,_=>SourceCandidateHelperPresentation.None};
        return result;
    }
}

/// <summary>Two legacy HitBy slots owned by a candidate helper. Timers expire at
/// actionPrepare; the new controller's time is preserved for this frame's contact
/// boundary. No claim of formal collision-host admission.</summary>
public sealed record SourceCandidateHitBySlot(int Slot,int Time,int Postures,int Attacks,bool Exclusion)
{
    internal bool Valid=>Slot is 0 or 1&&Time is -1 or >0 and <=3600&&Postures is >=0 and <=7&&Attacks is >=0 and <=511;
    internal static bool ValidSlots(IReadOnlyList<SourceCandidateHitBySlot>? slots)=>slots==null||
        slots.Count is >=1 and <=2&&slots.All(x=>x!=null&&x.Valid)&&slots.Select(x=>x.Slot).SequenceEqual(slots.Select(x=>x.Slot).Distinct().Order());
    public bool Allows(string posture,string attack)
    {
        int p="SCA".IndexOf(posture,StringComparison.Ordinal);
        if(posture.Length!=1||p<0||attack.Length!=2||!"NSH".Contains(attack[0])||!"ATP".Contains(attack[1]))
            throw new ArgumentException("Invalid source attack.");
        int a=3*"NSH".IndexOf(attack[0])+"ATP".IndexOf(attack[1]);
        bool sca=(Postures&(1<<p))!=0,category=(Attacks&(1<<a))!=0;
        // Native checkHitBySlot uses OR for any negative match, AND for positive.
        return Exclusion?!(sca||category):sca&&category;
    }
    internal static IReadOnlyList<SourceCandidateHitBySlot>? Advance(IReadOnlyList<SourceCandidateHitBySlot>? old,IEnumerable<SourceActionEffect> effects,bool frozen=false)
    {
        var slots=(old??[]).Where(s=>frozen||s.Time!=1).ToDictionary(s=>s.Slot,s=>s with{Time=frozen||s.Time<0?s.Time:s.Time-1});
        foreach(var receipt in effects.Where(e=>e.Kind is "hitby" or "nothitby"))
        {
            int slot=receipt.Values.ContainsKey("value")?0:1;
            int time=receipt.Values.TryGetValue("time",out var t)?t.AsInt:1;
            if(time==0){slots.Remove(slot);continue;}
            string mask=receipt.Values[slot==0?"value":"value2"].Text??throw new InvalidOperationException("Missing HitBy mask.");
            var parts=mask.Split(',');int posture=0,attacks=0;
            foreach(char c in parts[0]){int i="SCA".IndexOf(c);if(i<0)throw new InvalidOperationException("Invalid HitBy posture.");posture|=1<<i;}
            foreach(string token in parts.Skip(1))
            {
                if(token.Length==1&&"NSHA".Contains(token[0]))
                {
                    int i="NSH".IndexOf(token[0]=='A'?'H':token[0]);attacks|=7<<(3*i);
                }
                else if(token.Length==2&&"NSHA".Contains(token[0])&&"ATP".Contains(token[1]))
                {
                    int category="ATP".IndexOf(token[1]);
                    if(token[0]=='A')attacks|=(1<<category)|(1<<(category+3))|(1<<(category+6));
                    else attacks|=1<<(3*"NSH".IndexOf(token[0])+category);
                }
                else throw new InvalidOperationException("Invalid HitBy attack mask.");
            }
            var next=new SourceCandidateHitBySlot(slot,time,posture,attacks,receipt.Kind=="nothitby");
            if(!next.Valid)throw new InvalidOperationException("Unproved candidate HitBy lifetime.");
            slots[slot]=next;
        }
        return slots.Count==0?null:Array.AsReadOnly(slots.Values.OrderBy(s=>s.Slot).ToArray());
    }
}


/// <summary>Authored projectile-only catch register or indefinite protected helper mask. Contact
/// remains an explicit boundary until helper receipt and state transfer are linked.</summary>
public sealed record SourceCandidateHelperOverride(SourceActionEffect Source,int Time)
{
    internal bool ProjectileOnly=>Source.Values.GetValueOrDefault("attr").Text=="SCA,AP";
    internal static string AllAttackMask=>"SCA,NT,ST,HT,NA,SA,HA,NP,SP,HP";
    internal bool Valid=>Source is {Kind:"hitoverride"}&&Source.Values.Count==4&&
        Source.Values.TryGetValue("attr",out var a)&&(a.Text=="SCA,AP"||a.Text==AllAttackMask)&&
        Source.Values.TryGetValue("slot",out var s)&&s.AsInt==0&&
        Source.Values.TryGetValue("stateno",out var target)&&target.AsInt>=0&&
        Source.Values.TryGetValue("time",out var duration)&&(ProjectileOnly?duration.AsInt is >=1 and <=3600&&Time>0&&Time<=duration.AsInt:duration.AsInt==-1&&Time==-1);
    internal static SourceCandidateHelperOverride? Advance(SourceCandidateHelperOverride? old,IEnumerable<SourceActionEffect> effects)
    {
        var next=old is {Time:-1}?old:old is {Time:>1}?old with{Time=old.Time-1}:null;
        foreach(var effect in effects.Where(e=>e.Kind=="hitoverride"))
        {
            next=new(effect,effect.Values["time"].AsInt);
            if(!next.Valid)throw new InvalidOperationException("Invalid helper HitOverride register.");
        }
        return next;
    }
}
