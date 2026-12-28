"""Verify pinned native wake/target expiration anchors used by the quiet tail."""
import argparse,hashlib
from pathlib import Path

def verify(engine:Path):
    files={"src/char.go":"57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed","data/common1.cns.zss":"d801465c831877ce8c8833a30ab500307501599a88b9abbf662b95d25f6341d0"}
    texts={}
    for file,digest in files.items():
        raw=(engine/file).read_bytes()
        if hashlib.sha256(raw).hexdigest()!=digest:raise ValueError("native source pin: "+file)
        texts[file]=raw.decode()
    char=texts["src/char.go"];common=texts["data/common1.cns.zss"]
    checks=[
        ("wake body",common,"[StateDef 5120; type: L; movetype: I; physics: N;]"),
        ("throw protection",common,"notHitBy{value: , NT,ST,HT; time: 12}"),
        ("second-slot protection",common,"notHitBy{value2: SCA; time: 3}"),
        ("native timer tick",char,"if c.hitby[i].time > 0 {\n\t\t\t\t\tc.hitby[i].time--"),
        ("native timer clear",char,"if c.hitby[i].time == 0 {\n\t\t\t\t\t\tc.hitby[i].clear()"),
        ("target expiry",char,"if t.ss.moveType != MT_H && !t.stchtmp {"),
        ("ordinary idle target drop",char,"\n\tc.dropTargets()"),
    ]
    for label,c,anchor in checks:
        if anchor not in c:raise ValueError("missing "+label)
    print(f"Native source pins {len(files)}, wake/target anchors {len(checks)}")
if __name__=="__main__":
    parser=argparse.ArgumentParser();parser.add_argument("--engine",required=True,type=Path)
    verify(parser.parse_args().engine)
