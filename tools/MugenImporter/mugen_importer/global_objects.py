"""Opt-in source global controllers for the unified linker. No character profiles."""
import re
from .expressions import Expr
from .source_objects import ObjectGap, cond, expect, helper_ref, literal
from .combat_profile import constant

def valid_domain(cfg):
    if not isinstance(cfg,dict) or type(cfg.get('schemaVersion')) is not int:return False
    if 'ownMinusThreeWithRootCreators' in cfg:
        return (cfg['schemaVersion']==2 and cfg['ownMinusThreeWithRootCreators'] is True and
                set(cfg)<={'schemaVersion','ownMinusThreeWithRootCreators','repeatOwnedRootCreator','repeatOwnedRootCreatorClock','repeatOwnedRootParentWrite','repeatOwnedRootParentPredicate','repeatOwnedLocalPredicateStore','repeatOwnedLocalHeaderDefaults','repeatOwnedLocalIndependentAir','repeatOwnedLocalParentSelect','repeatOwnedLocalRetainedOutro','repeatOwnedLocalNonretiringNeutral','repeatOwnedLocalSingleTransition','repeatOwnedLocalInheritedAnimation','repeatOwnedLocalExplicitAnimationRestart'} and
                ('repeatOwnedRootCreator' not in cfg or cfg['repeatOwnedRootCreator'] is True) and
                ('repeatOwnedRootCreatorClock' not in cfg or cfg['repeatOwnedRootCreatorClock'] is True and cfg.get('repeatOwnedRootCreator') is True) and
                ('repeatOwnedRootParentWrite' not in cfg or cfg['repeatOwnedRootParentWrite'] is True and cfg.get('repeatOwnedRootCreatorClock') is True) and
                ('repeatOwnedRootParentPredicate' not in cfg or cfg['repeatOwnedRootParentPredicate'] is True and cfg.get('repeatOwnedRootParentWrite') is True) and
                ('repeatOwnedLocalPredicateStore' not in cfg or cfg['repeatOwnedLocalPredicateStore'] is True and cfg.get('repeatOwnedRootParentPredicate') is True) and
                ('repeatOwnedLocalHeaderDefaults' not in cfg or cfg['repeatOwnedLocalHeaderDefaults'] is True and cfg.get('repeatOwnedLocalPredicateStore') is True) and
                ('repeatOwnedLocalIndependentAir' not in cfg or cfg['repeatOwnedLocalIndependentAir'] is True and cfg.get('repeatOwnedLocalHeaderDefaults') is True) and
                ('repeatOwnedLocalParentSelect' not in cfg or cfg['repeatOwnedLocalParentSelect'] is True and cfg.get('repeatOwnedLocalIndependentAir') is True) and
                ('repeatOwnedLocalRetainedOutro' not in cfg or cfg['repeatOwnedLocalRetainedOutro'] is True and cfg.get('repeatOwnedLocalParentSelect') is True) and
                ('repeatOwnedLocalNonretiringNeutral' not in cfg or cfg['repeatOwnedLocalNonretiringNeutral'] is True and cfg.get('repeatOwnedLocalRetainedOutro') is True) and
                ('repeatOwnedLocalSingleTransition' not in cfg or cfg['repeatOwnedLocalSingleTransition'] is True and cfg.get('repeatOwnedLocalNonretiringNeutral') is True) and
                ('repeatOwnedLocalInheritedAnimation' not in cfg or cfg['repeatOwnedLocalInheritedAnimation'] is True and cfg.get('repeatOwnedLocalSingleTransition') is True) and
                ('repeatOwnedLocalExplicitAnimationRestart' not in cfg or
                 cfg['repeatOwnedLocalExplicitAnimationRestart'] is True and cfg.get('repeatOwnedLocalSingleTransition') is True and
                 'repeatOwnedLocalInheritedAnimation' not in cfg))
    if 'rootOnly' in cfg:
        return (cfg['schemaVersion']==2 and cfg['rootOnly'] is True and
                set(cfg)<={'schemaVersion','rootOnly','ownMinusThree'} and
                ('ownMinusThree' not in cfg or cfg['ownMinusThree'] is True))
    if cfg['schemaVersion']==1:
        return set(cfg)=={'schemaVersion','nativeRoundStartState'} and type(cfg['nativeRoundStartState']) is int
    return (cfg['schemaVersion']==2 and set(cfg)<={'schemaVersion','nativeRoundStartState','hitStateObjects','targetStateRuntime','attackStateObjects','targetBindRuntime','rootIdentityPredicates','rootPaletteFxRuntime'} and
            ('rootPaletteFxRuntime' not in cfg or cfg['rootPaletteFxRuntime'] is True) and
            ('rootIdentityPredicates' not in cfg or cfg['rootIdentityPredicates'] is True) and
            ('targetBindRuntime' not in cfg or cfg['targetBindRuntime'] is True and cfg.get('targetStateRuntime') is True and bool(cfg.get('hitStateObjects'))) and
            ('targetStateRuntime' not in cfg or cfg['targetStateRuntime'] is True) and
            ('nativeRoundStartState' not in cfg or type(cfg['nativeRoundStartState']) is int and cfg['nativeRoundStartState']>=0) and
            ('hitStateObjects' not in cfg or isinstance(cfg['hitStateObjects'],list) and len(cfg['hitStateObjects'])<=128 and
             all(type(i) is int and 0<=i<=2147483647 for i in cfg['hitStateObjects']) and len(set(cfg['hitStateObjects']))==len(cfg['hitStateObjects'])) and
            ('attackStateObjects' not in cfg or isinstance(cfg['attackStateObjects'],list) and 0<len(cfg['attackStateObjects'])<=128 and
             all(type(i) is int and 0<=i<=2147483647 for i in cfg['attackStateObjects']) and len(set(cfg['attackStateObjects']))==len(cfg['attackStateObjects'])))

def executable_cns_member(source_info,member):
    members=source_info.get('stateCompilerMembers')
    return (bool(source_info.get('definitionMember')) and not source_info.get('coordinateScopeError') and
            isinstance(members,list) and member in members and
            all(isinstance(path,str) and not path.lower().endswith('.zss') for path in members))


def require_executable_cns_corpus(link):
    info=link.original.get('sourceInfo',{})
    for state in link.original['states']:
        expect(executable_cns_member(info,state['file']),state,'statedef',
               'F55 source needs every parsed executable CNS StateDef in its actual DEF state members')


def cns_negative_persistence(row, owner, source_info):
    # Ikemen CNS stateCompileCNS ignores persistent when stateNo < 0.
    # This converter owns only the -2 Helper phase; ZSS has another compiler.
    # Require positively DEF-referenced archive input and unambiguous DEF
    # scope, not caller-created bare source maps or an absent-file fallback.
    if (owner['number']==-2 and row['file']==owner['file'] and
        executable_cns_member(source_info,row['file']) and dict(row['entries']).get('persistent')=='0'):
        return {'parser':'CNS','ownerState':-2,'authored':0,'effective':1}
    return None


def creator_values(row, owner, source_info, *, rebuilt_retained_neutral=False):
    entries=row['entries']; env=dict(entries)
    allowed={'type','helpertype','name','id','stateno','keyctrl','pos','postype','pausemovetime','supermovetime','persistent','ignorehitpause'}
    # Native Helper preserve omitted or literal 0 is the same round-reset
    # policy. Only the independently proved E16 retained-neutral creator
    # may normalize the explicit default; preservation across rounds is
    # a distinct, unsupported lifetime.
    if rebuilt_retained_neutral:
        allowed.add('preserve')
        expect(env.get('preserve','0')=='0',row,'preserve',
               'retained neutral Helper accepts only explicit literal preserve=0')
    leaves=[k for k,v in entries if not re.fullmatch(r'trigger(?:all|[1-9]\d*)',k)]
    expect(len(leaves)==len(set(leaves)) and set(leaves)<=allowed,row,'helper','duplicate or unmapped global Helper fields: '+str(sorted(set(leaves)-allowed)))
    expect(env.get('persistent','1')=='1' or cns_negative_persistence(row,owner,source_info) is not None,
           row,'persistent','continuous creator requires persistent=1 or executable CNS -2 persistent=0 proved by its DEF state reference')
    expect(env.get('ignorehitpause','0') in ('0','1'),row,'ignorehitpause','global ignoreHitPause must be a source boolean')
    if 'name' in env:expect(re.fullmatch(r'"[^"\n]{0,128}"',env['name']),row,'name','unmapped dynamic object label')
    return env

def guard_ast(e,link,row,node,*,live_policy=None,identity_writer=False,native_palette=False):
    from . import source_global_bank as bank
    if identity_writer:
        from .source_root_identity import predicate
        identity=predicate(e,link,row,node)
        if identity is not None:return identity
    if native_palette:
        from .root_palette_source import topology_predicate
        topology=topology_predicate(e)
        if topology is not None:
            key='source-root-topology:ordinary-two-root-match'
            if key not in link.nodes:link.node(key,'ordinary-match-topology-provider',row)
            link.edge('reads-root-match-topology',node,key,row,'trigger','pre-CMD/authoritative-ordinary-match')
            return topology
    if live_policy is not None:
        from .source_objects import command_ref
        from .source_cmd_hold import resolve_live
        name=command_ref(e)
        if name is not None:
            expect(dict(row['entries']).get('ignorehitpause','0')=='0',row,'ignorehitpause',
                   'live root CMD provider is not proved in hitpause')
            kind,button,window,ref,default,clock=resolve_live(link,row,name,live_policy)
            key='cmd:'+ref['file']+':'+str(ref['controllerLine'])
            link.nodes[key]={'id':key,'kind':'root-held-command','site':ref,'name':name,'button':button,
                             'bufferDefaultSite':default}
            if kind in ('rootedge','rootclockedge'):
                link.nodes[key].update(kind='root-buffered-edge-command',bufferFrames=window)
                link.edge('reads-buffered-root-CMD',node,key,row,phase='pre-CMD/same-seat-source-edge-clock')
                if clock:
                    link.nodes[key].update(clockFlags=clock[0],inputPauseOnHitPause=clock[1],constantMember=link.original['sourceInfo']['sourceCommandConstantMember'])
                return Expr(kind,button,tuple(constant(v) for v in (window,*(clock or ()))))
            link.edge('reads-live-root-CMD',node,key,row,phase='pre-CMD/same-seat-live-input')
            return Expr(kind,button)
    # Source [lo,hi] is inclusive. Lower only the fully audited root writer
    # after physical ownership and both endpoints have been independently proved.
    if (link.opening_config is not None and link.opening_config.retained_bar_rows and
        (row['file'],row['line'])==tuple(link.opening_config.retained_bar_rows[-1][k] for k in ('file','line')) and e.kind=="interval" and e.value=="=[]"):
        subject,lo,hi=e.args
        return Expr("binary","&&",(Expr("binary",">=",(subject,lo)),Expr("binary","<=",(subject,hi))))
    if e.kind=='call' and e.value=='numexplod' and link.opening_config and link.opening_config.retained_bar_rows:
        from .global_effect_count import source_id
        proved=link.opening_config.retained_bar_rows[-1]
        eid=source_id(cond(proved))
        if eid is not None and (row['file'],row['line'])==(proved['file'],proved['line']) and e.args==(constant(eid),):
            return Expr('numexplod','',e.args)
    obj=helper_ref(e)
    if obj:
        sid,ref=obj
        expect(sid in link.creations,row,'trigger','unknown owned object in global predicate')
        target=link.creations[sid][0]
        if ref==Expr('symbol','stateno') and sid in link.definitions:
            link.edge('reads-object-state',node,'object:'+str(target),row,'trigger','pre-CMD/previous-object-commit')
            return link.helper_state_read(sid)
        slot=bank.slot_ref(ref);bounds=link.slots.get((sid,slot))
        expect(bounds is not None,row,'trigger','unproved or ambiguous global object variable read')
        link.edge('reads-object-variable',node,f'slot:{sid}:{slot}',row,'trigger','pre-CMD/previous-object-commit')
        return Expr('objectvar',ref.value,(constant(sid),ref.args[0],*(constant(n) for n in bounds)))
    if bank.slot_ref(e):
        return bank.read(e,link,row,'trigger',node,'global-or-CMD/evaluation')
    if e.kind=='number':
        literal(e.value,row,'trigger')
        return e
    if e.kind=='symbol' and e.value=='gametime' and link.palette_pending:
        return Expr('symbol','sourcegametime')
    if e.kind=='symbol' and (e.value in ('alive','ishelper','gametime') or
       e.value=='roundstate' and (link.palette_bootstrap is not None or link.repeat_owned_local_retained_outro)):return e
    if e==Expr('symbol','roundsexisted') and (link.palette_bootstrap or {}).get('firstTeamSidePreIntro'):
        source=link.creations[link.palette_bootstrap['sourceId']][2]
        if (row['file'],row['line'])==(source['file'],source['line']):return e
    if e.kind=='call' and e.value=='numhelper':
        expect(len(e.args)==1 and e.args[0].kind=='number',row,'trigger','dynamic NumHelper target is not linked')
        sid=literal(e.args[0].value,row,'trigger')
        expect(sid in link.creations,row,'trigger','unresolved global NumHelper identity '+str(sid))
        link.edge('counts-owned-objects',node,'object:'+str(link.creations[sid][0]),row,'trigger1','global-eligibility')
        return Expr('numhelper','',e.args)
    if ((e.kind=='unary' and e.value=='!' and len(e.args)==1) or
        (e.kind in ('binary','group') and e.value in ('&&','||') and len(e.args)>=2) or
        (e.kind=='binary' and e.value in ('=','!=','>','>=','<','<=') and len(e.args)==2)):
        return Expr(e.kind,e.value,tuple(guard_ast(x,link,row,node,live_policy=live_policy,identity_writer=identity_writer,native_palette=native_palette) for x in e.args))
    raise ObjectGap(row,'trigger',f'unsupported global runtime expression {e.kind}/{e.value}')

def global_rule(link,owner,ctrl,target,sid,rule,node):
    expect(not owner['entries'],owner,'statedef','unsupported global header has unmodelled effects')
    pred=guard_ast(cond(ctrl),link,ctrl,node)
    rule.update(phase='GlobalTick',condition=pred.document(),ignoreHitPause=dict(ctrl['entries']).get('ignorehitpause')=='1')

def creator_clock(row):
    """Helper assigns signed int32 budgets at creation. No blanket 'huge == infinite' mapping."""
    vals=dict(row['entries'])
    if not {'pausemovetime','supermovetime'}.intersection(vals):
        return None  # preserve existing sidecars and their legacy clock behaviour
    out={}
    for field,wire in [('pausemovetime','pauseMoveTime'),('supermovetime','superMoveTime')]:
        raw=vals.get(field,'0')
        expect(re.fullmatch(r'[+-]?[0-9]{1,10}',raw) is not None,row,field,
               'object pause clock requires a source literal signed int32, not an unproved expression')
        value=int(raw)
        expect(-(2**31)<=value<2**31,row,field,'object pause clock literal is outside signed int32')
        out[wire]=value
    return out
