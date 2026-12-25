"""Export a clean, fixed engine tree and add observation points. Build offline."""
import argparse
import hashlib
import io
import json
import os
from pathlib import Path
import shutil
import subprocess

HERE = Path(__file__).resolve().parent
BUILD = HERE.parents[2] / 'build'
PIN = '5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0'
BINARY = 'Ikemen_Root.exe'
CREATE_FLAGS = getattr(subprocess, 'CREATE_NO_WINDOW', 0)


def private(path):
    path = path.resolve()
    if BUILD.resolve() not in path.parents:
        raise ValueError('choose a private subdirectory of build/')
    return path


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def instrument(engine):
    # Positions always refer to the *original* 5dac5ca, before the given line.
    edits = {
        'compiler.go': {
            7163: 'auditLoad(c.playerNo, filename)',
            7223: 'auditHeader := c.i+1',
            7255: 'c.block.auditSite = fmt.Sprintf("%s@%d", auditFile(filename), c.i)',
            7484: 'sbc.block.auditSites = append(sbc.block.auditSites, c.block.auditSite)',
            7490: 'sbc.block.auditSites = append(sbc.block.auditSites, c.block.auditSite)',
            7500: 'auditDefinition(c.playerNo, filename, c.stateNo, auditHeader, sbc)',
        },
        'bytecode.go': {
            2542: 'auditCommand(c, cmdName.ToS(), ok)',
            2550: 'auditCommand(c, cmdName.ToS(), ok)',
            5036: 'auditSite string\nauditSites []string',
            5060: 'defer auditBlock(b.auditSite)()',
            5066: 'auditGate(c, b.auditSite, "repeat")',
            5073: 'auditGate(c, b.auditSite, "hitpause")',
            5093: 'auditGate(c, b.auditSite, "persistent")',
            5194: 'auditGate(c, b.auditSite, "no")',
            5199: 'auditGate(c, b.auditSite, "yes")',
            5200: 'auditInside(c, b, auditIndex)',
            5207: 'if auditIndex < len(b.auditSites) { if _, nested := sc.(*StateBlock); !nested { auditGate(c, b.auditSites[auditIndex], "direct") } }',
            16933: 'defer auditScope(c, sb, true)()',
            16964: 'defer auditScope(c, sb, false)()',
        },
        'char.go': {
            6824: 'auditChange(c, no, pn)',
            9382: 'auditDistance(c, dist)',
            13942: 'auditBuffer(c, act, hpbuf, pausebuf, winbuf)',
            14004: 'auditBegin()',
            14020: 'auditPrepare(c)',
        },
        'input.go': {2825: 'buttons = auditInput(char, buttons)'},
        'system.go': {
            2538: 'auditReset(p[0], "before")',
            2540: 'auditReset(p[0], "cleared")',
            2545: 'auditReset(p[0], "ready")',
            2834: 'defer auditEnd()',
        },
        'system_sdl.go': {},
        'util_desktop.go': {
            21: 'fmt.Fprintln(os.Stderr, message); return',
            25: 'fmt.Fprintln(os.Stderr, message); return',
            30: 'fmt.Fprintln(os.Stderr, message); return false',
        },
    }
    for key, field, get, store, add, span in [
            ('v', 'cnsvar', 8260, 8354, 8398, 8491),
            ('f', 'cnsfvar', 8275, 8364, 8412, 8495),
            ('s', 'cnssysvar', 8288, 8374, 8426, 8499),
            ('g', 'cnssysfvar', 8301, 8384, 8440, 8503)]:
        edits['char.go'].update({
            get: f'auditVar(c, "read", "{key}", i, val, ok)',
            store: f'auditVar(c, "set", "{key}", i, v, true)',
            add: f'auditVar(c, "add", "{key}", i, c.{field}[i], true)',
            span: f'auditRange(c, "{key}", first, last, val)',
        })
    replacements = {
        ('bytecode.go', 5199): ('for _, sc := range b.ctrls', 'for auditIndex, sc := range b.ctrls'),
        ('system_sdl.go', 121): ('sdl.WINDOW_SHOWN', 'sdl.WINDOW_HIDDEN'),
    }
    for name, inserts in edits.items():
        path = engine / 'src' / name
        lines = path.read_text('utf-8').split('\n')
        for (file, pos), (old, new) in replacements.items():
            if file == name:
                if lines[pos - 1].count(old) != 1:
                    raise ValueError(f'unexpected source at {name}:{pos}')
                lines[pos - 1] = lines[pos - 1].replace(old, new)
        for pos, code in inserts.items():
            lines[pos - 1] = code + '\n' + lines[pos - 1]
        path.write_text('\n'.join(lines), encoding='utf-8', newline='\n')
    probe = engine / 'src/root_probe.go'
    probe.write_text((HERE / probe.name).read_text('utf-8'), encoding='utf-8', newline='\n')
    return {name: sha(engine / 'src' / name) for name in [*edits, probe.name]}


def build(repo, libs, engine):
    engine = private(engine)
    git = ['git', '-C', str(repo), '--no-lazy-fetch']
    selection = ['src', 'data', 'font', 'external', 'go.mod', 'go.sum']
    entries = subprocess.check_output([*git, 'ls-tree', '-r', '-z', PIN, '--', *selection],
                                      creationflags=CREATE_FLAGS).rstrip(b'\0').split(b'\0')
    files = {}
    for item in entries:
        meta, name = item.split(b'\t')
        mode, kind, oid = meta.split()
        if mode not in (b'100644', b'100755') or kind != b'blob':
            raise ValueError('unexpected non-file in pinned tree')
        files[name.decode('utf-8')] = oid
    # Read only required blobs, even in a partial checkout. Ignore the working tree.
    archive = io.BytesIO(subprocess.check_output([*git, 'cat-file', '--batch'],
                         input=b'\n'.join(files.values()) + b'\n', creationflags=CREATE_FLAGS))
    engine.mkdir(parents=True, exist_ok=False)
    for name, oid in files.items():
        header = archive.readline().split()
        if header[:2] != [oid, b'blob']:
            raise ValueError(f'missing pinned engine file {name}')
        path = engine / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(archive.read(int(header[2])))
        if archive.read(1) != b'\n':
            raise ValueError('incomplete git stream')
    (engine / 'lib').mkdir()
    for file in libs.iterdir():
        if not file.is_symlink() and file.is_file() and file.suffix.lower() == '.dll':
            shutil.copyfile(file, engine / 'lib' / file.name)
    fingerprint = {
        'pin': PIN,
        'observedSources': instrument(engine),
        'dll': {file.name: sha(file) for file in (engine / 'lib').iterdir()},
        'fallback': sha(engine / 'data/common1.cns.zss'),
        'mod': sha(engine / 'go.mod'),
        'sum': sha(engine / 'go.sum'),
    }
    env = dict(os.environ, GOTOOLCHAIN='local', GOENV='off', GOPROXY='off', GOSUMDB='off',
               GOTELEMETRY='off', CGO_ENABLED='1')
    flags = ['go', 'build', '-mod=readonly', '-trimpath', '-buildvcs=false',
             '-ldflags', '-s -w -X main.Version=5dac5ca-root', '-o', BINARY, './src']
    fingerprint['build'] = flags
    fingerprint['go'] = subprocess.check_output(['go', 'version'], env=env, text=True,
                                                 creationflags=CREATE_FLAGS).strip()
    with (engine / 'build.log').open('wb') as log:
        subprocess.run(flags, cwd=engine, env=env, stdout=log, stderr=subprocess.STDOUT,
                       creationflags=CREATE_FLAGS, check=True)
    fingerprint['binary'] = sha(engine / BINARY)
    (engine / 'fingerprint.json').write_text(json.dumps(fingerprint, sort_keys=True, indent=2) + '\n',
                                              encoding='ascii', newline='\n')
    print(fingerprint['binary'])


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--repo', type=Path, required=True)
    parser.add_argument('--libs', type=Path, required=True)
    parser.add_argument('--engine', type=Path, required=True)
    args = parser.parse_args()
    build(args.repo, args.libs, args.engine)
