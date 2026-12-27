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


def capture(root, a2=False):
    folder = root / "tests/BattleCore.Tests"
    out = folder / "DispatchSnapshotProbe.cs"
    original = (folder / (TEST + ".cs")).read_text("utf-8")
    source = original.split("    [Theory]", 1)[0]
    probe = PROBE
    if a2:
        # Execute A2's exact 3 x 37-frame corpus including its original assertions.
        name = "public void PriorE20CheckpointCorpusRemainsExact()"
        marker = "Assert.Equal(111,rows.Count);"
        if original.count(name) != 1 or original.count(marker) != 1:
            raise ValueError("Review the A2 probe boundary")
        method = original[original.index(name):]
        write = 'File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"../../../../../build/c2.txt"),rows);'
        probe = probe.rstrip()[:-1] + "    [Fact]\n    " + method.replace(marker, marker + write)
    with out.open("x", encoding="utf-8") as f:
        f.write(source.replace(TEST, "DispatchSnapshotProbe") + probe)
    try:
        subprocess.run(["dotnet", "test", str(folder), "-c", "Release", "-p:NuGetAudit=false",
                        "--filter", "FullyQualifiedName~DispatchSnapshotProbe"], cwd=root, check=True)
    finally:
        out.unlink()
    if a2:
        actual = (root / "build/c2.txt").read_text("ascii").encode("ascii")
        expected = (root / "docs/r19-e20-c2/checkpoints.sha256").read_bytes()
        if actual != expected or len(actual.splitlines()) != 111 or hashlib.sha256(actual).hexdigest() != (
                "93511bff5ea520fa94d9bb1075bab97c65b6c196baebaee1b9104ce0891887dd"):
            raise ValueError("A2 checkpoint series changed")
        print("111 A2 frames match")
    return "".join((root / "build" / f"e20-{seat}.txt").read_text("ascii") for seat in range(2))


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("root", type=Path)
    p.add_argument("--a2", action="store_true", help="also compare all 111 A2 checkpoints")
    args = p.parse_args()
    root = args.root.resolve()
    branch = subprocess.check_output(["git", "-C", root, "rev-parse", "--abbrev-ref", "HEAD"],
                                     text=True).strip()
    if branch == "main" or not (root / ".git").is_file():
        raise ValueError("Use a separate Git worktree")
    (root / "build").mkdir(exist_ok=True)
    digest = hashlib.sha256(capture(root, args.a2).encode("ascii")).hexdigest()
    print(digest)
    if digest != "05316d8ff6bc6c4aaf80a4b78443ddd7beb62f35defa82b385b0db111e5673dc":
        raise SystemExit("E20 checkpoint series changed")
