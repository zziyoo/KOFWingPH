"""Add only read-only pre-minus-one inputs to the authenticated Q191 observer."""
import sys,hashlib
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q191'))
from extend_observer import extend as q191

def extend(data):
    s=q191(data).decode()
    banks='if tag == "body" || tag == "postBody" || tag == "end" {'
    if s.count(banks)!=1:raise ValueError("Missing exact root bank hook")
    s=s.replace(banks,'if tag == "body" || tag == "postBody" || tag == "pre-1" || tag == "end" {')
    old='\tr["v12"], r["attr"]'
    new='''\tif tag == "pre-1" {
        // Use the same creation-order / destruction filter as helperTrigger, but
        // do not call the trigger: an absent helper would change console state.
        r["selectorRound"], r["selectorVar2"], r["selectorVar59"] = sys.roundState(),c.varGet(2).ToI(),c.varGet(59).ToI()
        var commandHelper []int32
        var configHelper []int32
        for _, h := range sys.charList.creationOrder {
            if h.helperIndex==0 || h.playerNo!=c.playerNo || h.csf(CSF_destroy) {continue}
            if h.helperId==99999 && commandHelper==nil {
                commandHelper=[]int32{h.varGet(0).ToI(),h.varGet(1).ToI(),h.varGet(2).ToI(),h.varGet(3).ToI()}
            }
            if h.helperId==40000 && configHelper==nil {configHelper=[]int32{h.varGet(0).ToI()}}
        }
        r["selectorHelper"],r["selectorConfig"] = commandHelper,configHelper
        r["selectorPeerMove"] = sys.chars[1-c.playerNo][0].ss.moveType.TriggerValue()
    }
'''+old
    if s.count(old)!=1:raise ValueError('Missing exact selector hook')
    return s.replace(old,new).encode()
if __name__=='__main__':
    src,dst=map(Path,sys.argv[1:]);b=extend(src.read_bytes())
    with dst.open('xb')as f:f.write(b)
    print(hashlib.sha256(b).hexdigest())
