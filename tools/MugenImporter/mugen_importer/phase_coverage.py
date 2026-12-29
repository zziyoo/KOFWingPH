"""Conservative source-state receipts for the unified (not legacy) importer.

A generated local product is never itself proof of dependency closure or play.
These receipts refer to distinct source numbers in their own role, not cases.
"""
from collections import defaultdict


def record(report):
    c=report["coverage"]
    def group(root=(), obj=()):
        return {"root":sorted(set(root)), "object":sorted(set(obj))}
    local=group(c["generated"],c.get("objectGenerated",()))
    linked=group(c["linked"] if report.get("targetStatePairing") or report.get("rootIdentityPairing") else report["installedInFighter"],c.get("objectDependencyClosed",()))
    root_issues=defaultdict(set)
    for gap in report["gaps"]:
        if "state" in gap:root_issues[gap["state"]].add(gap.get("field"))
    # Count a state if it has a demonstrated upstream/route/namespace blocker;
    # intrinsic body failures alone are not evidence of upstream obstruction.
    blocked_roots={n for n,issues in root_issues.items() if issues & {"entry","dependency","link","variable"}}
    blocked_objects=set(report.get("unresolvedObjectCreators",()))
    semantics=[row["state"] for row in report["states"] if row.get("localSemantics") or row["generated"]]
    report["phaseCoverage"]={
        "schemaVersion":1,
        "parsed":group(c["parsed"], c.get("objectParsed",())),
        "localSemantics":group(semantics,local["object"]),
        "locallyGenerated":local,
        "dependencyClosed":group(c["dependencyClosed"], c.get("objectDependencyClosed",())),
        "finalLinked":linked,
        "coreVerified":group(c.get("coreVerified",())),
        "windowsVerified":group(c.get("windowsVerified",())),
        "blockedUpstream":group((set(local["root"])|blocked_roots)-set(linked["root"]),
                                (set(local["object"])|blocked_objects)-set(linked["object"])),
    }
