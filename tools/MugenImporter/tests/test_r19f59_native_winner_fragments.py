import json, os, subprocess, struct, sys, tempfile, unittest, zipfile
from pathlib import Path
ROOT=Path(__file__).resolve().parents[3]
sys.path.insert(0,str(ROOT/'tools/R19F'))
from root_palette_bootstrap_acceptance import generate
from native_winner_fragment_summary import run, digest
from winner_clock_writes_acceptance import build as build_linked

def native_source(variant):
    # Each caption deliberately lies. Four actual states and one ordered dynamic predecessor.
    def ctrl(t,params):return '[State 999, local]\ntype='+t+'\n'+params+'\n'
    def state(n):return f'\n[Statedef {n}]\ntype=S\nmovetype=I\nphysics=N\n'
    text=state(880)
    for i,k in enumerate("xayb"):
        text+=ctrl('VarSet',f'trigger1=Command="hold{k}"\ntrigger2=Random%4={i}\nv=7\nvalue={i}')
    text+=ctrl('AssertSpecial','trigger1=1\nflag=roundnotover')
    text+=ctrl('ChangeState','trigger1=WinTime\ntrigger1=Time=0\nvalue=901+Var(7)')
    for i in range(4):
        text+=state(901+i)
        test='WinKO' if i==3 and variant=='wrong' else 'WinTime'
        text+=ctrl('Null','trigger1=1')+ctrl('VarSet',f'trigger1={test}\ntrigger1=Time=[30,49]\nv=28\nvalue=1')
    text+=state(887)+ctrl('VarRandom','trigger1=Time=0\nv=7\nrange=0,2')
    text+=state(888)+ctrl('Null','trigger1=(Var(8):=1)')+ctrl('Null','trigger1=(Var(7):=1)')
    text+=state(889)+ctrl('ParentVarSet','trigger1=1\nv=7\nvalue=12')
    text+=state(896)+ctrl('VarRangeSet','trigger1=RoundsExisted=0\nvalue=0')
    text+=state(897)+ctrl('VarRangeSet','trigger1=RoundsExisted=0\nfvalue=0')
    text+=state(898)+ctrl('VarRangeSet','trigger1=1\nfirst=8\nlast=9\nvalue=0')
    text+=state(899)+ctrl('VarRangeSet','trigger1=1\nredirectID=99\nvalue=0')
    if variant=='same-operation':text=text.replace('Time=[30,49]','Time=[2,4]').replace('v=28','v=25')
    if variant=='duplicate':text+=state(902)+ctrl('Null','trigger1=1')
    if variant=='badclock':text=text.replace('Time=[30,49]','Time=[49,30]')
    if variant=='transitive':text+=state(962)+ctrl('Helper','trigger1=1\nstateno=(963)')+state(963)+ctrl('SelfState','trigger1=1\nvalue=(902)')
    if variant=='helper':text+=state(8800)+ctrl('Helper','trigger1=1\nID=91\nstateno=(902)')
    text+=state(906)+ctrl('VarSet','trigger1=Parent,(Var(7):=1)\ntriggerall=EnemyNear,(Var(7):=3)\nv=7\nvalue=2')
    text+=state(907)+ctrl('VarRandom','trigger1=1\nv=7\nrange=0,3')+ctrl('ChangeState','trigger1=WinTime\nvalue=901+Var(7)')
    text+=state(908)+ctrl('VarSet','trigger1=1\nvar(007)=2')+ctrl('VarRandom','trigger1=1\nv=7\nrange=11,11')+ctrl('ChangeState','trigger1=1\nvalue=901+Var(7)')
    return text

def build(base,out,variant):
    out.mkdir(); archive=out/'original.zip'
    with zipfile.ZipFile(base/'owned.zip') as src,zipfile.ZipFile(archive,'w') as dst:
        for n in src.namelist():
            data=src.read(n)
            if n.endswith('/lantern.cns'):data+=b'\n'+native_source(variant).encode()
            dst.writestr(n,data)
    dest=out/'result'
    proc=subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(base/'domain.json'),'--policy',str(base/'bank/clock/base/policy.json'),
        '--fighter-id','ReturnPilot','--visual-id','visual','--load-resources','--act-selection','1','--output',str(dest)],
        cwd=ROOT,env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
    if not (dest/'import-report.json').exists():raise RuntimeError(proc.stdout+proc.stderr)
    return json.loads((dest/'import-report.json').read_text()),dest

class NativeWinnerFragments(unittest.TestCase):
    def test_true_zip_keeps_local_products_not_whole_states(self):
        with tempfile.TemporaryDirectory() as tmp:
            base=Path(tmp)/'base';generate(base,'input-preintro-config-global-bars-retained-count-screen-wide')
            for variant in ('valid','wrong','badclock','duplicate','helper','transitive','same-operation'):
                with self.subTest(variant=variant):
                    r,d=build(base,Path(tmp)/variant,variant);self.assertTrue(r['gaps'])
                    self.assertFalse((d/'source-object-plan.json').exists());self.assertEqual([],r['installedInFighter'])
                    v=r['nativeWinnerFragments']
                    want={'valid':[901,902,903,904],'wrong':[901,902,903],'badclock':[],
                          'duplicate':[901,903,904],'helper':[901,903,904],'transitive':[901,903,904],'same-operation':[901,902,903,904]}[variant]
                    self.assertEqual(want,[n['owner']['state'] for n in v['products']]);self.assertEqual(len(want),v['counts']['locallyGeneratedControllers'])
                    self.assertEqual(0,v['counts']['linkedNativeControllers']);self.assertEqual(0,v['counts']['coreVerifiedNativeControllers'])
                    for n in v['products']:
                        self.assertEqual({'controller':1,'slot':25 if variant=='same-operation' else 28,'first':2 if variant=='same-operation' else 30,'last':4 if variant=='same-operation' else 49,'value':1},n['program'])
                        self.assertGreater(n['controllerLine'],n['owner']['line']);self.assertIn('source-state-entry',n['unresolved'])
                    if variant=='same-operation':
                        emitted,rr=build_linked(Path(tmp)/'authored-linked','postsite',base)
                        self.assertEqual([],rr['gaps']);self.assertTrue((emitted/'source-object-plan.json').exists())
                        installed=[w for br in rr['sourceObjectPlan']['winnerRootBranches'] for w in br.get('timeWinIntegerWrites',[])]
                        self.assertEqual([n['program'] for n in v['products']],installed*4)
                    if variant=='valid':
                        src=d.parent/'original.zip';pol=base/'bank/clock/base/policy.json';dom=base/'domain.json'
                        before={p: p.stat().st_size for p in d.parent.rglob('*') if p.is_file()}
                        summary=run(src,'lantern.def',pol,dom,[digest(src),digest(pol),digest(dom)],'1')
                        self.assertEqual(v['counts'],summary['counts']);self.assertEqual(want,[p['state'] for p in summary['products']])
                        self.assertNotIn('holdx',json.dumps(summary));self.assertNotIn(str(tmp),json.dumps(summary))
                        self.assertFalse(summary['executableSidecarGenerated']);self.assertTrue(summary['wholeCharacterHasGaps'])
                        self.assertEqual('not-checked',summary['assetClosure'])
                        positive=run(base/'owned.zip','lantern.def',pol,dom,[digest(base/'owned.zip'),digest(pol),digest(dom)],'1')
                        self.assertFalse(positive['executableSidecarGenerated']);self.assertTrue(positive['sourcePlanCandidate'])
                        self.assertIsNone(positive['wholeCharacterHasGaps']);self.assertFalse(positive['semanticSourceHasGaps'])
                        with self.assertRaisesRegex(ValueError,'fingerprint'):run(src,'lantern.def',pol,dom,['0'*64,None,None],'1')
                        self.assertEqual(before,{p:p.stat().st_size for p in d.parent.rglob('*') if p.is_file()})
                    if want:
                        route,=[q for q in v['predecessors'] if q['owner']['state']==880]
                        self.assertEqual(901,route['base']);self.assertEqual(7,route['slot'])
                        self.assertEqual([901,902,903,904],route['observedTargets']);self.assertFalse(route['exhaustive'])
                        self.assertIn('incoming-slot-value',route['unresolved'])
                        self.assertEqual(['varset']*4+['assertspecial','changestate'],[s['kind'] for s in route['throughSite']])
                        self.assertTrue(any(w['owner']['state']==887 and w['kind']=='varrandom' for w in route['otherPotentialWriters']))
                        others=route['otherPotentialWriters']
                        rnd,=[w for w in others if w['owner']['state']==887];self.assertEqual([0,2],rnd['literalRangeOperands'])
                        exp,=[w for w in others if w['owner']['state']==888];self.assertEqual(1,exp['controller'])
                        self.assertEqual('executing-actor-expression-assignment',exp['scope'])
                        par,=[w for w in others if w['owner']['state']==889];self.assertEqual('parent-of-actor',par['scope'])
                        rng,=[w for w in others if w['owner']['state']==896];self.assertEqual('executing-actor-integer-range',rng['scope'])
                        self.assertEqual([0,59],rng['literalRangeOperands'])
                        self.assertFalse(any(w['owner']['state'] in (897,898) for w in others))
                        redirected,=[w for w in others if w['owner']['state']==899];self.assertEqual('redirected-actor-integer-range',redirected['scope'])
                        mixed=[w for w in others if w['owner']['state']==906];self.assertEqual(3,len(mixed))
                        self.assertEqual({'executing-actor','parent-expression-assignment','enemynear-expression-assignment'},{w['scope'] for w in mixed})
                        rand,=[q for q in v['predecessors'] if q['owner']['state']==907]
                        self.assertIn([0,3],[w.get('literalRangeOperands') for w in rand['observedEarlierWrites']])
                        self.assertEqual([901,902,903] if variant=='wrong' else [901,902,903,904],rand['candidateTargetsFromRanges']);self.assertFalse(rand['exhaustive'])
                        self.assertTrue(all(q['closed']==False for q in route['edges']))

                        t,=[q for q in v['predecessors'] if q['owner']['state']==908]
                        self.assertEqual([903],t['observedTargets'])
                        self.assertEqual([11,11],t['observedEarlierWrites'][-1]['literalRangeOperands'])
                        self.assertFalse(t['exhaustive'])

    def test_source_only_summary_does_not_certify_resource_failure(self):
        with tempfile.TemporaryDirectory() as tmp:
            t=Path(tmp);base=t/'base';generate(base,'input-preintro-config-global-bars-retained-count-screen-wide')
            self.assertTrue((base/'generated/source-object-plan.json').exists())
            pol=base/'bank/clock/base/policy.json';dom=base/'domain.json';bad=t/'invalid-art.zip'
            count=0
            with zipfile.ZipFile(base/'owned.zip') as z,zipfile.ZipFile(bad,'w') as out:
                for name in z.namelist():
                    data=z.read(name)
                    if name.lower().endswith('.sff'):
                        data=bytearray(data);_,sprites,off,header=struct.unpack_from('<IIII',data,16)
                        for _ in range(sprites):
                            nxt,size=struct.unpack_from('<II',data,off)
                            if size:
                                self.assertEqual(10,data[off+header]);data[off+header]=9;count+=1
                            off=nxt
                    out.writestr(name,data)
            self.assertGreater(count,0)
            before={f.relative_to(t) for f in t.rglob('*')}
            for archive in (base/'owned.zip',bad):
                m=run(archive,'lantern.def',pol,dom,[digest(archive),digest(pol),digest(dom)],'1')
                self.assertEqual(0,m['archiveDependencyGaps']);self.assertTrue(m['sourcePlanCandidate'])
                self.assertFalse(m['semanticSourceHasGaps']);self.assertIsNone(m['wholeCharacterHasGaps'])
                self.assertEqual('not-checked',m['assetClosure']);self.assertFalse(m['executableSidecarGenerated'])
            self.assertEqual(before,{f.relative_to(t) for f in t.rglob('*')})
            dest=t/'actual-resource-check'
            proc=subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(bad),'--def-file','lantern.def',
                '--source-domain',str(dom),'--policy',str(pol),'--fighter-id','WinnerAudit','--visual-id','visual',
                '--act-selection','1','--load-resources','--output',str(dest)],cwd=ROOT,
                env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},capture_output=True,text=True)
            self.assertTrue((dest/'import-report.json').exists(),proc.stdout+proc.stderr)
            rr=json.loads((dest/'import-report.json').read_text())
            self.assertTrue(any(g['field']=='resourceClosure' and 'PCX' in g['reason'] for g in rr['gaps']))
            self.assertFalse((dest/'source-object-plan.json').exists())
