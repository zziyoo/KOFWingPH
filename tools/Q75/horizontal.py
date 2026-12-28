"""Classify the actual Rugal CMD for one human, horizontal-only input."""
import argparse,re,sys
from pathlib import Path
from hashlib import sha256
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Q71'))
from global_prefix import ARCHIVE,archive_inputs,build_ir,encode,require
def generate(archives):
    src=next(p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==ARCHIVE)
    s,a,_,_=archive_inputs(src);ir=build_ir(s,a)
    rows=[]
    for row in ir['commands']:
        d=dict(row['entries']);name=d['name'].strip('"')
        parts=tuple(p.strip() for p in d['command'].split(','))
        require(row['file']==ir['sourceInfo']['commandMember'] and len(d)==len(row['entries']) and set(d)<={'name','command','time','buffer.time'},'source command')
        require(all(re.fullmatch(r'[/~$]*[FBUD]{1,2}|[/~$]*[abcxyzs](?:\+[abcxyzs])*',p) for p in parts),'unsupported command token')
        if any('~' not in p and re.search('[abcxyzs]',p) for p in parts):role='button'
        elif any('~' not in p and re.search('[UD]',p) for p in parts):role='vertical'
        elif len(parts)>=18 and len(set(parts))==1 and parts[0] in ('F','B') and d.get('time')=='0':role='repeated-ai'
        else:
            role,time={('/$F',):('holdfwd',1),('/$B',):('holdback',1),('F',):('fwd',1),('B',):('back',1),('F','F'):('FF',10),('B','B'):('BB',10)}.get(parts,(None,None))
            require(role==name and d.get('time')==str(time) and d.get('buffer.time','1')=='1','unproved horizontal route')
        rows.append(dict(name=name,role=role,line=row['line'],time=d.get('time')))
    require(all(sum(x['role']==role for x in rows)==1 for role in ('holdfwd','holdback','fwd','back','FF','BB')),'horizontal coverage')
    return encode(dict(format=1,ownerArchive=ARCHIVE,commandSha256=ir['sourceFiles'][ir['sourceInfo']['commandMember']],commands=rows))
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--archives',type=Path,required=True);p.add_argument('--out',type=Path,required=True);a=p.parse_args();b=generate(a.archives);a.out.write_bytes(b);print(len(b),sha256(b).hexdigest())
