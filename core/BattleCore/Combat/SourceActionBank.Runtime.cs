using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

public sealed partial class SourceActionBank
{
    /// <summary>Execute the first positive tick, including any same-tick transfers and one motion update.</summary>
    public SourceActionStep BeginSelected(SourceActionSelection selection, SourceActionOrigin origin, SourceActionFacts facts)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(origin);
        return new Transaction(this, origin, facts).Run(selection);
    }

    /// <summary>Continue a saved positive phase or replace it with the winner of this frame's external selection.</summary>
    public SourceActionStep Step(SourceActionCursor before, SourceActionFacts facts, SourceActionSelection? selected = null)
    {
        ArgumentNullException.ThrowIfNull(before);
        ValidateCursor(before,facts.BorrowedStateBank);
        Need((!before.ThrowEntryPending||facts.ThrowAuthority!=null)&&(facts.ThrowAuthority==null||facts.ThrowAuthority.Matches(before)), "Throw entry requires the paired capture timeline.");
        return new Transaction(this, before, facts).Run(selected);
    }

    internal static bool RoundStrikeAttribute(string? attr,bool special)
        =>attr is "S,NA" or "C,NA" or "A,NA"||special&&attr is "S,SA" or "C,SA" or "A,SA";

    internal bool OwnsProjectileSite(SourceActionEffect effect)
        =>effect.Kind=="projectile"&&effect.ProjectileOrigin is {} origin&&origin.Frame>=origin.StartedFrame&&
           _states.TryGetValue(effect.State,out var body)&&effect.Site>=0&&effect.Site<body.Sites.Length&&
           body.Sites[effect.Site] is {} site&&site.Barrier==null&&site.Code.Kind=="projectile"&&site.Line==effect.Line&&
           site.Code.Values.Keys.SequenceEqual(effect.Values.Keys)&&effect.Time>=0&&
           site.Code.Values.All(v=>Text(v.Value,"kind") switch
           {
               "string"=>effect.Values[v.Key].Text==v.Value.GetProperty("value").GetString(),
               "number"=>effect.Values[v.Key]==Numeric(Text(v.Value,"value")),
               _=>effect.Values[v.Key].Text==null&&!effect.Values[v.Key].LegacyUndefined&&float.IsFinite(effect.Values[v.Key].AsFloat)
           });

    internal bool OwnsPositiveSuperPause(SourcePositiveScriptPause request)
        =>request.ActionOwner==Identity&&SourceImportedSuperOperands.TryDuration(request.Effect,out _)&&OwnsCapturedContact(request.Effect,"superpause");
    internal bool OwnsHelperSuperPause(SourceActionEffect effect)
        =>SourceImportedSuperOperands.TryHelperStop(effect,out _)&&OwnsCapturedContact(effect,"superpause");
    internal bool OwnsPositivePause(SourceScriptPauseRequest request)
    {
        if(!request.Valid||request.Positive is not {} origin||origin.ActionOwner!=Identity)return false;
        var effect=origin.Effect;
        return _states.TryGetValue(effect.State,out var body)&&effect.Site>=0&&effect.Site<body.Sites.Length&&
            body.Sites[effect.Site] is {Barrier:null,CallPath:null,CallOrdinal:0} site&&site.Code.Kind=="pause"&&site.Line==effect.Line&&
            site.Code.Values.Keys.SequenceEqual(effect.Values.Keys)&&site.Code.Values.All(v=>Text(v.Value,"kind") switch
            {
                "number"=>effect.Values[v.Key]==Numeric(Text(v.Value,"value")),
                _=>effect.Values[v.Key].Text==null&&!effect.Values[v.Key].LegacyUndefined&&float.IsFinite(effect.Values[v.Key].AsFloat)
            });
    }

    internal bool OwnsPositiveHelperBirth(SourceRootHelperBirth birth)
    {
        if(birth.Phase!=0||birth.Archive!=Archive||birth.ActionOwner!=Identity||birth.CreatorState is not int state||
           birth.CreatorSite is not int index||!_states.TryGetValue(state,out var body)||index<0||index>=body.Sites.Length)return false;
        var site=body.Sites[index];
        if(site.Barrier!=null||site.Code.Kind!="helper"||site.Line!=birth.SourceLine)return false;
        var values=site.Code.Values;
        bool LiteralMatches(string key,int actual)=>Text(values[key],"kind")!="number"||Numeric(Text(values[key],"value")).AsInt==actual;
        return (!values.ContainsKey("size.xscale")||Profile.ScaleX==1&&Profile.ScaleY==1)&&Text(values["name"],"value")==birth.Name&&LiteralMatches("id",birth.SourceId)&&LiteralMatches("stateno",birth.EntryState)&&
            LiteralMatches("keyctrl",birth.KeyControl?1:0)&&LiteralMatches("pausemovetime",birth.PauseMoveTime)&&LiteralMatches("supermovetime",birth.SuperMoveTime);
    }

    internal bool OwnsHelperOverride(SourceActionEffect effect)=>OwnsCapturedContact(effect,"hitoverride")&&
        effect.Values["slot"].AsInt==0&&_states.TryGetValue(effect.Values["stateno"].AsInt,out var dest)&&Text(dest.Header["type"],"value")=="S"&&
        (effect.Values["attr"].Text=="SCA,AP"&&effect.Values["time"].AsInt is >=1 and <=3600&&
         Text(dest.Header["movetype"],"value")=="A"&&Text(dest.Header["physics"],"value")=="S"||
         effect.Values["attr"].Text==SourceCandidateHelperOverride.AllAttackMask&&effect.Values["time"].AsInt==-1&&
         Text(dest.Header["movetype"],"value")=="I"&&Text(dest.Header["physics"],"value")=="N"&&
         dest.Sites.Any(s=>s.Barrier==null&&s.Code.Kind=="destroyself")&&
         dest.Sites.All(s=>s.Barrier==null&&s.Code.Kind is "destroyself" or "nothitby" or "assertspecial"));
    internal bool OwnsReversal(SourceActionEffect effect)=>OwnsCapturedContact(effect,"reversaldef");
    private bool ReversalDestination(int from,int target)
        =>_states.TryGetValue(from,out var origin)&&origin.Sites.Any(s=>s.Barrier==null&&s.Code.Kind=="reversaldef"&&LiteralSite(s,"p1stateno")==target)&&
          _states.TryGetValue(target,out var body)&&Text(body.Header["type"],"value")=="S"&&Text(body.Header["movetype"],"value")=="A"&&
          Text(body.Header["physics"],"value")=="S"&&!body.Header.ContainsKey("hitcountpersist")&&!body.Header.ContainsKey("movehitpersist")&&
          !body.Header.ContainsKey("hitdefpersist")&&body.Sites.All(s=>!s.Code.IgnoreHitPause);
    internal bool OwnsReversalTransfer(SourceActionEffect effect)
        =>OwnsReversal(effect)&&effect.Values.TryGetValue("p1stateno",out var target)&&
          effect.Values.GetValueOrDefault("numhits").AsInt is 0 or 1&&ReversalDestination(effect.State,target.AsInt);
    internal SourceActionCursor PrepareReversalEntry(SourceActionCursor before,SourceActionEffect effect)
    {
        ValidateCursor(before);
        Need(OwnsReversalTransfer(effect)&&before.ActiveReversal==effect&&before.Execution.MoveType=="A"&&
            before.Execution.StateType=="S"&&before.Y==0&&before.BorrowedStateOwner==null&&before.BorrowedAnimation==null&&
            !before.ReversalEntryPending&&before.ActiveHit==null&&before.InheritedHit==null,"Unproved root reversal destination.");
        int target=effect.Values["p1stateno"].AsInt;var body=_states[target];
        var counts=before.HitCounts??throw new InvalidOperationException("Unknown reversal hit counts.");
        var execution=new SourceActionState(Move(target),before.Frame,before.Execution.Variables,
            Enumerable.Repeat(-1,body.Ordinary).ToArray(),-1,"A","S",0,Enumerable.Repeat(-1,body.Motion).ToArray())
            {RepeatCounters=body.Repeats?new int[body.Ordinary]:null};
        var pending=before with{State=target,PreviousState=before.State,Time=0,Control=false,Execution=execution,
            ActiveReversal=null,MotionRepeatCounters=body.RepeatsMotion?new int[body.Motion]:null,ReversalEntryPending=true,
            HitCounts=counts with{Hits=checked(counts.Hits+effect.Values["numhits"].AsInt),UniqueHits=checked(counts.UniqueHits+1)}};
        ValidateCursor(pending);return pending;
    }
    internal bool OwnsThrowBindToTarget(SourceActionEffect effect)=>OwnsCapturedContact(effect,"bindtotarget");
    internal bool OwnsThrowBind(SourceActionEffect effect)=>OwnsCapturedContact(effect,"targetbind");
    internal bool OwnsThrowTargetState(SourceActionEffect effect)=>OwnsCapturedContact(effect,"targetstate");
    internal bool OwnsThrowLifeAdd(SourceActionEffect effect)=>OwnsCapturedContact(effect,"targetlifeadd");
    internal bool OwnsThrowFightFx(SourceActionEffect effect)=>OwnsCapturedContact(effect,"fightfxexplod");
    internal bool OwnsRootHit(SourceActionEffect effect)=>OwnsCapturedContact(effect,"hitdef");
    internal bool OwnsRootSound(SourceActionEffect effect)=>effect.Kind is "playsnd" or "stopsnd"&&OwnsCapturedContact(effect,effect.Kind);
    internal bool OwnsHelperSound(SourceActionEffect effect)=>(effect.Values.Count==3||effect.Values.Count==4&&effect.Values.TryGetValue("abspan",out var center)&&center.AsFloat==0)&&
        effect.Values.TryGetValue("value.bank",out var bank)&&bank.Text=="S"&&
        effect.Values.TryGetValue("value.group",out var group)&&group.AsInt>=0&&
        effect.Values.TryGetValue("value.number",out var number)&&number.AsInt>=0&&OwnsCapturedContact(effect,"playsnd");

    internal bool OwnsHelperHit(SourceActionEffect effect)=>
        effect.Values.TryGetValue("attr",out var attr)&&
        (attr.Text is "S,SP" or "C,SP" or "A,SP" or "A,HP"||attr.Text=="S,HP"&&OwnsConditionalHelperReceiverEffect(effect))&&
        OwnsCapturedContact(effect,"hitdef");

    // Authorizes the live helper activation inventory only. The contact host
    // must separately prove the actual recipient transfer and payment.
    internal bool OwnsConditionalHelperReceiverEffect(SourceActionEffect effect)
    {
        if(!OwnsCapturedContact(effect,"hitdef")||!_states.TryGetValue(effect.State,out var body)||
            Text(body.Header["movetype"],"value")!="A"||Text(body.Header["type"],"value") is not ("S" or "A")||
            !effect.Values.TryGetValue("attr",out var attr)||attr.Text!="S,HP"||
            !effect.Values.TryGetValue("p2getp1state",out var owner)||owner.Text!=null||owner.LegacyUndefined||owner.AsInt!=1||
            !effect.Values.TryGetValue("p2stateno",out var target)||target.Text!=null||target.LegacyUndefined||target.AsFloat!=target.AsInt||
            effect.Values.ContainsKey("p1stateno")||effect.Values.GetValueOrDefault("hitpauseattacker").AsInt!=0)return false;
        return ConditionalHelperPostureTargets(effect.State,effect.Site) is {} pair&&(target.AsInt==pair.Ground||target.AsInt==pair.Air);
    }

    internal (int Ground,int Air)? ConditionalHelperPostureTargets(int state,int siteIndex)
    {
        if(!_states.TryGetValue(state,out var body)||siteIndex<0||siteIndex>=body.Sites.Length||
            Text(body.Header["movetype"],"value")!="A"||Text(body.Header["type"],"value") is not ("S" or "A"))return null;
        var site=body.Sites[siteIndex];var f=site.Code.Values;
        if(site.Barrier!=null||site.Code.Kind!="hitdef"||!f.TryGetValue("attr",out var attr)||Text(attr,"value")!="S,HP"||
            LiteralSite(site,"p2getp1state")!=1||f.ContainsKey("p1stateno")||
            f.ContainsKey("hitpauseattacker")&&LiteralSite(site,"hitpauseattacker")!=0||!f.TryGetValue("p2stateno",out var e)||
            Text(e,"kind")!="call"||Text(e,"value")!="ifelse")return null;
        var args=e.GetProperty("args");
        if(args.GetArrayLength()!=3||Text(args[0],"kind")!="binary"||Text(args[0],"value")!="!=")return null;
        var cmp=args[0].GetProperty("args");
        if(cmp.GetArrayLength()!=2||Text(cmp[0],"kind")!="symbol"||Text(cmp[0],"value")!="p2statetype"||
            Text(cmp[1],"kind")!="string"||Text(cmp[1],"value")!="A"||Text(args[1],"kind")!="number"||Text(args[2],"kind")!="number"||
            !int.TryParse(Text(args[1],"value"),out int ground)||!int.TryParse(Text(args[2],"value"),out int air)||ground==air||
            !BorrowedReactionCandidates.Contains(ground)||!BorrowedReactionCandidates.Contains(air)||
            !_states.TryGetValue(ground,out var g)||Text(g.Header["type"],"value")!="S"||
            !_states.TryGetValue(air,out var a)||Text(a.Header["type"],"value")!="A")return null;
        return (ground,air);
    }

    // Standing stationary foreign state. Its later launch is still a separate
    // source execution boundary; prove the bounded palette and authored AIR.
    internal bool OwnsConditionalHelperParalysisBody(int state)
    {
        if(!BorrowedReactionCandidates.Contains(state)||!_states.TryGetValue(state,out var b)||
            Text(b.Header["type"],"value")!="S"||Text(b.Header["movetype"],"value")!="H"||Text(b.Header["physics"],"value")!="N"||
            b.Header.Count!=6||b.Sites.Length!=6)return false;
        bool Zero(string key)=>b.Header.TryGetValue(key,out var v)&&Text(v,"kind")=="number"&&Text(v,"value")=="0";
        if(!Zero("x")||!Zero("y")||!Zero("ctrl")||b.Sites.Any(s=>s.Barrier!=null||s.Code.Persistent!=1||s.CallPath!=null))return false;
        static bool At(Site site,string symbol,string op,int n)
        {
            var e=site.Code.Condition;if(Text(e,"kind")!="binary"||Text(e,"value")!=op)return false;
            var a=e.GetProperty("args");return a.GetArrayLength()==2&&Text(a[0],"kind")=="symbol"&&Text(a[0],"value")==symbol&&Text(a[1],"kind")=="number"&&Text(a[1],"value")==n.ToString(CultureInfo.InvariantCulture);
        }
        var sites=b.Sites;
        return sites[0].Code.Kind=="null"&&At(sites[0],"pos y","!=",0)&&sites[0].Code.Values.Count==0&&
            sites[1].Code.Kind=="varset"&&At(sites[1],"time","=",1)&&sites[1].Code.Values.Count==1&&
            sites[1].Code.Values.Keys.Single().StartsWith("var(",StringComparison.Ordinal)&&LiteralSite(sites[1],sites[1].Code.Values.Keys.Single())==1&&
            sites[2].Code.Kind=="null"&&At(sites[2],"time","=",0)&&sites[2].Code.Values.Count==0&&
            sites[3].Code.Kind=="changeanim2"&&At(sites[3],"time","=",0)&&sites[3].Code.Values.Count==1&&LiteralSite(sites[3],"value") is int anim&&
            _air.TryGetValue(anim,out var holdAir)&&holdAir.FiniteNonAttackingHold&&
            sites[4].Code.Kind=="palfx"&&sites[4].Code.IgnoreHitPause&&Text(sites[4].Code.Condition,"kind")=="number"&&Text(sites[4].Code.Condition,"value")=="1"&&
            sites[4].Code.Values.Count==8&&new[]{"time","color","add","add.2","add.3","mul","mul.2","mul.3"}.All(sites[4].Code.Values.ContainsKey)&&
            LiteralSite(sites[4],"time")==1&&LiteralSite(sites[4],"color")==1&&
            sites[5].Code.Kind=="changestate"&&At(sites[5],"animtime","=",0)&&sites[5].Code.Values.Count==2&&LiteralSite(sites[5],"ctrl")==0&&
            LiteralSite(sites[5],"value") is int release&&BorrowedReactionCandidates.Contains(release)&&_states.TryGetValue(release,out var launched)&&
            Text(launched.Header["type"],"value")=="A"&&Text(launched.Header["movetype"],"value")=="H"&&Text(launched.Header["physics"],"value")=="N"&&
            sites.Where((_,i)=>i!=4).All(t=>!t.Code.IgnoreHitPause);
    }

    internal bool OwnsConditionalHelperReleaseState(int entry,int release)
        =>OwnsConditionalHelperParalysisBody(entry)&&_states.TryGetValue(entry,out var body)&&LiteralSite(body.Sites[^1],"value")==release;

    internal bool OwnsHistoricalConditionalHelperHold(SourceRootHelperBirth birth,int state,int index,int activationTime,int contactTime,int target)
        =>OwnsPositiveHelperBirth(birth)&&activationTime>=0&&contactTime>activationTime&&
            ConditionalHelperPostureTargets(state,index) is {} pair&&pair.Ground==target&&OwnsConditionalHelperParalysisBody(target);

    private bool OwnsCapturedContact(SourceActionEffect effect,string kind)
        =>effect.Kind==kind&&effect.Time>=0&&_states.TryGetValue(effect.State,out var body)&&effect.Site>=0&&effect.Site<body.Sites.Length&&
          body.Sites[effect.Site] is {} site&&site.Barrier==null&&site.Code.Kind==kind&&site.Line==effect.Line&&
          site.Code.Values.Keys.SequenceEqual(effect.Values.Keys)&&site.Code.Values.All(v=>Text(v.Value,"kind") switch
          {
              "string"=>effect.Values[v.Key].Text==v.Value.GetProperty("value").GetString(),
              "number"=>effect.Values[v.Key]==Numeric(Text(v.Value,"value")),
              _=>effect.Values[v.Key].Text==null&&!effect.Values[v.Key].LegacyUndefined&&float.IsFinite(effect.Values[v.Key].AsFloat)
          });
    // Some native anti-air states keep StateDef physics S while switching
    // StateType to A and explicitly integrate vertical velocity. Allow only
    // their authored descending floor crossing into a state that resets y.
    internal bool HasAuthoredFloorExit(int state,int? requiredTarget=null)
    {
        if(!_states.TryGetValue(state,out var body))return false;
        static bool Compare(JsonElement expr,string op,string symbol)
        {
            if(Text(expr,"kind")!="binary"||Text(expr,"value")!=op)return false;
            var args=expr.GetProperty("args");
            return args.GetArrayLength()==2&&Text(args[0],"kind")=="symbol"&&Text(args[0],"value")==symbol&&Text(args[1],"kind")=="number"&&Text(args[1],"value")=="0";
        }
        foreach(var site in body.Sites)
        {
            if(site.Barrier!=null||site.Code.Kind!="changestate"||!site.Code.Values.TryGetValue("value",out var value)||
                Text(value,"kind")!="number"||!int.TryParse(Text(value,"value"),out int target)||requiredTarget is int expected&&target!=expected||!_states.TryGetValue(target,out var landing)||
                Text(landing.Header["type"],"value")!="S"||Text(landing.Header["physics"],"value")!="S")continue;
            var condition=site.Code.Condition;
            if(Text(condition,"kind")!="binary"||Text(condition,"value")!="&&")continue;
            var args=condition.GetProperty("args");
            if(Compare(args[0],">","vel y")&&Compare(args[1],">=","pos y")&&
                landing.Sites.Any(t=>t.Barrier==null&&t.Code.Kind=="posset"&&Compare(t.Code.Condition,"=","time")&&
                    t.Code.Values.TryGetValue("y",out var y)&&Text(y,"kind")=="number"&&Text(y,"value")=="0"))return true;
        }
        return false;
    }
    // A foreign air-fall controller can keep descending past y=0 until its
    // authored SelfState threshold, as long as the actual receiver's state
    // has a proved entry-time floor reset. No replacement or clamping.
    internal (int Target,int Site,int Line,int Threshold)? BorrowedSelfFloorExit(int state,int anim,SourceActionBank receiver,int? borrowedAirTime=null,int? borrowedStateTime=null)
    {
        if(!BorrowedReactionCandidates.Contains(state)||!_states.TryGetValue(state,out var body)||
            Text(body.Header["movetype"],"value")!="H"||Text(body.Header["type"],"value")!="A"||Text(body.Header["physics"],"value")!="N")return null;
        static int? Num(JsonElement node)=>Text(node,"kind")=="number"&&int.TryParse(Text(node,"value"),out int n)?n:null;
        static bool Comparison(JsonElement node,string op,string symbol,out JsonElement rhs)
        {
            rhs=default;
            if(Text(node,"kind")!="binary"||Text(node,"value")!=op)return false;
            var a=node.GetProperty("args");
            if(a.GetArrayLength()!=2||Text(a[0],"kind")!="symbol"||Text(a[0],"value")!=symbol)return false;
            rhs=a[1];return true;
        }
        bool? AnimTest(JsonElement node)
        {
            var a=node.GetProperty("args");
            if(Text(node,"kind")=="binary"&&Text(node,"value")=="||"&&a.GetArrayLength()==2)
            {
                var l=AnimTest(a[0]);var r=AnimTest(a[1]);return l.HasValue&&r.HasValue?l.Value||r.Value:null;
            }
            if(Text(node,"kind")=="interval"&&Text(node,"value")=="=[]"&&a.GetArrayLength()==3&&
                Text(a[0],"kind")=="symbol"&&Text(a[0],"value")=="anim"&&Num(a[1]) is int low&&Num(a[2]) is int high&&low<=high)
                return anim>=low&&anim<=high;
            return null;
        }
        int? Threshold(JsonElement node)
        {
            if(Num(node) is int literal)return literal;
            if(Text(node,"kind")!="call"||Text(node,"value")!="ifelse")return null;
            var a=node.GetProperty("args");
            if(a.GetArrayLength()!=3||AnimTest(a[0]) is not bool flag||Num(a[1]) is not int yes||Num(a[2]) is not int no||
                yes is <0 or >25||no is <0 or >25)return null;
            return flag?yes:no;
        }
        for(int i=0;i<body.Sites.Length;i++)
        {
            var site=body.Sites[i];
            if(site.Barrier!=null||site.Code.Kind!="selfstate"||site.Code.Values.Count!=1||
                !site.Code.Values.TryGetValue("value",out var value)||Num(value) is not int target||target is not (5100 or 5110)||
                !receiver._states.TryGetValue(target,out var landing)||Text(landing.Header["movetype"],"value")!="H"||
                Text(landing.Header["type"],"value")!="L"||Text(landing.Header["physics"],"value")!="N")continue;
            var cond=site.Code.Condition;
            if(Text(cond,"kind") is not ("binary" or "group")||Text(cond,"value")!="&&")continue;
            var args=cond.GetProperty("args");
            bool Downward(JsonElement node)
            {
                if(Comparison(node,">","vel y",out var vy)&&Num(vy)==0)return true;
                if(Text(node,"kind") is not ("binary" or "group")||Text(node,"value")!="&&")return false;
                var parts=node.GetProperty("args");
                if(parts.GetArrayLength()!=2||!Comparison(parts[1],">","vel y",out vy)||Num(vy)!=0)return false;
                var condition=parts[0];
                // Some native foreign launch tails require the actual StateTime
                // to have advanced before downward floor exit.
                if(Comparison(condition,">","time",out var elapsed)&&Num(elapsed)==0)
                    return borrowedStateTime is >0;
                if(borrowedAirTime is not int clock||!_air.TryGetValue(anim,out var air)||
                    Text(condition,"kind")!="legacy-animelem"||Text(condition,"value")!=">=")return false;
                var terms=condition.GetProperty("args");
                return terms.GetArrayLength()==2&&Num(terms[0]) is int elem&&Num(terms[1])==0&&
                    air.ContainsElement(elem)&&air.ElementTime(clock,elem)>=0;
            }
            if(args.GetArrayLength()!=2||
                !(target==5100&&Downward(args[0])||
                  target==5110&&Comparison(args[0],">","time",out var time)&&Num(time) is >=0 and <=12)||
                !Comparison(args[1],">=","pos y",out var rhs)||Threshold(rhs) is not int threshold||threshold is <0 or >25||target==5110&&threshold!=0)continue;
            if(landing.Sites.Any(reset=>reset.Barrier==null&&reset.Code.Kind=="posset"&&reset.Code.Values.Count==1&&
                reset.Code.Values.TryGetValue("y",out var y)&&Num(y)==0&&Comparison(reset.Code.Condition,"=","time",out var t)&&Num(t)==0))
                return (target,i,site.Line,threshold);
        }
        return null;
    }

    internal (int Target,int Site,int Line)? BorrowedFloorExit(int state)
    {
        if(!BorrowedReactionCandidates.Contains(state)||!_states.TryGetValue(state,out var body)||
            Text(body.Header["movetype"],"value")!="H"||Text(body.Header["type"],"value") is not ("A" or "L")||Text(body.Header["physics"],"value")!="N")return null;
        static bool Compare(JsonElement expr,string op,string symbol)
        {
            if(Text(expr,"kind")!="binary"||Text(expr,"value")!=op)return false;
            var args=expr.GetProperty("args");
            return args.GetArrayLength()==2&&Text(args[0],"kind")=="symbol"&&Text(args[0],"value")==symbol&&Text(args[1],"kind")=="number"&&Text(args[1],"value")=="0";
        }
        for(int index=0;index<body.Sites.Length;index++)
        {
            var site=body.Sites[index];
            if(site.Barrier!=null||site.Code.Kind!="changestate"||site.Code.Values.Count!=1||
                !site.Code.Values.TryGetValue("value",out var v)||Text(v,"kind")!="number"||
                !int.TryParse(Text(v,"value"),out int target)||!BorrowedReactionCandidates.Contains(target)||!_states.TryGetValue(target,out var landing)||
                Text(landing.Header["movetype"],"value")!="H"||Text(landing.Header["type"],"value")!="L"||Text(landing.Header["physics"],"value")!="N")continue;
            var cond=site.Code.Condition;
            if(Text(cond,"kind")!="binary"||Text(cond,"value")!="&&")continue;
            var args=cond.GetProperty("args");
            if(args.GetArrayLength()!=2||!Compare(args[0],">","vel y")||!Compare(args[1],">=","pos y"))continue;
            // A source landing may install its borrowed AIR animation before its
            // entry-time floor reset. Prove the one literal visual-only prefix;
            // no other controller or dynamic destination may precede the reset.
            int resetIndex=0;
            if(landing.Sites.FirstOrDefault() is {} visual&&visual.Barrier==null&&visual.Code.Kind=="changeanim2"&&
               Compare(visual.Code.Condition,"=","time")&&visual.Code.Values.Count==1&&
               visual.Code.Values.TryGetValue("value",out var anim)&&Text(anim,"kind")=="number"&&
               int.TryParse(Text(anim,"value"),out int animation)&&animation>=0&&HasKnownAction(animation))resetIndex=1;
            if(landing.Sites.ElementAtOrDefault(resetIndex) is {} reset&&reset.Barrier==null&&reset.Code.Kind=="posset"&&Compare(reset.Code.Condition,"=","time")&&
                reset.Code.Values.Count==1&&reset.Code.Values.TryGetValue("y",out var y)&&Text(y,"kind")=="number"&&Text(y,"value")=="0")
                return (target,index,site.Line);
        }
        return null;
    }
    internal bool OwnsHistoricalProjectile(int state,int index,int activationTime,int contactTime)
        =>activationTime>=0&&contactTime>activationTime&&_states.TryGetValue(state,out var body)&&index>=0&&index<body.Sites.Length&&
          body.Sites[index].Barrier==null&&body.Sites[index].Code.Kind=="projectile";

    internal bool OwnsHistoricalHelperHitDef(SourceRootHelperBirth birth,int state,int index,int activationTime,int contactTime)
        =>OwnsPositiveHelperBirth(birth)&&activationTime>=0&&contactTime>activationTime&&_states.TryGetValue(state,out var body)&&
          index>=0&&index<body.Sites.Length&&body.Sites[index].Barrier==null&&body.Sites[index].Code.Kind=="hitdef"&&
          body.Sites[index].Code.Values.TryGetValue("attr",out var attr)&&Text(attr,"kind")=="string"&&Text(attr,"value") is "S,SP" or "C,SP" or "A,SP" or "A,HP";

    internal bool OwnsHistoricalGroundHitDef(int state,int index,int activationTime,int contactTime,bool special=false)
        =>activationTime>=0&&contactTime>activationTime&&_states.TryGetValue(state,out var body)&&
          index>=0&&index<body.Sites.Length&&body.Sites[index].Barrier==null&&
          body.Sites[index].Code.Kind=="hitdef"&&body.Sites[index].Code.Values.TryGetValue("attr",out var attr)&&
          Text(attr,"kind")=="string"&&RoundStrikeAttribute(Text(attr,"value"),special);

    internal bool OwnsHistoricalBorrowedHitDef(int state,int index,int activationTime,int contactTime,int target)
    {
        if(!OwnsHistoricalGroundHitDef(state,index,activationTime,contactTime,true)||!BorrowedReactionCandidates.Contains(target))return false;
        var values=_states[state].Sites[index].Code.Values;
        bool Literal(string key,int expected)=>values.TryGetValue(key,out var v)&&Text(v,"kind")=="number"&&
            int.TryParse(Text(v,"value"),System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out int n)&&n==expected;
        return Literal("p2stateno",target)&&(!values.ContainsKey("p2getp1state")||Literal("p2getp1state",1))&&
            (!values.ContainsKey("keepstate")||Literal("keepstate",0));
    }

    // A neutral foreign hold freezes motion and returns by authored AIR time.
    // This proof grants no hit, payment or target-binding authority by itself.
    internal bool OwnsBorrowedAirNeutralHold(int state)
    {
        if(!BorrowedReactionCandidates.Contains(state)||!_states.TryGetValue(state,out var body)||
            body.Header.Count!=5||Text(body.Header["type"],"value")!="A"||Text(body.Header["movetype"],"value")!="H"||
            Text(body.Header["physics"],"value")!="N"||body.Sites.Length!=4)return false;
        bool Zero(string key)=>body.Header.TryGetValue(key,out var v)&&Text(v,"kind")=="number"&&Text(v,"value")=="0";
        if(!Zero("x")||!Zero("y"))return false;
        static bool At(Site site,string symbol)
        {
            var e=site.Code.Condition;
            if(site.Barrier!=null||site.Code.Persistent!=1||site.Code.IgnoreHitPause||site.CallPath!=null||
                Text(e,"kind")!="binary"||Text(e,"value")!="=")return false;
            var a=e.GetProperty("args");
            return a.GetArrayLength()==2&&Text(a[0],"kind")=="symbol"&&Text(a[0],"value")==symbol&&
                Text(a[1],"kind")=="number"&&Text(a[1],"value")=="0";
        }
        var v=body.Sites[0];var p=body.Sites[1];var a=body.Sites[2];var exit=body.Sites[3];
        return v.Code.Kind=="velset"&&At(v,"time")&&v.Code.Values.Count==2&&LiteralSite(v,"x")==0&&LiteralSite(v,"y")==0&&
            p.Code.Kind=="posset"&&At(p,"time")&&p.Code.Values.Count==1&&LiteralSite(p,"y")==0&&
            a.Code.Kind=="changeanim2"&&At(a,"time")&&a.Code.Values.Count==1&&LiteralSite(a,"value") is int anim&&
            _air.TryGetValue(anim,out var air)&&air.FiniteNonAttackingHold&&
            exit.Code.Kind=="selfstate"&&At(exit,"animtime")&&exit.Code.Values.Count==2&&LiteralSite(exit,"value")==0&&LiteralSite(exit,"ctrl")==1;
    }

    // A capture strike has no combo-count or damage contribution, but it
    // still produces MoveHit and an actual borrowed receiver state. Require
    // a following own state selected by that exact MoveHit read.
    internal int? BorrowedAirNeutralHoldContinuation(int state,int siteIndex,int target)
    {
        if(!OwnsBorrowedAirNeutralHold(target)||!_states.TryGetValue(state,out var root)||
            Text(root.Header["type"],"value")!="S"||Text(root.Header["movetype"],"value")!="A"||
            siteIndex<0||siteIndex>=root.Sites.Length)return null;
        var s=root.Sites[siteIndex];var fields=s.Code.Values;
        bool Flag(string key,string text)=>fields.TryGetValue(key,out var v)&&Text(v,"kind")=="string"&&Text(v,"value")==text;
        bool Int(string key,int value,int fallback=0)=>fields.ContainsKey(key)?LiteralSite(s,key)==value:fallback==value;
        if(s.Barrier!=null||s.Code.Kind!="hitdef"||s.Code.IgnoreHitPause||
            !Flag("attr","S,HA")||!Flag("priority.type","HIT")||!Flag("guardflag","MA")||!Flag("hitflag","MAF")||
            !Int("priority",5,4)||!Int("numhits",0,1)||!Int("damage",0)||!Int("guarddamage",0)||!Int("getpower",0,-1)||
            !Int("p2stateno",target,-1)||!Int("p2getp1state",1,1)||!Int("fall",0)||!Int("keepstate",0)||
            !Int("p2facing",1)||!Int("ground.velocity",0,-1)||!Int("ground.velocity.2",0,-1)||
            !Int("air.velocity",0,-1)||!Int("air.velocity.2",0,-1)||
            fields.ContainsKey("p1stateno")||fields.ContainsKey("chainid")||fields.ContainsKey("nochainid")||
            fields.Keys.Any(k=>k.StartsWith("snap",StringComparison.Ordinal)||k.StartsWith("mindist",StringComparison.Ordinal)||k.StartsWith("maxdist",StringComparison.Ordinal)))return null;
        bool MoveHitOne(Site branch)
        {
            var e=branch.Code.Condition;
            if(branch.Barrier!=null||branch.Code.Kind!="changestate"||branch.Code.Persistent!=1||branch.Code.IgnoreHitPause||
                branch.Code.Values.Count!=1||Text(e,"kind")!="binary"||Text(e,"value")!="=")return false;
            var args=e.GetProperty("args");
            return args.GetArrayLength()==2&&Text(args[0],"kind")=="symbol"&&Text(args[0],"value")=="movehit"&&
                Text(args[1],"kind")=="number"&&Text(args[1],"value")=="1";
        }
        var successors=root.Sites.Skip(siteIndex+1).Where(MoveHitOne).ToArray();
        if(successors.Length!=1||LiteralSite(successors[0],"value") is not int next||
            !_states.TryGetValue(next,out var body)||Text(body.Header["type"],"value")!="S"||
            Text(body.Header["movetype"],"value")!="A"||
            !body.Sites.Any(x=>x.Barrier==null&&x.Code.Kind=="targetbind")||
            !body.Sites.Any(x=>x.Barrier==null&&x.Code.Kind=="hitdef"&&LiteralSite(x,"p2stateno")==target))return null;
        return next;
    }

    // A counted, nonlethal continuation strike may retarget the same
    // authenticated neutral-hold graph to another proved stationary H body.
    internal bool OwnsBorrowedAirNeutralHoldRepeat(int state,int siteIndex,int target)
    {
        if(!OwnsBorrowedAirNeutralHold(target)||!_states.TryGetValue(state,out var body)||
            Text(body.Header["type"],"value")!="S"||Text(body.Header["movetype"],"value")!="A"||
            siteIndex<0||siteIndex>=body.Sites.Length)return false;
        var s=body.Sites[siteIndex];var f=s.Code.Values;
        bool Flag(string key,string text)=>f.TryGetValue(key,out var v)&&Text(v,"kind")=="string"&&Text(v,"value")==text;
        bool Int(string key,int value,int fallback=0)=>f.ContainsKey(key)?LiteralSite(s,key)==value:fallback==value;
        return s.Barrier==null&&s.Code.Kind=="hitdef"&&!s.Code.IgnoreHitPause&&Flag("attr","S,HA")&&
            Flag("hitflag","MAF")&&Flag("priority.type","HIT")&&Flag("ground.type","LOW")&&Int("priority",3,4)&&
            !f.ContainsKey("guardflag")&&Int("numhits",1,1)&&LiteralSite(s,"damage") is >0 and <=10000&&
            Int("guarddamage",0)&&Int("getpower",0,-1)&&Int("kill",0,1)&&
            Int("p2stateno",target,-1)&&Int("p2getp1state",1,1)&&Int("fall",0)&&Int("air.fall",0)&&Int("keepstate",0)&&
            Int("ground.velocity",0,-1)&&Int("ground.velocity.2",0)&&Int("air.velocity",0)&&Int("air.velocity.2",0)&&
            !f.ContainsKey("p1stateno")&&!f.ContainsKey("chainid")&&!f.ContainsKey("nochainid")&&
            !f.Keys.Any(k=>k.StartsWith("snap",StringComparison.Ordinal)||k.StartsWith("mindist",StringComparison.Ordinal)||k.StartsWith("maxdist",StringComparison.Ordinal))&&
            body.Sites.Any(t=>t.Barrier==null&&t.Code.Kind=="targetbind");
    }

    internal bool OwnsBorrowedAirNeutralHoldRelease(int state,int siteIndex)
    {
        if(!_states.TryGetValue(state,out var body)||Text(body.Header["type"],"value")!="S"||
            Text(body.Header["movetype"],"value")!="A"||siteIndex<0||siteIndex>=body.Sites.Length)return false;
        var s=body.Sites[siteIndex];var f=s.Code.Values;
        bool Flag(string key,string text)=>f.TryGetValue(key,out var v)&&Text(v,"kind")=="string"&&Text(v,"value")==text;
        bool Int(string key,int value,int fallback=0)=>f.ContainsKey(key)?LiteralSite(s,key)==value:fallback==value;
        bool Negative(string key)=>f.TryGetValue(key,out var e)&&Text(e,"kind")=="unary"&&Text(e,"value")=="-"&&
            e.GetProperty("args").GetArrayLength()==1&&Text(e.GetProperty("args")[0],"kind")=="number"&&
            Numeric(Text(e.GetProperty("args")[0],"value")).AsFloat is >0 and <=64;
        return s.Barrier==null&&s.Code.Kind=="hitdef"&&!s.Code.IgnoreHitPause&&Flag("attr","S,HA")&&
            Flag("hitflag","MAF")&&Flag("priority.type","HIT")&&Flag("ground.type","HIGH")&&Int("priority",3,4)&&
            !f.ContainsKey("guardflag")&&Int("numhits",1,1)&&LiteralSite(s,"damage") is >0 and <=10000&&
            Int("guarddamage",0)&&Int("getpower",0,-1)&&Int("fall",1)&&Int("fall.recover",0,1)&&
            Negative("air.velocity")&&Negative("air.velocity.2")&&Negative("ground.velocity")&&Negative("ground.velocity.2")&&
            !f.ContainsKey("p1stateno")&&!f.ContainsKey("p2stateno")&&Int("keepstate",0)&&
            !f.ContainsKey("chainid")&&!f.ContainsKey("nochainid")&&
            !f.Keys.Any(k=>k.StartsWith("snap",StringComparison.Ordinal)||k.StartsWith("mindist",StringComparison.Ordinal)||k.StartsWith("maxdist",StringComparison.Ordinal))&&
            body.Sites.Any(t=>t.Barrier==null&&t.Code.Kind=="targetbind");
    }

    // A ground fall contact may be redirected before the receiver runs its
    // pending common hit entry. Only a proven foreign A/H/N launch with a
    // zero-velocity header and authored negative vertical impulse qualifies.
    internal bool OwnsGroundBorrowedLaunch(int state)
    {
        if(!BorrowedReactionCandidates.Contains(state)||!_states.TryGetValue(state,out var body)||
            Text(body.Header["type"],"value")!="A"||Text(body.Header["movetype"],"value")!="H"||
            Text(body.Header["physics"],"value")!="N")return false;
        bool Zero(string key)=>body.Header.TryGetValue(key,out var v)&&Text(v,"kind")=="number"&&Numeric(Text(v,"value")).AsFloat==0;
        if(!Zero("x")||!Zero("y"))return OwnsShakeThenGroundBorrowedLaunch(body);
        static bool Number(JsonElement n,int value)=>Text(n,"kind")=="number"&&Text(n,"value")==value.ToString(CultureInfo.InvariantCulture);
        bool ChangeAtEntry(Site site)
        {
            var c=site.Code.Condition;
            return site.Barrier==null&&site.Code.Kind=="changeanim2"&&site.Code.Values.Count==1&&
                LiteralSite(site,"value") is int anim&&_air.ContainsKey(anim)&&Text(c,"kind")=="binary"&&Text(c,"value")=="="&&
                c.GetProperty("args").GetArrayLength()==2&&Text(c.GetProperty("args")[0],"kind")=="symbol"&&
                Text(c.GetProperty("args")[0],"value")=="time"&&Number(c.GetProperty("args")[1],0);
        }
        return body.Sites.Any(ChangeAtEntry)&&body.Sites.Any(site=>site.Barrier==null&&!site.Code.IgnoreHitPause&&site.Code.Kind=="velset"&&
            Text(site.Code.Condition,"kind")=="legacy-animelem"&&Text(site.Code.Condition,"value")=="="&&
            site.Code.Condition.GetProperty("args").GetArrayLength()==2&&
            Text(site.Code.Condition.GetProperty("args")[0],"kind")=="number"&&
            Numeric(Text(site.Code.Condition.GetProperty("args")[0],"value")).AsInt>1&&Number(site.Code.Condition.GetProperty("args")[1],0)&&
            site.Code.Values.TryGetValue("y",out var v)&&Text(v,"kind")=="unary"&&Text(v,"value")=="-"&&
            v.GetProperty("args").GetArrayLength()==1&&Text(v.GetProperty("args")[0],"kind")=="number"&&
            Numeric(Text(v.GetProperty("args")[0],"value")).AsFloat>0);
    }

    internal bool OwnsShakeThenGroundBorrowedLaunch(int state)=>BorrowedReactionCandidates.Contains(state)&&
        _states.TryGetValue(state,out var body)&&Text(body.Header["type"],"value")=="A"&&
        Text(body.Header["movetype"],"value")=="H"&&Text(body.Header["physics"],"value")=="N"&&
        OwnsShakeThenGroundBorrowedLaunch(body);

    internal bool OwnsHistoricalNonFallingLaunch(int state,int index,int activationTime,int contactTime,int hitId)
    {
        if(!OwnsHistoricalGroundHitDef(state,index,activationTime,contactTime,true))return false;
        var body=_states[state];
        return LiteralSite(body.Sites[index],"id")==hitId&&body.Sites.Any(site=>site.Barrier==null&&
            site.Code.Kind=="targetstate"&&LiteralSite(site,"id")==hitId&&
            LiteralSite(site,"value") is int dest&&OwnsShakeThenGroundBorrowedLaunch(dest));
    }

    // A source-authored frozen entry may defer its launch until hitshake ends.
    // The entry and successor are both reached through the original foreign state graph.
    private bool OwnsShakeThenGroundBorrowedLaunch(Body body)
    {
        static bool Num(JsonElement n,int v)=>Text(n,"kind")=="number"&&Numeric(Text(n,"value")).AsFloat==v;
        static bool At(Site site,string symbol,int value)
        {
            var c=site.Code.Condition;
            if(site.Barrier!=null||site.Code.IgnoreHitPause||Text(c,"kind")!="binary"||Text(c,"value")!="=")return false;
            var a=c.GetProperty("args");
            return a.GetArrayLength()==2&&Text(a[0],"kind")=="symbol"&&Text(a[0],"value")==symbol&&Num(a[1],value);
        }
        bool Animation(Site site)=>site.Code.Kind=="changeanim2"&&At(site,"time",0)&&
            site.Code.Values.Count==1&&LiteralSite(site,"value") is int a&&_air.ContainsKey(a);
        bool Velocity(Site site,bool launch)=>site.Code.Kind=="velset"&&At(site,"time",0)&&
            site.Code.Values.Count==2&&site.Code.Values.TryGetValue("x",out var x)&&Num(x,0)&&
            site.Code.Values.TryGetValue("y",out var y)&&(launch?
                Text(y,"kind")=="unary"&&Text(y,"value")=="-"&&y.GetProperty("args").GetArrayLength()==1&&
                Text(y.GetProperty("args")[0],"kind")=="number"&&Numeric(Text(y.GetProperty("args")[0],"value")).AsFloat>0:Num(y,0));
        if(body.Header.ContainsKey("x")||body.Header.ContainsKey("y")||body.Sites.Length!=3||
            !Velocity(body.Sites[0],false)||!Animation(body.Sites[1]))return false;
        var transfer=body.Sites[2];
        if(transfer.Code.Kind!="changestate"||!At(transfer,"ghv.hitshaketime",0)||transfer.Code.Values.Count!=1||
            LiteralSite(transfer,"value") is not int target||!BorrowedReactionCandidates.Contains(target)||
            !_states.TryGetValue(target,out var next)||Text(next.Header["type"],"value")!="A"||
            Text(next.Header["movetype"],"value")!="H"||Text(next.Header["physics"],"value")!="N"||
            next.Header.ContainsKey("x")||next.Header.ContainsKey("y")||next.Sites.Length<2)return false;
        return Animation(next.Sites[0])&&Velocity(next.Sites[1],true);
    }

    internal bool OwnsGroundBorrowedTrip(int state,SourceActionBank receiver)
    {
        if(!BorrowedReactionCandidates.Contains(state)||!_states.TryGetValue(state,out var body)||
            Text(body.Header["type"],"value")!="A"||Text(body.Header["movetype"],"value")!="H"||Text(body.Header["physics"],"value")!="N"||
            BorrowedSelfFloorExit(state,0,receiver) is not {Target:5110})return false;
        bool Zero(string key)=>body.Header.TryGetValue(key,out var v)&&Text(v,"kind")=="number"&&Numeric(Text(v,"value")).AsFloat==0;
        static int? AtTime(Site site)
        {
            var c=site.Code.Condition;
            if(site.Barrier!=null||site.Code.IgnoreHitPause||Text(c,"kind")!="binary"||Text(c,"value")!="=")return null;
            var a=c.GetProperty("args");
            return a.GetArrayLength()==2&&Text(a[0],"kind")=="symbol"&&Text(a[0],"value")=="time"&&
                Text(a[1],"kind")=="number"&&int.TryParse(Text(a[1],"value"),out int t)?t:null;
        }
        return Zero("x")&&Zero("y")&&body.Sites.Any(s=>s.Code.Kind=="changeanim2"&&AtTime(s)==0&&LiteralSite(s,"value") is int a&&_air.ContainsKey(a))&&
            body.Sites.Any(s=>s.Code.Kind=="veladd"&&AtTime(s) is >0 and <=12&&s.Code.Values.TryGetValue("y",out var v)&&
                Text(v,"kind")=="unary"&&Text(v,"value")=="-"&&v.GetProperty("args").GetArrayLength()==1&&
                Text(v.GetProperty("args")[0],"kind")=="number"&&Numeric(Text(v.GetProperty("args")[0],"value")).AsFloat>0);
    }

    internal bool OwnsHistoricalGroundTripHitDef(int state,int index,int activationTime,int contactTime,int target,SourceActionBank receiver)
    {
        if(!OwnsHistoricalBorrowedHitDef(state,index,activationTime,contactTime,target)||!OwnsGroundBorrowedTrip(target,receiver))return false;
        var values=_states[state].Sites[index].Code.Values;
        return values.TryGetValue("ground.type",out var type)&&Text(type,"kind")=="string"&&Text(type,"value")=="TRIP"&&
            !values.ContainsKey("fall")&&!values.ContainsKey("p1stateno")&&!values.ContainsKey("fall.damage");
    }

    // A first grounded strike may borrow an A/H/N hit-shake state directly.
    // The source must install its own AIR, wait for hit shake, then launch with
    // a literal negative Y velocity and an independently proved floor exit.
    internal bool OwnsDirectGroundBorrowedFall(int state)
    {
        if(!BorrowedReactionCandidates.Contains(state)||!_states.TryGetValue(state,out var body)||
            Text(body.Header["type"],"value")!="A"||Text(body.Header["movetype"],"value")!="H"||
            Text(body.Header["physics"],"value")!="N")return false;
        bool Zero(string key)=>body.Header.TryGetValue(key,out var v)&&Text(v,"kind")=="number"&&Numeric(Text(v,"value")).AsFloat==0;
        static bool Eq(JsonElement expr,string symbol,int number)
        {
            var a=expr.GetProperty("args");
            return Text(expr,"kind")=="binary"&&Text(expr,"value")=="="&&a.GetArrayLength()==2&&
                Text(a[0],"kind")=="symbol"&&Text(a[0],"value")==symbol&&Text(a[1],"kind")=="number"&&
                Text(a[1],"value")==number.ToString(CultureInfo.InvariantCulture);
        }
        if(!Zero("x")||!Zero("y")||!body.Sites.Any(s=>s.Barrier==null&&s.Code.Kind=="changeanim2"&&
            Text(s.Code.Condition,"kind")=="number"&&Text(s.Code.Condition,"value")=="1"&&
            LiteralSite(s,"value") is int anim&&HasKnownAction(anim)))return false;
        return body.Sites.Any(s=>s.Barrier==null&&s.Code.Kind=="changestate"&&Eq(s.Code.Condition,"hitshakeover",1)&&
            LiteralSite(s,"value") is int next&&BorrowedFloorExit(next)!=null&&_states.TryGetValue(next,out var launch)&&
            Text(launch.Header["type"],"value")=="A"&&Text(launch.Header["movetype"],"value")=="H"&&Text(launch.Header["physics"],"value")=="N"&&
            launch.Sites.Any(v=>v.Barrier==null&&v.Code.Kind=="velset"&&Eq(v.Code.Condition,"time",0)&&
                v.Code.Values.TryGetValue("y",out var y)&&Text(y,"kind")=="unary"&&Text(y,"value")=="-"&&
                y.GetProperty("args").GetArrayLength()==1&&Text(y.GetProperty("args")[0],"kind")=="number"&&Numeric(Text(y.GetProperty("args")[0],"value")).AsFloat>0));
    }

    internal bool OwnsHistoricalDirectGroundFallHitDef(int state,int index,int activationTime,int contactTime,int target)
    {
        if(!OwnsHistoricalBorrowedHitDef(state,index,activationTime,contactTime,target)||!OwnsDirectGroundBorrowedFall(target))return false;
        var values=_states[state].Sites[index].Code.Values;
        return values.TryGetValue("fall",out var fall)&&Text(fall,"kind")=="number"&&Text(fall,"value")=="1"&&
            !values.ContainsKey("p1stateno");
    }

    internal SourceActionCursor PrepareBorrowedReception(SourceActionCursor before,SourceActionBank owner,int target,bool allowSameOwnerRetarget=false,bool allowGroundLaunch=false,bool allowGroundTrip=false,bool allowGroundFall=false,bool allowNeutralHold=false,bool allowConditionalHelperHold=false)
    {
        ValidateCursor(before,allowSameOwnerRetarget?owner:null);
        Need((allowConditionalHelperHold&&before.Y==0&&owner.OwnsConditionalHelperParalysisBody(target)&&
            (before.Execution.MoveType=="I"&&before.Execution.StateType is "S" or "C"&&before.BorrowedStateOwner==null&&before.BorrowedAnimation==null||
             allowSameOwnerRetarget&&before.Execution.MoveType=="H"&&before.Execution.StateType=="S"&&before.BorrowedStateOwner==owner.Identity&&before.BorrowedAnimation?.Owner==owner.Identity)||
            allowNeutralHold&&before.Execution.MoveType=="I"&&before.Execution.StateType is "S" or "C"&&before.Y==0&&
            before.BorrowedStateOwner==null&&before.BorrowedAnimation==null&&owner.OwnsBorrowedAirNeutralHold(target)||
            allowGroundFall&&before.Execution.MoveType=="I"&&before.Execution.StateType is "S" or "C"&&before.Y==0&&
            before.BorrowedStateOwner==null&&before.BorrowedAnimation==null&&owner.OwnsDirectGroundBorrowedFall(target)||
            allowGroundTrip&&before.Execution.MoveType=="I"&&before.Execution.StateType is "S" or "C"&&before.Y==0&&
            before.BorrowedStateOwner==null&&before.BorrowedAnimation==null&&owner.OwnsGroundBorrowedTrip(target,this)||
            before.Execution.MoveType=="H"&&(before.Execution.StateType=="A"||allowGroundLaunch&&before.BorrowedStateOwner==null&&
            before.Execution.StateType is "S" or "C"&&before.ReactionEntryPending&&before.Y==0&&before.State is 5000 or 5010&&owner.OwnsGroundBorrowedLaunch(target)))&&
            (before.BorrowedStateOwner==null||allowSameOwnerRetarget&&before.BorrowedStateOwner==owner.Identity)&&
            owner._states.TryGetValue(target,out var body)&&Text(body.Header["movetype"],"value")=="H"&&
            (Text(body.Header["type"],"value")=="A"||allowConditionalHelperHold&&Text(body.Header["type"],"value")=="S"&&owner.OwnsConditionalHelperParalysisBody(target)||Text(body.Header["type"],"value")=="U"&&owner.BorrowedReactionCandidates.Contains(target))&&
            (GroundReactionState(target)||owner.BorrowedReactionCandidates.Contains(target))&&before.ActiveHit==null,"Unproved borrowed receiver transfer.");
        var b=owner._states[target];
        var execution=new SourceActionState(Move(target),before.Frame,before.Execution.Variables,
            Enumerable.Repeat(-1,b.Ordinary).ToArray(),-1,"H",before.Execution.StateType,0,Enumerable.Repeat(-1,b.Motion).ToArray())
            {RepeatCounters=b.Repeats?new int[b.Ordinary]:null};
        var prepared=before with{State=target,PreviousState=before.State,Time=0,Control=false,Execution=execution,
            ActiveHit=null,ActiveReversal=null,InheritedHit=null,MotionRepeatCounters=b.RepeatsMotion?new int[b.Motion]:null,HitCounts=new(0,0,0),
            AttackDistance=Profile.AttackDistance,GuardHeight=Profile.GuardHeight,ReactionEntryPending=true,BorrowedStateOwner=owner.Identity};
        ValidateCursor(prepared,owner);return prepared;
    }

    internal SourceActionCursor PrepareCountedStrikeReceiver(SourceActionCursor before,SourceActionBank issuer,SourceCountedStrikeCapturePlan plan,SourceActionEffect effect)
    {
        int target=effect.Values["value"].AsInt;
        bool first=target==plan.Hold;
        ValidateCursor(before,first?null:issuer);
        Need(issuer.CountedStrikeCapturePlan(plan.Initial,plan.HitSite,plan.HitId)==plan&&issuer.OwnsThrowTargetState(effect)&&effect.State==plan.Finish&&
            before.Execution.MoveType=="H"&&!before.Control&&before.ActiveHit==null&&!before.ThrowEntryPending&&!before.ReactionEntryPending&&
            (first?before.BorrowedStateOwner==null&&before.BorrowedAnimation==null&&before.State is 5000 or 5010&&before.Y==0&&effect.Time==0:
                target==plan.Release&&before.BorrowedStateOwner==issuer.Identity&&before.State==plan.Hold&&before.Execution.StateType=="A")&&
            issuer._states.TryGetValue(target,out var receiver)&&Text(receiver.Header["type"],"value")=="A"&&
            Text(receiver.Header["movetype"],"value")=="H"&&Text(receiver.Header["physics"],"value")=="N",
            "Unproved counted strike receiver state.");
        var body=issuer._states[target];
        var execution=new SourceActionState(Move(target),before.Frame,before.Execution.Variables,
            Enumerable.Repeat(-1,body.Ordinary).ToArray(),-1,"H",before.Execution.StateType,0,Enumerable.Repeat(-1,body.Motion).ToArray())
            {RepeatCounters=body.Repeats?new int[body.Ordinary]:null};
        var prepared=before with{State=target,PreviousState=before.State,Time=0,Control=false,Execution=execution,
            ActiveHit=null,ActiveReversal=null,InheritedHit=null,MotionRepeatCounters=body.RepeatsMotion?new int[body.Motion]:null,
            HitCounts=new(0,0,0),AttackDistance=Profile.AttackDistance,GuardHeight=Profile.GuardHeight,
            ReactionEntryPending=true,BorrowedStateOwner=issuer.Identity};
        ValidateCursor(prepared,issuer);return prepared;
    }

    internal SourceActionCursor PrepareDelayedCarryReceiver(SourceActionCursor before,SourceActionBank issuer,SourceDelayedCarryPlan plan,int target)
    {
        bool first=target==plan.ReceiverEntry;
        ValidateCursor(before,first?null:issuer);
        Need(issuer.DelayedCarryPlan(plan.Initial,plan.HitId)==plan&&before.Execution.MoveType=="H"&&!before.Control&&before.ActiveHit==null&&
            (first?before.BorrowedStateOwner==null&&before.ReactionEntryPending&&before.State is 5000 or 5010&&before.Y==0:
                before.BorrowedStateOwner==issuer.Identity&&!before.ReactionEntryPending&&(target==plan.Hold&&before.State==plan.ReceiverEntry||
                    target==plan.Release&&before.State==plan.Hold))&&issuer._states.TryGetValue(target,out var d)&&
            Text(d.Header["type"],"value")=="S"&&Text(d.Header["movetype"],"value")=="H"&&Text(d.Header["physics"],"value")=="N",
            "Unproved delayed carry receiver state.");
        var body=issuer._states[target];
        var execution=new SourceActionState(Move(target),before.Frame,before.Execution.Variables,
            Enumerable.Repeat(-1,body.Ordinary).ToArray(),-1,"H","S",0,Enumerable.Repeat(-1,body.Motion).ToArray())
            {RepeatCounters=body.Repeats?new int[body.Ordinary]:null};
        var prepared=before with{State=target,PreviousState=before.State,Time=0,Control=false,Execution=execution,
            ActiveHit=null,ActiveReversal=null,InheritedHit=null,MotionRepeatCounters=body.RepeatsMotion?new int[body.Motion]:null,
            HitCounts=new(0,0,0),AttackDistance=Profile.AttackDistance,GuardHeight=Profile.GuardHeight,
            ReactionEntryPending=true,BorrowedStateOwner=issuer.Identity};
        ValidateCursor(prepared,issuer);return prepared;
    }

    internal bool OwnsGroundStrikingCaptureRelease(int state)
    {
        if(!BorrowedReactionCandidates.Contains(state)||!_states.TryGetValue(state,out var body)||
            Text(body.Header["type"],"value")!="S"||Text(body.Header["movetype"],"value")!="H"||Text(body.Header["physics"],"value")!="N")return false;
        bool Entry(Site site)=>site.Barrier==null&&!site.Code.IgnoreHitPause&&Text(site.Code.Condition,"kind")=="binary"&&
            Text(site.Code.Condition,"value")=="="&&site.Code.Condition.GetProperty("args").GetArrayLength()==2&&
            Text(site.Code.Condition.GetProperty("args")[0],"kind")=="symbol"&&Text(site.Code.Condition.GetProperty("args")[0],"value")=="time"&&
            Text(site.Code.Condition.GetProperty("args")[1],"kind")=="number"&&Text(site.Code.Condition.GetProperty("args")[1],"value")=="0";
        return body.Sites.Any(s=>Entry(s)&&s.Code.Kind=="changeanim2"&&LiteralSite(s,"value") is int a&&_air.ContainsKey(a))&&
            body.Sites.Any(s=>Entry(s)&&s.Code.Kind=="selfstate"&&LiteralSite(s,"value")==5100);
    }

    internal SourceActionCursor PrepareThrowTargetState(SourceActionCursor before,SourceActionBank issuer,SourceActionEffect effect,bool nonFallingStrike=false)
    {
        ValidateCursor(before,issuer);
        int target=effect.Values["value"].AsInt;
        Need(issuer.OwnsThrowTargetState(effect)&&before.BorrowedStateOwner==issuer.Identity&&
            before.Execution.MoveType=="H"&&!before.Control&&!before.ThrowEntryPending&&before.ActiveHit==null&&
            issuer._states.TryGetValue(target,out var body)&&Text(body.Header["movetype"],"value")=="H"&&
            (Text(body.Header["type"],"value")=="A"||nonFallingStrike&&issuer.OwnsGroundStrikingCaptureReceiver(before.State)&&issuer.OwnsGroundStrikingCaptureRelease(target))&&
            issuer.BorrowedReactionCandidates.Contains(target),
            "Unproved captured TargetState destination.");
        var dest=issuer._states[target];
        var execution=new SourceActionState(Move(target),before.Frame,before.Execution.Variables,
            Enumerable.Repeat(-1,dest.Ordinary).ToArray(),-1,"H",before.Execution.StateType,0,Enumerable.Repeat(-1,dest.Motion).ToArray())
            {RepeatCounters=dest.Repeats?new int[dest.Ordinary]:null};
        var prepared=before with{State=target,PreviousState=before.State,Time=0,Control=false,Execution=execution,
            MotionRepeatCounters=dest.RepeatsMotion?new int[dest.Motion]:null,ActiveHit=null,InheritedHit=null,ActiveReversal=null,
            HitCounts=new(0,0,0),ThrowEntryPending=true};
        ValidateCursor(prepared,issuer);return prepared;
    }

    // A native special throw can capture a standing victim without declaring
    // it airborne. Admit only a proved foreign S/H/N body with an entry-time
    // borrowed animation and zero velocities; normal NT captures are unchanged.
    internal static bool IsGroundStrikingCapture(SourceActionEffect hit)
    {
        var v=hit.Values;
        int Int(string key,int fallback=0)=>v.TryGetValue(key,out var n)?n.AsInt:fallback;
        string? Flag(string key)=>v.GetValueOrDefault(key).Text;
        return hit.Kind=="hitdef"&&Flag("attr")=="S,SA"&&Flag("priority.type")=="MISS"&&Int("priority",4)==4&&
            Flag("guardflag")=="MA"&&Flag("hitflag") is null or "HLAF"&&Int("p1stateno",-1)>=0&&Int("p2stateno",-1)>=0&&
            Int("p2getp1state",1)==1&&Int("numhits",1)==0&&Int("damage")==0&&Int("guarddamage")==10&&
            Int("getpower")==0&&Int("givepower")==0&&Int("hitpauseattacker")==0&&Int("hitpausedefender")==12&&
            Int("guardpauseattacker")==12&&Int("guardpausedefender")==12&&Int("fall")==0&&Int("p2facing")==1&&
            Int("p1facing")==0&&Int("p1getp2facing")==0&&Int("keepstate")==0&&Int("chainid",-1)==-1&&!v.ContainsKey("nochainid")&&
            !v.Keys.Any(k=>k.StartsWith("snap",StringComparison.Ordinal)||k.StartsWith("mindist",StringComparison.Ordinal)||k.StartsWith("maxdist",StringComparison.Ordinal));
    }
    // Ordinary zero-damage state-transfer attacks remain unsupported on hit
    // until their paired graph is linked. On native guard, both transfers are
    // suppressed. Keep this authored operand family separate from Q388.
    internal static bool GroundGuardableStateTransferOperands(SourceActionEffect hit)
    {
        var v=hit.Values;
        int Int(string key,int fallback=0)=>v.TryGetValue(key,out var n)?n.AsInt:fallback;
        string? Flag(string key)=>v.GetValueOrDefault(key).Text;
        return hit.Kind=="hitdef"&&Flag("attr")=="S,SA"&&Flag("guardflag")=="MA"&&
            (Flag("priority.type")=="MISS"&&Int("priority",4)==3||Flag("priority.type")=="HIT"&&Int("priority",4)==2)&&
            Flag("hitflag") is null or "HLAF"&&Int("p1stateno",-1)>=0&&Int("p2stateno",-1)>=0&&
            Int("p2getp1state",1)==1&&Int("numhits",1)==1&&Int("damage")==0&&Int("guarddamage")==0&&
            !v.ContainsKey("getpower")&&!v.ContainsKey("givepower")&&Int("hitpauseattacker")==12&&Int("hitpausedefender")==3&&
            !v.ContainsKey("guardpauseattacker")&&!v.ContainsKey("guardpausedefender")&&Int("fall")==0&&Int("p2facing")==1&&
            Int("p1facing")==0&&Int("p1getp2facing")==0&&Int("keepstate")==0&&Int("chainid",-1)==-1&&!v.ContainsKey("nochainid")&&
            !v.Keys.Any(k=>k.StartsWith("snap",StringComparison.Ordinal)||k.StartsWith("mindist",StringComparison.Ordinal)||k.StartsWith("maxdist",StringComparison.Ordinal));
    }

    internal bool OwnsGroundGuardableStateTransfer(SourceActionEffect hit)
        =>GroundGuardableStateTransferOperands(hit)&&OwnsRootHit(hit)&&
            _states.TryGetValue(hit.Values["p1stateno"].AsInt,out var issuer)&&Text(issuer.Header["type"],"value")=="S"&&Text(issuer.Header["movetype"],"value")=="A"&&
            OwnsGroundSpecialThrowReceiver(hit.Values["p2stateno"].AsInt);

    internal bool OwnsGroundStrikingCaptureReceiver(int state)
        =>OwnsGroundSpecialThrowReceiver(state,false)&&_states.Values.Any(body=>body.Sites.Any(site=>site.Barrier==null&&
            site.Code.Kind=="hitdef"&&LiteralSite(site,"p2stateno")==state&&LiteralSite(site,"p1stateno") is int issuer&&
            _states.TryGetValue(issuer,out var capturedAttacker)&&Text(capturedAttacker.Header["movetype"],"value")=="A"&&
            site.Code.Values.TryGetValue("attr",out var a)&&Text(a,"value")=="S,SA"&&
            site.Code.Values.TryGetValue("priority.type",out var p)&&Text(p,"value")=="MISS"&&LiteralSite(site,"numhits")==0&&
            LiteralSite(site,"damage")==0&&LiteralSite(site,"hitpausedefender")==12));

    internal bool OwnsGroundSpecialThrowReceiver(int state,bool requireFloorSet=true)
    {
        if(!BorrowedReactionCandidates.Contains(state)||!_states.TryGetValue(state,out var body)||
            Text(body.Header["type"],"value")!="S"||Text(body.Header["movetype"],"value")!="H"||
            Text(body.Header["physics"],"value")!="N")return false;
        bool Zero(string key)=>body.Header.TryGetValue(key,out var v)&&Text(v,"kind")=="number"&&Numeric(Text(v,"value")).AsFloat==0;
        bool TimeZero(JsonElement cond)=>Text(cond,"kind")=="binary"&&Text(cond,"value")=="="&&
            cond.GetProperty("args").GetArrayLength()==2&&Text(cond.GetProperty("args")[0],"kind")=="symbol"&&
            Text(cond.GetProperty("args")[0],"value")=="time"&&Text(cond.GetProperty("args")[1],"kind")=="number"&&
            Text(cond.GetProperty("args")[1],"value")=="0";
        return Zero("x")&&Zero("y")&&body.Sites.Any(site=>site.Barrier==null&&!site.Code.IgnoreHitPause&&
            site.Code.Kind=="changeanim2"&&site.Code.Values.Count==1&&LiteralSite(site,"value") is int anim&&
            _air.ContainsKey(anim)&&TimeZero(site.Code.Condition))&&(!requireFloorSet||body.Sites.Any(site=>site.Barrier==null&&
            site.Code.Kind=="posset"&&site.Code.Values.Count==1&&LiteralSite(site,"y")==0&&TimeZero(site.Code.Condition)));
    }

    internal SourceActionCursor PrepareThrowEntry(SourceActionCursor before,SourceActionBank issuer,SourceActionEffect hit,bool receiver)
    {
        ValidateCursor(before);
        bool striking=IsGroundStrikingCapture(hit);
        bool asymmetric=issuer.OwnsGroundGuardableStateTransfer(hit);
        bool special=hit.Values.GetValueOrDefault("attr").Text=="S,ST"||striking||asymmetric;
        Need(issuer.OwnsRootHit(hit)&&(hit.Values.GetValueOrDefault("attr").Text=="S,NT"||special&&
            hit.Values.TryGetValue("p2stateno",out var specialTarget)&&(striking?issuer.OwnsGroundStrikingCaptureReceiver(specialTarget.AsInt):issuer.OwnsGroundSpecialThrowReceiver(specialTarget.AsInt))&&
            (!receiver||before.Execution.StateType=="S"&&before.Execution.MoveType=="I"&&before.ActiveHit==null))&&
            before.Y==0&&before.Execution.StateType is "S" or "C"&&before.BorrowedStateOwner==null&&before.BorrowedAnimation==null&&
            (receiver?before.Execution.MoveType=="I"&&before.ActiveHit==null||before.Execution.MoveType=="A"&&
                (before.ActiveHit==null||OwnsRootHit(before.ActiveHit)&&RoundStrikeAttribute(before.ActiveHit.Values.GetValueOrDefault("attr").Text,true))&&
                before.ActiveReversal==null&&before.InheritedHit==null:before.Identity==issuer.Identity&&before.Execution.MoveType=="A"&&before.ActiveHit==hit),
            "Unproved source throw entry.");
        int target=hit.Values[receiver?"p2stateno":"p1stateno"].AsInt;
        Need(issuer._states.TryGetValue(target,out var body)&&Text(body.Header["movetype"],"value")== (receiver?"H":"A")&&
            Text(body.Header["type"],"value")== (receiver&&!special?"A":"S")&&(!receiver||issuer.BorrowedReactionCandidates.Contains(target)),
            "Unproved throw destination.");
        var dest=issuer._states[target];
        var execution=new SourceActionState(Move(target),before.Frame,before.Execution.Variables,
            Enumerable.Repeat(-1,dest.Ordinary).ToArray(),-1,receiver?"H":"A",receiver&&!special?"A":"S",0,Enumerable.Repeat(-1,dest.Motion).ToArray())
            {RepeatCounters=dest.Repeats?new int[dest.Ordinary]:null};
        var prepared=before with{State=target,PreviousState=before.State,Time=0,Control=false,Execution=execution,
            ActiveHit=null,ActiveReversal=null,InheritedHit=null,MotionRepeatCounters=dest.RepeatsMotion?new int[dest.Motion]:null,
            SpritePriority=receiver?hit.Values.GetValueOrDefault("p2sprpriority").AsInt:hit.Values.TryGetValue("sprpriority",out var priority)?priority.AsInt:before.SpritePriority,
            HitCounts=asymmetric&&!receiver?new(1,1,0):new(0,0,0),AttackDistance=Profile.AttackDistance,GuardHeight=Profile.GuardHeight,
            ThrowEntryPending=true,BorrowedStateOwner=receiver?issuer.Identity:null};
        ValidateCursor(prepared,receiver?issuer:null);return prepared;
    }

    internal SourceActionCursor PrepareGroundReception(SourceActionCursor before,int target,bool continued=false,bool reversedReceiver=false,SourceActionEffect? priorityDefeated=null,SourceActionBank? capturedIssuer=null,bool forcedGuardPoint=false)
    {
        ValidateCursor(before,capturedIssuer);
        Need(capturedIssuer==null||continued&&before.BorrowedStateOwner==capturedIssuer.Identity&&before.BorrowedAnimation?.Owner==capturedIssuer.Identity&&target==5020,"Unproved capture-to-reaction entry.");
        bool lostPriority=priorityDefeated!=null&&before.ActiveHit==priorityDefeated&&OwnsRootHit(priorityDefeated)&&
            before.Execution.MoveType=="A"&&before.Execution.StateType is "S" or "C"&&before.CurrentHit is {Fault:SourceHitDefFault.None}&&
            before.InheritedHit==null&&before.ActiveReversal==null&&before.BorrowedAnimation==null&&before.BorrowedStateOwner==null&&target is 5000 or 5010;
        bool guardPoint=forcedGuardPoint&&target is 150 or 152&&before.Execution.MoveType=="A"&&before.ActiveReversal==null&&
            before.InheritedHit==null&&before.BorrowedAnimation==null&&before.BorrowedStateOwner==null;
        Need(GroundReactionState(target)&&target is 150 or 152 or 5000 or 5010 or 5020 or 5070&&
            (before.Execution.MoveType=="I"||continued&&before.Execution.MoveType=="H"&&!before.ReactionEntryPending||reversedReceiver&&before.Execution.MoveType=="A"&&before.ActiveHit==null&&before.ActiveReversal==null||lostPriority||guardPoint)&&(target==5020?before.Execution.StateType=="A"&&before.Y<=0:before.Y==0)&&_states.TryGetValue(target,out _),"Unproved ground receiver entry.");
        var body=_states[target];
        Need(Text(body.Header["movetype"],"value")=="H","Ground receiver state is not a reaction.");
        var execution=new SourceActionState(Move(target),before.Frame,before.Execution.Variables,
            Enumerable.Repeat(-1,body.Ordinary).ToArray(),-1,"H",target is 5020 or 5070?"A":target is 150 or 5000?"S":"C",0,Enumerable.Repeat(-1,body.Motion).ToArray())
            {RepeatCounters=body.Repeats?new int[body.Ordinary]:null};
        var prepared=before with{State=target,PreviousState=before.State,Time=0,Control=false,Execution=execution,ActiveHit=null,ActiveReversal=null,
            InheritedHit=null,MotionRepeatCounters=body.RepeatsMotion?new int[body.Motion]:null,HitCounts=new(0,0,0),
            AttackDistance=Profile.AttackDistance,GuardHeight=Profile.GuardHeight,ReactionEntryPending=true,BorrowedStateOwner=null};
        ValidateCursor(prepared,capturedIssuer);
        return prepared;
    }

    internal static bool NativeGuardState(int state)=>state is 120 or >=130 and <=132 or 140 or >=150 and <=155;

    internal SourceActionCursor PrepareGuardEntry(SourceActionCursor before)
    {
        ValidateCursor(before);
        Need(before.Control&&!NativeGuardState(before.State)&&before.Execution.MoveType=="I"&&before.Execution.StateType is "S" or "C"&&
             before.Y==0&&before.ActiveHit==null&&_states.ContainsKey(120),"Unproved native guard preparation.");
        var body=_states[120];
        var execution=new SourceActionState(Move(120),before.Frame,before.Execution.Variables,
            Enumerable.Repeat(-1,body.Ordinary).ToArray(),-1,"I",before.Execution.StateType,0,Enumerable.Repeat(-1,body.Motion).ToArray())
            {RepeatCounters=body.Repeats?new int[body.Ordinary]:null};
        var prepared=before with{State=120,PreviousState=before.State,Time=0,Execution=execution,
            MotionRepeatCounters=body.RepeatsMotion?new int[body.Motion]:null,GuardEntryPending=true};
        ValidateCursor(prepared);
        return prepared;
    }

    internal SourceActionCursor PrepareGroundDirection(SourceActionCursor before,int target)
    {
        ValidateCursor(before);
        bool brake=target==0&&before.State==20;
        bool direction=before.Control&&(target==10&&before.Execution.StateType=="S"||
            target==12&&before.Execution.StateType=="C"||target==20&&before.Execution.StateType=="S"||target==40&&before.Execution.StateType=="S");
        Need((brake||direction)&&before.State!=target&&before.Execution.MoveType=="I"&&before.Y==0&&
             before.ActiveHit==null&&_states.ContainsKey(target),"Unproved native direction preparation.");
        var body=_states[target];
        var execution=new SourceActionState(Move(target),before.Frame,before.Execution.Variables,
            Enumerable.Repeat(-1,body.Ordinary).ToArray(),-1,"I",before.Execution.StateType,0,Enumerable.Repeat(-1,body.Motion).ToArray())
            {RepeatCounters=body.Repeats?new int[body.Ordinary]:null};
        var prepared=before with{State=target,PreviousState=before.State,Time=0,Execution=execution,
            VelocityX=target==10&&before.State!=100?0:before.VelocityX,
            MotionRepeatCounters=body.RepeatsMotion?new int[body.Motion]:null,DirectionEntryPending=true};
        ValidateCursor(prepared);
        return prepared;
    }

    private static string Move(int state) => "positive/" + state.ToString(CultureInfo.InvariantCulture);
    private static string Slot(int index) => "var(" + index.ToString(CultureInfo.InvariantCulture) + ")";
    private static EvaluatedSourceHitDef ActivePayload(SourceActionEffect receipt, int slot, int epoch)
    {
        var h = SourceControllerProgram.Capture(receipt.Values, v => v.AsInt, slot, receipt.Time, epoch);
        // HitDef.reset starts these scalars at zero. finalizeParams inherits each
        // omitted guard pause from the corresponding hit pause independently.
        return h with
        {
            Damage = h.Damage ?? 0, GuardDamage = h.GuardDamage ?? 0,
            HitPauseAttacker = h.HitPauseAttacker ?? 0, HitPauseDefender = h.HitPauseDefender ?? 0,
            GuardPauseAttacker = h.GuardPauseAttacker ?? h.HitPauseAttacker ?? 0,
            GuardPauseDefender = h.GuardPauseDefender ?? h.HitPauseDefender ?? 0
        };
    }
    private static void CheckActor(int frame, int state, int facing, float x, float y, float vx, float vy,
        string type, string move, string physics, int power, int maximum, IReadOnlyDictionary<int, float> floats,bool borrowedReaction=false)
    {
        Need(frame >= 0 && state >= 0 && facing is -1 or 1 && type is "S" or "C" or "A" or "L" &&
            (move is "A" or "I" || move=="H"&&(GroundReactionState(state)||borrowedReaction)) && physics is "S" or "C" or "A" or "N" &&
            float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(vx) && float.IsFinite(vy) &&
            power >= 0 && power <= maximum && floats is not null &&
            floats.All(v => v.Key is >= 0 and < 40 && float.IsFinite(v.Value)), "Invalid own-root actor.");
    }

    public void ValidateCursor(SourceActionCursor cursor,SourceActionBank? borrowed=null)
    {
        ArgumentNullException.ThrowIfNull(cursor);
        ArgumentNullException.ThrowIfNull(cursor.Execution);
        var e = cursor.Execution;
        bool foreign=cursor.BorrowedStateOwner!=null;
        bool borrowedRecovery=foreign&&borrowed!=null&&borrowed.OwnsBorrowedRecoveryEdge(cursor.PreviousState,cursor.State)&&
            e.MoveType=="I"&&e.StateType=="L"&&cursor.Physics=="N"&&!cursor.Control&&cursor.Y==0&&cursor.VelocityY==0&&
            cursor.BorrowedAnimation==null&&cursor.ActiveReversal==null&&!cursor.ReactionEntryPending;
        Need(!foreign||borrowed!=null&&cursor.BorrowedStateOwner==borrowed.Identity&&(e.MoveType=="H"||borrowedRecovery)&&
            cursor.ActiveHit==null&&cursor.InheritedHit==null,"Unbound borrowed state owner.");
        Need(foreign||!BorrowedRecoveryCandidates.Contains(cursor.State),"Foreign recovery cannot execute in own state.");
        var stateBank=foreign?borrowed!:this;
        bool borrowedReaction=foreign&&stateBank.BorrowedReactionCandidates.Contains(cursor.State);
        bool reactionState=GroundReactionState(cursor.State)||borrowedReaction||borrowedRecovery;
        var animationBank=AnimationBank(cursor,borrowed);
        Need(cursor.BorrowedAnimation==null||e.MoveType is "H" or "I"&&cursor.ActiveHit==null&&cursor.InheritedHit==null,
            "Borrowed AIR attack authority is unlinked.");
        CheckActor(cursor.Frame, cursor.State, cursor.Facing, cursor.X, cursor.Y, cursor.VelocityX, cursor.VelocityY,
            e.StateType, e.MoveType, cursor.Physics, cursor.Power, cursor.PowerMax, cursor.Floats,borrowedReaction);
        Need(cursor.Identity == Identity && stateBank._states.ContainsKey(cursor.State) && cursor.PreviousState >= 0 &&
            animationBank._air.ContainsKey(cursor.Animation) && (cursor.ReversalEntryPending?
            cursor.Time==0&&!cursor.ThrowEntryPending&&!cursor.ReactionEntryPending&&!cursor.GuardEntryPending&&!cursor.DirectionEntryPending&&
            !foreign&&cursor.BorrowedAnimation==null&&e.StartedFrame==cursor.Frame&&!cursor.Control&&cursor.ActiveHit==null&&cursor.ActiveReversal==null&&
            e.MoveType=="A"&&e.StateType=="S"&&cursor.Y==0&&ReversalDestination(cursor.PreviousState,cursor.State):
            cursor.Time>0&&!cursor.ThrowEntryPending&&!cursor.ReactionEntryPending&&!cursor.GuardEntryPending&&!cursor.DirectionEntryPending||
            cursor.Time==0&&!cursor.ThrowEntryPending&&!cursor.GuardEntryPending&&!cursor.DirectionEntryPending&&cursor.ReactionEntryPending&&reactionState&&e.MoveType=="H"&&!cursor.Control&&e.StartedFrame==cursor.Frame&&cursor.ActiveHit==null||
            cursor.Time==0&&!cursor.ThrowEntryPending&&!cursor.ReactionEntryPending&&!cursor.DirectionEntryPending&&cursor.GuardEntryPending&&cursor.State==120&&e.MoveType=="I"&&cursor.Control&&e.StartedFrame==cursor.Frame&&cursor.ActiveHit==null||
            cursor.Time==0&&!cursor.ThrowEntryPending&&!cursor.ReactionEntryPending&&!cursor.GuardEntryPending&&cursor.DirectionEntryPending&&
            cursor.State is 0 or 10 or 12 or 20 or 40&&e.MoveType=="I"&&(cursor.Control||cursor.State==0&&cursor.PreviousState==20)&&e.StartedFrame==cursor.Frame&&cursor.ActiveHit==null||
            cursor.Time==0&&cursor.ThrowEntryPending&&!cursor.ReactionEntryPending&&!cursor.GuardEntryPending&&!cursor.DirectionEntryPending&&
            e.StartedFrame==cursor.Frame&&!cursor.Control&&cursor.ActiveHit==null&&
            (foreign&&borrowedReaction&&e.MoveType=="H"&&(e.StateType=="A"||e.StateType=="S"&&(cursor.Y==0&&(stateBank.OwnsGroundSpecialThrowReceiver(cursor.State)||stateBank.OwnsGroundStrikingCaptureReceiver(cursor.State)||stateBank.OwnsGroundSpecialThrowReceiver(cursor.PreviousState)&&Text(stateBank._states[cursor.State].Header["type"],"value")=="A")||stateBank.OwnsGroundStrikingCaptureReceiver(cursor.PreviousState)&&stateBank.OwnsGroundStrikingCaptureRelease(cursor.State)))||!foreign&&e.MoveType=="A"&&e.StateType=="S")) &&
            e.StartedFrame <= cursor.Frame - cursor.Time && e.MoveId == Move(cursor.State) &&
            !e.TerminalRequested && e.RangeTeamAge == null && e.Variables.Keys.All(k => Register(k, out bool real, out _) && !real),
            "Action cursor source or clock mismatch.");
        animationBank._air[cursor.Animation].Check(cursor.AirTime, cursor.AirElement);
        CheckCounts(cursor.HitCounts);
        Need(cursor.HitCounts.HasValue || stateBank._states[cursor.State].Header.ContainsKey("hitcountpersist"),
            "Missing locally reset hit counters.");
        Need(float.IsFinite(cursor.Width.PlayerFront) && float.IsFinite(cursor.Width.PlayerBack) &&
             float.IsFinite(cursor.Width.EdgeFront) && float.IsFinite(cursor.Width.EdgeBack), "Invalid Width modifier.");
        e.ValidatePositive(cursor.Time,reactionState);
        cursor.Random?.Validate();
        var body = stateBank._states[cursor.State];
        Need(e.FiredTicks.Count == body.Ordinary && e.MotionFiredTicks.Count == body.Motion &&
             body.Repeats == (e.RepeatCounters != null) && body.RepeatsMotion == (cursor.MotionRepeatCounters != null) &&
             (cursor.MotionRepeatCounters == null || cursor.MotionRepeatCounters.Count == body.Motion), "Invalid controller cursor.");
        foreach (var site in body.Sites)
        {
            int slot = site.Slot;
            int fired = slot < 0 ? e.MotionFiredTicks[~slot] : e.FiredTicks[slot];
            int count = slot < 0 ? cursor.MotionRepeatCounters?[~slot] ?? 0 : e.RepeatCounters?[slot] ?? 0;
            Need((site.Barrier == null || fired == -1) &&
                (fired < cursor.Time || site.Code.IgnoreHitPause && e.StartedFrame < cursor.Frame - cursor.Time) &&
                (count == 0 || fired >= 0 && site.Code.Persistent > 1 && count > 0 && count <= site.Code.Persistent),
                "Invalid controller history.");
        }
        if (cursor.InheritedHit.HasValue)
            Need(e.ActiveHitDef == -1 && e.EvaluatedHitDef == null && body.Header.ContainsKey("hitdefpersist"),
                "Inherited HitDef was attached to a local controller.");
        else if (cursor.ActiveHit is { } local)
            Need(local.State == cursor.State && e.ActiveHitDef >= 0, "HitDef belongs to another state.");
        else
            Need(e.ActiveHitDef == -1 && e.EvaluatedHitDef == null, "Missing active HitDef.");
        ValidateHit(cursor.HitState, cursor.Frame);
        if(cursor.ActiveReversal is {} reversal)
            Need(!foreign&&cursor.ActiveHit==null&&cursor.Execution.MoveType=="A"&&reversal.State==cursor.State&&reversal.Time<cursor.Time&&OwnsReversal(reversal),"Unbound active reversal.");
    }

    private void ValidateHit(SourceActionHitState current, int frame)
    {
        Need(current.Identity == Identity && float.IsFinite(current.AttackDistance.Front) &&
            float.IsFinite(current.AttackDistance.Back), "Unbound HitDef or AttackDist.");
        if (current.Activation is { } hit)
        {
            Need(_states.TryGetValue(hit.State, out var source) && hit.Site >= 0 && hit.Site < source.Sites.Length &&
                hit.Kind == "hitdef" && hit.Time >= 0 && hit.Time < frame && hit.Values != null &&
                current.Payload is { Epoch: >= 0 and <= 3600 }, "Unbound active HitDef.");
            var site = source!.Sites[hit.Site];
            bool ValidCapture(string key, SourceActionValue value)
            {
                var source = site.Code.Values[key];
                if (Text(source, "kind") == "string")
                    return value.Integer == 0 && value.Real == null && value.Text == source.GetProperty("value").GetString();
                return value.Text == null && (value.Real == null || value.Integer == 0 && float.IsFinite(value.Real.Value));
            }
            Need(site.Code.Kind == "hitdef" && site.Barrier == null && site.Line == hit.Line &&
                 hit.CallOrdinal==site.CallOrdinal&&(site.CallPath==null?hit.CallPath==null:hit.CallPath!=null&&site.CallPath.SequenceEqual(hit.CallPath))&&
                 hit.Values!.Keys.SequenceEqual(site.Code.Values.Keys) &&
                 hit.Values.All(p => ValidCapture(p.Key, p.Value)) &&
                 hit.Values["attr"].Text is { Length: > 0 } attr && attr == Text(site.Code.Values["attr"], "value") &&
                 current.Payload == ActivePayload(hit, site.Slot, current.Payload!.Value.Epoch), "Invalid active HitDef binding.");
        }
        else Need(current.Payload == null, "Missing HitDef activation.");
    }

    private static void CheckCounts(SourceActionHitCounts? counts) =>
        Need(counts is null or { Hits: >= 0, UniqueHits: >= 0, Guards: >= 0 }, "Invalid source hit counters.");

    private sealed partial class Transaction
    {
        private readonly SourceActionBank _bank;
        private readonly SourceActionFacts _facts;
        private readonly SourceRandomFrame? _random;
        private readonly Dictionary<string, int> _variables;
        private readonly Dictionary<int, float> _floats;
        private readonly List<SourceActionEffect> _effects = [];
        private readonly List<SourceActionTransfer> _transfers = [];
        private readonly int _frame, _powerMax;
        private int _state, _previous, _started, _time, _facing, _airTime, _animation, _power, _priority, _juggle, _epoch;
        private int _visits, _line, _airElement;
        private string _kind = "selection", _file = "external", _stateType, _moveType, _physics;
        private float _x, _y, _vx, _vy;
        private SourceActionWidth _width;
        private SourceActionRange _attackDistance;
        private SourceActionRange? _guardHeight;
        private bool _borrowedState;
        private SourceBorrowedAnimation? _borrowedAnimation;
        private SourceActionBank AirBank=>_borrowedAnimation==null?_bank:_facts.BorrowedStateBank??throw Missing("borrowed AIR bank");
        private bool ForeignReaction(int state)=>_borrowedState&&StateBank.BorrowedReactionCandidates.Contains(state);
        private SourceActionBank StateBank=>_borrowedState?_facts.BorrowedStateBank??throw Missing("borrowed state bank"):_bank;
        private bool _ctrl, _freezePosition, _noFaceP2, _noAutoTurn;
        private SourceActionContact _contact;
        private SourceActionHitCounts? _counts;
        private SourceActionEffect? _active,_reversal;
        private EvaluatedSourceHitDef? _captured;
        private bool _hitKnown, _inherited, _destroyed;
        private int[] _fired = [], _motion = [];
        private int[]? _repeats, _motionRepeats;
        private bool _reactionEntryPending,_guardEntryPending,_directionEntryPending,_throwEntryPending,_reversalEntryPending;
        private SourceActionValue? _fallLocal;
        private bool _pushDisabled;
        private bool Frozen => _facts.HitPause > 0;
        private ActionAir Air => AirBank._air.TryGetValue(_animation, out var a) ? a :
            throw new InvalidOperationException("Missing AIR " + _animation + ": " +
                AirBank.RejectedAnimations.GetValueOrDefault(_animation, "unbound animation"));

        private static SourceRandomFrame? Prepare(SourceActionFacts facts, SourceRandomState? random)
        {
            ArgumentNullException.ThrowIfNull(facts);
            CheckCounts(facts.HitCounts);
            Need(facts.Reaction==null||facts.Reaction.Valid&&(!facts.Reaction.NonFallingCapture||facts.ThrowAuthority is {IsReceiver:true})&&(facts.HitOver==null||facts.HitOver==(facts.Reaction.HitTime<0)),"Invalid reaction facts.");
            var (hit, guarded, reversed) = facts.Contact;
            Need(hit >= 0 && guarded >= 0 && reversed >= 0 &&
                (hit == 0 || guarded == 0) && (reversed == 0 || hit == 0 && guarded == 0) &&
                facts.HitPause >= 0 && facts.ScriptedPauseTime is null or 0 && float.IsFinite(facts.CameraX) &&
                (facts.Front == null || float.IsFinite(facts.Front.Value)), "Invalid positive phase facts.");
            if (facts.Opponent is { } p)
                Need(p.Facing is -1 or 1 && float.IsFinite(p.X) && float.IsFinite(p.Y) &&
                    p.StateType is "S" or "C" or "A" or "L" && p.MoveType is "A" or "I" or "H" &&
                    (!p.Front.HasValue || float.IsFinite(p.Front.Value)) && (!p.Back.HasValue || float.IsFinite(p.Back.Value)),
                    "Invalid opposing root.");
            if (facts.Sizes is { } sizes)
            {
                static bool Valid(SourceActionSize size) => float.IsFinite(size.Front) && float.IsFinite(size.Back)
                    && float.IsFinite(size.Top) && float.IsFinite(size.Bottom);
                Need(Valid(sizes.Standing) && Valid(sizes.Crouching) && Valid(sizes.Airborne), "Invalid root sizes.");
            }
            if (facts.SharedRandom is { } shared && random is { } prior)
            {
                prior.Validate();
                Need(shared.InitialSeed == prior.InitialSeed && shared.Draws >= prior.Draws, "Foreign or rewound shared RNG.");
            }
            return (facts.SharedRandom ?? random) is { } rng ? new(rng) : null;
        }

        public Transaction(SourceActionBank bank, SourceActionOrigin o, SourceActionFacts facts)
        {
            CheckActor(o.Frame, o.State, o.Facing, o.X, o.Y, o.VelocityX, o.VelocityY, o.StateType, o.MoveType,
                o.Physics, o.Power, o.PowerMax, o.Floats);
            ArgumentNullException.ThrowIfNull(o.Variables);
            Need(o.Variables.Keys.All(i => i is >= 0 and < 60), "Unbound initial variable.");
            _random = Prepare(facts, o.Random);
            _counts = facts.HitCounts;
            (_bank, _facts, _contact) = (bank, facts, facts.Contact);
            _frame = o.Frame;
            _guardHeight=bank.Profile.GuardHeight;
            if (o.HitState is { } prior)
            {
                bank.ValidateHit(prior, _frame);
                _hitKnown = true;
                (_active, _captured, _attackDistance) = (prior.Activation, prior.Payload, prior.AttackDistance);
            }
            _state = o.State;
            _stateType = o.StateType;
            _moveType = o.MoveType;
            _physics = o.Physics;
            _ctrl = o.Control;
            _facing = o.Facing;
            (_x, _y, _vx, _vy) = (o.X, o.Y, o.VelocityX, o.VelocityY);
            (_power, _powerMax, _priority, _juggle) = (o.Power, o.PowerMax, o.SpritePriority, o.Juggle);
            _animation = o.Animation ?? -1;
            _airTime = o.AirTime;
            if (o.Animation.HasValue)
            {
                if (!_bank._air.TryGetValue(_animation, out var air))
                    throw new SourceActionRefusedException(new(_state, _file, _line, _kind, "Unbound initial AIR " + _animation));
                _airElement = o.AirElement ?? air.ElementAt(_airTime);
                air.Check(_airTime, _airElement);
            }
            else Need(o.AirTime == 0 && o.AirElement == null, "An inherited AIR clock needs an animation.");
            _variables = o.Variables.ToDictionary(k => Slot(k.Key), k => k.Value, StringComparer.Ordinal);
            _floats = new(o.Floats);
        }

        public Transaction(SourceActionBank bank, SourceActionCursor c, SourceActionFacts facts)
        {
            _random = Prepare(facts, c.Random);
            _counts = facts.HitCounts ?? c.HitCounts;
            (_bank, _facts, _contact) = (bank, facts, facts.Contact);
            _pushDisabled=Frozen&&c.PushDisabled;
            _borrowedState=c.BorrowedStateOwner!=null;
            _borrowedAnimation=c.BorrowedAnimation;
            (_frame, _state, _stateType, _moveType) = (c.Frame, c.State, c.Execution.StateType, c.Execution.MoveType);
            (_physics, _ctrl, _facing) = (c.Physics, c.Control, c.Facing);
            (_x, _y, _vx, _vy) = (c.X, c.Y, c.VelocityX, c.VelocityY);
            (_power, _powerMax, _priority, _juggle) = (c.Power, c.PowerMax, c.SpritePriority, c.Juggle);
            (_animation, _airTime) = (c.Animation, c.AirTime);
            _airElement = c.AirElement;
            _variables = new(c.Execution.Variables, StringComparer.Ordinal);
            _floats = new(c.Floats);
            _reactionEntryPending=c.ReactionEntryPending;_throwEntryPending=c.ThrowEntryPending;_reversalEntryPending=c.ReversalEntryPending;
            _guardEntryPending=c.GuardEntryPending;
            _directionEntryPending=c.DirectionEntryPending;
            _previous = c.PreviousState;
            _time = c.Time;
            _started = c.Execution.StartedFrame;
            _epoch = c.Execution.ContactEpoch;
            _active = c.ActiveHit;_reversal=c.ActiveReversal;
            _captured = c.CurrentHit;
            _hitKnown = true;
            _inherited = c.InheritedHit.HasValue;
            _width = _facts.PreparedWidth ?? (Frozen ? c.Width : default);
            if(_facts.PreparedPower is int power){Need(_facts.HelperContext==null&&power>=0&&power<=_powerMax,"Invalid staged root power.");_power=power;}
            if(_facts.PreparedVelocity is {} velocity)(_vx,_vy)=velocity;
            if(_facts.PreparedPosition is {} position)(_x,_y)=position;
            _attackDistance = c.AttackDistance;
            _guardHeight=c.GuardHeight;
            _fired = c.Execution.FiredTicks.ToArray();
            _motion = c.Execution.MotionFiredTicks.ToArray();
            _repeats = c.Execution.RepeatCounters?.ToArray();
            _motionRepeats = c.MotionRepeatCounters?.ToArray();
        }

        private void Turn()
        {
            _facing = -_facing;
            _vx = -_vx;
        }

        private void ChangeAnimation(int animation, int? element = null, int elapsed = 0,SourceBorrowedAnimation? borrowed=null)
        {
            _borrowedAnimation=borrowed;
            _animation = animation;
            (_airTime, _airElement) = Air.Start(element, elapsed);
        }

        private void Power(int value, bool add)
        {
            if(_facts.HelperContext!=null){if(add&&value==0)return;throw new InvalidOperationException("Helper shared root power write requires host settlement.");}
            _power=Math.Clamp(add?checked(_power+value):value,0,_powerMax);
        }

        private void Enter(int state, int? animation, bool? control, SourceActionTransferKind kind, int? site = null,int? previousOverride=null)
        {
            int? sourceLine = site.HasValue ? _line : null;
            if (Frozen) throw new InvalidOperationException("Deferred HitPause state initialization requires the host.");
            if(kind==SourceActionTransferKind.SelfState)_borrowedState=false;
            bool foreignRecovery=_borrowedState&&StateBank.BorrowedRecoveryCandidates.Contains(state);
            if(foreignRecovery&&(kind!=SourceActionTransferKind.ChangeState||_moveType!="H"||
                !StateBank.OwnsBorrowedRecoveryEdge(_state,state)||_facts.Reaction?.FallFacts is not {Valid:true}||
                _y!=0||_vy!=0||_ctrl||animation!=null||control!=null)||!_borrowedState&&_bank.BorrowedRecoveryCandidates.Contains(state))
                throw Missing("borrowed terminal recovery authority");
            if (!StateBank._states.TryGetValue(state, out var body))
                throw new SourceActionRefusedException(StateBank.Rejected.FirstOrDefault(r => r.State == state)
                    ?? new(state, _file, _line, _kind, "Missing positive state destination."));
            if (_ctrl && _stateType is "S" or "C" && _facts.AutoTurn && !_noAutoTurn && !_noFaceP2 &&
                (_facts.RoundState ?? throw Missing("roundstate")) <= 2 && Distance(true) < 0)
            {
                int turn = _stateType == "S" ? 5 : 6;
                if (turn != _animation||_borrowedAnimation!=null) ChangeAnimation(turn);
                Turn();
            }
            if (animation is int anim && anim != -1) ChangeAnimation(anim);
            if (control.HasValue) _ctrl = control.Value;

            (_file, _line, _kind) = (body.File, body.Line, "statedef");
            (_previous, _state, _started, _time, _epoch) = (previousOverride??_state, state, _frame, 0, 0);
            _fired = Enumerable.Repeat(-1, body.Ordinary).ToArray();
            _motion = Enumerable.Repeat(-1, body.Motion).ToArray();
            _repeats = body.Repeats ? new int[body.Ordinary] : null;
            _motionRepeats = body.RepeatsMotion ? new int[body.Motion] : null;
            var h = body.Header;
            string Axis(string key, string inherited) => Text(h[key], "value") is var flag && flag != "U" ? flag : inherited;
            _stateType = Axis("type", _stateType);
            _moveType = Axis("movetype", _moveType);
            if(_moveType=="H"&&(!(GroundReactionState(state)||ForeignReaction(state))||_facts.Reaction==null&&_facts.ThrowAuthority is not {IsReceiver:true}))throw Missing("ground reaction state authority");
            _physics = Axis("physics", _physics);
            if (_moveType != "A") _juggle = 0;
            // Header expressions can observe earlier effects. In particular
            // MoveHitPersist sees the counts after HitCountPersist ran.
            bool keepCounts = h.TryGetValue("hitcountpersist", out var hits) && Eval(hits).Truth;
            if (!keepCounts) _counts = new(0, 0, 0);
            bool keepContact = h.TryGetValue("movehitpersist", out var contact) && Eval(contact).Truth;
            if (!keepContact) _contact = default;
            bool keepHit = h.TryGetValue("hitdefpersist", out var def) && Eval(def).Truth;
            if(keepHit&&_reversal!=null)throw Missing("reversal persistence");
            if (keepHit && !_hitKnown) throw Missing("previous HitDef and AttackDist");
            if (!keepHit)
            {
                _active = null;_reversal=null;
                _captured = null;
                _attackDistance = _bank.Profile.AttackDistance;
                _guardHeight=_bank.Profile.GuardHeight;
            }
            _hitKnown = true;
            _inherited = _active != null;
            _transfers.Add(new(_previous, _state, kind, site, sourceLine, keepCounts, keepContact, keepHit));
            if (h.TryGetValue("sprpriority", out var priority)) _priority = Eval(priority).AsInt;
            if (h.TryGetValue("facep2", out var face) && Eval(face).Truth && !_noFaceP2 && Distance(true) < 0) Turn();
            if (h.TryGetValue("juggle", out var juggle)) _juggle = Eval(juggle).AsInt;
            if (h.TryGetValue("x", out var x)) _vx = Eval(x).AsFloat;
            if (h.TryGetValue("y", out var y)) _vy = Eval(y).AsFloat;
            if (h.TryGetValue("anim", out var entry))
            {
                int id = Eval(entry).AsInt;
                if (id != -1) ChangeAnimation(id);
            }
            if (h.TryGetValue("ctrl", out var ctrl)) _ctrl = Eval(ctrl).Truth;
            if (h.TryGetValue("poweradd", out var power)) Power(Eval(power).AsInt, true);
        }


        private void Motion(IReadOnlyDictionary<string, JsonElement> values)
        {
            // Each write is visible to the following operand of the same instruction.
            if (values.TryGetValue("x", out var x))
            {
                float amount = Eval(x).AsFloat;
                switch (_kind)
                {
                    case "velset": _vx = amount; break;
                    case "veladd": _vx += amount; break;
                    case "velmul": _vx *= amount; break;
                    case "posset": _x = _facts.CameraX + amount; break;
                    case "posadd": _x += _facing * amount; break;
                }
            }
            if (values.TryGetValue("y", out var y))
            {
                float amount = Eval(y).AsFloat;
                switch (_kind)
                {
                    case "velset": _vy = amount; break;
                    case "veladd": _vy += amount; break;
                    case "velmul": _vy *= amount; break;
                    case "posset": _y = amount; break;
                    case "posadd": _y += amount; break;
                }
            }
            CheckMotion();
        }

        private void CheckMotion()
        {
            if (!float.IsFinite(_x) || !float.IsFinite(_y) || !float.IsFinite(_vx) || !float.IsFinite(_vy))
                throw new InvalidOperationException("Nonfinite motion.");
        }

        private void Effect(int index, Site site)
        {
            // Materialize parameters once in compiler order, including side effects in
            // expressions. Reading a HitDef later never draws Random a second time.
            var values = new Dictionary<string, SourceActionValue>(StringComparer.Ordinal);
            foreach (var (name, value) in site.Code.Values)
            {
                var evaluated=Eval(value);
                if(evaluated.LegacyUndefined)throw new InvalidOperationException("Unproved legacy AnimElem controller operand.");
                values.Add(name,evaluated);
            }
            var receipt = new SourceActionEffect(_state, _time, index, site.Line, _kind,
                new ReadOnlyDictionary<string, SourceActionValue>(values)){CallPath=site.CallPath,CallOrdinal=site.CallOrdinal,ProjectileOrigin=_kind=="projectile"?new(_frame,_started,_x,_y,_facing):null};
            _effects.Add(receipt);
            void DistanceOverride(string key, bool hit)
            {
                if (!values.TryGetValue(key, out var value)) return;
                float front = value.AsFloat;
                float back = values.TryGetValue(key + ".2", out var b) ? b.AsFloat : hit ? 0 : _attackDistance.Back;
                _attackDistance = hit
                    ? new(front < 0 ? _attackDistance.Front : front, back < 0 ? _attackDistance.Back : back)
                    : new(Math.Max(0, front), Math.Max(0, back));
            }
            switch (_kind)
            {
                case "reversaldef":
                    _active=null;_captured=null;_inherited=false;_reversal=receipt;
                    break;
                case "hitdef":
                    _reversal=null;
                    _inherited = false;
                    DistanceOverride("guard.dist", true);
                    if(values.TryGetValue("guard.dist.height",out var top)&&_guardHeight is {} height)
                    {
                        float bottom=values.TryGetValue("guard.dist.height.2",out var low)?low.AsFloat:0;
                        _guardHeight=new(top.AsFloat<0?height.Front:top.AsFloat,bottom<0?height.Back:bottom);
                    }
                    DistanceOverride("guard.dist.width", true);
                    _active = values["attr"].Text == "" ? null : receipt;
                    _captured = _active == null ? null : ActivePayload(receipt, site.Slot, _epoch);
                    break;
                case "attackdist":
                    DistanceOverride("value", false);
                    DistanceOverride("width", false);
                    break;
                case "width":
                    if (values.TryGetValue("value", out var width))
                    {
                        float back = values.GetValueOrDefault("value.2").AsFloat;
                        _width = new(width.AsFloat, back, width.AsFloat, back);
                    }
                    if (values.TryGetValue("player", out var player))
                        _width = _width with { PlayerFront = player.AsFloat, PlayerBack = values.GetValueOrDefault("player.2").AsFloat };
                    if (values.TryGetValue("edge", out var edge))
                        _width = _width with { EdgeFront = edge.AsFloat, EdgeBack = values.GetValueOrDefault("edge.2").AsFloat };
                    break;
                case "assertspecial":
                    foreach (var value in values.Values)
                    {
                        if (value.Text == "NOAUTOTURN") _noAutoTurn = true;
                        if (value.Text == "NOFACEP2") _noFaceP2 = true;
                    }
                    break;
            }
        }

        private bool Execute(int index, Site site)
        {
            var fields = site.Code.Values;
            if (site.Barrier != null) throw new InvalidOperationException(site.Barrier);
            SourceActionValue Value() => Eval(fields["value"]);
            switch (_kind)
            {
                case "changestate":
                case "selfstate":
                    int state = Value().AsInt;
                    int ctrl = fields.TryGetValue("ctrl", out var c) ? Eval(c).AsInt : -1;
                    int? animation = fields.TryGetValue("anim", out var a) ? Eval(a).AsInt : null;
                    Enter(state, animation, ctrl < 0 ? null : ctrl != 0,
                        _kind == "changestate" ? SourceActionTransferKind.ChangeState : SourceActionTransferKind.SelfState, index);
                    return true;
                case "envcolor":
                    bool helperFlash=_facts.HelperContext!=null&&_facts.Contact.Hit==1&&_facts.Subjects?.Targets is {Count:1}&&
                        _moveType=="A"&&_active is {} activeFlash&&StateBank.OwnsHelperHit(activeFlash);
                    bool holdFlash=_facts.NeutralHoldAuthority is {IsReceiver:false} flashHold&&flashHold.Issuer==_bank.Identity&&
                        _state==flashHold.Continuation&&_active is {} releaseHit&&_bank.OwnsRootHit(releaseHit)&&
                        _bank.OwnsBorrowedAirNeutralHoldRelease(releaseHit.State,releaseHit.Site)&&_bank.BorrowedAirNeutralHoldContinuation(flashHold.Entry,flashHold.EntrySite,flashHold.EntryTarget)==flashHold.Continuation;
                    if(holdFlash&&!_borrowedState&&!Frozen&&_facts.AirAwareGroundGuard&&_facts.HelperContext==null)
                    {
                        Effect(index,site);var flash=_effects[^1].Values;
                        if(flash["time"].AsInt!=2||flash["under"].AsInt!=1||new[]{"value","value.2","value.3"}.Any(k=>flash[k].AsInt!=255))
                            throw Missing("unproved neutral hold release environment flash operands");
                        break;
                    }
                    if((_facts.SuperPauseOwner&&_facts.HelperContext==null||helperFlash)&&!_borrowedState&&!Frozen&&_facts.AirAwareGroundGuard)
                    {
                        Effect(index,site);var flash=_effects[^1].Values;
                        if(flash["time"].AsInt!=1||flash["under"].AsInt!=1&&!(helperFlash&&flash["under"].AsInt==0)||new[]{"value","value.2","value.3"}.Any(k=>flash[k].AsInt!=255))
                            throw Missing("unproved SuperPause or helper-hit environment flash operands");
                        break;
                    }
                    if(_facts.ThrowAuthority is not {IsReceiver:false}||_borrowedState||_moveType!="A"||
                        _facts.HelperContext!=null||Frozen||!_facts.AirAwareGroundGuard)
                        throw Missing("paired throw environment color host");
                    Effect(index,site);
                    var color=_effects[^1].Values;
                    if(color["time"].AsFloat!=1||color["value"].AsFloat!=0||color["value.2"].AsFloat!=0||
                        color["value.3"].AsFloat!=0||color["under"].AsFloat!=-1)
                        throw Missing("unproved paired throw environment color operands");
                    break;
                case "envshake":
                    bool rootShake=_facts.ThrowAuthority==null&&!_borrowedState&&_moveType=="A"&&!Frozen;
                    bool throwShake=_facts.ThrowAuthority is {IsReceiver:false}&&!_borrowedState&&_moveType=="A";
                    bool capturedShake=_facts.ThrowAuthority is {IsReceiver:true} shakeAuthority&&_borrowedState&&
                        shakeAuthority.Issuer==StateBank.Identity&&_moveType=="H"&&!Frozen;
                    if((!rootShake&&!throwShake&&(!_borrowedState||!ForeignReaction(_state)||_moveType!="H"||_facts.Reaction?.FallFacts is not {Valid:true}||
                        !capturedShake&&(fields.Count!=4||!fields.ContainsKey("phase"))))||
                        _facts.HelperContext!=null||!_facts.AirAwareGroundGuard||!new[]{"time","ampl"}.All(fields.ContainsKey)||!throwShake&&!fields.ContainsKey("freq"))throw Missing("root attack, borrowed reaction or paired throw environment shake host");
                    Effect(index,site);
                    var shake=_effects[^1].Values;
                    if(shake["time"].AsInt is <1 or >600||shake["time"].AsFloat!=shake["time"].AsInt||
                        Math.Abs(shake["ampl"].AsFloat)>4096||(shake.TryGetValue("phase",out var phase)&&Math.Abs(phase.AsFloat)>36000)||(shake.TryGetValue("freq",out var freq)&&Math.Abs(freq.AsFloat)>36000))
                        throw Missing("bounded environment shake operands");
                    if(rootShake)_effects[^1]=_effects[^1] with{VisualOwner=StateBank.Identity};
                    break;
                case "changeanim":
                case "changeanim2":
                    if(_kind=="changeanim2"&&(_moveType!="H"||_facts.Reaction==null&&_facts.ThrowAuthority is not {IsReceiver:true}||_facts.HelperContext!=null||_borrowedState&&Text(fields["value"],"kind")!="number"))throw Missing("borrowed AIR animation authority");
                    int? elem = fields.TryGetValue("elem", out var e) ? Eval(e).AsInt :
                        fields.ContainsKey("elemtime") ? 0 : null;
                    int elapsed = fields.TryGetValue("elemtime", out var t) ? Eval(t).AsInt : 0;
                    int selectedAnim=Value().AsInt;
                    var borrowedAnim=_kind=="changeanim2"&&_borrowedState?new SourceBorrowedAnimation(StateBank.Identity,_state,index,site.Line,_frame,selectedAnim):null;
                    ChangeAnimation(selectedAnim,elem,elapsed,borrowedAnim);
                    break;
                case "statetypeset":
                    if (fields.TryGetValue("statetype", out var type)) _stateType = Text(type, "value");
                    if (fields.TryGetValue("movetype", out var move)) _moveType = Text(move, "value");
                    if (fields.TryGetValue("physics", out var physics)) _physics = Text(physics, "value");
                    break;
                case "varset":
                case "varadd":
                    var operand = fields.Single();
                    Write(operand.Key, Eval(operand.Value), _kind == "varadd");
                    break;
                case "parentvarset": case "parentvaradd":
                    var parent=_facts.HelperContext??throw Missing("helper parent authority");
                    var parentOperand=fields.Single();
                    parent.ParentWrite(parentOperand.Key,Eval(parentOperand.Value),_kind=="parentvaradd");
                    break;
                case "helper":
                    if(_borrowedState||_facts.HelperContext!=null||_facts.RootHelperSpawner is not {} spawner)
                        throw Missing("positive root Helper transaction");
                    int seat=_facts.RootHelperSeat;
                    if(!spawner.HasCapacity(seat))break;
                    var helperValues=fields.ToDictionary(p=>p.Key,p=>Eval(p.Value),StringComparer.Ordinal);
                    spawner.Create(seat,0,site.Line,helperValues["name"].Text!,helperValues,helperValues["postype"].Text!.ToLowerInvariant(),null,(_x,_y),_facing,_state,index);
                    _effects.Add(new(_state,_time,index,site.Line,_kind,new ReadOnlyDictionary<string,SourceActionValue>(helperValues)));
                    break;
                case "fightfxexplod":
                    if(_borrowedState&&_facts.ThrowAuthority is {IsReceiver:true,CountedStrike:{} fxPlan}&&
                        _state==fxPlan.Release&&_moveType=="H"&&_facts.HelperContext==null&&!Frozen&&
                        StateBank.CountedStrikeCapturePlan(fxPlan.Initial,fxPlan.HitSite,fxPlan.HitId)==fxPlan&&
                        _facts.ExplodContext is {} borrowedFx)
                    {
                        Effect(index,site);
                        borrowedFx.RequestBorrowedFightFx(StateBank,_effects[^1],_x,_y,_facing);
                        break;
                    }
                    if(_facts.ThrowAuthority is not {IsReceiver:false}||_borrowedState||_facts.HelperContext!=null||Frozen||
                        _facts.ExplodContext is not {} fxContext)throw Missing("paired throw shared fightfx authority");
                    Effect(index,site);
                    fxContext.RequestThrowFightFx(_effects[^1],_x,_y,_facing);
                    break;
                case "explod":
                    var effectContext=_facts.ExplodContext??throw Missing("positive Explod transaction");
                    var operands=fields.ToDictionary(p=>p.Key,p=>Eval(p.Value),StringComparer.Ordinal);
                    SourceExplodRandomOffset? offset=null;
                    if(operands.TryGetValue("random.x",out var ex)&&operands.TryGetValue("random.y",out var ey))
                    {
                        if(_facts.HelperContext==null||_facts.Contact.Hit<=0||_facts.Subjects?.Targets is not {Count:1}||
                            operands["postype"].Text!="P2"||ex.AsFloat is <0 or >4096||ey.AsFloat is <0 or >4096)
                            throw Missing("actual helper hit random peer Explod scope");
                        var draws=_random??throw Missing("shared Explod RNG");
                        offset=new(ex.AsFloat,ey.AsFloat,draws.NextFloat(-ex.AsFloat/2,ex.AsFloat/2),draws.NextFloat(-ey.AsFloat/2,ey.AsFloat/2));
                    }
                    effectContext.CreateAt(0,_state,index,site.Line,operands["postype"].Text!.ToLowerInvariant(),operands,_x,_y,_facing,offset);
                    _effects.Add(new(_state,_time,index,site.Line,_kind,new ReadOnlyDictionary<string,SourceActionValue>(operands)));
                    break;
                case "removeexplod":
                    var removal=_facts.ExplodContext??throw Missing("positive RemoveExplod transaction");
                    var targetId=Eval(fields["id"]);
                    removal.Remove(targetId.AsInt);
                    _effects.Add(new(_state,_time,index,site.Line,_kind,new ReadOnlyDictionary<string,SourceActionValue>(
                        new Dictionary<string,SourceActionValue>{{"id",targetId}})));
                    break;
                case "modifyexplod":
                    var modification=_facts.ExplodContext??throw Missing("positive ModifyExplod transaction");
                    var selector=Eval(fields["id"]);
                    if(modification.Count(selector.AsInt)==0)break;
                    var mv=new Dictionary<string,SourceActionValue>(StringComparer.Ordinal){{"id",selector}};
                    foreach(var field in fields.Where(p=>p.Key!="id"))mv.Add(field.Key,Eval(field.Value));
                    modification.Modify(selector.AsInt,mv["scalex"].AsFloat,mv["scaley"].AsFloat,
                        mv.TryGetValue("ignorehitpause",out var ihp)?ihp.Truth:null);
                    _effects.Add(new(_state,_time,index,site.Line,_kind,new ReadOnlyDictionary<string,SourceActionValue>(mv)));
                    break;
                case "destroyself":
                    bool removeOwned=fields.TryGetValue("removeexplods",out var remove)&&Eval(remove).Truth;
                    if(_facts.HelperContext!=null)
                    {
                        if(removeOwned)
                            (_facts.ExplodContext??throw Missing("DestroySelf effect transaction")).Remove(-1);
                        _destroyed=true;return true;
                    }
                    break;
                case "varrandom":
                    int slot = Eval(fields["v"]).AsInt;
                    int min = 0, max = fields.TryGetValue("range", out var range) ? Eval(range).AsInt : 1000;
                    if (fields.TryGetValue("range.2", out var second)) (min, max) = (max, Eval(second).AsInt);
                    Write(Slot(slot), new((_random ?? throw Missing("shared RNG")).NextRange(min, max)), false);
                    break;
                case "varrangeset":
                    int first = fields.TryGetValue("first", out var a1) ? Eval(a1).AsInt : 0;
                    int last = fields.TryGetValue("last", out var a2) ? Eval(a2).AsInt : 59;
                    bool real = fields.ContainsKey("fvalue");
                    var fill = Eval(fields[real ? "fvalue" : "value"]);
                    if (first < 0 || last < first || last >= (real ? 40 : 60))
                        throw new InvalidOperationException("Unbound variable range.");
                    for (int i = first; i <= last; i++)
                        Write(real ? "f" + Slot(i) : Slot(i), fill, false);
                    break;
                case "hitvelset":
                    if(fields.TryGetValue("x",out var hx)&&Eval(hx).Truth)_vx=Reaction().XVelocity*_facing;
                    if(fields.TryGetValue("y",out var hy)&&Eval(hy).Truth)_vy=Reaction().YVelocity;
                    CheckMotion();
                    break;
                case "localset":
                    if(_state!=5110||_file!=Common)throw Missing("pinned fall local scope");
                    _fallLocal=Value();break;
                case "hitfallvel":
                    var fall=Reaction().FallFacts??throw Missing("fall velocity");
                    if(fall.XVelocity is float fx)_vx=fx;
                    _vy=fall.YVelocity;
                    CheckMotion();break;
                case "hitfalldamage":
                    if(Reaction().FallFacts==null)throw Missing("fall damage authority");
                    Effect(index,site);break;
                case "hitfallset":
                    if((_state!=5120&&!(_borrowedState&&StateBank.OwnsBorrowedRecoveryEdge(_previous,_state)))||_moveType!="I"||Value().AsInt!=1||Reaction().FallFacts==null)
                        throw Missing("native get-up fallflag reset");
                    Effect(index,site);break;
                case "playerpush":
                    if(_facts.HelperContext!=null||!_facts.AirAwareGroundGuard)throw Missing("root player push scope");
                    _pushDisabled=!Value().Truth;break;
                case "palfx":
                    if(_borrowedState&&_facts.ThrowAuthority is {IsReceiver:true,CountedStrike:{} capturedPlan}&&
                        _state==capturedPlan.Release&&_moveType=="H"&&_facts.HelperContext==null&&
                        StateBank.CountedStrikeCapturePlan(capturedPlan.Initial,capturedPlan.HitSite,capturedPlan.HitId)==capturedPlan&&
                        fields.Count==5&&new[]{"time","color","add","add.2","add.3"}.All(fields.ContainsKey))
                    {
                        Effect(index,site);var palette=_effects[^1].Values;
                        bool Bounded(string key,int lo,int hi)=>palette[key].Text==null&&!palette[key].LegacyUndefined&&
                            palette[key].AsFloat==palette[key].AsInt&&palette[key].AsInt>=lo&&palette[key].AsInt<=hi;
                        if(!Bounded("time",1,1)||!Bounded("color",1,1)||new[]{"add","add.2","add.3"}.Any(k=>!Bounded(k,-255,255)))
                            throw Missing("unproved counted strike receiver palette");
                        _effects[^1]=_effects[^1] with{VisualOwner=_bank.Identity};break;
                    }
                    if(_borrowedState&&_facts.ConditionalHelperReceiverState==_state&&_moveType=="H"&&
                        _facts.HelperContext==null&&StateBank.OwnsConditionalHelperParalysisBody(_state))
                    {
                        Effect(index,site);var pal=_effects[^1].Values;
                        bool BoundedPalette(string k,int min,int max)=>pal[k].Text==null&&!pal[k].LegacyUndefined&&pal[k].AsFloat==pal[k].AsInt&&pal[k].AsInt>=min&&pal[k].AsInt<=max;
                        if(pal.Count!=8||!BoundedPalette("time",1,1)||!BoundedPalette("color",1,1)||
                            new[]{"add","add.2","add.3"}.Any(k=>!BoundedPalette(k,-255,255))||
                            new[]{"mul","mul.2","mul.3"}.Any(k=>!BoundedPalette(k,0,1024)))
                            throw Missing("unproved borrowed receiver palette operands");
                        _effects[^1]=_effects[^1] with{VisualOwner=_bank.Identity};
                        break;
                    }
                    if(!_borrowedState&&_facts.HelperContext==null&&_moveType=="A"&&!Frozen&&_facts.AirAwareGroundGuard&&
                        fields.Count==7&&new[]{"time","add","add.2","add.3","mul","mul.2","mul.3"}.All(fields.ContainsKey))
                    {
                        Effect(index,site);
                        var pal=_effects[^1].Values;
                        bool Bounded(string k,int min,int max)=>pal[k].Text==null&&!pal[k].LegacyUndefined&&pal[k].AsFloat==pal[k].AsInt&&pal[k].AsInt>=min&&pal[k].AsInt<=max;
                        if(!Bounded("time",1,600)||new[]{"add","add.2","add.3"}.Any(k=>!Bounded(k,-255,255))||
                            new[]{"mul","mul.2","mul.3"}.Any(k=>!Bounded(k,0,1024)))
                            throw Missing("bounded own-root native PalFX operands");
                        _effects[^1]=_effects[^1] with{VisualOwner=StateBank.Identity};break;
                    }
                    if(_state is not (5201 or 5210)&&!(_state==5120&&_time==0&&_moveType=="I"&&_facts.HelperContext==null&&
                        _facts.Reaction?.FallFacts is {Valid:true}&&fields.Count==1&&fields.TryGetValue("time",out var reset)&&
                        Text(reset,"kind")=="number"&&Text(reset,"value")=="1"))throw Missing("recovery PalFX scope");
                    Effect(index,site);break;
                case "recoveryimpactfx":
                    if(_file!=Common||_state!=5201)throw Missing("pinned recovery impact scope");
                    Effect(index,site);break;
                case "gamemakeanim":
                    if(_state is not (5100 or 5110)||_facts.HelperContext!=null||Reaction().FallFacts==null||
                       _facts.ExplodContext is not {} impactContext)
                        throw Missing("legacy common fightfx authority");
                    // Native controller operand order: pos, under, value. No
                    // synthetic duration, art or extra RNG from this request.
                    var impact=fields.ToDictionary(p=>p.Key,p=>Eval(p.Value),StringComparer.Ordinal);
                    if(impact["x"].AsFloat!=0||impact["y"].AsFloat!=0)throw Missing("legacy common fightfx offset");
                    int impactAnim=impact["value"].AsInt;bool under=impact["under"].Truth;
                    impactContext.RequestGroundImpact(_state,index,site.Line,impactAnim,under,_x,_y,_facing);
                    _effects.Add(new(_state,_time,index,site.Line,_kind,new ReadOnlyDictionary<string,SourceActionValue>(impact)));
                    break;
                case "groundimpactfx":
                    if(_file!=Common||_state is not (5100 or 5110))throw Missing("pinned ground impact scope");
                    goto case "fallenvshake";
                case "fallenvshake":
                    if(Reaction().FallFacts==null)throw Missing("fall effect authority");
                    Effect(index,site);break;
                case "defencemulset":
                    if(_facts.Reaction==null)throw Missing("reaction defense reset authority");
                    Effect(index,site);
                    break;
                case "forcefeedback":
                    Effect(index,site);
                    break;
                case "ctrlset": _ctrl = Value().Truth; break;
                case "sprpriority": _priority = Value().AsInt; break;
                case "poweradd": Power(Value().AsInt, true); break;
                case "powerset": Power(Value().AsInt, false); break;
                case "posfreeze": _freezePosition = Value().Truth; break;
                case "movehitreset": _contact = default; _epoch++; break;
                case "gravity": _vy += _bank._movement["yaccel"]; break;
                case "turn": Turn(); break;
                case "veladd": case "velset": case "velmul": case "posset": case "posadd": Motion(fields); break;
                case "targetstate":
                    if(fields.TryGetValue("id",out var addressedTargetId))
                    {
                        if(_facts.ThrowAuthority is {IsReceiver:false,DelayedCarry:{} delayed}&&_state==delayed.Initial&&
                            _facts.PositiveTargetTransfer is {} ordered&&Eval(addressedTargetId).AsInt==delayed.HitId&&
                            LiteralSite(site,"value")==delayed.ReceiverEntry&&!_borrowedState&&_facts.HelperContext==null)
                        {
                            Effect(index,site);
                            ordered.Request(delayed.HitId,delayed.ReceiverEntry);
                            break;
                        }
                        if(!_facts.AirAwareGroundGuard||_borrowedState||_facts.HelperContext!=null||_facts.ThrowAuthority!=null)
                            throw Missing("ordered normal TargetState authority");
                        var addressed=Target(Eval(addressedTargetId).AsInt);
                        if(addressed==null)break; // native exact-ID lookup has no target
                        if(addressed.MoveType!="H"||addressed.Control!=false||addressed.StateType!="A"&&
                            !(addressed.StateType is "S" or "C"&&addressed.PositionY==0&&addressed.State is 5000 or 5010&&
                            LiteralSite(site,"value") is int launch&&StateBank.OwnsGroundBorrowedLaunch(launch)))
                            throw Missing("ordered airborne TargetState receiver");
                    }
                    else if(_facts.ThrowAuthority is not {IsReceiver:false}||_borrowedState||_facts.HelperContext!=null||Frozen)
                        throw Missing("paired throw TargetState authority");
                    Effect(index,site);
                    break;
                case "targetlifeadd":
                    if(_facts.ThrowAuthority is not {IsReceiver:false}||_borrowedState||_facts.HelperContext!=null||Frozen)
                        throw Missing("paired throw TargetLifeAdd authority");
                    Effect(index,site);
                    break;
                case "hitadd":
                    if(_facts.ThrowAuthority is not {IsReceiver:false}||_borrowedState||_facts.HelperContext!=null||Frozen||
                        _counts is not {} capturedCounts||Value().AsInt!=1)
                        throw Missing("paired capture HitAdd authority");
                    _counts=capturedCounts with{Hits=checked(capturedCounts.Hits+1),UniqueHits=checked(capturedCounts.UniqueHits+1)};
                    Effect(index,site);
                    break;
                case "bindtotarget":
                    // Authored legacy feet bind repositions the issuer before
                    // subsequent controllers, then implicitly binds its target.
                    if(_facts.ThrowAuthority is not {IsReceiver:false,AsymmetricIssuer:true}||_borrowedState||_facts.HelperContext!=null||Frozen||
                        _facts.Subjects?.Targets is not {Count:1} boundSubjects||boundSubjects[0].Actor is not {PositionX:float targetX,PositionY:float targetY,Facing:1 or -1,VelocityX:0,VelocityY:0} target||
                        _vx!=0||_vy!=0||targetY!=0)
                        throw Missing("authenticated stationary capture BindToTarget");
                    Effect(index,site);
                    var ownBind=_effects[^1].Values;
                    float bx=ownBind["x"].AsFloat,by=ownBind["y"].AsFloat;
                    if(ownBind["time"].AsInt!=1||!float.IsFinite(bx)||!float.IsFinite(by)||Math.Abs(bx)>4096||by!=0)
                        throw Missing("bounded feet BindToTarget operands");
                    _x=targetX+bx*target.Facing!.Value;_y=targetY+by;
                    break;
                case "targetbind":
                    bool neutralBind=_facts.NeutralHoldAuthority is {IsReceiver:false} hold&&hold.Issuer==_bank.Identity&&
                        _state==hold.Continuation&&_bank.BorrowedAirNeutralHoldContinuation(hold.Entry,hold.EntrySite,hold.EntryTarget)==hold.Continuation;
                    if((_facts.ThrowAuthority is not {IsReceiver:false}&&!neutralBind)||_borrowedState||_facts.HelperContext!=null||Frozen)
                        throw Missing("paired throw TargetBind authority");
                    Effect(index,site);
                    break;
                case "screenbound":
                    if((_facts.ThrowAuthority is not {IsReceiver:true}&&
                        !(_facts.Reaction is {NonFallingTrip:true}&&StateBank.OwnsGroundBorrowedTrip(_state,_bank)))||
                        !_borrowedState||_facts.HelperContext!=null||Frozen)
                        throw Missing("borrowed camera request authority");
                    Effect(index,site);
                    break;
                case "bindtoroot": case "bindtoparent":
                    if(_facts.HelperContext==null)throw new InvalidOperationException("Unproved positive root binding host.");
                    Effect(index,site);
                    break;
                case "reversaldef":
                    if(!_facts.AirAwareGroundGuard||_facts.HelperContext!=null)throw new InvalidOperationException("Unlinked root reversal host.");
                    Effect(index,site);break;
                case "superpause":
                    if(_facts.HelperContext!=null)
                    {
                        if(!_facts.AirAwareGroundGuard||_borrowedState||Frozen||_facts.Contact.Hit<=0||
                            _facts.Subjects?.Targets is not {Count:1}||_active is not {} activeStop||!StateBank.OwnsHelperHit(activeStop))
                            throw Missing("authenticated helper hit SuperPause scope");
                        Effect(index,site);
                        if(!StateBank.OwnsHelperSuperPause(_effects[^1]))throw Missing("bounded helper one-tick SuperPause operands");
                        break;
                    }
                    if(!_facts.AdmitPositiveScriptedPause||_facts.SuperPauseOwner||_borrowedState||_facts.HelperContext!=null||Frozen||
                        _facts.NativeActorId==null||_facts.ScriptedPauseTime!=0||site.CallPath!=null||site.CallOrdinal!=0)
                        throw Missing("positive SuperPause moving-owner timeline");
                    Effect(index,site);
                    if(!SourceImportedSuperOperands.TryDuration(_effects[^1],out _))throw Missing("bounded positive SuperPause operands");
                    Power(_effects[^1].Values["poweradd"].AsInt,true);
                    break;
                case "pause":
                    bool capturedPause=_borrowedState&&_facts.ThrowAuthority is {IsReceiver:true} captured&&
                        captured.Issuer==StateBank.Identity&&_moveType=="H"&&_stateType=="A"&&!_ctrl;
                    if(!_facts.AdmitPositiveScriptedPause||_borrowedState&&!capturedPause||_facts.HelperContext!=null||Frozen||
                        _facts.NativeActorId is not int nativePauseOwner||_facts.ScriptedPauseTime!=0||site.CallPath!=null||site.CallOrdinal!=0)
                        throw new InvalidOperationException("Unlinked positive scripted Pause match host.");
                    Effect(index,site);
                    if(!SourceScriptPauseRequest.TryPositiveDuration(_effects[^1],out _))
                        throw new InvalidOperationException("Unproved positive scripted Pause duration or operands.");
                    break;
                case "projectile":
                    if(!_facts.AirAwareGroundGuard||_facts.HelperContext is {} hc&&(hc.OverrideProjectileState!=_state||_time!=0||_borrowedState||Frozen))throw new InvalidOperationException("Unlinked projectile host.");
                    Effect(index,site);break;
                case "hitoverride":
                    if(!_facts.AirAwareGroundGuard||_facts.HelperContext==null||_borrowedState||Frozen)
                        throw new InvalidOperationException("Unlinked helper HitOverride host.");
                    Effect(index,site);
                    if(!StateBank.OwnsHelperOverride(_effects[^1]))throw new InvalidOperationException("Unproved helper HitOverride target.");
                    break;
                case "hitdef":
                    if(fields.ContainsKey("nochainid")&&(!_facts.AirAwareGroundGuard||_facts.HelperContext!=null||_borrowedState))
                        throw new InvalidOperationException("Unlinked NoChainID host.");
                    Effect(index,site);break;
                case "afterimagetime":
                    if(_borrowedState||_moveType!="A"||_facts.HelperContext!=null||Frozen||!_facts.AirAwareGroundGuard)
                        throw Missing("own root afterimage termination");
                    Effect(index,site);
                    _effects[^1]=_effects[^1] with{VisualOwner=StateBank.Identity};
                    break;
                case "stopsnd":
                    if(_borrowedState||_facts.HelperContext!=null||!_facts.AirAwareGroundGuard||
                        Eval(fields["channel"]).AsInt is <0 or >255)throw Missing("local positive root sound stop");
                    Effect(index,site);break;
                case "afterimage":
                    Effect(index,site);
                    _effects[^1]=_effects[^1] with{VisualOwner=StateBank.Identity};
                    break;
                case "playsnd": case "width": case "hitby": case "nothitby":
                case "assertspecial": case "attackdist": case "makedust":
                    Effect(index, site);
                    break;
                case "null": break;
                default: throw new InvalidOperationException("Unknown positive controller.");
            }
            return false;
        }

        private void Controllers()
        {
            // A transfer abandons the old tail. The destination runs immediately with
            // fresh state time and persistence, still before the one physics update.
            while (true)
            {
                if (++_visits > 64) throw new InvalidOperationException("Same-tick transition budget exceeded.");
                var body = StateBank._states[_state];
                _fallLocal=null;
                bool changed = false;
                for (int index = 0; index < body.Sites.Length; index++)
                {
                    var site = body.Sites[index];
                    var code = site.Code;
                    (_file, _line, _kind) = (body.File, site.Line, code.Kind);
                    int slot = site.Slot;
                    ref int fired = ref (slot < 0 ? ref _motion[~slot] : ref _fired[slot]);
                    if (!SourceControllerProgram.Eligible(code, fired, Frozen)) continue;
                    var repeat = slot < 0 ? _motionRepeats : _repeats;
                    int offset = slot < 0 ? ~slot : slot;
                    if (code.Persistent > 1 && repeat![offset] > 0 && --repeat[offset] > 0) continue;
                    if (!Eval(code.Condition).Truth) continue;
                    fired = _time;
                    if (code.Persistent > 1) repeat![offset] = code.Persistent;
                    if (!Execute(index, site)) continue;
                    if(_destroyed)return;
                    changed = true;
                    break;
                }
                if (!changed) break;
            }
        }

        private void Integrate()
        {
            if (!_freezePosition&&!_facts.ThrowBoundThisFrame)
            {
                _x += _vx * _facing;
                _y += _vy;
            }
            if(_facts.CornerPushOffset!=0)_x+=_facts.CornerPushOffset;
            switch (_physics)
            {
                case "S":
                    _vx *= _bank._movement["stand.friction"];
                    if (Math.Abs(_vx) < 1) _vx = 0;
                    break;
                case "C": _vx *= _bank._movement["crouch.friction"]; break;
                case "A": _vy += _bank._movement["yaccel"]; break;
            }
            CheckMotion();
            if (_physics == "A" && _vy > 0 && _y >= 0 && _state != 105)
            {
                Enter(52, null, null, SourceActionTransferKind.Landing);
                Controllers();
            }
        }

        public SourceActionStep Run(SourceActionSelection? selected)
        {
            if (selected != null)
            {
                Need(selected.Archive == _bank.Archive && selected.CommandSource == _bank.CommandSource,
                    "Selection belongs to another source.");
                // Identical DEF and CMD bytes can name different relative CNS or
                // AIR members in sibling directories of the same archive.
                if (_bank.MultipleDefinitions || selected.Definition != null || selected.DefinitionSource != null)
                    Need(selected.Definition == _bank.Definition && selected.DefinitionSource == _bank.DefinitionSource,
                        "Missing or mismatched selected DEF binding.");
            }
            try
            {
                if ((!_facts.OwnState&&!_borrowedState) || _facts.GlobalPaused)
                    throw new InvalidOperationException(!_facts.OwnState ? "Foreign state ownership requires the host."
                        : "Global pause scheduling requires the host.");
                // No receiver state is transferred by the candidate positive
                // interpreter. Refuse a reported hit on a borrowing activation
                // until the real contact host can bind the target/state owner.
                if(_facts.Contact.Hit!=0&&new SourceActionHitState(_bank.Identity,_active,_captured,_attackDistance).ReceiverState is {KeepState:false} transfer&&
                    !(_facts.BorrowedHitAuthority is {} authority&&transfer.UseAttackerLibrary&&_active is {} activation&&
                        authority.Owner==_bank.Identity&&authority.State==activation.State&&authority.Site==activation.Site&&authority.Time==activation.Time&&
                        authority.Started==_started&&authority.Target==transfer.State&&
                        (authority.ConditionalHelper?_facts.HelperContext!=null&&_bank.OwnsConditionalHelperReceiverEffect(activation)&&
                            _bank.OwnsConditionalHelperParalysisBody(transfer.State):
                            authority.NeutralHoldNext is int next?activation.Time>=0&&_time>activation.Time&&
                            (authority.NeutralHoldRepeat?activation.State==next&&_bank.OwnsBorrowedAirNeutralHoldRepeat(activation.State,activation.Site,transfer.State):
                            _bank.BorrowedAirNeutralHoldContinuation(activation.State,activation.Site,transfer.State)==next):
                            _bank.OwnsHistoricalBorrowedHitDef(activation.State,activation.Site,activation.Time,_time,transfer.State))))
                    throw new InvalidOperationException("Unlinked source HitDef receiver state transfer on contact.");
                // For example -2 host writes, followed by -1 writes even on ticks
                // that did not produce a new state. No host snapshots are installed.
                if (_facts.PriorWrites?.Variables is { } vars)
                    foreach (var (index, value) in vars) Write(Slot(index), new(value), false);
                if (_facts.PriorWrites?.Floats is { } floats)
                    foreach (var (index, value) in floats)
                    {
                        Need(index is >= 0 and < 40 && float.IsFinite(value), "Invalid float write.");
                        _floats[index] = value;
                    }
                if(_throwEntryPending)
                {
                    if(selected!=null||_facts.ThrowAuthority==null)throw Missing("paired deferred throw header");
                    if(!Frozen){
                        var initialCounts=_counts;var initialContact=_contact;
                        Enter(_state,null,false,SourceActionTransferKind.Selection,previousOverride:_previous);
                        if(_facts.ThrowAuthority is {IsReceiver:false,AsymmetricIssuer:true}){_counts=initialCounts;_contact=initialContact;}
                        _throwEntryPending=false;
                    }
                    else if(_facts.ThrowAuthority is not {IsReceiver:true}&&_facts.ThrowAuthority is not {AsymmetricIssuer:true})throw Missing("unlinked frozen throw issuer");
                }
                if(_reversalEntryPending)
                {
                    if(selected!=null||_facts.ReversalTransferAuthority is not {} counter||!_bank.OwnsReversalTransfer(counter)||
                        counter.State!=_previous||counter.Values["p1stateno"].AsInt!=_state)
                        throw Missing("source reversal pending transfer authority");
                    if(!Frozen)
                    {
                        Enter(_state,null,false,SourceActionTransferKind.Selection,previousOverride:_previous);
                        _reversalEntryPending=false;
                    }
                }
                if(_reactionEntryPending)
                {
                    if(selected!=null||_facts.Reaction==null||Frozen)throw new InvalidOperationException("Unlinked competing ground reception entry.");
                    Enter(_state,null,false,SourceActionTransferKind.Selection,previousOverride:_previous);
                }
                if(_guardEntryPending)
                {
                    if(_facts.GroundGuard is not {InGuardDistance:true,BackHeld:true}||Frozen)
                        throw new InvalidOperationException("Unproved deferred native guard entry.");
                    if(selected==null)Enter(120,null,null,SourceActionTransferKind.Selection,previousOverride:_previous);
                }
                if(_directionEntryPending)
                {
                    if(_facts.PreparedGroundDirection!=_state||Frozen)
                        throw new InvalidOperationException("Unproved deferred native direction entry.");
                    if(selected==null)Enter(_state,null,null,SourceActionTransferKind.NativeDirection,previousOverride:_previous);
                }
                if (selected != null)
                {
                    if (selected.VariableWrites != null)
                        foreach (var (index, value) in selected.VariableWrites) Write(Slot(index), new(value), false);
                    Enter(selected.State, selected.Animation, selected.Control, SourceActionTransferKind.Selection);
                }
                if((_moveType=="H"||_borrowedState&&StateBank.BorrowedRecoveryCandidates.Contains(_state))&&_facts.Reaction==null&&_facts.ThrowAuthority is not {IsReceiver:true})throw Missing("ground reaction state authority");
                int lockAir=_airTime,lockElement=_airElement;
                bool keepLock=_facts.CommonLockAnimation==_animation&&_borrowedAnimation==null;
                if(_facts.CommonLockAnimation!=null&&(selected!=null||_ctrl||Frozen||_state is not(0 or 11)||_moveType!="I"))
                    throw new InvalidOperationException("Unproved common lock entry.");
                Controllers();
                if(_facts.CommonLockAnimation is int locked)
                {
                    if(_state is not(0 or 11)||_moveType!="I"||_stateType is not("S" or "C")||_y!=0)
                        throw new InvalidOperationException("Unlinked source movement during common lock.");
                    _ctrl=false;_vx=0;_vy=0;
                    if(_animation!=locked||_borrowedAnimation!=null){ChangeAnimation(locked);if(keepLock){_airTime=lockAir;_airElement=lockElement;}}
                }
                if(!Frozen&&_state==5110&&_time>=1&&_facts.Reaction?.FallFacts is {DownTime:0}&&_facts.Life>0)
                {Enter(5120,null,null,SourceActionTransferKind.ChangeState);Controllers();}
                bool? guarding=null;
                if(_facts.GroundGuard is {} guard&&!_destroyed)
                {
                    if(_stateType is not ("S" or "C")||_y!=0)
                    {
                        bool boundStandingReceiver=_stateType=="S"&&_y<0&&_borrowedState&&_moveType=="H"&&!_ctrl&&
                            _facts.ThrowAuthority is {IsReceiver:true} captureAuthority&&captureAuthority.Issuer==StateBank.Identity&&
                            (_facts.Reaction?.NonFallingCapture==true||captureAuthority.DelayedCarry!=null);
                        bool delayedFinish=_stateType=="S"&&_moveType=="A"&&!_ctrl&&!_borrowedState&&_physics=="N"&&
                            _facts.ThrowAuthority is {IsReceiver:false,DelayedCarry:{} delayed}&&_state==delayed.Finish;
                        if(!_facts.AirAwareGroundGuard||_stateType is not ("A" or "L")&&!boundStandingReceiver&&!delayedFinish)throw new InvalidOperationException("Unlinked airborne guard geometry.");
                        guarding=false;
                    }
                    else
                    {
                    // Native actionRun checks the freshly buffered physical back after controllers.
                    guarding=guard.BackHeld&&((_ctrl&&_moveType=="I")||NativeGuardState(_state));
                    if(!Frozen&&_ctrl&&_moveType=="I"&&guard.InGuardDistance&&guarding.Value&&!NativeGuardState(_state))
                    {
                        Enter(120,null,null,SourceActionTransferKind.Selection);
                        Controllers();
                    }
                    // Native actionRun guard-end exit precedes its one position update.
                    if(!Frozen&&_state==140)
                    {
                        int total=AirBank.ReadAir(_animation,_airTime,_airElement).TotalTime;
                        if(total<0||_time>=total){Enter(_stateType=="C"?11:0,null,null,SourceActionTransferKind.ChangeState);Controllers();}
                    }
                    // Native update() sets SCF_guard in all guard states for active actors,
                    // including a guard-end/impact state on the frame physical back is released.
                    if(!Frozen&&NativeGuardState(_state))guarding=true;
                    }
                }
                if(_moveType=="H"&&(_stateType is "A" or "L")&&(!_facts.AirAwareGroundGuard||_state is not (5000 or 5010 or 5020 or 5030 or 5035 or 5040 or 5050 or 5070 or 5071 or 5100 or 5101 or 5110 or 5200 or 5201 or 290 or 291 or 292 or 293)&&!ForeignReaction(_state)||_facts.Reaction?.Fall==true&&_facts.Reaction.FallFacts==null))throw new InvalidOperationException("Unlinked airborne reaction motion.");
                if (!Frozen&&!_destroyed) Integrate();
                var pose = Air.Pose(_airTime, _airElement);
                int nextClock = Frozen ? _airTime : Air.Advance(_airTime);
                var localHit = _inherited ? null : _captured;
                var execution = new SourceActionState(Move(_state), _throwEntryPending||_reversalEntryPending?checked(_frame+1):_started, _variables, _fired, localHit?.Controller ?? -1,
                    _moveType, _stateType, _epoch, _motion)
                {
                    EvaluatedHitDef = localHit, RepeatCounters = _repeats == null ? null : Array.AsReadOnly(_repeats)
                };
                var after = new SourceActionCursor(_bank.Identity, checked(_frame + 1), _state, _previous, Frozen ? _time : checked(_time + 1),
                    _animation, nextClock, Frozen ? _airElement : Air.ElementAt(nextClock),
                    _ctrl, _facing, _physics, _x, _y, _vx, _vy,
                    _power, _powerMax, _priority, _juggle, execution, new ReadOnlyDictionary<int, float>(_floats), _random?.State,
                    _active, _counts, _width, _attackDistance, _motionRepeats == null ? null : Array.AsReadOnly(_motionRepeats),
                    _inherited ? _captured : null){ActiveReversal=_reversal,PushDisabled=_pushDisabled,GuardHeight=_guardHeight,BorrowedStateOwner=_borrowedState?StateBank.Identity:null,BorrowedAnimation=_borrowedAnimation,ThrowEntryPending=_throwEntryPending,ReversalEntryPending=_reversalEntryPending};
                _bank.ValidateCursor(after,_borrowedState||_borrowedAnimation!=null?_facts.BorrowedStateBank:null);
                var local = _bank.CollisionLayers(pose.Frame,_bank.PlayerBox(_stateType, _width, _facts.Sizes, _facts.Front));
                return new(after, pose, _effects.AsReadOnly(), _visits, _contact, _transfers.AsReadOnly(), local){Destroyed=_destroyed,Guarding=guarding};
            }
            catch (SourceActionRefusedException) { throw; }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or ArithmeticException or KeyNotFoundException)
            {
                throw new SourceActionRefusedException(new(_state, _file, _line, _kind, ex.Message));
            }
        }
    }
}
