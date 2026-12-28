"""Private first-round product for an owned normal helper with KeyCtrl=1."""
import re

from mugen_importer.common_states import require
from mugen_importer.expressions import parse_expression


def _site(row, child):
    guards, groups, params = [], {}, {}
    for key, value in row['entries']:
        if key == 'triggerall':
            require(not groups, 'late switch triggerall')
            guards.append(parse_expression(value).document())
        elif re.fullmatch(r'trigger[1-9][0-9]*', key):
            index = int(key[7:])
            require(index in (len(groups), len(groups) + 1), 'switch trigger order')
            groups.setdefault(index, []).append(parse_expression(value).document())
        else:
            require(key not in params, 'duplicate switch field')
            params[key] = value
    kind = row['type']
    require(groups and params.pop('type', '').lower() == kind, 'incomplete switch controller')
    if kind == 'helper':
        require(params.pop('name', '') and params == dict(helpertype='Normal', stateno=str(child),
                id=str(child), pos='0,0', keyctrl='1', pausemovetime='2147483647',
                supermovetime='2147483647', persistent='0'), 'unproved switch birth')
        effect = dict(state=child, id=child, position=[0, 0], normal=True, keyCtrl=1,
                      pause=int(params['pausemovetime']), superPause=int(params['supermovetime']), persistent=0)
    elif kind == 'changestate':
        require(set(params) == {'value'} and re.fullmatch(r'[1-9][0-9]{0,6}', params['value']),
                'unproved switch command target')
        effect = dict(target=int(params['value']))
    elif kind == 'selfstate':
        require(params == {'value': '0'}, 'unproved switch escape')
        effect = dict(target=0)
    elif kind == 'varset':
        require(set(params) == {'var(59)'} and params['var(59)'] in ('-1', '1'), 'unproved switch bank')
        effect = dict(slot=59, value=int(params['var(59)']))
    else:
        require(kind == 'destroyself' and not params, 'unproved switch effect')
        effect = {}
    return dict(line=row['line'], kind=kind, all=guards, groups=list(groups.values()), effect=effect)


def compile_switch(ir):
    """Compile the actual owner -1 table separately for the child command bank."""
    info = ir['sourceInfo']

    def body(number):
        matches = [s for s in ir['states'] if s['number'] == number]
        require(len(matches) == 1 and matches[0]['file'] in info['stateCompilerMembers'],
                'missing or ambiguous switch library')
        row, = matches
        lines = [c['line'] for c in row['controllers']]
        require(lines and lines == sorted(set(lines)) and lines[0] > row['line'] and
                all(c['file'] == row['file'] for c in row['controllers']), 'switch owner/order drift')
        return row

    entry, child, cmd = body(5900), body(20000), body(-1)
    require(entry['controllers'][0]['type'] == 'helper' and
            sum(c['type'] == 'helper' for c in entry['controllers']) == 1, 'switch creation order')
    birth = _site(entry['controllers'][0], child['number'])
    require(not birth['all'] and birth['groups'] == [[parse_expression(v).document() for v in
            ('!NumHelper(20000)', '!var(59)', 'RoundsExisted=0')]], 'unproved first-round entry')
    header = dict(child['entries'])
    require(len(child['entries']) == 2 and header == dict(anim='9999', ctrl='0') and
            [c['type'] for c in child['controllers']] == ['selfstate', 'varset', 'destroyself', 'varset'],
            'unproved switch state')
    matches = [a for a in ir['actions'] if a['action'] == int(header['anim'])]
    require(len(matches) == 1 and not matches[0]['collisions'] and matches[0]['loop_start'] is None and
            [f['time'] for f in matches[0]['frames']] == [-1], 'unproved switch AIR')
    require(cmd['file'] == info['commandMember'] and not cmd['entries'] and len(cmd['controllers']) == 42 and
            all(c['type'] == 'changestate' for c in cmd['controllers']), 'unproved switch -1')
    commands = []
    for name, physical in (('fwd', 'F'), ('back', 'B'), ('x', 'x'),
                           ('holdfwd', '/$F'), ('holdback', '/$B'), ('holdx', '/$x')):
        matches = [c for c in ir['commands'] if dict(c['entries']).get('name') == f'"{name}"']
        require(len(matches) == 1 and matches[0]['file'] == cmd['file'] and len(matches[0]['entries']) == 3 and
                dict(matches[0]['entries']) == dict(name=f'"{name}"', command=physical, time='1'),
                'unproved switch command')
        commands.append(dict(name=name, line=matches[0]['line'], input=physical, time=1))
    return dict(state=child['number'], line=child['line'], header=header,
                ownerSha256=ir['sourceFiles'][child['file']], birthOwner=ir['sourceFiles'][entry['file']],
                birth=birth, commandOwner=ir['sourceFiles'][cmd['file']], commands=commands,
                animation=dict(action=int(header['anim']), durations=[-1]),
                minusOne=[_site(c, child['number']) for c in cmd['controllers']],
                controllers=[_site(c, child['number']) for c in child['controllers']])
