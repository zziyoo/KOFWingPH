using NewKOF.BattleCore.State;

namespace NewKOF.BattleCore.Combat;

internal sealed record RootCommandHelperBirth(int Id,int Frame);

// Opt-in local command-latch operator, not a general Helper implementation.
// Birth frames are authored host inputs; native -2 opening/v27 scheduling
// remains outside this slice. No source parser is allowed to bypass it.
internal sealed class RootCommandHelperPlan
{
    public string CommandId {get;}
    public int Value {get;}
    public int BufferFrames {get;}
    public int Timeout {get;}
    public IReadOnlyList<RootCommandHelperBirth> Births {get;}
    internal RootCommandHelperPlan(string commandId,int value,int bufferFrames,int timeout,
        RootCommandHelperBirth[] births)
    {
        if(string.IsNullOrWhiteSpace(commandId)||value<=0||bufferFrames is <1 or >120||
            timeout is <1 or >120||births.Length is <1 or >16||
            births.Any(b=>b is null||b.Id<0||b.Frame<0)||
            births.Select(b=>b.Id).Distinct().Count()!=births.Length||
            !births.SequenceEqual(births.OrderBy(b=>b.Frame)))
            throw new ArgumentException("Unsupported root command-helper plan.");
        CommandId=commandId;Value=value;BufferFrames=bufferFrames;
        Timeout=timeout;Births=Array.AsReadOnly(births.ToArray());
    }
    internal static int SampleBuffer(int previous, int lifetime, bool recognized, bool hitPause)
    {
        int remaining = hitPause ? previous : Math.Max(0, previous - 1);
        return recognized ? Math.Max(remaining, lifetime + (hitPause ? 2 : 0)) : remaining;
    }

    internal RootCommandHelperState Sample(RootCommandHelperState state,int frame,bool recognized,bool hitPause)
    {
        int remaining = SampleBuffer(state.CommandRemaining, BufferFrames, recognized, hitPause);
        return new(state.ParentValue,remaining,recognized?frame:state.LastRecognitionFrame,state.Instances);
    }
    // Runs after the root -1/body. Local timers advance even if the *root*
    // was frozen by a hit; these helpers do not carry their own hit pause.
    internal RootCommandHelperState Execute(RootCommandHelperState state,int frame,bool rootCtrl,
        List<RootParentWrite> writes)
    {
        int value=state.ParentValue;
        var instances=state.Instances.Concat(Births.Where(b=>b.Frame==frame)
            .Select(b=>new RootCommandHelperInstance(b.Id,b.Frame,0,0,0))).ToArray();
        for(int i=0;i<instances.Length;i++)
        {
            var local=instances[i];
            if(!rootCtrl&&value==0&&state.CommandRemaining>0)
            {
                value=Value;writes.Add(new(local.Id,value));
            }
            int remembered=value; // local v1 = Root,var(12) if different
            int timer=local.Timer+(remembered!=0?1:0);
            if(timer>Timeout)
            {
                remembered=0;value=0;timer=0;writes.Add(new(local.Id,0));
            }
            instances[i]=local with{Time=checked(local.Time+1),LocalValue=remembered,Timer=timer};
        }
        return new(value,state.CommandRemaining,state.LastRecognitionFrame,instances);
    }
    internal void Validate(RootCommandHelperState state,int frame,bool terminal)
    {
        state.Validate(frame);
        var expected=Births.Where(b=>b.Frame<frame).ToArray();
        if(state.ParentValue!=0&&state.ParentValue!=Value||state.CommandRemaining>BufferFrames+2||
            state.Instances.Count!=expected.Length||
            state.Instances.Where((i,n)=>i.Id!=expected[n].Id||i.BirthFrame!=expected[n].Frame||
                i.LocalValue!=0&&i.LocalValue!=Value||i.Timer>Timeout||
                !terminal&&i.Time!=frame-i.BirthFrame).Any())
            throw new ArgumentException("Command-helper state disagrees with the bound plan.");
    }
}
