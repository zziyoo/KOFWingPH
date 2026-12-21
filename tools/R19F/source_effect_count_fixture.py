"""Original root predicate and root/helper effect producers for isolated acceptance, never installed."""
def compose(text,case):
    if case not in ('active','renumbered','multi-state','unlinked-root','extra-cmd-count','extra-write-count','extra-write-control','local-read-control','helper-only','unread','enemy','extra','unknown-id','dynamic','wrong-threshold','op-only','wildcard'):
        raise ValueError(case)
    eid=173 if case=='renumbered' else 58
    def emit(marker,idn,anim,t):
        prefix=f'[State local, original effect]\ntype=Explod\ntrigger1=time={t}\nid={idn}\nanim={anim}\npostype=p1\nownpal=1\n'
        assert text.count(marker)==1
        return text.replace(marker,prefix+marker)
    root='[State 410, source offset bank]'
    if case!='helper-only':
        text=emit(root,eid,3392,0);text=emit('[State 411, actual root strike]' if case=='multi-state' else root,eid,3391,2)
    text=emit('[State 701, source acceleration]',eid,3392,0)
    clean='[State 411, move during action]'
    text=text.replace(clean,f'[State 411, remove only own root effects]\ntype=RemoveExplod\ntrigger1=time=0\nid={eid}\n'+clean)
    if case=='unlinked-root':
        text+='\n[Statedef 604]\ntype=S\nmovetype=I\nphysics=N\nanim=1810\n[State not reachable, extra root producer]\ntype=Explod\ntrigger1=time=0\nid='+str(eid)+'\nanim=3391\nownpal=1\n'
    if case=='local-read-control':
        for marker in (root,'[State 701, source acceleration]'):
            assert text.count(marker)==1
            text=text.replace(marker,'[State local, active own count]\ntype=Null\ntrigger1=NumExplod('+str(eid)+')=1\n'+marker)
    if case=='extra-cmd-count':
        assert 'triggerall=var(20)=1' in text
        text=text.replace('triggerall=var(20)=1','triggerall=NumExplod(58)=1')
    if case.startswith('extra-write-'):
        assert 'var(30)=9' in text
        text=text.replace('var(30)=9','var(30)='+('0' if case.endswith('control') else 'NumExplod(999)'))
    if case=='unread':return text
    operand=f'NumExplod({eid})'
    if case=='enemy':operand='Enemy,'+operand
    if case=='unknown-id':operand=f'NumExplod({eid+1})'
    if case=='dynamic':operand='NumExplod(Var(4))'
    if case=='wildcard':operand='NumExplod'
    key='trigger1=RoundState=[0,1]\nignorehitpause=1\nvar(25)=1'
    assert text.count(key)==1
    condition='trigger1=RoundState=[0,1]\ntrigger2='+operand+'='+('2' if case=='wrong-threshold' else '1')
    if case=='op-only':condition='trigger1='+operand+'=1'
    if case=='extra':condition+='\ntrigger3=LoseKO'
    return text.replace(key,condition+'\nignorehitpause=1\nvar(25)=1')
