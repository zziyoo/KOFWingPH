"""Run two headless instances of an already imported/built local test project.
Use a fixture project with generated silence and separate temporary profiles.
Only the loopback address is used; no outside contacts or public service.
Usage: python tests/Netplay/run_local_smoke.py [Godot] [project] [new-proof-dir] [redundant|reliable]
"""
import csv, json, os, pathlib, socket, subprocess, sys, time
if len(sys.argv) not in (4, 5):
    raise SystemExit(__doc__)
godot = str(pathlib.Path(sys.argv[1]).resolve())
root = pathlib.Path(sys.argv[2]).resolve()
proof = pathlib.Path(sys.argv[3]).resolve()
transport = sys.argv[4] if len(sys.argv)>4 else "redundant"
if transport not in ("redundant", "reliable"):
    raise ValueError("Unsupported transport")
proof.mkdir(parents=True,exist_ok=False)
with socket.socket(socket.AF_INET,socket.SOCK_DGRAM) as s:
    s.bind(('127.0.0.1',0)); port=s.getsockname()[1]
processes=[]
try:
    for i,role in enumerate(('host','join')):
        env=dict(os.environ,XDG_DATA_HOME=str(proof/f'data-{i}'),XDG_CONFIG_HOME=str(proof/f'config-{i}'),XDG_CACHE_HOME=str(proof/f'cache-{i}'))
        cmd=[godot,'--headless','--path',str(root),'--max-fps','60','--','--netplay','--net-auto','--net-witness','--net-no-shots',f'--net-role={role}','--net-ip=127.0.0.1',f'--net-port={port}',f'--net-transport={transport}','--net-delay=2','--net-window=8','--net-matches=1',f'--net-form={i}',f'--net-proof={proof}']
        log=open(proof/f'{role}.log','w')
        p=subprocess.Popen(cmd,env=env,stdout=log,stderr=subprocess.STDOUT)
        processes.append((p,log)); time.sleep(1.5)
    deadline=time.monotonic()+480
    while time.monotonic()<deadline and any(p.poll() is None for p,_ in processes):
        if any(p.poll() not in (None,0) for p,_ in processes): break
        time.sleep(1)
    codes=[p.poll() for p,_ in processes]
    print('peer exit codes',codes,flush=True)
    if codes != [0,0]: raise RuntimeError('Peer run did not complete')
    reports=[json.loads((proof/f'p{i}'/'report.json').read_text()) for i in (1,2)]
    ledgers=[list(csv.DictReader((proof/f'p{i}'/'frames.csv').open())) for i in (1,2)]
    assert all(r['snapshotProtocol']==3 and r['wireVersion']==3 and r['confirmed']>0 and len(r['rounds'])>=2 for r in reports)
    assert ledgers[0]==ledgers[1] and len(ledgers[0])==reports[0]['confirmed']==reports[1]['confirmed']
    assert len(reports[0]['rounds'])==len(reports[1]['rounds'])
    for left, right in zip(reports[0]["rounds"], reports[1]["rounds"]):
        for key in ("match", "round", "verified", "reliable", "hash", "P1Wins", "P2Wins", "reason", "events"):
            assert left[key] == right[key], key
        assert left["verified"] == left["reliable"]
    print('verified equal inputs, hashes, events:',len(ledgers[0]),'rounds',len(reports[0]['rounds']),flush=True)
    print('snapshot protocol',reports[0]['snapshotProtocol'],'transport',reports[0]['transport'],flush=True)
    print('peer round receipts',json.dumps([r['rounds'] for r in reports],ensure_ascii=False),flush=True)
finally:
    for p,log in processes:
        if p.poll() is None: p.terminate(); p.wait(timeout=10)
        log.close()
