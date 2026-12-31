using System.Text.Json;
using NewKOF.BattleCore.Combat;

static void Check(bool value,string label){if(!value)throw new InvalidDataException(label);}
static void Reject(Action action){try{action();throw new InvalidDataException("accepted invalid peer context");}catch(ArgumentException){}}
const string pin="82a9757a0c9413402898f9f7de08ce9757ac344e00f44f59b1485e35f5098d93";
var body=SourceBorrowedBody.Parse(File.ReadAllBytes(args[0]),pin);
Reject(()=>body.Enter(0,0,1,5000,0,true,0,0));
int steps=0,cases=0;
foreach(int facing in new[]{-1,1})
foreach(int release in new[]{0,1,2,10,46,68,100})
{
    var cursor=body.EnterPeer(0,0,facing,5000,0,true,0,0);
    Reject(()=>body.Step(cursor.Body));
    int live=Math.Min(release,68);
    for(int tick=0;tick<live;tick++)
    {
        var old=cursor;
        cursor=body.StepPeer(cursor,1415);
        Check(cursor==body.StepPeer(JsonSerializer.Deserialize<BorrowedBodyPeerCursor>(JsonSerializer.Serialize(old))!,1415),"peer receipt replay");
        Check(!cursor.Body.Returned&&cursor.Body.State==1420&&cursor.Body.Time==tick+1&&cursor.Body.Animation==1420&&cursor.Body.AnimationOwner=="issuer","borrowed AIR clock");
        Check(cursor.Body.ScreenBound==new BorrowedBodyScreenBound(true,true,false),"source ScreenBound request");
        Reject(()=>body.StepPeer(cursor with{Body=cursor.Body with{Time=cursor.Body.Time+1}},1415));
        Reject(()=>body.StepPeer(cursor with{PeerHistory="00000000"+cursor.PeerHistory[8..]},1415));
        steps++;
    }
    cursor=body.StepPeer(cursor,release<=68?0:1415);
    Check(cursor.Body.Returned&&cursor.Body.State==5100&&cursor.Body.Time==0&&cursor.Body.ReturnControl==null,"recipient-owned selfstate handoff");
    Check(cursor.Body.ScreenBound==new BorrowedBodyScreenBound(true,true,false),"source screen-bound before return");
    Reject(()=>body.StepPeer(cursor,1415));cases++;steps++;
}
Console.WriteLine($"{cases} controlled peer contexts, {steps} steps, exact serialized replay and rejection of altered history; no full native contact claim");
