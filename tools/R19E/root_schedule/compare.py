"""Join standard registry diagnostics to native CNS sites by phase, member SHA and source line."""
import argparse
from collections import Counter, defaultdict
from hashlib import sha256
from pathlib import Path
import zipfile

from baseline import SLOT
from catalog import pack
from export import csv_file
from sample import private, read
from verify import read_table
from analyze import replay, site


def diagnostic(gap):
    if 'state' in gap:
        # Primary failures are indexed by the destination state in candidates.csv.
        return ''
    reason = gap['reason']
    stage = gap.get('stage')
    if stage == 'root-route':
        return 'root-slot' if SLOT.fullmatch(reason) else 'other-route'
    if stage:
        return stage
    if gap['field'] == 'global':
        return 'unconverted' if reason.startswith('unconverted global controller or dynamic route:') else 'preemption'
    if gap['field'] == 'entry':
        return 'absent-route' if reason.startswith('entry route references') else 'competition'
    return gap['field']


def compare(work, bundle):
    receipt = read(work / 'standard-receipt.json')
    plans = read(work / 'standard.json')['cases']
    sources = {r['label']: r for r in read_table(bundle / 'sources.csv')}
    order = list(read_table(bundle / 'order.csv'))
    records = []
    for result, case, trial in zip(replay(work, 'standard'), plans, receipt['cases'], strict=True):
        label, ir, _, report = result
        source = sources[label]
        code = source['case']
        if trial['archiveSha256'] != source['archive'] or trial['definitionSha256'] != source['definition']:
            raise ValueError(f'{code}: archive or definition differs from the native trial')
        hashes = dict(pair.split('=') for pair in source['inputs'].split('|'))
        phases = {}
        with zipfile.ZipFile(work / case['archive']) as archive:
            for state in ir['states']:
                phase = state['number']
                if phase >= 0:
                    continue
                if phase in phases:
                    raise ValueError(f'{code}: ambiguous phase {phase}')
                digest = sha256(archive.read(state['file'])).hexdigest()
                phases[phase] = digest, state['controllers']
        indexed = defaultdict(list)
        for gap in report['gaps']:
            category = diagnostic(gap)
            if category:
                indexed[site(gap)].append((category, gap))
        local = [r for r in order if r['case'] == code]
        if len(local) != sum(len(group) for _, group in phases.values()):
            raise ValueError(f'{code}: native and registry site counts differ')
        for row in local:
            key, line = row['site'].split('@')
            digest, controls = phases[int(row['state'])]
            control = controls[int(row['ordinal']) - 1]
            if digest != hashes[key] or control['line'] != int(line) or control['type'] != row['type']:
                raise ValueError(f"{code}: differing source at {row['site']}")
            findings = indexed[site(control)]
            tags = sorted(tag for tag, _ in findings)
            slots = [SLOT.fullmatch(g['reason'])[1] for tag, g in findings if tag == 'root-slot']
            record = {k: row[k] for k in ('case', 'state', 'site', 'type', 'target', 'passed', 'hitPass', 'selected')}
            records.append(dict(**record, diagnostics=pack(tags), routeSlots=pack(sorted(slots))))
        for tag in ['unconverted', 'root-slot', 'global-writer', 'global-writer-range', 'global-controller']:
            expected = sum(diagnostic(g) == tag for g in report['gaps'])
            found = sum(r['diagnostics'].split('|').count(tag) for r in records if r['case'] == code)
            if expected != found:
                raise ValueError(f'{code}: {tag} not fully located')
        print(label, len(local), 'matched sites', flush=True)
    return records


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--standard', type=Path, required=True)
    parser.add_argument('--bundle', type=Path, required=True)
    parser.add_argument('--out', type=Path, required=True)
    args = parser.parse_args()
    data = compare(private(args.standard), args.bundle)
    csv_file(private(args.out), data)
    tags = Counter(t for r in data for t in set(r['diagnostics'].split('|')) if t)
    for tag, count in tags.most_common():
        subset = [r for r in data if tag in r['diagnostics'].split('|')]
        print(tag, count, 'sites,', sum(int(r['passed']) > 0 for r in subset), 'passed,',
              sum(int(r['selected']) > 0 for r in subset), 'selected')
