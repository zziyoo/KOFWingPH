"""Isolated Windows Vulkan R17-Q functional checks; fixed ticks are never FPS acceptance."""
from pathlib import Path
import argparse
import hashlib
import json
import os
import re
import subprocess

ROOT = Path(__file__).resolve().parents[2]
FILES = ('NewKOF.exe', 'NewKOF.pck', 'data_NewKOF_windows_x86_64/NewKOF.dll',
         'data_NewKOF_windows_x86_64/NewKOF.BattleCore.dll')


def sha(path):
    if not path.is_file():
        return None
    with path.open('rb') as handle:
        return hashlib.file_digest(handle, 'sha256').hexdigest()


def require(ok, message):
    if not ok:
        raise AssertionError(message)


def rows(text, tag):
    prefix = f'[{tag}] '
    return [json.loads(line[len(prefix):]) for line in text.splitlines() if line.startswith(prefix)]


def tokens(text, tag):
    prefix = f'[{tag}] '
    return [dict(re.findall(r'(\w+)=([^ ]*)', line[len(prefix):]))
            for line in text.splitlines() if line.startswith(prefix)]


def key(frame, name, up=None, logic=False):
    prefix = '--ui-logic-key' if logic else '--ui-key'
    return [f'{prefix}={frame}:down:{name}', f'{prefix}={up or frame + 1}:up:{name}']


class Acceptance:
    def __init__(self, package, output):
        self.package = package.resolve()
        self.output = output.resolve()
        self.output.mkdir(parents=True, exist_ok=False)
        self.fingerprint = {name: sha(self.package / name) for name in FILES}
        require(all(self.fingerprint.values()), 'Incomplete package')
        profile = Path(os.environ['APPDATA']) / 'Godot/app_userdata/NewKOF'
        self.user_files = [profile / 'settings.json', profile / 'input_bindings.json']
        self.user_before = [sha(p) for p in self.user_files]
        self.results = []

    def run(self, name, args, verify):
        folder = self.output / name
        folder.mkdir()
        profile = folder / 'profile'
        settings = profile / 'Godot/app_userdata/NewKOF'
        settings.mkdir(parents=True)
        (settings / 'settings.json').write_text(json.dumps({'schemaVersion': 1, 'language': 'zh_CN'}), encoding='utf-8')
        before = sha(settings / 'settings.json')
        command = [str(self.package / 'NewKOF.exe'), '--fixed-fps', '60', '--disable-vsync',
                   '--rendering-method', 'forward_plus', '--rendering-driver', 'vulkan',
                   '--audio-driver', 'Dummy', '--log-file', str(folder / 'game.log'), '--',
                   '--ui-maxfps=60', '--frozen-default-bindings', '--ui-flow-audit',
                   f'--ui-shot-dir={folder / "shots"}', *args]
        env = {**os.environ, 'APPDATA': str(profile), 'LOCALAPPDATA': str(folder / 'cache')}
        (folder / 'arguments.json').write_text(json.dumps(command, ensure_ascii=False, indent=2), encoding='utf-8')
        result = {'name': name, 'status': 'FAILED'}
        try:
            with (folder / 'console.log').open('w', encoding='utf-8') as console:
                proc = subprocess.run(command, cwd=self.package, env=env, stdout=console,
                                      stderr=subprocess.STDOUT, timeout=180)
            text = (folder / 'game.log').read_text(encoding='utf-8-sig')
            require(proc.returncode == 0, f'Exit {proc.returncode}')
            require('Vulkan ' in text and 'Forward+' in text, 'Expected Windows Vulkan renderer')
            errors = [line for line in text.splitlines() if line.startswith(('ERROR', 'SCRIPT ERROR', 'Unhandled exception', '[RosterError]'))]
            require(not errors, errors[:6])
            require(sha(settings / 'settings.json') == before, 'Test settings changed')
            result['evidence'] = verify(text, folder)
            result['status'] = 'verified'
        except Exception as error:
            result['reason'] = str(error)
        self.results.append(result)
        print(name, result['status'], result.get('reason', '')[:700], flush=True)
        self.save()

    def save(self):
        require(self.user_before == [sha(p) for p in self.user_files], 'User profile changed')
        require(self.fingerprint == {name: sha(self.package / name) for name in FILES}, 'Package changed')
        (self.output / 'summary.json').write_text(json.dumps({'fingerprint': self.fingerprint,
            'scope': 'Windows Vulkan functional tests, fixed ticks; not performance acceptance',
            'userProfileUnchanged': True, 'cases': self.results}, ensure_ascii=False, indent=2), encoding='utf-8')


def check_move_stun(labels):
    names = {l['text'] for l in labels}
    require({'打防硬直', '命中硬直'} <= names, 'Missing defender stun columns')
    near = next(l for l in labels if l['text'] == '近  站立轻拳')
    cells = sorted([l for l in labels if l['y'] == near['y'] and l['x'] > near['x']], key=lambda l: l['x'])
    require([l['text'] for l in cells] == ['3', '4', '5', '11', '10', '11'], cells)
    require(all(l['size'] >= 25 for l in cells), 'Timing values became unreadable')


def menu_case(suite, mode):
    args = [f'--ui-auto-start={mode}', '--ui-move-list-audit', '--ui-shot-frames=540,630,750,900,930,960,1020,1230,1310',
            *key(540, 'Escape'), *key(560, 'Up'), *key(580, 'Up'), *key(600, 'Enter')]
    # Every category for both seats; retain per-seat category and scroll on switching back.
    # Throws are at the bottom of the first page; exercise the actual scroll limit.
    for t in range(641, 885, 9):
        args += key(t, 'Down')
    for t in (911, 950, 990):
        args += key(t, 'Right')
    args += key(1040, 'Enter')
    for t in (1080, 1140, 1200, 1260, 1320):
        args += key(t, 'Right')
    args += key(1360, 'Enter') + key(1400, 'Escape') + key(1460, 'Escape')
    args += ['--ui-quit-frame=1540']

    def verify(text, folder):
        flow = {r['render']: r for r in rows(text, 'FlowAudit')}
        start = flow[570]
        require(start['pauseItems'][-2:] == ['出招表', '主菜单'], 'Pause order')
        lists = [r for r in flow.values() if r['moveList']]
        require({(r['moveSeat'], r['moveCategory']) for r in lists} == {(s, c) for s in range(2) for c in range(4)}, 'Missing seat/category')
        require(all(r['paused'] and not r['pauseVisible'] and r['logic'] == start['logic'] for r in lists), 'Pause ownership')
        require(flow[1410]['pauseVisible'] and flow[1410]['paused'], 'List Back did not return to pause')
        require(not flow[1470]['paused'], 'Second Back did not resume')
        groups = rows(text, 'MoveListAudit')
        check_move_stun(groups[0]['labels'])
        titles = ('普通招式', '特殊技', '必杀技', '超必杀')
        for group in groups:
            page = flow[group['render']]['moveCategory']
            texts = [l['text'] for l in group['labels']]
            require(any(titles[page] in t and f'{page + 1}/4' in t for t in texts), f'Wrong heading: {page}')
            if page == 1:
                require('→A' in texts and '↘C' in texts, 'Command normals missing')
        labels = [label for group in groups for label in group['labels']]
        require(any(l['text'] == '至落地' for l in labels if l['x'] > 1060), 'No launch in hitstun column')
        require(any(l['text'] == '不可防' for l in labels), 'Throw lacks unblockable label')
        clipped = [l for l in labels if l['neededWidth'] > l['width'] + 1 or l['neededHeight'] > l['height'] + 1]
        require(not clipped, f'Clipped labels: {clipped[:4]}')
        require(list((folder / 'shots').glob('*.png')), 'No screenshots')
        return {'labelsMeasured': len(labels), 'seatCategories': 8, 'pauseLogicFrame': start['logic']}
    suite.run(f'menu-{mode}', args, verify)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--package-dir', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--only', action='append')
    opts = parser.parse_args()
    suite = Acceptance(opts.package_dir, opts.output)
    for mode in ('training', 'pvp', 'cpu', 'team'):
        if not opts.only or f'menu-{mode}' in opts.only:
            menu_case(suite, mode)
    if not opts.only or 'edited-data' in opts.only:
        fixture = suite.output / 'edited-fixture'
        fixture.mkdir()
        roster = json.loads((ROOT / 'data/roster.json').read_text(encoding='utf-8-sig'))
        roster['characters'] = roster['characters'][:2]
        fighter = json.loads((ROOT / roster['characters'][0]['fighterPath'][6:]).read_text(encoding='utf-8-sig'))
        move = next(m for m in fighter['moves'] if m['moveId'] == 'TerryStandLightPunch205')
        require(sum(move[k] for k in ('startupFrames', 'activeFrames', 'recoveryFrames')) == 12, 'Unexpected fixture duration')
        move.update(startupFrames=7, activeFrames=3, recoveryFrames=2, actionBufferFrames=3)
        for attack in move['attacks']:
            attack['lastActiveFrame'] = min(attack.get('lastActiveFrame', 2), 2)
            attack.update(blockstunFrames=12, hitstunFrames=21)
        path = fixture / 'fighter.json'
        path.write_text(json.dumps(fighter, ensure_ascii=False), encoding='utf-8')
        roster['characters'][0]['fighterPath'] = path.as_posix()
        path = fixture / 'roster.json'
        path.write_text(json.dumps(roster, ensure_ascii=False), encoding='utf-8')

        def edited(text, folder):
            groups = rows(text, 'MoveListAudit')
            require(groups, 'Edited move list absent')
            labels = groups[0]['labels']
            label = next(l for l in labels if l['text'] == '近  站立轻拳')
            cells = sorted([l for l in labels if l['y'] == label['y'] and l['x'] > label['x']], key=lambda l: l['x'])
            require([l['text'] for l in cells] == ['7', '3', '2', '3', '12', '21'], cells)
            return {'configurationOnlyEdit': True, 'displayed': [l['text'] for l in cells]}
        suite.run('edited-data', ['--ui-auto-start=training', f'--ui-roster={path.as_posix()}', '--ui-move-list-audit',
            '--ui-quit-frame=700', '--ui-shot-frames=630', *key(540, 'Escape'), *key(560, 'Up'),
            *key(580, 'Up'), *key(600, 'Enter')], edited)
    for opening_mode in ('pvp', 'training'):
        opening_name = 'opening' if opening_mode == 'pvp' else 'opening-training'
        if opts.only and opening_name not in opts.only:
            continue
        def opening(text, folder):
            flow = rows(text, 'FlowAudit')
            pre = [r for r in flow if r['intro'] and r['x']]
            post = [r for r in flow if r['battle'] and not r['intro']]
            require(pre and post and all(r['x'] == pre[0]['x'] for r in pre), 'Moved before fight')
            require(post[0]['x'][0] < pre[0]['x'][0], 'Held back lost at opening')
            require('[OpeningInput] ticks=11' in text, 'Missing 11 opening samples')
            return {'before': pre[-1]['x'], 'firstControlSample': post[0]['x']}
        suite.run(opening_name, [f'--ui-auto-start={opening_mode}', '--ui-quit-frame=420', '--ui-shot-frames=240,330,390',
            *key(220, 'A', 340)], opening)
    if not opts.only or 'opening-training-p2' in opts.only:
        def opening_p2(text, folder):
            actors = [r for r in tokens(text, 'MoveAudit') if r.get('fighter') == '1' and r.get('move') != '-']
            require(actors and actors[0]['move'].startswith('TerryStandLightPunch') and actors[0]['logic'] == '11',
                    'Manual P2 pre-fight normal was lost or delayed')
            return {'firstActionFrame': int(actors[0]['logic']), 'move': actors[0]['move']}
        suite.run('opening-training-p2', ['--ui-auto-start=training', '--training-stance=Manual', '--move-audit',
            '--ui-quit-frame=420', '--ui-shot-frames=325,335', *key(315, 'Comma', 316)], opening_p2)
    if not opts.only or 'settings' in opts.only:
        def settings(text, folder):
            flow = {r['render']: r for r in rows(text, 'FlowAudit')}
            setting_rows = flow[630]['trainingRows']
            require(setting_rows and not any('出招表' in r or '重置状态' in r or '继续训练' in r for r in setting_rows), 'Duplicate training functions')
            require(any('录制' in r for r in setting_rows) and any('AI' in r for r in setting_rows), 'Lost training controls')
            require(flow[690]['pauseVisible'] and flow[690]['paused'], 'Settings Back resumed gameplay')
            require(not flow[750]['paused'], 'Pause Back did not resume')
            return {'trainingRows': setting_rows}
        suite.run('settings', ['--ui-auto-start=training', '--ui-quit-frame=800', '--ui-shot-frames=630,690',
            *key(540, 'Escape'), *key(560, 'Down'), *key(580, 'Enter'), *key(670, 'Escape'), *key(730, 'Escape')], settings)
    if not opts.only or 'guard' in opts.only:
        def guard(text, folder):
            sprites = [r for r in tokens(text, 'SpriteFrameAudit') if r.get('fighter') == '0']
            guards = [r for r in sprites if r.get('clip') == 'guard']
            require(guards and all(r.get('action') == '150' for r in guards), 'No real standing guard pose')
            actors = [r for r in tokens(text, 'MoveAudit') if r.get('fighter') == '0']
            first, last = int(guards[0]['logic']), int(guards[-1]['logic'])
            positions = {int(r['logic']): int(r['x']) for r in actors}
            require(positions[first + 1] == positions[first], 'Guard stop not reproduced')
            require(positions[last + 4] < positions[last], 'Retreat did not resume after threat')
            return {'guardStart': first, 'guardEnd': last, 'action': 150, 'retreatResumed': True}
        suite.run('guard', ['--ui-auto-start=training', '--training-stance=Manual', '--player-recovery-rules',
            '--ui-quit-frame=560', '--move-audit', '--sprite-frame-audit', '--ui-shot-logic=95,103,125',
            *key(20, 'Left', 45, True), *key(80, 'A', 200, True), *key(98, 'Down', 150, True),
            *key(100, 'Period', 102, True)], guard)
    for camera_mode, stage in [('pvp', 'wing-cathedral'), ('training', 'wing-practice-xl'), ('training', 'interactive-training')]:
        camera_name = 'camera' if camera_mode == 'pvp' else ('camera-training-grid' if stage == 'interactive-training' else 'camera-training-xl')
        if opts.only and camera_name not in opts.only:
            continue
        def camera(text, folder):
            samples = tokens(text, 'CameraMotionAudit')
            require(samples, 'Camera samples absent')
            require(len({r['zoom'] for r in samples}) == 1 and all(float(r['push']) == 0 for r in samples), 'Zoom/shake changed')
            # Token parsing splits vector coordinates at spaces; capture complete vectors separately.
            centers = [tuple(map(float, match)) for match in re.findall(r'\[CameraMotionAudit\].*?center=\(([^,]+), ([^)]+)\)', text)]
            require(centers and len({y for x, y in centers}) == 1, 'Vertical camera motion')
            travel = max(x for x, y in centers) - min(x for x, y in centers)
            require(travel < .001 if stage == 'interactive-training' else travel > 50,
                    'Unexpected fixed-grid/scrolling-stage framing')
            require(max(abs(a[0] - b[0]) for a, b in zip(centers, centers[1:])) < 4, 'Camera jump')
            return {'samples': len(samples), 'zoom': samples[0]['zoom'], 'horizontalRange': [min(x for x, y in centers), max(x for x, y in centers)], 'fixedY': centers[0][1]}
        suite.run(camera_name, [f'--ui-auto-start={camera_mode}', f'--ui-auto-stage={stage}', '--training-stance=Manual',
            '--ui-quit-frame=800', '--camera-motion-audit', '--ui-shot-logic=20,130,280,400',
            *key(20, 'D', 130, True), *key(20, 'Right', 130, True),
            *key(150, 'A', 310, True), *key(150, 'Left', 310, True), *key(330, 'J', logic=True)], camera)
    if not opts.only or 'camera-opposite-xl' in opts.only:
        def opposite_edges(text, folder):
            # A single player near one wall is not a test of opposite-screen spacing.
            samples = [r for r in tokens(text, 'CameraMotionAudit') if int(r['logic']) > 0]
            by_frame = {int(r['logic']): r for r in samples}
            require({19, 180, 250, 450, 650} <= by_frame.keys(), 'Missing separation or shared travel samples')
            widths = {float(r['baseWidth']) for r in samples}
            require(len(widths) == 1 and abs(next(iter(widths)) - 442.26) < .001, 'Changed normal XL lens')
            require(len({r['zoom'] for r in samples}) == 1 and all(float(r['push']) == 0 for r in samples),
                    'Separation changed zoom or added shake')
            def pair(r):
                return sorted([float(r['p1draw']), float(r['p2draw'])])
            def gap(r):
                left, right = pair(r)
                return right - left
            def visible_margin(r):
                left, _, right, _ = map(float, r['screen'].split(','))
                return min(left, 1280 - right)
            span = max(map(gap, samples))
            margin = min(map(visible_margin, samples))
            require(366.25 <= gap(by_frame[180]) <= span <= 366.261, 'Did not stop at both screen edges')
            require(margin >= 0, f'Standing/walking silhouettes clipped by {-margin:.2f}px')
            require(gap(by_frame[250]) < gap(by_frame[19]), 'Inward travel locked at screen edges')
            require(pair(by_frame[450])[1] == 235 and pair(by_frame[650])[0] == -235, 'Real stage walls moved')
            centers = [float(r['center'].strip('(,')) for r in samples]
            require(max(centers) - min(centers) > 100, 'Common travel no longer pans across the map')
            require(max(abs(a-b) for a, b in zip(centers, centers[1:])) < 4, 'Unexpected jump during common travel')
            require(list((folder / 'shots').glob('*state-00180.png')), 'Missing wide-separation screenshot')
            return {'samples': len(samples), 'maxSeparation': span, 'minMarginPixels': margin,
                    'horizontalRange': [min(centers), max(centers)], 'zoom': samples[0]['zoom']}
        suite.run('camera-opposite-xl', ['--ui-auto-start=training', '--ui-auto-stage=wing-practice-xl',
            '--training-stance=Manual', '--ui-quit-frame=1080', '--camera-motion-audit',
            '--ui-shot-logic=19,180,250,450,650',
            *key(20, 'A', 160, True), *key(20, 'Right', 160, True),
            *key(190, 'D', 270, True), *key(190, 'Left', 270, True),
            *key(295, 'D', 440, True), *key(295, 'Right', 440, True),
            *key(455, 'A', 600, True), *key(455, 'Left', 600, True)], opposite_edges)
    for strength, button, follow in [('weak', 'J', 212), ('strong', 'K', 222), ('long', 'J', 0), ('mirror', 'J', 0)]:
        if opts.only and f'roll-{strength}' not in opts.only:
            continue
        events = key(3, 'Right', 90, True) + key(6, 'D', 109, True)
        events += key(125, 'D', 127, True) + key(127, 'S', 133, True)
        events += key(129, 'D', 133, True) + key(129, button, 133, True) + key(follow, 'K', logic=True)
        if strength == 'long':
            events = key(20, 'D', 41, True) + key(100, 'Up', 112, True) + key(103, 'J', 106, True)
        if strength == 'mirror':
            events = key(20, 'Left', 41, True) + key(100, 'W', 112, True) + key(103, 'Comma', 106, True)

        def roll(text, folder, seat='0' if strength == 'mirror' else '1'):
            recovery = [r for r in tokens(text, 'RecoveryAudit') if r.get('fighter') == seat and int(r.get('airRoll', 0)) > 0]
            require(recovery, 'No actual automatic air recovery')
            frames = {r['logic'] for r in recovery}
            sprites = [r for r in tokens(text, 'SpriteFrameAudit') if r.get('fighter') == seat and r.get('logic') in frames]
            require(sprites and all(r.get('action') == '43' and r.get('clip') == 'launch_AirTech' for r in sprites), 'Ground/idle pose in air recovery')
            require(sprites[0]['sprite'] == '43,0', 'Air recovery did not enter the tuck immediately')
            require(not any(r['sprite'].split(',')[0] in ('0', '10', '430', '5120') for r in sprites), 'Standing/crouch frame in airborne roll')
            max_age = max(int(r['airRoll']) for r in recovery)
            if max_age >= 9:
                require(len({r['sprite'] for r in sprites}) > 1, 'Unfrozen roll did not animate')
            return {'firstFrame': min(map(int, frames)), 'lastFrame': max(map(int, frames)),
                    'action': 43, 'firstElement': 3, 'sprites': sorted({r['sprite'] for r in sprites}),
                    'facing': sorted({r['facing'] for r in sprites}), 'maxUnfrozenAge': max_age}
        suite.run(f'roll-{strength}', ['--ui-auto-start=training', '--training-stance=Manual', '--ui-quit-frame=790',
            '--move-audit', '--player-recovery-rules', '--sprite-frame-audit',
            '--ui-shot-logic=111,123,135,216,219,221,228,229,232,235,244,248', *events], roll)
    if any(result['status'] != 'verified' for result in suite.results):
        raise SystemExit(1)


if __name__ == '__main__':
    main()
