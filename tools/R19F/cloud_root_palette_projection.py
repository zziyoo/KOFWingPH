"""Actual pinned Godot Mono material/authoritative sprite path in a tiny test host.

Build NewKOF.csproj Debug with NewKofPaletteAcceptance=true first.
Only compiled assembly, generated original visuals, this probe and a minimal
test scene are copied; never the full project or any private/source pack.
"""
import argparse,json,os,shutil,subprocess
from pathlib import Path
from root_palette_visual_acceptance import generate
from component_acceptance import ROOT

def run(godot,out,authored=False,independent=False,native=False,opening=False,distinct=False,early_exit=False,animation_exit=False,successor=False,opening_random=False,ordered_branches=False,branch_identity=False,branch_return=False,standing_turn=False):
    branch_return=branch_return or standing_turn
    branch_identity=branch_identity or branch_return
    ordered_branches=ordered_branches or branch_identity
    out=out.resolve();assert not out.is_relative_to(ROOT)
    out.mkdir(parents=True,exist_ok=False)
    scene='tests/GodotHudAcceptance/R19CRootPaletteProbe'
    if standing_turn:
        from native_standing_turn_acceptance import generate as turn_generate
        roots=[turn_generate(out/case,case) for case in ('branch-amber','branch-cobalt')]
    elif branch_return:
        from native_opening_branch_return_acceptance import generate as return_generate
        roots=[return_generate(out/case,case) for case in ('amber','cobalt')]
    elif branch_identity:
        from native_opening_branch_identity_acceptance import generate as identity_generate
        roots=[identity_generate(out/case,case) for case in ('amber','cobalt')]
    elif ordered_branches:
        from native_opening_branches_acceptance import generate as branches_generate
        roots=[branches_generate(out/case,case) for case in ('amber','cobalt')]
    elif opening_random:
        from native_opening_random_acceptance import generate as random_generate
        roots=[random_generate(out/case,case) for case in ('amber','cobalt')]
    elif successor:
        from native_opening_successor_acceptance import generate as successor_generate
        roots=[successor_generate(out/case,case) for case in ('amber','cobalt')]
    elif animation_exit:
        from native_opening_anim_exit_acceptance import generate as anim_exit_generate
        roots=[anim_exit_generate(out/case,case) for case in ('amber','cobalt')]
    elif early_exit:
        from native_opening_exit_acceptance import generate as exit_generate
        roots=[exit_generate(out/case,case) for case in ('amber','cobalt')]
    elif distinct:
        from native_opening_state_acceptance import generate as distinct_generate
        roots=[distinct_generate(out/case,case) for case in ('amber','cobalt')]
    elif opening:
        from native_opening_host_acceptance import generate as opening_generate
        roots=[opening_generate(out/case,case) for case in ('amber','cobalt')]
    elif native:
        from native_entry_palette_acceptance import generate as native_generate
        roots=[native_generate(out/case,case) for case in ('amber','cobalt')]
    elif independent:
        from root_palette_independent_helper_acceptance import generate as helper_generate
        roots=[helper_generate(out/case,case) for case in ('amber','cobalt')]
    elif authored:
        from root_palette_source_acceptance import generate as source_generate
        roots=[source_generate(out/case,case) for case in ('amber','cobalt')]
    else:roots=[generate(out/case,case) for case in ('amber','cobalt')]
    host=out/'probe-project';host.mkdir()
    assembly=ROOT/'.godot/mono/temp/bin/Debug'
    assert (assembly/'NewKOF.dll').is_file()
    shutil.copytree(assembly,host/'.godot/mono/temp/bin/Debug')
    for root in roots:
        meta=json.loads((root/'visual/binding.json').read_text())
        shutil.copytree(root/'visual',host/'data/imported-characters'/meta['visualId'])
    target=host/scene;target.parent.mkdir(parents=True)
    for ext in ('.cs','.tscn'):shutil.copyfile(ROOT/(scene+ext),host/(scene+ext))
    if independent or native or opening or distinct or early_exit or animation_exit or successor or opening_random or ordered_branches:
        # Godot resolves the script path of this actual compiled Node2D subclass.
        source=Path('scripts/SourceObjectVisualLayer.cs')
        (host/source).parent.mkdir();shutil.copyfile(ROOT/source,host/source)
    (host/'project.godot').write_text('config_version=5\n[application]\nconfig/name="NewKOF Palette Probe"\nrun/main_scene="res://'+scene+'.tscn"\n[dotnet]\nproject/assembly_name="NewKOF"\n[rendering]\nrenderer/rendering_method="gl_compatibility"\n')
    env={**os.environ,'GODOT_SILENCE_ROOT_WARNING':'1'}
    for key,leaf in [('XDG_DATA_HOME','xdg-data'),('XDG_CONFIG_HOME','xdg-config'),('XDG_CACHE_HOME','xdg-cache')]:
        folder=out/leaf;folder.mkdir();env[key]=str(folder)
    if env.get('DOTNET_ROOT'):env['PATH']=env['DOTNET_ROOT']+os.pathsep+env['PATH']
    godot=str(godot.resolve(strict=True));version=subprocess.check_output([godot,'--version'],env=env,text=True).strip()
    assert version.startswith('4.7.2.stable.mono.'),version
    with (out/'import.log').open('w') as log:
        subprocess.run([godot,'--headless','--editor','--import','--path',str(host)],env=env,check=True,stdout=log,stderr=subprocess.STDOUT,timeout=90)
    with (out/'probe.log').open('w') as log:
        subprocess.run([godot,'--headless','--path',str(host),'--quit-after','60','--scene','res://'+scene+'.tscn','--',*[str(r) for r in roots],*(['native-standing-turn'] if standing_turn else ['native-opening-branch-return'] if branch_return else ['native-opening-branch-identity'] if branch_identity else ['native-opening-branches'] if ordered_branches else ['native-opening-random'] if opening_random else ['native-opening-successor'] if successor else ['native-opening-anim-exit'] if animation_exit else ['native-opening-exit'] if early_exit else ['native-opening-state'] if distinct else ['native-opening'] if opening else ['native-entry'] if native else ['independent-helper'] if independent else ['authored'] if authored else [])],
                      env=env,check=True,stdout=log,stderr=subprocess.STDOUT,timeout=60)
    text=(out/'probe.log').read_text()
    assert 'R19C_ROOT_PALETTE_PASS' in text and not any(x.startswith(('ERROR:','SCRIPT ERROR:')) for x in text.splitlines()),text
    result={'version':version,'receipt':next(x for x in text.splitlines() if 'R19C_ROOT_PALETTE_PASS' in x),
        'sourceAuthored':authored or independent or native or opening or distinct or early_exit or animation_exit or successor or opening_random or ordered_branches,'independentHelper':independent,'nativeEntry':native or opening or distinct or early_exit or animation_exit or successor or opening_random or ordered_branches,'nativeOpeningHost':opening or distinct or early_exit or animation_exit or successor or opening_random or ordered_branches,'distinctNativeOpening':distinct or early_exit or animation_exit or successor or opening_random or ordered_branches,'authoredNativeOpeningExit':early_exit or animation_exit or successor or opening_random or ordered_branches,'animationEndNativeOpeningExit':animation_exit or successor or opening_random,'positiveNativeOpeningSuccessor':successor or opening_random or ordered_branches,'nativeOpeningOwnRandom':opening_random or ordered_branches,'orderedNativeOpeningBranches':ordered_branches,'nativeOpeningBranchIdentity':branch_identity,'screenPixelsVerified':False,'windowsVerified':False}
    if branch_return:result['nativeOpeningBranchReturn']=True
    if standing_turn:result['nativeStandingTurn']=True
    (out/'receipt.json').write_text(json.dumps(result,indent=2));return result
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--godot',type=Path,required=True);p.add_argument('--out',type=Path,required=True)
    modes=p.add_mutually_exclusive_group();modes.add_argument('--authored',action='store_true');modes.add_argument('--independent-helper',action='store_true');modes.add_argument('--native-entry',action='store_true');modes.add_argument('--native-opening',action='store_true');modes.add_argument('--native-opening-state',action='store_true');modes.add_argument('--native-opening-exit',action='store_true');modes.add_argument('--native-opening-anim-exit',action='store_true');modes.add_argument('--native-opening-successor',action='store_true');modes.add_argument('--native-opening-random',action='store_true');modes.add_argument('--native-opening-branches',action='store_true');modes.add_argument('--native-opening-branch-identity',action='store_true');modes.add_argument('--native-opening-branch-return',action='store_true');modes.add_argument('--native-standing-turn',action='store_true')
    a=p.parse_args();print(run(a.godot,a.out,a.authored,a.independent_helper,a.native_entry,a.native_opening,a.native_opening_state,a.native_opening_exit,a.native_opening_anim_exit,a.native_opening_successor,a.native_opening_random,a.native_opening_branches,a.native_opening_branch_identity,a.native_opening_branch_return,a.native_standing_turn))
