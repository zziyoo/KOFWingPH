"""Delay the Q314 self-authored ordinary HitDef; preserve its nonzero guard chip."""
import subprocess,sys,zipfile
from pathlib import Path
root=Path(__file__).resolve().parents[2]
out,base,engine=map(Path,sys.argv[1:])
out.mkdir(parents=True,exist_ok=True)
archive=out/'guard-chip.zip'
with zipfile.ZipFile(base) as src,zipfile.ZipFile(archive,'w') as dst:
    for item in src.infolist():
        raw=src.read(item)
        if item.filename=='actor.cns':
            old=b'type = HitDef\ntrigger1 = time = 0'
            assert raw.count(old)==3
            raw=raw.replace(old,b'type = HitDef\ntrigger1 = time = 5')
        dst.writestr(item,raw)
subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(archive.resolve()),
    '--policy',str(root/'tests/fixtures/generic-import/policy.json'),'--source-domain',str(root/'tests/fixtures/whole-import/domain.json'),
    '--fighter-id','GuardChipFixture','--visual-id','proof','--output',str((out/'products').resolve()),'--command-bank-engine',str(engine.resolve()),
    '--command-bank-common','--ordered-selection','--ordered-negative','--action-bank-engine',str(engine.resolve())],cwd=root/'tools/MugenImporter',check=True)
