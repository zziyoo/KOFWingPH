"""Resource closure and decoding for the unified whole-character entry."""
import hashlib
import json
import zipfile
from .__main__ import run as decode_assets
from .state200 import read_sections
from .combat import decode


def export(archive, output, sources, provenance, fighter, binding, report):
    if report['gaps'] or not fighter['moves'] or ('sourceObjectPlan' not in report and 'sourceNeutral' not in fighter):
        raise ValueError('resource export requires a closed source plan and actual root actions')
    # Decode *local* authored resources for a paired candidate only after the
    # unchanged source-reference gate passes. This is not a cross-roster link.
    paired=report.get('status')=='isolated-generated-requires-pair' and (
        ('targetStateDomain' in report['sourceObjectPlan'] and report.get('targetStatePairing')=='required-at-roster-load') or
        ('rootIdentity' in report['sourceObjectPlan'] and report.get('rootIdentityPairing')=='required-at-roster-load'))
    scope='intraArchiveDependencyClosed' if paired else 'dependencyClosed'
    if any(not c.get(scope,False) for c in report.get('objectComponents',{}).get('components',())):
        raise ValueError('object dependency or source resource references remain unclosed')
    if hashlib.sha256(archive.read_bytes()).hexdigest()!=provenance['zipSha256']:
        raise ValueError('archive changed before resource decode')
    selected=sources.act_selection
    products=report.get('objectBirthProducts',())
    sites=[r for r in report.get('sourceObjectPlan',{}).get('spawnRules',()) if 'birthPalette' in r]
    if sites or products:
        if (not selected or selected is not sources._archive_act or sources.sprite_source is not sources._archive_sprite or
                len(sites)!=len(products) or any(not p['birthDependencyClosed'] or p['rule'] not in sites for p in products)):
            raise ValueError('unproved independent birth dependencies')
        identity=dict(slot=selected.slot,actSha256=selected.receipt()['actSha256'],
                      sffSha256=hashlib.sha256(sources.sprite_source[1]).hexdigest())
        if any(r['birthPalette']!=identity for r in sites):
            raise ValueError('independent birth palette differs from the selected ACT or SFF')

    bootstrap=report.get('sourceObjectPlan',{}).get('rootPaletteBootstrap')
    if bootstrap is not None and (selected is None or selected.slot!=bootstrap['selectedAct'] or
            selected.receipt()['actSha256']!=bootstrap['actSha256'] or binding['visualId']!=bootstrap['visualId']):
        raise ValueError('isolated opening bootstrap lacks its exact selected ACT and visual identity')
    with zipfile.ZipFile(archive) as z:
        definition=provenance['definition']
        for section in read_sections(decode(z.read(definition))):
            if selected is None and section.title=='files' and any(k.startswith('pal') for k,v in section.entries):
                raise ValueError('whole component palette selection is not proved for external ACT declarations')
    sprite_source=sources.sprite_source
    if not sprite_source:raise ValueError('DEF has no unambiguous sprite source')
    air_name=next(name for key,name in provenance['dependencies'].items() if key=='anim')
    # Use the admitted DEF [Info] for both collision and visual scale. The
    # older standalone visual utility intentionally keeps its width heuristic.
    from .source_coordinates import coordinate_proof
    ownership=report.get('sourceDomain',{}).get('sourceObjects',{})
    strict_width=('sourceNeutral' in fighter or 'targetStateDomain' in report.get('sourceObjectPlan',{}) or
                  bool(ownership.get('attackStateObjects')))
    verified_width=coordinate_proof(sources.source_info).width if strict_width else None
    required=set()
    for name,clip in binding['clips'].items():
        # SpriteBinding.Parse admits both legacy integer and typed object clips.
        action=clip if type(clip) is int else clip.get('action') if isinstance(clip,dict) else None
        if type(action) is not int:
            raise ValueError('invalid sprite clip action for '+name)
        if action == 151 and name in ('air_guard', 'air_guard_hurt', binding.get('states', {}).get('AirBlockstun')):
            raise ValueError('AIR 151 is crouch guard, not an air_guard binding')
        required.add(action)
    air_selection=report.get('sourceAirSelection')
    selection_args={'proved_air_selection':air_selection} if air_selection is not None else {}
    # Authorize the narrow unused-key proof from the exact bound archive and
    # effective AIR; the visual decoder independently derives the same receipt.
    from .air import select_equivalent_air_blocks
    from .sff import read_sff,prove_unreferenced_first_keys
    with zipfile.ZipFile(archive) as z:
        effective_air=decode(z.read(air_name))
    if air_selection is not None:
        effective_air,actual_air=select_equivalent_air_blocks(effective_air)
        if actual_air!=air_selection:
            raise ValueError('resource AIR selection differs from source analysis')
    sff_selection=prove_unreferenced_first_keys(read_sff(sprite_source[1]),effective_air)
    if sff_selection is not None:
        selection_args['proved_sff_selection']=sff_selection
    decode_assets(archive,output,binding['visualId'],act='',sff_suffix=sprite_source[0],air_suffix=air_name,def_suffix=definition,
                  palette_policy='source-v1-selected' if selected else 'legacy',selected_act=selected,verified_width=verified_width,
                  **selection_args)
    manifest=json.loads((output/'manifest.json').read_text())
    if manifest.get('sourceAirSelection')!=air_selection:
        raise ValueError('resource AIR selection receipt differs from the source program')
    if manifest.get('sourceSffSelection')!=sff_selection:
        raise ValueError('resource SFF selection receipt differs from the source program')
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
    sound_hashes={}
    owned_sounds=[s for key,rows in binding.get('moveSounds',{}).items() if key.startswith('sourceObjectSound_') for s in rows]
    if owned_sounds:
        import io,wave
        from .action_assets import source_sounds
        original=source_sounds(archive,definition)
        for sound in owned_sounds:
            identity=sound['original'];payload=original.get(identity)
            if payload is None:raise ValueError('missing exact source object sound '+identity)
            group,index=identity.split(',');leaf=f'{group}-{index}.wav'
            if sound['sound']!=f"res://data/characters/{binding['visualId']}/sounds/{leaf}":
                raise ValueError('object sound resource must match its isolated generated package')
            with wave.open(io.BytesIO(payload),'rb') as wav:
                if not wav.getnframes() or wav.getcomptype()!='NONE':raise ValueError('invalid owned PCM object sound')
            (output/'sounds').mkdir(exist_ok=True);(output/'sounds'/leaf).write_bytes(payload)
            sound_hashes[identity]=hashlib.sha256(payload).hexdigest()
    files={f'page-{page}':hashlib.sha256((output/f'atlas-{page:03}.png').read_bytes()).hexdigest() for page in sorted(pages)}
    (output/'binding.json').write_text(json.dumps(binding,indent=2))
    receipt={'sourceArchiveSha256':provenance['zipSha256'],'sourceSffSha256':manifest['sources']['sff_sha256'],
             'actions':sorted(required),'resolvedFrameReferences':references,'decodedPages':len(pages),'pageSha256':files,
             'runtimeLoadedPages':0,'runtimeVerified':False}
    if sound_hashes:receipt['sourceObjectSounds']=sound_hashes
    if sff_selection is not None:receipt['sourceSffSelection']=sff_selection
    if selected is not None:
        if manifest['sources']['act_sha256']!=selected.receipt()['actSha256']:
            raise ValueError('decoded atlas ACT fingerprint does not match its selection')
        receipt['paletteSelection']=selected.receipt()
    report['resourceDelivery']=receipt
    (output/'resource-receipt.json').write_text(json.dumps(receipt,indent=2))
    return receipt
