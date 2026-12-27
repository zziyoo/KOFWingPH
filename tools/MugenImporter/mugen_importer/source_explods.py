"""Compiled creator-owned Explod operations; no renderer-derived counts or lifetimes."""
from .combat_profile import constant, split_values
from .expressions import Expr

FIELDS=frozenset(('anim','id','pos','postype','facing','bindtime','removetime',
                  'pausemovetime','supermovetime','ownpal'))


def accepted_fields(kind,fields):
    if kind!="explod":return {"id"}
    return FIELDS|{"ontop","scale"} if fields.get("postype","p1").lower()=="left" else FIELDS


def query(expr):
    if expr.kind=='call' and expr.value=='numexplod':
        # The reference oneArg default applies to the bare trigger, not empty parentheses.
        error = 'NumExplod requires a bare trigger, -1, or one nonnegative literal ID'
        if len(expr.args) != 1:
            raise ValueError(error)
        arg = expr.args[0]
        # Source negative literals are a unary operator and a number in the IR.
        # Admit the wildcard without folding variable reads or computed expressions.
        if arg.kind == 'unary' and arg.value == '-' and len(arg.args) == 1:
            magnitude = arg.args[0]
            if magnitude.kind == 'number' and not magnitude.args and magnitude.value.isdecimal() and int(magnitude.value) == 1:
                arg = constant(-1)
        if arg.kind != 'number' or arg.args or not (arg.value == '-1' or arg.value.isdecimal()):
            raise ValueError(error)
        return Expr('numexplod', '', (arg,))
    if expr.kind=='symbol' and expr.value=='numexplod':return Expr('numexplod','',(constant(-1),))
    return Expr(expr.kind,expr.value,tuple(query(a) for a in expr.args))


def lower(row, actions, link, *, helper=False,native_entry=False):
    from .source_objects import clean, expect, literal
    from .helper_presentation import HelperPresentation
    from .state200 import collision_boxes
    kind=row['type']
    screen=kind=='explod' and dict(row['entries']).get('postype','p1').lower()=='left'
    fields=clean(row,accepted_fields(kind,dict(row['entries'])),independent_pause=True)
    if kind=='removeexplod':
        value=literal(fields.get('id','-1'),row,'id')
        expect(value>=-1,row,'id','RemoveExplod ID outside the proven selector domain')
        return {'id':constant(value).document()}
    animation=literal(fields.get('anim'),row,'anim','Explod needs a literal owned AIR action')
    matches=actions.get(animation,())
    expect(len(matches)==1,row,'anim','Explod AIR is missing or ambiguous')
    action=matches[0];durations=[f['time'] for f in action['frames']]
    held=bool(durations and durations[-1]==-1)
    # Length encodes addressable sample ticks, not a timeout for a held AIR tail.
    sample=[*durations[:-1],1] if held else durations
    expect(sample and all(0<t<=3600 for t in sample) and sum(sample)<=3600,
           row,'anim','Explod requires a bounded positive AIR prefix and a positive last element or final -1')
    expect(not (screen or held) or action['loop_start'] is None,row,'anim',
           'Explicit LoopStart with a screen or held final AIR element is not certified')
    expect(not any(collision_boxes(action,1)) and not any(collision_boxes(action,2)),row,'anim',
           'Explod must not silently discard authored collision boxes')
    expect(screen or fields.get('postype','p1').lower() in ('p1','p2'),row,'postype',
           'Explod screen/camera anchoring requires a separate proved coordinate space')
    presentation=HelperPresentation(link.original,link.sources)
    if native_entry:
        expect(screen and not helper,row,'ownpal','Independent opening palette proof requires the actual native screen effect owner')
        local_sites=presentation.native_opening_explod_palette(row,fields.get('ownpal','0'))
        if local_sites:
            proof=link.node(f"opening-explod-palette:{row['file']}:{row['line']}",'independent-opening-explod-palette',row,
                localPalFxNotInherited=True,independentColorBirth=True,localActorPalFxSites=local_sites,
                parentRemapStillRequired=True,globalColorStillRequired=True)
            link.edge('reads-static-palette',f"state:{row['state']}",proof,row,'ownpal','native-entry/creation')
    else:presentation.palette(row,fields.get('ownpal','0'))
    parts=split_values(fields.get('pos','0,0'))
    expect(len(parts)==2,row,'pos','Explod requires two literal source axes')
    values={k:literal(fields.get(k,str(default)),row,k) for k,default in
            [('facing',1),('bindtime',1),('removetime',-2),('pausemovetime',0),('supermovetime',0)]}
    values['id']=literal(fields.get('id'),row,'id','Explod requires an explicit nonnegative owned source ID')
    values.update(anim=animation,length=sum(sample),loopstart=sum(sample[:action['loop_start'] or 0]),
                  x=literal(parts[0],row,'pos'),y=literal(parts[1],row,'pos'),
                  target=3 if screen else 0 if fields.get('postype','p1').lower()=='p1' else 2,
                  ignorehitpause=int(fields.get('ignorehitpause','1')))
    expect(values['id']>=0 and values['facing'] in (-1,1) and values['bindtime']>=-1 and
           values['removetime']>=-2 and values['pausemovetime']>=-2 and values['supermovetime']>=-2 and
           all(abs(values[k])<=1000000 for k in ('x','y')),row,'explod','Explod operand outside its proved runtime domain')
    if screen:
        expect(not helper or fields.get('ignorehitpause','0')=='0',row,'ignorehitpause',
               'Unproved helper foreground emission during own controller hit pause')
        from .screen_explods import lower as screen_values
        values.update(screen_values(row,fields,action,link))
    if held:values['terminalhold']=1
    clip={'action':animation,'clock':'move','loop':not held,'layer':0}
    name=f'sourceExplod_{animation}'
    expect(name not in link.clips or link.clips[name]==clip,row,'anim','conflicting Explod presentation resource')
    link.clips[name]=clip
    link.edge('creates-effect',f'state:{row.get("state", "controller")}',link.animation(animation),row,'anim','ordered-controller/late-effect-update')
    return {k:constant(v).document() for k,v in values.items()}
