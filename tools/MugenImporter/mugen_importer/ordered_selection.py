"""Compile the unique authored legacy CMD state -1 into ordered data, not admission."""
from hashlib import sha256
import json
import re

from .expressions import parse_expression, ExpressionError, Expr
from .state200 import read_sections
from .command_bank import ENGINE, COMPILER_PIN, need


def expression(raw):
    try:
        return parse_expression(raw).document()
    except ExpressionError as error:
        return Expr('unsupported', str(error)).document()


def controller(sec):
    all_, groups, attrs, gaps, effect_gaps = [], {}, {}, [], []
    for key, value in sec.entries:
        if key == 'triggerall':
            all_.append(expression(value))
        elif re.fullmatch(r'trigger[1-9]\d*', key):
            group = int(key[7:])
            if group > 128:
                gaps.append('trigger group outside budget')
            else:
                groups.setdefault(group, []).append(expression(value))
        elif key.startswith('trigger'):
            gaps.append('unknown trigger field')
        elif key in attrs:
            (gaps if key in ('type','ignorehitpause','persistent') else effect_gaps).append('ambiguous repeated controller field')
        else:
            attrs[key] = value
    if not groups or sorted(groups) != list(range(1, len(groups) + 1)):
        gaps.append('noncontiguous numbered trigger groups')
    if len(all_) + sum(map(len, groups.values())) > 128:
        gaps.append('controller trigger budget exceeded')
    kind = attrs.pop('type', '').lower()
    pause = attrs.pop('ignorehitpause', '0')
    if re.fullmatch(r'[+-]?\d{1,10}', pause) is None:
        gaps.append('unproved ignorehitpause')
        pause = '0'
    # The pinned CNS compiler disregards persistent on negative states.
    attrs.pop('persistent', None)
    effect = {'kind': kind}
    if kind == 'changestate' and 'value' in attrs and set(attrs) <= {'value', 'anim', 'ctrl'}:
        effect['destination'] = expression(attrs['value'])
        for field in ('anim', 'ctrl'):
            if field in attrs:
                effect[field] = expression(attrs[field])
    elif kind in ('varset', 'varadd'):
        # The pinned legacy varSetSub only consumes the variable target and
        # value; these two old motion fields are native-ignored parameters.
        compatibility={k:attrs.pop(k) for k in ('pausemovetime','supermovetime') if k in attrs
                       and re.fullmatch(r'[+-]?\d{1,10}',attrs[k])}
        if compatibility:effect['ignoredLegacyFields']=compatibility
        if set(attrs) == {'v', 'value'}:
            effect.update(index=expression(attrs['v']), value=expression(attrs['value']))
        elif len(attrs) == 1 and (match := re.fullmatch(r'var\((\d+)\)', next(iter(attrs)))):
            effect.update(index=expression(match[1]), value=expression(next(iter(attrs.values()))))
        else:
            effect = {'kind': 'unsupported', 'sourceKind': kind}
    elif kind != 'null' or attrs:
        effect = {'kind': 'unsupported', 'sourceKind': kind}
    if effect_gaps:
        effect={'kind':'unsupported','sourceKind':kind,'reason':'; '.join(effect_gaps)}
    return dict(line=sec.line, all=all_, groups=[groups[x] for x in sorted(groups)],
                ignoreHitPause=int(pause) != 0, gap='; '.join(gaps), effect=effect)


def compile_selection(sources, air, bank_wire, archive):
    bank = json.loads(bank_wire)
    info = getattr(sources, 'source_info', {})
    member = info.get('commandMember')
    need(member in sources and not info.get('coordinateScopeError'), 'unproved DEF command owner')
    need(bank['schema'] == 'source-command-bank-v1' and bank['engine'] == ENGINE and
         bank['compilerSource'] == COMPILER_PIN and bank['legacy'] and bank['archive'] == archive and
         bank['commandSource'] == sha256(sources[member].encode()).hexdigest(), 'command/selection source mismatch')
    defs = []
    for name, source in sources.items():
        if name.lower().endswith('.zss'):
            raise ValueError('unproved ZSS global ordering')
        sections = read_sections(source)
        for idx, sec in enumerate(sections):
            if sec.title == 'statedef -1':
                defs.append((name, sections, idx))
    need(len(defs) == 1 and defs[0][0] == member, 'state -1 must have one proved authored CMD owner')
    _, sections, start = defs[0]
    rows = []
    for sec in sections[start+1:]:
        if sec.title.startswith('statedef '):
            break
        if sec.title.startswith('state '):
            rows.append(controller(sec))
    need(0 < len(rows) <= 4096, 'invalid selection controller inventory')
    return dict(schema='source-ordered-selection-v1', engine=ENGINE, archive=archive,
                commandBank=sha256(bank_wire).hexdigest(), source=bank['commandSource'],
                controllers=rows, scope='authored root state -1 only; caller owns eligibility, live facts and state execution; no roster admission')
