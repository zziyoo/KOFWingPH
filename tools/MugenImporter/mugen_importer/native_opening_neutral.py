"""Use one actual finite, stationary source-neutral program before FIGHT."""
from .source_objects import expect,ObjectGap
from .root_neutral import lower,air_data
from .whole_registry import SourceGap

def prove(link,domain,states,actions,policy,object_states):
    n=domain['nativeOpeningState'];anchor=link.original['states'][0];rows=states.get(n,())
    expect(link.round_entry is not None and link.round_entry.get('openingHost') is True and
           link.round_entry['target']==n and len(rows)==1 and n not in object_states,
           anchor,'nativeOpeningState','distinct opening program needs its exact native source entry and sole root ownership')
    row=rows[0]
    try:
        program,needed,excluded,standing,birth,clock=lower(row,actions,policy,
            link.original.get('sourceInfo',{}),link.original['otherSections'],link)
        # No special presentation side effect can be certified by this
        # particular stationary intro-body projection. Root-false destruction
        # remains a real always-false ownership condition.
        expect(clock is not None and not any(r['kind']!='root-false-ishelper' for r in excluded),
               row,'nativeOpeningState','distinct opening requires the finite exact source AIR clock and no extra presentation history')
        needed.add(link.round_entry['firstAnimation'])
        needed.update(a['animation'] for a in link.round_entry.get('animationSteps',()))
        animations=air_data(row,actions,needed,finite_clock=True)
    except SourceGap as error:
        at=next((c for c in row['controllers'] if (c['file'],c['line'])==(error.gap['file'],error.gap['line'])),row)
        raise ObjectGap(at,error.gap['field'],error.gap['reason']) from error
    link.round_entry['openingNeutral']={**program,'animations':list(animations.values())}
    link.edge('opens-native-opening','state:5900',f'state:{n}',row,phase='authored-native-ctrl-zero-entry')
    host=link.node('native-fight-boundary','authoritative-native-control-boundary',row,
        reference='Ikemen GO 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0 system.go:3312-3359')
    link.edge('requires-authoritative-opening',f'state:{n}',host,row,phase='FIGHT')
    link.edge('enters-authored-standing',host,'state:0',states[0][0],phase='control-restoration-before-actionRun')

    for a in animations:
        link.edge('uses-authored-air',f'state:{n}',link.animation(a),row,phase='native-opening-air')
