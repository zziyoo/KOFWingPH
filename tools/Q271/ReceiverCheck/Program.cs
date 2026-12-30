using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
var wire=File.ReadAllBytes(args[0]);var common=File.ReadAllBytes(args[1]);
var clock=SourceBorrowedNormalReceiver.Parse(wire,common,-160,160);
int contacts=0,steps=0,rejects=0;
int N(string v)=>int.Parse(v,CultureInfo.InvariantCulture);
uint Bits(string v)=>BitConverter.SingleToUInt32Bits(float.Parse(v,CultureInfo.InvariantCulture));
void Check(bool b,string s){if(!b)throw new InvalidDataException(s);}
void Reject(Action f){try{f();throw new InvalidDataException("invalid authority accepted");}catch(ArgumentException){rejects++;}}
byte[] Bad(byte[] b){var c=b.ToArray();c[^1]^=1;return c;}
Reject(()=>SourceBorrowedNormalReceiver.Parse(Bad(wire),common,-160,160));
Reject(()=>SourceBorrowedNormalReceiver.Parse(wire,Bad(common),-160,160));
foreach(var path in Directory.GetFiles(args[2],"*.gz").Order())
{
    SourceBorrowedNormalCursor? cursor=null;
    using var file=File.OpenRead(path);using var gz=new GZipStream(file,CompressionMode.Decompress);
    using var reader=new StreamReader(gz);
    while(reader.ReadLine() is string line)
    {
        if(!line.StartsWith("Q80 "))continue;
        var parts=line.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var f=parts.Skip(2).ToDictionary(x=>x.Split('=',2)[0],x=>x.Split('=',2)[1].Split('/'));
        var d=f["D"];int state=N(d[0]),time=N(d[1]),anim=N(d[2]),facing=N(d[9]);
        string label=Path.GetFileName(path)+":"+parts[1];
        if(cursor==null)
        {
            if(state!=231||time!=0)continue;
            contacts++;
            cursor=clock.Enter(Bits(d[5]),facing,anim);
            Reject(()=>clock.Step(cursor with{Owner="wrong"}));
            Reject(()=>clock.Step(cursor with{Time=-1}));
            Reject(()=>clock.Step(cursor with{VelocityY=BitConverter.SingleToUInt32Bits(1f)}));
            var advanced=clock.Step(cursor);
            Reject(()=>clock.Step(advanced with{FallTime=advanced.FallTime+1}));
        }
        else
        {
            var from=JsonSerializer.Deserialize<SourceBorrowedNormalCursor>(JsonSerializer.Serialize(cursor))!;
            var c=clock.Step(cursor);var restored=clock.Step(from);
            Check(c==restored,label+" restore");
            cursor=c;steps++;
        }
        Check(cursor.State==state&&cursor.Time==time&&cursor.Animation==anim,label+" state/time/animation");
        Check(cursor.PositionX==Bits(d[5])&&cursor.PositionY==Bits(d[7])&&
              cursor.VelocityX==Bits(d[6])&&cursor.VelocityY==Bits(d[8]),label+" position/velocity");
        Check(cursor.Facing==facing&&cursor.StateOwned==bool.Parse(f["owners"][2])&&
              cursor.AnimationOwned==bool.Parse(f["owners"][3]),label+" facing/owner");
        Check(cursor.FallTime==N(f["trip1"][3]),label+" fall clock");
        if(state!=231||time>0)
        {
            Check(cursor.Element==N(d[10]),label+" AIR element");
            var w=f["wake1"];
            Check(cursor.Mask0==N(w[0])&&cursor.MaskTime0==N(w[1])&&cursor.Mask1==N(w[2])&&cursor.MaskTime1==N(w[3]),label+" wake masks");
        }
        if(cursor.Returned){cursor=null;break;}
    }
    Check(cursor==null,Path.GetFileName(path)+" did not return");
}
Check(contacts>0,"no borrowed reaction");
Console.WriteLine($"Borrowed receiver: {contacts} actual hits, {steps} independent native/recovery steps and restores; {rejects} authority rejects");
