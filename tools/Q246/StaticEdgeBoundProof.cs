using System.Security.Cryptography;
using System.Text.Json;

// The source producer audits the exact official reference, old fixed-stage
// harness, complete original Width-controller inventory, and old native
// scale observations. It supplies a conservative positive lower bound,
// never a concrete observed body-edge distance or future bank.
public sealed class StaticEdgeBoundProof
{
    readonly float left,right,maxWidth,maxLegacyOffset;
    public int Checks {get;private set;}
    public float Minimum {get;private set;}=float.PositiveInfinity;
    public StaticEdgeBoundProof(string path)
    {
        var b=File.ReadAllBytes(path);
        if(Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant()!="70f9674796027ecfb303cf967aa797482ee4b3888e4337db943b4a511e282643")throw new ArgumentException("Unproved source bound product");
        using var d=JsonDocument.Parse(b);var x=d.RootElement;
        if(x.GetProperty("format").GetInt32()!=1||!x.GetProperty("staticBoundOnly").GetBoolean()||x.GetProperty("newNativeExecution").GetBoolean()||x.GetProperty("localScale").GetSingle()!=1||x.GetProperty("widthWriteCount").GetInt32()!=11||!x.GetProperty("oldNativeScaleCounts").EnumerateArray().Select(y=>y.GetInt32()).SequenceEqual(new[]{484,484}))throw new ArgumentException("Unproved source bound scope");
        left=x.GetProperty("arenaMin").GetSingle();right=x.GetProperty("arenaMax").GetSingle();maxWidth=x.GetProperty("widthUpper").GetSingle();maxLegacyOffset=x.GetProperty("legacyOffsetUpper").GetSingle();
        if(left!=-600||right!=600||maxWidth!=64||maxLegacyOffset!=1)throw new ArgumentException("Unexpected fixed harness geometry");
        if(Calculate(-535)>0||Calculate(535)>0)throw new Exception("At-edge proof mutant admitted");
        if(Admits(float.NaN)||Admits(float.PositiveInfinity)||Admits(151)||Admits(-151))throw new Exception("Exterior bound mutant admitted");
    }
    float Calculate(float x)=>MathF.Min(x-left,right-x)-maxWidth-maxLegacyOffset;
    bool Admits(float x)=>float.IsFinite(x)&&MathF.Abs(x)<=150&&Calculate(x)>0;
    public bool Clear(float x)
    {if(!Admits(x))throw new ArgumentException("Outside proven wide headless interior");Checks++;Minimum=MathF.Min(Minimum,Calculate(x));return true;}
}
