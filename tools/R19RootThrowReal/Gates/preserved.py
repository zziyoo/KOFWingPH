"""Read archived inputs only. Rerun existing checks without recording new baselines."""
import hashlib
import json
from pathlib import Path
import subprocess
import sys

from gate_paths import check_location

TREE = Path.cwd()
TOOL = Path("tools/R19RootThrowImport")
DOCS = Path("docs/r19-root-throw-import")
sys.path.insert(0, str(TREE / TOOL / "Gates"))
from legacy import check_logs, fingerprint, inputs, profile_digest, read, replay, require


def run(old, out):
    require(TREE.name in ("base", "live") and out.name == TREE.name, "unexpected checkout")
    out.mkdir(parents=True, exist_ok=True)
    profile = profile_digest(TREE)
    native, published, cases, f3 = inputs(TREE, old)
    archive = {p.relative_to(old).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
               for folder in ("final38", "final-checkpoints") for p in (old / folder).glob("*.jsonl")}
    require(fingerprint(archive) == read(DOCS / "legacy.json")["oldLogs"]["sha256OfNamedDigests"],
            "wrong F3/F4 archive")
    replay(TREE, old)
    check_logs(old / TREE.name, cases, f3)

    linked = out / "linked.json"
    subprocess.run([sys.executable, "-m", "mugen_importer.root_throw", TOOL / "fixtures/pair.json", linked],
                   check=True)
    require(linked.read_text(encoding="utf-8") == (TOOL / "fixtures/linked.json").read_text(encoding="utf-8"),
            "F5 compiled fixture changed")
    f5 = read(DOCS / "sessions.json")
    require(f5 == read(old / "paired/sessions.json"), "wrong F5 archive")
    names = {row["name"] for row in f5["matches"]}
    require(len(names) == 10 and names == {p.stem for p in (old / "paired").glob("*.jsonl")}, "wrong F5 cases")
    with (out / "f5.log").open("w", encoding="utf-8") as log:
        subprocess.run(["dotnet", "run", "--project", TOOL / "Replay", "-c", "Release", "--", "verify",
                        linked, DOCS / "site.json", old / "paired"], stdout=log, stderr=subprocess.STDOUT, check=True)
    print((out / "f5.log").read_text(encoding="utf-8").splitlines()[-1], flush=True)
    result = {
        "profileSetSha256": profile,
        "F4Published": {"engine": native["engine"], "matches": len(cases), "plain": native["frames"],
                        "normalizedRestore": native["restoredFrames"]},
        "F4Verify": {"matches": len(cases), "ticks": published["count"],
                     "executionTicks": published["compared"], "sessionDigestsSha256": fingerprint(published)},
        "F3VerifyAndLegacy": {"matches": len(f3), "ticksEach": sum(f3.values()),
                              "F3AndF4LogSetSha256": fingerprint(archive)},
        "F5Verify": {"matches": len(names), "sessionDigestsSha256": fingerprint(f5),
                     **{k: sum(row[k] for row in f5["matches"]) for k in ("frames", "hits", "payments", "releases")}},
    }
    (out / "preserved.json").write_bytes((json.dumps(result, indent=2) + "\n").encode())


if __name__ == "__main__":
    run(check_location(sys.argv[1], "old"), check_location(sys.argv[2], "out/gates/" + TREE.name))
