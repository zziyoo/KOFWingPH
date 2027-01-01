using System.Text;
using NewKOF.Game;
using Xunit;

namespace NewKOF.BattleCore.Tests;

public sealed class NetworkProofTests
{
    // FriendRoom L4 “before-gap”, field subset only. Source checksums are in
    // docs/WINGPH_NETWORK.md. No sample values ship with the in-game viewer.
    private const string Host = """
        {"Seat":0,"Delay":2,"Window":8,"confirmed":2300,"events":114,"matches":1,"transport":"Redundant",
         "samples":147,"rttMeanMs":112.51700680272108,"rttP95Ms":121,
         "rounds":[
           {"match":1,"round":1,"verified":1150,"events":57,"hash":"A1B2097E203A1385","RollbackCount":13,"ReplayedFrames":19,"MaxRollbackLength":2},
           {"match":1,"round":2,"verified":1150,"events":57,"hash":"7F25FB31081534A1","RollbackCount":18,"ReplayedFrames":29,"MaxRollbackLength":3}]}
        """;
    private const string Guest = """
        {"Seat":1,"Delay":2,"Window":8,"confirmed":2300,"events":114,"matches":1,"transport":"Redundant",
         "samples":146,"rttMeanMs":112.54794520547945,"rttP95Ms":121,
         "rounds":[
           {"match":1,"round":1,"verified":1150,"events":57,"hash":"A1B2097E203A1385","RollbackCount":50,"ReplayedFrames":198,"MaxRollbackLength":8},
           {"match":1,"round":2,"verified":1150,"events":57,"hash":"7F25FB31081534A1","RollbackCount":51,"ReplayedFrames":83,"MaxRollbackLength":3}]}
        """;

    private static NetworkProof.Peer Read(string text, int seat = 0) =>
        NetworkProof.Parse(Encoding.UTF8.GetBytes(text), seat);

    [Fact]
    public void ActualPairHasMatchingRoundSummariesButIndependentCorrections()
    {
        var pair = new NetworkProof(Read(Host), Read(Guest, 1));
        Assert.True(pair.Match);
        Assert.Equal(2, pair.Count);
        Assert.Equal(2300, pair.P1!.Confirmed);
        Assert.Null(pair.P1.Wire);
        Assert.Equal(2, pair.P1.Rounds[0].Longest);
        Assert.Equal(8, pair.P2!.Rounds[0].Longest);
        Assert.Equal(83, pair.P2.Rounds[1].Replayed);
        Assert.Equal(112.547945, pair.P2.MeanRtt!.Value, 6);
        Assert.Null(new NetworkProof(null, pair.P2).Match);
    }

    [Fact]
    public void RoundMismatchOrDifferentNetworkSettingsNeverPass()
    {
        var p1 = Read(Host);
        Assert.False(new NetworkProof(p1, Read(Guest.Replace("7F25FB31081534A1", "7F25FB31081534A0"), 1)).Match);
        Assert.False(new NetworkProof(p1, Read(Guest.Replace("Redundant", "Reliable"), 1)).Match);
    }

    [Theory]
    [InlineData("\"Seat\":0", "\"Seat\":1")]
    [InlineData("\"Window\":8", "\"Window\":0")]
    [InlineData("\"Delay\":2", "\"Delay\":9")]
    [InlineData("\"round\":2", "\"round\":1")]
    [InlineData("\"confirmed\":2300", "\"confirmed\":2299")]
    [InlineData("\"RollbackCount\":18", "\"RollbackCount\":-1")]
    [InlineData("\"MaxRollbackLength\":2", "\"MaxRollbackLength\":9")]
    [InlineData("\"rttMeanMs\"", "\"unknown\"")]
    [InlineData("A1B2097E203A1385", "invalid")]
    [InlineData("\"Seat\":0", "\"Seat\":0,\"wireVersion\":3,\"snapshotProtocol\":2")]
    public void RejectInvalidOrIncompleteReports(string original, string corrupted) =>
        Assert.Throws<InvalidDataException>(() => Read(Host.Replace(original, corrupted)));

    [Fact]
    public void NoRttSamplingDoesNotClaimZeroPing()
    {
        var peer = Read(Host.Replace("\"samples\":147", "\"samples\":0"));
        Assert.Null(peer.MeanRtt);
        Assert.Null(peer.P95Rtt);
    }

    [Fact]
    public void FolderReadsOnlyNamedSeatReportsAndRejectsOversizedFiles()
    {
        var folder = Directory.CreateTempSubdirectory("wingph-reports-");
        try
        {
            File.WriteAllText(Path.Combine(folder.FullName, "report.json"), Host);
            Assert.Throws<FileNotFoundException>(() => NetworkProof.Read(folder.FullName));
            string p1 = Path.Combine(folder.CreateSubdirectory("p1").FullName, "report.json");
            string p2 = Path.Combine(folder.CreateSubdirectory("p2").FullName, "report.json");
            File.WriteAllText(p1, Host);
            Assert.Null(NetworkProof.Read(folder.FullName).Match);
            File.WriteAllText(p2, Guest);
            Assert.True(NetworkProof.Read(folder.FullName).Match);
            File.WriteAllText(p2, Guest.PadRight(262145));
            Assert.Throws<InvalidDataException>(() => NetworkProof.Read(folder.FullName));
        }
        finally { folder.Delete(recursive: true); }
    }

    [Fact]
    public void IntegratedSnapshotThreeAndHistoricalSnapshotTwoRemainReadableButNotEquivalent()
    {
        string NewReport(int version) => Host.Replace("\"Seat\":0", $"\"Seat\":0,\"wireVersion\":3,\"snapshotProtocol\":{version}")
            .Replace("\"verified\":1150", "\"verified\":1150,\"reliable\":1150");
        var integrated=Read(NewReport(3));
        Assert.Equal(3,integrated.Snapshot);
        Assert.Equal(2,Read(NewReport(2)).Snapshot);
        Assert.False(new NetworkProof(integrated,Read(NewReport(2))).Match);
        Assert.Throws<InvalidDataException>(()=>Read(NewReport(3).Replace("\"wireVersion\":3","\"wireVersion\":2")));
    }

    [Fact]
    public void RoomOptionsStayWithinFriendRoomBounds()
    {
        Assert.Equal("--netplay --net-delay=2 --net-window=8 --net-transport=redundant",
            NetworkProof.RoomArguments(2, 8, true));
        Assert.Equal("--netplay --net-delay=8 --net-window=24 --net-transport=reliable",
            NetworkProof.RoomArguments(8, 24, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => NetworkProof.RoomArguments(9, 1, true));
        Assert.Throws<ArgumentOutOfRangeException>(() => NetworkProof.RoomArguments(0, 0, true));
    }
}
