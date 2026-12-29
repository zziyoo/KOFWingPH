"""F46: run pinned TargetState selection and dispatch against distinct authored state libraries.
Not a native match; inherits F44's host primitive operands and lookup-only stateChange1.
No scaling, AV, frame scheduler or redirectID claim.
"""
import argparse
import json
from pathlib import Path
import subprocess
import tempfile
import reference_f44_state_graph as graph


def build(ref):
    s=graph.build(ref).split(graph.MAIN)[0]
    s=s.replace('type Char struct{','type Char struct{controllerFlag bool;')
    s=s.replace('func(c *Char)setCtrl(b bool){}','func(c *Char)setCtrl(b bool){c.controllerFlag=b}')
    ch=(ref/'char.go').read_text()
    bc=(ref/'bytecode.go').read_text()
    for signature in ('func (c *Char) getTarget(', 'func (c *Char) targetState('):
        start=ch.index(signature)
        s+='\n'+ch[start:ch.index('\n}',start)+2]+'\n'
    start=bc.index('type targetState StateControllerBase')
    method=bc.index('func (sc targetState) Run(', start)
    s+=bc[start:bc.index('\n}',method)+2]
    return s+MAIN


MAIN=r'''
func params(tag byte, value int32)scParam{return scParam{tag,[]BytecodeExp{literal(value)}}}
func ensure(ok bool,why string){if !ok{panic(why)}}
func main(){
 var rows []map[string]any
 for seat:=0;seat<2;seat++{for corpus:=0;corpus<2;corpus++{for _,phase:=range []int{0,-1,-2,-4}{for which:=0;which<6;which++{
  for pn:=0;pn<2;pn++{states:=map[int32]*StateBytecode{};for _,id:=range []int32{20,100,101,102}{
   sb:=newStateBytecode(pn);sb.moveType=MT_I;sb.stateType=ST_S;states[id]=sb
   sb.block.ctrls=[]StateController{writeMark(int32(pn+1)*10+id)}
  };sys.cgi[pn].states=states}
  attacker:=&Char{id:10,playerNo:seat,minus:phase};attacker.ss.sb=sys.cgi[corpus].states[20]
  a:=&Char{id:11,playerNo:1-seat,controllerFlag:true};b:=&Char{id:12,playerNo:1-seat,controllerFlag:true}
  for _,t:=range []*Char{a,b}{t.info.ikemenver=[2]int{1,0};t.ss.sb=sys.cgi[1-seat].states[20];t.ss.no=20;t.ss.time=8;t.ss.moveType=MT_H}
  a.ghv.hitid=4;b.ghv.hitid=7;attacker.targets=[]int32{a.id,999,b.id};sys.players=map[int32]*Char{a.id:a,b.id:b}
  dest:=int32(100);if which==4{dest=-7}
  sc:=targetState{params(targetState_value,dest)}
  switch which{case 1:sc=append(sc,params(targetState_id,7));case 2:sc=append(sc,params(targetState_index,1));case 3:sc=append(sc,params(targetState_id,9999));case 5:a.hitPauseTime=2}
  ensure(!sc.Run(attacker,nil),"issuer did not continue")
  owner:=corpus;if phase == -2 || phase == -4 {owner=seat}
  for i,t:=range []*Char{a,b}{
   selected:=which==0||which==5||((which==1||which==2)&&i==1)
   if !selected {ensure(t.ss.no==20&&t.controllerFlag&&!t.stchtmp,"unselected changed");continue}
   ensure(t.ss.no==100&&t.ss.prevno==20&&t.ss.sb.playerNo==owner&&t.ss.time==0&&!t.controllerFlag&&t.stchtmp&&t.vars[0]==0&&t.ss.moveType==MT_H,"dispatch")
   if t.hitPauseTime>0{t.stateChange2();ensure(t.stchtmp&&t.vars[0]==0,"hit pause initialized");t.hitPauseTime=0}
   t.stateChange2();t.ss.sb.run(t);ensure(t.vars[0]==int32(owner+1)*10+100,"wrong foreign body")
   t.changeState(101,-1,-1,"");ensure(t.ss.no==101&&t.ss.sb.playerNo==owner,"foreign ChangeState")
   t.selfState(102,-1,-1,-1,"");ensure(t.ss.no==102&&t.ss.sb.playerNo==1-seat,"receiver SelfState")
  }
  rows=append(rows,map[string]any{"issuerSeat":seat,"executingLibrary":corpus,"phase":phase,"case":which,"resolvedLibrary":owner})
 }}}}
 json.NewEncoder(os.Stdout).Encode(rows)
}
'''


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('reference',type=Path);p.add_argument('--go',required=True);p.add_argument('--out',required=True,type=Path)
    a=p.parse_args()
    with tempfile.TemporaryDirectory() as temp:
        path=Path(temp)/'probe.go';path.write_text(build(a.reference))
        data=json.loads(subprocess.check_output([a.go,'run',str(path)],text=True))
    rec={'pin':graph.target.PIN,'blobs':graph.target.BLOBS,'closedDispatchCases':len(data),'fullMatches':0,'rows':data}
    a.out.write_text(json.dumps(rec,indent=2)+'\n')
    print(f'{len(data)} closed dispatch cases, 0 native matches')


if __name__=='__main__':main()
