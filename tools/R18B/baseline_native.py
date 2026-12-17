"""R18-B P0 pause directions and repeated real air recovery at the practice HP floor."""
import argparse
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT/'tools/R17'))
from r17q_acceptance import Acceptance, key, require, tokens, rows


def pause_case(suite):
    def verify(text, folder):
        states = {r['render']: r for r in rows(text, 'FlowAudit')}
        require(states[570]['paused'] and states[600]['paused'], 'Pause did not stop logic')
        require(states[570]['logic'] == states[600]['logic'], 'Logic advanced in pause')
        require(not states[660]['paused'], 'Pause did not resume')
        require(states[690]['x'][0] < states[630]['x'][0], 'Held back was lost on resume')
        require(states[750]['x'][0] == states[780]['x'][0], 'Released direction stuck after pause')
        return {'pausedLogic': states[600]['logic'], 'resumedX': [states[630]['x'][0], states[690]['x'][0]],
                'releasedX': states[780]['x'][0]}
    suite.run('pause-direction', ['--ui-auto-start=pvp', '--ui-p2-default', '--ui-quit-frame=840',
        '--ui-shot-frames=600,690,780', *key(540, 'Escape'), *key(560, 'A', 710), *key(620, 'Escape')], verify)


def recovery_case(suite, mode):
    args = ['--ui-auto-start=training', '--training-stance=Manual', '--player-recovery-rules',
            '--ui-quit-frame=3000', '--move-audit', '--sprite-frame-audit',
            '--ui-shot-logic=2225,2232,2425,2432,2525,2532']
    args += ['--ui-mode2'] if mode == 'mode2' else ['--ui-p2-default']
    args += key(1, 'D', 180, True)
    for t in range(220, 2521, 100):
        args += key(t-18, 'D', t-3, True) + key(t, 'Up', t+15, True) + key(t+3, 'K', t+5, True)

    def verify(text, folder):
        target = {r['logic']: r for r in tokens(text, 'MoveAudit') if r.get('fighter') == '1'}
        require(target and min(int(r['health']) for r in target.values()) == 1, 'Did not reach practice 1 HP')
        recovery = [r for r in tokens(text, 'RecoveryAudit') if r.get('fighter') == '1']
        episodes, previous = [], 0
        for r in recovery:
            age = int(r['airRoll'])
            if age > 0 and previous == 0:
                episodes.append({'logic': int(r['logic']), 'health': int(target[r['logic']]['health'])})
            previous = age
        floor_episodes = [e for e in episodes if e['health'] == 1]
        require(len(floor_episodes) >= 2, f'Fewer than two surviving air recoveries at 1 HP: {episodes}')
        sprite = [r for r in tokens(text, 'SpriteFrameAudit') if r.get('fighter') == '1'
                  and r.get('clip') == 'launch_AirTech']
        require(sprite and all(r['action'] == '43' for r in sprite), 'Wrong real air-tech artwork')
        return {'mode': mode, 'minimumHealth': 1, 'airRecoveryEpisodes': episodes,
                'recoveriesAtOneHp': len(floor_episodes), 'spriteRows': len(sprite)}
    suite.run(f'{mode}-repeat-one-hp', args, verify)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--package-dir', type=Path, required=True)
    p.add_argument('--output', type=Path, required=True)
    a = p.parse_args()
    suite = Acceptance(a.package_dir, a.output)
    pause_case(suite)
    for mode in ['default', 'mode2']: recovery_case(suite, mode)
    raise SystemExit(0 if all(r['status'] == 'verified' for r in suite.results) else 1)
