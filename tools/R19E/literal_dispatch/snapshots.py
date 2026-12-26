"""Exercise the exact E20 test fixture in a clean disposable worktree; emit hashes only."""
from pathlib import Path
import argparse
import hashlib
import subprocess

TEST = "R19E20InheritedAnimationTests"
PROBE = """
    [Theory][InlineData(0)][InlineData(1)]
    public void SnapshotSeries(int seat) {
        var (roster, plan) = Roster();
        var sim = new BattleSimulation(roster, new StageDefinition(-640,640,0,1),
            playRoundEndOutro:true, sourceObjects:plan);
        var s = Initial(seat);
        var hashes = new List<string>();
        for(int t=0;t<32;t++){
            var press = t==14 ? InputBits.HeavyPunch : InputBits.None;
            s=Step(sim,s,seat==0?press:0,seat==1?press:0);
            hashes.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(BattleCheckpoint.Write(s))));
        }
        Assert.Equal(2, s.Fighters.Count);
        File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"../../../../../build/e20-"+seat+".txt"),hashes);
    }
}
"""


def capture(root):
    folder = root / "tests/BattleCore.Tests"
    out = folder / "DispatchSnapshotProbe.cs"
    source = (folder / (TEST + ".cs")).read_text("utf-8").split("    [Theory]", 1)[0]
    with out.open("x", encoding="utf-8") as f:
        f.write(source.replace(TEST, "DispatchSnapshotProbe") + PROBE)
    try:
        subprocess.run(["dotnet", "test", str(folder), "-c", "Release", "-p:NuGetAudit=false",
                        "--filter", "FullyQualifiedName~DispatchSnapshotProbe"], cwd=root, check=True)
    finally:
        out.unlink()
    return "".join((root / "build" / f"e20-{seat}.txt").read_text("ascii") for seat in range(2))


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("root", type=Path)
    args = p.parse_args()
    root = args.root.resolve()
    branch = subprocess.check_output(["git", "-C", root, "rev-parse", "--abbrev-ref", "HEAD"],
                                     text=True).strip()
    if branch == "main" or not (root / ".git").is_file():
        raise ValueError("Use a separate Git worktree")
    digest = hashlib.sha256(capture(root).encode("ascii")).hexdigest()
    print(digest)
    if digest != "05316d8ff6bc6c4aaf80a4b78443ddd7beb62f35defa82b385b0db111e5673dc":
        raise SystemExit("E20 checkpoint series changed")
