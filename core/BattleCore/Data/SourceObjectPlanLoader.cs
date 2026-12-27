using System.Text.Json;
using System.Text.Json.Nodes;
using System.Globalization;
using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using SourcePaletteRgb=NewKOF.BattleCore.State.SourcePaletteRgb;

namespace NewKOF.BattleCore.Data;

/// <summary>Explicit sidecar paired with the isolated fighter already validated by the caller.</summary>
public sealed record SourceObjectPlanDocument(FighterDefinition Fighter, string Json, string SourceName);

/// <summary>Immutable compiled plan, restricted to the exact fighter instance supplied for each opt-in seat.</summary>
public sealed class IsolatedSourceObjectPlan
{
    private readonly FighterDefinition? _p1, _p2;
    private readonly SourceObjectPlan _plan;
    internal IsolatedSourceObjectPlan(SourceObjectPlan plan, FighterDefinition? p1, FighterDefinition? p2)
        => (_plan,_p1,_p2)=(plan,p1,p2);
    public SourceRoundExitPolicy? RoundExit=>_plan.RoundExit;
    public bool HasWinnerRootPresentation=>_plan.HasWinnerRootPresentation;
    public SourceObjectPlan ForRoster(FightRoster roster)
    {
        ArgumentNullException.ThrowIfNull(roster);
        if ((_p1 is not null && !ReferenceEquals(_p1,roster.Player1)) ||
            (_p2 is not null && !ReferenceEquals(_p2,roster.Player2)))
            throw new ArgumentException("Source object plan requires its original isolated fighter in the same seat.");
        _plan.ValidateRootTransfers(roster);
        _plan.ValidateNativeActionScopes(roster);
        _plan.ValidateOwnedEffectSources(roster);
        for(int seat=0;seat<2;seat++)_plan.ValidateWinnerSourceCorpus(roster.Fighter(seat),seat);
        return _plan;
    }
}

/// <summary>Read the optional v1 isolation sidecar only. No scan, implicit default, or new source evaluator.</summary>
public static class SourceObjectPlanLoader
{
    public const int MaxDocumentBytes=2*1024*1024;
    public static IsolatedSourceObjectPlan? Load(SourceObjectPlanDocument? p1, SourceObjectPlanDocument? p2)
    {
        if(p1 is null && p2 is null) return null;
        var definitions=new List<SourceObjectDefinition>();
        var rules=new List<SourceObjectSpawnRule>();
        var transferDomains=new List<SourceTransferDomain>();
        var routes=new List<SourceObjectCommandRoute>();
        var scopes=new List<SourceRootScope>();
        var winnerSelectors=new List<SourceWinnerSelector>();
        var winnerRootBranches=new List<SourceWinnerRootBranch>();
        var winnerWaits=new List<SourceWinnerWaitFor>();var resultBankSeats=new List<(int Seat,int Anchor,int Terminal)>();
        SourceRoundExitPolicy? roundExit=null;
        ReadSeat(0,p1); ReadSeat(1,p2);
        if(transferDomains.Count>0 && (p1?.Fighter.SourceNeutral is not null || p2?.Fighter.SourceNeutral is not null))
            throw new ArgumentException("A source root-neutral program cannot use a paired target-state domain.");
        try {
            var plan=new SourceObjectPlan(definitions,rules,commandRoutes:routes,rootScopes:scopes,winnerSelectors:winnerSelectors,winnerRootBranches:winnerRootBranches,winnerWaits:winnerWaits,roundExit:roundExit,targetStateDomains:transferDomains,automaticPrograms:[p1?.Fighter.SourceNeutral,p2?.Fighter.SourceNeutral],resultBankSeats:resultBankSeats);
            plan.BindPairedFighters(p1?.Fighter,p2?.Fighter);
            if(p1 is not null)plan.ValidateRootOnlyFighter(p1.Fighter,0);
            if(p2 is not null)plan.ValidateRootOnlyFighter(p2.Fighter,1);
            if(p1 is not null){plan.ValidateOwnedEffectSources(p1.Fighter,0);plan.ValidateWinnerSourceCorpus(p1.Fighter,0);}
            if(p2 is not null){plan.ValidateOwnedEffectSources(p2.Fighter,1);plan.ValidateWinnerSourceCorpus(p2.Fighter,1);}
            if(p1?.Fighter.SourceNeutral?.RootModeSlots.Count>0)plan.ValidateAutomaticRoster(p1.Fighter,0);
            if(p2?.Fighter.SourceNeutral?.RootModeSlots.Count>0)plan.ValidateAutomaticRoster(p2.Fighter,1);
            return new(plan,p1?.Fighter,p2?.Fighter);
        } catch (ArgumentException e) {
            throw new ArgumentException($"Object plan {p1?.SourceName} / {p2?.SourceName}: {e.Message}",e);
        }

        void ReadSeat(int seat,SourceObjectPlanDocument? doc)
        {
            if(doc is null)return;
            try {
                ArgumentNullException.ThrowIfNull(doc.Fighter);
                if(doc.Json is null || doc.Json.Length>MaxDocumentBytes ||
                    System.Text.Encoding.UTF8.GetByteCount(doc.Json)>MaxDocumentBytes)
                    throw new ArgumentException("Missing or oversized source object plan.");
                using var parsed=JsonDocument.Parse(doc.Json,new JsonDocumentOptions { MaxDepth=64 });
                var root=parsed.RootElement;
                RejectDuplicateKeys(root);
                int version=Int(root,"schemaVersion");
                if(version==1)Fields(root,"schemaVersion","fighterId","definitions","spawnRules","commandRoutes");
                else Fields(root,"schemaVersion","fighterId","definitions","spawnRules","commandRoutes","rootOnly","ownMinusThree","ownMinusThreeWithRootCreators","repeatOwnedRootCreator","repeatOwnedRootCreatorClock","repeatOwnedRootParentWrite","repeatOwnedRootParentPredicate","repeatOwnedLocalPredicateStore","repeatOwnedLocalHeaderDefaults","repeatOwnedLocalIndependentAir","repeatOwnedLocalParentSelect","repeatOwnedLocalRetainedOutro","repeatOwnedLocalNonretiringNeutral","repeatOwnedLocalSingleTransition","repeatOwnedLocalInheritedAnimation","repeatOwnedLocalExplicitAnimationRestart","rootVariableSlots","rootNativeIntegers","nativeRoundEntry","rootPaletteBootstrap","rootIdentity","globalControllers","rootPaletteControllers","commandGuards","winnerSelector","winnerRootBranches","winnerWaitFor","winnerClockEndpoints","roundExit","targetStateDomain");
                bool rootOnly=root.TryGetProperty("rootOnly",out var rootMarker);
                bool ownMinusThree=root.TryGetProperty("ownMinusThree",out var phaseMarker);
                bool ownCreatorPhase=root.TryGetProperty("ownMinusThreeWithRootCreators",out var creatorMarker);
                bool repeatCreator=root.TryGetProperty("repeatOwnedRootCreator",out var repeatMarker);
                bool repeatClock=root.TryGetProperty("repeatOwnedRootCreatorClock",out var clockMarker);
                bool repeatParent=root.TryGetProperty("repeatOwnedRootParentWrite",out var parentMarker);
                bool repeatPredicate=root.TryGetProperty("repeatOwnedRootParentPredicate",out var predicateMarker);
                bool repeatLocal=root.TryGetProperty("repeatOwnedLocalPredicateStore",out var localMarker);
                bool repeatHeader=root.TryGetProperty("repeatOwnedLocalHeaderDefaults",out var headerMarker);
                bool repeatAir=root.TryGetProperty("repeatOwnedLocalIndependentAir",out var airMarker);
                bool repeatSelect=root.TryGetProperty("repeatOwnedLocalParentSelect",out var selectMarker);
                bool retainedOutro=root.TryGetProperty("repeatOwnedLocalRetainedOutro",out var retainedMarker);
                bool nonretiringNeutral=root.TryGetProperty("repeatOwnedLocalNonretiringNeutral",out var nonretiringMarker);
                bool singleTransition=root.TryGetProperty("repeatOwnedLocalSingleTransition",out var transitionMarker);
                bool inheritedAnimation=root.TryGetProperty("repeatOwnedLocalInheritedAnimation",out var inheritedMarker);
                bool explicitRestart=root.TryGetProperty("repeatOwnedLocalExplicitAnimationRestart",out var restartMarker);
                if(explicitRestart && (!singleTransition || inheritedAnimation || restartMarker.ValueKind!=JsonValueKind.True))
                    throw new ArgumentException("Explicit AIR restart requires one single transition without inheritance.");
                if(inheritedAnimation && (!singleTransition || inheritedMarker.ValueKind!=JsonValueKind.True))
                    throw new ArgumentException("Inherited animation requires its explicit single neutral transition scope.");
                if(singleTransition && (!nonretiringNeutral || transitionMarker.ValueKind!=JsonValueKind.True))
                    throw new ArgumentException("Single neutral transition requires its explicit nonretiring scope.");
                if(nonretiringNeutral && (!retainedOutro || nonretiringMarker.ValueKind!=JsonValueKind.True))
                    throw new ArgumentException("Nonretiring neutral requires explicit true retained-neutral scope.");
                if(retainedOutro && (!repeatSelect || retainedMarker.ValueKind!=JsonValueKind.True))
                    throw new ArgumentException("Retained neutral outro requires explicit true parent selection scope.");
                if(repeatSelect && (!repeatAir || selectMarker.ValueKind!=JsonValueKind.True))
                    throw new ArgumentException("Parent selection requires explicit true independent AIR scope.");
                if(repeatAir && (!repeatHeader || airMarker.ValueKind!=JsonValueKind.True))
                    throw new ArgumentException("Independent AIR requires an explicit true header-default scope.");
                if(repeatHeader && (!repeatLocal || headerMarker.ValueKind!=JsonValueKind.True))
                    throw new ArgumentException("Repeat header defaults require an explicit true local store scope.");
                if(repeatLocal && (!repeatPredicate || localMarker.ValueKind!=JsonValueKind.True))
                    throw new ArgumentException("Repeat local stores require an explicit true repeat parent predicate scope.");
                if(repeatPredicate && (!repeatParent || predicateMarker.ValueKind!=JsonValueKind.True))
                    throw new ArgumentException("Repeat parent predicates require an explicit true repeat parent scope.");
                if(repeatParent && (!repeatClock || parentMarker.ValueKind!=JsonValueKind.True))
                    throw new ArgumentException("Repeat parent writes require an explicit true repeat clock scope.");
                if(repeatClock && (!repeatCreator || clockMarker.ValueKind!=JsonValueKind.True))
                    throw new ArgumentException("Repeat creator clocks require an explicit true repeat creator scope.");
                if(repeatCreator && (!ownCreatorPhase || repeatMarker.ValueKind!=JsonValueKind.True))
                    throw new ArgumentException("Repeat creator requires its explicit true own phase creator scope.");
                if(ownCreatorPhase){
                    if(rootOnly || ownMinusThree || version!=2 || creatorMarker.ValueKind!=JsonValueKind.True)
                        throw new ArgumentException("Own -3 creator marker requires a distinct explicitly true v2 scope.");
                    Fields(root,"schemaVersion","fighterId","definitions","spawnRules","commandRoutes","ownMinusThreeWithRootCreators","repeatOwnedRootCreator","repeatOwnedRootCreatorClock","repeatOwnedRootParentWrite","repeatOwnedRootParentPredicate","repeatOwnedLocalPredicateStore","repeatOwnedLocalHeaderDefaults","repeatOwnedLocalIndependentAir","repeatOwnedLocalParentSelect","repeatOwnedLocalRetainedOutro","repeatOwnedLocalNonretiringNeutral","repeatOwnedLocalSingleTransition","repeatOwnedLocalInheritedAnimation","repeatOwnedLocalExplicitAnimationRestart","rootVariableSlots","rootNativeIntegers","globalControllers","commandGuards");
                    if(Items(root,"definitions").Count()!=1 || Items(root,"spawnRules").Count()!=1 || Items(root,"commandRoutes").Any() ||
                        !root.TryGetProperty("rootVariableSlots",out _) || !root.TryGetProperty("rootNativeIntegers",out _) ||
                        !root.TryGetProperty("globalControllers",out _))
                        throw new ArgumentException("Own -3 creator scope requires its single direct birth and native integer bank.");
                }
                if(ownMinusThree && (!rootOnly || version!=2 || phaseMarker.ValueKind!=JsonValueKind.True))
                    throw new ArgumentException("Own -3 marker must be explicitly true in root-only v2.");
                if(rootOnly){
                    if(version!=2 || rootMarker.ValueKind!=JsonValueKind.True)
                        throw new ArgumentException("Root-only marker must be explicitly true in source schema v2.");
                    Fields(root,"schemaVersion","fighterId","definitions","spawnRules","commandRoutes","rootOnly","ownMinusThree","rootVariableSlots","rootNativeIntegers","globalControllers","commandGuards");
                    if(Items(root,"definitions").Any() || Items(root,"spawnRules").Any() || Items(root,"commandRoutes").Any() ||
                        !root.TryGetProperty("rootVariableSlots",out _) || !root.TryGetProperty("rootNativeIntegers",out _) ||
                        !root.TryGetProperty("globalControllers",out _))
                        throw new ArgumentException("Root-only source scope cannot create actual objects and must have its native bank.");
                }
                if(root.TryGetProperty("winnerClockEndpoints",out var endpoints)){
                    Fields(endpoints,"anchor","terminal");
                    if(doc.Fighter.WinnerClockCorpus is not {} source || source.Anchor!=Int(endpoints,"anchor") || source.Terminal!=Int(endpoints,"terminal"))
                        throw new ArgumentException("Winner root lifecycle belongs to another source fighter.");
                    resultBankSeats.Add((seat,source.Anchor,source.Terminal));
                }else if(doc.Fighter.WinnerClockCorpus is not null)throw new ArgumentException("Missing source winner lifecycle endpoints.");
                if(root.TryGetProperty("roundExit",out var exitPolicyRow)) {
                    Fields(exitPolicyRow,"nominalTicks","maximumTicks","fadeTicks","skipAfterTicks");
                    var candidate=new SourceRoundExitPolicy(Int(exitPolicyRow,"nominalTicks"),Int(exitPolicyRow,"maximumTicks"),Int(exitPolicyRow,"fadeTicks"),Int(exitPolicyRow,"skipAfterTicks"));
                    if(roundExit is not null && roundExit!=candidate)throw new ArgumentException("Both seats must agree on the match phase exit policy.");
                    roundExit=candidate;
                }
                if(version is not (1 or 2))throw new ArgumentException("Unsupported schemaVersion.");
                if(Text(root,"fighterId")!=doc.Fighter.FighterId)throw new ArgumentException("fighterId does not match isolated fighter.");
                if(version==2 && !rootOnly && !Items(root,"spawnRules").Any(r=>Text(r,"phase") is "GlobalTick" or "RootController" or "WinnerOutro" or "RootMinusOneTail"))
                    throw new ArgumentException("Version 2 requires an authored GlobalTick, RootController, WinnerOutro or RootMinusOneTail rule.");
                var opening=root.TryGetProperty("rootPaletteBootstrap",out var openingRow)?SourcePaletteBootstrap.Read(openingRow):null;
                if(opening!=doc.Fighter.SourceNeutral?.OpeningPalette)
                    throw new ArgumentException("Opening palette provider differs between its fighter and source plan.");
                if(version==2 && (root.TryGetProperty("rootPaletteControllers",out _) || root.TryGetProperty("rootIdentity",out _) || root.TryGetProperty("nativeRoundEntry",out _) || root.TryGetProperty("rootPaletteBootstrap",out _) || root.TryGetProperty("rootNativeIntegers",out _) || root.TryGetProperty("rootVariableSlots",out _) || root.TryGetProperty("globalControllers",out _) || root.TryGetProperty("commandGuards",out _))){
                    IEnumerable<JsonElement> Optional(string key)=>root.TryGetProperty(key,out _)?Items(root,key).ToArray():Array.Empty<JsonElement>();
                    var writes=Optional("globalControllers").Select(r=>{
                        Fields(r,"order","kind","slot","condition","value","ignoreHitPause","ownedEffectSources","phase");
                        int phase=0;
                        if(r.TryGetProperty("phase",out var phaseValue)){
                            if(!(ownMinusThree || ownCreatorPhase) || phaseValue.ValueKind!=JsonValueKind.Number || !phaseValue.TryGetInt32(out phase) || phase!=-3)
                                throw new ArgumentException("Only explicit phase -3 is admitted in own-minus-three root scope.");
                        }
                        var effects=r.TryGetProperty("ownedEffectSources",out _)?Items(r,"ownedEffectSources").Take(129).Select(item=>{
                            Fields(item,"state","controller","animation");
                            return new SourceOwnedEffectSite(Int(item,"state"),Int(item,"controller"),Int(item,"animation"));
                        }).ToArray():null;
                        return new SourceRootWrite(Int(r,"order"),Text(r,"kind") switch {"VarSet"=>false,"VarAdd"=>true,_=>throw new ArgumentException("Unsupported global controller.")},
                            Text(r,"slot"),r.GetProperty("condition"),r.GetProperty("value"),r.GetProperty("ignoreHitPause").GetBoolean()){OwnedEffectSources=effects,Phase=phase};
                    });
                    var palette=root.TryGetProperty("rootPaletteControllers",out _)?Items(root,"rootPaletteControllers").Select(r=>{
                        Fields(r,"order","condition","time","add","mul","ignoreHitPause");
                        SourcePaletteRgb Rgb(string key){
                            var v=Items(r,key).Take(4).Select(c=>c.GetInt32()).ToArray();
                            if(v.Length!=3)throw new ArgumentException("A static PalFX color requires exactly three literal RGB lanes.");
                            return new(v[0],v[1],v[2]);
                        }
                        return new SourceRootPaletteWrite(Int(r,"order"),r.GetProperty("condition"),
                            new(Int(r,"time"),Rgb("add"),Rgb("mul")),r.GetProperty("ignoreHitPause").GetBoolean());
                    }):null;
                    var guards=Optional("commandGuards").Select(r=>{
                        Fields(r,"commandId","condition");return new SourceCommandGuard(Text(r,"commandId"),r.GetProperty("condition"));
                    });
                    SourceRootIntegerBank? native=null;
                    if(root.TryGetProperty("rootNativeIntegers",out var nativeRow)) {
                        var neutral=doc.Fighter.SourceNeutral;
                        // A single authored -1 sync may own its native integer independently
                        // of the root-neutral mode program. The plan validates the full narrow
                        // domain after all rules are bound; never infer a bank from slot names.
                        if(neutral is null && !Items(root,"spawnRules").Any(r=>Text(r,"phase")=="RootMinusOneTail" && r.TryGetProperty("sync",out _)))
                            throw new ArgumentException("Native source integers require an explicit source root-neutral or -1 sync owner.");
                        Fields(nativeRow,"slots","persistFrom","floatSlots","floatPersistFrom");
                        var moves=doc.Fighter.Moves.OrderBy(m=>m.MoveId,StringComparer.Ordinal)
                            .Select(m=>new {m.MoveId,m.CommandId,m.TotalFrames, program=m.SourceProgram?.ToJson()});
                        // Preserve the old native-neutral corpus digest exactly.
                        object bankIdentity=neutral is not null
                            ? new {doc.Fighter.FighterId,root,neutral=neutral.AutomaticIdentity,moves}
                            : new {doc.Fighter.FighterId,root,tailCommands=doc.Fighter.Commands,doc.Fighter.UseCommandPriority,moves};
                        string corpus=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(bankIdentity)));
                        native=new(Items(nativeRow,"slots").Select(r=>r.GetInt32()),Int(nativeRow,"persistFrom"),corpus,
                            nativeRow.TryGetProperty("floatSlots",out _)?Items(nativeRow,"floatSlots").Select(r=>r.GetInt32()):null,
                            nativeRow.TryGetProperty("floatPersistFrom",out _)?Int(nativeRow,"floatPersistFrom"):null);
                    }
                    SourceNativeRoundEntry? entry=null;
                    if(root.TryGetProperty("nativeRoundEntry",out var e)){
                        Fields(e,"firstAnimation","target","writes","animationSteps","lifeSteps","effectSteps","openingHost","openingNeutral","openingExitTick","openingExitOnAnimEnd","openingSuccessor","openingBranches");
                        if(e.TryGetProperty("openingHost",out var openingMarker) && openingMarker.ValueKind!=JsonValueKind.True)
                            throw new ArgumentException("Native opening host must be explicitly true or absent.");
                        if(e.TryGetProperty("openingExitOnAnimEnd",out var animEndMarker) && animEndMarker.ValueKind!=JsonValueKind.True)
                            throw new ArgumentException("Native animation-end exit must be explicitly true or absent.");

                        entry=new(Int(e,"firstAnimation"),Int(e,"target"),Items(e,"writes").Select(w=>{
                            Fields(w,"first","last","operand","floating","firstTeamRound","identityCondition");
                            return new SourceEntryWrite(Int(w,"first"),Int(w,"last"),Int(w,"operand"),w.GetProperty("floating").GetBoolean(),w.GetProperty("firstTeamRound").GetBoolean()){
                                IdentityCondition=w.TryGetProperty("identityCondition",out var identityGuard)?identityGuard:null};
                        }),e.TryGetProperty("animationSteps",out _)?Items(e,"animationSteps").Select(r=>{
                            Fields(r,"beforeWrite","slot","equals","animation","lifeEquals","aliveEquals");
                            return new SourceEntryAnimation(Int(r,"beforeWrite"),Int(r,"slot"),Int(r,"equals"),Int(r,"animation")) {
                                LifeEquals=r.TryGetProperty("lifeEquals",out _)?Int(r,"lifeEquals"):null,
                                AliveEquals=r.TryGetProperty("aliveEquals",out var alive)?alive.GetBoolean():null};
                        }):null,e.TryGetProperty("lifeSteps",out _)?Items(e,"lifeSteps").Select(r=>{
                            Fields(r,"beforeWrite","beforeAnimation","value");
                            return new SourceEntryLife(Int(r,"beforeWrite"),Int(r,"beforeAnimation"),r.GetProperty("value").GetString()!);
                        }):null,e.TryGetProperty("effectSteps",out _)?Items(e,"effectSteps").Select(r=>{
                            Fields(r,"beforeInstruction","condition","values");
                            return new SourceEntryEffect(Int(r,"beforeInstruction"),r.GetProperty("condition"),
                                r.GetProperty("values").EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value,StringComparer.Ordinal));
                        }):null,e.TryGetProperty("openingHost",out var entryOpeningHost)&&entryOpeningHost.GetBoolean(),
                            e.TryGetProperty("openingNeutral",out var openingNeutral)?openingNeutral:null,
                            e.TryGetProperty("openingExitTick",out _)?Int(e,"openingExitTick"):null,
                            e.TryGetProperty("openingExitOnAnimEnd",out var animEndExit)&&animEndExit.GetBoolean(),
                            e.TryGetProperty("openingSuccessor",out var openingSuccessor)?openingSuccessor:null,
                            e.TryGetProperty("openingBranches",out var openingBranches)?openingBranches:null);
                        entry.Bind(native,doc.Fighter.SourceNeutral);
                    }
                    SourceRootIdentity? identity=null;
                    if(root.TryGetProperty("rootIdentity",out var rootIdentity)){
                        Fields(rootIdentity,"name","authorName");
                        identity=new(doc.Fighter.FighterId,rootIdentity.GetProperty("name").GetString()!,
                            rootIdentity.GetProperty("authorName").GetString()!);
                    }
                    scopes.Add(new(seat,Optional("rootVariableSlots").Select(r=>r.GetString()??throw new ArgumentException("Invalid root slot.")),writes,guards,native,opening,entry,identity,palette,rootOnly,ownMinusThree,ownCreatorPhase,repeatCreator,repeatClock,repeatParent,repeatPredicate,repeatLocal,repeatHeader,repeatAir,repeatSelect,retainedOutro,nonretiringNeutral,singleTransition,inheritedAnimation,explicitRestart));
                }
                if(root.TryGetProperty("winnerSelector",out var selector)) {
                    try {
                        Fields(selector,"finishKinds","inputOpenTick","decisionTick","initialBranch","rows");
                        var kinds=Items(selector,"finishKinds").Select(k=>k.GetString() switch {
                            "Knockout"=>State.RoundEndReason.Knockout,"TimeOver"=>State.RoundEndReason.TimeOver,
                            _=>throw new ArgumentException("Unknown finish kind.")
                        });
                        var rows=Items(selector,"rows").Select(r=>{
                            Fields(r,"branch","button","input","randomModulo","randomEquals","command");
                            var button=Text(r,"button") switch {
                                "A"=>InputBits.LightPunch,"B"=>InputBits.LightKick,
                                "C"=>InputBits.HeavyPunch,"D"=>InputBits.HeavyKick,
                                _=>throw new ArgumentException("Unsupported physical attack button.")
                            };
                            bool edge=Text(r,"input") switch {
                                "Edge"=>true,"Hold"=>false,_=>throw new ArgumentException("Unsupported input kind.")
                            };
                            return new SourceWinnerSelectorRow(Text(r,"branch"),button,edge,
                                r.TryGetProperty("randomModulo",out _)?Int(r,"randomModulo"):null,
                                r.TryGetProperty("randomEquals",out _)?Int(r,"randomEquals"):null,
                                r.TryGetProperty("command",out _)?Text(r,"command"):null);
                        });
                        winnerSelectors.Add(new(seat,kinds,Int(selector,"inputOpenTick"),Int(selector,"decisionTick"),
                            Text(selector,"initialBranch"),rows));
                    } catch(Exception e) when(e is ArgumentException or InvalidOperationException or KeyNotFoundException or FormatException) {
                        throw new ArgumentException("Invalid winner selector: "+e.Message,e);
                    }
                }
                if(root.TryGetProperty("winnerRootBranches",out _)) {
                    var body=Items(root,"winnerRootBranches").Take(18).ToArray();
                    if(body.Length is <1 or >17)throw new ArgumentException("Winner root AIR needs 1..17 explicit branches.");
                    foreach(var r in body){
                        Fields(r,"branch","sourceState","animation","totalFrames","frameStarts","terminalHold","timeWinIntegerWrites");
                        IEnumerable<SourceWinnerIntegerWrite>? writes=null;
                        if(r.TryGetProperty("timeWinIntegerWrites",out _))writes=Items(r,"timeWinIntegerWrites").Select(w=>{
                            Fields(w,"controller","slot","first","last","value");
                            return new SourceWinnerIntegerWrite(Int(w,"controller"),Int(w,"slot"),Int(w,"first"),Int(w,"last"),Int(w,"value"));
                        });
                        bool terminal=r.TryGetProperty("terminalHold",out var value) ? value.ValueKind switch {
                            JsonValueKind.True=>true, JsonValueKind.False=>false,
                            _=>throw new ArgumentException("Winner root AIR terminalHold must be a literal boolean.")
                        } : false;
                        winnerRootBranches.Add(new(seat,Text(r,"branch"),Int(r,"sourceState"),Int(r,"animation"),Int(r,"totalFrames"),
                            Items(r,"frameStarts").Select(f=>f.GetInt32()),terminal,roundExit is not null,writes));
                    }
                }
                if(root.TryGetProperty("winnerWaitFor",out var wait)){
                    Fields(wait,"sourceId");
                    winnerWaits.Add(new(seat,Int(wait,"sourceId")));
                }
                var raw=Items(root,"definitions").ToArray();
                if(raw.Length==0 && !rootOnly)throw new ArgumentException("No source object definitions.");
                var names=new Dictionary<string,string>(StringComparer.Ordinal);
                // SourceId is a source-language query key, not a runtime instance or definition key.
                // SourceObjectDefinition has a 64-character limit; retain even valid full-length source names.
                foreach(var id in raw.Select(d=>Text(d,"id")).OrderBy(id=>id,StringComparer.Ordinal)) {
                    if(!SourceObjectDefinition.ValidId(id))throw new ArgumentException($"Invalid object definition ID: {id}.");
                    string scoped=id.Length<=61?$"p{seat+1}_{id}":$"p{seat+1}h{names.Count}";
                    if(!names.TryAdd(id,scoped))throw new ArgumentException($"Duplicate object definition ID: {id}.");
                }
                string Lookup(JsonElement row,string field)
                {
                    var key=Text(row,field);
                    return names.TryGetValue(key,out var scoped)?scoped:
                        throw new ArgumentException($"Unresolved local {field}: {key}.");
                }

                if(root.TryGetProperty("targetStateDomain",out var transfer)) {
                    Fields(transfer,"localCoord","bindings","emptyReceiverAnimations","receiverHurtboxes","bindingRuntime");
                    bool binding=transfer.TryGetProperty("bindingRuntime",out var bindingElement);
                    if(binding && bindingElement.ValueKind!=JsonValueKind.True)throw new ArgumentException("TargetBind must be explicitly enabled.");
                    var coord=Items(transfer,"localCoord").Select(e=>e.GetInt32()).ToArray();
                    if(coord.Length!=2)throw new ArgumentException("Missing source coordinate dimensions.");
                    var rows=Items(transfer,"bindings").Select(entry=>{
                        Fields(entry,"entry","corpus","states","returns");
                        return new SourceTransferBinding(Int(entry,"entry"),Lookup(entry,"corpus"),
                            Items(entry,"states").Select(n=>n.GetInt32()).ToArray(),Items(entry,"returns").Select(n=>n.GetInt32()).ToArray());
                    }).ToArray();
                    var air=Items(transfer,"receiverHurtboxes").Select(anim=>{
                        Fields(anim,"animation","elements");
                        int id=Int(anim,"animation");
                        var elements=Items(anim,"elements").Select((element,index)=>{
                            if(element.GetArrayLength()>16)throw new ArgumentException("Too many receiver hurtboxes on an AIR element.");
                            return element.EnumerateArray().Select((box,i)=>FighterDataLoader.SourceHurtbox(box,doc.SourceName,$"receiverHurtboxes[{id}].elements[{index}][{i}]")).ToArray();
                        }).ToArray();
                        return new SourceReceiverAir(id,elements);
                    }).ToArray();
                    transferDomains.Add(new(seat,coord[0],coord[1],Items(transfer,"emptyReceiverAnimations").Select(n=>n.GetInt32()).ToArray(),rows,air,binding));
                }
                var local=new List<SourceObjectDefinition>();
                foreach(var row in raw) {
                    if(version==1)Fields(row,"id","sourceId","totalFrames","program","input","combat");
                    else Fields(row,"id","sourceId","totalFrames","program","input","combat","lifetime","headerAxes","states","presentation","runtimePhases","stateCombat");
                    if(retainedOutro && (!row.TryGetProperty("runtimePhases",out var retainedPhases) ||
                        retainedPhases.ValueKind!=JsonValueKind.Array ||
                        !retainedPhases.EnumerateArray().Select(x=>x.GetString()).SequenceEqual(new[]{"Battle","RoundOutro","RetainUntilReset"})))
                        throw new ArgumentException("Retained neutral phases require the exact ordered distinct mask.");
                    string? lifetime=null;
                    if(row.TryGetProperty("lifetime",out var life)) {
                        lifetime=life.GetString();
                        if(lifetime is not ("Persistent" or "WinnerUntilRoundEnd"))
                            throw new ArgumentException("Unsupported source object lifetime.");
                    }
                    bool linkedMember=row.TryGetProperty("states",out var moreStates) && moreStates.GetArrayLength()>0;
                    if(linkedMember && !row.TryGetProperty("headerAxes",out _))throw new ArgumentException("Linked source object ranges require a whole object state machine.");
                    if(repeatSelect && !singleTransition && row.TryGetProperty("states",out _))
                        throw new ArgumentException("Parent selection cannot be specialized across state transfers.");
                    var rawProgram=row.GetProperty("program");
                    // The parent is the immutable direct 1v1 root. Both local operands
                    // are proven preceding Time=0 stores, so specialize the exact value
                    // at seat binding, without introducing a general redirect evaluator.
                    if(repeatSelect && !nonretiringNeutral)rawProgram=SpecializeOwnedParentSelect(rawProgram,seat);
                    var program=linkedMember ? SourceControllerProgram.ParseLinkedObjectMember(rawProgram,Int(row,"totalFrames")) :
                        SourceControllerProgram.ParseObject(rawProgram,Int(row,"totalFrames"));
                    SourceObjectInputProfile? input=null;
                    if(row.TryGetProperty("input",out var binding)) {
                        if(binding.TryGetProperty("nativeCommands",out _)){
                            if(version!=2)throw new ArgumentException("Native helper command input requires sidecar v2.");
                            Fields(binding,"nativeCommands","allowSameNameVariants","faceOpponent","allowSourceExtraButtons");
                            bool extraKeys=binding.TryGetProperty("allowSourceExtraButtons",out var extraFlag) && extraFlag.GetBoolean();
                            var rows=Items(binding,"nativeCommands").Take(65).Select(command=>{
                                string id=Text(command,"id");
                                int buffer=Int(command,"bufferFrames");
                                bool hp=command.GetProperty("bufferHitPause").GetBoolean(),pe=command.GetProperty("bufferPauseEnd").GetBoolean();
                                if(command.TryGetProperty("direction",out _)){
                                    Fields(command,"id","direction","hold","bufferFrames","bufferHitPause","bufferPauseEnd");
                                    var direction=Text(command,"direction") switch {
                                        "U"=>SourceNativeRelativeDirection.Up,"D"=>SourceNativeRelativeDirection.Down,
                                        "B"=>SourceNativeRelativeDirection.Back,"F"=>SourceNativeRelativeDirection.Forward,
                                        _=>throw new ArgumentException("Unknown native dollar-cardinal direction.")
                                    };
                                    return new SourceNativeButtonCommand(id,direction,command.GetProperty("hold").GetBoolean(),buffer,hp,pe);
                                }
                                Fields(command,"id","press","hold","release","any","bufferFrames","bufferHitPause","bufferPauseEnd");
                                InputBits Mask(string key){
                                    int raw=Int(command,key);
                                    if(raw<0 || raw>(extraKeys?127:15))throw new ArgumentException("Unknown normalized native command button mask.");
                                    return ((raw&1)!=0?InputBits.LightPunch:0)|((raw&2)!=0?InputBits.LightKick:0)|
                                        ((raw&4)!=0?InputBits.HeavyPunch:0)|((raw&8)!=0?InputBits.HeavyKick:0)|
                                        ((raw&16)!=0?InputBits.SourceC:0)|((raw&32)!=0?InputBits.SourceZ:0)|((raw&64)!=0?InputBits.Start:0);
                                }
                                var press=Mask("press");var hold=Mask("hold");var release=Mask("release");
                                return new SourceNativeButtonCommand(id,press,hold,release,command.GetProperty("any").GetBoolean(),buffer,hp,pe,0,false,
                                    ((press|hold|release)&SourceNativeButtonCommand.ExtraButtons)!=0);
                            }).ToArray();
                            if(extraKeys && !rows.Any(row=>row.SourceExtraButtons))
                                throw new ArgumentException("Explicit source extra button profile requires an extra-key command.");
                            input=new(new SourceNativeButtonCommands(rows,binding.GetProperty("allowSameNameVariants").GetBoolean()),binding.GetProperty("faceOpponent").GetBoolean());
                        } else {
                            bool multiple=binding.TryGetProperty("channels",out _);
                            if(multiple && version!=2)throw new ArgumentException("Multiple object input slots require sidecar v2.");
                            bool reset=binding.TryGetProperty("resetOnBirth",out var resetField);
                            if(reset && version!=2)throw new ArgumentException("An explicit input birth baseline requires sidecar v2.");
                            if(multiple)Fields(binding,"channels","faceOpponent","sampleDuring","advanceDuring","resetOnBirth");
                            else Fields(binding,"button","slot","faceOpponent","sampleDuring","advanceDuring","resetOnBirth");
                            bool resetOnBirth=reset && resetField.GetBoolean();
                            // Keep clock overrides out of generated sidecars; they belong to creation sites.
                            if(Int(binding,"sampleDuring")!=0 || Int(binding,"advanceDuring")!=0)
                                throw new ArgumentException("Nonzero input clock masks require a separate authored policy.");
                            bool face=binding.GetProperty("faceOpponent").GetBoolean();
                            if(multiple){
                                var channels=Items(binding,"channels").Select(channel=>{
                                    Fields(channel,"button","slot");
                                    return new SourceObjectInputChannel(Button(channel),Text(channel,"slot"));
                                });
                                input=new(channels,face,resetOnBirth);
                            }else input=new(Button(binding),Text(binding,"slot"),face,resetOnBirth:resetOnBirth);
                            static InputBits Button(JsonElement row)=>Text(row,"button") switch {
                                "A"=>InputBits.LightPunch,"B"=>InputBits.LightKick,"C"=>InputBits.HeavyPunch,"D"=>InputBits.HeavyKick,
                                var bad=>throw new ArgumentException($"Unsupported input button: {bad}.")
                            };
                        }
                    }
                    var combat=row.TryGetProperty("combat",out var body) ? ParseCombat(body,doc.SourceName) : null;
                    SourceObjectStateEntry? entry=row.TryGetProperty("headerAxes",out var axes)?new(program,Header(axes)):null;
                    var extra=row.TryGetProperty("states",out _) ? Items(row,"states").Select(x=>{
                        if(explicitRestart){
                            Fields(x,"totalFrames","program","headerAxes","explicitAnimation");
                            if(Int(x,"explicitAnimation")!=program.Animation)
                                throw new ArgumentException("Destination StateDef must explicitly repeat the entry AIR.");
                        } else Fields(x,"totalFrames","program","headerAxes");
                        return new SourceObjectStateEntry(SourceControllerProgram.ParseLinkedObjectMember(x.GetProperty("program"),Int(x,"totalFrames")),Header(x.GetProperty("headerAxes")));
                    }).ToArray() : null;
                    var stateCombat=row.TryGetProperty("stateCombat",out _)?Items(row,"stateCombat").Select(track=>{
                        Fields(track,"state","animation","elements","attacks","sourceHitDefController");
                        int state=Int(track,"state");string at=$"stateCombat[{state}]";
                        var hit=Items(track,"attacks").Select((a,i)=>FighterDataLoader.SourceAttack(a,doc.SourceName,$"{at}.attacks[{i}]")).ToArray();
                        var cells=Items(track,"elements").Select((e,i)=>{
                            if(e.GetArrayLength()>16)throw new ArgumentException("Too many boxes in a state AIR element.");
                            return e.EnumerateArray().Select((box,j)=>FighterDataLoader.SourceHurtbox(box,doc.SourceName,$"{at}.elements[{i}][{j}]")).ToArray();
                        });
                        return new SourceObjectStateCombat(new(0,state,Int(track,"animation"),[],hit,
                            track.TryGetProperty("sourceHitDefController",out var site)?site.GetInt32():null),cells);
                    }).ToArray():null;
                    local.Add(new(Lookup(row,"id"),Int(row,"sourceId"),program,input,combat,lifetime=="Persistent",entry?.Header,extra,
                        row.TryGetProperty("presentation",out var presentation)&&presentation.GetBoolean(),lifetime=="WinnerUntilRoundEnd",row.TryGetProperty("runtimePhases",out var phaseRows)?phaseRows.EnumerateArray().Aggregate((SourceObjectPhases)0,(mask,v)=>mask|(v.GetString() switch {
                            "Battle"=>SourceObjectPhases.Battle,"RoundOutro"=>SourceObjectPhases.RoundOutro,"WinnerOutro"=>SourceObjectPhases.WinnerOutro,"RetainUntilReset"=>SourceObjectPhases.RetainUntilReset,_=>throw new ArgumentException("Unknown object execution phase.") })):null,stateCombat:stateCombat));
                }
                definitions.AddRange(local);
                foreach(var r in Items(root,"spawnRules")) {
                    string phase=Text(r,"phase");
                    string target=Lookup(r,"targetDefinitionId");
                    SourceHelperAllowance? clock=null;
                    if(version==2 && r.TryGetProperty("pauseClock",out var policy)){
                        Fields(policy,"pauseMoveTime","superMoveTime");
                        clock=new(Int(policy,"pauseMoveTime"),Int(policy,"superMoveTime"));
                    }
                    SourceSpawnSpace? space=null;
                    if(version==2 && r.TryGetProperty("space",out var origin)){
                        Fields(origin,"basis","x","y","facing");
                        if(Text(origin,"basis")!="Parent")throw new ArgumentException("Unsupported source birth basis.");
                        space=new(Int(origin,"x"),Int(origin,"y"),origin.TryGetProperty("facing",out var facing)?facing.GetInt32():1);
                    }
                    bool independent=version==2 && r.TryGetProperty("paletteOwnership",out _);
                    if(independent && Text(r,"paletteOwnership")!="independent")
                        throw new ArgumentException("Only explicit independent Helper palette ownership is proved.");
                    SourceBirthPalette? selected = null;
                    SourceBirthClock? birthClock = null;
                    if (version == 2 && r.TryGetProperty("birthPalette", out var palette))
                    {
                        if (!independent || phase != "RootController")
                            throw new ArgumentException("A selected bank requires an independent root controller.");
                        Fields(palette, "slot", "actSha256", "sffSha256");
                        selected = new(Int(palette, "slot"), Text(palette, "actSha256"), Text(palette, "sffSha256"));
                        var gate = r.GetProperty("birthClock");
                        Fields(gate, "state", "animation", "durations", "x", "y", "ignoreHitPause");
                        var durations = gate.GetProperty("durations");
                        if (durations.GetArrayLength() is < 1 or > 1024)
                            throw new ArgumentException("Unbounded birth clock.");
                        birthClock = new(Int(gate, "state"), Int(gate, "animation"),
                            durations.EnumerateArray().Select(d => d.GetInt32()).ToArray(),
                            Int(gate, "x"), Int(gate, "y"), gate.GetProperty("ignoreHitPause").GetBoolean());
                    }
                    void SiteFields(params string[] keys)=>Fields(r,[..keys,..(clock.HasValue?new[]{"pauseClock"}:Array.Empty<string>()),
                        ..(space.HasValue?new[]{"space"}:Array.Empty<string>()),
                        ..(selected is not null ? new[]{"birthPalette","birthClock"} : Array.Empty<string>()),
                        ..(independent?new[]{"paletteOwnership"}:Array.Empty<string>())]);
                    switch(phase) {
                        case "RoundStart":
                            SiteFields("phase","targetDefinitionId");
                            rules.Add(SourceObjectSpawnRule.OnRoundStart(seat,target));
                            break;
                        case "RootMoveEntry":
                            SiteFields("phase","targetDefinitionId","rootMoveId");
                            var move=Text(r,"rootMoveId");
                            if(!doc.Fighter.Moves.Any(m=>m.MoveId==move))throw new ArgumentException($"Unresolved local root move: {move}.");
                            rules.Add(SourceObjectSpawnRule.OnRootMoveEntry(seat,move,target));
                            break;
                        case "RootController" when version==2:
                            SiteFields("phase","targetDefinitionId","rootMoveId","controllerSite");
                            rules.Add(SourceObjectSpawnRule.OnRootController(seat,Text(r,"rootMoveId"),Int(r,"controllerSite"),target));
                            break;
                        case "WinnerOutro" when version==2:
                            SiteFields("phase","targetDefinitionId","winnerTick","winnerDuration","winnerBranch","winnerAnimElem");
                            rules.Add(SourceObjectSpawnRule.OnWinnerOutro(seat,target,Int(r,"winnerTick"),Int(r,"winnerDuration"),
                                r.TryGetProperty("winnerBranch",out _)?Text(r,"winnerBranch"):null,
                                r.TryGetProperty("winnerAnimElem",out _)?Int(r,"winnerAnimElem"):null,roundExit is not null));
                            break;
                        case "GlobalTick" when version==2:
                            SiteFields("phase","targetDefinitionId","condition","ignoreHitPause","order");
                            rules.Add(SourceObjectSpawnRule.OnGlobalTick(seat,target,r.GetProperty("condition"),r.GetProperty("ignoreHitPause").GetBoolean(),r.TryGetProperty("order",out var order)?order.GetInt32():null));
                            break;
                        case "RootMinusOneTail" when version==2:
                            SiteFields("phase","targetDefinitionId","condition","ignoreHitPause","order","earlierCommandIds","sync","sharedIdleCreators");
                            if(r.GetProperty("ignoreHitPause").GetBoolean())
                                throw new ArgumentException("Native -1 creation tail must skip hitpause.");
                            SourceRootMinusOneSync? sync=null;
                            if(r.TryGetProperty("sync",out var syncRow)){
                                Fields(syncRow,"order","helperSlot","rootSlot","ignoreHitPause");
                                sync=new(Int(syncRow,"order"),Text(syncRow,"helperSlot"),Text(syncRow,"rootSlot"),syncRow.GetProperty("ignoreHitPause").GetBoolean());
                            }
                            var shared=r.TryGetProperty("sharedIdleCreators",out _)?
                                Items(r,"sharedIdleCreators").Select(c=>c.GetString() is {} local && names.TryGetValue(local,out var scoped)?scoped:
                                    throw new ArgumentException("Unresolved local shared -1 creator.")).ToArray():null;
                            rules.Add(SourceObjectSpawnRule.OnRootMinusOneTail(seat,target,r.GetProperty("condition"),Int(r,"order"),
                                Items(r,"earlierCommandIds").Select(c=>c.GetString()??throw new ArgumentException("Invalid earlier command.")),sync,shared));
                            break;
                        case "ParentTick":
                            SiteFields("phase","targetDefinitionId","parentDefinitionId","completedParentTicks");
                            rules.Add(SourceObjectSpawnRule.OnParentTick(Lookup(r,"parentDefinitionId"),Int(r,"completedParentTicks"),target));
                            break;
                        default: throw new ArgumentException($"Unsupported spawn phase: {phase}.");
                    }
                    if(space.HasValue)rules[^1]=rules[^1].WithSpace(space.Value);
                    if(clock.HasValue)rules[^1]=rules[^1].WithPauseClock(clock.Value);
                    if(independent)rules[^1]=rules[^1].WithIndependentPalette(selected, birthClock);
                }
                foreach(var r in Items(root,"commandRoutes")) {
                    Fields(r,"sourceId","slot","commandId");
                    var sourceId=Int(r,"sourceId"); var slot=Text(r,"slot");var command=Text(r,"commandId");
                    // Validate before merging the two seats: a foreign-only provider cannot satisfy a declaration.
                    if(local.Count(d=>d.SourceId==sourceId && d.Input?.Slot==slot)!=1)
                        throw new ArgumentException($"Missing or ambiguous local input provider: {sourceId} {slot}.");
                    if(doc.Fighter.FindCommandById(command) is null)throw new ArgumentException($"Unresolved local command: {command}.");
                    routes.Add(new(seat,sourceId,slot,command));
                }
            } catch(Exception e) when(e is FighterDataException or ArgumentException or JsonException or InvalidOperationException or
                                          KeyNotFoundException or FormatException or OverflowException) {
                throw new ArgumentException($"Object plan P{seat+1} [{doc.SourceName}]: {e.Message}",e);
            }
        }
    }

    private static SourceObjectHeader Header(JsonElement h)
    {
        Fields(h,"type","moveType","physics");
        return new(h.GetProperty("type").GetString(),h.GetProperty("moveType").GetString(),h.GetProperty("physics").GetString());
    }

    private static SourceObjectCombatProfile ParseCombat(JsonElement body,string source)
    {
        Fields(body,"maxHealth","spawnX","spawnY","velocityX","velocityY","gravity","phases");
        var phases=new List<SourceObjectCombatPhase>();
        foreach(var phase in Items(body,"phases")) {
            Fields(phase,"firstTick","sourceState","animation","hurtboxes","attacks","sourceHitDefController","sourceNotHitBy");
            SourceNotHitBy? filter=null;
            if(phase.TryGetProperty("sourceNotHitBy",out var f)){
                Fields(f,"start","duration","postures","classes");
                filter=new(Int(f,"start"),Int(f,"duration"),Text(f,"postures"),Items(f,"classes").Select(c=>c.GetString()!));
            }
            string path=$"combat.phases[{phases.Count}]";
            phases.Add(new(Int(phase,"firstTick"),Int(phase,"sourceState"),Int(phase,"animation"),
                Items(phase,"hurtboxes").Select((h,i)=>FighterDataLoader.SourceHurtbox(h,source,$"{path}.hurtboxes[{i}]")).ToArray(),
                Items(phase,"attacks").Select((h,i)=>FighterDataLoader.SourceAttack(h,source,$"{path}.attacks[{i}]")).ToArray(),
                phase.TryGetProperty("sourceHitDefController",out var site)?site.GetInt32():null,filter));
        }
        NewKOF.BattleCore.Numerics.FixedPoint Rate(string key) =>
            FighterDataLoader.SourceFraction(body.GetProperty(key),source,"combat."+key);
        return new(Int(body,"maxHealth"),phases,Rate("spawnX"),Rate("spawnY"),Rate("velocityX"),Rate("velocityY"),Rate("gravity"));
    }


    private static JsonElement SpecializeOwnedParentSelect(JsonElement program,int seat)
    {
        var rows=Items(program,"controllers").ToArray();
        var slots=program.GetProperty("initialVariables");
        var bySlot=new Dictionary<string,List<(int Index,JsonElement Row,JsonElement Value)>>(StringComparer.Ordinal);
        bool CanonicalSlot(string? slot)=>slot is not null &&
            Enumerable.Range(0,60).Any(i=>slot==SourceRootIntegerBank.Key(i)) &&
            slots.TryGetProperty(slot,out var zero) && zero.ValueKind==JsonValueKind.Number && zero.TryGetInt32(out int n) && n==0;
        string Kind(JsonElement n)=>n.GetProperty("kind").GetString()!;
        string Value(JsonElement n)=>n.GetProperty("value").GetString()!;
        bool Leaf(JsonElement n,string kind){
            Fields(n,"kind","value","args");
            return Kind(n)==kind && n.GetProperty("args").GetArrayLength()==0;
        }
        bool Literal(JsonElement n,out int value){
            value=0;
            return Leaf(n,"number") && int.TryParse(Value(n),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out value) &&
                Value(n)==value.ToString(CultureInfo.InvariantCulture);
        }
        bool Clock(JsonElement n,out int tick){
            tick=-1;
            Fields(n,"kind","value","args");
            var args=n.GetProperty("args");
            return Kind(n)=="binary" && Value(n)=="=" && args.GetArrayLength()==2 &&
                Leaf(args[0],"symbol") && Value(args[0])=="time" && Literal(args[1],out tick) && tick is >=0 and <=3600;
        }
        bool Policy(JsonElement r)=>Int(r,"persistent") is 0 or 1 && !r.GetProperty("ignoreHitPause").GetBoolean();
        for(int i=0;i<rows.Length;i++){
            var row=rows[i];
            if(Text(row,"kind")!="varset")continue;
            var value=row.GetProperty("values").EnumerateObject().ToArray();
            if(value.Length!=1 || !CanonicalSlot(value[0].Name))
                throw new ArgumentException("Parent selection needs canonical own integer stores.");
            if(!bySlot.TryGetValue(value[0].Name,out var writers))bySlot.Add(value[0].Name,writers=new());
            writers.Add((i,row,value[0].Value));
        }
        var rewritten=JsonNode.Parse(program.GetRawText())!.AsObject();
        bool selected=false;
        foreach(var (slot,rowsForSlot) in bySlot){
            foreach(var (index,row,value) in rowsForSlot){
                if(Kind(value)!="ownedparentselect")continue;
                selected=true;Fields(value,"kind","value","args");
                var args=value.GetProperty("args");
                if(Value(value)!="" || args.GetArrayLength()!=3 || !Literal(args[0],out int side) || side is not (1 or 2) ||
                   rowsForSlot.Count!=1 || !Policy(row) || !Clock(row.GetProperty("condition"),out _))
                    throw new ArgumentException("Parent selection requires one exact clocked store and a valid team side.");
                int Operand(JsonElement branch){
                    if(!Leaf(branch,"symbol") || !CanonicalSlot(Value(branch)) || Value(branch)==slot ||
                       !bySlot.TryGetValue(Value(branch),out var writers) || writers.Count!=1)
                        throw new ArgumentException("Parent selection operand requires one distinct local writer.");
                    var (prior,writer,operand)=writers[0];
                    if(prior>=index || !Policy(writer) || !Clock(writer.GetProperty("condition"),out int at) || at!=0 ||
                       !Literal(operand,out int result))
                        throw new ArgumentException("Parent selection operand must be a prior exact Time=0 literal writer.");
                    return result;
                }
                int yes=Operand(args[1]),no=Operand(args[2]);
                if(Value(args[1])==Value(args[2]))
                    throw new ArgumentException("Parent selection operands must be distinct.");
                rewritten["controllers"]![index]!["values"]![slot]=new JsonObject{
                    ["kind"]="number",["value"]=(seat+1==side?yes:no).ToString(CultureInfo.InvariantCulture),
                    ["args"]=new JsonArray()};
            }
        }
        if(!selected)throw new ArgumentException("Parent selection scope needs an actual selector.");
        return JsonSerializer.SerializeToElement(rewritten);
    }

    private static string Text(JsonElement row,string key) =>
        row.GetProperty(key).GetString() is { Length: >0 } text&&!string.IsNullOrWhiteSpace(text)
        ? text : throw new ArgumentException($"Missing or empty {key}.");
    private static int Int(JsonElement row,string key) => row.GetProperty(key).GetInt32();
    private static JsonElement.ArrayEnumerator Items(JsonElement row,string key)
    {
        var a=row.GetProperty(key);
        if(a.GetArrayLength()>128)throw new ArgumentException($"Too many {key}.");
        return a.EnumerateArray();
    }
    private static void Fields(JsonElement obj,params string[] allowed)
    {
        foreach(var p in obj.EnumerateObject())
            if(!allowed.Contains(p.Name,StringComparer.Ordinal))throw new ArgumentException($"Unsupported field: {p.Name}.");
    }
    private static void RejectDuplicateKeys(JsonElement node)
    {
        if(node.ValueKind==JsonValueKind.Object) {
            var names=new HashSet<string>(StringComparer.Ordinal);
            foreach(var p in node.EnumerateObject()) {
                if(!names.Add(p.Name))throw new ArgumentException($"Duplicate property: {p.Name}.");
                RejectDuplicateKeys(p.Value);
            }
        } else if(node.ValueKind==JsonValueKind.Array)
            foreach(var value in node.EnumerateArray())RejectDuplicateKeys(value);
    }
}
