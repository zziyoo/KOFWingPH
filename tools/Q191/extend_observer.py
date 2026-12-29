"""Extend the pinned Q182 observer for banks on postBody and raw reversal.
Work only in a private copy of the Q182 tool checkout, never its frozen tree.
The extension adds observations, not state-changing calls or new input routes.
"""
import hashlib,sys
from pathlib import Path
PIN='f45228132970528a838e730aa536f7f6ab06b53f07a5883f17e4c22544131391'

def extend(data):
    if hashlib.sha256(data).hexdigest()!=PIN:raise ValueError('Unverified Q182 observer')
    s=data.decode();old='if tag == "body" || tag == "end" {'
    if s.count(old)!=1:raise ValueError('Observer bank hook drift')
    s=s.replace(old,'if tag == "body" || tag == "postBody" || tag == "end" {')
    old='\tr["v12"], r["attr"]';new='\tif tag == "body" || tag == "postBody" { r["reversed"], r["roundState"] = c.moveReversed(), sys.roundState() }\n'+old
    if s.count(old)!=1:raise ValueError('Observer extra fields hook drift')
    return s.replace(old,new).encode()

if __name__=='__main__':
    source,dest=map(Path,sys.argv[1:]);data=extend(source.read_bytes())
    with dest.open('xb')as f:f.write(data)
    print(hashlib.sha256(data).hexdigest())
