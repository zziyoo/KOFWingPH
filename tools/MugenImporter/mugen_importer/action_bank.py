"""DEF-bound positive controller bank. No command selection or battle admission.

The wire contains ordered expressions, original AIR elements and provenance,
never an evaluated trajectory. Unsupported states stay in the rejection index.
"""
from argparse import ArgumentParser
from collections import Counter, defaultdict
from contextvars import ContextVar
from hashlib import sha256
import json
from pathlib import Path
import re
import struct
import zipfile

from .admitted_route import ENGINE, ROOT
from .air import select_equivalent_air_blocks
from .combat import archive_inputs
from .combat_profile import split_values
from .common_states import PIN, FILE
from .expressions import Expr, _attr_masks, is_attr_comparison, parse_expression, trigger_expression
from .ground_body_product import PINS, CONST, const_value
from .source_float import bits
from .source_ir import build_ir, select_archive_positive_states
from .source_text import source_lines
from .state200 import collision_boxes, read_sections

ENGINE_FILES = {**PIN, **PINS,
    'src/common.go': '1eede1ff1646d681a273af4be91efcb68c609811b8b98928e07f88a83ecb614b',
    'src/compiler_functions.go': '9a970c936abab09906305d6b81017111b52c4b05abca2dc99b7c201bf3604a96'}
SCHEMA = 'source-action-bank-v1'
_POWER_LEGACY = ContextVar('source_positive_power_legacy', default=None)
_REACTION = ContextVar('source_ground_reaction', default=False)
_THROW = ContextVar('source_paired_throw', default=False)
MOTION = {'posadd', 'posset', 'velset', 'veladd', 'velmul'}
AXES = {'type': 'SCAU', 'movetype': 'IAU', 'physics': 'SCANU'}
GROUND_REACTION_STATES = {150, 151, 152, 153, 5000, 5001, 5010, 5011, 5020, 5030, 5035, 5040, 5050, 5070, 5071, 5100, 5101, 5110, 5120, 5200, 5201, 5210}
BORROWED_REACTION_STATES = {290,291,292,293}
GROUND_GUARD_STATES = {120, 130, 131, 140}
GETHIT_FIELDS = {'animtype','groundtype','airtype','damage','hitshaketime','hittime','slidetime','ctrltime','xvel','yvel','xaccel','yaccel','guarded','fall','fall.yvel','fall.recover'}
DEFAULTS = {'type': 'S', 'movetype': 'I', 'physics': 'N'}
MOVEMENT = {'stand.friction': '.85', 'crouch.friction': '.82', 'yaccel': '.44',
            'stand.friction.threshold': '2', 'crouch.friction.threshold': '0', 'air.gethit.groundlevel': '25', 'air.gethit.trip.groundlevel': '15', 'air.gethit.groundrecover.ground.threshold': '-20', 'air.gethit.airrecover.threshold': '-1', 'air.gethit.groundrecover.groundlevel': '10', 'air.gethit.airrecover.yaccel': '.35', 'down.bounce.offset.x': '0', 'down.bounce.offset.y': '20', 'down.bounce.yaccel': '.4', 'down.bounce.groundlevel': '12', 'down.friction.threshold': '.05'}
VELOCITY = {'walk.fwd': 'x', 'walk.back': 'x', 'run.fwd': 'xy', 'run.back': 'xy'}
JUMP_FIELDS={'velocity.jump.neu.x','velocity.jump.y','velocity.jump.back.x','velocity.jump.fwd.x','velocity.runjump.back.x','velocity.runjump.fwd.x','velocity.runjump.y'}
RECOVERY_VELOCITY={'air.gethit.groundrecover': ('-0.15','-3.5'), 'air.gethit.airrecover.mul': ('0.5','0.2'), 'air.gethit.airrecover.add': ('0','-4.5'), 'air.gethit.airrecover.back': ('-1',), 'air.gethit.airrecover.fwd': ('0',), 'air.gethit.airrecover.up': ('-2',), 'air.gethit.airrecover.down': ('1.5',)}
RECOVERY_FIELDS={'velocity.'+key+('.'+axis if len(default)==2 else '') for key,default in RECOVERY_VELOCITY.items() for axis in 'xy'[:len(default)]}
VELOCITY_FIELDS = {'velocity.' + name + '.' + axis for name, axes in VELOCITY.items() for axis in axes}|JUMP_FIELDS|RECOVERY_FIELDS
PROFILE_FIELDS = set('''data.life data.power data.attack data.defence size.xscale size.yscale size.height size.ground.front size.ground.back
    size.air.front size.air.back size.attack.dist size.attack.dist.width.front size.attack.dist.width.back'''.split())
SYMBOLS = set('''name authorname id time animtime anim stateno prevstateno statetype movetype ctrl facing
    movecontact movehit moveguarded movereversed hitcount uniqhitcount guardcount hitpausetime pausetime random power powermax
    alive life lifemax roundstate p2movetype p2statetype p2stateno p2life p2name palno
    gametime ishelper teamside numpartner numenemy teammode hitover win winko lose drawgame matchover'''.split()) | {
    'frontedgebodydist', 'pos x', 'pos y', 'vel x', 'vel y', 'p2dist x', 'p2dist y', 'p2bodydist x', 'p2bodydist y'}
CALLS = {'abs': 1, 'ceil': 1, 'floor': 1, 'sin': 1, 'ifelse': 3, 'cond': 3, 'min': 2, 'max': 2,
         'animelemtime': 1, 'animelemno': 1, 'animexist': 1, 'selfanimexist': 1, 'var': 1, 'fvar': 1,
         'numexplod': 1, 'numhelper': 1, 'numprojid': 1, 'numtarget': 1, 'sysvar':1,'ishelper':1}
READABLE_PEER = {'time', 'ctrl', 'facing', 'life', 'power', 'hitover', 'win', 'lose', 'drawgame', 'teamside', 'teammode', 'stateno', 'statetype', 'movetype', 'anim', 'id'}
HEADER_ORDER = ('hitcountpersist', 'movehitpersist', 'hitdefpersist', 'sprpriority', 'facep2',
                'juggle', 'velset', 'anim', 'ctrl', 'poweradd')
# Keep the native parameter order (including potential RNG draws), independent
# of the order of the key/value lines in the CNS. No receiver is executed here.
HIT_ORDER = '''attr guardflag hitflag ground.type air.type animtype air.animtype fall.animtype
    id chainid nochainid kill guard.kill fall.kill keepstate hitonce air.juggle getpower damage givepower
    numhits hitsound guardsound priority p1stateno p2stateno p2getp1state sprpriority p2sprpriority forcestand forcecrouch forcenofall
    fall.damage fall.xvelocity fall.yvelocity fall.recover fall.recovertime sparkno guard.sparkno
    sparkxy down.hittime p1facing p1getp2facing mindist maxdist snap p2facing air.hittime fall
    air.fall air.cornerpush.velmul air.cornerpush.veloff down.bounce down.velocity down.cornerpush.velmul
    down.cornerpush.veloff ground.hittime guard.hittime guard.dist guard.dist.width guard.dist.height pausetime guard.pausetime
    air.velocity airguard.velocity ground.slidetime guard.slidetime guard.ctrltime airguard.ctrltime
    ground.velocity guard.velocity ground.cornerpush.velmul ground.cornerpush.veloff guard.cornerpush.velmul
    guard.cornerpush.veloff airguard.cornerpush.velmul airguard.cornerpush.veloff xaccel yaccel
    palfx.time palfx.add palfx.mul palfx.sinadd palfx.invertall palfx.color envshake.time envshake.ampl
    envshake.freq envshake.phase fall.envshake.time fall.envshake.ampl fall.envshake.freq
    fall.envshake.phase dizzypoints guardpoints'''.split()
HIT_PAIRS = {'damage': ('damage', 'guarddamage'), 'pausetime': ('hitpauseattacker', 'hitpausedefender'),
             'guard.pausetime': ('guardpauseattacker', 'guardpausedefender')}
HIT_WIDTH = {k: 2 for k in ('getpower', 'givepower', 'sparkxy', 'guard.dist', 'guard.dist.width', 'guard.dist.height', 'air.velocity', 'airguard.velocity',
                            'ground.velocity', 'guard.velocity', 'down.velocity', 'mindist', 'maxdist', 'snap')}
HIT_WIDTH.update({'palfx.add': 3, 'palfx.mul': 3, 'palfx.sinadd': 4})
SOUND_ORDER = ('value', 'channel', 'lowpriority', 'pan', 'abspan', 'volume', 'volumescale',
               'freqmul', 'loop', 'priority')
MASK = r'[SCA]*(?:,(?:[NSH][ATP]|A[ATP]|[NSHA]))*'


def need(ok, message):
    if not ok:
        raise ValueError(message)


def literal(raw, low, high):
    need(re.fullmatch(r'[+-]?[0-9]{1,10}', raw) and low <= int(raw) <= high,
         'expected bounded integer')
    return int(raw)


def variable(family, raw):
    return f'{family}({literal(raw, 0, 59 if family == "var" else 15 if family=="sysvar" else 39)})'


def _literal_integer_power(base, exponent, legacy):
    # Pinned BytecodeExp.pow starts with int32 accumulators. WinMugen reverses
    # all exponent bits below the highest set bit; modern Mugen does not.
    result=1
    tmp=base & 0xffffffff
    top=exponent.bit_length()-1
    for bit in range(top+1):
        shift=top-1-bit if legacy and bit!=top else bit
        if exponent & (1<<shift):
            result=(result*tmp)&0xffffffff
        tmp=(tmp*tmp)&0xffffffff
    return result if result<0x80000000 else result-0x100000000


def lower(node, depth=0):
    """One validated, bounded operand tree for headers, predicates and writes."""
    need(depth < 40, 'expression depth')
    kind, op, args = node.kind, node.value, node.args
    if kind == 'number':
        if '.' in op:
            need(abs(float(op)) <= 1e8, 'float literal outside supported range')
        else:
            literal(op, -2147483648, 2147483647)
    elif kind == 'symbol':
        if op in ('numhelper', 'numtarget', 'numexplod'):
            return Expr('call', op, (Expr('number', '-1'),))
        if op == 'numproj':
            return node
        need(op in SYMBOLS or _REACTION.get() and op in ('hitshakeover','hitfall','inguarddist','canrecover','mugenversionmajor','local.ateq0orsv0'), 'unresolved positive read ' + op)
    elif kind == 'string':
        need(op in ('S', 'C', 'A', 'I', 'H', 'L', 'N'), 'unknown string operand')
    elif kind == 'call':
        if _REACTION.get() and op == 'gethitvar' and len(args) == 1 and args[0].kind == 'symbol':
            need(args[0].value in GETHIT_FIELDS, 'unproved positive GetHitVar ' + args[0].value)
            return Expr('symbol', 'ghv.' + args[0].value)
        if op == 'const' and len(args) == 1 and args[0].kind == 'symbol':
            key = args[0].value
            need(key in VELOCITY_FIELDS or key in PROFILE_FIELDS or key.startswith('movement.') and key[9:] in MOVEMENT,
                 'unresolved constant ' + key)
            return Expr('symbol', key)
        need(op in CALLS and len(args) == CALLS[op], 'unresolved function ' + op)
        if op == 'animelemtime':
            return Expr('call','animelemtime-direct',tuple(lower(a,depth+1) for a in args))
        if op in ('var', 'fvar','sysvar'):
            need(args[0].kind == 'number', 'dynamic register')
            return Expr('symbol', variable(op, args[0].value))
    elif is_attr_comparison(node):
        need(args[0] == Expr('symbol', 'hitdefattr') and op in ('=', '!='), 'unresolved HitDefAttr subject')
        states, classes = _attr_masks(args[1].value.split(','))
        check = Expr('hitdefattr', str(states | classes))
        return check if op == '=' else Expr('unary', '!', (check,))
    elif kind == 'redirect' and len(args) == 2:
        target, member = args
        need(target.kind in ('call', 'symbol') and target.value in ('enemynear', 'enemy', 'helper','root','parent','target')
             and len(target.args) <= 1 and (target.value not in ('root','parent') or not target.args), 'unresolved positive redirect')
        if target.value=='parent' and member.kind=='legacy-animelem' and member.value=='=' and len(member.args)==2 and member.args[0].kind=='number' and member.args[1]==Expr('number','0'):
            return Expr('parent-animelem','=',(Expr('number',str(literal(member.args[0].value,1,9999999))),))
        need(member.kind == 'symbol' and (member.value in READABLE_PEER or target.value in ('root','parent','target') and member.value in ('palno','pos x','pos y','alive','lifemax')
             or target.value in ('enemy','enemynear','target') and member.value in ('vel x','vel y','pos y'))
             or member.kind == 'call' and member.value in ('var', 'fvar'), 'unresolved redirected read')
        index = target.args[0] if target.args else Expr('number', '-1' if target.value=='target' else '0')
        return Expr('subject', target.value, (lower(index, depth+1), lower(member, depth+1)))
    elif kind == 'legacy-animelem':
        return Expr('legacy-animelem',op,tuple(lower(a,depth+1) for a in args))
    elif kind == 'binary' and args[0].kind=='symbol' and args[0].value in ('name','authorname','p2name'):
        need(op in ('=','!=') and args[1].kind=='string' and 0<len(args[1].value)<=128, 'unproved root label comparison')
        return Expr('binary',op,(lower(args[0],depth+1),args[1]))
    elif kind == 'binary' and op in ('=', '!=') and (args[0] == Expr('symbol','teammode') or
        args[0].kind == 'redirect' and args[0].args[1] == Expr('symbol','teammode')):
        need(args[1].kind == 'symbol' and args[1].value in ('single','simul','turns','tag'), 'unproved TeamMode predicate')
        return Expr('binary',op,(lower(args[0],depth+1),Expr('string',args[1].value)))
    elif kind == 'binary' and op == '**':
        legacy=_POWER_LEGACY.get()
        need(legacy is not None,'unproved native exponent dialect')
        pair=tuple(lower(a,depth+1) for a in args)
        # A positive decimal literal forces the native float branch regardless
        # of the source version. Keep dynamic integer-only pow unadmitted.
        if pair[0].kind=='number' and '.' in pair[0].value and float(pair[0].value)>0:
            return Expr('call','native-float-power',pair)
        need(all(x.kind=='number' and re.fullmatch(r'[0-9]{1,10}',x.value) for x in pair),
             'unproved nonliteral integer exponent')
        base,exponent=(literal(x.value,0,2147483647) for x in pair)
        return Expr('number',str(_literal_integer_power(base,exponent,legacy)))
    elif kind == 'binary' and args[0].kind == 'redirect' and args[0].args[1] == Expr('symbol','command'):
        target=args[0].args[0]
        need(target.kind=='symbol' and target.value in ('root','parent') and not target.args
             and op in ('=','!=') and args[1].kind=='string' and 0<len(args[1].value)<=1024,
             'unproved redirected command comparison')
        cmd=Expr('subject-command',target.value,(Expr('command',args[1].value),))
        return cmd if op=='=' else Expr('unary','!', (cmd,))
    elif kind == 'binary' and args[0] == Expr('symbol', 'command'):
        need(op in ('=', '!=') and args[1].kind == 'string' and 0 < len(args[1].value) <= 1024,
             'nonliteral command comparison')
        cmd = Expr('command', args[1].value)
        return cmd if op == '=' else Expr('unary', '!', (cmd,))
    elif kind == 'assign':
        need(args[0].kind == 'call' and args[0].value in ('var', 'fvar'), 'nonlocal assignment')
    else:
        need(kind in ('binary', 'unary', 'interval', 'group') and op != '**', 'unresolved expression ' + kind)
    return Expr(kind, op, tuple(lower(a, depth + 1) for a in args))


def expression(value):
    # The pinned command trigger consumes its quoted name inside expValue before
    # outer arithmetic (compiler.go 2191); legacy unparenthesized subtraction
    # is two arithmetic Boolean operands, not a comparison on strings.
    if pair:=re.fullmatch(r'\s*command\s*=\s*"([^"]+)"\s*-\s*command\s*=\s*"([^"]+)"\s*',value,re.I):
        return Expr('binary','-',tuple(Expr('command',name) for name in pair.groups())).document()
    return lower(parse_expression(value)).document()


def _condition(node, depth=0):
    """An unresolved later line is safe only when an earlier line skips it.

    A legacy inline boolean is eager, so the indivisible unit here is the
    complete trigger line. Structural group errors still reject the body.
    """
    need(depth < 40, 'trigger nesting')
    if node.kind != 'group':
        return lower(node, depth)
    left = _condition(node.args[0], depth+1)
    try:
        right = _condition(node.args[1], depth+1)
    except ValueError as exc:
        need(depth < 39, 'trigger nesting')
        right = Expr('unresolved', str(exc)[:1024])
    return Expr('group', node.value, (left, right))


def _guarded(node):
    return node['kind'] == 'unresolved' or any(_guarded(arg) for arg in node['args'])


def token(value, pattern):
    value = re.sub(r'\s+', '', value).upper()
    need(re.fullmatch(pattern, value), 'unsupported literal flag ' + value[:64])
    return Expr('string', value).document()


def vector(out, key, raw, maximum=2, names=None):
    values = split_values(raw)
    need(1 <= len(values) <= maximum and all(values), 'unsupported ' + key + ' arity')
    for i, part in enumerate(values):
        name = names[i] if names else key + ('.' + str(i + 1) if i else '')
        out[name] = expression(part)


def sound(out, key, raw):
    values = split_values(raw)
    need(len(values) == 2, 'sound group and sample required')
    match = re.fullmatch(r'([sSfF]?)(.+)', values[0])
    need(match is not None, 'sound source prefix')
    prefix = match[1].upper() or ('S' if key == 'value' else 'F')
    out[key + '.bank'] = token(prefix, '[SF]')
    out[key + '.group'] = expression(match[2])
    out[key + '.number'] = expression(values[1])


def hit(values, legacy_cns=True):
    need('attr' in values, 'HitDef missing attr')
    # Pinned CNS compatibility mode warns about unknown parameters and
    # leaves the correctly spelled HitDef parameters and defaults untouched.
    if legacy_cns and 'fall.recver' in values:
        need(values['fall.recver'].strip() in ('0', '1'), 'unproved malformed fall.recover field')
        values.pop('fall.recver')
    if legacy_cns and 'guardpausetime' in values:
        parts = split_values(values['guardpausetime'])
        need(len(parts) == 2, 'unproved malformed guard.pausetime arity')
        for part in parts:
            literal(part, 0, 3600)
        values.pop('guardpausetime')
    if 'guard,cornerpush.veloff' in values:
        need(re.fullmatch(r'[+-]?\d+(?:\.\d+)?',values['guard,cornerpush.veloff']), 'unproved malformed cornerpush field')
        values.pop('guard,cornerpush.veloff') # native HitDef parser has no comma-key parameter
    if 'p1sprpriority' in values:
        values['sprpriority']=values.pop('p1sprpriority') # native p1 alias takes precedence
    out = {}
    for key in HIT_ORDER:
        if key not in values:
            continue
        raw = values.pop(key)
        if key == 'attr':
            out[key] = token(raw, r'(?:[SCA]+,[NSH][ATP])?')
        elif key in ('hitflag', 'guardflag'):
            out[key] = token(raw, r'[HAMLFDP]*[+-]?')
        elif key in ('ground.type', 'air.type'):
            out[key] = token(raw, 'HIGH|LOW|TRIP|NONE')
        elif key.endswith('animtype'):
            # Pinned paramAnimtype uses only the first letter for legacy CNS.
            # ZSS instead insists on the full recognized reaction name.
            raw_type=raw.strip().upper()
            if legacy_cns:
                types={'L':'LIGHT','M':'MEDIUM','H':'HARD','B':'BACK','U':'UP','D':'DIAGUP'}
                need(bool(raw_type) and raw_type[0] in types,'invalid native AnimType '+raw_type)
                raw_type=types[raw_type[0]]
            out[key] = token(raw_type,'LIGHT|MEDIUM|HARD|BACK|UP|DIAGUP')
        elif key == 'nochainid':
            need(legacy_cns and out.get('attr',{}).get('value') in ('S,SA','A,SA') and out.get('id',{}).get('kind')=='number',
                 'unproved NoChainID domain')
            n=literal(raw,0,2147483647)
            need(str(n)==out['id']['value'],'unproved NoChainID selector')
            out[key]=Expr('number',str(n)).document()
        elif key == 'priority':
            parts = split_values(raw)
            need(1 <= len(parts) <= 2, 'priority arity')
            out[key] = expression(parts[0])
            out['priority.type'] = token(parts[1] if len(parts) == 2 else 'HIT', 'HIT|MISS|DODGE')
        elif key in ('hitsound', 'guardsound'):
            # Native HitDef defaults the sound sample to zero; an explicit
            # negative group suppresses playback rather than using defaults.
            sound(out, key, '-1,0' if legacy_cns and raw.strip()=='-1' else raw)
        elif key in ('sparkno', 'guard.sparkno'):
            match = re.fullmatch(r'([sSfF]?)(.+)', raw)
            need(match, 'spark number')
            out[key + '.bank'] = token(match[1] or 'F', '[SF]')
            out[key] = expression(match[2])
        elif key in HIT_PAIRS:
            vector(out, key, raw, names=HIT_PAIRS[key])
        elif key in HIT_WIDTH:
            vector(out, key, raw, HIT_WIDTH[key])
        else:
            out[key] = expression(raw)
    return out


def unique(entries):
    fields = dict(entries)
    need(len(fields) == len(entries), 'duplicate controller or header field')
    return fields


def finish(fields):
    if fields:
        raise ValueError('unimplemented fields ' + ', '.join(sorted(fields)[:12]))


def header(entries, ground_reaction=False, legacy_cns=True):
    if ground_reaction and legacy_cns:
        values=[v for k,v in entries if k=='ctrl']
        if len(values)>1 and all(v==values[0] for v in values):
            # Native legacy stateDef retains the identical repeated ctrl.
            first=True;kept=[]
            for k,v in entries:
                if k=='ctrl':
                    if not first:continue
                    first=False
                kept.append((k,v))
            entries=kept
    fields = unique(entries)
    out = {key: token(fields.pop(key, DEFAULTS[key]), '[' + (chars + 'H' if ground_reaction and key == 'movetype' else chars+'L' if ground_reaction and key=='type' else chars) + ']') for key, chars in AXES.items()}
    for key in HEADER_ORDER:
        if key == 'velset' and key in fields:
            raw=fields.pop(key); parts=split_values(raw)
            if len(parts)==3:
                need(re.fullmatch(r'[+-]?0(?:\.0+)?',parts[2]), 'unproved nonzero Z state velocity')
                raw=','.join(parts[:2])
            vector(out, key, raw, names=('x', 'y'))
        elif key in fields:
            out[key] = expression(fields.pop(key))
    if 'veladd' in fields:
        # Native StateDef compiler has no veladd parameter. Admit only an authored inert zero vector.
        need(all(re.fullmatch(r'[+-]?0(?:\.0+)?',v) for v in split_values(fields['veladd'])), 'unproved StateDef veladd')
        fields.pop('veladd')
    finish(fields)
    return out


def effect_vector(raw):
    # Commas after a legacy redirect subject belong to the operand, not to
    # the controller's two-axis argument list.
    parts=split_values(raw)
    result=[]; index=0
    while index<len(parts):
        part=parts[index];index+=1
        if re.fullmatch(r'(?:root|parent|helper|enemy|enemynear)(?:\([+-]?\d+\))?',part,re.I):
            need(index<len(parts),'incomplete redirected effect operand')
            part+=','+parts[index];index+=1
        result.append(part)
    need(len(result)==2 and all(result),'unsupported effect vector arity')
    return [expression(x) for x in result]

def pure_effect(expr):
    return expr['kind']!='assign' and not (expr['kind']=='symbol' and expr['value']=='random') and all(pure_effect(x) for x in expr['args'])

def operands(kind, fields, legacy_cns=True):
    out = {}

    def take(keys, required=()):
        need(set(required) <= fields.keys(), 'missing ' + kind + ' field')
        for key in keys:
            if key in fields:
                out[key] = expression(fields.pop(key))

    if kind == 'hitdef':
        if legacy_cns:
            # These are Projectile/visual operands, not HitDef parameters.
            # The pinned CNS compiler warns and leaves them unused.
            for unused in ('ownpal', 'offset', 'velocity'):
                fields.pop(unused, None)
        out = hit(fields, legacy_cns)
    elif kind == 'reversaldef':
        # Native ReversalDef uses HitDef.reset (numhits defaults to 1),
        # then applies the reversal mask and shared HitDef operands.
        transfer='p1stateno' in fields
        allowed={'reversal.attr','numhits','pausetime','sparkno','sparkxy','hitsound'}
        if transfer:
            need(legacy_cns and fields.get('attr','').replace(' ','').upper() in ('S,SA','C,SA') and
                 fields.get('numhits','1') in ('0','1'),'unproved reversal transfer operands')
            literal(fields['p1stateno'],0,2147483647)
            fields.setdefault('numhits','1')
            allowed|={'attr','p1stateno'}
        else:
            need(fields.get('numhits')=='0','unproved reversal contact count')
        need('reversal.attr' in fields and set(fields)<=allowed,'unlinked reversal operands')
        out['reversal.attr']=token(fields.pop('reversal.attr'),r'[SCA]+(?:,[NSHA][ATP])+')
        fields.setdefault('attr','')
        out.update(hit(fields,legacy_cns))
    elif kind=='helper' and legacy_cns:
        # Helper does not consume the legacy Explod-only supermove alias.
        # Its native unknown-parameter warning leaves the budget unchanged.
        fields.pop('supermove', None)
        need(fields.pop('helpertype','normal').lower()=='normal','unproved helper type')
        name=fields.pop('name','""')
        need(re.fullmatch(r'"[^"\\]{0,128}"',name) is not None,'unproved helper name')
        out['name']=Expr('string',name[1:-1]).document()
        out['postype']=token(fields.pop('postype','P1'),'P1|LEFT|RIGHT')
        out['ownpal']=expression(fields.pop('ownpal','0'))
        if 'size.xscale' in fields or 'size.yscale' in fields:
            need(fields.get('size.xscale')=='1' and fields.get('size.yscale')=='1','unproved helper scale override')
            take(('size.xscale','size.yscale'),('size.xscale','size.yscale'))
        need('stateno' in fields and ('id' in fields or name!='""'),'missing normal-helper identity')
        # Char.newHelper assigns helperId=0 before evaluating authored operands.
        # Still refuse unnamed/implicit identity rather than guess the root's default name.
        fields.setdefault('id','0')
        take(('stateno',),('stateno',))
        keyctrl=fields.pop('keyctrl','0')
        need(keyctrl in ('0','1'),'unproved normal-helper key control')
        out['keyctrl']=expression(keyctrl)
        take(('id',),('id',))
        pos=split_values(fields.pop('pos','0,0'))
        need(len(pos)==2 and all(pos),'unproved normal-helper position')
        out['x']=expression(pos[0]);out['y']=expression(pos[1])
        for key,default in (('facing','1'),('pausemovetime','0'),('supermovetime','0')):
            out[key]=expression(fields.pop(key,default))
    elif kind == 'superpause' and legacy_cns:
        # Pinned SuperPause compiler evaluates these fields in this order.
        # Preserve absent p2defmul: its default is actor-specific, not unity.
        need(set(fields)<={'time','movetime','pausebg','endcmdbuftime','darken','anim','p2defmul','poweradd','unhittable','sound'},
             'unlinked positive SuperPause operands')
        duration=literal(fields.get('time','30'),1,600)
        moving=literal(fields.get('movetime','0'),0,600)
        helper_stop=duration==1 and moving==0 and fields.get('sound')=='-1' and fields.get('darken')=='0' and fields.get('p2defmul')=='1' and fields.get('poweradd','0')=='0'
        need((helper_stop or duration==moving and 'sound' not in fields) and fields.get('pausebg','1')=='1' and
             fields.get('endcmdbuftime','0')=='0' and fields.get('darken','1') in ('0','1') and
             fields.get('anim')=='-1' and fields.get('unhittable','1')=='1',
             'unlinked full-movement SuperPause budget or effect')
        for key,default in (('time','30'),('movetime','0'),('pausebg','1'),('endcmdbuftime','0'),('darken','1'),('anim','-1')):
            out[key]=expression(fields.pop(key,default))
        if 'p2defmul' in fields:
            raw=fields.pop('p2defmul')
            need(re.fullmatch(r'(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)',raw) and 0<float(raw)<=10,'unproved SuperPause defence multiplier')
            out['p2defmul']=expression(raw)
        out['poweradd']=expression(fields.pop('poweradd','0'))
        out['unhittable']=expression(fields.pop('unhittable','1'))
        if helper_stop:out['sound']=expression(fields.pop('sound'))
    elif kind == 'pause' and legacy_cns:
        need('time' in fields and set(fields)<={'time','movetime','pausebg','endcmdbuftime'},
             'unproved positive Pause operands')
        need(fields.get('movetime','0')=='0' and fields.get('pausebg','1')=='1'
             and fields.get('endcmdbuftime','0')=='0','unlinked positive Pause budget')
        for key,default in (('time',None),('movetime','0'),('pausebg','1'),('endcmdbuftime','0')):
            out[key]=expression(fields.pop(key,default))
    elif kind == 'projectile':
        # Bounded flat native Projectile family; unsupported operands remain barriers.
        take(('projid','projanim','projhitanim','projremanim','projcancelanim','projremove',
              'projremovetime','projpriority','projhits','projedgebound','projstagebound','projsprpriority','ownpal'),
             ('projanim',))
        if 'postype' in fields:
            out['postype']=token(fields.pop('postype'),'P1')
        for key in ('velocity','offset'):
            if key in fields:
                vector(out,key,fields.pop(key))
        if 'projshadow' in fields:
            need(all(re.fullmatch(r'0(?:\.0+)?',x) for x in split_values(fields.pop('projshadow'))),'unlinked projectile shadow')
        projectile_hit=hit(fields,legacy_cns)
        out.update(projectile_hit)
        take(('pausemovetime',))
        if 'pausemovetime' in out:
            # Keep old serialized banks compatible. New authored pause budgets
            # use the pinned projectileSub evaluation order, not legacy layout.
            order=('postype','projid','projremove','projremovetime','projhits','projpriority',
                   'projhitanim','projremanim','projcancelanim','velocity','velocity.2',
                   *projectile_hit,'offset','offset.2','projsprpriority','projstagebound',
                   'projedgebound','projanim','pausemovetime','ownpal')
            need(set(out)<=set(order),'unlinked projectile pause operand order')
            out={key:out[key] for key in order if key in out}

    elif kind == 'null':
        fields.clear()  # Native nullStateController ignores all non-trigger parameters.
    elif kind == 'hitvelset' and _REACTION.get():
        take(('x', 'y'))
        need(out, 'missing HitVelSet axes')
    elif kind == 'forcefeedback' and _REACTION.get():
        if 'waveform' in fields:
            out['waveform'] = token(fields.pop('waveform'), 'SINE|SQUARE|SINESQUARE|OFF')
        take(('time',))
        for key in ('freq', 'ampl'):
            if key in fields:
                vector(out, key, fields.pop(key), 4)
        take(('self',))
    elif kind == 'defencemulset' and _REACTION.get():
        need(fields == {'value': '1'}, 'unproved positive DefenceMulSet; only native recovery reset')
        take(('value',), ('value',))
    elif kind in MOTION:
        take(('x', 'y'))
        need(out, 'missing motion axes')
    elif kind == 'varrandom':
        take(('v',), ('v',))
        if 'range' in fields:
            vector(out, 'range', fields.pop('range'))
    elif kind == 'varrangeset':
        need(('value' in fields) != ('fvalue' in fields), 'expected one variable range family')
        take(('first', 'last', 'value', 'fvalue'))
    elif kind in ('varset', 'varadd','parentvarset','parentvaradd'):
        if 'value' in fields:
            index = 'v' if 'v' in fields else 'fv'
            need(index in fields, 'missing variable slot')
            out[variable('var' if index == 'v' else 'fvar', fields.pop(index))] = expression(fields.pop('value'))
        else:
            need(len(fields) == 1, 'expected a single variable')
            key, raw = fields.popitem()
            match = re.fullmatch(r'(f?var|sysvar)\s*\(\s*([0-9]+)\s*\)', key)
            need(match and (match[1]!='sysvar' or kind in ('varset','varadd')), 'nonlocal variable write')
            out[variable(*match.groups())] = expression(raw)
    elif kind in ('changestate', 'selfstate'):
        take(('value', 'ctrl', 'anim'), ('value',))
    elif kind == 'changeanim' or kind=='changeanim2' and _REACTION.get():
        take(('elem', 'elemtime', 'value'), ('value',))
    elif kind=='envcolor' and legacy_cns:
        need(set(fields)=={'time','value','under'} and
             (fields['time']=='1' and (_THROW.get() and split_values(fields['value'])==['0','0','0'] and fields['under']=='-1' or
              split_values(fields['value'])==['255','255','255'] and fields['under'] in ('0','1')) or
              fields['time']=='2' and split_values(fields['value'])==['255','255','255'] and fields['under']=='1'),
             'unproved source EnvColor operands')
        take(('time',),('time',))
        vector(out,'value',fields.pop('value'),3)
        take(('under',),('under',))
    elif kind=='envshake' and (_REACTION.get() or _THROW.get() or legacy_cns and set(fields) in ({'time','ampl','freq'},{'time','ampl','freq','phase'})):
        take(('time','ampl','phase','freq'),('time',))
    elif kind == 'statetypeset':
        for key, chars in AXES.items():
            param = 'statetype' if key == 'type' else key
            if param in fields:
                out[param] = token(fields.pop(param), '[' + chars.replace('U', '') + ']')
        need(out, 'missing StateTypeSet axes')
    elif kind=='playerpush' and (_REACTION.get() or legacy_cns):
        take(('value',),('value',))
    elif kind=='gamemakeanim' and _REACTION.get() and legacy_cns:
        # Preserve the native default F fightfx request; only the zero-offset
        # legacy landing form is admitted until shared asset inventory exists.
        need(set(fields)=={'pos','under','value'} and split_values(fields['pos'])==['0','0'],
             'unproved legacy GameMakeAnim operands')
        fields.pop('pos')
        out['x']=expression('0');out['y']=expression('0')
        take(('under','value'),('under','value'))
    elif kind in ('fallenvshake','hitfalldamage','hitfallvel') and _REACTION.get():
        need(not fields, 'unproved fall controller operands')
    elif kind=='palfx' and _REACTION.get() and legacy_cns and set(fields)=={'time','color','add','mul'}:
        # Native color is divided by 256, so explicit 1 is not the default.
        # Preserve it and the dynamic vectors; the runtime still needs the
        # actual foreign receiver and effect ownership authority.
        need(fields['time']=='1' and fields['color']=='1','unproved legacy reaction palette')
        take(('time','color'),('time','color'))
        for key in ('add','mul'):
            vector(out,key,fields.pop(key),3)
    elif kind=='palfx' and _REACTION.get() and legacy_cns and set(fields)=={'time','color','add'}:
        need(fields['time']=='1' and fields['color']=='1','unproved legacy reaction palette')
        parts=split_values(fields['add'])
        need(len(parts)==3,'unproved native PalFX vector')
        for v in parts:literal(v,-255,255)
        take(('time','color'),('time','color'))
        vector(out,'add',fields.pop('add'),3)
    elif kind=='palfx' and _REACTION.get():
        # Native PalFX compiler ignores the authored Krizalid misspelling.
        if fields.get('coler')=='0':fields.pop('coler')
        take(('time',),('time',))
        for key in ('add','sinadd'):
            if key in fields:vector(out,key,fields.pop(key),4 if key=='sinadd' else 3)
    elif kind=='palfx' and legacy_cns and set(fields)=={'time','add','mul'}:
        literal(fields['time'],1,600)
        take(('time',),('time',))
        for key,lo,hi in (('add',-255,255),('mul',0,1024)):
            parts=split_values(fields[key])
            need(len(parts)==3,'unproved native PalFX vector')
            for v in parts:literal(v,lo,hi)
            vector(out,key,fields.pop(key),3)
    elif kind in ('hitfallset','groundimpactfx','recoveryimpactfx','localset') and _REACTION.get():
        take(('value',), ('value',))
    elif kind in ('ctrlset', 'poweradd', 'powerset', 'sprpriority', 'posfreeze'):
        if kind=='posfreeze' and _REACTION.get():fields.setdefault('value','1')
        take(('value',), ('value',))
    elif kind == 'attackdist':
        for key in ('value', 'width'):
            if key in fields:
                vector(out, key, fields.pop(key))
        need(out, 'missing AttackDist width')
    elif kind == 'playsnd':
        need('value' in fields, 'missing sound')
        sound(out, 'value', fields.pop('value'))
        take(SOUND_ORDER[1:])
    elif kind == 'stopsnd' and legacy_cns:
        need(set(fields)=={'channel'}, 'unproved local sound stop operands')
        literal(fields['channel'],0,255)
        take(('channel',),('channel',))
    elif kind == 'width':
        need('value' not in fields or not {'edge', 'player'}.intersection(fields), 'ambiguous Width operand')
        for key in ('edge', 'player', 'value'):
            if key in fields:
                vector(out, key, fields.pop(key))
        need(out, 'missing Width operand')
    elif kind == 'afterimage':
        # Pure presentation operands. Keep the literal source values; unbounded or
        # executable expressions are not admitted as part of the visual bridge.
        scalar={'time':(-1,600),'length':(1,60),'timegap':(1,60),'framegap':(1,60),
                'palcolor':(0,256),'palinvertall':(0,1),'sprpriority':(-16,16),'ignorehitpause':(0,1)}
        need('time' in fields,'missing AfterImage time')
        for key,(lo,hi) in scalar.items():
            if key in fields:literal(fields[key],lo,hi)
        take(('time','length','timegap','framegap','palcolor','palinvertall'))
        for key in ('palbright','palcontrast','palpostbright','paladd','palmul'):
            if key not in fields:continue
            parts=split_values(fields[key]);need(len(parts)==3,'unproved AfterImage palette arity')
            for part in parts:
                if key=='palmul':need(re.fullmatch(r'[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)',part) and 0<=float(part)<=8,'unproved AfterImage multiplier')
                else:literal(part,-4096,4096)
            vector(out,key,fields.pop(key),3)
        if 'trans' in fields:out['trans']=token(fields.pop('trans'),'NONE|ADD|ADD1|SUB')
        take(('sprpriority','ignorehitpause'))
    elif kind == 'afterimagetime' and legacy_cns:
        need(set(fields)=={'time'} and fields['time']=='0', 'unproved AfterImageTime configuration')
        take(('time',), ('time',))
    elif kind == 'makedust':
        take(('spacing',))
        for key in ('pos', 'pos2'):
            if key in fields:
                vector(out, key, fields.pop(key))
    elif kind == 'hitoverride' and legacy_cns:
        # Bounded legacy projectile catcher only. Do not imply that contact
        # or state transfer is supported by admitting the register write.
        need(fields.pop('slot','0')=='0' and fields.pop('forceair','0')=='0' and
             fields.pop('keepstate','0')=='0' and fields.pop('forceguard','0')=='0',
             'unproved HitOverride flags')
        out['attr']=token(fields.pop('attr',''),'SCA,AP|SCA,NT,ST,HT,NA,SA,HA,NP,SP,HP')
        out['slot']=expression('0')
        out['stateno']=Expr('number',str(literal(fields.pop('stateno','-1'),0,9999999))).document()
        duration=fields.pop('time','1')
        if out['attr']['value']=='SCA,AP':
            duration=str(literal(duration,1,3600))
        else:
            need(duration=='-1','unproved permanent all-attack HitOverride')
        out['time']=Expr('number',duration).document()
    elif kind in ('hitby', 'nothitby'):
        values = [k for k in ('value', 'value2') if k in fields]
        if kind == 'hitby' and values == ['value', 'value2'] and fields['value'] == fields['value2'] == '':
            # Legacy compiler gives value precedence; both explicitly empty means a
            # positive, zero-mask slot 0, not two slots or missing data.
            fields.pop('value2')
            values = ['value']
        need(len(values) == 1, 'unresolved HitBy slot')
        key, = values
        out[key] = token(fields.pop(key), MASK)
        take(('time',))
    elif kind in ('explod','fightfxexplod'):
        need('anim' in fields,'missing owned Explod animation')
        out['postype']=token(fields.pop('postype','p1'),'P1|P2|LEFT|RIGHT|BACK' if kind=='explod' and legacy_cns else 'P1|P2|LEFT|RIGHT')
        out['x'],out['y']=effect_vector(fields.pop('pos','0,0'))
        randomized='random' in fields
        if randomized:
            need(kind=='explod' and legacy_cns and out['postype']['value']=='P2' and fields.get('bindtime','1')=='1',
                 'unproved random peer Explod scope')
            raw=split_values(fields.pop('random'))
            need(len(raw)==2,'unproved random Explod axes')
            for key,value in zip(('random.x','random.y'),raw):
                out[key]=Expr('number',str(literal(value,0,4096))).document()
        out['scalex'],out['scaley']=effect_vector(fields.pop('scale','1,1'))
        defaults={'anim':'0','id':'0' if out['postype']['value']=='P2' and not randomized else '-1','bindtime':'1','removetime':'-2','ownpal':'0','ontop':'0',
                  'pausemovetime':'0','supermovetime':'0','sprpriority':'0','facing':'1','ignorehitpause':'1'}
        if legacy_cns and (kind=='explod' or kind=='fightfxexplod' and _REACTION.get()) and 'supermove' in fields:
            alias=fields.pop('supermove')
            need(alias in (('0','1','2') if kind=='fightfxexplod' and _REACTION.get() else ('0','1')),'unproved legacy supermove flag')
            # Native VT_Bool evaluates nonzero as true, then writes -1.
            fields.setdefault('supermovetime','-1' if alias!='0' else '0')
        for field, default in defaults.items():
            raw=fields.pop(field,default)
            # Native CharCompiler.number saturates positive decimal integer
            # tokens at MaxInt32. Only admit this literal for legacy Explod
            # pause budgets; no generic overflow, ID or expression coercion.
            if kind=='explod' and legacy_cns and field in ('pausemovetime','supermovetime') and re.fullmatch(r'[0-9]{1,18}',raw) and int(raw)>2147483647:
                raw='2147483647'
            out[field]=expression(raw)
        if kind=='explod' and legacy_cns and 'shadow' in fields:
            raw=fields.pop('shadow')
            need(raw=='0','unproved nonzero native Explod shadow')
            out['shadow']=expression(raw)
        if kind=='explod' and legacy_cns and 'removeongethit' in fields:
            raw=fields.pop('removeongethit')
            need(raw in ('0','1'),'unproved Explod removeongethit flag')
            out['removeongethit']=expression(raw)
        need(all(pure_effect(x) for x in out.values()),'unproved Explod operand evaluation order')
        if kind=='fightfxexplod':
            need(out['postype']['value']=='P1' and all(out[k]==expression(v) for k,v in {'id':'-1','bindtime':'1','removetime':'-2','pausemovetime':'0','ontop':'0','facing':'1','ignorehitpause':'1'}.items()) and
                 (out['supermovetime']==expression('0') or _REACTION.get() and legacy_cns and out['supermovetime']==expression('-1')),'unproved shared fightfx Explod operands')
    elif kind == 'removeexplod':
        out['id']=expression(fields.pop('id','-1'))
    elif kind == 'modifyexplod':
        need('scale' in fields,'unproved ModifyExplod modifier')
        out['id']=expression(fields.pop('id','-1'))
        out['scalex'],out['scaley']=effect_vector(fields.pop('scale'))
        if 'ignorehitpause' in fields:out['ignorehitpause']=expression(fields.pop('ignorehitpause'))
        need(all(pure_effect(x) for x in out.values()),'unproved ModifyExplod operand evaluation order')
    elif kind == 'targetstate' and (_THROW.get() or legacy_cns and 'id' in fields):
        selector=fields.pop('id','-1')
        need(fields.pop('index','-1')=='-1','unproved indexed TargetState')
        if _THROW.get():
            need(selector=='-1','unproved addressed throw TargetState')
        else:
            out['id']=Expr('number',str(literal(selector,0,2147483647))).document()
        out['value']=Expr('number',str(literal(fields.pop('value','-1'),0,9999999))).document()
    elif kind == 'targetlifeadd' and _THROW.get():
        need(fields.pop('id','-1')=='-1' and fields.pop('index','-1')=='-1','unproved addressed TargetLifeAdd')
        take(('value',),('value',))
        for key,default in [('absolute','0'),('kill','1'),('dizzy','1'),('redlife','1')]:
            raw=fields.pop(key,default)
            need(raw==default or key=='kill' and raw=='0','unproved TargetLifeAdd '+key)
            out[key]=Expr('number',raw).document()
    elif kind == 'hitadd' and _THROW.get():
        need(fields.get('value')=='1','unproved paired capture HitAdd')
        take(('value',),('value',))
    elif kind == 'bindtotarget' and legacy_cns:
        # Pinned legacy default is a one-frame bind to the target's feet.
        need(fields.pop('time','1')=='1' and set(fields)=={'pos'},'unproved BindToTarget addressing or duration')
        raw=fields.pop('pos')
        need(len(split_values(raw))==2,'unproved BindToTarget feet position')
        out['time']=Expr('number','1').document()
        out['x'],out['y']=effect_vector(raw)
    elif kind == 'targetbind':
        # Legacy source sometimes uses an ignored bindtime key; native TargetBind
        # reads time only (default 1), never bindtime.
        if legacy_cns and _THROW.get() and fields.get('bindtime')=='-1':fields.pop('bindtime')
        duration=fields.pop('time','1')
        need(fields.pop('id','-1')=='-1' and fields.pop('index','-1')=='-1' and
             (duration=='1' or legacy_cns and duration=='-1'),
             'unproved addressed or multiframe TargetBind')
        out['time']=Expr('number',duration).document()
        out['x'],out['y']=effect_vector(fields.pop('pos','0,0'))
    elif kind == 'screenbound':
        need(fields.pop('value','1')=='1','unproved ScreenBound value')
        camera=fields.pop('movecamera','').replace(' ','')
        need(camera=='1,0' or legacy_cns and _REACTION.get() and camera=='0,0','unproved ScreenBound camera flags')
        out['movecamera']=Expr('number',camera[0]).document()
        out['movecamera.2']=Expr('number','0').document()
    elif kind in ('bindtoroot','bindtoparent'):
        take(('time','facing'))
        out['x'],out['y']=effect_vector(fields.pop('pos','0,0'))
        # Native defaults, two finite axes and the one-tick binding subset.
        # Longer bindings are refused by this host, not dropped.
    elif kind == 'destroyself':
        take(('removeexplods',))
    elif kind == 'assertspecial':
        # The pinned CNS compiler consumes flag, flag2, flag3... but not
        # flag1. Its permissive legacy mode warns and ignores the latter.
        if legacy_cns and 'flag' in fields:
            fields.pop('flag1', None)
        for key in ('flag', 'flag2', 'flag3'):
            if key in fields:
                out[key] = token(fields.pop(key), 'NOAUTOTURN|NOFACEP2|NOSHADOW|INVISIBLE|NOWALK|NOBARDISPLAY|UNGUARDABLE|NOFG|NOBG|GLOBALNOSHADOW')
        need('flag' in out, 'missing assertion')
    else:
        need(kind in ('null', 'turn', 'movehitreset', 'gravity','destroyself'), 'unimplemented controller ' + kind)
    finish(fields)
    return out


def compile_site(site, legacy_cns=True, ground_reaction=False, paired_throw=False):
    token = _REACTION.set(ground_reaction)
    throw_token = _THROW.set(paired_throw)
    try:
        return _compile_site(site, legacy_cns)
    finally:
        _REACTION.reset(token)
        _THROW.reset(throw_token)


def _compile_site(site, legacy_cns=True):
    entries = [(k, v) for k, v in site['entries'] if not k.startswith('trigger')]
    if legacy_cns and site['type'] == 'hitdef':
        # CNS stateSection preserves the first duplicate under its permissive
        # parser. Bound this exception to the proved HitDef operands.
        seen = set()
        filtered = []
        for key, value in entries:
            if key in ('ground.velocity', 'attr'):
                if key in seen:
                    continue
                seen.add(key)
            filtered.append((key, value))
        entries = filtered
    # In permissive CNS parseSection the first type owns the controller.
    # A repeated type=a does not set statetype: stateTypeSet accepts only
    # statetype/value, movetype and physics. With no axes its Run is inert.
    # Lower just the proved legacy foreign-reaction shape to a triggered no-op.
    inert_type = (legacy_cns and _REACTION.get() and len(entries)==2 and
                  entries[0][0]==entries[1][0]=='type' and
                  entries[0][1].lower()=='statetypeset' and entries[1][1].lower()=='a')
    if inert_type:
        entries = [('type','null')]
    fields = unique(entries)
    kind = fields.pop('type', '').lower()
    need(kind and (inert_type or kind == site['type']), 'missing or ambiguous controller')
    # triggerall, repeated numbered clauses and the OR between groups must
    # retain their distinct short-circuit behavior and original site order.
    condition = _condition(trigger_expression(site['entries'])).document()
    persistent = literal(fields.pop('persistent', '1'), 0, 128)
    explicit_ihp='ignorehitpause' in fields
    ignore = bool(literal(fields.pop('ignorehitpause', '0'), 0, 1))
    if kind=='explod':
        fields['ignorehitpause']='1' if ignore or not explicit_ihp else '0'
        if (_THROW.get() or _REACTION.get() and legacy_cns) and re.fullmatch(r'f[0-9]+',fields.get('anim',''),re.I):
            kind='fightfxexplod'
            fields['anim']=fields['anim'][1:]
    if kind in ('modifyexplod','afterimage') and explicit_ihp:fields['ignorehitpause']='1' if ignore else '0'
    try:
        need(kind!='afterimagetime' or not ignore, 'unproved AfterImageTime hitpause history')
        values = operands(kind, fields, legacy_cns)
        barrier = None
    except ValueError as exc:
        # Preserve the entire competing condition. If it wins, the runtime
        # stops before committing a partial tick or examining a later route.
        values = {}
        barrier = str(exc)
    result = dict(line=site['line'], kind=kind, condition=condition, persistent=persistent,
                  ignoreHitPause=ignore, values=values, barrier=barrier)
    for key in ('originLine', 'callOrdinal', 'callPath'):
        if key in site: result[key] = site[key]
    return result


def _common_rows(text):
    """Lower pinned ground ZSS. Only branch conditions invariant under each
    earlier arm are included (clock, command or velocity across ChangeAnim)."""
    lines = source_lines(text)
    starts = [(i, m) for i, line in enumerate(lines)
              if (m := re.fullmatch(r'\[StateDef (\d+);(.*)\]', line.strip(), re.I))]
    for (i, match), (end, _) in zip(starts, starts[1:]):
        number = int(match[1])
        if number not in (0, 10, 11, 12, 20, 50, 52, 100, 105, 106):
            continue

        def parse_fields(raw):
            return [(k.strip().lower(), v.strip()) for part in raw.split(';') if part.strip()
                    for k, v in (part.split(':', 1),)]

        row = dict(file=FILE, line=i+1, number=number, entries=parse_fields(match[2]), controllers=[])
        branches = []
        for line, raw in enumerate(lines[i+1:end], i+2):
            code = raw.partition('#')[0].strip()
            if not code:
                continue
            if code == '}':
                need(branches, 'unbalanced common state')
                branches.pop()
            elif number==50 and code=='sysVar(1) := 0;':
                need(branches==[['time = 0']], 'unproved common sysvar write')
                row['controllers'].append(dict(type='varset',line=line,entries=[('type','varset'),('trigger1','time = 0'),('sysvar(1)','0')]))
            elif number==50 and code=='persistent(0) if vel y > const240p(-2) && selfAnimExist(anim + 3) && anim = [41, 43] {':
                branches.append(['vel y > -2 && selfAnimExist(anim + 3) && anim = [41, 43]'])
            elif m := re.fullmatch(r'if (.+) \{', code):
                branches.append([m[1]])
            elif m := re.fullmatch(r'} else if (.+) \{', code):
                need(branches and number in (20, 52, 105, 106), 'unknown ZSS else')
                branches[-1].append(m[1])
            else:
                m = re.fullmatch(r'(\w+)\{(.+)\}', code)
                need(m and (branches or number == 100), 'unsupported common state')
                kind = m[1].lower()
                guards = []
                for group in branches:
                    guards.extend(('trigger1', '!(' + prior + ')') for prior in group[:-1])
                    guards.append(('trigger1', group[-1]))
                row['controllers'].append(dict(type=kind, line=line,
                    entries=[('type', kind), *(guards or [('trigger1', '1')]), *([('persistent','0')] if number==50 and branches and branches[-1][0].startswith('vel y > -2') else []), *parse_fields(m[2])]))
        need(not branches and row['controllers'], 'incomplete common state')
        yield row


    yield from _common_ground_rows(text)


def _common_ground_rows(text):
    """Bounded lowering for pinned ordinary guard, reception and fall functions.

    Only these exact functions are allowed. Their branch predicates (time,
    command, gethitvar, animation existence) are invariant in their bodies;
    animation-equality arms only emit feedback, and the type-changing arms
    are disjoint by command. Fall-local values are evaluated at their source
    sites; the pure animation helper is inlined immediately, and common
    ground-effect calls are retained as presentation receipts. No general
    ZSS inlining is inferred.
    """
    lines = source_lines(text)
    begins = [(i, m) for i, raw in enumerate(lines)
              if (m := re.fullmatch(r'\[(StateDef|Function) (.+)\]', raw.strip(), re.I))]
    functions, states = {}, []
    admitted = GROUND_REACTION_STATES | GROUND_GUARD_STATES
    allowed = {'IkSys_HiToLoAndLoToHi', 'IkSys_StopGuarding', 'IkSys_GuardShaking',
               'IkSys_GuardKnockedBack', 'IkSys_GetHitShaking', 'IkSys_GetHitKnockedBack'}
    for (i, match), (end, _) in zip(begins, begins[1:]):
        if match[1].lower() == 'function':
            f = re.fullmatch(r'(\w+)\((.*)\)', match[2])
            if f and f[1] in allowed:
                functions[f[1]] = ([x.strip() for x in f[2].split(',') if x.strip()], i+1, end)
        else:
            m = re.fullmatch(r'(\d+);(.*)', match[2])
            if m and int(m[1]) in admitted:
                states.append((i, end, int(m[1]), m[2]))
    need(set(functions) == allowed and {x[2] for x in states} == admitted, 'missing pinned ground ZSS function or state')

    def fields(raw):
        return [(k.strip().lower(), v.strip()) for part in raw.split(';') if part.strip()
                for k, v in (part.split(':', 1),)]

    def expand(start, end, arguments, path=(), ancestor=()):
        branch, pending, local_a, multiline = [], None, None, None
        def substitute(code):
            return re.sub(r'\$(\w+)', lambda m: '(' + arguments[m[1]] + ')', code)
        for ix in range(start, end):
            code = lines[ix].partition('#')[0].strip()
            if not code: continue
            line = ix+1
            if multiline:
                first,name,parts=multiline
                if code!='}':
                    parts.append(code)
                    continue
                multiline=None
                line=first
                code=name+'{'+(';'.join(p.rstrip(';') for p in parts))+'}'
            elif m:=re.fullmatch(r'(\w+)\{',code):
                multiline=(line,m[1],[])
                continue
            if pending:
                line, old = pending
                code = old + ' ' + code
                pending = None
            if code.endswith(('&&','||',',')):
                pending = (line, code)
                continue
            if code.startswith('let a = call IkSys_SelfAnimExistAddMod10('):
                # Exact pinned pure function: evaluated immediately before the following ChangeAnim.
                raw=code.removeprefix('let a = call IkSys_SelfAnimExistAddMod10(').removesuffix(');')
                condition,base=split_values(raw)
                local_a=f'cond(({condition}) && selfAnimExist({base} + anim % 10), {base} + anim % 10, {base})'
                continue
            code=code.replace('$atEq0OrSv0','local.ateq0orsv0').replace('$a',local_a or '$a')
            code=code.replace('mugenVersion(major)','mugenversionmajor').replace('const240p(1)','1').replace('const240p(-2)','-2').replace('const240p(-5)','-5').replace('const240p(-20)','-20')
            code=substitute(code)
            if code == '}':
                need(branch, 'unbalanced ground ZSS')
                branch.pop()
                continue
            if m := re.fullmatch(r'(?:persistent\((0)\) )?if (.+) \{', code):
                branch.append([m[2],*(['__once__'] if m[1] else [])])
                continue
            if m := re.fullmatch(r'} else if (.+) \{', code):
                need(branch, 'unbalanced ground ZSS else')
                branch[-1].append(m[1])
                continue
            if code == '} else {':
                need(branch, 'unbalanced ground ZSS else')
                branch[-1].append('1')
                continue
            guards = list(ancestor)
            once=any('__once__' in group for group in branch)
            for group in branch:
                predicates=[x for x in group if x!='__once__']
                guards.extend(('trigger1', '!(' + prior + ')') for prior in predicates[:-1])
                guards.append(('trigger1', predicates[-1]))
            if once:guards.append(('persistent','0'))
            if m:=re.fullmatch(r'sysVar\((\d+)\) := (.+);',code,re.I):
                yield dict(type='varset',line=line,entries=[('type','varset'),*(guards or [('trigger1','1')]),(f'sysvar({m[1]})',m[2])])
                continue
            if code=='let atEq0OrSv0 = animTime = 0 || sysVar(0);':
                yield dict(type='localset',line=line,entries=[('type','localset'),*(guards or [('trigger1','1')]),('value','animTime = 0 || sysVar(0)')])
                continue
            if m:=re.fullmatch(r'call IkSys_HitGroundEffect\((.+)\);',code):
                yield dict(type='groundimpactfx',line=line,entries=[('type','groundimpactfx'),*(guards or [('trigger1','1')]),('value',m[1])])
                continue
            if m := re.fullmatch(r'call (\w+)\((.*)\);', code):
                need(m[1] in functions and len(path) < 3, 'unproved ground ZSS call')
                params, first, last = functions[m[1]]
                args = split_values(m[2]) if m[2].strip() else []
                need(len(params) == len(args), 'unproved ground ZSS parameters')
                yield from expand(first,last,dict(zip(params,args)),path+(line,),guards)
                continue
            m = re.fullmatch(r'(\w+)\{(.*)\}', code)
            need(m, 'unsupported ground ZSS statement ' + code)
            kind = m[1].lower()
            operands=m[2]
            # Shared fightfx presentation only; preserve its exact source site
            # and ID as a receipt, not an invented own-animation Explod.
            if kind=='explod' and operands.startswith('anim: F60;') or kind=='gamemakeanim' and operands=='value: 60; pos: 0, 0; under: 1':
                kind='recoveryimpactfx';operands='value: 60'
            row = dict(type=kind,line=path[0] if path else line,
                       entries=[('type',kind),*(guards or [('trigger1','1')]),*fields(operands)])
            if path:
                row.update(originLine=line,callPath=list(path))
            yield row
        need(not branch and not pending and not multiline, 'incomplete ground ZSS branch')

    for i,end,n,raw in states:
        result=dict(file=FILE,line=i+1,number=n,entries=fields(raw),controllers=[])
        ordinals=defaultdict(int)
        for row in expand(i+1,end,{}):
            if 'callPath' in row:
                ordinals[row['line']]+=1
                row['callOrdinal']=ordinals[row['line']]
            result['controllers'].append(row)
        need(result['controllers'], 'empty pinned ground ZSS body')
        yield result


def _constants(source, owner):
    sections = read_sections(source[owner])

    def section(name):
        found = [s for s in sections if s.title == name or s.title.endswith('.'+name)]
        need(not found or len(found) == 1 and found[0].title == name, 'ambiguous ['+name+']')

        def get(key, default):
            rows = found[0].values(key) if found else []
            need(len(rows) <= 1, 'duplicate constant ' + key)
            return rows[0] if rows else default
        return get

    profile = _profile(section('data'), section('size'))
    try:
        legacy = section('constants')('legacy.cornerpushdefaults', '-1')
        profile['legacyCornerPush'] = _scalar(legacy, 65536) not in (0, 0x80000000)
    except ValueError:
        pass  # Do not admit unknown cornerpush defaults, but retain the older action bank.
    return dict(profile=profile,
                movement=_movement(section('movement')), velocity=_velocity(section('velocity')))


def _contact_power(source, owner, engine):
    # Optional pinned common constants. Older banks without the file may still
    # execute actions, but cannot infer missing HitDef power parameters.
    path = engine / 'data/common.const'
    if not path.is_file():
        return None
    if not path.resolve().is_relative_to(engine) or sha256(path.read_bytes()).hexdigest() != CONST:
        return None
    rows = [s for s in read_sections(source[owner]) if s.title == 'constants' or s.title.endswith('.constants')]
    if rows and (len(rows) != 1 or rows[0].title != 'constants'):
        return None
    values = {}
    for name, key in [('default.attack.lifetopowermul','normalAttack'),
                      ('default.gethit.lifetopowermul','normalReceive'),
                      ('super.attack.lifetopowermul','superAttack'),
                      ('super.gethit.lifetopowermul','superReceive')]:
        authored = rows[0].values(name) if rows else []
        if len(authored)>1:
            return None
        try:
            values[key] = _scalar(authored[0] if authored else str(const_value(path.read_text(),name)), 16)
            if values[key] & 0x80000000:
                return None
        except ValueError:
            return None
    return dict(commonSha256=CONST, **values)


def _contact_meters(source, owner, engine):
    path=engine/'data/common.const'
    if not path.is_file() or not path.resolve().is_relative_to(engine) or sha256(path.read_bytes()).hexdigest()!=CONST:
        return None
    rows=[s for s in read_sections(source[owner]) if s.title=='constants' or s.title.endswith('.constants')]
    if rows and (len(rows)!=1 or rows[0].title!='constants'):
        return None
    values={}
    for name,key in [('default.lifetodizzypointsmul','normalDizzy'),('super.lifetodizzypointsmul','superDizzy'),
                     ('default.lifetoguardpointsmul','normalGuard'),('super.lifetoguardpointsmul','superGuard'),
                     ('default.enable.dizzy','enableDizzy'),('default.enable.guardbreak','enableGuard')]:
        authored=rows[0].values(name) if rows else []
        if len(authored)>1:return None
        try:
            raw=authored[0] if authored else str(const_value(path.read_text(),name))
            if key.startswith('enable'):
                values[key]=_scalar(raw,16) not in (0,0x80000000)
            else:
                values[key]=_scalar(raw,16)
                if values[key]&0x80000000:return None
        except ValueError:
            return None
    return dict(commonSha256=CONST,**values)


def _hitpause_input(source, owner, engine):
    path=engine/'data/common.const'
    if not path.is_file() or not path.resolve().is_relative_to(engine) or sha256(path.read_bytes()).hexdigest()!=CONST:
        return None
    rows=[s for s in read_sections(source[owner]) if s.title=='constants' or s.title.endswith('.constants')]
    if rows and (len(rows)!=1 or rows[0].title!='constants'):
        return None
    values=rows[0].values('input.pauseonhitpause') if rows else []
    if len(values)>1:return None
    try:
        raw=values[0] if values else str(const_value(path.read_text(),'input.pauseonhitpause'))
        return _scalar(raw,1000) not in (0,0x80000000)
    except ValueError:
        return None


def _scalar(raw, bound):
    need(len(raw) <= 128 and re.fullmatch(r'[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)', raw)
         and abs(float(raw)) <= bound, 'unproved binary32 constant')
    return struct.unpack('<I', struct.pack('<f', float(raw)))[0]


def _profile(data, size):
    # Char.load first reads the legacy boxes, clones stand to crouch, then
    # applies optional per-posture sizebox values in the actor's local units.
    def scalar(raw):
        return _scalar(raw, 65536)

    legacy_top = scalar(size('height', '60')) ^ 0x80000000

    def legacy(prefix, default):
        return [scalar(size(prefix+'.'+k, default)) for k in ('front', 'back')] + [legacy_top, 0]

    def override(prefix, base):
        raw = size(prefix+'.sizebox', None)
        if raw is None:
            return base
        parts = split_values(raw)
        need(len(parts) == 4 and all(parts), 'unproved sizebox')
        left, top, right, bottom = map(scalar, parts)
        return [right, left ^ 0x80000000, top, bottom]

    ground = legacy('ground', '16')
    stand = override('stand', ground)
    crouch = override('crouch', ground)
    air = override('air', legacy('air', '12'))
    attack = [scalar(size('attack.dist', '160')), 0]
    width = size('attack.dist.width', None)
    if width is not None:
        parts = split_values(width)
        need(1 <= len(parts) <= 2 and all(parts), 'unproved attack width')
        attack[:len(parts)] = map(scalar, parts)
    height_guard=[scalar('1000'),scalar('1000')]
    authored=size('attack.dist.height',None)
    if authored is not None:
        parts=split_values(authored);need(1<=len(parts)<=2 and all(parts),'unproved guard height')
        height_guard[:len(parts)]=map(scalar,parts)
    proj_width=[scalar(size('proj.attack.dist','90')),0]
    proj_height=[scalar('1000'),scalar('1000')]
    for suffix,values in (('width',proj_width),('height',proj_height)):
        authored=size('proj.attack.dist.'+suffix,None)
        if authored is not None:
            parts=split_values(authored)
            need(1<=len(parts)<=2 and all(parts),'unproved projectile guard distance')
            values[:len(parts)]=map(scalar,parts)
    weight = literal(size('weight', '100'), 1, 1000000)
    factor = size('pushfactor', '1')
    need(0 <= float(factor) <= 16, 'unproved native pushfactor')
    return dict(bodyPush=dict(weight=weight, factor=scalar(factor)),
                life=literal(data('life', '1000'), 1, 2147483647),
                power=literal(data('power', '3000'), 0, 2147483647),
                dataAttack=literal(data('attack','100'),-2147483648,2147483647),
                dataAirJuggle=literal(data('airjuggle','15'),0,100000),
                dataDizzyPoints=literal(data('dizzypoints',data('life','1000')),0,2147483647),
                dataGuardPoints=literal(data('guardpoints',data('life','1000')),0,2147483647),
                dataDefence=literal(data('defence','100'),-2147483648,2147483647),
                scaleX=scalar(size('xscale', '1')), scaleY=scalar(size('yscale', '1')),
                height=stand[2] ^ 0x80000000,
                standing=stand, crouching=crouch, airborne=air, downed=override('down',ground), lieDownTime=literal(data('liedown.time','60'),0,100000), attackDistance=attack,guardHeight=height_guard,projGuardDistance=proj_width,projGuardHeight=proj_height)


def _movement(get):
    result = {}
    for name, default in MOVEMENT.items():
        raw = get(name, default)
        if name.startswith('down.bounce.offset.'):
            pair=get('down.bounce.offset','0,20')
            parts=split_values(pair);need(len(parts)==2,'unsupported bounce offset')
            raw=parts[0 if name.endswith('.x') else 1]
        result[name] = bits(raw, {}, name)
        need((-256 if 'threshold' in name and 'recover' in name or 'offset' in name else 0) <= float(raw) <= (1 if name.endswith('friction') else 256), 'movement constant range')
    return result


def _velocity(get):
    result = {}
    for name, axes in VELOCITY.items():
        value = get(name, None)
        parts = split_values(value) if value is not None else []
        for i, axis in enumerate(axes):
            raw = parts[i] if i < len(parts) and parts[i] else '0'
            result['velocity.' + name + '.' + axis] = bits(raw, {}, name)
    # Native char.go reads jump.neu x/y, back and fwd x; runjump defaults to regular
    # jump before its authored override. Do not invent missing baseline values.
    neu=get('jump.neu',None); back=get('jump.back',None); fwd=get('jump.fwd',None)
    if neu is not None and back is not None and fwd is not None:
        pair=split_values(neu)
        if len(pair)==2:
            rb=split_values(get('runjump.back',back+','+pair[1]))
            rf=split_values(get('runjump.fwd',fwd+','+pair[1]))
            for key,raw in [('velocity.jump.neu.x',pair[0]),('velocity.jump.y',pair[1]),('velocity.jump.back.x',back),('velocity.jump.fwd.x',fwd),('velocity.runjump.back.x',rb[0]),('velocity.runjump.fwd.x',rf[0]),('velocity.runjump.y',rf[1] if len(rf)>1 else pair[1])]:
                result[key]=bits(raw,{},key)
    for key,defaults in RECOVERY_VELOCITY.items():
        raw=get(key,None)
        parts=split_values(raw) if raw is not None else []
        for index,default in enumerate(defaults):
            field='velocity.'+key+('.'+'xy'[index] if len(defaults)==2 else '')
            result[field]=bits(parts[index] if index<len(parts) and parts[index] else default,{},field)
    return result


def _legacy_distance(version):
    # ParseMugenVersion only retains 1.0 and 1.1. A bare major has minor zero.
    parts = [v.strip() for v in version.split('.')[:2]]
    if not all(re.fullmatch(r'[0-9]{1,5}', v) for v in parts):
        return True
    return [int(v) for v in parts] not in ([1], [1, 0], [1, 1])


def _compiler_source(name, text):
    """Keep the physical line numbers. A non-State section ends the CNS body.

    The shared inventory intentionally retains loose sections for diagnostics.
    Never let a later orphan, malformed heading or StateDef +1 become another
    positive controller of an earlier state in that permissive representation.
    """
    lines = source_lines(text)
    active = False
    skipping = False
    for i, raw in enumerate(lines):
        line = raw.partition(';')[0].strip().lower()
        if not line.startswith('['):
            if skipping: lines[i] = ''
            continue
        skipping = False
        location = f'{name}:{i+1}: '
        if line.startswith('[statedef '):
            m = re.fullmatch(r'\[statedef\s+([+-]?[0-9]{1,10})\s*(?:,[^\]]*)?\]', line)
            need(m is not None, location + 'unresolved StateDef header')
            number = -10 if m[1] == '+1' else literal(m[1], -2147483648, 2147483647)
            lines[i] = f'[Statedef {number}]'
            active = True
        elif line.startswith('[state '):
            # Legacy stateCompileCNS tolerates an open controller header
            # when ignoreMostErrors is true, then skips it and its loose
            # rows until the next complete section. Never execute its body.
            if active and re.fullmatch(r'\[state\s+[+-]?[0-9]{1,10}\s*,[^\[\]=]*', line):
                lines[i] = ''
                skipping = True
            else:
                need(line.endswith(']') and active, location + 'unbound state controller')
        else:
            need(not re.match(r'^\[\s*state(?:def)?\b', line), location + 'ambiguous state heading')
            if line.endswith(']'):
                active = False
    return '\n'.join(lines)


def _appearance(line):
    """Native ReadAnimFrame flags and authored binary32 draw parameters."""
    parts = [p.strip().upper() for p in line.split(',')]
    need(5 <= len(parts) <= 10 and all(re.fullmatch(r'-?[0-9]{1,10}', p)
         and -2147483647 <= int(p) <= 2147483647 for p in parts[:5]), 'unsupported AIR element')
    parts += [''] * (10 - len(parts))
    need(parts[5] in ('', 'H', 'V', 'HV', 'VH'), 'unknown flip')
    blends = {'': (0, 255, 0), 'A': (1, 255, 255), 'A1': (1, 255, 128), 'S': (2, 255, 255), 'SA': (3, 255, 255)}
    if parts[6] in blends:
        mode, src, dst = blends[parts[6]]
    else:
        m = re.fullmatch(r'(AS|SS|SAS)([0-9]{1,4})(?:D([0-9]{1,4}))?', parts[6])
        need(m, 'unknown AIR blend')
        mode = {'AS': 1, 'SS': 2, 'SAS': 3}[m[1]]
        src, dst = min(255, int(m[2])), min(255, int(m[3])) if m[3] else (0 if mode == 1 else 255)
    params = [mode, src, dst]
    for raw, default in zip(parts[7:], ('1', '1', '0'), strict=True):
        params.append(_scalar(raw or default, 3600))
    return params


def _air(ir, raw):
    """Reject incomplete selected blocks locally, including syntax omitted by parse_air."""
    by_id = defaultdict(list)
    styles = defaultdict(list)
    bad = set()
    action = None
    for raw_line in source_lines(raw):
        line = raw_line.partition(';')[0].strip()
        if not line:
            continue
        if line.startswith('['):
            m = re.fullmatch(r'\[\s*begin\s+action\s+(-?[0-9]+)\s*\]', line, re.I)
            action = int(m[1]) if m else None
            loops = 0
        elif action is not None:
            if line.lower() == 'loopstart':
                loops += 1
                if loops > 1:
                    bad.add(action)
            elif not (re.fullmatch(r'clsn[12](?:default)?\s*:\s*\d+', line, re.I)
                      or re.fullmatch(r'clsn[12]\[\s*\d+\s*\]\s*=\s*-?\d+(?:\s*,\s*-?\d+){3}', line, re.I)):
                try:
                    styles[action].append(_appearance(line))
                except ValueError:
                    bad.add(action)
    for action in ir['actions']:
        if action['action'] >= 0:
            by_id[action['action']].append(action)
    animations, rejected = [], []
    for number, actions in sorted(by_id.items()):
        try:
            need(len(actions) == 1 and number not in bad and number <= 9_999_999,
                 'ambiguous or unsupported AIR rows')
            action, = actions
            frames = action['frames']
            loop = action['loop_start'] or 0
            need(0 <= loop < len(frames) <= 512, 'missing AIR or invalid loop')
            # Retain zero-time indices. The visible element at a given clock
            # depends on whether it was reached by reset, loop or explicit seek.
            need(all(0 <= f['time'] <= 3600 or i == len(frames)-1 and f['time'] == -1
                     for i, f in enumerate(frames)), 'unsupported AIR duration')
            need(any(f['time'] != 0 for f in frames[loop:]), 'AIR loop does not advance')
            attack, hurt = (collision_boxes(action, i, normalize_edges=True, allow_degenerate=True, native_index_fallback=True)
                            for i in (1, 2))
            need(all(len(row) <= 128 for row in attack + hurt), 'collision budget')
            def element(frame, hit, body, style):
                # Native AIR stores offsets after applying horizontal / vertical flags.
                cell = dict(frame, attack=hit, hurt=body, appearance=style)
                for flag, key in (('H', 'x'), ('V', 'y')):
                    if flag in frame['flip']:
                        cell[key] *= -1
                return cell
            animations.append(dict(id=number, loop=loop,
                elements=[element(f, a, h, style) for f, a, h, style in
                          zip(frames, attack, hurt, styles[number], strict=True)]))
        except ValueError as exc:
            rejected.append(dict(animation=number, reason=str(exc)))
    return animations, rejected


def _legacy_compiler_order(deps, source):
    # Pinned compareNatural regards st and st0 (also st1/st01) as
    # equal. The native Go map order is unspecified. For the bounded
    # legacy positive bank, equal-rank distinct members are interchangeable
    # only if their complete executable StateDef inventories are disjoint.
    # Repeated identical members retain their first definition in legacy CNS.
    ranks = defaultdict(set)
    for key, member in deps.items():
        if re.fullmatch(r'st[0-9]*', key):
            ranks[literal(key[2:] or '0', 0, 2147483647)].add(member)
    order = []
    for rank, members in sorted(ranks.items()):
        if len(members) > 1:
            states = set()
            for member in sorted(members):
                inventory = {r['number'] for r in build_ir({member: _compiler_source(member, source[member])}, '')['states']}
                need(states.isdisjoint(inventory), 'ambiguous st index: competing StateDef')
                states.update(inventory)
        order.extend(sorted(members))
    order.append(deps['cmd'])
    if 'stcommon' in deps:
        order.append(deps['stcommon'])
    order = list(dict.fromkeys(order))
    need(not any(name.lower().endswith('.zss') for name in order), 'unsupported state compiler dialect')
    return order


def _sources(archive, engine, definition):
    for member, pin in ENGINE_FILES.items():
        path = engine / member
        need(path.is_file() and path.resolve().is_relative_to(engine) and path.stat().st_size <= 4*1024*1024
             and sha256(path.read_bytes().replace(b'\r\n', b'\n')).hexdigest() == pin,
             'unproved action engine ' + member)
    source, raw_air, gaps, meta = archive_inputs(archive, definition)
    info, deps = source.source_info, meta['dependencies']
    need(not info.get('coordinateScopeError') and 'commandMember' in info and 'characterCnsMember' in info,
         'unproved DEF owner')
    need(info.get('ikemenversion') in (None, '0.0') and
         info.get('mugenversion') != 'ambiguous' and
         info.get('localcoord', '320').replace(' ', '') in ('320', '320,240'), 'unproved dialect or localcoord')
    # A missing declared sprite file isn't an alternate authority for state code.
    missing = [g for g in gaps if g['field'] != 'sprite']
    common = bool(missing)
    with zipfile.ZipFile(archive) as z:
        definitions = [n for n in z.namelist() if n.lower().endswith('.def')]
        need(meta['definition'] in definitions, 'expected a DEF member')
        meta['multipleDefinitions'] = len(definitions) > 1
        if common:
            need(not any(Path(name.replace('\\', '/')).name.lower() in ('common1.cns', 'common1.cns.zss')
                         for name in z.namelist()), 'shadowed common state source')
    if common:
        need(len(missing) == 1 and missing[0]['field'] == 'stcommon' and
             missing[0]['expression'].strip('"').lower() == 'common1.cns', 'unresolved DEF dependency')
        need(not any((engine / name).exists() for name in ('common1.cns', 'common1.cns.zss', 'data/common1.cns')),
             'shadowed common state source')
    order = _legacy_compiler_order(deps, source)
    air, air_receipt = select_equivalent_air_blocks(raw_air)
    # cns declares movement constants. It can contain executable states only
    # when explicitly included by the ordered CNS compiler as well.
    ir = build_ir({name: _compiler_source(name, source[name]) for name in order}, air)
    ir['sourceInfo'] = {**info, 'stateCompilerOrder': order, 'stateCompilerMembers': order}
    ir, precedence = select_archive_positive_states(ir)
    return source, ir, air, common, meta, precedence, air_receipt


def apply_projectile_clash_boxes(bank, overlay):
    """Apply an explicit authoring overlay to a bound character without changing source AIR."""
    from copy import deepcopy
    need(isinstance(overlay, dict) and set(overlay)=={'schema','archive','definitionSource','frames'} and
         overlay['schema']=='source-projectile-clash-v1' and overlay['archive']==bank['archive'] and
         overlay['definitionSource']==bank['definitionSource'] and isinstance(overlay['frames'],list),
         'unbound projectile clash overlay')
    result=deepcopy(bank)
    actions={a['id']:a['elements'] for a in result['animations']}
    seen=set()
    for row in overlay['frames']:
        need(isinstance(row,dict) and set(row)=={'animation','element','boxes'} and
             type(row['animation']) is int and type(row['element']) is int, 'invalid projectile clash frame')
        a,i= row['animation'],row['element']
        need(a in actions and 1<=i<=len(actions[a]) and (a,i) not in seen,'duplicate or unbound projectile clash frame')
        boxes=row['boxes']
        need(isinstance(boxes,list) and len(boxes)<=128,'invalid projectile clash box count')
        for b in boxes:
            need(isinstance(b,list) and len(b)==4 and all(type(v) is int and -2**31<=v<2**31 for v in b) and
                 b[0]<=b[2] and b[1]<=b[3],'invalid projectile clash rectangle')
        actions[a][i-1]['projectileClash']=deepcopy(boxes)
        seen.add((a,i))
    return result


def apply_projectile_reflection(bank, overlay):
    """Explicit NewKOF authoring, not a native MUGEN projectile reflection instruction."""
    from copy import deepcopy
    need(isinstance(overlay,dict) and set(overlay)=={'schema','archive','definitionSource','frames'} and
         overlay['schema']=='source-projectile-reflection-v1' and overlay['archive']==bank['archive'] and
         overlay['definitionSource']==bank['definitionSource'] and isinstance(overlay['frames'],list),'unbound projectile reflection overlay')
    result=deepcopy(bank)
    actions={a['id']:a['elements'] for a in result['animations']}
    seen=set()
    fields={'reflect':'projectileReflect','reflectable':'projectileReflectable'}
    for row in overlay['frames']:
        need(isinstance(row,dict) and {'animation','element'}<=set(row)<=({'animation','element'}|set(fields)) and
             bool(set(row)&set(fields)) and type(row['animation']) is int and type(row['element']) is int,'invalid projectile reflection frame')
        a,i=row['animation'],row['element']
        need(a in actions and 1<=i<=len(actions[a]) and (a,i) not in seen,'duplicate or unbound projectile reflection frame')
        for key,target in fields.items():
            if key in row:
                need(type(row[key]) is bool,'projectile reflection flags must be boolean')
                actions[a][i-1][target]=row[key]
        seen.add((a,i))
    return result


def apply_collision_layers(bank, overlay):
    """Bind independent authored collision layers without rewriting native Clsn1/2."""
    from copy import deepcopy
    need(isinstance(overlay,dict) and set(overlay)=={'schema','archive','definitionSource','frames'} and
         overlay['schema']=='source-collision-layers-v1' and overlay['archive']==bank['archive'] and
         overlay['definitionSource']==bank['definitionSource'] and isinstance(overlay['frames'],list),'unbound collision layer overlay')
    result=deepcopy(bank)
    actions={a['id']:a['elements'] for a in result['animations']}
    seen=set()
    fields={'throwAttack','throwHurt','guard','guardPoint','reversal','projectileCancel','projectileCancelHurt'}
    for row in overlay['frames']:
        need(isinstance(row,dict) and {'animation','element'}<=set(row)<=({'animation','element','guardPointRule'}|fields) and
             bool(set(row)&fields) and type(row['animation']) is int and type(row['element']) is int,'invalid collision layer frame')
        a,i=row['animation'],row['element']
        need(a in actions and 1<=i<=len(actions[a]) and (a,i) not in seen,'duplicate or unbound collision layer frame')
        for k in sorted(fields&set(row)):
            boxes=row[k]
            need(isinstance(boxes,list) and len(boxes)<=128,'invalid collision layer rectangle count')
            for b in boxes:
                need(isinstance(b,list) and len(b)==4 and all(type(v) is int and -2**31<=v<2**31 for v in b) and
                     b[0]<=b[2] and b[1]<=b[3],'invalid collision layer rectangle')
            actions[a][i-1][k]=deepcopy(boxes)
        if 'guardPointRule' in row:
            rule=row['guardPointRule']
            need(isinstance(rule,dict) and (set(rule)=={'mode','postures','classes'} and rule['mode']=='forceGuard' or
                  set(rule)=={'mode','postures','classes','chip','receiverPause'} and rule['mode']=='retainGuard' and
                  rule['chip'] in ('none','guardDamage') and rule['receiverPause'] in ('none','guardPause')) and
                 isinstance(rule['postures'],str) and 0<len(rule['postures'])<=3 and len(set(rule['postures']))==len(rule['postures']) and set(rule['postures'])<=set('SCA') and
                 isinstance(rule['classes'],str) and bool(rule['classes']) and len(set(rule['classes'].split(',')))==len(rule['classes'].split(',')) and
                 set(rule['classes'].split(','))<={'NA','SA','HA','NP','SP','HP'} and bool(row.get('guardPoint')),
                 'invalid authored guard point rule')
            actions[a][i-1]['guardPointRule']=deepcopy(rule)
        seen.add((a,i))
    return result


def compile_bank(archive, engine, definition=None):
    archive, engine = Path(archive), Path(engine).resolve()
    source, ir, raw_air, common, meta, precedence, equivalent_air = _sources(archive, engine, definition)
    info = ir['sourceInfo']
    token=_POWER_LEGACY.set(_legacy_distance(info.get('mugenversion','')))
    try:
        return _compile_loaded_bank(source,ir,raw_air,common,meta,precedence,equivalent_air,engine)
    finally:
        _POWER_LEGACY.reset(token)


def _literal_state(operand):
    if operand and operand['kind']=='number' and re.fullmatch(r'[0-9]+',operand['value']):
        return int(operand['value'])
    return None


def _terminal_foreign_recovery(row):
    # Foreign I is limited to a grounded, uncontrollable, side-effect-bounded
    # get-up body which explicitly resets fall and returns to own neutral.
    hd=row['header']; sites=row['controllers']
    if set(hd)!={'type','movetype','physics'} or tuple(hd[k]['value'] for k in ('type','movetype','physics'))!=('L','I','N'):
        return False
    def equals(expr,key,value):
        return expr==Expr('binary','=',(Expr('symbol',key),Expr('number',str(value)))).document()
    def pure(expr):
        return expr['kind'] not in ('assign','unresolved') and not (expr['kind']=='symbol' and expr['value']=='random') and all(pure(a) for a in expr['args'])
    if not sites or any(c['barrier'] is not None or c['kind'] not in ('changeanim','velset','nothitby','hitfallset','selfstate') or
        c['persistent']!=1 or c['ignoreHitPause'] or c.get('callPath') or not pure(c['condition']) or
        not all(pure(v) for v in c['values'].values()) for c in sites): return False
    terminal=sites[-1]
    if terminal['kind']!='selfstate' or set(terminal['values'])!={'value','ctrl'} or _literal_state(terminal['values']['value'])!=0 or _literal_state(terminal['values']['ctrl'])!=1 or not equals(terminal['condition'],'animtime',0):
        return False
    if any(c['kind']=='selfstate' for c in sites[:-1]): return False
    falls=[c for c in sites if c['kind']=='hitfallset']
    if len(falls)!=1 or _literal_state(falls[0]['values'].get('value'))!=1 or not equals(falls[0]['condition'],'animtime',0):return False
    if any(c['kind']=='velset' and (set(c['values'])!={'x'} or _literal_state(c['values']['x'])!=0 or not equals(c['condition'],'time',0)) or
           c['kind']=='changeanim' and set(c['values'])!={'value'} for c in sites):return False
    return any(c['kind']=='changeanim' for c in sites) and any(c['kind']=='nothitby' and c['condition']==Expr('number','1').document() and
        c['values'].get('value')==Expr('string','SCA').document() for c in sites)


def _foreign_reaction_closure(states):
    """Follow literal H entries and H-to-H edges, plus proven terminal L/I get-up.
    A SelfState is an own-bank exit, never an extra foreign graph edge."""
    def destination(c,field):
        return None if c['barrier'] is not None else _literal_state(c['values'].get(field))
    def throw_destinations(expr,depth=0):
        literal=_literal_state(expr)
        if literal is not None:return {literal}
        if depth>=4 or not expr or expr['kind']!='call' or expr['value'] not in ('ifelse','cond') or len(expr['args'])!=3:return set()
        a=throw_destinations(expr['args'][1],depth+1);b=throw_destinations(expr['args'][2],depth+1)
        return a|b if a and b else set()
    h={n for n,r in states.items() if r['header']['movetype']['value']=='H'}
    recover={n for n,r in states.items() if _terminal_foreign_recovery(r)}
    roots=set();throw_issuers=set()
    for row in states.values():
        if row['header']['movetype']['value'] not in ('A','I','U'):continue
        hit_ids={destination(c,'id') for c in row['controllers'] if c['kind']=='hitdef' and
                 c['barrier'] is None and c['values'].get('attr',{}).get('value','').endswith('A')}
        for c in row['controllers']:
            if c['kind']=='targetstate' and destination(c,'id') is not None and destination(c,'id') in hit_ids:
                if (dest:=destination(c,'value')) in h:roots.add(dest)
            if c['kind']!='hitdef' or c['barrier'] is not None:continue
            owner=c['values'].get('p2getp1state')
            if owner is not None and _literal_state(owner)!=1:continue
            dest=destination(c,'p2stateno')
            if dest in h:roots.add(dest)
            values=c['values']
            target=values.get('p2stateno',{})
            # A projectile Helper may choose a foreign H state from the
            # receiver's actual posture. Discovery is not execution authority.
            posture=Expr('binary','!=',(Expr('symbol','p2statetype'),Expr('string','A'))).document()
            if values.get('attr',{}).get('value')=='S,HP' and target.get('kind')=='call' and target.get('value')=='ifelse' and len(target.get('args',[]))==3 and target['args'][0]==posture:
                a,b=(_literal_state(x) for x in target['args'][1:])
                if a in h and b in h:roots.update((a,b))
            strike_capture=(values.get('attr',{}).get('value')=='S,SA' and
                values.get('priority.type',{}).get('value')=='MISS' and values.get('guardflag',{}).get('value')=='MA' and
                _literal_state(values.get('damage'))==0 and _literal_state(values.get('numhits'))==0 and
                _literal_state(values.get('hitpausedefender'))==12 and destination(c,'p2stateno') in h)
            if (values.get('attr',{}).get('value')=='S,NT' or strike_capture) and 'p1stateno' in values:
                roots.update(throw_destinations(c['values'].get('p2stateno'))&h)
                throw_issuers.update(throw_destinations(c['values'].get('p1stateno')))
    # Delayed capture: the zero-damage MISS strike names its own target,
    # and a later ChangeState branches on that exact TargetState result.
    # Discover only the authored carry-to-edge and bound damage body.
    def compare(c,op,symbol,value):
        return c==Expr('binary',op,(Expr('symbol',symbol),Expr('number',str(value)))).document()
    def after_capture(c,target):
        return c.get('kind') in ('binary','group') and c.get('value')=='&&' and len(c.get('args',[]))==2 and (
            c['args'][0]==Expr('symbol','movehit').document() and compare(c['args'][1],'=','p2stateno',target))
    for row in states.values():
        if row['header']['movetype']['value']!='A':continue
        sites=row['controllers']
        for j,transfer in enumerate(sites):
            if transfer['kind']!='targetstate' or (hit_id:=destination(transfer,'id')) is None or (victim:=destination(transfer,'value')) not in h or not compare(transfer['condition'],'=','movehit',1):continue
            if not any(c['kind']=='hitdef' and destination(c,'id')==hit_id and
                c['values'].get('attr',{}).get('value')=='S,SA' and c['values'].get('priority.type',{}).get('value')=='MISS' and
                c['values'].get('fall',{}).get('value')=='1' and c['values'].get('damage',{}).get('value','0')=='0' and
                not {'p1stateno','p2stateno'}.intersection(c['values']) for c in sites[:j]):continue
            for branch in sites[j+1:]:
                if branch['kind']!='changestate' or not after_capture(branch['condition'],victim):continue
                carry=states.get(destination(branch,'value'))
                if not carry or carry['header']['movetype']['value']!='A' or not any(c['kind']=='targetbind' and c['barrier'] is None and c['values'].get('time',{}).get('value')=='-1' for c in carry['controllers']):continue
                for edge in carry['controllers']:
                    if edge['kind']!='changestate' or not compare(edge['condition'],'<=','frontedgebodydist',0):continue
                    finish=states.get(destination(edge,'value'))
                    if not finish or finish['header']['movetype']['value']!='A' or not any(c['kind']=='targetbind' and c['barrier'] is None for c in finish['controllers']) or not any(c['kind']=='targetlifeadd' and c['barrier'] is None for c in finish['controllers']):continue
                    for c in finish['controllers']:
                        if c['kind']=='targetstate' and (target:=destination(c,'value')) in h:roots.add(target)
    # Counted nonlethal strike followed by an authored undirected target
    # capture body. Discover both foreign destinations only from the complete
    # source graph; live TargetState authority is independently established.
    for row in states.values():
        if row['header']['movetype']['value']!='A':continue
        sites=row['controllers']
        for j,branch in enumerate(sites):
            if branch['kind']!='changestate' or branch['barrier'] is not None or not compare(branch['condition'],'=','movehit',1):continue
            if not any(c['kind']=='hitdef' and c['barrier'] is None and c['values'].get('attr',{}).get('value')=='S,SA' and
                (_literal_state(c['values'].get('damage')) or 0)>0 and _literal_state(c['values'].get('kill'))==0 and
                ('id' not in c['values'] or _literal_state(c['values'].get('id')) is not None) and
                not {'p1stateno','p2stateno'}.intersection(c['values']) for c in sites[:j]):continue
            finish=states.get(destination(branch,'value'))
            if not finish or finish['header']['movetype']['value']!='A':continue
            body=finish['controllers']
            transfers=[c for c in body if c['kind']=='targetstate']
            targets=[destination(c,'value') for c in transfers]
            if len(transfers)!=2 or len(set(targets))!=2 or any(t not in h for t in targets) or any('id' in c['values'] for c in transfers) or not compare(transfers[0]['condition'],'=','time',0):continue
            if not any(c['kind']=='targetbind' and c['barrier'] is None and _literal_state(c['values'].get('time'))==1 for c in body):continue
            if not any(c['kind']=='targetlifeadd' and c['barrier'] is None and c['values'].get('value',{}).get('kind')=='unary' and
                c['values']['value']['value']=='-' and (_literal_state(c['values']['value']['args'][0]) or 0)>0 for c in body):continue
            roots.update(targets)
    for n in throw_issuers:
        for c in states.get(n,{}).get('controllers',[]):
            if c['kind']=='targetstate' and (dest:=destination(c,'value')) in h:roots.add(dest)
    closure=set(roots)
    todo=list(roots)
    while todo:
        for c in states[todo.pop()]['controllers']:
            if c['kind']!='changestate':continue
            dest=destination(c,'value')
            if dest in h and dest not in closure:
                closure.add(dest);todo.append(dest)
            elif dest in recover:closure.add(dest)
    return closure


def _borrowed_reaction_candidates(by_number):
    # Speculative discovery never changes normal state compilation; recheck
    # reachability after complete bodies have passed compilation.
    states={}
    for n,rows in by_number.items():
        if len(rows)!=1:continue
        row=rows[0]
        try:entry=header(row['entries'],True,not row['file'].lower().endswith('.zss'))
        except ValueError:continue
        move=entry['movetype']['value']
        recovery=move=='I' and entry['type']['value']=='L' and entry['physics']['value']=='N'
        paired_throw=any(c['type']=='targetlifeadd' for c in row['controllers']) and any(c['type']=='targetbind' for c in row['controllers'])
        relevant=None if recovery else ('changestate',) if move=='H' else ('hitdef','targetstate','changestate','targetbind','targetlifeadd')
        controllers=[]
        for c in row['controllers']:
            if relevant is not None and c['type'] not in relevant:continue
            try:controllers.append(compile_site(c,not row['file'].lower().endswith('.zss'),move=='H' or recovery,paired_throw))
            except ValueError:
                if recovery:controllers=[];break
                continue
        states[n]=dict(header=entry,controllers=controllers)
    return _foreign_reaction_closure(states)


def _compile_loaded_bank(source,ir,raw_air,common,meta,precedence,equivalent_air,engine):
    info = ir['sourceInfo']
    by_number = defaultdict(list)
    globals_ = []
    for state in ir['states']:
        if state['number'] < 0:
            globals_.append(dict(state=state['number'], file=state['file'], line=state['line'],
                                 controllers=[dict(line=c['line'], kind=c['type']) for c in state['controllers']]))
        else:
            by_number[state['number']].append(state)
    if common:
        for state in _common_rows((engine / FILE).read_text('utf-8-sig')):
            by_number.setdefault(state['number'], [state])
    need(0 < len(by_number) <= 4096, 'positive state budget')
    air, air_rejections = _air(ir, raw_air)
    available = {a['id'] for a in air}
    states, rejected = [], []
    borrowed = _borrowed_reaction_candidates(by_number)
    reaction_states = GROUND_REACTION_STATES | BORROWED_REACTION_STATES | borrowed
    for number, rows in sorted(by_number.items()):
        row = rows[0]
        problems = []
        controllers = []

        def reject(site, exc):
            problems.append(dict(state=number, file=row['file'], line=site['line'],
                                 kind=site.get('type', 'statedef'), reason=str(exc)))

        try:
            need(len(rows) == 1, 'unresolved duplicate positive definition')
            need(number <= 9_999_999, 'state outside supported range')
            entry = header(row['entries'], number in reaction_states,not row['file'].lower().endswith('.zss'))
            anim = entry.get('anim')
            if anim and anim['kind'] == 'number' and anim['value'].isdigit():
                need(int(anim['value']) in available, 'missing or unsupported entry AIR ' + anim['value'])
        except ValueError as exc:
            reject(row, exc)
        paired_throw=any(c['type']=='targetlifeadd' for c in row['controllers']) and any(c['type']=='targetbind' for c in row['controllers'])
        for site in row['controllers']:
            try:
                controllers.append(compile_site(site, not row["file"].lower().endswith(".zss"), number in reaction_states | GROUND_GUARD_STATES, paired_throw))
            except ValueError as exc:
                reject(site, exc)
        motions = sum(c['kind'] in MOTION for c in controllers)
        if motions > 16 or len(controllers)-motions > 128:
            reject(row, 'source controller budget')
        if problems:
            rejected.extend(problems)
        else:
            states.append(dict(state=number, file=row['file'], line=row['line'],
                               header=entry, controllers=controllers))
    proved = _foreign_reaction_closure({r['state']:r for r in states})
    disconnected = borrowed - proved - GROUND_REACTION_STATES - BORROWED_REACTION_STATES
    for row in states[:]:
        if row['state'] in disconnected:
            states.remove(row)
            rejected.append(dict(state=row['state'],file=row['file'],line=row['line'],kind='statedef',reason='unproved compiled borrowed reaction reachability'))
    constants=_constants(source, info['characterCnsMember'])
    power=_contact_power(source, info['characterCnsMember'], engine)
    if power is not None:
        constants['profile']['contactPower']=power
    else:
        constants['profile'].pop('legacyCornerPush', None)
    meters=_contact_meters(source,info['characterCnsMember'],engine)
    if meters is not None:constants['profile']['contactMeters']=meters
    hitpause=_hitpause_input(source,info['characterCnsMember'],engine)
    if hitpause is not None:
        constants['profile']['hitPauseInput']=dict(commonSha256=CONST,enabled=hitpause)
    return dict(schema=SCHEMA, engine=ENGINE, engineFiles=ENGINE_FILES, archive=meta['zipSha256'],
                definition=meta['definition'], definitionSource=meta['definitionSha256'],
                multipleDefinitions=meta['multipleDefinitions'],
                commandSource=sha256(source[info['commandMember']].encode()).hexdigest(), members=meta['memberSha256'],
                order=info['stateCompilerOrder'], precedence=precedence, equivalentAir=equivalent_air,
                commonReturns=common, truncateDistance=_legacy_distance(info.get('mugenversion', '')),
                **constants,
                states=states, animations=air,
                rejected=rejected, rejectedAnimations=air_rejections, negativeStates=globals_,
                scope='positive-root-only', globalEffectsLinked=False, battleAdmitted=False)


def encode(bank):
    # Values dictionaries have native parameter evaluation order.
    wire = json.dumps(bank, ensure_ascii=True, separators=(',', ':'), allow_nan=False).encode()
    need(0 < len(wire) <= 64*1024*1024, 'positive program wire budget')
    return wire


def summary(bank):
    guarded = [(s['state'], c['kind']) for s in bank['states'] for c in s['controllers']
               if c['barrier'] or _guarded(c['condition'])]
    # Distinguish selection from unexecuted global effects. Keep all original
    # source coordinates in the private product and only counts in the summary.
    selection = 0
    external = defaultdict(Counter)
    for row in bank['negativeStates']:
        if row['state'] == -1:
            selection += len(row['controllers'])
        else:
            external[str(row['state'])].update(c['kind'] for c in row['controllers'])
    return dict(archive=bank['archive'], multipleDefinitions=bank['multipleDefinitions'],
                compiled=len(bank['states']), guarded=len({n for n, _ in guarded}),
                guardedControllers=dict(Counter(k for _, k in guarded)),
                rejected=len({r['state'] for r in bank['rejected']}), air=len(bank['animations']),
                rejectedSites=dict(Counter(r['kind'] for r in bank['rejected'])),
                rejectedAir=len(bank['rejectedAnimations']), negativeBlocks=len(bank['negativeStates']),
                selectionControllers=selection, externalControllers={key: dict(v) for key, v in external.items()},
                globalEffectsLinked=False, battleAdmitted=False)


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument('zip_path', type=Path)
    parser.add_argument('output', type=Path)
    parser.add_argument('--action-bank', action='store_true', required=True)
    parser.add_argument('--engine', required=True, type=Path)
    parser.add_argument('--def-file')
    args = parser.parse_args()
    try:
        need(not args.output.exists() and not args.output.resolve().is_relative_to(ROOT),
             'fresh private output outside the repository required')
        bank = compile_bank(args.zip_path, args.engine, args.def_file)
        wire = encode(bank)
        args.output.parent.mkdir(parents=True, exist_ok=True)
        with args.output.open('xb') as stream:
            stream.write(wire)
    except (KeyError, ValueError, OSError, zipfile.BadZipFile) as exc:
        parser.exit(1, 'Action bank refused: ' + str(exc) + '\n')
    print(json.dumps(dict(**summary(bank), sha256=sha256(wire).hexdigest())))


if __name__ == '__main__':
    main()
