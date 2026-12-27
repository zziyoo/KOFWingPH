using System.Text.Json.Serialization;

namespace NewKOF.BattleCore.State;

// A creator's local cells are separate from the root bank and other
// instances. The source compares the current parent value on *each* call.
internal sealed record RootCommandHelperInstance(int Id,int BirthFrame,int Time,int LocalValue,int Timer);
internal sealed record RootParentWrite(int Helper,int Value);

internal sealed record RootCommandHelperState
{
    public int ParentValue {get;}
    public int CommandRemaining {get;}
    public int LastRecognitionFrame {get;}
    public IReadOnlyList<RootCommandHelperInstance> Instances {get;}
    [JsonConstructor]
    public RootCommandHelperState(int parentValue,int commandRemaining,int lastRecognitionFrame,
        IReadOnlyList<RootCommandHelperInstance> instances)
    {
        ArgumentNullException.ThrowIfNull(instances);
        ParentValue=parentValue;CommandRemaining=commandRemaining;
        LastRecognitionFrame=lastRecognitionFrame;
        Instances=Array.AsReadOnly(instances.ToArray());
    }
    internal static RootCommandHelperState Fresh => new(0,0,-1,[]);
    internal void Validate(int frame)
    {
        if(ParentValue<0 || CommandRemaining<0 || LastRecognitionFrame < -1 || LastRecognitionFrame>=frame ||
            CommandRemaining>0 && LastRecognitionFrame<0 || Instances.Count>16 ||
            Instances.Any(i=>i==null||i.Id<0||i.BirthFrame<0||i.BirthFrame>=frame||
                i.Time<1||i.Time>frame-i.BirthFrame||i.LocalValue<0||i.Timer<0||i.Timer>i.Time)||
            !Instances.SequenceEqual(Instances.OrderBy(i=>i.BirthFrame))||
            Instances.Select(i=>i.Id).Distinct().Count()!=Instances.Count)
            throw new ArgumentException("Invalid root command-helper checkpoint.");
    }
}
