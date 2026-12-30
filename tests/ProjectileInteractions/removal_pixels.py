"""Compare public Boot removal sprites on Linux X11 with Mesa llvmpipe and Pillow.

Run in an isolated local X display with TCP disabled. Reuses removal_duel's
synthetic CLI fixtures, key inputs and assertions. No screenshots are retained.
"""
import argparse
from hashlib import sha256
import json
import os
from pathlib import Path
import re
import subprocess
from tempfile import TemporaryDirectory
from unittest.mock import patch

from PIL import Image, ImageChops

import removal_duel as duel
from removal_duel import check


AUDIT = re.compile(r'^\[(EntityAudit|VisualAudit|PowerAudit|ProjectileContactAudit|'
                   r'ProjectileBoxAudit|ProjectileRemovalStep)\]')
STATES = range(24, 35)


def capture(binary, game, args, home):
    home.mkdir()
    command = [binary, '--display-driver', 'x11', '--rendering-method', 'gl_compatibility',
               '--rendering-driver', 'opengl3', '--audio-driver', 'Dummy', '--disable-vsync',
               '--path', game, *args, f'--capture-dir={home}', '--capture-start=33', '--capture-end=43']
    env = dict(os.environ, LIBGL_ALWAYS_SOFTWARE='1', XDG_DATA_HOME=str(home), APPDATA=str(home),
               XDG_CONFIG_HOME=str(home), XDG_CACHE_HOME=str(home))
    run = subprocess.run(command, cwd=game, env=env, timeout=180, capture_output=True, text=True)
    log = run.stdout + run.stderr
    errors = [line for line in log.splitlines() if line.startswith(('ERROR:', 'SCRIPT ERROR:'))]
    check(run.returncode == 0 and not errors, f'Godot exit {run.returncode}: {errors or log[-800:]}')
    check(re.search(r'^OpenGL API .*Compatibility .*llvmpipe', log, re.M), 'expected Mesa llvmpipe')
    rows = re.findall(r'^\[FrameCapture\] render=(\d+) state=(\d+) .* result=Ok$', log, re.M)
    check(rows == [(str(n+9), str(n)) for n in STATES], 'missing or mistimed captures')
    return log


def frame(folder, state):
    return folder / f'render-{state+9:05}-state-{state:05}.png'


def verify(binary, project, tmp):
    game = tmp / 'game'
    check(sha256(duel.ATLAS.read_bytes()).hexdigest() ==
          '4d4ed46ba89ccfac71d650f0d5ff5886912b496f138cc6753d8d89103bc5e9d6', 'unexpected fixture')
    visuals = {v: duel.import_actors(game, v) for v in ('contact', 'expired')}
    duel.stage_runtime(binary, project, game)
    receipts = {}

    def play(name, case, variant='contact', missing=False):
        folder = tmp / name
        audit = []

        def draw(binary, game, args, home):
            log = capture(binary, game, args, folder)
            audit.extend(line for line in log.splitlines() if AUDIT.match(line))
            return log

        with patch.object(duel, 'run', draw):
            duel.duel(binary, game, variant, visuals[variant], case, '-missing' if missing else '')
        check(audit, 'no battle audit')
        digest = sha256()
        for n in STATES:
            path = frame(folder, n)
            with Image.open(path) as image:
                check(image.size == (1280, 720), 'expected 1280x720')
            digest.update(path.read_bytes())
        receipts[name] = dict(pngSha256=digest.hexdigest(), auditRows=len(audit),
                              auditSha256=sha256(('\n'.join(audit)+'\n').encode()).hexdigest())

    play('hit', 'p1-touch')
    play('repeat', 'p1-touch')
    check(receipts['hit'] == receipts['repeat'], 'repeated Boot diverged')
    play('clash', 'p1-clash')
    play('mirror', 'p1-touch-mirror')
    play('expire', 'p1-expired', 'expired')

    # Only the binding of our disposable P1 fixture changes. Keep its flight
    # and idle clips valid to catch a fallback or a sprite stuck after contact.
    path = game / 'data/imported-characters' / visuals['contact'][0] / 'binding.json'
    binding = json.loads(path.read_text(encoding='utf8'))
    del binding['clips']['projectileHit_WaveProbe0Projectile9']
    duel.write(path, binding)
    play('missing', 'p1-touch', missing=True)
    check(receipts['missing']['auditSha256'] == receipts['hit']['auditSha256'],
          'visual binding changed battle audit')
    for n in STATES:
        baseline, control = (frame(tmp / tag, n) for tag in ('hit', 'missing'))
        check(baseline.read_bytes() == frame(tmp / 'repeat', n).read_bytes(), f'frame {n} changed')
        if n not in (30, 31, 32):
            check(baseline.read_bytes() == control.read_bytes(), f'stale removal at state {n}')
            continue
        with Image.open(baseline) as a, Image.open(control) as b:
            diff = ImageChops.difference(a.convert('RGB'), b.convert('RGB'))
            box = diff.getbbox()
            check(box and 650 <= box[0] < box[2] <= 662 and 494 <= box[1] < box[3] <= 506,
                  f'unexpected impact region at state {n}: {box}')
            check(sum(k for k, rgb in diff.crop(box).getcolors() if any(rgb)) == 4,
                  f'expected four fixture pixels at state {n}')
    print(json.dumps(dict(captures=len(receipts)*len(STATES), cases=receipts), sort_keys=True))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--binary', type=Path, required=True)
    parser.add_argument('--project', type=Path, required=True, help='built and imported Debug project')
    opts = parser.parse_args()
    with TemporaryDirectory(prefix='removal-pixels-') as folder:
        verify(opts.binary.resolve(), opts.project.resolve(), Path(folder))
