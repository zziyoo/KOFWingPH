"""Capture unittest outcomes without treating historical failures or skips as new passes."""
import argparse
import contextlib
import io
import json
import os
from pathlib import Path
import sys
import unittest

def main():
    p=argparse.ArgumentParser();p.add_argument('--root',type=Path,required=True);p.add_argument('--out',type=Path,required=True)
    a=p.parse_args();root=a.root.resolve();os.chdir(root)
    sys.path.insert(0,str(root/'tools/MugenImporter'));sys.path.insert(0,str(root/'tools/MugenImporter/tests'))
    os.environ['PYTHONPATH']=str(root/'tools/MugenImporter')
    suite=unittest.defaultTestLoader.discover(str(root/'tools/MugenImporter/tests'))
    log=io.StringIO()
    with contextlib.redirect_stdout(log),contextlib.redirect_stderr(log):
        result=unittest.TextTestRunner(stream=log,verbosity=1).run(suite)
    a.out.parent.mkdir(parents=True,exist_ok=True)
    a.out.with_suffix('.log').write_text(log.getvalue(),encoding='utf-8')
    body={'total':result.testsRun,'passed':result.testsRun-len(result.failures)-len(result.errors)-len(result.skipped),
          'failures':{test.id():text for test,text in result.failures+result.errors},'skips':{test.id():why for test,why in result.skipped}}
    a.out.write_text(json.dumps(body,indent=2),encoding='utf-8');print(json.dumps({k:v for k,v in body.items() if k not in ('failures','skips')}))

if __name__=='__main__':main()
