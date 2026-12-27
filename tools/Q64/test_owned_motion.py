"""Private-original acceptance; never write original documents to the repo."""
import argparse,copy,sys
from hashlib import sha256
from pathlib import Path
from owned_motion import PACKS,compile_owned,archive_inputs
def main():
 p=argparse.ArgumentParser();p.add_argument('--archives',type=Path,required=True);p.add_argument('--engine',type=Path,required=True);a=p.parse_args()
 count=0;rejects=0
 for name,h in PACKS.items():
  source=next(f for f in a.archives.glob('*.zip') if sha256(f.read_bytes()).hexdigest()==h)
  s,air,gaps,prov=archive_inputs(source);assert not gaps
  first=compile_owned(s,air,prov,a.engine)
  assert first==compile_owned(s,air,prov,a.engine)
  assert not first['dependencyClosed'] and not first['finalLinked']
  assert [r['state'] for r in first['states']]==[0,20]
  assert first['ownerFile']==prov['dependencies']['stcommon'];count+=1
  bad=copy.deepcopy(prov);bad['dependencies']['stcommon']=prov['dependencies']['cmd']
  try:compile_owned(s,air,bad,a.engine)
  except ValueError:rejects+=1
  else:raise AssertionError('wrong source owner accepted')
 assert count==3 and rejects==3
 print(f'{count} original products regenerated exactly; {rejects} wrong owner rejections')
if __name__=='__main__':main()
