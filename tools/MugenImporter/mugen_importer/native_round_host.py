"""Report the source-defined native round entry without certifying its body."""
import re
from .source_coordinates import base_mugen1

def persistence(rows,field):
    """A deliberately bounded literal reader. Empty explicit source field loads zero; absent defaults to MaxInt32."""
    values=[v for row in rows for k,v in row['entries'] if k==field]
    if len(values)>1:raise ValueError('duplicate source '+field)
    if not values:return 2147483647,'source-default'
    value=values[0]
    if value=='':return 0,'authored-empty'
    if not re.fullmatch(r'[0-9]{1,10}',value) or int(value)>2147483647:raise ValueError('unproved nonnegative int32 '+field)
    return int(value),'authored'

def round_host_audit(ir,air_text=None):
    states=[s for s in ir['states'] if s['number']==5900]
    if not states:return None
    info=ir.get('sourceInfo',{});member=info.get('characterCnsMember')
    out={'sourceState':5900,'sourceHeads':len(states),'dataMember':member,'persistence':{},'heads':[],
         'selection':'native-self-state-on-own-root-after-all-root-resets','bodyExecuted':False,'releaseEligible':False}
    try:
        base_mugen1(info)
        if not member:raise ValueError('missing DEF-selected constants file')
        rows=[s for s in ir['otherSections'] if s['file']==member and (s['title']=='data' or s['title'].endswith('.data'))]
        if len(rows)>1 or rows and rows[0]['title']!='data':raise ValueError('duplicate or localized selected CNS Data')
        for field in ('intpersistindex','floatpersistindex'):
            value,origin=persistence(rows,field)
            out['persistence'][field]={'thresholdExclusive':value,'origin':origin,'dataLine':rows[0]['line'] if rows else None}
    except ValueError as e:out['policyBlocker']=str(e)
    for s in states:
        # diagnostic only; no reconstruction of private trigger operands, scripts, or external names.
        out['heads'].append({'file':s['file'],'line':s['line'],'controllers':[
            {'order':i,'line':c['line'],'type':c['type'],'staticTargets':c.get('stateDependencies',[])}
            for i,c in enumerate(s['controllers'])]})
    # Local, source-backed ownership footprint, not execution of this state. The host
    # threshold decides carry across rounds; later RangeSet(first team round) is a
    # separate event and does not mean these slots unconditionally retain their values.
    if len(states)==1 and not out.get('policyBlocker'):
        from .native_range_set import inspect_local_ranges
        ranges=inspect_local_ranges({'states':states})
        footprints=[]
        for op in (ranges or {}).get('products',[]):
            if not op['cardinality'] or op['first']<0 or op['last']>=60:continue
            bank=op['bank']
            threshold=out['persistence']['intpersistindex' if bank=='int' else 'floatpersistindex']['thresholdExclusive']
            reset=max(0,min(op['last']+1,threshold)-op['first'])
            footprints.append({'line':op['line'],'controller':op['controller'],'bank':bank,'first':op['first'],'last':op['last'],
                'operand':op['operand'],'guard':op['guard'],'resettable':reset,'retainedIfSameActor':op['cardinality']-reset,
                'admittedRootWindow':[0,59],'sourceStateExecuted':False,'linkedFromThisEvidence':False})
        if footprints:out['ownedRangeStorageEvidence']=footprints
    if len(states)==1:
        from .native_entry_life import parse as parse_life
        life=[]
        for order,c in enumerate(states[0]['controllers']):
            value=parse_life(c)
            if value is not None:life.append(dict(controller=order,line=c['line'],value=value,
                guard='RoundsExisted=0 AND Time=0',sourceStateExecuted=False,linkedFromThisEvidence=False))
        if life:out['ownedLifeEvidence']=life
        from .native_entry_animation import parse,layouts,literal_air
        rows=[];raw=None
        for order,c in enumerate(states[0]['controllers']):
            step=parse(c)
            if step is None:continue
            n=step['animation'];found=[a for a in ir.get('actions',()) if a['action']==n]
            # This row is only a local instruction, not a license to skip other controllers.
            r=dict(line=c['line'],controller=order,whenOwnedIntSlot=step['slot'],equals=step['equals'],
                   whenCurrentAnimationDiffers=n,changeTo=n,parsedAIRDeclarations=len(found),
                   sourceStateExecuted=False,linkedFromThisEvidence=False)
            for name in ('lifeEquals','aliveEquals'):
                if name in step:r[name]=step[name]
            if len(found)==1:
                if air_text is not None:
                    if raw is None:raw=layouts(air_text)
                    r['literalAIRBodySupported']=literal_air(raw,n,found[0])
                times=[f['time'] for f in found[0]['frames']]
                r.update(parsedElements=len(times))
                if times and all(t>0 for t in times):r['parsedPositiveDuration']=sum(times)
            rows.append(r)
        if rows:out['ownedAnimationEvidence']=rows
    return out
