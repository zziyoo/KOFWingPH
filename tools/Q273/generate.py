"""Recompute private bounded body products from caller-pinned original source."""
from argparse import ArgumentParser
from pathlib import Path
from hashlib import sha256
import sys
ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/Q272'))
from corpus import load,check_engine,canonical
from compile_body import compile_body

def main():
    p=ArgumentParser(description=__doc__)
    for n in ('issuer','receiver','engine','out'):p.add_argument('--'+n,type=Path,required=True)
    for n in ('issuer-sha','receiver-sha'):p.add_argument('--'+n,required=True)
    p.add_argument('--entry',type=int,required=True)
    p.add_argument('--prior',type=int,action='append',default=[])
    a=p.parse_args()
    if a.out.resolve().is_relative_to(ROOT):p.error('private output only')
    for archive,digest in ((a.issuer,a.issuer_sha),(a.receiver,a.receiver_sha)):
        if sha256(archive.read_bytes()).hexdigest()!=digest:raise ValueError('original archive identity mismatch')
    check_engine(a.engine)
    wire=canonical(compile_body(load(a.issuer,a.engine),load(a.receiver,a.engine),a.entry,a.prior))
    with a.out.open('xb') as f:f.write(wire)
    print(sha256(wire).hexdigest())
if __name__=='__main__':main()
