"""Compare component trace to independent original-engine observations.
Only the pre-positive source RNG boundary is an explicit component input.
The component never receives native result rows, animation or position after entry.
"""
import json
import pathlib
import sys

def read(p, prefix):
    return [json.loads(l[len(prefix):]) for l in p.open() if l.startswith(prefix)]

def main(folder, trace):
    routes=json.loads(trace.read_text())
    count=0
    for route in routes:
        p=folder/route["path"]
        seat=route["seat"]
        phase={(v["tick"],v["stage"]):v for v in read(p,"Q159PHASE ") if v["seat"]==seat}
        clocks={(v["tick"],v["stage"]):v for v in read(p,"Q153CLOCK ") if v["seat"]==seat and v["id"]==56+seat}
        aux={(v["tick"],v["stage"]):v for v in read(p,"Q160EXTRA ") if v["seat"]==seat}
        positive={(v["tick"],v["stage"]):v for v in read(p,"Q149POS ") if v["seat"]==seat}
        for step in route["steps"]:
            t=step["tick"]
            q=phase[t,"postTick"]
            a=clocks[t,"action"]
            e=aux[t,"postTick"]
            assert abs(step["x"]-q["x"])<0.00001,(p.name,t,"pos",step,q["x"])
            assert abs(step["vx"]-q["vx"])<0.000001,(p.name,t,"vel",step,q["vx"])
            assert step["hitTime"]==q["hittime"],(p.name,t,"hit time")
            dust=[v for v in e["effects"] if v["anim"]==6051]
            assert step["dustAge"]==(dust[0]["time"] if dust else None),(p.name,t,"dust",dust,step)
            assert step["defenseReset"]==(t==342)
            assert step["mask"]==e["masks"][0],(p.name,t,"mask")
            if t<342:
                assert (step["state"],step["time"],step["animation"],step["air"])==(q["state"],q["time"],q["anim"],q["air"]),(p.name,t,"cursor")
                assert step["actionAnimationTime"]==a["animTime"],(p.name,t,"action AIR clock")
                assert step["ctrl"]==q["ctrl"] and step["move"]==q["move"] and step["physics"]==q["physics"]
            else:
                # Component returns a transfer request; the standing body is
                # not executed by this isolated program.
                assert step["state"]==q["state"]==0 and step["ctrl"]==q["ctrl"]==True
                assert positive[t,"nested"]["state"]==0
            if t==332:
                assert step["seedBefore"]==positive[t,"pre"]["seed"]
                assert step["seedAfter"]==positive[t,"post"]["seed"]
                assert step["fired"]==([0,1] if dust else [0])
            count+=1
    print(json.dumps({"routes":len(routes),"componentTicks":count,"nativeReceiverMotionAndClock":True,"hostContinuation":False},indent=2))
if __name__=="__main__":
    main(pathlib.Path(sys.argv[1]),pathlib.Path(sys.argv[2]))
