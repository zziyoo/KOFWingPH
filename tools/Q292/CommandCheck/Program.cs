using System.Security.Cryptography;
using System.Text.Json;
using NewKOF.BattleCore.Input;
static void Check(bool ok,string m){if(!ok)throw new Exception(m);}
static void Reject(Action a){try{a();throw new Exception("accepted invalid command bank");}catch(ArgumentException){}}
var options=new JsonSerializerOptions{PropertyNameCaseInsensitive=true};
int rows=0,ticks=0,restores=0,positive=0;
foreach(var bankPath in Directory.GetFiles(args[0],"*.json").Order())
{
    var bytes=File.ReadAllBytes(bankPath);var pin=Convert.ToHexString(SHA256.HashData(bytes));
    var bank=SourceCommandBank.Parse(bytes,pin);
    Reject(()=>SourceCommandBank.Parse(bytes,new string('0',64)));
    var state=bank.Begin();Reject(()=>bank.Step(state with{Frame=1},new(0,1)));
    var forged=state.Cells.ToArray();forged[0]=forged[0] with{Buffer=2};
    Reject(()=>bank.Step(state with{Cells=forged},new(0,1)));
    using var doc=JsonDocument.Parse(bytes);
    var rowNames=doc.RootElement.GetProperty("commands").EnumerateArray().Select(x=>x.GetProperty("name").GetString()!).ToArray();
    var file=Path.Combine(args[1],Path.GetFileName(bankPath)+".trace");
    var lines=File.ReadLines(file);int frame=0;var observed=new HashSet<int>();
    foreach(var l in lines)
    {
        if(l=="reset"){state=bank.Begin();continue;}
        var p=l.Split(' ');if(p[0]=="total"){Check(observed.Count==int.Parse(p[1])&&observed.SetEquals(p.Skip(2).Select(int.Parse)),"positive exact row set");break;}
        var sample=new SourceCommandSample((SourceCommandKeys)int.Parse(p[0]),int.Parse(p[1]),p[2]=="1",p[3]=="1",int.Parse(p[4]));
        var next=bank.Step(state,sample);
        Check(bank.Digest(next)==p[5],Path.GetFileName(bankPath)+":"+frame+" native command clock mismatch");
        if(frame%31==0){var copy=JsonSerializer.Deserialize<SourceCommandBankCursor>(JsonSerializer.Serialize(state),options)!;Check(bank.Digest(bank.Step(copy,sample))==p[5],"serialized command bank restore");
            Check(bank.ActiveNames(next).ToHashSet(StringComparer.Ordinal).SetEquals(rowNames.Where((_,i)=>next.Cells[i].Buffer>0)),"alias query");
            Check(bank.Digest(copy)==bank.Digest(state),"step did not mutate prior cursor");restores++;}
        for(int i=0;i<next.Cells.Length;i++)if(next.Cells[i].Buffer>0)observed.Add(i);
        state=next;ticks++;frame++;
    }
    rows+=state.Cells.Length;positive+=observed.Count;Console.WriteLine(Path.GetFileName(bankPath)+": "+frame+" frames, "+observed.Count+"/"+state.Cells.Length+" active rows");
}
Check(rows==int.Parse(args[2]),"five source CMD bank inventory");
Console.WriteLine($"{rows} authored rows, {ticks} exact native input updates, {restores} serialized restores, {positive} positive rows");
