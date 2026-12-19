"""Build an original multi-phase source archive through the single whole-character CLI."""
import argparse
import io
import json
import math
import os
from pathlib import Path
import struct
import subprocess
import sys
import wave
import zipfile
from component_acceptance import ROOT,FIX,sff
from winner_outro_acceptance import split_original_root_cmd

def snd():
    memory=io.BytesIO()
    with wave.open(memory,'wb') as w:
        w.setnchannels(1);w.setsampwidth(2);w.setframerate(22050)
        w.writeframes(b''.join(struct.pack('<h',int(2000*math.sin(2*math.pi*660*t/22050))) for t in range(1102)))
    sample=memory.getvalue();header=bytearray(24);header[:12]=b'ElecbyteSnd\0'
    struct.pack_into('<II',header,16,1,24)
    return bytes(header)+struct.pack('<IIii',0,len(sample),9,0)+sample

def generate(out,*,phase_exit=False,long_outro=False):
    out.mkdir(parents=True,exist_ok=False)
    source,cmd=split_original_root_cmd((ROOT/'tests/fixtures/r19-f31/winner.cns').read_text())
    if long_outro and not phase_exit:raise ValueError('extended content requires its explicit phase exit policy')
    if long_outro:source=source.replace('trigger1=time=12','trigger1=time=300')
    runtime=(ROOT/'tests/fixtures/r19-f35/runtime.cns').read_text()
    if phase_exit:
        runtime='[NewKOF.RoundExit.v1]\nnominalTicks=20\nmaximumTicks=380\nfadeTicks=4\nskipAfterTicks=12\n'+runtime
        runtime=runtime.replace('[State 761, released by real effect count and inherited variable]', '[State 761, defer fade during the source effect]\ntype=AssertSpecial\ntrigger1=time<7\nflag=roundnotover\n[State 761, protect the first effect ticks against skipping]\ntype=AssertSpecial\ntrigger1=time<5\nflag=roundnotskip\n[State 761, released by real effect count and inherited variable]')
    archive=out/'original-runtime.zip'
    with zipfile.ZipFile(archive,'x',compression=zipfile.ZIP_DEFLATED) as z:
        z.writestr('Owned/lantern.def',(FIX/'lantern.def').read_text()+'\nst=winner.cns\nst2=runtime.cns\nsound=owned.snd\n')
        z.writestr('Owned/lantern.cns',(FIX/'lantern.cns').read_text()+'\n'+cmd)
        z.writestr('Owned/winner.cns',source)
        z.writestr('Owned/runtime.cns',runtime)
        z.writestr('Owned/lantern.air','\n'.join((ROOT/p).read_text() for p in
            ['tests/fixtures/r19-f23/lantern.air','tests/fixtures/r19-f32/winner.air','tests/fixtures/r19-f35/runtime.air']))
        z.writestr('Owned/lantern.sff',sff());z.writestr('Owned/owned.snd',snd())
    policy=json.loads((FIX/'policy.json').read_text());policy['soundResources']={'9,0':'res://data/characters/owned-runtime/sounds/9-0.wav'}
    policy_path=out/'policy.json';policy_path.write_text(json.dumps(policy))
    dest=out/'generated'
    subprocess.run([sys.executable,'-m','mugen_importer.combat','--archive',str(archive),'--def-file','lantern.def',
        '--source-domain',str(FIX/'domain.json'),'--policy',str(policy_path),'--fighter-id','LanternPilot',
        '--visual-id','owned-runtime','--load-resources','--output',str(dest)],cwd=ROOT,
        env={**os.environ,'PYTHONPATH':str(ROOT/'tools/MugenImporter')},check=True)
    report=json.loads((dest/'import-report.json').read_text())
    assert not report['gaps'],report['gaps']
    assert all(c['finalLinked'] for c in report['objectComponents']['components'])
    return dest

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--out',type=Path,required=True)
    p.add_argument('--phase-exit',action='store_true');p.add_argument('--long-outro',action='store_true')
    a=p.parse_args();print(generate(a.out,phase_exit=a.phase_exit,long_outro=a.long_outro))
