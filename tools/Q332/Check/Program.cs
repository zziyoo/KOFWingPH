using System.Security.Cryptography;
using NewKOF.BattleCore.Combat;
using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using K=NewKOF.BattleCore.Input.SourceCommandKeys;
static SourceUnifiedRootProgram Read(string dir)
{
    byte[] F(string name)=>File.ReadAllBytes(Path.Combine(dir,name));
    var m=F("source-unified-root.json");
    return SourceUnifiedRootProgram.Parse(m,Convert.ToHexString(SHA256.HashData(m)).ToLowerInvariant(),F("source-command-bank.json"),F("source-ordered-selection.json"),F("source-ordered-negative.json"),F("source-action-bank.json"));
}
var banks=Enumerable.Range(0,5).Select(i=>Read(Path.Combine(args[0],i.ToString()))).ToArray();
var cases=new (string id,int who,int victim,int spacing,K[] motion,int minHits,int selected)[]
{
 ("kriz-210",0,1,25,[K.Y],2,210),
 ("kriz-240",0,1,25,[K.B],2,240),
 ("kriz-231",0,1,25,[K.A],2,231),
 ("kyo-310",1,0,25,[K.Right|K.A],2,310),
 ("rugal-215",2,0,25,[K.Y],2,215),
 ("rugal-235",2,0,25,[K.B],2,235),
 ("terry-215",4,0,25,[K.Y],2,215),
 ("terry-300",4,0,25,[K.Right|K.X],2,300),
 ("terry-1500",4,0,31,[K.Left,K.Down|K.Left,K.Down,K.Down|K.Right,K.Right,K.A],1,1500),
 ("terry-1600",4,0,25,[K.Left,K.Down|K.Left,K.Down,K.Down|K.Right,K.Right,K.A],1,1600),
 ("terry-1300",4,0,31,[K.Down,K.Down|K.Left,K.Left,K.A],3,1300),
 ("terry-1100",4,0,31,[K.Down,K.Down|K.Left,K.Left,K.X],1,1100),
 ("kyo-1600",1,0,31,[K.Down,K.Down|K.Right,K.Right,K.X],1,1600),
 ("kyo-1100",1,0,31,[K.Right,K.Down,K.Down|K.Right,K.X],1,1100),
 ("kyo-1150",1,0,31,[K.Right,K.Down,K.Down|K.Right,K.Y],2,1150),
 ("kyo-1200",1,0,31,[K.Down,K.Down|K.Right,K.Right,K.A],2,1200),
 ("kyo-1800",1,0,31,[K.Down,K.Left,K.A],1,1800),
 ("kriz-1010",0,1,31,[K.Down,K.Down|K.Right,K.Right,K.A],2,1010)
};
int attackFrame=args.Contains("--attack-frame")?int.Parse(args[Array.IndexOf(args,"--attack-frame")+1]):33;
var rearTape=Enumerable.Range(0,attackFrame+1).Select(i=>i<6?K.Up|K.Right:i==attackFrame?K.B:K.None).ToArray();
cases=[..cases,("rugal-rear",2,0,53,rearTape,1,635)];
bool strict=args.Contains("--strict"),guard=args.Contains("--guard"),mirror=args.Contains("--mirror");int failures=0;
int spacingOverride=args.Contains("--spacing")?int.Parse(args[Array.IndexOf(args,"--spacing")+1]):0;
var verified=new HashSet<string>{"kriz-231","kyo-310","rugal-215","rugal-235","terry-215","terry-300","terry-1500","terry-1300","terry-1100","kyo-1200","kyo-1800"};
foreach(var test in cases.Where(x=>args.Length<2||args[1]=="all"?verified.Contains(x.id):args[1]=="explore"||x.id==args[1]))
{
 var p=new SourceImportedRoundProgram(mirror?banks[test.victim]:banks[test.who],mirror?banks[test.who]:banks[test.victim],new(-160,160));var n=spacingOverride!=0?spacingOverride:test.spacing;
 SourceImportedRoundCursor c;
 try{c=p.Begin(-n,n,1);}catch(Exception e){Console.WriteLine($"{test.id}: START {e.Message}");failures++;continue;}
 K Flip(K k)=>!mirror?k:(k&~(K.Left|K.Right))|((k&K.Left)!=0?K.Right:0)|((k&K.Right)!=0?K.Left:0);
 var seen=new HashSet<int>();int paid=0,ticks=0;bool accepted=true,rearSeen=false;
 int attackSeat=mirror?1:0;SourceActionCursor A(SourceImportedRoundCursor s)=>mirror?s.Right.Action:s.Left.Action;
 SourceActionCursor D(SourceImportedRoundCursor s)=>mirror?s.Left.Action:s.Right.Action;
 for(int i=0;i<180;i++)
 {
  var a=i<test.motion.Length?Flip(test.motion[i]):K.None;var d=guard&&i>=test.motion.Length&&paid<test.minHits?Flip(K.Right):K.None;
  var inp=new SourceImportedRoundInput(c.Left.Action.Frame,mirror?d:a,mirror?a:d);
  var r=p.StepAirCombat(c,inp);
  if(strict){
    var w=SourceImportedRoundCheckpoint.Capture(c);
    var re=p.StepAirCombat(SourceImportedRoundCheckpoint.Restore(w),inp);
    if(re.Status!=r.Status||!SourceImportedRoundCheckpoint.Capture(re.After).SequenceEqual(SourceImportedRoundCheckpoint.Capture(r.After)))throw new Exception("rollback mismatch");
  }
  if(r.Status!=SourceImportedRoundStatus.Advanced)
  {Console.WriteLine($"{test.id} STOP tick={i} a={A(c).State}:{A(c).Time}:{A(c).X:R},{A(c).Y:R} d={D(c).State}:{D(c).Time}:{D(c).X:R},{D(c).Y:R} facings={A(c).Facing}/{D(c).Facing} paid={paid} {r.Status} {r.Reason} receipt={r.Decisions?.FirstOrDefault()?.Receipt?.Damage} attr={A(c).ActiveHit?.Values.GetValueOrDefault("attr").Text}");accepted=false;break;}
  if(r.Decisions?.Any(e=>e.Receipt!=null)==true&&A(c).Facing==D(c).Facing)rearSeen=true;
  c=r.After;ticks++;
  if(seen.Add(A(c).State))Console.WriteLine($"{test.id} state {A(c).State} tick={i}");
  if(c.Continuity is {} co&&co.Paid.Count!=paid)
  {paid=co.Paid.Count;var e=co.Paid[^1];Console.WriteLine($"{test.id} PAID {paid} tick={i} state={e.Receipt.AttackerState} damage={e.Receipt.Damage} guard={e.Receipt.Guarded} combo={e.ComboHit} site={e.ActivationSite}:{e.ActivationTime} life={e.Receipt.ReceiverLifeAfter}");}
  if(i>test.motion.Length+3&&seen.Any(x=>x>=200)&&A(c).State==0&&D(c).State==0&&A(c).Control&&D(c).Control)break;
 }
 bool pass=accepted&&seen.Contains(test.selected)&&paid==test.minHits&&(test.id!="rugal-rear"||rearSeen)&&A(c).State==0&&D(c).State==0&&c.Continuity!.Paid.All(e=>e.Receipt.Guarded==guard)&&!c.Continuity.Paid[0].ComboHit&&c.Continuity.Paid.Skip(1).All(e=>e.ComboHit!=guard);
 Console.WriteLine($"{test.id} {(pass?"PASS":"FAIL")} ticks={ticks} paid={paid} rear={rearSeen} states={string.Join(",",seen)}");
 if(!pass)failures++;
}
if(strict&&failures!=0)Environment.ExitCode=4;
