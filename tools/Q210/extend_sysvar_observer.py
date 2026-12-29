"""Add read-only native system-variable observation to the exact Q198 observer.

Use only on a fresh private copy of the original engine; never modify the
previous proof's observer or game state. The projection strips the new field
and checks every original observation for equality.
"""
import hashlib,sys
from pathlib import Path
OLD='baa715e0bfddb0113a8245a59bbd951d6d8ebaa3cc445ac166c68028319925a2'
NEW='7eb6e8061cca3031ae9646f136027b5173768d72e854305d709e887d87250215'
needle=b'r["v12"], r["attr"], r["atktmp"]'
insert=b'r["q210SysVars"] = [3]int32{c.cnssysvar[0],c.cnssysvar[1],c.cnssysvar[2]}\n\t'
p=Path(sys.argv[1]);b=p.read_bytes()
if hashlib.sha256(b).hexdigest()!=OLD or b.count(needle)!=1:raise ValueError('Unreviewed prior observer')
v=b.replace(needle,insert+needle,1)
if hashlib.sha256(v).hexdigest()!=NEW:raise ValueError('Unexpected observer-only patch')
p.write_bytes(v);print(NEW)
