"""Compile a closed, normalized two-root state graph. No roster writes or implicit fallbacks."""
import argparse
import json
from pathlib import Path
import re


def require(ok, msg):
    if not ok:
        raise ValueError(msg)


def fields(row, names):
    require(isinstance(row, dict) and set(row) == set(names.split()), "incomplete or extra fields: " + names)


def integer(n, lo=1, hi=1_000_000):
    require(type(n) is int and lo <= n <= hi, f"expected integer in [{lo}, {hi}]")
    return n


def label(s):
    require(isinstance(s, str) and re.fullmatch("[A-Za-z0-9_-]{1,48}", s), "bad local symbol")
    return s


def parse_pair(text):
    def obj(pairs):
        require(len(dict(pairs)) == len(pairs), "duplicate member")
        return dict(pairs)
    return json.loads(text, object_pairs_hook=obj)


def _bank(root, edge, gap):
    fields(root, "bank maxLife life defense entry states")
    states = root["states"]
    require(isinstance(states, dict) and len(states) == 7, "expected one closed seven-state bank")
    consumed = set()

    def take(name, kind, args=""):
        row = states.get(label(name))
        fields(row, "number type " + args)
        n = integer(row["number"], 0, 2_147_483_647)
        require(row["type"] == kind and n not in consumed, "wrong body kind or duplicate state")
        consumed.add(n)
        return row

    g = take(root["entry"], "HitDef", "attr hitId damage startup recovery range p1 p2")
    require(g["attr"] == "S,ST", "only the authored standing command throw")
    integer(g["damage"], 0, 0)
    a = take(g["p1"], "Issuer", "controllers")
    b = take(g["p2"], "Borrowed")
    ops = a["controllers"]
    require(isinstance(ops, list) and len(ops) == 3, "expected exactly three issuer operations")
    bind, pay, send = ops
    fields(bind, "type at time x y")
    fields(pay, "type at value kill pause")
    fields(send, "type at value")
    require([op["type"] for op in ops] == ["TargetBind", "TargetLifeAdd", "TargetState"],
            "unsupported effect or order")
    target_at = integer(send["at"], 1, 600)
    begin = integer(bind["at"], 0, target_at - 1)
    duration = integer(bind["time"], 1, target_at - begin)
    debit = integer(pay["at"], begin, target_at - 1)
    require(type(pay["kill"]) is bool, "kill must be explicit")
    t = take(send["value"], "SelfState", "at slot")
    # Export exactly one own-state landing symbol. The peer's SelfState
    # resolves against this export, never against the borrower's local IDs.
    exports = [k for k, v in states.items() if isinstance(v, dict) and v.get("type") == "Own"]
    require(len(exports) == 1, "missing or ambiguous own landing export")
    own = take(exports[0], "Own", "slot ticks rise ko")
    rise = take(own["rise"], "Rise", "ticks")
    ko = take(own["ko"], "KO")
    maximum = integer(root["maxLife"])
    return dict(
        Key=label(root["bank"]), MaxLife=maximum, Life=integer(root["life"], 1, maximum),
        Defense=integer(root["defense"], 1, 10000),
        Entry=dict(Number=g["number"], HitId=integer(g["hitId"], 0, 2_147_483_647),
                   Startup=integer(g["startup"], 1, 120), Recovery=integer(g["recovery"], 1, 120),
                   Range=integer(g["range"], gap, min(edge * 2, 200)), P1=a["number"], P2=b["number"]),
        Sequence=dict(Action=a["number"], Hold=b["number"],
                      Bind=dict(At=begin, Duration=duration, X=integer(bind["x"], gap, edge * 2),
                                Y=integer(bind["y"], 0, 300)),
                      Debit=dict(At=debit, Request=integer(pay["value"], -1_000_000, -1),
                                 Kill=pay["kill"], Pause=integer(pay["pause"], 0, 60)),
                      TargetAt=target_at, Target=t["number"]),
        Transfer=dict(Number=t["number"], ReturnAt=integer(t["at"], 1, 600), Slot=label(t["slot"])),
        Own=dict(Slot=label(own["slot"]), Landing=own["number"], Down=integer(own["ticks"], 1, 600),
                 Rise=rise["number"], RiseTicks=integer(rise["ticks"], 1, 600), KO=ko["number"]))


def compile_pair(source):
    fields(source, "format hidden round edge spawn gap roots")
    integer(source["format"], 1, 1)
    require(source["hidden"] is True, "only hidden sessions")
    roots = source["roots"]
    require(isinstance(roots, list) and len(roots) == 2, "two roots required")
    edge = integer(source["edge"], 32, 3000)
    spawn = integer(source["spawn"], 1, edge)
    gap = integer(source["gap"], 1, 2 * spawn)
    left, right = (_bank(bank, edge, gap) for bank in roots)
    require(left["Key"] != right["Key"], "duplicate bank")
    for issuer, receiver in ((left, right), (right, left)):
        require(issuer["Transfer"]["Slot"] == receiver["Own"]["Slot"], "unresolved peer SelfState")
    return dict(Format=1, Hidden=True, Round=integer(source["round"], 1, 2_147_483_647),
                Edge=edge, Spawn=spawn, Gap=gap, Left=left, Right=right)


def main():
    parser = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    routes = parser.add_mutually_exclusive_group()
    routes.add_argument("--root-throw-1500", action="store_true", help="compile the isolated, verified ZIP route")
    routes.add_argument("--root-throw-800", action="store_true", help="compile the isolated normal throw")
    parser.add_argument("--hidden", action="store_true", help="required for the ZIP route")
    args = parser.parse_args()
    if (args.root_throw_1500 or args.root_throw_800) != args.hidden:
        parser.error("ZIP conversion requires both a root throw route and --hidden")
    if args.root_throw_800:
        from .root_throw_normal import compile_throw
        pair = compile_throw(args.source, hidden=args.hidden, root_throw_800=args.root_throw_800)
    elif args.root_throw_1500:
        from .root_throw_real import compile_real
        pair = compile_real(args.source, hidden=args.hidden, root_throw_1500=args.root_throw_1500)
    else:
        pair = compile_pair(parse_pair(args.source.read_text(encoding="utf-8")))
    with args.output.open("x", encoding="utf-8", newline="\n") as f:
        json.dump(pair, f, indent=2)
        f.write("\n")


if __name__ == "__main__":
    main()
