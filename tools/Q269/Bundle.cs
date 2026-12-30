using NewKOF.BattleCore.Combat;

internal sealed class Bundle(string folder)
{
    private readonly byte[][] f=Names.Select(n=>File.ReadAllBytes(Path.Combine(folder,n+".json"))).ToArray();
    private static readonly string[] Names=["battle","root","motion","mixed","peer","session","roll","match","knockout","victory",
        "jump","air","owned_ko","peer_victory","commands","normals","crouch","special","grapple","recovery",
        "throw","flight","landing"];
    internal SourceActualNeutralProgram Previous()=>SourceActualNeutralProgram.ParsePauseSession(
        f[0],f[1],f[2],f[3],f[4],f[5],f[6],f[7],f[8],f[9],f[10],f[11],f[12],f[13],f[14],f[15],f[16],
        f[17],f[18],f[19],f[20],f[21],f[22]);

    internal SourceActualNeutralProgram Load(byte[] wire)=>SourceActualNeutralProgram.ParseGroundExchangeSession(
        f[0],f[1],f[2],f[3],f[4],f[5],f[6],f[7],f[8],f[9],f[10],f[11],f[12],f[13],f[14],f[15],f[16],
        f[17],f[18],f[19],f[20],f[21],f[22],wire);
    internal SourceActualNeutralProgram LoadSweep(byte[] wire,byte[] sweeps,byte[] receiver)=>SourceActualNeutralProgram.ParseGroundSweepSession(
        f[0],f[1],f[2],f[3],f[4],f[5],f[6],f[7],f[8],f[9],f[10],f[11],f[12],f[13],f[14],f[15],f[16],
        f[17],f[18],f[19],f[20],f[21],f[22],wire,sweeps,receiver);
    internal SourceActualNeutralProgram LoadBorrowed(byte[] wire,byte[] sweeps,byte[] receiver,byte[] borrowed,byte[] globals)=>SourceActualNeutralProgram.ParseGroundBorrowedSession(
        f[0],f[1],f[2],f[3],f[4],f[5],f[6],f[7],f[8],f[9],f[10],f[11],f[12],f[13],f[14],f[15],f[16],
        f[17],f[18],f[19],f[20],f[21],f[22],wire,sweeps,receiver,borrowed,globals);
    internal SourceActualNeutralProgram LoadGenericBorrowed(byte[] wire,byte[] sweeps,byte[] receiver,byte[] borrowed,byte[] globals,byte[] body)=>SourceActualNeutralProgram.ParseGroundGenericBorrowedSession(
        f[0],f[1],f[2],f[3],f[4],f[5],f[6],f[7],f[8],f[9],f[10],f[11],f[12],f[13],f[14],f[15],f[16],
        f[17],f[18],f[19],f[20],f[21],f[22],wire,sweeps,receiver,borrowed,globals,body);
}
