using NewKOF.BattleCore.Input;

internal readonly record struct ExchangeCase(int Zero,string Keys,int Gap,string Guard,bool Series=false,bool Own=false)
{
    public int Duration=>Series?209+80*Keys.Length:320;
    public string Label=>$"{(Series?"observer":Own?"zero":"kriz")}-{Zero}-{Keys}-{Gap}-{Guard}";
    public int Edge=>!Series&&Keys.StartsWith('d')?217:209;

    // The input plan is entirely physical and independent of the observed
    // rows. Even the first controllable action is checked, never injected.
    public FrameInput Input(int tick)
    {
        int turn=Series&&tick>=209?(tick-209)/80:0;
        char button=Series?Keys[turn]:Keys[^1];
        bool owned=Series?char.IsUpper(button):Own;
        int seat=owned?Zero:1-Zero;
        InputBits attack=Edge==217&&tick>=209&&tick<=Edge+32?InputBits.Down:0;
        if(tick==Edge+80*turn)
            attack|=char.ToLowerInvariant(button) switch{
                'a'=>InputBits.LightKick,'b'=>InputBits.HeavyKick,'x'=>InputBits.LightPunch,
                'y'=>InputBits.HeavyPunch,_=>throw new InvalidDataException(Keys)};
        InputBits defense=0;
        if(Guard!="none"&&tick>=Edge&&tick<Edge+24)
        {
            defense=seat==0?InputBits.Right:InputBits.Left;
            if(tick>Edge&&Guard=="low")defense|=InputBits.Down;
        }
        return new(tick,seat==0?attack:defense,seat==1?attack:defense);
    }

    public static IEnumerable<ExchangeCase> Cases(int seat)
    {
        (string Key,int[] Gaps,int[] Guards)[] singles=[
            ("a",[34,40,51,52],[40,51]),
            ("y",[51,52,57,58,62,63,70,110,118,123,124],[50,52,70]),
            ("b",[51,52,70,92,118,123,137,138],[50,52,92])];
        foreach(var (key,gaps,guards) in singles)
        foreach(int gap in gaps.Union(guards))
        {
            yield return new(seat,key,gap,"none");
            if(!guards.Contains(gap))continue;
            yield return new(seat,key,gap,"high");
            yield return new(seat,key,gap,"low");
        }
        yield return new(seat,"y",40,"none",Own:true);
        yield return new(seat,"dx",70,"low",Own:true);
        yield return new(seat,"aAbA",40,"none",true);
        yield return new(seat,"yybA",52,"none",true);
        yield return new(seat,"bAyb",52,"high",true);
        yield return new(seat,"bAyb",52,"low",true);
        yield return new(seat,"bybA",118,"none",true);
        yield return new(seat,"bybA",124,"none",true);
    }
}
