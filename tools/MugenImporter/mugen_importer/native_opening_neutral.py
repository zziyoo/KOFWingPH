"""Use one actual finite, stationary source-neutral program before FIGHT."""
import re
from .expressions import Expr
from .source_objects import expect,ObjectGap,cond
from .root_neutral import lower,air_data
from .whole_registry import SourceGap

def prove(link,domain,states,actions,policy,object_states):
    n=domain['nativeOpeningState'];anchor=link.original['states'][0];rows=states.get(n,())
    expect(link.round_entry is not None and link.round_entry.get('openingHost') is True and
           link.round_entry['target']==n and len(rows)==1 and n not in object_states,
           anchor,'nativeOpeningState','distinct opening program needs its exact native source entry and sole root ownership')
    row=rows[0];body=row;exit_row=None;exit_tick=None;exit_anim_end=False
    if domain.get('nativeOpeningExit') is True:
        expect(bool(row['controllers']),row,'nativeOpeningExit','missing actual terminating opening controller')
        exit_row=row['controllers'][-1];fields=dict(exit_row['entries']);test=cond(exit_row)
        equality=test.kind=='binary' and test.value=='=' and len(test.args)==2 and test.args[1].kind=='number'
        timed=equality and test.args[0]==Expr('symbol','time') and re.fullmatch(r'0|[1-9][0-9]{0,3}',test.args[1].value) is not None and int(test.args[1].value)<=3600
        exit_anim_end=equality and test.args[0]==Expr('symbol','animtime') and test.args[1]==Expr('number','0')
        expect(exit_row['type']=='changestate' and len(fields)==len(exit_row['entries'])==4 and
               set(fields)=={'type','trigger1','value','ctrl'} and fields['value']=='0' and fields['ctrl']=='0' and
               (timed or exit_anim_end),exit_row,'nativeOpeningExit',
               'requires a final actual Time=literal or AnimTime=0 ChangeState 0 with ctrl=0 and no extra controller fields')
        if timed:exit_tick=int(test.args[1].value)
        # All prior authored rows continue to execute through the existing
        # neutral controller lowerer. Only the exact final transfer is a host
        # transition; no later row or reordered controller is silently ignored.
        body={**row,'controllers':row['controllers'][:-1]}
    try:
        program,needed,excluded,standing,birth,clock=lower(body,actions,policy,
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
    if exit_row is not None:
        if exit_anim_end:link.round_entry['openingExitOnAnimEnd']=True
        else:link.round_entry['openingExitTick']=exit_tick
        link.edge('authored-opening-transfer',f'state:{n}','state:0',exit_row,'value','pre-FIGHT/source-order')

    link.edge('opens-native-opening','state:5900',f'state:{n}',row,phase='authored-native-ctrl-zero-entry')
    host=link.node('native-fight-boundary','authoritative-native-control-boundary',row,
        reference='Ikemen GO 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0 system.go:3312-3359')
    link.edge('requires-authoritative-opening',f'state:{n}',host,row,phase='FIGHT')
    link.edge('enters-authored-standing',host,'state:0',states[0][0],phase='control-restoration-before-actionRun')

    for a in animations:
        link.edge('uses-authored-air',f'state:{n}',link.animation(a),row,phase='native-opening-air')
