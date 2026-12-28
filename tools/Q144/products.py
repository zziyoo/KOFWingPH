"""Rebuild the reviewed Q143 source product and its named command authority.
Only private derived JSON; nothing is installed or published.
"""
from pathlib import Path
import hashlib,sys
here=Path(__file__).resolve().parent
sys.path.insert(0,str(here.parent/'Q143'))
from check_queue import source
archive,engine,out=map(Path,sys.argv[1:])
out=out.resolve()
assert not out.exists() and not any(out.is_relative_to(x.resolve()) for x in (here.parents[1],archive.parent,engine))
detector,cmd=source(archive,engine)
pins=('85adfd537e0ddcaa002fc29ddac20d4ce37cc6384a6ad90c4ca7166356a6c0fe','16bd6ada2851c79eb8434b4196d2926f6e91c604de602cab3f96b567cf8385c5')
out.mkdir(mode=0o700)
for path,raw,pin in zip(('detector.json','command.json'),(detector,cmd),pins):
    assert hashlib.sha256(raw).hexdigest()==pin,'source product drift'
    target=out/path;target.write_bytes(raw);target.chmod(0o600)
    print(path,pin)
