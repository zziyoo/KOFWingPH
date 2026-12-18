"""Offline NewKOF diagnostic reader. Nothing accesses a live process or networks."""
from pathlib import Path
import argparse,csv,io,json,math
from collections import defaultdict
from dataclasses import dataclass

KINDS={'root','scene','entry','boot','start','opening','go','advance','presentation','sync','pre','post','leave','selected','prime','ready'}
PHASES={0:'menu',1:'init',2:'opening',3:'active',4:'paused'}
@dataclass(frozen=True)
class Row:
 kind:str; entry:int; frame:int; phase:int; logic:int; tid:int; start:int; end:int; cpu:int; methods:int; jit:int; gc0:int; gc1:int; gc2:int; alloc:int

def parse(text):
 lines=text.splitlines()
 if len(lines)<3:raise ValueError('trace missing header, rows or footer')
 h=lines[0].split('\t'); f=lines[-1].split('\t')
 if len(h)!=16 or h[:2]!=['NKTRACE','1'] or len(f)!=11 or f[0]!='END':raise ValueError('incomplete trace or unknown schema')
 hz,pid=int(h[2]),int(h[3]); clock,verified,unit=h[4:7];main,lo,qpc,hi=map(int,h[7:11])
 render_on,warm_count,warm50,warm95=map(int,h[11:15]); level=h[-1]
 drop,end,n,pre,post,calmax,isvisible,extlo,extqpc,exthi=map(int,f[1:])
 if hz<=0 or pid<=0 or main<=0 or hi<lo or not 0<lo<=end or n<1:raise ValueError('invalid trace metadata')
 if drop:raise ValueError('capture buffer dropped %d rows; use a shorter run'%drop)
 if n!=len(lines)-2:raise ValueError('mismatched row count')
 if clock not in ('qpc','monotonic') or verified not in ('verified','unverified') or unit not in ('cycles','ns','off') or level not in ('wall','main','full'):raise ValueError('unexpected clock or level')
 if verified=='verified' and (clock!='qpc' or not lo<=qpc<=hi<=extlo<=extqpc<=exthi==end):raise ValueError('ambiguous QPC calibration')
 rows=[]
 for i,line in enumerate(lines[1:-1],2):
    a=line.split('\t')
    if len(a)!=16 or a[0]!='R' or a[1] not in KINDS:raise ValueError(f'invalid row at {i}')
    r=Row(a[1],*map(int,a[2:]))
    if r.end<r.start or r.start<lo or r.end>end or r.tid<=0 or r.entry<0 or r.phase not in PHASES or min(r.cpu,r.methods,r.jit,r.gc0,r.gc1,r.gc2,r.alloc)<-1:raise ValueError(f'invalid bounds at row {i}')
    if r.kind not in ('pre','post') and r.tid!=main:raise ValueError('unexpected main callback thread')
    rows.append(r)
 if pre!=sum(r.kind=='pre' for r in rows) or post!=sum(r.kind=='post' for r in rows):raise ValueError('mismatched renderer counts')
 rows.sort(key=lambda x:(x.start,x.end,x.kind))
 starts=[r.start for r in rows if r.kind=='root']
 if len(starts)<2 or any(a>=b for a,b in zip(starts,starts[1:])):raise ValueError('too few or duplicate/nonmonotonic main callbacks')
 return {'frequency_hz':hz,'pid':pid,'main_tid':main,'clock':clock,'qpc_verified':verified=='verified','cpu_unit':unit,'first_clock':lo,'last_clock':end,'render_callbacks_enabled':bool(render_on),'non_headless_display_driver':bool(isvisible),'instrumentation_level':level,'calibration_samples':warm_count,'calibration_p50_ticks':warm50,'calibration_p95_ticks':warm95,'calibration_max_ticks':calmax,'draw_counts':[pre,post],'rows':rows}
def union(intervals):
 end=0; ticks=0
 for a,b in sorted(intervals):
    a=max(a,end); ticks+=max(0,b-a);end=max(end,b)
 return ticks
def present(text,pid,swapchain=None):
 cr=csv.DictReader(io.StringIO(text.lstrip('\ufeff')),skipinitialspace=True)
 needed={'ProcessID','SwapChainAddress','CPUStartQPC'}
 if not needed <= set(cr.fieldnames or []):raise ValueError('PresMon requires PID, swapchain, and raw integer CPUStartQPC (--qpc_time), not relative timestamps')
 def metric(row,key):
    try:
     x=float(row.get(key,''))
     return x if math.isfinite(x) and x>=0 else None
    except (ValueError,TypeError):return None
 ans=[]
 for r in cr:
    if r['ProcessID'].strip()!=str(pid):continue
    s=r['SwapChainAddress'].strip().casefold()
    if swapchain is not None and s!=swapchain.casefold():continue
    q=int(r['CPUStartQPC'])
    if q<=0 or not s:raise ValueError('bad present QPC or swapchain')
    ans.append({'qpc':q,'swapchain':s,'present_mode':r.get('PresentMode'),'displayed_ms':metric(r,'DisplayedTime'),'gpu_ms':metric(r,'MsGPUTime'),'gpu_busy_ms':metric(r,'MsGPUBusy'),'present_api_ms':metric(r,'MsInPresentAPI')})
 if not ans:raise ValueError('no PresentMon records for same PID / selected swapchain')
 if len({r['swapchain'] for r in ans})!=1:raise ValueError('multiple swapchains; select the verified game swapchain')
 ans.sort(key=lambda r:r['qpc'])
 if any(a['qpc']>=b['qpc'] for a,b in zip(ans,ans[1:])):raise ValueError('duplicate CPUStartQPC')
 return ans
def gate_alignment(trace,ps):
 if trace['clock']!='qpc' or not trace['qpc_verified']:raise ValueError('same-clock join requires directly verified Windows QPC')
 if not any(trace['first_clock']<=r['qpc']<=trace['last_clock'] for r in ps):raise ValueError('no overlap in same-clock capture')
 return 'same_pid_qpc_cpu_start'
def report(t,threshold=25,ps=None):
 from bisect import bisect_left,bisect_right
 rows=t['rows']; hz=t['frequency_hz']; ms=lambda k:round(1000*k/hz,4)
 def d(values):
    o=sorted(values)
    at=lambda p:ms(o[max(0,math.ceil(p*len(o))-1)])
    return {'count':len(o),'p50_ms':at(.50),'p95_ms':at(.95),'p99_ms':at(.99),'max_ms':ms(o[-1]),'over_60hz_budget':sum(d*60>hz for d in o),'over_25ms':sum(d*40>hz for d in o),'over_50ms':sum(d*20>hz for d in o)}
 events={'start','opening','go','leave'};start=[r.start for r in rows]; fb=[r for r in rows if r.kind=='root'];marks=sorted(r.start for r in rows if r.kind in events)
 hist=defaultdict(list);active_bands=defaultdict(list);hitches=[]; entries=defaultdict(list);ready=defaultdict(list)
 def measured(n):return n if n>=0 else None
 for r in rows:
    if r.kind=='entry':entries[str(r.entry)].append(ms(r.end-r.start))
    if r.kind=='ready':ready[str(r.entry)].append(ms(r.end-r.start))
    # spans that may have started before each frame window (root/scene/entry/boot/fine spans).
 # Each independent channel’s completed span list is non-overlapping except where same-kind recursion is
 # explicitly labelled (none in project). Clip spans by overlap; join root/scene union once.
 complete=[r for r in rows if r.end>r.start]
 begins=[]
 for i,r in enumerate(complete):
    if i==0:begins.append(r.end)
    else:begins.append(max(begins[-1],r.end))
 def components(a,b):
    return [r for r in complete[bisect_right(begins,a):bisect_left(cstarts,b)] if r.end>a and r.start<b]
 cstarts=[r.start for r in complete]
 for a,b in zip(fb,fb[1:]):
    ep=a.entry
    label=(PHASES[a.phase] if a.entry==b.entry and a.phase==b.phase and bisect_left(marks,b.start)==bisect_left(marks,a.start) else 'boundary')
    band=None
    duration=b.start-a.start
    if label=='active' and 0<=a.logic<=b.logic:
       f=lambda n:'first_0_to_30' if n<=30 else 'early_31_to_299' if n<300 else 'late_300_to_700' if n<=700 else 'after_700'
       band=f(a.logic) if f(a.logic)==f(b.logic) else 'band_boundary'
       active_bands[f'{ep}:{band}'].append(duration)
    hist[f'{ep}:{label}'].append(duration)
    if duration*1000<hz*threshold:continue
    spans=components(a.start,b.start)
    cls=defaultdict(list)
    for r in spans:cls[r.kind].append((max(a.start,r.start),min(b.start,r.end)))
    measured_union=union([s for z in ('root','scene') for s in cls[z]])
    signs=[{'event':r.kind,'time_ms_from_frame_ref':ms(r.start-a.start),'thread':r.tid} for r in rows[bisect_left(start,a.start):bisect_left(start,b.start)] if r.kind in ('pre','post')]
    hitches.append({'entry':ep,'phase':label,'logic_start':a.logic,'logic_next':b.logic,'frame_start':a.frame,'start_tick':a.start,'next_tick':b.start,
     'wall_ms':ms(duration),'active_logic_band':band,'main_known_union_ms':ms(measured_union),'outside_measured_spans_ms_not_idle':ms(duration-measured_union),
     'by_kind_ms':{k:ms(union(v)) for k,v in cls.items() if v},'root_thread_cycles':measured(a.cpu) if t['cpu_unit']=='cycles' else None,
     'root_thread_cpu_ns':measured(a.cpu) if t['cpu_unit']=='ns' else None,'root_callback_jit_ms':round(a.jit/10000,4) if a.jit>=0 else None,
     'root_callback_jit_methods':measured(a.methods),'root_callback_gc_process_deltas': [a.gc0,a.gc1,a.gc2] if min(a.gc0,a.gc1,a.gc2)>=0 else None,
     'scene_intervals':[{'wall_ms':ms(r.end-r.start),'thread_counter_delta':measured(r.cpu),'jit_methods':measured(r.methods),'jit_ms':round(r.jit/10000,4) if r.jit>=0 else None,'process_gc_collection_deltas':[r.gc0,r.gc1,r.gc2] if min(r.gc0,r.gc1,r.gc2)>=0 else None,'clipped_in_wall_gap':r.start<a.start or r.end>b.start} for r in spans if r.kind=='scene'],
     'render_signals': signs})
 pres_gaps=[]
 if ps is not None:
    gate_alignment(t,ps)
    for a,b in zip(ps,ps[1:]):
     x,y=a['qpc'],b['qpc']
     if x<t['first_clock'] or y>t['last_clock'] or (y-x)*1000<hz*threshold:continue
     stamps=[r.kind for r in rows[bisect_left(start,x):bisect_left(start,y)] if r.kind in events]
     pres_gaps.append({'qpc_from':x,'qpc_to':y,'present_cpu_start_gap_ms':ms(y-x),'previous':a,'next':b,'nearby_phase_markers':stamps,
      'overlap_with_reported_main_intervals':[{'frame':r['frame_start'],'overlap_ms':ms(min(r['next_tick'],y)-max(r['start_tick'],x))} for r in hitches if max(r['start_tick'],x)<min(r['next_tick'],y)]})
 first_go={}
 for r in rows:
    if r.kind=='go' and r.entry not in first_go:first_go[r.entry]=r.start
 return {'trace':{k:v for k,v in t.items() if k!='rows'},'entry_setup_ms':dict(entries),'scene_ready_ms':dict(ready),'first_go_ticks':first_go,
         'distributions':{k:d(v) for k,v in hist.items()},'active_logic_distributions':{k:d(v) for k,v in active_bands.items()},'hitches':hitches,'present_clock_join':None if ps is None else 'CPUStartQPC overlap only; not exact correspondence to a Godot logic frame',
         'present_gaps':pres_gaps,'notes':['Frame spans measure real time in callbacks, including interruption; outside measured spans is not idle, GPU, scheduler or game code by subtraction.',
          'JIT counter deltas are current-thread cumulative times; GC counts are process-level and not pause durations. On Windows thread cycles are not converted to ms.',
          'pre/post are Godot signals, potentially deferred when render threading is enabled. They are not swap timestamps, GPU execution or current frame completion.']}
if __name__=='__main__':
 a=argparse.ArgumentParser(description=__doc__)
 a.add_argument('trace',type=Path);a.add_argument('--present',type=Path);a.add_argument('--swapchain');a.add_argument('--threshold-ms',type=float,default=25);a.add_argument('--out',type=Path)
 ns=a.parse_args()
 if not math.isfinite(ns.threshold_ms) or ns.threshold_ms<=0:a.error('positive finite threshold required')
 t=parse(ns.trace.read_text(encoding='utf-8-sig'));p=present(ns.present.read_text(encoding='utf-8-sig'),t['pid'],ns.swapchain) if ns.present else None
 result=json.dumps(report(t,ns.threshold_ms,p),ensure_ascii=False,indent=2)
 if ns.out:
    with ns.out.open('x',encoding='utf8') as f:f.write(result+'\n')
 else:print(result)
