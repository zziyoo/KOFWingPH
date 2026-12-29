"""Exercise the exact F31–F33 isolated duel presentation on Linux Godot Mono headless.

The receipt proves resource load, sprite application, authored AIR element order
and retirement, not GPU pixels or a Windows build. Run from a scratch checkout
after a normal Debug build and resource import using the exact SDK/engine.
"""
import argparse
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import uuid

from winner_outro_acceptance import ROOT, generate
from windows_object_acceptance import OwnedLeaves, rows, sha, write


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--godot',type=Path,required=True)
    parser.add_argument('--out',type=Path,required=True)
    variant=parser.add_mutually_exclusive_group()
    variant.add_argument('--terminal-root',action='store_true',help='compare a source -1 root and a finite control root')
    variant.add_argument('--wait-helper',action='store_true',help='run the real cross-KO helper wait before each root pose')
    args=parser.parse_args()
    if not sys.platform.startswith('linux'):
        parser.error('Linux cloud headless probe only')
    out=args.out.resolve()
    if out.is_relative_to(ROOT):
        parser.error('write witnesses outside the source tree')
    out.mkdir(parents=True,exist_ok=False)
    godot=str(args.godot.resolve(strict=True))
    env={**os.environ,'GODOT_SILENCE_ROOT_WARNING':'1'}
    if env.get('DOTNET_ROOT'):
        env['PATH']=env['DOTNET_ROOT']+os.pathsep+env.get('PATH','')
    for key,folder in [('XDG_DATA_HOME','xdg-data'),('XDG_CONFIG_HOME','xdg-config'),('XDG_CACHE_HOME','xdg-cache')]:
        d=out/folder;d.mkdir();env[key]=str(d)
    version=subprocess.check_output([godot,'--version'],env=env,text=True,timeout=20).strip()
    assert version.startswith('4.7.2.stable.mono.'),version
    assembly=ROOT/'.godot/mono/temp/bin/Debug/NewKOF.dll'
    assert assembly.is_file(), 'build NewKOF.csproj in Debug before the probe'
    generated=generate(out/'original',terminal_root=args.terminal_root,wait_helper=args.wait_helper,
                       root_animation=not (args.terminal_root or args.wait_helper))
    vid='r19f6-f31'+uuid.uuid4().hex[:10]
    mini=out/'tiny-art-import';mini.mkdir()
    (mini/'project.godot').write_text('config_version=5\n[application]\nconfig/name="Owned F31 Preview"\n')
    relative=Path('data/imported-characters')/vid
    assets=mini/relative;assets.mkdir(parents=True)
    for n in ('atlas-000.png','manifest.json'):
        shutil.copyfile(generated/'visual'/n,assets/n)
    binding=json.loads((generated/'visual/binding.json').read_text())
    binding['visualId']=vid  # unique disposable resource directory; AIR and sprite data are unchanged.
    write(assets/'binding.json',binding)
    subprocess.run([godot,'--headless','--editor','--path',str(mini),'--import','--log-file',str(out/'art-import.log')],
                   check=True,env=env,stdout=subprocess.DEVNULL,timeout=45)
    imported=re.findall(r'^path(?:\.[a-z0-9_]+)?="res://([^"\n]+)"',
        (assets/'atlas-000.png.import').read_text(),re.M)
    assert imported and all(re.fullmatch(r'\.godot/imported/atlas-000\.png-[0-9a-f]{32}\.ctex',x) for x in imported)
    owned=OwnedLeaves(ROOT,vid);cases=[]
    try:
        owned.create_preview();owned.mkdir(owned.cache_dir)
        for name in ('atlas-000.png','atlas-000.png.import','binding.json','manifest.json'):
            owned.copy(assets/name,owned.preview/name,owned.preview)
        for path in imported:
            owned.copy(mini/path,ROOT/path,owned.cache_dir)
        for seat in (0,1):
            for mode,expected in [('hold','left'),('edge','right')]:
                folder=out/f'p{seat+1}-{mode}';folder.mkdir();log=folder/'game.log'
                punch=('J','Comma')[seat];kick=('U','Slash')[seat]
                keys=['1:down:Key1','2:up:Key1','5:down:J','6:up:J','7:down:Comma','8:up:Comma','9:down:Enter','10:up:Enter',
                    f'24:down:{punch}',f'25:up:{punch}']
                delay=16 if args.wait_helper else 0
                keys.extend([f'{36+delay}:down:{punch}',f'{65+delay}:up:{punch}'] if mode=='hold' else
                            [f'{41+delay}:down:{kick}',f'{42+delay}:up:{kick}'])
                cmd=[godot,'--headless','--rendering-method','gl_compatibility','--audio-driver','Dummy','--fixed-fps','60',
                    '--quit-after','115','--path',str(ROOT),'--log-file',str(log),'--','--frozen-default-bindings',
                    '--capture-input-only','--move-audit','--sprite-frame-audit','--sprite-load-audit','--source-object-audit',
                    '--duel=32','--hp=4',f'--shot={folder/"unused.png"}','--shotframes=9999']
                for owner in (1,2):
                    cmd.extend([f'--p{owner}-fighter-file={generated/"fighter.json"}',
                        f'--p{owner}-object-plan={generated/"source-object-plan.json"}',f'--p{owner}-visual={vid}'])
                cmd.extend('--renderkey='+key for key in keys)
                with (folder/'console.log').open('w') as stream:
                    subprocess.run(cmd,cwd=ROOT,env=env,stdout=stream,stderr=subprocess.STDOUT,check=True,timeout=45)
                info=log.read_text()
                root=rows(info,'SourceWinnerRootRender');props=rows(info,'SourceObjectRender')
                sets=rows(info,'SourceObjectSet');assets_read=rows(info,'SpriteLoadAudit')
                errors=[line for line in info.splitlines() if line.startswith(('ERROR:','SCRIPT ERROR:')) or 'fallback=geometry' in line]
                want_action='3117' if mode=='hold' else '3118'
                assert not errors,errors
                assert len(root)==9 and all(r['seat']==str(seat) and r['branch']==expected and r['action']==want_action for r in root)
                terminal=(args.terminal_root or args.wait_helper) and mode=='hold'
                assert [int(z['tick']) for z in root]==(list(range(9)) if terminal else [0,1,2,3,4,4,4,4,4])
                if terminal:
                    last=root[2:]
                    assert all(z['element']=='2' and z['duration']=='-1' and z['terminal']=='True' for z in last)
                    assert len({z['sprite_index'] for z in last})==1 and last[0]['sprite_index']!=root[0]['sprite_index']
                    assert [int(z['elemTime']) for z in last]==list(range(7))
                assert len(props)==7 and all(r['owner']==str(seat) and r['visible']=='True' for r in props)
                assert props[0]['stateFrame']==root[2]['logic'] and root[2]['element']=='2'
                assert any(d['count']=='0' and int(d['frame'])==int(root[-1]['logic'])+1 for d in sets)
                assert any(p.get('path')==f'res://{relative.as_posix()}/atlas-000.png' for p in assets_read)
                cases.append(dict(seat=seat,scenario=mode,branch=expected,sourceState=root[0]['sourceState'],
                    sourceAction=want_action,rootSamples=len(root),objects=len(props),
                    firstRoot=int(root[0]['logic']),firstChild=int(props[0]['stateFrame'])))
                if args.terminal_root or args.wait_helper:
                    cases[-1].update(terminal=terminal,elementElapsed=[int(z['elemTime']) for z in root[2:]] if terminal else [])
                if args.wait_helper:
                    scope=[row for row in rows(info,'SourceObjectAudit') if row['source']=='93']
                    own=[row for row in scope if row['owner']==str(seat)]
                    foreign=[row for row in scope if row['owner']==str(1-seat)]
                    joined=[row for row in own if row['programState']=='751']
                    assert own and foreign and joined and len({row['id'] for row in own})==1
                    assert all(row['vars']=='var(4):3' for row in joined) and [int(z['age']) for z in joined]==list(range(1,25))
                    assert int(foreign[-1]['frame'])<int(joined[0]['frame'])<int(own[-1]['frame'])<int(root[0]['logic'])
                    cases[-1].update(carry=int(own[0]['id']),firstCarry=int(own[0]['frame']),
                                     transition=int(joined[0]['frame']),lastCarry=int(own[-1]['frame']))
    finally:
        owned.cleanup()
    write(out/'headless-presentation-receipt.json',dict(version=version,atlas=sha(assets/'atlas-000.png'),
        assembly=sha(assembly),cases=cases,screenPixelsVerified=False,windowsVerified=False))
    print('4/4 Linux Godot Mono headless isolated presentations; no GPU pixels or Windows claim.')


if __name__=='__main__':main()
