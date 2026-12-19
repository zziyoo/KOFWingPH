"""Resource closure and decoding for the unified whole-character entry."""
import hashlib
import json
import zipfile
from .__main__ import run as decode_assets
from .state200 import read_sections
from .combat import decode


def export(archive, output, sources, provenance, fighter, binding, report):
    if report['gaps'] or not fighter['moves'] or 'sourceObjectPlan' not in report:
        raise ValueError('resource export requires a closed source plan and actual root actions')
    if any(not c['dependencyClosed'] for c in report.get('objectComponents',{}).get('components',())):
        raise ValueError('object dependency or source resource references remain unclosed')
    if hashlib.sha256(archive.read_bytes()).hexdigest()!=provenance['zipSha256']:
        raise ValueError('archive changed before resource decode')
    selected=sources.act_selection
    with zipfile.ZipFile(archive) as z:
        definition=provenance['definition']
        for section in read_sections(decode(z.read(definition))):
            if selected is None and section.title=='files' and any(k.startswith('pal') for k,v in section.entries):
                raise ValueError('whole component palette selection is not proved for external ACT declarations')
    sprite_source=sources.sprite_source
    if not sprite_source:raise ValueError('DEF has no unambiguous sprite source')
    air_name=next(name for key,name in provenance['dependencies'].items() if key=='anim')
    decode_assets(archive,output,binding['visualId'],act='',sff_suffix=sprite_source[0],air_suffix=air_name,def_suffix=definition,
                  palette_policy='source-v1-selected' if selected else 'legacy',selected_act=selected)
    manifest=json.loads((output/'manifest.json').read_text())
    required={clip['action'] for clip in binding['clips'].values()}
    actions={a['action']:a for a in manifest['actions']}
    sprites=manifest['sprites'];references=0;pages=set()
    for action in required:
        if action not in actions:raise ValueError('missing resource action '+str(action))
        for frame in actions[action]['frames']:
            if frame['group']<0 or frame['image']<0:continue
            references+=1
            i=frame['sprite_index']
            if i is None or not 0<=i<len(sprites) or (sprites[i]['group'],sprites[i]['image'])!=(frame['group'],frame['image']):
                raise ValueError('unresolved real sprite reference in action '+str(action))
            if sum((s['group'],s['image'])==(frame['group'],frame['image']) for s in sprites)!=1:
                raise ValueError('ambiguous real sprite identity')
            pages.add(sprites[i]['region']['page'])
    if manifest['diagnostics']:raise ValueError('source resource diagnostics remain unresolved')
    files={f'page-{page}':hashlib.sha256((output/f'atlas-{page:03}.png').read_bytes()).hexdigest() for page in sorted(pages)}
    (output/'binding.json').write_text(json.dumps(binding,indent=2))
    receipt={'sourceArchiveSha256':provenance['zipSha256'],'sourceSffSha256':manifest['sources']['sff_sha256'],
             'actions':sorted(required),'resolvedFrameReferences':references,'decodedPages':len(pages),'pageSha256':files,
             'runtimeLoadedPages':0,'runtimeVerified':False}
    if selected is not None:
        if manifest['sources']['act_sha256']!=selected.receipt()['actSha256']:
            raise ValueError('decoded atlas ACT fingerprint does not match its selection')
        receipt['paletteSelection']=selected.receipt()
    report['resourceDelivery']=receipt
    (output/'resource-receipt.json').write_text(json.dumps(receipt,indent=2))
    return receipt
