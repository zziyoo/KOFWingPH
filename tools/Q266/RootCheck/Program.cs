using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Combat;
if(args.Length!=5&&args.Length!=13)throw new ArgumentException("detector, command, body, physical, native");
if(args.Length==13){BankCheck.Run(args);return;}
var b=args.Select(File.ReadAllBytes).ToArray();
string H(byte[] x)=>Convert.ToHexString(SHA256.HashData(x)).ToLowerInvariant();
string J<T>(T x)=>JsonSerializer.Serialize(x);
T Restore<T>(T x)=>JsonSerializer.Deserialize<T>(J(x))!;
void Eq<T>(T a,T e,string why){if(!EqualityComparer<T>.Default.Equals(a,e))throw new Exception(why+": "+a+" != "+e);}
void Refuse(Action a){try{a();}catch(ArgumentException){return;}throw new Exception("unexpected admission");}
Eq(H(b[4]),"623c85643ad33fed63bf68df95877f772f6f983a7796332512c8895c5350574a","native pair evidence");
using var d=JsonDocument.Parse(b[4]);
var p=SourceTerryGroundDetector.Parse(b[0],b[1],b[2],b[3]);
int ticks=0,writes=0,checks=0;
foreach(var c in d.RootElement.GetProperty("cases").EnumerateArray()){
    int subject=c.GetProperty("subject").GetInt32();var phys=c.GetProperty("physical");var roots=c.GetProperty("roots");
    var cursor=p.Begin();var intro1=p.Begin();var intro2=p.Begin();
    for(int t=0;t<phys.GetArrayLength();t++){
        int a=phys[t][subject].GetInt32(),z=phys[t][1-subject].GetInt32();
        if(t<309){
            Eq(a|z,0,"neutral intro");
            var s=p.Step(cursor,a,z,0);
            var s1=p.Step(intro1,a,z,1);var s2=p.Step(intro2,a,z,2);
            Eq(J(s),J(s1),"neutral intro phase 1");Eq(J(s),J(s2),"neutral intro phase 2");cursor=s.Next;intro1=s1.Next;intro2=s2.Next;continue;
        }
        var step=p.Step(cursor,a,z,2);
        Eq(J(p.Step(Restore(cursor),a,z,2)),J(step),"detector restore");
        Refuse(()=>p.Step(cursor,128,z,2));Refuse(()=>p.Step(cursor,a,z,1));
        for(int seat=0;seat<2;seat++){
            var root=roots[(t-309)*2+seat];var r=step.Seats[seat];
            var observed=root.GetProperty("commands").EnumerateArray().Select(x=>x.GetString()).Order(StringComparer.Ordinal);
            Eq(string.Join(',',r.Commands.Order(StringComparer.Ordinal)),string.Join(',',observed),"commands at "+t+":"+seat);
            Eq(r.PriorHuman,root.GetProperty("pre1").GetProperty("vars")[59].GetInt32(),"before -1");
            Eq(r.Human,root.GetProperty("end").GetProperty("vars")[59].GetInt32(),"end human");
            Eq(r.Write.HasValue,root.GetProperty("sites1").EnumerateArray().Any(x=>x.GetInt32()==95),"detector write");
            if(r.Write.HasValue)writes++;checks+=4;
        }
        cursor=step.Next;ticks++;
    }
}
Eq(ticks,806,"actual ticks");Eq(writes,6,"actual detector copies");
Console.WriteLine($"Q266 DETECTOR PASS: {ticks} physical pair ticks/restores, {writes} source writes, {checks} root comparisons");
