"""Collect completed delivery evidence and portable diagnostic logs without changing verdicts."""
import argparse
from collections import Counter
import gzip
import hashlib
import json
from pathlib import Path
import re
import xml.etree.ElementTree as ET

ROOT=Path(__file__).resolve().parents[2]
BASE=ROOT/'docs/mvp-e/e5/r11'


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--collect-logs',action='store_true')
    options=parser.parse_args()
    index={'runtime_source_commit':'7435c64019b30be24760434ef10a0593047d459a',
           'package':json.loads((BASE/'package-fingerprint.json').read_text(encoding='utf-8')),
           'debug_build':json.loads((BASE/'candidate-build.json').read_text(encoding='utf-8')),'results':{}}
    names=('delivery-final-geyser','delivery-final-buster','delivery-final-high-angle','delivery-final-camera',
           'delivery-final-stages','delivery-final-matches','delivery-final-cancel','delivery-final-mirror-key',
           'delivery-practice','delivery-realtime','delivery-supplement-geyser','delivery-supplement-high-angle')
    for name in names:
        path=BASE/f'{name}-results.json'
        if not path.exists():index['results'][name]={'state':'not collected'};continue
        data=json.loads(path.read_text(encoding='utf-8'))
        index['results'][name]={'cases':len(data),'statuses':dict(Counter(row.get('status','checked') for row in data)),
                                'file_sha256':hashlib.sha256(path.read_bytes()).hexdigest()}
    for name in ('frozen-results-delivery-lock.json','delivery-visuals-research-visuals.json',
                 'delivery-final-high-angle-reviewed-results.json','final-data-change-audit.json','delivery-measured-trajectories.json'):
        path=BASE/name
        if path.exists():index['results'][name]={'file_sha256':hashlib.sha256(path.read_bytes()).hexdigest(),
                                               'data':json.loads(path.read_text(encoding='utf-8'))}
    trx=ROOT/'tests/BattleCore.Tests/TestResults/r11-delivery-final.trx'
    ns={'t':'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'}
    counters=ET.parse(trx).find('.//t:ResultSummary/t:Counters',ns)
    index['csharp']={'counters':counters.attrib,'trx_sha256':hashlib.sha256(trx.read_bytes()).hexdigest()}
    py=ROOT/'local-mugen/r11-delivery-final-python.log'
    text=py.read_text(encoding='utf-8-sig')
    assert re.search(r'Ran 141 tests',text) and re.search(r'^OK$',text,re.M)
    index['python']={'passed':141,'log_sha256':hashlib.sha256(py.read_bytes()).hexdigest()}
    index['unexecuted_or_manual']=['Stage29/31 fixed-source mirror archives missing; user confirmed no backup',
        'Wing current-window complete dynamic command and Buster motion matrix',
        'complete OS physical-key timing matrix','human explosion-volume listening confirmation']
    index['performance_limitation']='Final strict60 Buster contains one51FPS sample and0 logic-backlog warnings. Preserve FAILED verdict; earlier preloading-build4/4 pass does not replace it.'
    if options.collect_logs:
        files=set()
        for pattern in ('r11-delivery-*.log','r11-preload-final-*.log','r11-texture-audit-baseline-*.log',
                        'r11-realtime-final-resume-*.log'):
            files.update((ROOT/'local-mugen').glob(pattern))
        files.add(trx)
        logs=BASE/'portable-logs';logs.mkdir(exist_ok=True)
        manifest=[]
        for path in sorted(files):
            raw=path.read_bytes();target=logs/(path.name+'.gz')
            compressed=gzip.compress(raw,compresslevel=9,mtime=0)
            target.write_bytes(compressed)
            manifest.append({'source':str(path.relative_to(ROOT)),'file':str(target.relative_to(BASE)),
                'uncompressed_bytes':len(raw),'sha256':hashlib.sha256(raw).hexdigest(),
                'gzip_sha256':hashlib.sha256(compressed).hexdigest()})
        (BASE/'portable-logs.json').write_text(json.dumps(manifest,indent=2)+'\n',encoding='utf-8')
        index['portable_logs']={'count':len(manifest),'raw_bytes':sum(m['uncompressed_bytes'] for m in manifest)}
    (BASE/'delivery-evidence-index.json').write_text(json.dumps(index,indent=2)+'\n',encoding='utf-8')
    print(json.dumps({key:value.get('statuses',value.get('state')) for key,value in index['results'].items()
                     if key in names},indent=2))


if __name__=='__main__':main()
