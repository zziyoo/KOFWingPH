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

def round_host_audit(ir):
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
    return out
