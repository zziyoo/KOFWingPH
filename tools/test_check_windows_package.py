import hashlib
import json
import struct
import unittest

from check_windows_package import verify
from check_windows_super_sparks import HEADER, ROW, SPARKS


def pack(entries):
    payload=bytearray();directory=[]
    for name,value in entries.items():
        if not isinstance(value,bytes):value=json.dumps(value).encode()
        encoded=name.encode()+b'\0'
        directory.append(struct.pack('<I',len(encoded))+encoded+ROW.pack(len(payload),len(value),hashlib.md5(value).digest(),0))
        payload.extend(value)
    return HEADER.pack(b'GDPC',4,4,7,2,2,HEADER.size,HEADER.size+len(payload))+payload+struct.pack('<I',len(directory))+b''.join(directory)


def resources():
    entries={}
    for color in ('blue-violet','red','gold'):
        target=f'.godot/imported/{color}.png-fixture.ctex'
        entries[f'{SPARKS}/{color}.png.import']=f'path="res://{target}"\n'.encode()
        entries[target]=b'GST2fixture'
    entries['data/roster.json']={'characters':[{'fighterId':'Fixture','fighterPath':'res://data/characters/fixture/fighter.json','visualId':'fixture','hidden':False}]}
    entries['data/characters/fixture/fighter.json']={'fighterId':'Fixture','moves':[{'moveId':'punch'}]}
    entries['data/presentation/Fixture.json']={'fighterId':'Fixture','visualId':'fixture'}
    entries['data/characters/fixture/binding.json']={'visualId':'fixture','clips':{'punch':{'action':200}},
        'moves':{'punch':{phase:'punch' for phase in ('Startup','Active','Recovery')}},
        'moveSounds':{'punch':[{'sound':'res://data/characters/fixture/sounds/hit.wav'}]}}
    entries['data/characters/fixture/manifest.json']={'sprites':[{'region':{'page':0}}], 'actions':[{'action':200,'frames':[{'group':0,'image':0,'sprite_index':0}]}]}
    entries['data/characters/fixture/atlas-000.png.import']=b'path="res://.godot/imported/atlas.ctex"\n'
    entries['.godot/imported/atlas.ctex']=b'GST2fixture-atlas'
    entries['data/characters/fixture/sounds/hit.wav']=b'RIFFfixture'
    return entries


class PackageCheckTests(unittest.TestCase):
    def test_complete_resource_closure_passes(self):
        report=verify(pack(resources()))
        self.assertEqual('passed',report['superSparks'])
        self.assertEqual(1,report['profiles']['Fixture']['moves'])

    def test_missing_private_flash_fails(self):
        entries=resources();del entries[f'{SPARKS}/gold.png.import']
        with self.assertRaisesRegex(ValueError,'gold'):verify(pack(entries))

    def test_missing_imported_texture_fails(self):
        entries=resources();del entries['.godot/imported/atlas.ctex']
        with self.assertRaisesRegex(ValueError,'atlas.ctex'):verify(pack(entries))

    def test_missing_sound_fails(self):
        entries=resources();del entries['data/characters/fixture/sounds/hit.wav']
        with self.assertRaisesRegex(ValueError,'hit.wav'):verify(pack(entries))

    def test_bound_missing_air_fails(self):
        entries=resources();entries['data/characters/fixture/binding.json']['clips']['punch']['action']=201
        with self.assertRaisesRegex(ValueError,'AIR 201'):verify(pack(entries))

    def test_bound_positive_missing_sprite_fails(self):
        entries=resources();entries['data/characters/fixture/manifest.json']['actions'][0]['frames'][0]['sprite_index']=None
        with self.assertRaisesRegex(ValueError,'missing sprite'):verify(pack(entries))

    def test_missing_move_binding_cannot_silently_fall_back(self):
        entries=resources();entries['data/characters/fixture/binding.json']['moves']={}
        with self.assertRaisesRegex(ValueError,'incomplete animation binding'):verify(pack(entries))

    def test_wrong_presentation_mapping_fails(self):
        entries=resources();entries['data/presentation/Fixture.json']['visualId']='another-character'
        with self.assertRaisesRegex(ValueError,'presentation mapping'):verify(pack(entries))

    def test_unreferenced_source_air_is_not_a_runtime_requirement(self):
        entries=resources();entries['data/characters/fixture/manifest.json']['actions'].append({'action':999,'frames':[{'group':5,'image':1,'sprite_index':None}]})
        verify(pack(entries))

    def test_corrupt_payload_fails_even_if_unreferenced(self):
        entries=resources();entries['unused-resource']=b'UNUSED-ORIGINAL'
        data=pack(entries).replace(b'UNUSED-ORIGINAL',b'UNUSED-CORRUPT!')
        with self.assertRaisesRegex(ValueError,'corrupt'):verify(data)


if __name__=='__main__':unittest.main()
