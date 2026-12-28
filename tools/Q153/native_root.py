"""Observation-only extension of Q143 actual native source actionRun."""
from pathlib import Path
import argparse,sys,os,subprocess,hashlib
HERE=Path(__file__).resolve().parent
sys.path.insert(0,str(HERE.parent/'Q143'))
from native_queue import hook,make_probe,copy_engine,install,digest

def main():
    p=argparse.ArgumentParser()
    for x in ('engine','archives','out'):p.add_argument('--'+x,type=Path,required=True)
    a=p.parse_args();out=a.out.resolve()
    assert not any(out.is_relative_to(x.resolve()) for x in (a.engine,a.archives,HERE.parents[1]))
    out.mkdir(mode=0o700);d=install(a.archives,out,'CloneZero2000');s=install(a.archives,out,'Terry98')
    copy_engine(a.engine.resolve(),out)
    hook(out)
    char=out/'src/char.go';text=char.read_text()
    needle='        c.ss.sb.run(c)\n    }\n\n    // Guarding instructions'
    assert text.count(needle)==1
    text=text.replace(needle,'        q145Body("pre",c)\n        q149Positive("pre",c)\n        c.ss.sb.run(c)\n        q149Positive("post",c)\n        q145Body("post",c)\n        q145Root("positive",c)\n    }\n\n    // Guarding instructions')
    neg='\t\t\tif sb, ok := c.gi().states[-2]; ok {\n\t\t\t\tsb.run(c)'
    assert text.count(neg)==1
    text=text.replace(neg,'\t\t\tif sb, ok := c.gi().states[-2]; ok {\n                q145Root("pre2",c)\n\t\t\t\tsb.run(c)\n                q145Root("post2",c)')
    neg3='\t\t\tif sb, ok := c.gi().states[-3]; ok {\n\t\t\t\tsb.run(c)'
    assert text.count(neg3)==1
    text=text.replace(neg3,'\t\t\tif sb, ok := c.gi().states[-3]; ok {\n                q150Root("pre",c)\n\t\t\t\tsb.run(c)\n                q150Root("post",c)')
    nested='\t\t\tif !c.ss.sb.run(c) {'
    assert text.count(nested)==1
    text=text.replace(nested,'            q149Positive("nested",c)\n'+nested)
    pre1='                changed := sb.run(c)'
    assert text.count(pre1)==1
    text=text.replace(pre1,'                q151Root("pre",c)\n'+pre1+'\n                q151Root("post",c)')
    for old,new in [('func (c *Char) actionRun() {','func (c *Char) actionRun() {\n    if c.helperIndex==0 && c.playerNo>=0 && c.playerNo<2 {defer q153Clock("action",c)}'),('func (c *Char) tick() {','func (c *Char) tick() {\n    if c.helperIndex==0 && c.playerNo>=0 && c.playerNo<2 {q153Clock("tickPre",c);defer q153Clock("tickPost",c)}'),('c.anim.Action()','q153Clock("airPre",c);c.anim.Action();q153Clock("airPost",c)')]:
        assert text.count(old)==1,(old,text.count(old))
        text=text.replace(old,new)
    char.write_text(text);(out/'src/q145_observer.go').write_text((HERE/'observer.go.in').read_text())
    common=out/'src/common.go';source=common.read_text()
    start='func Random() int32 {\n'
    end='\treturn sys.randseed\n}'
    assert source.count(start)==1 and source.count(end)==1
    source=source.replace(start,start+'    q148Before := sys.randseed\n')
    source=source.replace(end,'    q148Draw(q148Before, sys.randseed); q149Draw(q148Before, sys.randseed); q150Draw(q148Before, sys.randseed); q151Draw(q148Before, sys.randseed)\n'+end)
    common.write_text(source)
    bc=out/'src/bytecode.go';source=bc.read_text()
    for old,new in [('crun.lifeSet(exp[0].evalI(c))','crun.lifeSet(exp[0].evalI(c)); q149Event(c, "life", crun.life, 0)'),('flag := GlobalSpecialFlag(exp[0].evalI64(c))','flag := GlobalSpecialFlag(exp[0].evalI64(c)); if enable && flag==GSF_intro {q149Event(c,"intro",1,0); q153Intro(c)} else if enable && flag==GSF_nobardisplay {q149Event(c,"nobar",2,0)}'),('crun.playSound(params)\n\treturn false','q149Event(c,"sound",params.group,params.number)\n\tcrun.playSound(params)\n\treturn false')]:
        assert source.count(old)==1,(old,source.count(old))
        source=source.replace(old,new)
    for old,new in [('crun.cnsVarSet(index, value, scType, varType)\n\treturn false','crun.cnsVarSet(index, value, scType, varType); q150Var(c, index, value.ToI(), varType); q151Var(c, index, value.ToI(), varType, scType)\n\treturn false'),('crun.widthEdge = [2]float32{v1 * redirscale, v2 * redirscale}\n\t\tcase width_value:', 'crun.widthEdge = [2]float32{v1 * redirscale, v2 * redirscale}; q150Width(c,crun.widthEdge)\n\t\tcase width_value:')]:
        assert source.count(old)==1,(old,source.count(old))
        source=source.replace(old,new)
    run='func (sb *StateBytecode) run(c *Char) (changeState bool) {'
    assert source.count(run)==1
    source=source.replace(run,run+"""\n    if sb==c.ss.sb && c.ss.no==0 && c.helperIndex==0 && c.playerNo>=0 && c.playerNo<2 {
        q152Stand("pre",c);defer q152Stand("post",c)
    }""")
    for func,old,new in [('changeAnim','crun.changeAnim(animNo, animPN, spritePN, ffx)','crun.changeAnim(animNo, animPN, spritePN, ffx); q152Event(c,"anim",float32(animNo),0)'),('velSet','})\n\treturn false','}); q152Event(c,"vel",crun.vel[0],crun.vel[1])\n\treturn false'),('afterImage','crun.aimg.setup(crun)','crun.aimg.setup(crun); q152Event(c,"after",float32(crun.aimg.time),0)')]:
        start=source.index('func (sc '+func+') Run(');end=source.index('\n}',start)
        section=source[start:end];assert section.count(old)==1,(func,old)
        source=source[:start]+section.replace(old,new)+source[end:]
    bc.write_text(source)
    comp=out/'src/compiler.go';source=comp.read_text()
    for fn,kind in [('stateCompileCNS','CNS'),('stateCompileZSS','ZSS')]:
        start=source.index('func (c *CharCompiler) '+fn+'(');end=source.index('\nfunc ',start+1)
        section=source[start:end]
        old='states[c.stateNo] = sbc'
        assert section.count(old)==1
        section=section.replace(old,old+'; if c.stateNo==0 {fmt.Printf("Q152DEF %d '+kind+' %s\\n",c.playerNo,filename)}')
        source=source[:start]+section+source[end:]
    comp.write_text(source)
    system=out/'src/system.go';source=system.read_text()
    start=source.index('func (s *System) stepRoundState() {');end=source.index('\nfunc ',start+1)
    section=source[start:end]
    old='if !s.fightScreen.round.act() {'
    assert section.count(old)==1
    section=section.replace(old,'q152Round("pre",s,false)\n    q152Advance:=s.fightScreen.round.act()\n    q152Round("act",s,q152Advance)\n    defer q152Round("post",s,q152Advance)\n    if !q152Advance {')
    for old,new in [('p[0].posReset()','p[0].posReset();q152HostEvent("reset",p[0])'),('p[0].setCtrl(true)','p[0].setCtrl(true);q152HostEvent("ctrl",p[0])')]:
        assert section.count(old)==1
        section=section.replace(old,new)
    source=source[:start]+section+source[end:];system.write_text(source)

    print('instrumented char',digest(char.read_bytes()),flush=True)
    probe=make_probe()
    old='''        if route == "start" {
            if tick == 4 { ka = IB_A }
            if tick == 7 { ka = IB_S }
        }'''
    assert probe.count(old)==1
    probe=probe.replace(old,old+'''
        if route == "grant" {
            if tick == 4 || tick == 6 || tick == 12 { ka = IB_PU }
            if tick == 8 || tick == 10 || tick == 14 { ka = IB_PD }
            if tick == 17 { if p0 == 0 { ka = IB_PR } else { ka = IB_PL } }
            if tick == 19 { ka = IB_S }
        }''')
    seed='sys.randseed = 1'
    assert probe.count(seed)==1
    probe=probe.replace(seed,seed+'; if s,err:=strconv.Atoi(os.Getenv("Q149_SEED")); err==nil && s>0 {sys.randseed=int32(s)}')
    edge='a, d := sys.chars[p0][0], sys.chars[1-p0][0]'
    assert probe.count(edge)==1
    probe=probe.replace(edge,edge+"""
    if os.Getenv("Q150_EDGE")=="back" {if d.facing<0 {d.pos[0]=sys.xmax/d.localscl-2} else {d.pos[0]=sys.xmin/d.localscl+2}}
    if os.Getenv("Q150_EDGE")=="front" {if d.facing>0 {d.pos[0]=sys.xmax/d.localscl-2} else {d.pos[0]=sys.xmin/d.localscl+2}}
    """)
    for old,new in [('q142Observe("finish",tick,p0,ka,kd)','q153All("finish");q142Observe("finish",tick,p0,ka,kd)'),('q142Observe("tick",tick,p0,ka,kd)','q153All("tick");q142Observe("tick",tick,p0,ka,kd)')]:
        assert probe.count(old)==1
        probe=probe.replace(old,new)
    (out/'src/q148_test.go').write_text(probe)
    subprocess.run(['go','test','-buildvcs=false','-vet=off','-c','-o','Q148.test','./src'],cwd=out,check=True)
    for slot in (1,4,7,12):
        for seat in (0,1):
            for route in (('idle','start') if slot in (1,4) else ('grant',)):
                env=dict(os.environ,SUBJECT=s,CONTROL=d,SLOT=str(slot),SEAT=str(seat),ROLE='terry',ROUTE=route,NOEXTRA='0')
                dest=out/f'{slot}-{seat}-{route}.log'
                with dest.open('xb') as f:subprocess.run([str(out/'Q148.test'),'-test.run','^TestTerryOpening$','-test.v'],cwd=out,env=env,stdout=f,stderr=subprocess.STDOUT,check=True)
                print(dest.name,hashlib.sha256(dest.read_bytes()).hexdigest(),flush=True)
    variants=out/'variants';variants.mkdir()
    for seed in (2,3,4,5,6,7,8,9,10,11):
        for seat in (0,1):
            env=dict(os.environ,SUBJECT=s,CONTROL=d,SLOT='1',SEAT=str(seat),ROLE='terry',ROUTE='start',NOEXTRA='0',Q149_SEED=str(seed))
            dest=variants/f'{seed}-{seat}-start.log'
            with dest.open('xb') as f:subprocess.run([str(out/'Q148.test'),'-test.run','^TestTerryOpening$','-test.v'],cwd=out,env=env,stdout=f,stderr=subprocess.STDOUT,check=True)
            print(dest.name,hashlib.sha256(dest.read_bytes()).hexdigest(),flush=True)
    edges=out/'edges';edges.mkdir()
    for edge in ('back','front'):
        for seat in (0,1):
            env=dict(os.environ,SUBJECT=s,CONTROL=d,SLOT='1',SEAT=str(seat),ROLE='terry',ROUTE='start',NOEXTRA='0',Q150_EDGE=edge)
            dest=edges/f'{edge}-{seat}-start.log'
            with dest.open('xb') as f:subprocess.run([str(out/'Q148.test'),'-test.run','^TestTerryOpening$','-test.v'],cwd=out,env=env,stdout=f,stderr=subprocess.STDOUT,check=True)
            print(dest.name,hashlib.sha256(dest.read_bytes()).hexdigest(),flush=True)
if __name__=='__main__':main()
