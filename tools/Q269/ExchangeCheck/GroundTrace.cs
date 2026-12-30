using System.Globalization;
using System.Text.Json;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

// The oracle reads committed output, never constructs input or the next state.
// It checks independent pre/post-collision phases as well as the final positions.
internal sealed class GroundTrace
{
    private sealed record Air(int[] Ends,int[] Boxes,Dictionary<int,int> Damage);
    private readonly Dictionary<int,Air> _moves=[];
    public int Checks {get;private set;}
    public int Activations {get;private set;}
    public int Filters {get;private set;}
    public int Pushes {get;private set;}

    public GroundTrace(JsonElement product)
    {
        foreach(var body in product.GetProperty("moves").EnumerateArray())
        {
            var track=body.GetProperty("track");
            int length=0;
            var ends=track.GetProperty("durations").EnumerateArray().Select(x=>length+=x.GetInt32()).ToArray();
            var boxes=track.GetProperty("attack").EnumerateArray().Select(x=>x.GetArrayLength()).ToArray();
            var damage=body.GetProperty("controllers").EnumerateArray().Where(c=>c.GetProperty("kind").GetString()=="hitdef")
                .ToDictionary(c=>c.GetProperty("line").GetInt32(),c=>int.Parse(c.GetProperty("effect")
                    .GetProperty("damage").GetProperty("value").GetString()!,CultureInfo.InvariantCulture));
            _moves.Add(body.GetProperty("state").GetInt32(),new(ends,boxes,damage));
        }
    }

    private void Equal<T>(T actual,T expected,string name)
    {
        if(!EqualityComparer<T>.Default.Equals(actual,expected))
            throw new InvalidDataException($"{name} core={actual} native={expected}");
        Checks++;
    }

    public void Compare(int z,string row,BattleState before,BattleStepResult step,bool sequence)
    {
        var actor=step.State.Fighter(1-z).SourceActualNeutralHost!;
        var root=actor.Root;
        var data=actor.OwnedRound!;
        if(!sequence&&!_moves.ContainsKey(root.State))return;
        var fields=row.Split(' ',StringSplitOptions.RemoveEmptyEntries).Skip(2).Select(s=>s.Split('=',2))
            .ToDictionary(p=>p[0],p=>p[1].Split('/'));
        int Read(string name,int index)=>int.Parse(fields[name][index],CultureInfo.InvariantCulture);
        if(_moves.TryGetValue(root.State,out var move))
        {
            int index=Array.FindIndex(move.Ends,t=>t>=root.AirTime);
            int next=Array.FindIndex(move.Ends,t=>t>root.AirTime);
            Equal(index+1,Read("D",11),"display element");
            Equal(next<0?1:next+1,Read("D",10),"next element");
            Equal(move.Boxes[index],Read("activebox",0),"active AIR boxes");
            if(root.Attack is {ActivatedFrame:not null} hit)
            {
                Equal(move.Damage[hit.HitDefSite],Read("hitdef",4),"current HitDef damage");
                Equal(0,Read("hitdef",5),"guard chip");
                Equal(65,Read("hitdef",1),"S,NA mask");
                Equal(7,Read("hitdef",7),"MA guard mask");
                Equal(2,Read("hitdef",3),"target collision kind");
            }
        }
        if(!sequence)return;
        var prior=before.Fighter(1-z).SourceActualNeutralHost!;
        var actions=step.Events.Where(e=>e.SourceFighterId==1-z).ToList();
        var kinds=actions.Select(e=>e.Type==BattleEventType.AttackActive?"hitDef":e.ActualAux?.Kind switch
            {"width"=>"width","hitby"=>"hitBy",_=>null}).Where(x=>x!=null).ToArray();
        Equal(string.Join('/',kinds),string.Join('/',fields["fired"]),"executed controllers");
        Activations+=kinds.Count(x=>x=="hitDef");
        Filters+=kinds.Count(x=>x=="hitBy");
        var width=actions.SingleOrDefault(e=>e.ActualAux is {Kind:"width"}).ActualAux;
        Equal(width?.A??0,Read("ground",0),"player width");
        Equal(width?.A??0,Read("ground",1),"edge width");
        if(width!=null)
        {
            float Pre(int n)=>float.Parse(fields["ground"][n],CultureInfo.InvariantCulture);
            Equal(BitConverter.UInt32BitsToSingle(prior.Root.PositionX),Pre(3),"pre-push actor X");
            Equal(BitConverter.UInt32BitsToSingle(before.Fighter(z).SourceActualNeutralHost!.Root.PositionX),
                Pre(2),"pre-push target X");
            if(Pre(3)!=BitConverter.UInt32BitsToSingle(root.PositionX))Pushes++;
        }
        var filter=data.Match!.Normals!.Filter;
        Equal(filter?.Mask??0,Read("ground",4),"HitBy mask");
        Equal(filter?.Time??0,Read("ground",5),"HitBy action time");
        int pre=prior.OwnedRound!.MoveContact;
        if(root.Attack==null)pre=0;
        else if(pre>0&&prior.Root.ContactFreeze==0)pre++;
        Equal(pre,Read("ground",6),"pre-collision MoveContact");
        Equal(prior.OwnedRound.Guarded?0:pre,Read("ground",7),"pre-collision MoveHit");
        Equal(data.MoveContact,Read("ground",10),"post-collision MoveContact");
        Equal(data.Guarded?0:data.MoveContact,Read("ground",11),"post-collision MoveHit");
    }
}
