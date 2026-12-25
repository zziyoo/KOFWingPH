"""Lossless frame clocks and selection order, sparse root maps, aggregate observed access sites."""
from collections import Counter, defaultdict
from hashlib import sha256
import re

from catalog import KINDS, PHASES, pack

VERDICTS = {'yes': 'Y', 'direct': 'D', 'no': 'N', 'hitpause': 'H', 'repeat': 'R', 'persistent': 'P'}
SAFE_CMD = re.compile(r'(?:[abcxyzs]|hold_?(?:[abcxyzs]|down|up|fwd|back|xy)|fwd|back|start|FF|BB|AI|'
                      r'first|second|chain|interrupt|selfpause|recovery)', re.I)


def command(name):
    if SAFE_CMD.fullmatch(name):
        return name
    return 'c-' + sha256(name.encode()).hexdigest()[:12]


def actor(name):
    return name.partition('#')[0]


def bank(maps):
    return {kind + slot: val for kind, cells in zip(KINDS.values(), maps, strict=True)
            for slot, val in (cells or {}).items()}


def difference(old, new):
    return pack(f"{slot}={new.get(slot, '_')}" for slot in sorted(old.keys() | new.keys())
                if old.get(slot) != new.get(slot))


def var_token(event):
    _, _, _, caller, owner, op, kind, idx, value, present = event
    flag = {'set': '=', 'add': '+', 'read': '?'}[op]
    return f"{owner}.{kind}{idx}{flag}{value}{'' if present else '~'}"


def sequence(event):
    if event[0] == 'I':
        return 'i' + str(event[1])
    if event[0] == 'S':
        return 's' + str(event[6])
    if event[0] == 'P':
        return str(event[1]) + ('*' if event[7] else '') + ('?' if event[6] else '')
    return ''


class Stat:
    def __init__(self, first, value):
        self.first = first
        self.first_value = value
        self.minimum = value
        self.maximum = value
        self.count = 0
        self.missing = 0
        self.paused = 0
        self.hitpause = 0

    def add(self, value, missing, snap):
        self.minimum = min(self.minimum, value)
        self.maximum = max(self.maximum, value)
        self.count += 1
        self.missing += missing
        self.paused += snap[3]
        self.hitpause += snap[4] > 0

    def row(self):
        return dict(count=self.count, absent=self.missing, pause=self.paused, hitpause=self.hitpause,
                    first=self.first, firstValue=self.first_value, minimum=self.minimum, maximum=self.maximum)


class Recorder:
    def __init__(self, catalog):
        self.catalog = catalog
        self.code = catalog.code
        self.stats = {}
        self.slots = {}
        self.patterns = {}
        self.executions = Counter()
        self.tables = defaultdict(list)
        self.slot_use = Counter()
        self.register = {state: {key: idx for idx, key in enumerate(catalog.orders[state])}
                         for state in PHASES}
        self.commands = set()
        self.counts = Counter()

    def pattern(self, phase, gates, hitpause):
        seq = ['.'] * len(self.register[phase])
        for key, verdict in gates:
            idx = self.register[phase][key]
            if seq[idx] != '.':
                raise ValueError('duplicate decision in a single phase')
            seq[idx] = VERDICTS[verdict]
        token = ''.join(seq)
        key = phase, token
        if key not in self.patterns:
            label = self.code + str(len(self.patterns) + 1)
            self.patterns[key] = label
            self.tables['patterns'].append(dict(case=self.code, pattern=label, state=phase,
                                                decisions=token, passed=pack(s for s, v in gates if v in ('yes', 'direct'))))
        label = self.patterns[key]
        self.executions[label, bool(hitpause)] += 1
        return label

    def site_totals(self):
        totals = defaultdict(Counter)
        for group in self.tables['patterns']:
            label = group['pattern']
            during = self.executions[label, True]
            count = self.executions[label, False] + during
            group.update(calls=count, hitpause=during)
            for site, result in zip(self.catalog.orders[group['state']], group['decisions'], strict=True):
                totals[site][result] += count
                if result in 'YD':
                    totals[site]['hitPass'] += during
        chosen = Counter(e['site'] for e in self.tables['changes'] if e['context'] in PHASES)
        for site, counts in totals.items():
            yield site, dict(passed=counts['Y'] + counts['D'], failed=counts['N'], skipped=counts['.'],
                             blocked=counts['H'] + counts['R'] + counts['P'], hitPass=counts['hitPass'],
                             selected=chosen[site])

    def variables(self, event, at, snapshot):
        _, state, site, caller, owner, op, kind, idx, value, present = event
        key = state, site, actor(caller), actor(owner), op, kind + str(idx)
        if key not in self.stats:
            self.stats[key] = Stat(at, value)
        self.stats[key].add(value, not present, snapshot)
        if owner == 'r':
            slot = key[-1]
            if slot not in self.slots:
                self.slots[slot] = Stat(at, value)
            self.slots[slot].add(value, not present, snapshot)
            self.slot_use[slot, op] += 1

    def finish(self):
        for key, stat in self.stats.items():
            state, site, caller, owner, op, slot = key
            self.tables['access'].append(dict(case=self.code, context=state, site=site,
                                              actor=caller, owner=owner, op=op, slot=slot, **stat.row()))
        for slot, stat in sorted(self.slots.items()):
            self.tables['root-values'].append(dict(case=self.code, slot=slot, reads=self.slot_use[slot, 'read'],
                                                    sets=self.slot_use[slot, 'set'], adds=self.slot_use[slot, 'add'],
                                                    **stat.row()))
        for name, time, buf, hp, pause in self.catalog.meta['commands']:
            if name in self.commands:
                self.tables['commands'].append(dict(case=self.code, command=command(name), time=time,
                                                    buffer=buf, hitpause=int(hp), pauseEnd=int(pause)))

    def observe(self, name, row, prior):
        f = row['begin']
        stamp = f'{name}/{f}'
        keys = dict(run=name, f=f, r=row['round'], t=row['t'])
        begin, *sampled, prepared = row['pre']
        if begin[0] != 'B' or prepared[0] != 'A':
            raise ValueError(f'{stamp}: unexpected capture order')
        cmd = next((e for e in sampled if e[0] == 'C'), None)
        flags = '-' if not cmd else ''.join(str(int(x)) for x in cmd[1:5])
        active = cmd[-1] if cmd else {}
        self.commands.update(active)
        buffer = pack(f'{command(k)}={v}' for k, v in sorted(active.items()))
        snap = prepared[1]
        after = row['p1']
        peer = row['p2']
        init = bank(prepared[2:6])
        end = bank(row['vars'])
        for reset in row.get('resets') or []:
            self.tables['reset'].append(dict(**keys, step=reset[0], cells=difference({}, bank(reset[1:]))))
        if row['t'] == 0 or f == 0 or row.get('resets'):
            for phase, cells in [('prepared', init), ('end', end)]:
                self.tables['reset'].append(dict(**keys, step=phase, cells=difference({}, cells)))
        self.counts['frames'] += 1
        if snap[3]:
            self.counts['pause'] += 1
        if snap[4]:
            self.counts['hitpause'] += 1
        if snap[21]:
            self.counts['shake'] += 1

        sections = []
        reads = defaultdict(list)
        predicates = {}
        seen = []
        ordered = []
        active_phase = None
        events = row['pre'][1:-1] + row['events']
        for idx, event in enumerate(events):
            tag = event[0]
            if tag in ('P', 'I', 'S'):
                ordered.append(sequence(event))
            if tag == 'P':
                active_phase = event[1]
                if active_phase in PHASES:
                    sections.append((active_phase, [], event[5]))
                    if active_phase == -1:
                        seen.append((event[2], event[3], int(event[4])))
                reads.clear()
                predicates.clear()
            elif tag == 'G':
                if event[1] in PHASES:
                    if active_phase != event[1]:
                        raise ValueError(f'{stamp}: unexpected nested controller')
                    sections[-1][1].append((event[2], event[3]))
                predicates[event[2]] = event[3]
            elif tag == 'V':
                self.variables(event, stamp, snap)
                if event[3] == 'r':
                    reads[event[2]].append(var_token(event))
            elif tag == 'R':
                self.tables['ranges'].append(dict(**keys, seq=idx, context=event[1], site=event[2],
                                                  actor=event[3], owner=event[4], kind=event[5],
                                                  first=event[6], last=event[7], value=event[8]))
            elif tag == 'Q':
                reads[event[2]].append(f'{command(event[4])}?{int(event[5])}')
            elif tag == 'D':
                reads[event[2]].append(f'dist={event[3]}')
            elif tag == 'S':
                _, state, site, who, old, time, target, owner, control, hp, contact, animtime = event
                if not site and who == '-' and idx < len(sampled):
                    location = 'prepare'
                elif not site and who == '-':
                    location = 'engine'
                else:
                    location = site or 'common'
                self.tables['changes'].append(dict(**keys, seq=idx, actor=who, context=state if who != '-' else '',
                                                   site=location, old=old, time=time, to=target, owner=owner,
                                                   ctrlAtSelect=int(control), hp=hp, contact=contact, animTime=animtime,
                                                   gate=predicates.get(site, ''), evaluated=pack(reads.get(site, []))))
        if len(seen) > 1:
            self.counts['repeat'] += 1
        if snap[3] and sections:
            raise ValueError(f'{stamp}: native pause gate contradicted')
        if len(ordered) == 0:
            raise ValueError(f'{stamp}: absent action')
        patterns = pack(self.pattern(state, values, hp) for state, values, hp in sections)
        self.witnesses(keys, events, bool(row.get('resets')))
        record = dict(**keys, rs=begin[1], k1=row['input'][0], k2=row['input'][1], flags=flags, buf=buffer,
                      pause=begin[2], super=begin[3], before=begin[5][0], state=snap[0], time=snap[1],
                      ctrl=int(snap[2]), owner=prepared[6], keyctrl=''.join(str(int(flag)) for flag in prepared[7]),
                      player=int(prepared[8]), pose=snap[17] + snap[18], paused=int(snap[3]),
                      hp=snap[4], shake=snap[21], moveTime=snap[19], superMove=snap[20], contact=snap[5],
                      hit=snap[6], guard=snap[7], anim=snap[8], elem=snap[9], animTime=snap[10],
                      path=pack(ordered), masks=patterns,
                      ihp=''.join(str(int(e[8])) for e in events if e[0] == 'P' and e[1] in PHASES),
                      end=after[0], endTime=after[1],
                      endCtrl=int(after[2]), pending=int(after[16]), endHp=after[4], endContact=after[5],
                      life=after[11], power=after[12], x=after[13], y=after[14], face=after[15],
                      p2=peer[0], p2Life=peer[11], p2X=peer[13], atStart=difference(prior, init),
                      atEnd=difference(init, end))
        return record, end

    def witnesses(self, keys, events, resetting):
        # Exact ordered witnesses at selected crossings. No game variable is used to choose a route.
        name = keys['run']
        t = keys['t']
        f = keys['f']
        spans = {
            'F-order': [(8, 8), (15, 22)], 'F-control': [(15, 18)], 'F-clock': [(36, 44)],
            'F-foreign': [(11, 11), (17, 17)], 'T-buffer': [(29, 32)],
            'T-intercept': [(31, 31)], 'T-early': [(22, 22), (31, 31)],
            'T-repeat': [(27, 27)], 'T-repeat-prev': [(25, 26)], 'T-repeat-edge': [(26, 26)],
            'T-dash': [(12, 12)], 'T-stop': [(12, 12)], 'T-near': [(9, 9)], 'T-before': [(28, 28)],
            'Z-foreign': [(9, 11), (17, 17)], 'D-repeat9': [(17, 18)], 'D-repeat10': [(18, 18)],
            'Z-link-last': [(14, 14)], 'Z-link-late': [(15, 15)],
            'T-round': [(170, 170), (203, 203)], 'R-round': [(333, 333)],
            'K-mode': [(8, 8), (29, 29)], 'K-default': [(8, 8)], 'K-single': [(8, 8)],
        }
        focus = any(lo <= t <= hi for lo, hi in spans.get(name, []))
        focus |= name.endswith(('-near', '-far', '-inside', '-outside', '-start')) and t == 8
        focus |= name.endswith(('-before', '-reversal')) and t == 29
        focus |= name.endswith(('-cancel', '-miss', '-block', 'contact4', '-link')) and t in (12, 15, 16, 19, 20, 22)
        focus |= name in ('Z-window-hit', 'R-low-edge', 'R-low-over') and t in (12, 15, 22)
        focus |= name.endswith('-round') and (resetting or t == 0)
        focus |= name in ('Z-near', 'K-near', 'R-near', 'D-near') and f in (0, 1)
        focus |= name in ('T-near', 'T-dash', 'K-mode', 'K-default') and f in (0, 1)
        if not focus:
            return
        # Restrict large command scans to evaluated state changes and competing routes.
        changes = {e[2] for e in events if e[0] == 'S'}
        targets = {12, 100, 101, 110, 160, 190, 195, 200, 201, 205, 215, 230, 235, 245,
                   260, 265, 400, 410, 430, 600, 630, 910, 911, 912}
        for idx, event in enumerate(events):
            tag = event[0]
            if tag in ('P', 'I', 'S'):
                kind = tag
                site = event[2] if tag == 'S' else ''
                text = sequence(event)
            elif tag in ('Q', 'D', 'G', 'V'):
                site = event[2]
                section = self.catalog.sections.get(site)
                route = section and section.kind in ('changestate', 'selfstate') and section.get('value').isdigit()
                candidate = route and int(section.get('value')) in targets
                write = tag == 'V' and event[5] != 'read'
                if not (self.code == 'F' or site in changes or write or (candidate and event[1] == -1)):
                    continue
                if tag == 'Q':
                    text = f'{command(event[4])}?{int(event[5])}'
                elif tag == 'D':
                    text = f'dist={event[3]}'
                elif tag == 'G':
                    text = event[3]
                else:
                    text = f'{event[3]}>{var_token(event)}'
                kind = tag
            else:
                continue
            self.tables['witness-' + self.code].append(dict(**keys, seq=idx, kind=kind,
                                                            context=event[1], site=site, fact=text))
