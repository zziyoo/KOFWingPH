"""Prepare isolated visual assets from the exact archive already compiled into a root bank.
Do not publish resulting files: they contain the user's source assets."""
import argparse, hashlib, json, zipfile
from pathlib import Path, PurePosixPath
from mugen_importer.__main__ import run
from mugen_importer.combat import decode
from mugen_importer.state200 import read_sections
from mugen_importer.act_selection import select_act
from mugen_importer.sff import read_sff, prove_unreferenced_first_keys
from mugen_importer.air import select_equivalent_air_blocks

def prepare(archive, product, output):
    report=json.loads((product/'import-report.json').read_text())
    if hashlib.sha256(archive.read_bytes()).hexdigest()!=report['zipSha256']:
        raise ValueError('archive differs from compiled source')
    with zipfile.ZipFile(archive) as z:
        members={i.filename.replace('\\','/').lower():i for i in z.infolist() if not i.is_dir()}
        definition=members[report['definition'].lower()]
        sections=read_sections(decode(z.read(definition)))
        fields={k:v for s in sections if s.title=='files' for k,v in s.entries}
        ref=PurePosixPath(fields['sprite'].strip('"').replace('\\','/'))
        if ref.is_absolute() or '..' in ref.parts: raise ValueError('unsafe sprite reference')
        sprite=members[str(PurePosixPath(definition.filename).parent/ref).lower()]
        air=report['dependencies']['anim']
        selected=None
        if any(k.startswith('pal') for k in fields):
            try: selected=select_act(z,members,definition,sections,'def-default',[])
            except ValueError:
                if 'pal1' in fields: selected=select_act(z,members,definition,sections,'1',[])
                else: raise
        text=decode(z.read(air))
        air_proof=report.get('sourceAirSelection')
        if air_proof:
            text,proof=select_equivalent_air_blocks(text)
            if proof!=air_proof: raise ValueError('AIR proof mismatch')
        sff_proof=prove_unreferenced_first_keys(read_sff(z.read(sprite)),text)
    run(archive,output,'candidate',act='',sff_suffix=sprite.filename,air_suffix=air,def_suffix=definition.filename,
        palette_policy='source-v1-selected' if selected else 'legacy',selected_act=selected,verified_width=320,
        proved_air_selection=air_proof,proved_sff_selection=sff_proof)

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('archive',type=Path);p.add_argument('product',type=Path);p.add_argument('output',type=Path)
    a=p.parse_args();prepare(a.archive,a.product,a.output)
