import argparse, json, tempfile, hashlib
from pathlib import Path
from dynamic_helper_ids import generate

def main():
    p=argparse.ArgumentParser()
    p.add_argument('--archives',type=Path,required=True);p.add_argument('--engine',type=Path,required=True)
    a=p.parse_args();one=generate(a.archives,a.engine);two=generate(a.archives,a.engine)
    assert one==two
    d=json.loads(one)
    assert len(d['sites'])==14 and len(d['bank']['values'])==5 and d['bank']['writes']==5
    assert all(len(r['candidates'])==5 for r in d['sites'])
    assert len({r['siteHash'] for r in d['sites']})==14
    assert not d['finalLinked'] and not d['triggerExecutionProven']
    with tempfile.TemporaryDirectory() as tmp:
        for where in (Path(tmp),a.archives):
            try:generate(where,Path(tmp))
            except ValueError:pass
            else:raise AssertionError('fake source inputs accepted')
    print('actual products exact; 14 selectors and two bad source inputs rejected; sha256',hashlib.sha256(one).hexdigest())
if __name__=='__main__':main()
