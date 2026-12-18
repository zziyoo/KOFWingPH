"""Opt-in source global controllers for the unified linker. No character profiles."""
import re
from .expressions import Expr
from .source_objects import ObjectGap, cond, expect, literal

def valid_domain(cfg):
    if not isinstance(cfg,dict) or type(cfg.get('schemaVersion')) is not int:return False
    if cfg['schemaVersion']==1:
        return set(cfg)=={'schemaVersion','nativeRoundStartState'} and type(cfg['nativeRoundStartState']) is int
    return (cfg['schemaVersion']==2 and set(cfg)<={'schemaVersion','nativeRoundStartState'} and
            ('nativeRoundStartState' not in cfg or type(cfg['nativeRoundStartState']) is int and cfg['nativeRoundStartState']>=0))

def creator_values(row):
    entries=row['entries']; env=dict(entries)
    allowed={'type','helpertype','name','id','stateno','keyctrl','pos','postype','pausemovetime','supermovetime','persistent','ignorehitpause'}
    leaves=[k for k,v in entries if not re.fullmatch(r'trigger(?:all|[1-9]\d*)',k)]
    expect(len(leaves)==len(set(leaves)) and set(leaves)<=allowed,row,'helper','duplicate or unmapped global Helper fields: '+str(sorted(set(leaves)-allowed)))
    expect(env.get('persistent','1')=='1',row,'persistent','continuous creator requires persistent=1 (every eligible tick)')
    expect(env.get('ignorehitpause','0') in ('0','1'),row,'ignorehitpause','global ignoreHitPause must be a source boolean')
    if 'name' in env:expect(re.fullmatch(r'"[^"\n]{0,128}"',env['name']),row,'name','unmapped dynamic object label')
    return env

def guard_ast(e,link,row,node):
    if e.kind=='number':
        literal(e.value,row,'trigger')
        return e
    if e.kind=='symbol' and e.value in ('alive','ishelper','gametime'):return e
    if e.kind=='call' and e.value=='numhelper':
        expect(len(e.args)==1 and e.args[0].kind=='number',row,'trigger','dynamic NumHelper target is not linked')
        sid=literal(e.args[0].value,row,'trigger')
        expect(sid in link.creations,row,'trigger','unresolved global NumHelper identity '+str(sid))
        link.edge('counts-owned-objects',node,'object:'+str(link.creations[sid][0]),row,'trigger1','global-eligibility')
        return Expr('numhelper','',e.args)
    if ((e.kind=='unary' and e.value=='!' and len(e.args)==1) or
        (e.kind in ('binary','group') and e.value in ('&&','||') and len(e.args)>=2) or
        (e.kind=='binary' and e.value in ('=','!=','>','>=','<','<=') and len(e.args)==2)):
        return Expr(e.kind,e.value,tuple(guard_ast(x,link,row,node) for x in e.args))
    raise ObjectGap(row,'trigger',f'unsupported global runtime expression {e.kind}/{e.value}')

def global_rule(link,owner,ctrl,target,sid,rule,node):
    expect(not owner['entries'],owner,'statedef','unsupported global header has unmodelled effects')
    pred=guard_ast(cond(ctrl),link,ctrl,node)
    rule.update(phase='GlobalTick',condition=pred.document(),ignoreHitPause=dict(ctrl['entries']).get('ignorehitpause')=='1')

def body_creator_clock(row):
    # Sidecar v2 initially proves default execution during game pauses only.
    # Large/unlimited pause budgets must be taken into account by the body
    # translator even after the creator predicate has been independently proved.
    vals=dict(row['entries'])
    for field in ('pausemovetime','supermovetime'):
        expect(vals.get(field,'0')=='0',row,field,'source object pause budget requires independent body clock: '+field)
