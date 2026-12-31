"""Explicit two-source partial bound-capture compilation, never battle admission."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
from tempfile import TemporaryDirectory
import json
import sys

from .admitted_route import ROOT,TOOLS,ENGINE,archive_digest,_load

PROFILE='kyo-rugal-bound-capture'
KYO='f86f6b65b8d63a41f2939f02d92244c64c83dd8d991a5b8c1115a5a685adbbeb'
RUGAL='1b5ba6c1281bb735c9a939be18cc5f79e7964c0a4ac9ba4981a3c34b3a19a390'
BODY='82a9757a0c9413402898f9f7de08ce9757ac344e00f44f59b1485e35f5098d93'
CAPTURE='6b5a9f0dd1e4aceb2def515c9569b4d88a97b4de7850ae616418cb6aae02e6cc'
FALL='b8e556e647582743370a7ba3d7c24e80dac753337a6362b76dd0628b2b142644'
ENTRY='39c39f9bf3e387e512a90ec93398afb92297731491d291f9c49115a027f82001'
GUARD='cf3ed68c890b6a4c0e13b234044cddb21c498295909cd55ef25b0c23292a046b'

def partial_profiles(issuer,receiver):
    if (issuer,receiver)!=(KYO,RUGAL):return []
    return [dict(profile=PROFILE,entry=1410,issuerState=1415,borrowedState=1420,
        proofStage='Q288',verifiedPartialCapture=True,wholeRoleCertified=False,battleAdmitted=False,
        verifiedOwnedFallStage='Q289',verifiedPhysicalEntryStage='Q290',verifiedGuardEntryStage='Q291',runtimeHost='bound-physical-session-v4',scope='controlled neutral entry with capture/wake or standing guard/throw immunity/return; not a general mixed battle admission')]

def compile_package(issuer,receiver,engine,output,states,include_fall=False,include_entry=False,include_guard=False):
    if include_guard:include_entry=True
    if include_entry:include_fall=True
    issuer,receiver,engine,output=map(lambda p:Path(p).resolve(),(issuer,receiver,engine,output))
    if output.exists() or output.is_relative_to(ROOT):raise ValueError('fresh private capture directory required')
    identity=(archive_digest(issuer),archive_digest(receiver))
    old_path=sys.path[:]
    try:
        c=_load('_bound_capture_compiler',TOOLS/'Q288/capture_schedule.py')
        c.check_engine(engine)
        a,b=c.load(issuer,engine),c.load(receiver,engine)
        if (a.archive,b.archive)!=identity:raise ValueError('capture source changed during compilation')
        body=c.canonical(c.compile_body(a,b,states[2]))
        capture=c.canonical(c.compile_capture(a,b,*states))
        if include_fall:
            f=_load("_bound_fall_compiler",TOOLS/"Q289/fall.py")
            fall=f.canonical(f.compile_fall(a,b,engine,*states))
        if include_entry:
            if tuple(states)!=(1410,1415,1420):raise ValueError('unproved physical entry route')
            e=_load("_bound_entry_compiler",TOOLS/"Q290/entry.py")
            entry=e.canonical(e.compile_entry(a,b))
        if include_guard:
            g=_load("_bound_guard_compiler",TOOLS/"Q291/guard.py")
            guard=g.canonical(g.compile_guard(a,b,engine))
    finally:sys.path[:]=old_path
    pins={'body.json':sha256(body).hexdigest(),'capture.json':sha256(capture).hexdigest()}
    verified=(identity==(KYO,RUGAL) and tuple(states)==(1410,1415,1420) and pins=={'body.json':BODY,'capture.json':CAPTURE})
    manifest=dict(schema='source-partial-capture-v1',archives=dict(issuer=identity[0],receiver=identity[1]),
        engine=ENGINE,states=list(states),products=pins,verifiedCapture=verified,battleAdmitted=False,wholeRole=False,formalRoster=False,
        scope='post-contact source body only; common hit-reaction and physical-command authority not included')
    products={'body.json':body,'capture.json':capture}
    if include_fall:
        products['fall.json']=fall
        pins['fall.json']=sha256(fall).hexdigest()
        manifest.update(schema='source-partial-capture-v2',verifiedOwnedFall=verified and pins['fall.json']==FALL,
            scope='post-contact capture, ordinary hit interruption and living owned wake; physical-command authority not included')
    if include_entry:
        products['entry.json']=entry
        pins['entry.json']=sha256(entry).hexdigest()
        manifest.update(schema='source-partial-capture-v3',verifiedPhysicalEntry=manifest['verifiedOwnedFall'] and pins['entry.json']==ENTRY,
            scope='controlled neutral physical command and two contacts joined to source-owned capture and wake; no guard, alternate cancel or whole-role admission')
    if include_guard:
        products['guard.json']=guard
        pins['guard.json']=sha256(guard).hexdigest()
        manifest.update(schema='source-partial-capture-v4',verifiedStandingGuard=manifest['verifiedPhysicalEntry'] and pins['guard.json']==GUARD,
            scope='controlled neutral physical command with capture/wake or standing guard/throw immunity/return; not arbitrary combat or whole-role admission')
    raw=json.dumps(manifest,ensure_ascii=True,sort_keys=True,separators=(',',':')).encode()
    output.parent.mkdir(parents=True,exist_ok=True)
    with TemporaryDirectory(prefix='.capture-',dir=output.parent) as temp:
        stage=Path(temp)/'package';stage.mkdir(mode=0o700)
        for name,data in {'manifest.json':raw,**products}.items():(stage/name).write_bytes(data)
        if output.exists():raise ValueError('capture output already exists')
        stage.rename(output)
    return manifest,sha256(raw).hexdigest()

def main():
    p=ArgumentParser(description=__doc__)
    p.add_argument('zip_path',type=Path);p.add_argument('output',type=Path)
    p.add_argument('--receiver-archive',type=Path,required=True);p.add_argument('--engine',type=Path,required=True)
    p.add_argument('--bound-capture',type=int,nargs=3,metavar=('ENTRY','ISSUER_STATE','BORROWED_STATE'),required=True)
    p.add_argument("--include-fall",action="store_true",help="compile the bounded living receiver-owned fall and wake product")
    p.add_argument("--include-entry",action="store_true",help="include controlled physical neutral command, two contacts and owned fall")
    p.add_argument("--include-guard",action="store_true",help="include standing guard/throw immunity and return in the physical-entry package")
    a=p.parse_args()
    try:manifest,digest=compile_package(a.zip_path,a.receiver_archive,a.engine,a.output,a.bound_capture,a.include_fall,a.include_entry,a.include_guard)
    except (ValueError,KeyError,OSError) as error:p.exit(1,'Bound capture refused: '+str(error)+'\n')
    print('Partial capture package',digest,'verifiedCapture='+str(manifest['verifiedCapture']).lower(),'battleAdmitted=false')
