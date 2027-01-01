using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
static SourceUnifiedRootProgram Read(string dir,int mode)
{
    byte[] F(string n)=>File.ReadAllBytes(Path.Combine(dir,n));var act=F("source-action-bank.json");var m=F("source-unified-root.json");
    if(mode!=0){
        var doc=JsonNode.Parse(act)!;var man=JsonNode.Parse(m)!;
        int anim=mode==1?8110:1601;
        foreach(var f in doc["animations"]!.AsArray().Single(a=>(int)a!["id"]! ==anim)!["elements"]!.AsArray())
            f![mode==1?"projectileReflectable":"projectileReflect"]=true;
        act=JsonSerializer.SerializeToUtf8Bytes(doc);man["products"]!["source-action-bank.json"]=Hash(act);m=JsonSerializer.SerializeToUtf8Bytes(man);
    }
    return SourceUnifiedRootProgram.Parse(m,Hash(m),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),act);
}
var rugal=Read(Path.Combine(args[0],"2"),1);
var kyo=Read(Path.Combine(args[0],"1"),2);
var nativeKyo=Read(Path.Combine(args[0],"1"),0);
var nativeRugal=Read(Path.Combine(args[0],"2"),0);
K[] left=[K.Down,K.Down|K.Right,K.Right,K.X],right=[K.Down,K.Down|K.Left,K.Left,K.X];
K At(K[] seq,int i)=>i>=0&&i<seq.Length?seq[i]:K.None;
int ticks=0;
void Run(bool swap,bool guard,bool both,bool receiverAuth)
{
    var wave=both?rugal:nativeRugal;var counter=receiverAuth?kyo:nativeKyo;bool reflects=both&&receiverAuth;
    var p=new SourceImportedRoundProgram(swap?counter:wave,swap?wave:counter,new(-160,160));var c=p.Begin(-110,110,1);
    int birth=swap?1:0,owner=1-birth,seen=-1;
    SourceImportedProjectile? previous=null;
    int hit=-1;
    for(int i=0;i<180;i++){
        K movementLeft=swap?At(left,i-14):At(left,i);
        K movementRight=swap?At(right,i):At(right,i-14);
        if(guard&&i>=38){if(birth==0)movementLeft=K.Left;else movementRight=K.Right;}
        var input=new SourceImportedRoundInput(c.Left.Action.Frame,movementLeft,movementRight);
        var a=p.StepAirCombat(c,input);
        var replay=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(c)),input);
        Need(a.Status==replay.Status&&SourceImportedRoundCheckpoint.Capture(a.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(replay.After)),"rollback mismatch");
        Need(a.Status==SourceImportedRoundStatus.Advanced,$"{i} {a.Status}: {a.Reason}");c=a.After;ticks++;
        var proj=c.Projectiles?.Instances.SingleOrDefault(q=>q.Phase==SourceImportedProjectilePhase.Active);
        if(proj!=null&&proj.Seat==owner&&seen<0){
            Need(reflects&&previous!=null&&proj.Instance==previous.Instance&&proj.Birth==previous.Birth&&proj.Animation==previous.Animation&&proj.Facing==-previous.Facing&&proj.Vx==previous.Vx,"reflection lost origin or movement");
            Need(proj.Owner==counter.Actions.Identity&&proj.DefinitionSeat==birth&&proj.DefinitionOwner==wave.Actions.Identity&&c.Projectiles?.RootCancels==null&&c.Continuity?.Paid.Count==0,"reflection was cancellation or damage");
            var state=c.Projectiles!;
            var proof=state.Reflections!.Single();
            Need(proof.Frame==input.Frame&&state.Ids(birth).Count==0&&state.Ids(owner).SequenceEqual(new[]{proj.Id}),"reflection inventory or proof mismatch");
            void Refuse(SourceImportedRoundCursor forged,bool structural)
            {
                bool rejected=false;
                try {
                    var restored=SourceImportedRoundCheckpoint.Restore(SourceImportedRoundCheckpoint.Capture(forged));
                    var bad=p.StepAirCombat(restored,new SourceImportedRoundInput(restored.Left.Action.Frame,K.None,K.None));
                    rejected=bad.Status!=SourceImportedRoundStatus.Advanced;
                }catch(ArgumentException){rejected=true;}catch(InvalidOperationException){rejected=true;}
                Need(rejected,structural?"forged reflection owner accepted":"forged reflection geometry accepted");
            }
            Refuse(c with{Projectiles=state with{Reflections=null}},true);
            Refuse(c with{Projectiles=state with{Instances=state.Instances.Select(x=>x.Instance==proj.Instance?x with{OriginalOwner=counter.Actions.Identity}:x).ToArray()}},true);
            Refuse(c with{Projectiles=state with{Reflections=[proof with{WaveX=100000}]}},false);
            seen=i;
            Console.WriteLine($"REFLECT swap={swap} guard={guard} tick={i} x={proj.X:R} facing={proj.Facing}");
        }
        if(proj!=null)previous=proj;
        if(c.Continuity?.Paid.Count==1&&hit<0){
            var r=c.Continuity.Paid[0].Receipt;Need(reflects&&r.AttackerSeat==owner&&r.ReceiverSeat==birth&&r.AttackerOwner==counter.Actions.Identity&&r.ProjectileInstance!=null&&r.Guarded==guard&&r.Damage==(guard?6:56)&&r.ProjectileDefinitionSeat==birth,"wrong reflected payoff");
            Need(r.AttackerPowerAfter-r.AttackerPowerBefore==100&&r.ReceiverPowerAfter-r.ReceiverPowerBefore==15,"wrong power reward");hit=i;
            Console.WriteLine($"PAID swap={swap} guard={guard} tick={i} damage={r.Damage} liferemaining={r.ReceiverLifeAfter} power={r.AttackerPowerAfter-r.AttackerPowerBefore}");
        }
        if(i>80&&c.Projectiles?.Instances.Count==0&&c.Left.Action.State==0&&c.Right.Action.State==0)break;
    }
    Need(reflects?seen>=0&&hit>=0&&c.Continuity?.Paid.Count==1&&c.Projectiles?.History(owner).Kind==(guard?SourceProjectileContactKind.Guarded:SourceProjectileContactKind.Hit):seen<0&&c.Projectiles?.RootCancels?.Count==1&&c.Continuity?.Paid.Count==0,"reflection authorization or lifecycle mismatch");
}
foreach(bool swap in new[]{false,true}){Run(swap,false,true,true);Run(swap,true,true,true);Run(swap,false,true,false);Run(swap,false,false,true);}
Console.WriteLine($"PASS ticks={ticks}");
