"""Lower a proven prefix of ordered native source writes. Never an independent game RNG.

This value program consumes already qualified named command booleans; it does not install
an outcome state or manufacture a physical-input or random provider.
"""
import re
from .expressions import Expr, ExpressionError, parse_expression
from .source_objects import ObjectGap,clauses,clean,command_ref,expect,literal,variable
from .source_cmd_hold import exact_fields, resolve_hold


def _literal_command_operands(text):
    # The general CNS AST also calls S/C/A/L/I/H/N strings in state-attribute contexts.
    # The pinned command compiler instead takes a dedicated path ONLY after a real quote
    # (compiler.go:2197-2217). Exclude command-like words inside a quoted binding name.
    for token in re.finditer(r'"[^"\r\n]*"|\bcommand\b',text,re.I):
        if token.group().lower()=='command' and not re.match(r'\s*(?:!=|=)\s*"',text[token.end():]):
            return False
    return True


def _not_held(n):
    if n.kind=='binary' and n.value=='!=' and len(n.args)==2 and n.args[0]==Expr('symbol','command') and n.args[1].kind=='string':
        return n.args[1].value
    if n.kind=='unary' and n.value=='!' and len(n.args)==1:return command_ref(n.args[0])


def _row(link,c,slot,policy):
    v=clean(c,{'v','value',*(k for k,_ in c['entries'] if k.startswith('var('))})
    key,value,fields=variable(c,v)
    expect(key=='var('+str(slot)+')' and v.get('persistent','1')=='1' and
           {k for k in v if not k.startswith('trigger')}-{'type','ignorehitpause','persistent'}==fields,
           c,'variable','ordered selector needs one repeatable local integer slot')
    raw=[(k,x) for k,x in c['entries'] if k.startswith('trigger')]
    rows=[(k,parse_expression(x)) for k,x in raw]
    expect([k for k,_ in rows]==['trigger1','trigger2','trigger2'],c,'trigger',
           'expected hold OR (all holds absent then one separately evaluated random trigger)')
    expect(all(_literal_command_operands(x) for _,x in raw[:2]),c,'command','command comparison needs a quoted literal source name')
    primary,idle,rng=[n for _,n in rows]
    name=command_ref(primary);blocked=[_not_held(n) for n in clauses(idle,'&&')]
    expect(name is not None and len(blocked)==len(set(blocked)) and 2<=len(blocked)<=4 and None not in blocked,c,'command','expected unique negative command predicates')
    button,site,buff=resolve_hold(link,c,name,policy)
    expect(rng.kind=='binary' and rng.value=='=' and len(rng.args)==2,c,'random','expected literal random comparison')
    left,eq=rng.args
    expect(left.kind=='binary' and left.value=='%' and left.args[0]==Expr('symbol','random') and left.args[1].kind=='number' and eq.kind=='number',c,'random','expected one source Random modulo a literal')
    m=literal(left.args[1].value,c,'random');k=literal(eq.value,c,'random')
    expect(2<=m<=1000 and 0<=k<m,c,'random','invalid modulo or residue')
    return {'controllerLine':c['line'],'command':name,'button':button,'commandSite':site,'inheritedBufferSite':buff,
            'notHeld':blocked,'modulo':m,'equals':k,'write':literal(value,c,'value')}


def prove(owner,site,slot,base,earlier,link,policy):
    if slot is None or link is None or site<2:return None
    # Identify by source shape; number/name, ordinals, button order and destination values are not constants.
    prefix=[]
    for c in owner['controllers'][:site]:
        if c['type']!='varset' or not any(k=='trigger2' and 'random' in v.lower() for k,v in c['entries']):break
        prefix.append(c)
    if not 2<=len(prefix)<=4:return None
    try:
        # Even an explicit per-command buffer.time leaves unrelated switches inherited.
        # Legacy winner profiles have a different contract; keep this gate local.
        member=link.original.get('sourceInfo',{}).get('commandMember')
        for section in link.original['otherSections']:
            if section['file']==member and section['title']=='defaults':
                exact_fields(section,(),('command.time','command.buffer.time'))
        rows=[dict(ordinal=i,**_row(link,c,slot,policy)) for i,c in enumerate(prefix)]
        names={r['command'] for r in rows};buttons={r['button'] for r in rows}
        expect(len(rows)==len(names)==len(buttons) and all(set(r['notHeld'])==names for r in rows),prefix[0],'command',
               'every no-input guard must read exactly these distinct same-owner source holds')
        expect(all(0<=base+r['write']<=2147483647 for r in rows),prefix[0],'value','derived source-state number is outside supported integer range')
    except (ObjectGap,ExpressionError) as err:
        return {'status':'refused','field':getattr(err,'field','trigger'),'reason':str(err)}
    after=[w for w in earlier if w['controller']>=len(rows)]
    later_control=any(c['type'] in ('changestate','selfstate','targetstate','hitoverride') for c in owner['controllers'][len(rows):site])
    return {'status':'proved-local-only','slot':slot,'base':base,'rows':rows,'requires':'one eligible uninterrupted execution of the prefix, actual source CMD results and the current shared native RNG stream',
            'closedEffectiveHeldMasks':(1<<len(rows))-1,'emptyCommandSetDraws':len(rows),'unmatchedPreservesIncoming':True,
            'directLaterWriteSites':sorted({w['line'] for w in after}),'explicitLocalTransitionKindInSuffix':later_control,
            'scope':'at prefix exit only; intervening controllers, external writers, selected entry and resource dependencies remain open'}


def apply_proved_prefix(proof,command_results,incoming,next_random):
    """Evaluate only the emitted local operation. No synthetic seed, source resources, or effect on the game."""
    if proof.get('status')!='proved-local-only':raise ValueError('prefix not proved')
    known={r['command'] for r in proof['rows']}
    if set(command_results)!=known or any(type(x) is not bool for x in command_results.values()):raise ValueError('missing or ambiguous actual CMD results')
    if type(incoming) is not int or not -2147483648<=incoming<=2147483647:raise ValueError('missing or invalid incoming source integer')
    value=incoming;draws=0;written=[]
    for row in proof['rows']:
        go=command_results[row['command']]
        if not go and not any(command_results[n] for n in row['notHeld']):
            sample=next_random()
            if type(sample) is not int or not 0<=sample<=999:raise ValueError('missing or invalid source Random value')
            draws+=1;go=sample%row['modulo']==row['equals']
        if go:value=row['write'];written.append(row['ordinal'])
    return value,draws,written
