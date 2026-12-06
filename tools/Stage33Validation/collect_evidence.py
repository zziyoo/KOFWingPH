"""Collect the Stage 33 evidence index (candidate hashes, probe hashes, Vulkan counts)."""

import hashlib
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PROFILE = ROOT / 'data' / 'imported-characters' / 'terry98-stage33-wave-r1'
NATIVE = ROOT / 'local-mugen' / 'stage33-native-probe-r1'
AUTHORITY = ('[DamageAudit]', '[HitDefPayloadAudit]', '[ReentryAudit]', '[ScriptedPauseAudit]',
             '[LaunchReactionAudit]', '[WaveEntityAudit]')


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def main():
    scenes = ('hit-100', 'guard-100', 'crouch-guard-100', 'hit-150', 'hit-160', 'jump-120',
              'interrupt36k', 'cancel205', 'refire2-120', 'refire3-120', 'refire4-120', 'refire5-120',
              'dual-200', 'mirror-hit-100')
    evidence = {
        'date': '2026-12-06',
        'stage': 33,
        'candidate': {
            'NewKOF.dll': sha(ROOT / '.godot' / 'mono' / 'temp' / 'bin' / 'Debug' / 'NewKOF.dll'),
            'NewKOF.BattleCore.dll': sha(ROOT / 'core' / 'BattleCore' / 'bin' / 'Debug' / 'net8.0'
                                         / 'NewKOF.BattleCore.dll'),
            'project.godot': sha(ROOT / 'project.godot'),
            'profile': str(PROFILE.relative_to(ROOT)).replace('\\', '/'),
            **{name: sha(PROFILE / name) for name in
               ('default.fighter.json', 'default.binding.json', 'default.source.json',
                'mode2.fighter.json', 'mode2.binding.json', 'mode2.source.json')},
        },
        'nativeProbes': {name: sha(NATIVE / f'{name}.jsonl') for name in scenes
                         if (NATIVE / f'{name}.jsonl').is_file()},
        'vulkan': {},
        'realtime': {},
    }
    for folder in ('stage33-vulkan-final', 'stage33-vulkan-cancel'):
        for scene in scenes:
            log = ROOT / 'local-mugen' / folder / scene / 'sprite' / 'duel.log'
            if not log.is_file():
                continue
            lines = log.read_text(encoding='utf-8', errors='replace').splitlines()
            evidence['vulkan'][scene] = {
                'folder': folder,
                'authorityRows': sum(1 for line in lines if line.startswith(AUTHORITY)),
                'trace': sha(ROOT / 'local-mugen' / folder / scene / 'sprite' / 'trace.json')
                         if (ROOT / 'local-mugen' / folder / scene / 'sprite' / 'trace.json').is_file() else None,
            }
    for fps, folder in ((60, 'stage33-realtime60-final'), (30, 'stage33-realtime30-final')):
        path = ROOT / 'local-mugen' / folder / 'hit-100' / 'sprite' / 'realtime.json'
        if path.is_file():
            evidence['realtime'][str(fps)] = json.loads(path.read_text(encoding='utf-8'))
    (ROOT / 'tools' / 'Stage33Validation' / 'evidence.json').write_text(
        json.dumps(evidence, indent=2, sort_keys=True) + '\n', encoding='utf-8')
    print(json.dumps(evidence, indent=2, sort_keys=True)[:1200])


if __name__ == '__main__':
    main()
