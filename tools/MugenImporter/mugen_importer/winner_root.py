"""Verified root AIR and literal AnimElem from an isolated winner branch."""
from collections import Counter
from .source_objects import expect,literal,cond
from .state200 import collision_boxes
from .sff import read_sff
from .winner_selector import branch

ROOT='newkof.winnerrootbranch.v1'


def sections(ir):
    return [r for r in ir['otherSections'] if r['title'].startswith('newkof.winnerrootbranch')]


def prove(link,decl,selector,state_rows,actions,domain,duration,anchor,round_end):
    from .winner_outro import fields
    source=sections(link.original)
    if not source:return []
    expect(decl is not None and selector is not None and round_end,source[0],'winnerRoot',
           'winner root animation requires an explicit selector and RoundEnd policy')
    owners=set()
    names=set()
    animations=set()
    result=[]
    sprite_source=getattr(link.sources,'sprite_source',None)
    expect(sprite_source is not None,source[0],'sprite','winner root requires the source SFF')
    try:
        sprite_counts=Counter((s.group,s.image) for s in read_sff(sprite_source[1]))
    except ValueError:
        expect(False,source[0],'sprite','winner root requires a decodable source SFF')
    for row in source:
        expect(row['title']==ROOT and row['file']==decl['file'] and row['line']>decl['line'],row,'winnerRoot',
               'winner root declaration must use the supported version in the winning member')
        attrs=fields(row,('branch','state'))
        key=branch(attrs['branch'],row,'branch')
        n=literal(attrs['state'],row,'state')
        expect(key not in names and n not in owners,row,'state','winner root branch or state aliased')
        rows=state_rows.get(n,())
        expect(n>=0 and len(rows)==1 and n!=anchor and n!=domain.get('nativeRoundStartState') and
               str(n) not in domain['nativeTerminals'],row,'state','winner root needs a distinct, unambiguous source state')
        owner=rows[0]
        body=fields(owner,('type','movetype','physics','anim'))
        expect((body['type'],body['movetype'],body['physics'])==('S','I','N'),owner,'statedef',
               'winner root must be inert S/I/N except for its actual source animation')
        animation=literal(body['anim'],owner,'anim')
        clips=actions.get(animation,())
        expect(animation>=0 and len(clips)==1 and animation not in animations,owner,'anim',
               'winner root requires a unique source AIR action per branch')
        clip=clips[0];frames=clip['frames']
        expect(clip['loop_start'] is None and bool(frames) and all(
            f['group']>=0 and f['image']>=0 for f in frames) and
            not any(collision_boxes(clip,1)) and not any(collision_boxes(clip,2)),owner,'anim',
            'winner root needs visible, neutral source AIR with no authored LoopStart')
        times=[f['time'] for f in frames]
        held=times[-1]==-1
        expect((len(times)>1 and all(t>0 for t in times[:-1])) if held else all(t>0 for t in times),
               owner,'anim','winner root AIR needs positive durations with at most one terminal -1 after a positive prefix')
        expect(all(sprite_counts[(f['group'],f['image'])]==1 for f in frames),owner,'sprite',
               'winner root source sprite missing or ambiguous')
        starts=[];total=0
        # An indefinite terminal element contributes its first addressable
        # sample, not an invented expiry. The separately authored Time exit
        # owns cleanup; every preceding element retains its actual duration.
        extent=times[:-1]+[1] if held else times
        for time in extent:
            starts.append(total);total+=time
        expect(selector.wire['decisionTick']+1+total<=duration,owner,'anim',
               'entire finite root pose or first terminal sample must fit after the decision and before phase exit')
        from .winner_integer_writes import collect
        writes=collect(owner,domain,selector,duration)
        expect(any(c['type']=='helper' for c in owner['controllers']),
               owner,'winnerRoot','winner root supports only literal AIR-spawned Helper controllers')
        names.add(key);owners.add(n);animations.add(animation)
        track={'branch':key,'sourceState':n,'animation':animation,'totalFrames':total,'frameStarts':starts}
        if writes:track['timeWinIntegerWrites']=writes
        if held:track['terminalHold']=True
        result.append((owner,row,track))
    expect(names==selector.branches(),decl,'winnerRoot','winner root branches and selector branches must match exactly')
    return result


def birth(controller,track,decision):
    e=cond(controller)
    expect(e.kind=='legacy-animelem' and e.value=='=' and e.args[1].value=='0',controller,'trigger1',
           'winner root birth requires literal AnimElem equality at the frame onset')
    elem=literal(e.args[0].value,controller,'trigger1')
    expect(1<=elem<=len(track['frameStarts']),controller,'trigger1','winner root AnimElem outside the source AIR')
    return elem,decision+1+track['frameStarts'][elem-1]
