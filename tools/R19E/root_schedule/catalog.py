"""Index accepted CNS sites with their original line numbers. Never emit script text."""
from collections import Counter, defaultdict
from dataclasses import dataclass
import re

from sample import LABELS, sha

SLOT = re.compile(r'(?<!\w)(sysfvar|sysvar|fvar|var)\((\d+)\)')
KINDS = {'var': 'v', 'fvar': 'f', 'sysvar': 's', 'sysfvar': 'g'}
OWNER = re.compile(r'(root|parent|helper|enemynear|enemy|partner|target|playerid|p2)(?:\((?:[^()]|\([^()]*\))*\))?,$')
NUMBER = re.compile(r'[+-]?(?:\d+(?:\.\d*)?|\.\d+)')
WRITERS = {'varset', 'varadd', 'parentvarset', 'parentvaradd', 'rootvarset', 'rootvaradd', 'varrandom'}
PHASES = (-3, -2, -1)
TRANSITIONS = {'changestate', 'selfstate'}


def pack(items):
    return '|'.join(map(str, items))


def family(name, index):
    return KINDS[name] + str(int(index))


def fields(lines, header):
    start = int(header.split('@')[1])
    for pos, line in enumerate(lines[start:], start + 1):
        code = line.partition(';')[0].strip().lower()
        if code.startswith('['):
            break
        if '=' in code:
            left, right = code.split('=', 1)
            yield pos, re.sub(r'\s+', '', left), re.sub(r'\s+', '', right)


@dataclass
class Section:
    state: int
    site: str
    lines: list
    kind: str

    def get(self, key, default=''):
        return next((value for _, name, value in self.lines if name == key), default)

    def triggers(self):
        return [(pos, key, value) for pos, key, value in self.lines if key.startswith('trigger')]

    def variables(self):
        # Static occurrences, not an evaluator. "local" is lexical, never proof of ownership.
        for pos, key, value in self.lines:
            if key == 'type' or (self.kind == 'null' and not key.startswith('trigger')):
                continue
            if self.kind in WRITERS and (key in ('v', 'fv') or SLOT.fullmatch(key)):
                if key in ('v', 'fv'):
                    slot = family('var' if key == 'v' else 'fvar', value)
                    rhs = self.get('value')
                else:
                    slot = family(*SLOT.fullmatch(key).groups())
                    rhs = value
                owner = 'parent' if self.kind.startswith('parent') else 'root' if self.kind.startswith('root') else 'local'
                operation = 'random' if self.kind == 'varrandom' else 'add' if self.kind.endswith('add') else 'set'
                literal = rhs if operation == 'set' and NUMBER.fullmatch(rhs) else ''
                yield slot, pos, owner, operation, literal
            text = re.sub(r'"[^"]*"', '""', value)
            for match in SLOT.finditer(text):
                direction = OWNER.search(text[:match.start()])
                owner = direction[1] if direction else 'local'
                operation = 'assign' if text[match.end():].startswith(':=') else 'read'
                yield family(*match.groups()), pos, owner, operation, ''

    def inputs(self):
        conditions = ' '.join(value for _, _, value in self.triggers())
        flags = {
            'cmd': r'\bcommand\b', 'ctrl': r'\bctrl\b', 'posture': r'\b(?:statetype|movetype)\b',
            'state': r'\b(?:stateno|prevstateno)\b', 'round': r'\b(?:roundstate|roundno|teammode)\b',
            'clock': r'\b(?:time|gametime|hitpausetime)\b', 'anim': r'\b(?:animtime|anim|animelem\w*)\b',
            'contact': r'\b(?:movecontact|movehit|moveguarded)\b', 'gap': r'\bp2(?:body)?dist[xy]\b',
            'helper': r'\b(?:numhelper|helper|ishelper)\b', 'opponent': r'\b(?:enemy\w*|p[24]\w+)\b',
            'rng': r'\brandom\b', 'power': r'\bpower(?:max)?\b', 'life': r'\blife(?:max)?\b',
        }
        return pack(name for name, pattern in flags.items() if re.search(pattern, conditions))


class Catalog:
    def __init__(self, code, source, meta, engine):
        self.code = code
        self.meta = meta
        self.sections = {}
        self.headers = {}
        self.orders = {}
        self.files = []
        self.digests = {}
        self.boundaries = {}
        contents = {}
        directory = engine / 'chars' / source['entry'].split('/')[0]
        for role, name in source['inputs'].items():
            if role.startswith('ST') or role in ('CMD', 'CNS', 'DEF', 'ANIM'):
                path = directory / name
                self.digests[role] = sha(path)
                # ASCII grammar, LF positions match the compiler's SplitAndTrim.
                contents[role] = path.read_bytes().decode('latin1').split('\n')
        for index, line in enumerate(contents.get('CNS', contents['ST']), 1):
            match = re.match(r'\s*((?:int|float)persistindex)\s*=', line, re.I)
            if match:
                self.boundaries[match[1].lower()] = index
        for row in meta['loads']:
            if row[0] == 'file':
                self.files.append(row[1])
                continue
            _, role, state, number, locations = row
            header = f'{role}@{number}'
            if not re.match(r'\s*\[statedef\s+' + str(state) + r'\s*\]',
                            contents[role][number - 1], re.I):
                raise ValueError(f'header mismatch {code} {header}')
            self.headers[state] = Section(state, header, list(fields(contents[role], header)), 'header')
            self.orders[state] = locations or []
            for site in self.orders[state]:
                body = list(fields(contents[site.split('@')[0]], site))
                kind = next(value for _, name, value in body if name == 'type')
                self.sections[site] = Section(state, site, body, kind)
        if not all(phase in self.headers for phase in PHASES):
            raise ValueError('incomplete compiled negative states')

    def rows(self):
        references = defaultdict(set)
        counts = Counter()
        for block in [*self.headers.values(), *self.sections.values()]:
            for slot, pos, owner, operation, literal in block.variables():
                key = (slot, block.state if block.state < 0 else 'current', owner, operation)
                token = f'{block.site}.{pos}'
                if block.state >= 0:
                    token = f'{block.state}/{token}'
                if literal:
                    token += '=' + literal
                references[key].add(token)
                counts[key] += 1
        for key in sorted(references, key=str):
            slot, group, owner, operation = key
            yield 'static-slots', dict(case=self.code, slot=slot, phase=group, prefix=owner,
                                       op=operation, uses=counts[key], locations=pack(sorted(references[key])))
        for phase in PHASES:
            blocks = [self.sections[site] for site in self.orders[phase]]
            changes = [b for b in blocks if b.kind in TRANSITIONS]
            refs = [entry for b in blocks for entry in b.variables()]
            yield 'negative', dict(case=self.code, state=phase, header=self.headers[phase].site,
                                   compiled=len(blocks), changes=len(changes),
                                   dynamic=sum(not b.get('value').isdigit() for b in changes),
                                   ihp=sum(b.get('ignorehitpause', '0') != '0' for b in blocks),
                                   persistent=sum(b.get('persistent', '1') != '1' for b in blocks),
                                   inline=sum(e[3] == 'assign' for e in refs),
                                   readSlots=pack(sorted({e[0] for e in refs if e[3] == 'read'})),
                                   writtenSlots=pack(sorted({e[0] for e in refs if e[3] != 'read'})))
            for order, block in enumerate(blocks, 1):
                target = block.get('value') if block.kind in TRANSITIONS else ''
                guards = Counter(name for _, name, _ in block.triggers())
                yield 'order', dict(case=self.code, state=phase, ordinal=order, site=block.site,
                                    type=block.kind, target=target if target.isdigit() else '*' if target else '',
                                    all=guards['triggerall'], groups=len(guards.keys() - {'triggerall'}),
                                    ihp=block.get('ignorehitpause', '0'),
                                    persistent=block.get('persistent', '1'),
                                    slots=pack(sorted({e[0] for e in block.variables()})),
                                    gates=block.inputs() if target else '')

    def edges(self, number):
        incoming = []
        outgoing = []
        for block in self.sections.values():
            if block.kind not in TRANSITIONS:
                continue
            value = block.get('value')
            if value == str(number):
                incoming.append(f'{block.state}/{block.site}')
            if block.state == number:
                outgoing.append(f"{block.site}/{value if value.isdigit() else '*'}")
        return dict(header=self.headers[number].site, literalIn=pack(incoming), localOut=pack(outgoing))

    def identity(self, source):
        return dict(case=self.code, label=LABELS[self.code], archive=source.get('archive', ''),
                    definition=source.get('definition', ''), firstTrialFiles=pack(self.files),
                    inputs=pack(f'{key}={digest}' for key, digest in sorted(self.digests.items())),
                    mugen='.'.join(map(str, self.meta['ver'])), intIndex=self.meta['int'],
                    intLine=self.boundaries['intpersistindex'], floatIndex=self.meta['float'],
                    floatLine=self.boundaries['floatpersistindex'])
