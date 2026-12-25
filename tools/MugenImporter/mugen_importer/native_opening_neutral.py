"""Use actual finite, stationary source-neutral programs before FIGHT."""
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
    row=rows[0];body=row;exit_row=None;exit_tick=None;exit_anim_end=False;target=0;successor=None;branch_rows=[];branch_owners=[];branch_sites=[];branch_tick=None;branch_identity=False
    if domain.get('nativeOpeningExit') is True:
        expect(bool(row['controllers']),row,'nativeOpeningExit','missing actual terminating opening controller')
        exit_row=row['controllers'][-1];fields=dict(exit_row['entries']);test=cond(exit_row)
        equality=test.kind=='binary' and test.value=='=' and len(test.args)==2 and test.args[1].kind=='number'
        timed=equality and test.args[0]==Expr('symbol','time') and re.fullmatch(r'0|[1-9][0-9]{0,3}',test.args[1].value) is not None and int(test.args[1].value)<=3600
        exit_anim_end=equality and test.args[0]==Expr('symbol','animtime') and test.args[1]==Expr('number','0')
        expect(exit_row['type']=='changestate' and len(fields)==len(exit_row['entries'])==4 and
               set(fields)=={'type','trigger1','value','ctrl'} and re.fullmatch(r'0|[1-9][0-9]{0,6}',fields['value']) is not None and fields['ctrl']=='0' and
               (timed or exit_anim_end),exit_row,'nativeOpeningExit',
               'requires a final actual Time=literal or AnimTime=0 literal ChangeState with ctrl=0 and no extra controller fields')
        target=int(fields['value'])
        if domain.get('nativeOpeningSuccessor') is True:
            candidates=states.get(target,())
            expect(target not in (0,n,5900) and len(candidates)==1 and target not in object_states,
                   exit_row,'nativeOpeningSuccessor','requires one distinct authored positive successor owned only by its opening transfer')
            successor=candidates[0]
            for group in states.values():
                for owner in group:
                    for ctl in owner['controllers']:
                        if ctl is exit_row:continue
                        expect(target not in ctl.get('stateDependencies',()),ctl,'nativeOpeningSuccessor','successor has another source owner or incoming transfer')
        else:
            expect(target==0,exit_row,'nativeOpeningExit','nonzero source exit requires its explicit independently linked successor proof')
        if timed:exit_tick=int(test.args[1].value)
        # All prior authored rows continue to execute through the existing
        # neutral controller lowerer. Only the exact final transfer is a host
        # transition; no later row or reordered controller is silently ignored.
        body={**row,'controllers':row['controllers'][:-1]}
    if domain.get('nativeOpeningBranches') is True:
        from .native_opening_branches import prove_suffix
        body,branch_tick,branch_rows,branch_owners,branch_sites,branch_identity=prove_suffix(link,row,states,object_states,
            allow_identity=domain.get('nativeOpeningBranchIdentity') is True)
    try:
        def lower_body(source):
            program,needed,excluded,standing,birth,clock=lower(source,actions,policy,
                link.original.get('sourceInfo',{}),link.original['otherSections'],link,
                opening_own_random=source is body and domain.get('nativeOpeningOwnRandom') is True)
            # No extra presentation side effects. Root-only IsHelper remains
            # an actual false native condition, not an erased active control.
            expect(clock is not None and not any(r['kind']!='root-false-ishelper' for r in excluded),
                   source,'nativeOpeningState','distinct opening requires the finite exact source AIR clock and no extra presentation history')
            return program,needed
        program,needed=lower_body(body)
        if domain.get('nativeOpeningOwnRandom') is True:
            expect(program.get('openingOwnRandom') is True,row,'nativeOpeningOwnRandom','explicit source-owned initial random domain has no proved VarRandom')
        next_program=None;branch_programs=[];branch_returns=[]
        if successor is not None:
            next_program,next_air=lower_body(successor)
            needed.update(next_air)
        for branch in branch_owners:
            branch_body=branch
            if domain.get('nativeOpeningBranchReturns') is True:
                from .native_opening_branches import prove_return
                branch_body,return_rule,return_site=prove_return(branch)
                branch_returns.append((return_rule,return_site))
            next_body,next_air=lower_body(branch_body);branch_programs.append(next_body);needed.update(next_air)
        needed.add(link.round_entry['firstAnimation'])
        needed.update(a['animation'] for a in link.round_entry.get('animationSteps',()))
        animations=air_data(row,actions,needed,finite_clock=True)
    except SourceGap as error:
        owners=[row]+([successor] if successor is not None else [])+branch_owners
        at=next((c for owner in owners for c in [owner,*owner['controllers']]
                 if (c['file'],c['line'])==(error.gap['file'],error.gap['line'])),row)
        raise ObjectGap(at,error.gap['field'],error.gap['reason']) from error
    # Commit the proof only after both independent state bodies and their
    # combined actual AIR have closed. The successor may inherit any earlier
    # reachable AIR, not a guessed native standing animation.
    link.round_entry['openingNeutral']={**program,'animations':list(animations.values())}
    if next_program is not None:
        link.round_entry['openingSuccessor']={**next_program,'animations':list(animations.values())}
    if branch_programs:
        link.round_entry['openingBranches']={'tick':branch_tick,'rows':branch_rows,
            'states':[{**p,'animations':list(animations.values())} for p in branch_programs]}
        if branch_identity:link.round_entry['openingBranches']['identity']=True
        if branch_returns:
            link.round_entry['openingBranches']['returns']=[rule for rule,_ in branch_returns]
            for rule,site in branch_returns:
                link.edge('authored-opening-transfer',f"state:{rule['state']}",'state:0',site,'value','pre-FIGHT/branch-return')
        for i,(site,branch) in enumerate(zip(branch_sites,branch_rows)):
            link.edge('authored-opening-transfer',f'state:{n}',f"state:{branch['target']}",site,'value',f'pre-FIGHT/source-order/{i}')
    if exit_row is not None:
        if exit_anim_end:link.round_entry['openingExitOnAnimEnd']=True
        else:link.round_entry['openingExitTick']=exit_tick
        link.edge('authored-opening-transfer',f'state:{n}',f'state:{target}',exit_row,'value','pre-FIGHT/source-order')

    link.edge('opens-native-opening','state:5900',f'state:{n}',row,phase='authored-native-ctrl-zero-entry')
    host=link.node('native-fight-boundary','authoritative-native-control-boundary',row,
        reference='Ikemen GO 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0 system.go:3312-3359')
    link.edge('requires-authoritative-opening',f'state:{n}',host,row,phase='FIGHT')
    link.edge('enters-authored-standing',host,'state:0',states[0][0],phase='control-restoration-before-actionRun')

    for owner in [row]+([successor] if successor is not None else [])+branch_owners:
        owner_id=f"state:{owner['number']}"
        if owner is not row:
            link.edge('requires-authoritative-opening',owner_id,host,owner,phase='FIGHT')
        for a in animations:
            link.edge('uses-authored-air',owner_id,link.animation(a),owner,phase='native-opening-air')
