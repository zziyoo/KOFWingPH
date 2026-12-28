using NewKOF.BattleCore.Input;
using NewKOF.BattleCore.Simulation;
using NewKOF.BattleCore.State;

internal static class Series
{
    internal static void Run(string logs,Func<int,BattleSimulation> host)
    {
        for(int z=0;z<2;z++)
        {
            var sim=host(z);
            var replay=host(z);
            var state=sim.CreateOwnedBattleStart(-20,20,1);
            var compare=new Native(Path.Combine(logs,$"series-{z}.log"),z,true,"series",40,"none");
            bool Ready()=>state.Fighters.All(f=>f.SourceActualNeutralHost!.Root.State==0&&
                f.SourceActualNeutralHost.OwnedRound!.Control);
            for(int t=0;t<497;t++)
            {
                if(t is 209 or 281 or 353 or 425&&!Ready())
                    throw new InvalidDataException($"Control not recovered at {t}");
                var a=t switch
                {
                    209=>InputBits.LightKick,
                    361=>InputBits.Down|InputBits.LightPunch,
                    >=353 and <=393=>InputBits.Down,
                    _=>InputBits.None
                };
                var b=t switch
                {
                    281=>InputBits.LightKick,
                    433=>InputBits.Down|InputBits.LightKick,
                    >=425 and <=465=>InputBits.Down,
                    _=>InputBits.None
                };
                var input=new FrameInput(t,z==0?a:b,z==0?b:a);
                var before=BattleCheckpoint.Write(state);
                var result=sim.Step(state,input);
                var again=replay.Step(BattleCheckpoint.Read(before),input);
                if(!before.SequenceEqual(BattleCheckpoint.Write(state))||
                   !BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(again.State))||
                   !result.Events.SequenceEqual(again.Events))throw new InvalidDataException($"Series replay {t}");
                state=result.State;
                compare.Compare(state,result.Events);
            }
            compare.Done();
            if(!Ready()||compare.Hits!=2||compare.Blocks!=0||compare.SoundDifferences!=0||
                state.Fighter(z).Health!=1465||state.Fighter(1-z).Health!=1144)
                throw new InvalidDataException($"Series result {z} {compare.FirstSoundDifference}");
            Console.WriteLine($"series seat={z} ticks={state.Frame} replay={state.Frame} checks={compare.Checks} hits={compare.Hits} sounds={compare.NativeSounds} draws={state.SourceRandom!.Value.Draws}");
        }
    }

    // The real 230 -> 1010 -> 1012/1013 continuation requires a foreign
    // victim library. Stop at the first unsupported physical sample.
    internal static void Cancel(string logs,Func<int,BattleSimulation> host)
    {
        for(int z=0;z<2;z++)
        {
            var sim=host(z);
            var state=sim.CreateOwnedBattleStart(-35,35,1);
            var compare=new Native(Path.Combine(logs,$"cancel-{z}.log"),z,false,"cancel",70,"none");
            FrameInput Input(InputBits k)=>new(state.Frame,z==0?0:k,z==0?k:0);
            while(state.Frame<220)
            {
                var input=Input(state.Frame switch{209=>InputBits.LightKick,219=>InputBits.Down,_=>0});
                var result=sim.Step(state,input);
                var again=sim.Step(BattleCheckpoint.Read(BattleCheckpoint.Write(state)),input);
                if(!BattleCheckpoint.Write(result.State).SequenceEqual(BattleCheckpoint.Write(again.State))||
                    !again.Events.SequenceEqual(result.Events))throw new InvalidDataException("Cancel prefix drift");
                state=result.State;
                compare.Compare(state,result.Events);
            }
            var h=state.Fighter(1-z).SourceActualNeutralHost!;
            if(h.Root.State!=230||h.Root.ContactFreeze<=0||h.OwnedRound!.Control||h.OwnedRound.MoveContact!=1||
               compare.Hits!=1||compare.SoundDifferences!=0)throw new InvalidDataException("Missing frozen normal");
            var checkpoint=BattleCheckpoint.Write(state);
            var diagonal=Input(InputBits.Down|(z==0?InputBits.Left:InputBits.Right));
            foreach(var at in new[]{state,BattleCheckpoint.Read(checkpoint)})
            {
                try{sim.Step(at,diagonal);}
                catch(ArgumentException ex) when(ex.Message.Contains("Unlinked direction or chord"))
                {
                    if(!checkpoint.SequenceEqual(BattleCheckpoint.Write(at)))throw new InvalidDataException("Rejected command mutated frame");
                    continue;
                }
                throw new InvalidDataException("Unproved buffered command");
            }
            Console.WriteLine($"cancel seat={z} verified={state.Frame} checks={compare.Checks} denied=220 live+restored");
        }
    }
}
