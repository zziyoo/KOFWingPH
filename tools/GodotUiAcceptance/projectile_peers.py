"""Headless two-process FriendLink check on the synthetic joint NKMR exports only."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import socket
import subprocess
import sys
import time

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
HOLD_MS = 950
NKMR_SHA256 = {
    'mixed-p1': 'DFF7C2D1EC84BD5E092E0B948731AAA02BC309722CA3E719C9CE38C9A15CD854',
    'mixed-p2': '752BE595DB68F9F30C0FE3795CCFFB1B77766F4430A371C73C937CCB09021D45',
}


def check(ok, message):
    if not ok:
        raise RuntimeError(message)


def build(game):
    game.mkdir()
    for source in ('core/BattleCore', 'scripts'):
        shutil.copytree(ROOT / source, game / source, ignore=shutil.ignore_patterns('bin', 'obj'))
    shutil.copyfile(ROOT / 'NewKOF.csproj', game / 'NewKOF.csproj')
    shutil.copyfile(HERE / 'ProjectilePeers.cs', game / 'scripts/ProjectilePeers.cs')
    (game / 'project.godot').write_text('''config_version=5
[application]
config/name="ProjectilePeers"
run/main_scene="res://ProjectilePeers.tscn"
[dotnet]
project/assembly_name="NewKOF"
''')
    (game / 'ProjectilePeers.tscn').write_text('''[gd_scene load_steps=2 format=3]
[ext_resource type="Script" path="res://scripts/ProjectilePeers.cs" id="1"]
[node name="ProjectilePeers" type="Node"]
script = ExtResource("1")
''')
    packages = Path(os.environ.get('NUGET_PACKAGES', str(Path.home() / '.nuget/packages'))).resolve()
    subprocess.run(['dotnet', 'build', 'NewKOF.csproj', '-c', 'Debug', '--source', packages,
                    '-p:NuGetAudit=false', '--nologo'], cwd=game, check=True)


def port():
    for _ in range(20):
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as a, socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as b:
            a.bind(('127.0.0.1', 0))
            p = a.getsockname()[1]
            if 1024 <= p < 65535:
                try:
                    b.bind(('127.0.0.1', p+1))
                    return p
                except OSError:
                    pass
    raise RuntimeError('No adjacent local endpoints')


def check_relay(out, last, terminal_hash, drop):
    data = json.loads((out / 'shaper.json').read_text(encoding='utf8'))
    check(data['done'] and data['ackObserved'] and data['profile'] == 'hash-hold' and
          data['round'] == 1 and data['frame'] == last == 127 and
          data['holdMs'] == HOLD_MS and data['delayMs'] == 0 and set(data['targets']) == {'1', '2'},
          'Expected both R1 F127 reliable originals to be held')
    for seat, target in data['targets'].items():
        check(target['version'] == 3 and target['hash'] == terminal_hash,
              f'Wrong terminal original for seat {seat}')
        releases = [a['releaseS'] for a in target['attempts'] if a['action'] == 'release']
        check(len(releases) == 1 and target['firstS'] + HOLD_MS / 1000 <= releases[0] <= target['ackS'],
              f'Hold, release or ACK missing for seat {seat}')
        check(target.get('copiesDropped', 0) == (3 if drop else 0),
              f'Unexpected R1 copy loss for seat {seat}')


def pair(godot, game, inputs, stem, out, last=None, drop=False):
    movie = (inputs / (stem + '.nkmr')).read_bytes()
    expected = NKMR_SHA256[stem]
    check(hashlib.sha256(movie).hexdigest().upper() == expected, f'Unexpected {stem} NKMR')
    out.mkdir()
    endpoint = port()
    peers, relay = [], None
    try:
        if last is not None:
            args = [sys.executable, '-B', HERE.parent / 'rollback_l8_relay.py', str(endpoint), out,
                    '--to', 'both', '--frame', str(last), '--hold-ms', str(HOLD_MS)]
            if drop:
                args.append('--drop-copies')
            relay = subprocess.Popen(args)
            start = time.monotonic()
            while not (out / 'shaper.json').exists():
                check(relay.poll() is None and time.monotonic() - start < 10, 'Relay failed')
                time.sleep(.05)
        for seat in range(2):
            home = out / f'home{seat}'
            home.mkdir()
            env = dict(os.environ, HOME=str(home), XDG_CONFIG_HOME=str(home), XDG_DATA_HOME=str(home),
                       XDG_CACHE_HOME=str(home), TMPDIR=str(home))
            remote = endpoint + int(seat == 1 and relay is not None)
            args = [godot, '--headless', '--audio-driver', 'Dummy', '--path', game,
                    '--log-file', home / 'godot.log', '--', str(seat), str(remote), inputs, stem, out / f'rec{seat}']
            with (out / f'peer{seat}.txt').open('wb') as log:
                peers.append(subprocess.Popen(args, env=env, stdout=log, stderr=subprocess.STDOUT))
            if seat == 0:
                time.sleep(.8)
        for peer in peers:
            check(peer.wait(timeout=65) == 0, f'Peer failed in {out}')
    finally:
        for peer in peers:
            if peer.poll() is None:
                peer.terminate()
                peer.wait(timeout=10)
        if relay:
            (out / 'finish').touch()
            check(relay.wait(timeout=5) == 0, f'Relay failure in {out}')
    receipts = []
    for seat in range(2):
        lines = (out / f'peer{seat}.txt').read_text().splitlines()
        (line,) = [s for s in lines if s.startswith('PROJECTILE_PAIR ')]
        info = json.loads(line.split(' ', 1)[1])
        (saved,) = (out / f'rec{seat}').glob('*.nkmr')
        check(info['seat'] == seat and info['nkmr'] == expected and saved.read_bytes() == movie,
              'Wrong session or nonidentical recording')
        check([r['last'] for r in info['rounds']] == [127, 127] and
              (info['frames'], info['events'], info['removals'], info['pictures']) == (256, 30, 6, 18),
              'Unexpected round, event or removal count')
        for index, r in enumerate(info['rounds']):
            check(0 < r['original'] < r['sent'] < r['received'], 'Unmatched Seal')
            if last is not None and index == 0:
                check(r['last'] == last and 0 < r['request'] < r['original'], 'Missing terminal short request')
                if drop:
                    check(r['copy'] == r['verified'] == 0, 'Unexpected terminal copy')
                else:
                    check(r['request'] < r['copy'] < r['verified'] < r['original'], 'No early terminal verification')
        receipts.append(info)
    def stable(row):
        return {key: row[key] for key in ('states', 'eventDigest', 'events', 'frames', 'pictures', 'removals', 'nkmr')}
    check(stable(receipts[0]) == stable(receipts[1]), 'Divergent confirmations')
    check([r['hash'] for r in receipts[0]['rounds']] == [r['hash'] for r in receipts[1]['rounds']], 'Terminal hashes')
    if last is not None:
        check_relay(out, last, receipts[0]['rounds'][0]['hash'], drop)
    print(out.name, json.dumps(stable(receipts[0]), sort_keys=True), [p['rounds'][0] for p in receipts], flush=True)
    return receipts[0]['rounds'][0]['last'], stable(receipts[0])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('godot', type=Path)
    parser.add_argument('exports', type=Path)
    parser.add_argument('out', type=Path)
    args = parser.parse_args()
    os.umask(0o077)
    output = args.out.resolve()
    check(not output.is_relative_to(ROOT), 'Use a fresh temporary path outside the repository')
    output.mkdir(parents=True)
    game = output / 'game'
    build(game)
    for n in (1, 2):
        stem = f'mixed-p{n}'
        common = args.godot.resolve(), game, args.exports.resolve(), stem
        last, normal = pair(*common, output / (stem+'-direct'))
        check(pair(*common, output / (stem+'-tail'), last)[1] == normal, 'Hold changed replay')
        if n == 1:
            check(pair(*common, output / (stem+'-drop'), last, True)[1] == normal, 'Drop changed replay')


if __name__ == '__main__':
    main()
