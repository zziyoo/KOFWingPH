"""Validate a compiled real action against its authorized AIR and native imports."""
import hashlib
import json
from pathlib import Path
from pathlib import PurePosixPath
import re
import struct
import wave
import zipfile

from .action_profile import compile_action_profile,load_adapter_inputs
from .combat import archive_inputs,decode
from .state200 import read_sections


def source_sounds(archive_path,definition):
    with zipfile.ZipFile(archive_path) as archive:
        names={name.replace('\\','/').lower():name for name in archive.namelist()}
        definition_name=names[definition.replace('\\','/').lower()]
        files=next(s for s in read_sections(decode(archive.read(definition_name))) if s.title=='files')
        relative=files.one('sound').strip('"').replace('\\','/')
        path=PurePosixPath(definition_name.replace('\\','/')).parent/PurePosixPath(relative)
        if path.is_absolute() or '..' in path.parts:raise ValueError('unsafe source sound path')
        info=archive.getinfo(names[str(path).lower()])
        if info.file_size>128*1024*1024:raise ValueError('source SND exceeds budget')
        data=archive.read(info)
    if len(data)<24 or data[:12]!=b'ElecbyteSnd\x00':raise ValueError('invalid source SND header')
    count,offset=struct.unpack_from('<II',data,16)
    if count>65536:raise ValueError('source SND sample budget exceeded')
    found={};seen=set()
    for _ in range(count):
        if offset in seen or offset<24 or offset+16>len(data):raise ValueError('invalid source SND pointer')
        seen.add(offset)
        next_,size,group,index=struct.unpack_from('<IIii',data,offset)
        if size==0 or offset+16+size>len(data):raise ValueError('invalid source SND payload bounds')
        key=f'{group},{index}'
        if key in found:raise ValueError('duplicate source SND identity')
        found[key]=data[offset+16:offset+16+size];offset=next_
    return found


def verify_action_assets(generated, visual, project, source_action, provenance, *, archive_path):
    def read(path):return json.loads(path.read_text(encoding='utf-8-sig'))
    def digest(path):
        with path.open('rb') as stream:return hashlib.file_digest(stream,'sha256').hexdigest()
    manifest=read(visual/'manifest.json');binding=read(generated/'binding.json');report=read(generated/'import-report.json')
    fighter=read(generated/'fighter.json')
    if digest(archive_path)!=provenance['zipSha256']:raise ValueError('authorized source archive changed')
    inputs=report.get('adapterInputs',{})
    for name in inputs.values():
        path=Path(name) if Path(name).is_absolute() else project/name
        if digest(path)!=report['inputFingerprints'].get(name):raise ValueError('source adapter input changed')
    if set(inputs)!={'baselineFighter','baselineBinding','profile'}:raise ValueError('source adapter input provenance missing')
    def input_path(key):
        path=Path(inputs[key]);return path if path.is_absolute() else project/path
    policy,profile=load_adapter_inputs(input_path('baselineFighter'),input_path('baselineBinding'),input_path('profile'))
    sources,air,missing,actual_provenance=archive_inputs(archive_path,report['definition'])
    expected_fighter,expected_binding,expected_report=compile_action_profile(sources,air,policy,profile,
        report['entryState'],fighter['fighterId'],binding['visualId'])
    if missing or expected_report['gaps'] or expected_fighter!=fighter or expected_binding!=binding:
        raise ValueError('generated action/sound schedule differs from authorized source conversion')
    if report['zipSha256']!=provenance['zipSha256'] or manifest['sources'].get('zip_sha256')!=provenance['zipSha256']:
        raise ValueError('authorized source ZIP fingerprint mismatch')
    air_hashes=[h for name,h in provenance['memberSha256'].items() if name.lower().endswith('.air')]
    if len(air_hashes)!=1 or manifest['sources'].get('air_sha256')!=air_hashes[0]:
        raise ValueError('authorized source AIR fingerprint mismatch')
    if manifest.get('localcoord')!=320:raise ValueError('source coordinate scale requires another runtime adapter')
    action_id=report['sourceAnimation'];matches=[a for a in manifest['actions'] if a['action']==action_id]
    if len(matches)!=1 or source_action['action']!=action_id:raise ValueError('source animation identity mismatch')
    action=matches[0];keys=('group','image','x','y','time','flip')
    if [{k:f[k] for k in keys} for f in action['frames']]!=source_action['frames'] or action['collisions']!=source_action['collisions']:
        raise ValueError('manifest frames/collisions differ from original source AIR')
    payloads={}
    def native_import(path,label):
        if not path.is_file():raise ValueError('missing '+label+': '+str(path))
        meta=path.with_suffix(path.suffix+'.import')
        if not meta.is_file():raise ValueError('missing '+label+' native import')
        data=meta.read_text(encoding='utf-8-sig')
        targets=re.findall(r'^path(?:\.\w+)?="(res://[^"]+)"',data,re.M)
        if not targets:raise ValueError('missing '+label+' native import remap')
        for target in targets:
            resolved=(project/target[6:]).resolve()
            if not resolved.is_relative_to(project.resolve()) or not resolved.is_file():
                raise ValueError('missing '+label+' native import target: '+target)
        payloads[str(path)]=digest(path)
    for frame in action['frames']:
        index=frame.get('sprite_index')
        if not isinstance(index,int) or not 0<=index<len(manifest['sprites']):raise ValueError('invalid source sprite index')
        sprite=manifest['sprites'][index]
        if (sprite.get('group'),sprite.get('image'))!=(frame['group'],frame['image']):raise ValueError('source sprite identity mismatch')
        page=sprite['region']['page'];texture=visual/f'atlas-{page:03}.png'
        native_import(texture,'texture')
        with texture.open('rb') as stream:
            if stream.read(8)!=b'\x89PNG\r\n\x1a\n':raise ValueError('invalid PNG texture')
    sounds=[];native_sounds=source_sounds(archive_path,report['definition'])
    for move in fighter['moves']:
        clips=binding['moves'][move['moveId']]
        if any(binding['clips'][clip]['action']!=action_id for clip in clips.values()):raise ValueError('move sprite binding differs from source action')
        for sound in binding['moveSounds'].get(move['moveId'],[]):
            resource=sound['sound']
            if not resource.startswith('res://'):raise ValueError('sound must be a project resource')
            path=(project/resource[6:]).resolve()
            if not path.is_relative_to(project.resolve()):raise ValueError('sound escapes project')
            native_import(path,'sound')
            with wave.open(str(path),'rb') as wav:
                if wav.getnframes()==0 or wav.getframerate()==0:raise ValueError('empty source sound')
            payload=native_sounds.get(sound['original'])
            if payload is None or hashlib.sha256(payload).hexdigest()!=digest(path):
                raise ValueError('sound bytes differ from original authorized SND identity')
            sounds.append({'original':sound['original'],'tick':sound['tick'],'channel':sound.get('channel'),'path':resource,
                           'sha256':digest(path),'sourceSndSha256':hashlib.sha256(payload).hexdigest()})
    return {'status':'passed','sourceFrames':len(action['frames']),'sounds':len(sounds),
            'soundReferences':sounds,'payloadSha256':payloads,'manifestSha256':digest(visual/'manifest.json'),
            'generatedFiles':{name:digest(generated/name) for name in ('fighter.json','binding.json','import-report.json')}}
