"""Exact bounded root PalFX source admission; no shared object color alias."""
import re
from .source_objects import expect,cond,ObjectGap
from .source_coordinates import base_mugen1
from .source_text import source_lines
from .global_objects import guard_ast
from .expressions import Expr
from .source_root_identity import identity_subject

FIELDS={'type','time','add','mul','persistent','ignorehitpause'}


def topology_predicate(e):
    # The fixed source compiler recognizes a direct TeamMode comparison to
    # an unquoted enum, or the bare numeric NumEnemy symbol. No aliases,
    # generalized string values, selected actors or arbitrary call syntax.
    if e==Expr('symbol','numenemy'):return Expr('symbol','sourceenemycount')
    if e.kind=='binary' and e.value in ('=','!=') and len(e.args)==2:
        left,right=e.args
        if left==Expr('symbol','teammode') and right.kind=='symbol' and right.value in ('single','simul','turns','tag'):
            test=Expr('rootteammode',right.value)
            return test if e.value=='=' else Expr('unary','!', (test,))
    return None


def native_early_guard(e,identity):
    if topology_predicate(e) is not None or identity and identity_subject(e) is not None:return True
    return (e.kind in ('number','binary','unary','group') or
        e.kind=='call' and e.value in ('var','fvar') or e==Expr('symbol','gametime')) and all(
            native_early_guard(a,identity) for a in e.args)

def prove_scope(link,domain):
    anchor=link.original['states'][0]
    native=domain.get('nativeRoundEntry') is True
    expect(link.schema_version==2 and not any(k in domain for k in (
        'nativeRoundStartState','rootNativeIntegers','rootPaletteBootstrap','rootOpeningConfigHelper',
        'rootOpeningRetirement','winnerReturnTerminal','targetStateRuntime','hitStateObjects','attackStateObjects')),
        anchor,'rootPalette','root PalFX requires an ordinary or independently proved native entry source domain')
    if native:
        expect('rootNeutralState' in domain and 'rootIntegerSlots' in domain,anchor,'rootPalette',
               'native root local PalFX requires the actual owned native root cell and neutral domain')
    else:
        expect(not any(k in domain for k in ('nativeRoundEntry','rootNeutralState','rootIntegerSlots','rootFloatSlots')),
               anchor,'rootPalette','unproved root local PalFX lifecycle')
    try:base_mugen1(link.original.get('sourceInfo',{}))
    except ValueError as error:raise ObjectGap(anchor,'rootPalette',str(error)) from error
    # The real shader is the proved normal-blend static RGB projection.
    # The normal AIR reader alone drops additional source color columns.
    for line,raw in enumerate(source_lines(link.air),1):
        s=raw.partition(';')[0].strip()
        if not s or s.lower()=='loopstart' or re.fullmatch(r'\[\s*begin\s+action\s+[0-9]+\s*\]',s,re.I):continue
        if re.match(r'^clsn[12](?:default)?(?:\s*\[\s*\d+\s*\])?\s*[:=]',s,re.I):continue
        parts=[p.strip() for p in s.split(',')]
        expect(len(parts) in (5,6) and all(re.fullmatch(r'-?[0-9]+',p) for p in parts[:5]) and
               (len(parts)==5 or parts[5].upper() in ('H','V','HV','VH')),
               anchor,'rootPalette',f'root normal-color AIR requires explicit proved blending and no unsupported presentation modifier (AIR line {line})')
    for s in link.original['states']:
        for c in s['controllers']:
            if c['type'] in ('allpalfx','bgpalfx','remappal','remapsprite','modifyplayer'):
                expect(False,c,'rootPalette','unproved global or palette index behavior: '+c['type'])
            if c['type']=='palfx' and s['number']!=-2:
                expect(False,c,'rootPalette','this source PalFX scope requires the actual root global owner')


def literal(raw,row,field,minimum,maximum):
    expect(isinstance(raw,str) and re.fullmatch(r'-?(0|[1-9][0-9]{0,7})',raw),row,field,
           'root local PalFX requires a literal integer')
    n=int(raw)
    expect(minimum<=n<=maximum,row,field,'unsupported root local PalFX operand range')
    return n

def rgb(values,row,key,default,minimum,maximum):
    if key not in values:return [default]*3
    parts=[p.strip() for p in values[key].split(',')]
    expect(len(parts)==3,row,key,'root local PalFX needs three literal RGB lanes')
    return [literal(p,row,key,minimum,maximum) for p in parts]


def lower_writers(link,normalized):
    if link.palette_pending and len(link.palette_pending)+len(link.global_controllers)>128:
        with link.checking('root-palette-writer'):
            expect(False,link.palette_pending[0][0],'rootPalette','source root PalFX and bank controller budget exceeds 128')
        return
    for row,order in link.palette_pending:
        with link.checking('root-palette-writer'):
            fields=[k for k,_ in row['entries'] if not re.fullmatch(r'trigger(?:all|[1-9][0-9]*)',k)]
            f=dict(row['entries'])
            expect(len(fields)==len(set(fields)) and set(fields)<=FIELDS and f.get('persistent','1')=='1' and
                   f.get('ignorehitpause','0') in ('0','1'),row,'rootPalette','unsupported root PalFX field, actor, duplicate or persistence')
            effect=dict(time=literal(f.get('time','0'),row,'time',-1,3600),add=rgb(f,row,'add',0,-255,255),
                        mul=rgb(f,row,'mul',256,0,256))
            node=link.node(f"root-palette:{row['file']}:{row['line']}",'root-local-palette-writer',row,order=order)
            predicate=guard_ast(cond(row),link,row,node,identity_writer=True,native_palette=link.round_entry is not None)
            def check(e):
                if e.kind=='identityeq':return
                if link.round_entry is not None and (e.kind=='rootteammode' or e==Expr('symbol','sourceenemycount')):return
                allowed=(e.kind in ('number','rootvar') or e.kind=='symbol' and e.value=='sourcegametime' or
                         e.kind=='unary' and e.value=='!' or e.kind in ('group','binary') and
                         e.value in ('&&','||','=','!=','<','<=','>','>='))
                expect(allowed,row,'trigger','unproved root PalFX clock, variable or actor predicate')
                for a in e.args:check(a)
            check(predicate)
            link.root_palette_writes.append(dict(order=order,condition=predicate.document(),
                  ignoreHitPause=f.get('ignorehitpause','0')=='1',**effect))
            link.edge('contains','state:-2',node,row,phase='pre-CMD/source-order')
            normalized.add((row['file'],row['line']))


def ownership_gap(link,moves):
    for d in link.all_definitions():
        births=[r for r in link.rules if r['targetDefinitionId']==d['id']]
        independent=bool(births) and all(r.get('paletteOwnership')=='independent' for r in births)
        if d.get('presentation') and not independent or d.get('combat') or any(c['kind']=='explod'
            for row in (d,*d.get('states',())) for c in row['program']['controllers']):
            return 'unproved root local palette ownership of a visual, combat or Explod object'
    if any(m.get('projectiles') or m.get('superPause',{}).get('movetime',0)>0 or
           any(c['kind']=='explod' for c in m.get('sourceProgram',{}).get('controllers',())) for m in moves.values()):
        return 'unproved root local palette ownership of action effects or movable SuperPause'
    return None
