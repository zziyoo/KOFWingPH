"""Source opt-in for the *NewKOF* post-KO, settled-winner clock. Not a native MUGEN win adapter."""
from dataclasses import dataclass
import re
from .combat_profile import split_values
from .expressions import ExpressionError, parse_expression
from . import winner_selector,winner_root,winner_wait
from .source_objects import clock, expect, literal, pair

MARKER='newkof.winneroutro.v1'
ROUND_END_LIFETIME='WinnerUntilRoundEnd'


def markers(ir):
    return [s for s in ir['otherSections'] if s['title'].startswith('newkof.winneroutro')]


def fields(row, required, optional=()):
    items=row['entries']
    data=dict(items)
    expect(len(items)==len(data) and set(required)<=set(data)<=set(required)|set(optional),row,'winnerOutro',
           'duplicate, missing or unmodelled winner-source field')
    return data


@dataclass
class Winner:
    state:int
    duration:int
    terminal:int
    composed_return:bool
    rules:dict
    receipt:dict
    round_end:bool
    selector:winner_selector.Selector | None
    roots:list
    wait:winner_wait.Wait | None

    def accepts_owner(self,n):
        return n==self.state or any(n==track['sourceState'] for _,_,track in self.roots)


def prove(link, state_rows, actions, domain, policy):
    markers_=markers(link.original)
    if not markers_:
        if 'winnerReturnTerminal' in domain:
            row=next(iter(link.original['states']),{'file':'<source-domain>','line':0})
            expect(False,row,'winnerReturnTerminal','winner-only native terminal has no actual winner anchor')
        winner_selector.prove(link,None,policy)  # Do not silently ignore orphan selector declarations.
        for orphan in winner_root.sections(link.original):
            expect(False,orphan,'winnerRoot','winner root needs a source-authored winner anchor')
        return None
    decl=markers_[0]
    expect(link.schema_version==2 and len(markers_)==1 and decl['title']==MARKER,decl,'winnerOutro',
           'requires a single source-authored NewKOF.WinnerOutro.v1 declaration in v2 object domain')
    marker=fields(decl,('entry',),('lifetime','waitforhelper'))
    round_end='lifetime' in marker
    expect(not round_end or marker['lifetime']=='RoundEnd',decl,'lifetime',
           'unsupported winner lifetime; omit for source DestroySelf or declare RoundEnd')
    selector=winner_selector.prove(link,decl,policy)
    wait=winner_wait.prove(link,decl,selector,marker['waitforhelper'],state_rows,actions,domain) if 'waitforhelper' in marker else None
    state=literal(marker['entry'],decl,'entry')
    def unique(n,row):
        entries=state_rows.get(n,())
        expect(n>=0 and len(entries)==1,row,'winnerOutro','missing or ambiguous literal winner state')
        return entries[0]
    owner=unique(state,decl)
    expect(state!=domain.get('nativeRoundStartState') and str(state) not in domain['nativeTerminals'],
           decl,'entry','winner entry cannot double as a native start or terminal')
    expect(fields(owner,('type','movetype','physics'))=={'type':'S','movetype':'I','physics':'N'},owner,
           'winnerOutro','winner anchor must be explicitly inert; no root animation, motion or control changes')
    controls=owner['controllers']
    has_roots=bool(winner_root.sections(link.original))
    expect((len(controls)==1 if has_roots else len(controls)>=2) and all(c['type']=='helper' for c in controls[:-1]) and
           controls[-1]['type']=='changestate',owner,'winnerOutro',
           'root-driven winner anchor needs only its exit; a plain anchor needs literal Helper sites then its exit')
    exit_=controls[-1]
    exit_data=fields(exit_,('type','trigger1','value','ctrl'))
    end=literal(exit_data['value'],exit_,'value')
    isolated=domain.get('winnerReturnTerminal')
    if isolated is not None:
        expect(isolated=={str(end):'Standing'} and has_roots,exit_,'winnerReturnTerminal',
               'a winner-only terminal must be the actual declared winner root exit; not a general native standing')
        for st in link.original['states']:
            for ct in st['controllers']:
                if ct['file']==exit_['file'] and ct['line']==exit_['line']:continue
                expect(end not in ct['stateDependencies'],ct,'winnerReturnTerminal',
                       'winner-only native return is also used by another controller')
    expect(end>=0 and (isolated or domain['nativeTerminals']).get(str(end))=='Standing' and end not in state_rows and
           exit_data['ctrl']=='1',exit_,'value','requires an unshadowed native Standing handoff, not a source action')
    duration=clock(exit_,'time')
    expect(1<=duration<=(link.round_exit['maximumTicks'] if link.round_exit else 120),exit_,'trigger1','winner duration exceeds its proved finite phase policy')
    roots=winner_root.prove(link,decl,selector,state_rows,actions,domain,duration,state,round_end)
    stage_states={state,*(track['sourceState'] for _,_,track in roots)}
    coordinate=link.original.get('sourceInfo',{}).get('localcoord','320')
    expect(re.fullmatch(r'320(?:\s*,\s*[1-9]\d*)?',coordinate.strip()) is not None,owner,'pos',
           'winner birth needs proved source/world coordinate scale')
    # A missing native route must not be replaced by a graph edge invented by the compiler.
    # Only the source marker supplies the external event; no ordinary root/object may call its entry.
    all_ctrl=[(s,c) for s in link.original['states'] for c in s['controllers']]
    for _,c in all_ctrl:
        expect(not stage_states.intersection(c['stateDependencies']),c,'value','winner entry/pose also reachable by a source controller')
    out={}
    owned_ids=set()
    target_numbers=set()
    branch_births=[]
    creators=[(c,track) for branch_owner,_,track in roots for c in branch_owner['controllers'] if c['type']=='helper'] if roots else [(c,None) for c in controls[:-1]]
    for c,track in creators:
        required=('type','trigger1','id','stateno','pos','postype')+(('winnerbranch',) if selector and not track else ())
        d=fields(c,required,('persistent','keyctrl','helpertype','pausemovetime','supermovetime','name','ownpal'))
        if round_end:
            expect(not {'name','ownpal'}.intersection(d),c,'winnerOutro',
                   'RoundEnd currently proves only an unlabelled default-palette winner child')
        if track:
            expect(d.get('persistent')=='0',c,'persistent','winner root AIR birth must be explicitly once per source state entry')
        elem,t=winner_root.birth(c,track,selector.wire['decisionTick']) if track else (None,clock(c,'time'))
        expect(0<=t<duration and d.get('persistent','1') in ('0','1'),c,'trigger1','winner birth outside phase or unsupported persistence')
        sid=literal(d['id'],c,'id');dest=literal(d['stateno'],c,'stateno')
        expect(sid>=0 and d.get('keyctrl','0')=='0' and d.get('helpertype','normal').lower()=='normal' and
               d['postype'].lower()=='p1',c,'winnerOutro','only normal noninteractive Parent-basis creations are proved')
        expect(all(re.fullmatch(r'[+\-]?0+',d.get(k,'0')) for k in ('pausemovetime','supermovetime')),
               c,'pausemovetime','winner phase has no combat pause budget')
        x,y=pair(d['pos'],c,'pos')
        expect(max(abs(x),abs(y))<=1_000_000,c,'pos','winner space outside proved range')
        target=unique(dest,c)
        body=fields(target,('type','movetype','physics','anim'),('sprpriority',))
        expect(body['type']=='S' and body['movetype']=='I' and body['physics']=='N',target,'statedef',
               'unsupported winner body: requires inert standalone neutral animation')
        anim=literal(body['anim'],target,'anim')
        clips=actions.get(anim,())
        expect(len(clips)==1 and clips[0]['loop_start'] is None and clips[0]['frames'] and all(
            frame['time']>0 for frame in clips[0]['frames']),target,'anim','winner body requires a finite nonlooping AIR timeline')
        body_ctrl=target['controllers']
        if round_end:
            expect(not body_ctrl,target,'winnerOutro',
                   'RoundEnd requires a standalone state with no controllers; only authoritative round cleanup ends it')
            last=clips[0]['frames'][-1]
            expect(last['group']>=0 and last['image']>=0,target,'anim',
                   'RoundEnd requires a visible authored final AIR pose to hold')
        else:
            expect(len(body_ctrl)==1 and body_ctrl[0]['type']=='destroyself',target,'winnerOutro',
                   'winner body must have only its own literal DestroySelf; no combat, input, nested helper or other writes')
            destroy=body_ctrl[0];fields(destroy,('type','trigger1'))
            expiry=clock(destroy,'time')
            expect(0<=expiry<sum(f['time'] for f in clips[0]['frames']) and t+1+expiry<duration,c,'winnerOutro',
                   'object must reach its own literal DestroySelf before phase exit')
        owned_ids.add(sid);target_numbers.add(dest)
        out[c['file'],c['line']]={'phase':'WinnerOutro','winnerTick':t,'winnerDuration':duration,
                                 'space':{'basis':'Parent','x':x,'y':y},'pauseClock':{'pauseMoveTime':0,'superMoveTime':0}}
        if selector:
            branch=track['branch'] if track else winner_selector.branch(d['winnerbranch'],c,'winnerbranch')
            expect(t>selector.wire['decisionTick'],c,'trigger1','branched winner birth must occur after the decision tick')
            rule=out[c['file'],c['line']]
            rule['winnerBranch']=branch
            receipt={'branch':branch,'tick':t,'site':link.site(c,'trigger1' if track else 'winnerbranch')}
            if elem is not None:
                rule['winnerAnimElem']=elem
                receipt['animElem']=elem
            branch_births.append(receipt)
    if selector:
        expect({b['branch'] for b in branch_births}==selector.branches(),decl,'winnerSelector',
               'winner selector branches and scheduled births must match exactly')
    expect(len(out)<=64,owner,'winnerOutro','winner birth sites exceed the shared runtime generation budget')
    for s,c in all_ctrl:
        if s['number'] in stage_states:continue
        expect(not target_numbers.intersection(c['stateDependencies']),c,'stateno','winner body referenced from combat')
        # Scan individual expression fields as well as tuple-valued HitDefs: their
        # parser may split at top-level commas later. Quoted labels are not reads.
        for field,raw in c['entries']:
            expression=re.sub(r'"[^"]*"', '', raw)
            if not re.search(r'(?<![\w.])(?:helper|numhelper)\s*\(',expression,re.I):continue
            for operand in dict.fromkeys([raw,*split_values(raw)]):
                try:ast=parse_expression(operand)
                except ExpressionError:continue  # Unparsed fields still face their existing lowering gate.
                for node in ast.walk():
                    if node.kind=='call' and node.value in ('helper','numhelper'):
                        expect(len(node.args)==1 and node.args[0].kind=='number' and
                               re.fullmatch(r'[0-9]{1,9}',node.args[0].value) and int(node.args[0].value) not in owned_ids,
                               c,field,'battle read cannot use a winner-only object or unproved dynamic selector as a live provider')
        if c['type']=='helper':
            raw=dict(c['entries']).get('id','')
            expect(not re.fullmatch(r'\d{1,9}',raw) or int(raw) not in owned_ids,c,'id','winner object sourceId also used by combat')
    receipt={'contract':'NewKOF.SettledWinner/v1','declaration':link.site(decl,'entry'),
             'exit':link.site(exit_,'value'),'sourceState':state,'duration':duration,'nativeMugenParity':False}
    if round_end:
        receipt.update(objectLifetime=ROUND_END_LIFETIME,lifetimeDeclaration=link.site(decl,'lifetime'))
    if selector:
        receipt.update(selector=selector.wire,selectorDeclaration=selector.declaration,
                       selectorRows=selector.row_sites,branchBirthSites=branch_births)
    if roots:
        receipt['rootBranches']=[{**track,'declaration':link.site(row,'state'),'source':link.site(owner,'anim')}
                                 for owner,row,track in roots]
    if wait:
        receipt['waitForHelper']=wait.receipt
    return Winner(state,duration,end,isolated is not None,out,receipt,round_end,selector,roots,wait)


def require_sprites(link, state_rows):
    """Do not publish a winner schedule backed by missing SFF keys (even without CLI asset export)."""
    resources=link.component_audit[2]
    for key in link.winner.rules:
        creator=next(c for owner in link.original['states'] for c in owner['controllers'] if (c['file'],c['line'])==key)
        target=state_rows[int(dict(creator['entries'])['stateno'])][0]
        anim=int(dict(target['entries'])['anim'])
        expect(resources.get(anim,{}).get('referencesComplete'),target,'anim',
               'winner object sprite references not resolved from source AIR/SFF')
