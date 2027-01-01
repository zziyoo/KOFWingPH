"""Rebuild private action banks from the exact archived inputs, preserving linked products."""
import hashlib
import json
from pathlib import Path
import shutil
import sys
from mugen_importer.action_bank import compile_bank, encode

archives, engine, baseline, output = map(lambda p: Path(p).resolve(), sys.argv[1:])
files = {
    hashlib.sha256(p.read_bytes()).hexdigest(): p
    for p in archives.glob('*.zip')
}
for seat in range(5):
    src = baseline / 'banks' / str(seat)
    dst = output / 'banks' / str(seat)
    original = json.loads((src / 'source-action-bank.json').read_bytes())
    archive = files[original['archive']]
    bank = compile_bank(archive, engine, original['definition'])
    assert bank['archive'] == original['archive']
    assert bank['definition'] == original['definition']
    assert bank['engineFiles'] == original['engineFiles']
    wire = encode(bank)
    manifest = json.loads((src / 'source-unified-root.json').read_bytes())
    manifest['products']['source-action-bank.json'] = hashlib.sha256(wire).hexdigest()
    dst.mkdir(parents=True, exist_ok=True)
    for name in ['source-command-bank.json', 'source-ordered-selection.json', 'source-ordered-negative.json']:
        shutil.copyfile(src / name, dst / name)
    (dst / 'source-action-bank.json').write_bytes(wire)
    (dst / 'source-unified-root.json').write_text(json.dumps(manifest, separators=(',', ':')), encoding='utf8')
    old = sum(c['barrier'] is not None for s in original['states'] for c in s['controllers'] if c['kind']=='playerpush')
    new = sum(c['barrier'] is not None for s in bank['states'] for c in s['controllers'] if c['kind']=='playerpush')
    print(f'seat {seat}: PlayerPush barriers {old} -> {new}', flush=True)
