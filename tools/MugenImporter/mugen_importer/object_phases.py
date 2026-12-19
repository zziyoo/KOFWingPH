"""Explicit author policy for reusing one closed object program across match phases."""
from .source_objects import expect,literal

TITLE='newkof.objectphases.v1'

def declarations(link):
    result={}
    for row in link.original['otherSections']:
        if not row['title'].startswith('newkof.objectphases'):continue
        expect(row['title']==TITLE,row,'runtimePhases','unknown object phase policy version')
        pairs=row['entries'];fields=dict(pairs)
        expect(len(pairs)==len(fields) and set(fields)=={'id','phases'},row,'runtimePhases','object phase policy requires exactly id and phases')
        sid=literal(fields['id'],row,'id');phases=[s.strip() for s in fields['phases'].split(',')]
        expect(sid>0 and sid not in result and len(phases)==len(set(phases)) and 'Battle' in phases and len(phases)>1 and
               set(phases)<=set(('Battle','RoundOutro','WinnerOutro')),row,'runtimePhases','invalid or duplicate execution phase policy')
        result[sid]=phases
    return result


def parent_intervals(link,states):
    """Include every proved direct-root constant write before publishing any reader interval."""
    from .object_states import reachable
    from .source_objects import variable,cond
    from .source_global_bank import explicit_value
    from .expressions import parse_expression
    for sid in link.phases:
        expect(sid in link.creations,link.original['states'][0],'runtimePhases','phase object has no proved creation entry')
        entry,owner,creator,_=link.creations[sid]
        expect(owner['number']==-2,creator,'runtimePhases','phase object must have a direct-root global creator')
        for number in reachable(entry,states):
            for row in states[number]:
                controls=row['controllers']
                for i,c in enumerate(controls):
                    if c['type'] not in ('parentvarset','parentvaradd'):continue
                    slot,raw,_=variable(c,dict(c['entries']))
                    expect(slot in link.root_ranges,c,'variable','phase parent write requires an initialized authored root bank')
                    value=explicit_value(parse_expression(raw),c)
                    if c['type']=='parentvaradd':
                        previous=controls[i-1] if i else {}
                        expect(previous.get('type')=='parentvarset',c,'variable','phase ParentVarAdd needs an immediately dominating setter')
                        old_slot,old_raw,_=variable(previous,dict(previous['entries']))
                        expect(old_slot==slot and cond(previous)==cond(c) and
                               all(dict(x['entries']).get('persistent','1')=='1' for x in (previous,c)),c,'variable',
                               'phase parent add has an unproved accumulation path')
                        value+=explicit_value(parse_expression(old_raw),previous)
                    expect(-2**31<=value<2**31,c,'value','phase parent write overflows int32')
                    lo,hi=link.root_ranges[slot];link.root_ranges[slot]=(min(lo,value),max(hi,value))
