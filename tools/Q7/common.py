"""Compile the two original ZIPs through the regular CLI and bind native evidence."""
import argparse
from pathlib import Path
import os
import subprocess
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent / 'Native'))
from verify import ROOT, digest, fingerprint, guard, matrix, read, require, write


def compile_bodies(engine, archives, captures, output):
    guard(output)
    output.mkdir()
    observed = read(captures / 'native-common.json')
    packages = {digest(p.read_bytes()): p for p in archives.glob('*.zip')}
    write(output / 'domain.json', matrix.domain_for('standard'))
    results = {}
    for actor, archive_hash in observed['archives'].items():
        guard(output)
        policy = output / (actor + '.policy.json')
        write(policy, matrix.policy_for(actor, current=True))
        directory = output / actor
        subprocess.run([sys.executable, '-B', '-m', 'mugen_importer.combat',
                        '--archive', packages[archive_hash], '--source-domain', output / 'domain.json',
                        '--policy', policy, '--fighter-id', actor, '--visual-id', actor.lower(),
                        '--ikemen-root', engine, '--load-resources', '--output', directory],
                       check=True, cwd=ROOT, env=dict(os.environ, PYTHONPATH=str(ROOT / 'tools/MugenImporter')))
        report = read(directory / 'import-report.json')
        common = report['nativeCommon']
        evidence = observed['registration'][actor]
        require(report['status'] == 'incomplete' and not report['releaseAccepted'] and
                report['resourceExport'] == 'blocked-by-source' and not report.get('sourceObjectPlan')
                and not (directory / 'source-object-plan.json').exists() and not (directory / 'visual').exists()
                and not read(directory / 'fighter.json')['moves'] and not read(directory / 'binding.json')['moves'],
                'incorrectly installed incomplete common state')
        require(common['sha256'] == observed['common'] and common['engine'] == observed['engine']
                and fingerprint(common['selected']) == evidence['selectedSha256']
                and common['repeatedPositiveDefinitions'] == evidence['laterDuplicateDefinitions'] and
                len(common['shadowed']) == evidence['commonShadowed'], 'native file precedence differs')
        aliases = {}
        order = [aliases.setdefault(r['member'], r['role'].upper()) for r in common['order']]
        require(order + ['BASE'] == evidence['order'], 'state-file order drift')
        product, = common['products']
        body = product['program']
        number = body['state']
        require(evidence['root' + str(number)] == {'Role': 'BASE', 'Line': body['line'], 'State': number}
                and not (product['dependencyClosed'] or product['finalLinked']), 'wrong definition')
        edges = [edge for row in report['states'] for edge in row['dependencies'] if edge.get('provider')]
        require(all(e['adapter'] is None and not e['finalLinked'] and not e['dependencyClosed'] and
                    e['sourceSha256'] == observed['common'] for e in edges), 'false native terminal')
        results[actor] = dict(state=number, definitionLine=body['line'], blocks=len(body['blocks']),
                              instructions=sum(len(b[3]) for b in body['blocks']), program=fingerprint(body),
                              generatedEdges=sum(e['generated'] for e in edges), indexedEdges=len(edges))
    write(output / 'common.json', results)
    print(results)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    for arg in ('engine', 'archives', 'captures', 'output'):
        parser.add_argument('--' + arg, required=True, type=Path)
    compile_bodies(**vars(parser.parse_args()))
