using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Combat;
static void Check(bool ok,string m){if(!ok)throw new Exception(m);}
static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
if(args[0]=="--native")
{
    var bb=File.ReadAllBytes(args[1]);var cb=SourceCommandBank.Parse(bb,Hash(bb));
    var sb=File.ReadAllBytes(args[2]);var selector=SourceOrderedSelection.Parse(sb,Hash(sb),cb);
    var frames=JsonSerializer.Deserialize<NativeFrame[]>(File.ReadAllBytes(args[3]),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!;
    var clock=cb.Begin();int checkedFrames=0,selected=0,refused=0,restored=0,mismatches=0;
    var reasons=new Dictionary<string,int>();
    bool began=false;
    foreach(var frame in frames)
    {
        // Focus on first physical action, before post-contact clock scheduling.
        if(frame.Tick>700)break;
        clock=cb.Step(clock,new((SourceCommandKeys)frame.Held,frame.Facing));
        if(frame.Tick<600)continue;
        foreach(var ctx in frame.Contexts)
        {
            if(ctx.Integers["hitpausetime"]>0)continue;
            if(!cb.ActiveNames(clock).ToHashSet(StringComparer.Ordinal).SetEquals(ctx.Active))
            {mismatches++;Console.WriteLine($"CMD mismatch {frame.Tick}: {string.Join(',',cb.ActiveNames(clock))} vs {string.Join(',',ctx.Active)}");continue;}
            var live=new SourceRouteFacts(ctx.Integers,ctx.Floats,ctx.Strings,false,true,true,false);
            var choice=selector.Select(cb,clock,live);
            checkedFrames++;
            if(choice.Status==SourceRouteStatus.Refused)
            {
                refused++;string key=choice.SourceLine+":"+choice.Reason;
                reasons[key]=reasons.GetValueOrDefault(key)+1;
                if(frame.Held!=0)Console.WriteLine($"refusal at input {frame.Tick}: {key}");
                continue;
            }
            Check(ctx.None==(choice.Status==SourceRouteStatus.None),$"native -1 termination mismatch {frame.Tick}: {choice}");
            if(choice.Status==SourceRouteStatus.None&&ctx.PostVars is {Length:60})
                for(int i=0;i<60;i++)Check(ctx.PostVars[i]==choice.VariableWrites.GetValueOrDefault(i,ctx.Integers[$"var({i})"]),$"native -1 root write mismatch {frame.Tick} var({i})");
            if(choice.Status==SourceRouteStatus.Selected)
            {
                Check(frame.Contexts.Length==1 && frame.Post==choice.State,$"native first state mismatch {frame.Tick}: expected {frame.Post}, got {choice.State}");
                selected++;began=true;
                Console.WriteLine($"selected {frame.Tick} state {choice.State} line {choice.SourceLine}, source body time traced by native");
            }
            if(checkedFrames%7==0)
            {
                var copy=JsonSerializer.Deserialize<SourceCommandBankCursor>(JsonSerializer.Serialize(clock))!;
                var again=selector.Select(cb,copy,live);
                Check(choice.Status==again.Status&&choice.State==again.State&&choice.SourceLine==again.SourceLine&&choice.VariableWrites.SequenceEqual(again.VariableWrites),"restored selector divergence");
                restored++;
            }
        }
        if(began)break;
    }
    Console.WriteLine($"contexts {checkedFrames}, selected {selected}, refused {refused}, restores {restored}, CMD mismatches {mismatches}");
    foreach(var pair in reasons)Console.WriteLine($"gap {pair.Key} x{pair.Value}");
    Check(mismatches==0,"native CMD alias mismatch");
    if(args.Length>4&&args[4]=="strict")Check(selected==1,"native physical case did not produce a matched selected route");
    return;
}
var bankBytes=File.ReadAllBytes(args[0]);
var bank=SourceCommandBank.Parse(bankBytes,Hash(bankBytes));
var cursor=bank.Step(bank.Begin(),new(SourceCommandKeys.A,1));
Check(bank.Active(cursor,"a"),"physical a activation");
var facts=new SourceRouteFacts(new Dictionary<string,int>{{"ctrl",1},{"var(59)",0},{"stateno",0},{"roundstate",2}},
    new Dictionary<string,float>{{"p2bodydist x",10}},new Dictionary<string,string>{{"statetype","S"}},false,true,true,false);
var bytes=File.ReadAllBytes(args[1]);
var plan=SourceOrderedSelection.Parse(bytes,Hash(bytes),bank);
var broken=System.Text.Json.Nodes.JsonNode.Parse(bytes)!;
broken["source"]=new string('f',64);
var brokenWire=System.Text.Encoding.UTF8.GetBytes(broken.ToJsonString());
try {SourceOrderedSelection.Parse(brokenWire,Hash(brokenWire),bank);throw new Exception("wrong source pin accepted");}
catch(ArgumentException){}

var result=plan.Select(bank,cursor,facts);
Check(result.Status==SourceRouteStatus.Selected && result.State==205,"ordered near action, false triggerall avoids unsupported body");
var far=facts with{Floats=new Dictionary<string,float>{{"p2bodydist x",30}}};
Check(plan.Select(bank,cursor,far).State==200,"far action");
var unknown=facts with{Integers=new Dictionary<string,int>{{"ctrl",1},{"stateno",0},{"roundstate",2}}};
Check(plan.Select(bank,cursor,unknown).Status==SourceRouteStatus.Refused,"missing var must refuse");
Check(plan.Select(bank,cursor,facts with{OwnState=false}).Status==SourceRouteStatus.Suppressed,"foreign state ownership");
Check(plan.Select(bank,cursor,facts with{GlobalPaused=true}).Status==SourceRouteStatus.Suppressed,"global pause not hitpause");
var noInput=plan.Select(bank,bank.Begin(),facts);
Check(noInput.Status==SourceRouteStatus.None,"no command no route");
var eager=File.ReadAllBytes(args[2]);
Check(SourceOrderedSelection.Parse(eager,Hash(eager),bank).Select(bank,cursor,facts).Status==SourceRouteStatus.Refused,
    "legacy boolean expression eager, no guessed random");
var redirected=File.ReadAllBytes(args[3]);
var redirectPlan=SourceOrderedSelection.Parse(redirected,Hash(redirected),bank);
var redirectFacts=facts with{Integers=new Dictionary<string,int>(facts.Integers){{"facing",1},{"enemynear(0),facing",-1}}};
var chosen=redirectPlan.Select(bank,cursor,redirectFacts);
Check(chosen.Status==SourceRouteStatus.Selected&&chosen.State==205&&chosen.VariableWrites[58]==3,"live redirect and ordered var write");
Check(redirectPlan.Select(bank,cursor,facts).Status==SourceRouteStatus.Refused,"unresolved redirect is not guessed");
Console.WriteLine("physical route priority, near/far, triggerall short circuit, missing live facts, eager boolean refusal: PASS");

sealed record NativeContext(Dictionary<string,int> Integers,Dictionary<string,float> Floats,Dictionary<string,string> Strings,string[] Active,bool None,int[]? PostVars);
sealed record NativeFrame(int Tick,int Held,int Facing,NativeContext[] Contexts,int Post,bool Own,int Round);
