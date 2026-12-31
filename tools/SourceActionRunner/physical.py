"""Optional test-only bridge to the pinned ordered selection and live-fact sources."""
from hashlib import sha256
from importlib.util import module_from_spec, spec_from_file_location
import json
from pathlib import Path
import subprocess
from xml.etree import ElementTree as xml

from cases import physical_trial
from fixtures import ROOT
from mugen_importer.command_bank import compile_bank as command_bank
from mugen_importer.combat import archive_inputs

HERE = Path(__file__).resolve().parent
# Read only these four files from a checkout of a774f135. Never copy or run
# another checkout's project, build scripts, tests, assemblies or package hooks.
PINS = {
    'core/BattleCore/Input/SourceCommandBank.cs': '1c4af53a37b1e8261abcf3a4440e5dbfed2ab37c8e6736e7b802b12c15596156',
    'core/BattleCore/Combat/SourceOrderedSelection.cs': 'f97ceac13556c8534899a93ac8c5c6db8ba54f4dd30bbb44ae6fa65ec284e9e0',
    'core/BattleCore/Combat/SourceLiveRouteFacts.cs': 'b97065add941a1b4e784196e70983007e7a79a9e29870cfe9e0ba4a98c67622b',
    'tools/MugenImporter/mugen_importer/ordered_selection.py': 'ec1fd440b14c7c298990197e36600d2879f7cffa69fed904d6566aad4010f18b',
}


def sample_inputs(index):
    # World directions are mirrored for the opposing seat. The only expected
    # event is a first winner on the last physical sample.
    variations = [
        ('jab', [128], {}), ('distant-jab', [128], dict(gap=125)),
        ('crouch', [18], dict(previous=11)), ('near-kick', [32], {}),
        ('far-kick', [32], dict(gap=104, floats=[0]*7+[.75]+[0]*32)),
        ('at-threshold', [32], dict(gap=59)), ('before-threshold', [32], dict(gap=58.75)),
        ('two-buttons', [160], dict(gap=90)), ('strong', [256], {}),
        ('motion', [2, 10, 8, 136], {}), ('held-then-jab', [8, 8, 136], {}),
    ]
    tapes = ([('jab', [128], {}), ('double', [256], {}), ('run', [16], {}), ('pose', [32], {})],
             variations, variations, [('slide', [16], {})], [('directional', [8, 136], {})],
             [('motion', [2, 10, 8, 136], {})])
    for face in (1, -1):
        for name, keys, params in tapes[index]:
            if face == -1:
                keys = [(k & ~12) | ((k & 4) << 1) | ((k & 8) >> 1) for k in keys]
            for seat in (0, 1):
                yield dict(name=f'{name}/P{seat+1}/{face:+d}', keys=keys, facing=face,
                           seat=seat, seed=1, power=200, gap=45) | params


def wire(value):
    return json.dumps(value, sort_keys=True, separators=(',', ':')).encode()


class LiveProbe:
    def __init__(self, root, out):
        out.mkdir()
        for name, pin in PINS.items():
            data = (root/name).read_bytes().replace(b'\r\n', b'\n')
            if sha256(data).hexdigest() != pin:
                raise ValueError('unexpected live source ' + name)
            (out/Path(name).name).write_bytes(data)

        spec = spec_from_file_location('mugen_importer.ordered_selection', out/'ordered_selection.py')
        module = module_from_spec(spec)
        spec.loader.exec_module(module)
        self.compile_selection = module.compile_selection

        project = xml.Element('Project', Sdk='Microsoft.NET.Sdk')
        props = xml.SubElement(project, 'PropertyGroup')
        for key, value in dict(TargetFramework='net8.0', OutputType='Exe', ImplicitUsings='enable',
                               Nullable='enable', EnableDefaultCompileItems='false', StartupObject='LiveProbe').items():
            xml.SubElement(props, key).text = value
        items = xml.SubElement(project, 'ItemGroup')
        core = ROOT/'core/BattleCore'
        files = [p for p in core.rglob('*.cs') if not {'obj', 'bin'}.intersection(p.relative_to(core).parts)
                 and p.relative_to(ROOT).as_posix() not in PINS]
        files.extend(out/Path(name).name for name in PINS if name.endswith('.cs'))
        files.extend([HERE/'ActionCheck/Program.cs', HERE/'LiveProbe.cs'])
        for path in sorted(files):
            xml.SubElement(items, 'Compile', Include=str(path))
        xml.ElementTree(project).write(out/'Live.csproj', encoding='utf-8')
        subprocess.run(['dotnet', 'build', out/'Live.csproj', '-c', 'Release'], check=True)
        self.dll = out/'bin/Release/net8.0/Live.dll'

    def run(self, own, bank, archive, engine, profile, trials, observe):
        requests = [physical_trial(t, profile) for t in trials]
        definition = bank['definition'].replace('\\', '/')
        src, air, _, meta = archive_inputs(archive, definition)
        command = wire(command_bank(archive, engine, True, definition))
        plan = wire(self.compile_selection(src, air, command, meta['zipSha256']))
        (own/'commands.json').write_bytes(command)
        (own/'selector.json').write_bytes(plan)
        (own/'physical.json').write_bytes(wire(requests))
        with (own/'live.log').open('xb') as log:
            run = subprocess.run(['dotnet', self.dll, own], stdout=log, stderr=subprocess.STDOUT, cwd=own, timeout=180)
        if run.returncode:
            raise ValueError(f'live selection or execution refused, see {own/"live.log"}')
        results = json.loads((own/'live.json').read_bytes())
        counts = dict(matched=0, refused=0, comparedTicks=0, observedNeutral=0, liveContexts=0, choices=[], issues=[])
        for i, (request, actual) in enumerate(zip(requests, results, strict=True)):
            q = dict(request['initial'], keys=request['keys'], seat=request['seat'])
            del q['state']
            boundary = len(q['keys']) - 1
            n = len(actual['rows'])
            refusal = actual['refusal']
            if (actual['name'] != q['name'] or n > q['ticks'] + boundary or
                    (n < q['ticks'] + boundary) != bool(refusal) or
                    (n > boundary and (actual['state'] is None or actual['rows'][boundary]['selected'] != actual['state']))):
                raise ValueError('incomplete physical selection or execution')
            if refusal:
                counts['refused'] += 1
                counts['issues'].append(dict(case=i, name=q['name'], prefix=n, state=actual['state'],
                                             positivePrefix=max(0, n - boundary), reason=refusal))
                q['limit'] = n
            if not n:
                continue
            expected = observe(q, own/f'physical-{i}')
            if len(expected) != n:
                raise AssertionError(('physical trace length', i, q['name'], n, len(expected)))
            for tick, (a, b) in enumerate(zip(actual['rows'], expected, strict=True)):
                if sorted(a['commands']) != sorted(b['commands']) or a['selected'] != b['selected']:
                    raise AssertionError(('native command or selection mismatch', i, q['name'], tick))
                if a['step'] != b['step']:
                    diff = {k: [a['step'].get(k), b['step'].get(k)] for k in a['step'].keys() | b['step'].keys()
                            if a['step'].get(k) != b['step'].get(k)}
                    raise AssertionError(('live', i, q['name'], tick, diff))
            counts['liveContexts'] += len(expected)
            counts['comparedTicks'] += max(0, n - boundary)
            if refusal:
                continue
            counts['choices'].append(dict(name=actual['name'], state=actual['state'], tick=boundary))
            counts['matched'] += 1
            if any(r['step']['state'] in (0, 11) and r['step']['ctrl'] for r in expected[boundary:]):
                counts['observedNeutral'] += 1
        if not results:
            raise ValueError('no physical trials')
        return counts
