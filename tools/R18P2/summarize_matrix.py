"""Aggregate raw QPC callback intervals; keep them separate from FPS and presents."""
from collections import defaultdict
import argparse
import hashlib
import json
import math
from pathlib import Path
import statistics

from trace_analyse import parse, PHASES


def distribution(values):
    if not values:return None
    values=sorted(values)
    return {'n':len(values),'p50Ms':statistics.median(values),
            'p95Ms':values[math.ceil(len(values)*.95)-1],
            'p99Ms':values[math.ceil(len(values)*.99)-1],
            'maxMs':values[-1],'over60HzBudget':sum(x>1000/60 for x in values),
            'over20Ms':sum(x>20 for x in values),'over25Ms':sum(x>25 for x in values),'over50Ms':sum(x>50 for x in values)}


def summarize(root):
    runs=json.loads((root/'runs.json').read_text(encoding='utf-8'))
    groups={};callbacks=defaultdict(list);timeline=[];events=[]
    for run in runs:
        key=run['arm']+'/'+run['mode']+'/'+run['probe']
        group=groups.setdefault(key,{'runs':0,'captureSucceeded':0,'fpsGatePasses':0,'openingMinima':[],'activeMinima':[],
                                     'activeMedians':[],'callbackDistributions':{},'independentProcessStarts':[]})
        group['runs']+=1;group['captureSucceeded']+=int(run['ok']);group['fpsGatePasses']+=int(run.get('fpsGate',False))
        phases=run.get('fps',{}).get('phases',{})
        for phase,field in [('opening','openingMinima'),('active','activeMinima')]:
            group[field].append(phases.get(phase,{}).get('min'))
        group['activeMedians'].append(phases.get('active',{}).get('median'))
        leaf=root/f'r{run["round"]}-{run["mode"]}-{run["probe"]}-{run["arm"]}'
        path=leaf/'trace.tsv'
        if not path.exists():continue
        trace=parse(path.read_text(encoding='utf-8-sig'));rows=trace['rows'];hz=trace['frequency_hz']
        group['independentProcessStarts'].append(trace['pid'])
        roots=[r for r in rows if r.kind=='root']
        markers=[r for r in rows if r.kind in ('selected','start','opening','go','leave')]
        for a,b in zip(roots,roots[1:]):
            # A transition/phase marker strictly within the interval is not an opening/active sample.
            boundary=a.entry!=b.entry or a.phase!=b.phase or any(a.start<m.start<=b.start for m in markers)
            label='boundary' if boundary else PHASES[a.phase]
            callbacks[(key,label)].append(1000*(b.start-a.start)/hz)
            warmth='cold' if a.entry==1 else 'warm'
            callbacks[(key,label+'-'+warmth)].append(1000*(b.start-a.start)/hz)
        for entry in sorted({r.entry for r in rows if r.kind=='start'}):
            start=next(r for r in rows if r.entry==entry and r.kind=='start')
            go=next((r for r in rows if r.entry==entry and r.kind=='go'),None)
            opening=next((r for r in rows if r.entry==entry and r.kind=='opening'),None)
            ready=next((r for r in rows if r.entry==entry and r.kind=='entry'),None)
            selected=next((r for r in reversed(markers) if r.kind=='selected' and r.start<=start.start),None)
            # A same-process retry may skip the select/VS flow; do not reuse an older selection.
            previous_leave=max((r.start for r in markers if r.kind=='leave' and r.start<start.start),default=0)
            if selected is not None and selected.start<previous_leave:selected=None
            timeline.append({'run':leaf.name,'entry':entry,'coldProcessEntry':entry==1,'frequencyHz':hz,
                'source':'QPC markers; automated stage confirmation, not a physical mouse click',
                'selectedQpc':None if selected is None else selected.start,'startQpc':start.start,
                'setupCompleteQpc':None if ready is None else ready.end,
                'openingBeginQpc':None if opening is None else opening.start,
                'fightEndAndInputConnectedQpc':None if go is None else go.start,
                'selectedToControlMs':None if selected is None or go is None else 1000*(go.start-selected.start)/hz,
                'startToControlMs':None if go is None else 1000*(go.start-start.start)/hz,
                'firstActuallyPresentedFrameQpc':None,'firstTextureUploadQpc':None,'firstPipelineUseQpc':None})
        for r in rows:
            if r.kind in ('root','scene') and (r.jit>0 or r.gc0>0 or r.gc1>0 or r.gc2>0):
                events.append({'run':leaf.name,'entry':r.entry,'kind':r.kind,'phase':PHASES[r.phase],'logic':r.logic,
                    'startQpc':r.start,'endQpc':r.end,'wallMs':1000*(r.end-r.start)/hz,'threadJitMs':r.jit/10000 if r.jit>=0 else None,
                    'threadJitMethods':r.methods,'processGcCountDeltas':[r.gc0,r.gc1,r.gc2],
                    'note':'nested counters; do not sum root and scene. GC counts are not pause events.'})
    for (key,label),values in callbacks.items():groups[key]['callbackDistributions'][label]=distribution(values)
    return {'expectedRuns':48,'completedRuns':len(runs),'groups':groups,'timeline':timeline,'counterIntervals':events,
            'releaseAccepted':False,'actualPresentedFrameMetrics':None,
            'missingEvidence':['PresentMon session denied by current Windows token (exit 6).',
                'Exact GC pause/promotion event stream and first compiled method identities are not captured by interval counters.',
                'GPU texture upload completion and first pipeline use are not timestamped by these callback probes.'],
            'notes':['off disables recorder creation and sampling in the same diagnostic assembly; inactive null checks remain compiled.',
                'Every mode/arm/probe uses three independent process starts; training adds two same-process re-entries per start.',
                'Cold means a new game process and isolated Godot profile/cache; OS/driver caches are not forcibly flushed.',
                'FPS values are the project counter samples. QPC callback intervals are not actual presentation frames.']}


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('root',type=Path);p.add_argument('--output',type=Path,required=True)
    a=p.parse_args();a.output.write_text(json.dumps(summarize(a.root),ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
