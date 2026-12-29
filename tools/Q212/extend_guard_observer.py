"""Observe real guard-distance/basic-action inputs in isolated native copies."""
import hashlib,sys
from pathlib import Path
OLD='baa715e0bfddb0113a8245a59bbd951d6d8ebaa3cc445ac166c68028319925a2'
NEW='0ef947e5a7d415fa015264780b268ee659cae20d756ff0bdd07aa59bc3492696'
needle=b'r["v12"], r["attr"], r["atktmp"]'
insert=b'r["q212GuardFacts"] = []any{c.inguarddist,c.prevNoStandGuard,c.keyctrl[0],c.asf(ASF_nohardcodedkeys),c.asf(ASF_nojump),c.asf(ASF_nocrouch),c.asf(ASF_nostand),c.asf(ASF_nowalk),c.cmd[0].Buffer.Ub}\n\t'
p=Path(sys.argv[1]);b=p.read_bytes()
if hashlib.sha256(b).hexdigest()!=OLD or b.count(needle)!=1:raise ValueError('Unreviewed prior observer')
v=b.replace(needle,insert+needle,1)
if hashlib.sha256(v).hexdigest()!=NEW:raise ValueError('Unexpected observer-only patch')
p.write_bytes(v);print(NEW)
