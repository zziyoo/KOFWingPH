"""Bounded installed root NoAirGuard source certificate, not a general flag clock.

The sole optional companion is the independently certified constant defense.
No conditional assertions, redirect, enabled expressions, or other writers.
"""
FLAG = 'constantNoAirGuard'
_SIMPLE_DOMAIN = {'schemaVersion', 'entryPostures', 'nativeTerminals',
                  'maximumLoopFrames', FLAG, 'constantOnHitDefense'}


def check_configuration(domain, policy):
    if FLAG in domain and type(domain[FLAG]) is not bool:
        raise ValueError(FLAG+' must be boolean')
    if not domain.get(FLAG):
        return
    if set(domain) - _SIMPLE_DOMAIN:
        raise ValueError(FLAG+' requires the simple root-only registry domain')
    movement = policy['fighter'].get('movement')
    if not isinstance(movement, dict) or 'noAirGuard' in movement:
        raise ValueError(FLAG+' requires movement without an authored noAirGuard override')


def inspect(ir, allow_defense=False):
    sites = [(state, c) for state in ir['states'] for c in state['controllers']
             if c['type'] == 'assertspecial']
    minus_two = [state for state in ir['states'] if state['number'] == -2]
    row = sites[0][1] if sites else {'file':'source-domain','line':None}

    def reject(reason):
        return None, None, dict(file=row['file'],line=row['line'],field=FLAG,reason=reason)

    if len(sites) != 1 or len(minus_two) != 1:
        return reject('requires exactly one AssertSpecial and one -2 state in the source corpus')
    state, c = sites[0]
    expected_types = ['assertspecial','defencemulset'] if allow_defense else ['assertspecial']
    if (state is not minus_two[0] or state['entries'] or
            sorted(x['type'] for x in state['controllers']) != expected_types):
        return reject('NoAirGuard needs a plain -2 containing only separately opted-in constant globals')
    if any(section['title'].startswith(('state ','statedef ')) for section in ir['otherSections']):
        return reject('orphan state sections prevent a complete NoAirGuard certificate')
    entries = dict(c['entries'])
    required = {'type','trigger1','flag','ignorehitpause'}
    if (len(entries) != len(c['entries']) or not required <= entries.keys() or
            set(entries) - required - {'persistent'} or entries['trigger1'] != '1' or
            entries['flag'].lower() != 'noairguard' or entries['ignorehitpause'] != '1' or
            entries.get('persistent','1') != '1'):
        return reject('requires unconditional local persistent AssertSpecial flag=noairguard, ignorehitpause=1')
    return c, dict(file=c['file'],line=c['line'],state=-2,
                   flag='noairguard',scope='installed-root-noairguard-after-initial-global-pass',
                   finalLinked=False,coreVerified=False,windowsVerified=False), None
