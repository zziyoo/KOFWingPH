"""Strict source proof for one immutable, local -2 DefenceMulSet.

Only explicit onHit=1/mulType=0 is supported; no version-dependent default
or runtime variable/health controller is inferred. The existing root runtime
holds an installed exact ratio, not a general source controller interpreter.
"""
import re
from fractions import Fraction

FIELD = 'hitDefOnHitDefenseMultiplier'
FLAG = 'constantOnHitDefense'
_SIMPLE_DOMAIN = {'schemaVersion', 'entryPostures', 'nativeTerminals',
                  'maximumLoopFrames', FLAG, 'constantNoAirGuard'}
_UNITY = {'numerator': 1, 'denominator': 1}


def check_configuration(domain, policy):
    if FLAG in domain and type(domain[FLAG]) is not bool:
        raise ValueError(FLAG+' must be boolean')
    if not domain.get(FLAG):
        return
    if set(domain) - _SIMPLE_DOMAIN:
        raise ValueError(FLAG+' requires the simple root-only registry domain')
    fighter = policy['fighter']
    if FIELD in fighter:
        raise ValueError(FLAG+' may not override an authored policy ratio')
    rules = fighter.get('damageRules')
    if rules is not None and (not isinstance(rules, dict) or
                              any(rules.get(key) != _UNITY for key in
                                  ('defenseMultiplier','hitstunDefenseMultiplier'))):
        raise ValueError(FLAG+' requires unity legacy receiver defense ratios')


def inspect(ir, allow_guard=False):
    """Return the unique source controller and its receipt, or a source gap."""
    sites = [(state, c) for state in ir['states'] for c in state['controllers']
             if c['type'] == 'defencemulset']
    minus_two = [state for state in ir['states'] if state['number'] == -2]
    row = sites[0][1] if sites else {'file':'source-domain','line':None}
    def reject(reason):
        return None, None, dict(file=row['file'],line=row['line'],field=FLAG,reason=reason)
    if len(sites) != 1 or len(minus_two) != 1:
        return reject('requires exactly one local DefenceMulSet and one -2 state in the source corpus')
    state,c = sites[0]
    expected_types = ['assertspecial','defencemulset'] if allow_guard else ['defencemulset']
    if (state is not minus_two[0] or state['entries'] or
            sorted(c['type'] for c in state['controllers']) != expected_types):
        return reject('constant defense must be in a plain Statedef -2 with only explicitly opted-in constant globals')
    if any(section['title'].startswith(('state ','statedef ')) for section in ir['otherSections']):
        return reject('orphan state sections prevent a complete constant-defense certificate')
    entries = dict(c['entries'])
    required = {'type','trigger1','value','onhit','multype','ignorehitpause'}
    if (len(entries)!=len(c['entries']) or not required <= entries.keys() or
        set(entries)-required-{'persistent'} or entries['trigger1']!='1' or
        entries['onhit']!='1' or entries['multype']!='0' or
        entries['ignorehitpause']!='1' or entries.get('persistent','1')!='1'):
        return reject('requires unconditional local persistent DefenceMulSet, explicit onHit=1, mulType=0, ignorehitpause=1')
    raw = entries['value']
    if not re.fullmatch(r'[0-9]{1,2}(?:\.[0-9]{1,8})?',raw):
        return reject('constant defense needs a bounded positive decimal literal')
    ratio = Fraction(raw)
    # Reciprocal and factor are exactly representable in native binary float.
    # Non-dyadic and non-power-of-two constants need an independent precision proof.
    if (ratio<=0 or ratio.numerator not in (1,2,4,8,16) or
            ratio.denominator not in (1,2,4,8,16)):
        return reject('only exact power-of-two ratios in 1/16..16 are certified')
    return c, dict(file=c['file'],line=c['line'],state=-2,
                   ratio={'numerator':ratio.numerator,'denominator':ratio.denominator},
                   scope='installed-root-hitdef-defense-after-initial-global-pass',
                   finalLinked=False,coreVerified=False,windowsVerified=False), None
