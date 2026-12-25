"""Offline checks and frame queries for the published tables. Requires only Python."""
import argparse
from collections import Counter, defaultdict
import csv
from hashlib import sha256
import json
from pathlib import Path

DEFAULT = Path(__file__).resolve().parents[3] / 'docs/r19-root-scheduling/evidence'


def require(condition, message):
    if not condition:
        raise ValueError(message)


def read_table(path):
    with path.open(encoding='ascii', newline='') as stream:
        yield from csv.DictReader(stream)


def parts(text):
    return text.split('|') if text else []


def apply(cells, text):
    for token in parts(text):
        key, value = token.split('=')
        if value == '_':
            del cells[key]
        else:
            cells[key] = value


class Bundle:
    def __init__(self, path):
        self.path = path
        self.proof = json.loads((path / 'manifest.json').read_bytes())
        self.runs = {r['run']: r for r in self.table('runs')}
        self.patterns = {r['pattern']: r for r in self.table('patterns')}
        self.order = defaultdict(list)
        for row in self.table('order'):
            self.order[row['case'], row['state']].append(row['site'])

    def table(self, key):
        return read_table(self.path / (key + '.csv'))

    def reconstruct(self, name, pages):
        run = self.runs[name]
        cells = {}
        for section in [pages[run['intro'], 'intro'], pages[name, 'frames']]:
            for row in section:
                apply(cells, row['atStart'])
                apply(cells, row['atEnd'])
                yield row, cells

    def pages(self, code):
        pages = defaultdict(list)
        for phase in ['intro', 'frames']:
            for record in self.table(f'{phase}-{code}'):
                pages[record['run'], phase].append(record)
        return pages

    def gate(self, row, site):
        results = []
        for token in parts(row['masks']):
            pattern = self.patterns[token]
            sites = self.order[pattern['case'], pattern['state']]
            if site in sites:
                results.append(pattern['decisions'][sites.index(site)])
        return '/'.join(results)

    def show(self, args):
        for row, cells in self.reconstruct(args.run, self.pages(args.run[0])):
            instant = int(row['f'] if args.absolute else row['t'])
            if not args.start <= instant <= args.stop or int(row['r']) != args.round:
                continue
            print(f"f{row['f']} r{row['r']} t{row['t']}  {row['k1'] or '.'}/{row['k2'] or '.'} "
                  f"buf[{row['buf']}] P/S/H={row['pause']}/{row['super']}/{row['hp']} "
                  f"{row['state']}({row['time']}) ctrl={row['ctrl']}  {row['path']}  "
                  f"=> {row['end']}({row['endTime']}) ctrl={row['endCtrl']}",
                  *(f"{s}={cells.get(s, '_')}" for s in args.slot),
                  *(f'{s}={self.gate(row, s) or "-"}' for s in args.site))

    def verify(self):
        for key, spec in self.proof['tables'].items():
            digest = sha256((self.path / f'{key}.csv').read_bytes().replace(b'\r\n', b'\n')).hexdigest()
            require(digest == spec['sha256'], f'{key}: digest mismatch')
            require(sum(1 for _ in self.table(key)) == spec['rows'], f'{key}: invalid row count')
        require(self.proof['pin'] == '5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0', 'different Ikemen')
        require(len(self.runs) == self.proof['trials'], 'incomplete run index')
        for name, digest in self.proof['fixture'].items():
            source = Path(__file__).with_name('fixture') / name
            require(sha256(source.read_bytes().replace(b'\r\n', b'\n')).hexdigest() == digest,
                    f'{name}: control fixture changed')
        self.retention()
        targets = list(self.table('candidates'))
        selected = Counter(e['case'] for e in targets if e['original'] == '1')
        require(selected == Counter(T=14, Z=2, K=2, R=1, D=2), 'changed shortlist')
        require(len(targets) == 34, 'missing cross-character normal samples')
        for pattern in self.patterns.values():
            orders = self.order[pattern['case'], pattern['state']]
            require(len(pattern['decisions']) == len(orders), 'mask length differs from compiler order')
        changes = defaultdict(list)
        counts = Counter()
        for row in self.table('changes'):
            changes[row['run'], row['f']].append('s' + row['to'])
            if row['context'] in ('-3', '-2', '-1'):
                counts[row['run'][0], row['site']] += 1
        calls = Counter()
        total = 0
        for code in 'TZKRDF':
            pages = self.pages(code)
            live = {}
            for name, spec in self.runs.items():
                if name[0] != code:
                    continue
                count = 0
                for index, (row, cells) in enumerate(self.reconstruct(name, pages)):
                    count += 1
                    where = f'{name}/{index}'
                    require(index == int(row['f']), f'{where}: missing frame')
                    path = parts(row['path'])
                    require([s for s in path if s.startswith('s')] == changes[name, row['f']], where)
                    phases = [s.rstrip('*?') for s in path if s.rstrip('*?') in ('-3', '-2', '-1')]
                    calls.update(parts(row['masks']))
                    masks = [self.patterns[x] for x in parts(row['masks'])]
                    require(all(m['case'] == code for m in masks), where)
                    require(phases == [m['state'] for m in masks] and len(phases) == len(row['ihp']), where)
                    if row['paused'] == '1':
                        require(not phases, f'{where}: negative states active during freeze')
                    if row['r'] == '1' and int(row['t']) >= 0:
                        live[name, int(row['t'])] = (row, cells.copy() if code == 'F' else None)
                    if index == 0:
                        require(row['before'] == '5900', f'{where}: unexpected startup')
                require(count == int(spec['frames']), f'{name}: unexpected trace length')
                total += count
            for target in targets:
                if target['case'] != code:
                    continue
                name = target['sample']
                number = target['state']
                require('s' + number in changes[name, target['frame']], f'{name}: absent selection {number}')
                records = pages[self.runs[name]['intro'], 'intro'] + pages[name, 'frames']
                require('i' + number in parts(records[int(target['initialized'])]['path']), name)
                require('s0' in changes[name, target['returnFrame']], f'{name}: absent return')
                end = records[int(target['controlledFrame'])]
                require(end['end'] == '0' and end['endCtrl'] == '1', f'{name}: incomplete return')
                contrast = target['contrast']
                negative = pages[self.runs[contrast]['intro'], 'intro'] + pages[contrast, 'frames']
                require(not any('s' + number in parts(r['path']) for r in negative if r['r'] == target['contrastRound']),
                        f'{contrast}: contrast selects {number}')
            if code == 'F':
                self.fixture(live)
            else:
                self.game(live, code, targets)
        self.site_counts(calls, counts)
        require(total == self.proof['ticks'], 'unexpected frame total')
        print(f"{len(self.runs)} trials, {total} ticks, 21 candidates, 13 additional attacks, fixture checks passed")

    def site_counts(self, calls, counts):
        totals = defaultdict(Counter)
        for label, data in self.patterns.items():
            require(calls[label] == int(data['calls']), label)
            code = data['case']
            sites = self.order[code, data['state']]
            for site, result in zip(sites, data['decisions'], strict=True):
                totals[code, site][result] += calls[label]
                if result in 'YD':
                    totals[code, site]['hp'] += int(data['hitpause'])
        for row in self.table('order'):
            key = row['case'], row['site']
            total = totals[key]
            measured = [total['Y'] + total['D'], total['N'], total['.'], total['H'] + total['R'] + total['P'],
                        total['hp'], counts[key]]
            fields = ['passed', 'failed', 'skipped', 'blocked', 'hitPass', 'selected']
            require(measured == [int(row[field]) for field in fields], f'{key}: inconsistent decisions')

    def retention(self):
        sources = {r['case']: r for r in self.table('sources')}
        cleared = Counter()
        for row in self.table('reset'):
            name = row['run']
            if row['step'] == 'before':
                prior = {}
                apply(prior, row['cells'])
                if row['r'] == '1':
                    require(not prior, f'{name}: unexpected initial values')
            elif row['step'] == 'cleared':
                cells = {}
                apply(cells, row['cells'])
                for kind, field in [('v', 'intIndex'), ('f', 'floatIndex')]:
                    limit = int(sources[name[0]][field])
                    retained = {k: v for k, v in prior.items() if k[0] == kind and int(k[1:]) >= limit}
                    require(retained == {k: v for k, v in cells.items() if k[0] == kind},
                            f'{name}: retention differs from {field}')
                cleared[name] += 1
        for name, data in self.runs.items():
            require(cleared[name] == len(parts(data['t0'])), f'{name}: incomplete round data')

    def fixture(self, live):
        row, cells = live['F-order', 8]
        require('s703|-1?|s704|i704' in row['path'] and 'i703' not in row['path'], 'pending replacement')
        require([cells[k] for k in ['v0', 'v2', 'v3', 'v6']] == ['9'] * 4 and 'v5' not in cells,
                'same-frame read-after-write')
        row, cells = live['F-order', 15]
        require(row['end'] == '701' and 'second=1' in row['buf'], 'first accepted command')
        require(cells['v4'] == '1' and 'v8' not in cells, 'side effect in failed condition')
        require(live['F-order', 18][0]['pending'] == '1' and 'i705' in live['F-order', 22][0]['path'],
                'deferred initialization during hitpause')
        require(live['F-control', 18][0]['end'] == '701', 'whiff selected a hit-only interruption')
        require(self.gate(live['F-order', 19][0], 'CMD@47') == 'R', 'same-index suppression')
        row, cells = live['F-clock', 42]
        require((cells['v0'], cells['v1'], cells['v10'], cells['v11']) == ('29', '23', '1', '4'),
                'independent hitpause and persistent clocks')
        require([live['F-allow', t][0]['paused'] for t in range(9, 16)] == list('0001111'),
                'movetime exception')
        require(live['F-foreign', 11][0]['owner'] == '1' and live['F-foreign', 11][0]['path'] == '-4|-2|780*|-10',
                'foreign state owner')
        require(live['F-own', 11][1]['v0'] == '12' and live['F-foreign', 11][1]['v0'] == '9', 'foreign control')
        clear, = [r for r in self.table('reset') if r['run'] == 'F-round' and r['r'] == '2' and r['step'] == 'cleared']
        retained = {}
        apply(retained, clear['cells'])
        require(retained.get('v4') == '1' and retained.get('f2') == '9' and not {'v3', 'f1'} & retained.keys(),
                'round boundary retention')

    def game(self, live, code, targets):
        button = '201' if code == 'D' else '205'
        require(live[code + '-inside', 8][0]['end'] == button, 'inside boundary ' + code)
        require(live[code + '-outside', 8][0]['end'] == '200', 'outside boundary ' + code)
        require(live[code + '-pause', 16][0]['end'] == '0', 'early Pause input ' + code)
        for case, t in [('pause', 38), ('late', 16)]:
            require(live[code + '-' + case, t][0]['end'] == button, 'pause end buffer ' + code)
        route = next(r['source'] for r in targets if r['case'] == code and r['state'] == button)
        for suffix, success in [('hurt', False), ('before', code == 'T'), ('reversal', True)]:
            name = code + '-' + suffix
            row = live[name, 29][0]
            require(self.gate(row, route) == ('N/Y' if success else 'N/N'), name)
            require(row['end'] == (button if success else '0'), name)
        # Regression expectations, only evaluated after the independent recordings.
        cases = {
            'T': [('buffer', 31, 's215'), ('early', 31, 's0'), ('repeat-prev', 26, 's205')],
            'Z': [('window-hit', 22, 's265'), ('window-miss', 12, 's260'), ('link-block', 12, 's265'),
                  ('link-last', 14, 's265'), ('link-late', 22, 's0')],
            'K': [('mode', 8, 's910'), ('default', 8, 's215'), ('max', 527, 's313'),
                  ('contact4', 20, 's400'), ('no-contact4', 14, 's12')],
            'R': [('low-edge', 22, 's205'), ('low-over', 22, 's200'), ('block', 22, 's205'), ('miss', 22, 's11')],
            'D': [('miss', 15, 's200'), ('cancel', 20, 's200'), ('repeat9', 18, 's0'), ('repeat10', 18, 's200')],
        }
        for tag, instant, expected in cases[code]:
            name = code + '-' + tag
            require(expected in parts(live[name, instant][0]['path']), f'{name}: missing {expected}')
        if code in ('Z', 'R'):
            name = 'Z-link-block' if code == 'Z' else 'R-block'
            row = live[name, 12 if code == 'Z' else 22][0]
            require((row['contact'], row['hit'], row['guard']) == ('1', '0', '1'), name)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--bundle', type=Path, default=DEFAULT)
    parser.add_argument('--run')
    parser.add_argument('--absolute', action='store_true')
    parser.add_argument('--round', type=int, default=1)
    parser.add_argument('--start', type=int, default=0)
    parser.add_argument('--stop', type=int, default=40)
    parser.add_argument('--site', nargs='+', default=[])
    parser.add_argument('--slot', nargs='+', default=[])
    options = parser.parse_args()
    data = Bundle(options.bundle)
    if options.run:
        data.show(options)
    else:
        data.verify()
