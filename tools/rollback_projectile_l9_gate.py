"""Compare traced Release TRX files against the exact projectile payment parent."""
import argparse
from hashlib import sha256
from pathlib import Path

from GodotUiAcceptance.projectile_peers import NKMR_SHA256
from rollback_contact_gate import check_tests
from rollback_l3_summary import require
from rollback_removal_gate import CONTACT, owner_counts, read

PARENT_RECEIPTS = "55c26fcc56cce9d2e9a70ef90b2e22686df89441e1e5cec9e3ea17a81784a9e5"
TERMINAL = "NewKOF.BattleCore.Tests.DuelTerminalTests."


def compare(parent, candidate):
    before, old = read(parent)
    after, new = read(candidate)
    original = "\n".join(k + "\n" + old[k] for k in sorted(old)) + "\n"
    require(before.total() == 1078 and sha256(original.encode("ascii")).hexdigest() == PARENT_RECEIPTS,
            "Expected the traced 7339ca99 projectile suite")
    require(not before - after, f"Lost tests: {before - after}")
    require(len([k for k in after if k.startswith(TERMINAL)]) == 13, "Missing L9 terminal tests")
    check_tests(parent, candidate, projectiles=True)
    owner_counts(after, new)
    expected = old.copy()
    for seat, last in enumerate(("076E2AD1027CE859", "5B9DA778C1032BAE")):
        # In each 20-frame knockout both peers request F18..19.
        # No other field in the historical receipts may drift.
        key = CONTACT + f'RemovalAfterLateInputsMatchesIndependentRecording(path: "points", caster: {seat})'
        counts = "requests=2 copies=32"
        require(old[key].count(counts) == 2, "Expected two full-batch-only receipts")
        expected[key] = old[key].replace(counts, "requests=4 copies=36")
        key = CONTACT + f"ConfirmedEndingAndReturnShareOneSealedMatch(caster: {seat})"
        pin = NKMR_SHA256[f"mixed-p{seat+1}"]
        expected[key] = "\n".join([
            *(f"R{r} P{seat+1} last=127 hash={last} rollbacks=3 replayed=24 requests=4 copies=64" for r in (1, 2)),
            f"joint P{seat+1} frames=256 events=30 pictures=18 sha256={pin}"
        ])
    require(expected.keys() == new.keys(), f"Receipt set changed: {expected.keys() ^ new.keys()}")
    for key, trace in expected.items():
        require(new[key] == trace, f"Receipt mismatch: {key}")
    print(f"PASS {before.total()} old tests, {after.total()} joint tests, 20 unchanged and 2 new NKMR digests")


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("parent", type=Path)
    p.add_argument("candidate", type=Path)
    args = p.parse_args()
    compare(args.parent, args.candidate)
