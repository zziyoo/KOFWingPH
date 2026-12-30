using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using NewKOF.BattleCore.Combat;

static void Check(bool test,string error){if(!test)throw new InvalidDataException(error);}
static uint Bits(string s)=>BitConverter.SingleToUInt32Bits(float.Parse(s,CultureInfo.InvariantCulture));
static int I(string s)=>int.Parse(s,CultureInfo.InvariantCulture);
static IEnumerable<string> Lines(string path)
{
    using var input=File.OpenRead(path);using var zip=new GZipStream(input,CompressionMode.Decompress);
    using var reader=new StreamReader(zip);while(reader.ReadLine() is string line)if(line.StartsWith("Q80 "))yield return line;
}
static Dictionary<string,string> Fields(string line)=>line.Split(' ').Where(s=>s.Contains('='))
    .ToDictionary(s=>s[..s.IndexOf('=')],s=>s[(s.IndexOf('=')+1)..]);
var profiles=JsonSerializer.Deserialize<SourceSweepReactionProfile[]>(File.ReadAllBytes(args[0]))!;
var first=new SourceSweepReactionProgram(profiles[0]);
var second=new SourceSweepReactionProgram(profiles[0] with{ReceiverArchive=profiles[1].ReceiverArchive});
var original=first.Enter(0,0,1,0);
int rejects=0;
void Reject(Action f,string message)
{
    try{f();throw new InvalidDataException("Accepted "+message);}
    catch(ArgumentException){rejects++;}
}
Reject(()=>second.Step(original),"foreign receiver profile");
Reject(()=>first.Step(original with{Time=-1}),"negative clock");
Reject(()=>first.Step(original with{Facing=0}),"invalid direction");
Reject(()=>first.Step(original with{VelocityY=0x7fc00000}),"nonfinite velocity");
Reject(()=>first.Step(original with{Returned=true}),"terminal cursor");
Reject(()=>new SourceSweepReactionProgram(profiles[0] with{Friction=0}),"invalid receiver profile");
Check(rejects==6,"receiver rejection checks");
int cases=0,steps=0;
foreach(var file in Directory.GetFiles(args[1],"*.gz").Order())
{
    string name=Path.GetFileName(file),owner=name.Split('-')[0];
    bool zero=owner=="zero";var profile=profiles.Single(p=>p.SourceOwner==owner);
    var reaction=new SourceSweepReactionProgram(profile);
    SourceSweepReactionCursor? cursor=null;
    foreach(var line in Lines(file))
    {
        var f=Fields(line);var raw=f[zero?"D":"A"].Split('/');int state=I(raw[0]),time=I(raw[1]),animation=I(raw[2]);
        if(cursor==null)
        {
            if(state!=5070)continue;
            cursor=reaction.Enter(Bits(raw[5]),Bits(raw[6]),I(raw[9]),animation);
            continue;
        }
        if(state==0&&cursor.State==5120)
        {
            var last=reaction.Step(cursor);
            Check(last.Returned&&last.PositionX==Bits(raw[5]),name+" final return");
            steps++;cases++;break;
        }
        var stored=JsonSerializer.SerializeToUtf8Bytes(cursor);
        var result=reaction.Step(cursor);
        var restored=reaction.Step(JsonSerializer.Deserialize<SourceSweepReactionCursor>(stored)!);
        Check(result==restored,name+" replay mismatch");
        string tick=line.Split(' ')[1];
        Check(result.State==state&&result.Time==time&&result.Animation==animation,name+" state "+tick);
        Check(result.PositionX==Bits(raw[5])&&result.VelocityX==Bits(raw[6])&&
              result.PositionY==Bits(raw[7])&&result.VelocityY==Bits(raw[8]),name+" motion "+tick);
        var trip=f[zero?"trip1":"trip0"].Split('/');
        Check(result.Shake==I(f[zero?"shake":"ashake"])&&result.Hit==I(f[zero?"hit":"ahit"])&&
              result.Down==I(trip[0])&&result.FallTime==I(trip[3])&&
              result.FallCount==I(f[zero?"ghv":"aghv"].Split('/')[7]),name+" clocks "+tick);
        cursor=result;steps++;
    }
}
Check(cases>=12&&steps>1000,"insufficient real source receiver coverage");
Console.WriteLine($"Sweep receiver only: {cases} actual contacts, {steps} native differential steps and cursor restores; {rejects} invalid cursor/profile rejections.");
