"""Select observations for the candidate/contrast matrix, never instructions to the engine."""
from catalog import pack

# Each pair compares actual recordings. Round 2 of K-round is the intro contrast.
SELECTION = {
    'T': {160: ('start', 'idle'), 200: ('far', 'near'), 205: ('near', 'far'),
          215: ('y', 'far-y'), 230: ('long-a', 'a'), 235: ('a', 'long-a'), 245: ('b', 'far-b'),
          400: ('low-x', 'near'), 410: ('low-y', 'y'), 430: ('low-a', 'a'),
          600: ('air-x', 'empty-jump'), 630: ('air-a', 'empty-jump'),
          12: ('down', 'idle'), 101: ('dash', 'stop')},
    'Z': {195: ('start', 'idle'), 101: ('stop', 'walk'), 200: ('far', 'near'), 205: ('near', 'far'),
          400: ('low', 'near')},
    'K': {190: ('near', 'round'), 910: ('mode', 'default'), 200: ('far', 'near'),
          205: ('near', 'far'), 430: ('low', 'flat-a'), 400: ('low-x', 'near')},
    'R': {195: ('start', 'idle'), 200: ('far', 'near'), 205: ('near', 'far'), 400: ('low', 'near')},
    'D': {195: ('start', 'idle'), 101: ('stop', 'walk'), 200: ('far', 'near'), 201: ('near', 'far'),
          400: ('low', 'near')},
}


def follow(code, number, rows):
    example, other = (f'{code}-{s}' for s in SELECTION[code][number])
    contrast_round = 2 if (code, number) == ('K', 190) else 1
    if any(e['run'] == other and e['r'] == contrast_round and e['to'] == number for e in rows['changes']):
        raise ValueError(f'{other}: not a negative control for {number}')
    selected = [e for e in rows['changes'] if e['run'] == example]
    index = next(i for i, e in enumerate(selected) if e['to'] == number)
    hit = selected[index]
    aliases = {e['run']: e['intro'] for e in rows['runs']}
    source = [r for r in rows['intro-' + code] if r['run'] == aliases[example]]
    source.extend(r for r in rows['frames-' + code] if r['run'] == example)
    ready = next(row for row in source[hit['f']:] if row['end'] == 0 and row['endCtrl'] == 1)
    path = [e for e in selected[index:] if e['f'] <= ready['f']]
    initialized = next(row for row in source[hit['f']:] if 'i' + str(number) in row['path'].split('|'))
    if initialized['f'] > ready['f'] or path[-1]['to'] != 0:
        raise ValueError(f'{example}: incomplete selection trace')
    return dict(sample=example, frame=hit['f'], t=hit['t'], source=hit['site'],
                initialized=initialized['f'], returnFrame=path[-1]['f'], controlledFrame=ready['f'],
                controlledT=ready['t'], contrast=other, contrastRound=contrast_round,
                events=pack(f"{e['f']}/{e['old']}>{e['to']}/{e['site']}" for e in path))
