using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
if(args.Length is <3 or >4)throw new ArgumentException("ModeCheck DETECTOR COMMAND COMBINED [NATIVE_DIR]");
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static void Check(bool value,string why){if(!value)throw new InvalidDataException(why);}
var det=File.ReadAllBytes(args[0]);var cmd=File.ReadAllBytes(args[1]);var combined=File.ReadAllBytes(args[2]);
var detector=SourceOrderedDetectorProgram.Parse(det,Hash(det),cmd);
var opening=SourceOrderedOpeningBodyProgram.Parse(combined,Hash(combined),detector);
int modeRuns=0,visits=0,replays=0,births=0,denials=0,mark=0,refused=0;
void Reject(Action fn){try{fn();}catch(ArgumentException){refused++;return;}catch(InvalidOperationException){refused++;return;}throw new InvalidOperationException("unsupported mode accepted");}
foreach(int seat in new[]{0,1})foreach(int selected in new[]{7500,7510}){
    SourceOrderedOpeningBodySession Fresh()=>new(opening,new SourceOrderedActorQueue(detector,56,new Dictionary<int,int>{{0,10},{1,11}},new[]{seat}));
    var session=Fresh();
    // Actual menu Start lets the existing root creator enter the selected mode.
    // Root bank values are explicit independent test boundaries, not traces.
    int rx=seat==0?-40:40,face=seat==0?1:-1,modeIndex=0;
    int modeActor=0;
    for(int t=0;t<20;t++){
        int phase=t==0?0:1;
        var old=JsonSerializer.Serialize(session.Capture());
        var alt=Fresh();alt.Restore(JsonSerializer.Deserialize<SourceOpeningSessionSnapshot>(old)!);
        string Execute(SourceOrderedOpeningBodySession s,bool count){
            var observations=new List<object>();
            s.Execute((host,a)=>{
                if(a.Seat!=seat)return;
                if(a.Slot==0){
                    var bank=host.RootBank(seat);
                    // Caller-supplied mode selection override after real menu retirement.
                    if(t==8)bank.Vars[9]=selected==7510?1:0;
                    if(t>=8){bank.Vars[37]=t==8||t==16?1:0;bank.Vars[40]=t>=18?1:0;
                        bank.Floats[9]=t switch{8=>0,9=>999,10=>1000,11=>500,12=>750,13=>999,14=>1000,15=>0,16=>125,17=>250,_=>500};}
                    var born=host.CreateFromRoot(a.Id,new(seat,phase,1,0,true,false,rx,0,face,bank.Vars,bank.Floats,-160));
                    if(count&&born.Any(b=>b.Source==selected))modeActor=born.Single(b=>b.Source==selected).Id;
                    host.Queue.Negative(a.Id);bank=host.RootBank(seat);host.CompleteRoot(a.Id,bank);
                }else if(a.Source==30000){host.Queue.Negative(a.Id);host.Queue.DetectorBody(a.Id,phase,t==4?new[]{"a","AI"}:Array.Empty<string>());}
                else if(opening.OwnsBody(a.Source)){
                    if(a.Key0)host.Queue.Negative(a.Id);
                    bool mode=SourceOrderedOpeningBodyProgram.IsMode(a.Source);
                    int power=t switch{8=>0,9=>999,10=>1000,11=>1999,12=>2000,13=>2999,14=>3000,_=>450};
                    int[] deny=mode&&t==9?[a.Source==7500?(seat==0?6:7):(seat==0?7:8)]:[];
                    var b=host.RunBody(a.Id,new(phase,1,190,"S","I",true,true,1000,1000,rx,190,1,"I",1500,-rx,
                        t==7&&opening.NamedCommands(a.Source).Contains("start")?new[]{"start"}:Array.Empty<string>(),power,deny));
                    if(!mode)return;
                    Check(a.Source==selected,"selected source mode");
                    observations.Add(b);
                    var request=b.ModeRequests!;var effects=b.After.Effects.ToDictionary(e=>e.Id);
                    int meter=selected==7500?7501:7512;
                    foreach(var r in request.Where(r=>r.Kind=="explod"&&r.Id==meter))Check(r.ScaleX==0&&r.ScaleY==1,"birth scale not later modification");
                    if(t==8||t==16||t>=18&&selected==7510)Check(effects.Count==0,"hide/special effect removal");
                    else if(t==9)Check(!effects.ContainsKey(meter),"denied allocation");
                    else{
                        Check(effects.TryGetValue(meter,out var e),"meter missing");
                        if(selected==7500)Check(e!.ScaleX==(power%1000)/1000f,"ADV thousand threshold");
                        else if(t==10)Check(e!.ScaleX==0,"fresh EX full meter must not clamp");
                        else if(t==14)Check(e!.ScaleX==.999f,"EX full retains prior scale");
                    }
                    if(count){modeRuns++;modeIndex++;visits+=b.Visits;births+=request.Count(r=>r.Kind=="explod"&&r.Applied);denials+=request.Count(r=>r.Kind=="explod"&&!r.Applied);if(b.DestroyRequested)mark++;}
                    // Native root selection disallows repeated EX while special flag is set.
                }
            });
            return JsonSerializer.Serialize(observations);
        }
        var a=Execute(session,true);var b=Execute(alt,false);Check(a==b&&JsonSerializer.Serialize(session.Capture())==JsonSerializer.Serialize(alt.Capture()),"mode restore replay drift");
        replays++;
    }
    Check(modeActor!=0&&modeIndex>0,"real mode birth");
    var good=session.Capture();string checkpoint=JsonSerializer.Serialize(good);
    var mb=good.Bodies.Single(b=>b.Id==modeActor);
    if(!mb.Retired){
        var bad=good with {Bodies=good.Bodies.Select(b=>b.Id==modeActor?b with {Effects=[new SourceOpeningEffect(7501,7501,0,1,1)]}:b).ToArray()};
        Reject(()=>session.Restore(bad));Check(JsonSerializer.Serialize(session.Capture())==checkpoint,"bad HUD snapshot changed state");
    }else{
        var bad=good with {Bodies=good.Bodies.Select(b=>b.Id==modeActor?b with {Time=2}:b).ToArray()};
        Reject(()=>session.Restore(bad));Check(JsonSerializer.Serialize(session.Capture())==checkpoint,"bad retired mode changed state");
    }
}
Console.WriteLine(JsonSerializer.Serialize(new{modeRuns,visits,replays,births,denials,mark,refused}));
if(args.Length==4){NativeModeCheck.Run(detector,opening,args[3]);NativeModeCheck.Run(detector,opening,args[3],idleTail:true);}
