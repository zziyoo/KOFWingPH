"""Standalone synthetic Projectile reference. Requires a separate PublicNative export."""
import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory

HERE = Path(__file__).resolve().parent
FIXTURE = HERE.parent / 'fixtures/generic-import/p1'
# zziyoo/KOFWingPH 3b48549f6352baf0e5c296e24c96aa5cc42cbd2c, tools/PublicNative
HELPERS = {
    'manifest.py': 'b74ee8fedc1e40052fe2f518111a4b510d6c3e96e6602b96d77644f89d90aeb4',
    'linux_deps.py': '46af2f874b8bcaaa68df65fa1fb11ddcf8c5bea9dc0055682e41440ec00febaf',
    'probe_test.go.in': '0a9a10fe8876b97faefefc30de74f90fd6b5ff0e0dbc11fa72e7eba74fc9feda',
}


def check(ok, message):
    if not ok:
        raise ValueError(message)


def build(args, *, removal=False, owner_counts=False, payment=False, multi=False):
    ref, work, root, cache = args.public_native, args.work, args.sysroot, args.cache
    for file, digest in HELPERS.items():
        check(sha256((ref / file).read_bytes()).hexdigest() == digest, 'Unexpected helper ' + file)
    sys.path.insert(0, str(ref))
    import linux_deps
    import manifest

    check(not any(path.is_relative_to(src) for path in (work, cache)
                  for src in (HERE.parents[1], args.engine, manifest.ROOT, root)), 'Use private temporary paths')
    check(sha256((root / 'packages.json').read_bytes()).hexdigest() == linux_deps.LOCK_SHA, 'Invalid sysroot')
    work.mkdir(mode=0o700)
    source = work / 'source'
    receipt = manifest.export(args.engine, source)
    # Reuse the pinned empty screen, round setup and native action clock only.
    helper = (ref / 'probe_test.go.in').read_text(encoding='utf8')
    setup = helper[helper.index('func setupActionScreen'):helper.index('func probeSetting')]
    label = ('multicontact' if multi else 'payment' if payment else 'owner_counts' if owner_counts
             else 'removal' if removal else 'p1')
    probe = (HERE / f'{label}_test.go.in').read_bytes() + b'\n' + setup.encode()
    name = f'src/public_{label}_test.go'
    with (source / name).open('xb') as f:
        f.write(probe)
    cache.mkdir(mode=0o700, exist_ok=True)
    env = dict(PATH=os.environ['PATH'], HOME=str(work), TMPDIR=str(work), LC_ALL='C',
               GOENV='off', GOWORK='off', GOTOOLCHAIN='go1.27.0', GOPATH=str(cache),
               GOCACHE=str(cache / 'build'), GOPROXY='https://proxy.golang.org',
               SDL_AUDIODRIVER='dummy', SDL_VIDEODRIVER='dummy', **linux_deps.flags(root))
    for key in ('HTTP_PROXY', 'HTTPS_PROXY', 'NO_PROXY', 'SSL_CERT_FILE', 'SSL_CERT_DIR'):
        if key in os.environ:
            env[key] = os.environ[key]

    def go(*cmd):
        return subprocess.check_output([args.go, *cmd], cwd=source, env=env, text=True).strip()

    def check_sources():
        files = {p.relative_to(source).as_posix(): p.read_bytes() for p in source.rglob('*') if p.is_file()}
        check(files.pop(name) == probe, 'Changed probe')
        manifest.verify(files)

    check(go('env', 'GOVERSION') == env['GOTOOLCHAIN'], 'Wrong Go version')
    go('mod', 'download')
    go('mod', 'verify')
    check_sources()
    env['GOPROXY'] = 'off'
    binary = work / f'{label}.test'
    go('test', '-p', '4', '-trimpath', '-buildvcs=false', '-mod=readonly', '-vet=off', '-c',
       '-o', binary, './src')
    check_sources()
    receipt.update(probeSha256=sha256(probe).hexdigest(), go=env['GOTOOLCHAIN'])
    return binary, env, receipt


def write_actor(folder, seat, text, air, *, removal=False, hurt_exit=None, wide_receiver=False):
    actor = folder / f'actor{seat}'
    actor.mkdir()
    (actor / 'probe.def').write_text(f"""[Info]
name = "Probe{seat}"
displayname = "Probe{seat}"
mugenversion = 1.1
localcoord = 320,240
[Files]
cns = probe.cns
st = probe.cns
cmd = probe.cmd
anim = probe.air
""")
    cmd, state = text.split('[Statedef 200]')
    (actor / 'probe.cmd').write_text(cmd)
    # Optional receiver-only common state in the blank native harness.
    # Keep the source being reviewed by the projectile importer unchanged.
    leave = '' if hurt_exit is None else (
        f'[State 5000, exit]\ntype = ChangeState\ntrigger1 = Time = {hurt_exit}\nvalue = 0\nctrl = 1\n')
    (actor / 'probe.cns').write_text("""[Data]
life = 1000
power = 3000
[Size]
ground.front = 10
ground.back = 10
height = 80
[Statedef 5900]
type = S
movetype = I
physics = N
anim = 0
[State 5900, ready]
type = ChangeState
trigger1 = 1
value = 0
ctrl = 1
[Statedef 0]
type = S
movetype = I
physics = N
anim = 0
ctrl = 1
[Statedef 5000]
type = S
movetype = H
physics = N
anim = 0
ctrl = 0
""" + leave + '[Statedef 200]' + state)
    extra = '' if removal else '[Begin Action 301]\n-1, 0, 0, 0, 3\n'
    half = 30 if wide_receiver else 10
    (actor / 'probe.air').write_text(f"""[Begin Action 0]
Clsn2Default: 1
Clsn2[0] = -{half}, -80, {half}, 0
-1, 0, 0, 0, -1
""" + extra + air)


def run_case(binary, env, fire, texts, air, *, removal=False, owner_counts=False, payment=False, hurt_exit=None,
             multi=False, wide_receiver=False):
    with TemporaryDirectory(dir=binary.parent) as tmp:
        folder = Path(tmp)
        shutil.copytree(binary.parent / 'source/data', folder / 'data')
        for i, text in enumerate(texts):
            write_actor(folder, i, text, air, removal=removal or owner_counts or payment or multi,
                        hurt_exit=hurt_exit if fire[i] == '0' else None,
                        wide_receiver=wide_receiver and fire[i] == '0')
        name = ('TestPublicMulticontact' if multi else 'TestPublicPayment' if payment else 'TestPublicOwnerCounts' if owner_counts
                else 'TestPublicRemoval' if removal else 'TestPublicP1')
        result = subprocess.run([binary, f'-test.run=^{name}$', '-test.timeout=20s'],
                                cwd=folder, env={**env, 'FIRE': fire}, timeout=30, text=True,
                                stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        lines = result.stdout.splitlines()
        check(result.returncode == 0 and lines[-1:] == ['PASS'], result.stdout[-1600:])
        rows = [json.loads(line) for line in lines if line.startswith('{"')]
        check(len(rows) == 86, 'missing samples')
        return {(r['tick'], r['seat']): r for r in rows}


def verify(rows, side, case):
    # All ticks sampled after action (including collision, tick and pruning),
    # before cueDraw. The replay press is at tick 5, emission five ticks later.
    sign = 1 - 2 * side
    start = 10
    who = 1 - side
    margin = {'paired': [24, 24], 'edge': [24, 40], 'stage': [40, 24]}.get(case, [40, 40])
    high = case in ('default', 'explicit40', 'paired', 'edge', 'stage', 'stationary', 'far')
    dual = case in ('equal', 'wins')
    hits = not high and case not in ('equal', 'expires')
    contact = {'p2': 10, 'gap': 15}.get(case, 14) if hits else None
    # First tick with no backing row. Hit and cancel rows stop counting
    # immediately, even if an animation keeps the slot around.
    gone = {'far': 10, 'equal': 11, 'expires': 14, 'p2': 11, 'gap': 16, 'animated': 18,
            'default': 39, 'explicit40': 39, 'paired': 37, 'edge': 37, 'stage': 37,
            'stationary': 43}.get(case, 15)
    speed = 0 if case == 'stationary' else 8
    origin = 24 if case == 'p2' else -25 if case == 'gap' else -24
    lifetime = {'expires': 4, 'last': 5}.get(case, 90)
    for tick in range(43):
        a, b = rows[tick, side], rows[tick, who]

        def expect(ok, what):
            check(ok, f'{case}, seat {side}, tick {tick}: {what}')

        expect(a['bounds'] == [-160, 160, -160, 160], 'screen/stage mismatch')
        expect(a['actor'] == [-40 * sign, 0, 0], 'moving launch actor')
        expect(a['life'] == 1000 and b['life'] == (960 if hits and tick > contact else 1000), 'health')
        expect(b['pending'] == (40 if tick == contact else 0), 'damage phase')
        expect(('shot' in b) == (dual and tick == start) and b['count'] == 0, 'opponent row')
        if 'shot' in b:
            expect(b['shot']['status'] == 2 and not b['shot']['active'], 'opposing cancellation')
        expect(('shot' in a) == (start <= tick < gone), 'slot lifetime')
        if tick == contact:
            expect(b['sparkXY'] == [10, -60], 'hit position')
            expect(a.get('effect') == (None if case == 'noSpark' else 2), 'common hit spark')
        elif not hits or tick < contact:
            expect(a['effects'] == 0, 'spurious effect')
        if 'shot' not in a:
            expect(a['count'] == 0, 'stale count')
            continue
        p = a['shot']
        age = tick - start
        status = 2 if case == 'equal' else 1 if hits and tick >= contact else 0
        expect(p['status'] == status and p['active'] == (status == 0), 'projectile status')
        expect(a['count'] == p['hits'] == int(status == 0), 'count or contacts')
        expect(p['after'] == ([301] * 3 if case == 'animated' else [-1] * 3), 'after animation')
        expect(p['sparks'] == ([-1, 40] if case == 'noSpark' else [2, 40]), 'spark defaults')
        expect(p['margins'] == margin and p['vertical'] == [-240, 1], 'removal bounds')
        if not hits or tick <= contact:
            x = sign * (origin + speed * (age + 1))
            expect(p['pos'] == [x, -120 if high else -60, 0], 'position')
            expect(p['face'] == sign and p['v'] == [speed, 0, 0], 'direction or velocity')
            expect(p['id'] == 9 and p['age'] == age + 1 and p['ttl'] == lifetime - age - 1, 'clock')
            expect(p['points'] == (1 if case == 'wins' else 2), 'priority')


def suite(binary, env):
    shot = (FIXTURE / 'shot.cns').read_text(encoding='utf8')
    air = (FIXTURE / 'shot.air').read_text(encoding='utf8')
    fingerprint = sha256(json.dumps([shot, air], ensure_ascii=False, separators=(',', ':')).encode()).hexdigest()
    policy = json.loads((FIXTURE / 'policy.json').read_text(encoding='utf8'))
    check(policy['projectileInteractions']['reviewedSourceSha256'] == fingerprint, 'Fixture not reviewed')
    high = shot.replace('16,-60', '16,-120')
    cases = {
        'touch': shot,
        'gap': shot.replace('16,-60', '15,-60'),
        'omit': shot.replace('postype = P1', '').replace('projhitanim = -1', ''),
        'p2': shot.replace('postype = P1', 'postype = P2'),
        'noSpark': shot.replace('projhitanim = -1', 'projhitanim = -1\nsparkno = -1'),
        'animated': shot.replace('projhitanim = -1', 'projhitanim = 301'),
        'equal': shot, 'wins': shot,
        'expires': shot.replace('projremovetime = 90', 'projremovetime = 4'),
        'last': shot.replace('projremovetime = 90', 'projremovetime = 5'),
        'default': high,
        'stationary': high.replace('velocity = 8,0', 'velocity = 0,0'),
        'far': high.replace('16,-120', '241,-120'),
    }
    for name, bounds in [('explicit40', 'projedgebound=40\nprojstagebound=40'),
                         ('paired', 'projedgebound=24\nprojstagebound=24'),
                         ('edge', 'projedgebound=24'), ('stage', 'projstagebound=24')]:
        cases[name] = high.replace('postype = P1', 'postype = P1\n' + bounds)
    for side in (0, 1):
        for case, script in cases.items():
            scripts = [shot, shot]
            scripts[side] = script
            if case == 'wins':
                scripts[1-side] = shot.replace('projpriority = 2', 'projpriority = 1')
            fire = '11' if case in ('equal', 'wins') else ('10', '01')[side]
            rows = run_case(binary, env, fire, scripts, air)
            verify(rows, side, case)
    return dict(cases=list(cases), seats=2, runs=2 * len(cases), fixtureSha256=fingerprint)


def main(description=__doc__, cases=suite, *, removal=False, owner_counts=False, payment=False, multi=False):
    parser = argparse.ArgumentParser(description=description)
    for key in ('engine', 'public-native', 'work', 'cache', 'go', 'sysroot'):
        parser.add_argument('--' + key, required=True, type=lambda p: Path(p).resolve())
    os.umask(0o077)
    args = parser.parse_args()
    binary, env, receipt = build(args, removal=removal, owner_counts=owner_counts, payment=payment, multi=multi)
    receipt.update(cases(binary, env))
    print(json.dumps(receipt, sort_keys=True))


if __name__ == '__main__':
    main()
