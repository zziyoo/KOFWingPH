"""Build an external WingPH roster index; never copies resources into the repo."""
import argparse, hashlib, json, re, struct
from pathlib import Path
PRODUCTS=('source-command-bank.json','source-ordered-selection.json',
          'source-ordered-negative.json','source-action-bank.json')
def need(ok,message):
    if not ok:raise ValueError(message)
def digest(data):return hashlib.sha256(data).hexdigest()
def file_bytes(root,path):
    path=path.resolve();need(path.is_relative_to(root),'asset outside imported data directory')
    need(path.is_file() and 0<path.stat().st_size<=64*1024*1024,'missing or oversized asset')
    return path.read_bytes()
def read(root,path):
    data=file_bytes(root,path);return data,json.loads(data)
def dimensions(data):
    need(len(data)>=24 and data[:8]==b'\x89PNG\r\n\x1a\n' and data[12:16]==b'IHDR','not a PNG atlas')
    w,h=struct.unpack('>II',data[16:24]);need(0<w<=8192 and 0<h<=8192,'invalid atlas size')
    return w,h
def build(root,entries):
    root=Path(root).resolve();roles=[];seen=set()
    need(isinstance(entries,list) and 0<len(entries)<=256,'invalid roster size')
    for role in entries:
        ident=role['id'];name=role['displayName'];zh=role['displayNameZh']
        need(isinstance(ident,str) and re.fullmatch(r'[a-z0-9][a-z0-9_-]{0,63}',ident) and ident not in seen,'invalid or duplicate roster ID')
        need(all(isinstance(x,str) and 0<len(x)<=80 and x.isprintable() for x in (name,zh)),'invalid display name')
        seen.add(ident)
        b=root/'banks'/ident;a=root/'art'/ident
        bm,bank=read(root,b/'source-unified-root.json');am,art=read(root,a/'manifest.json')
        need(bank['schema']=='source-unified-root-v1' and set(bank['products'])==set(PRODUCTS),'unsupported unified bank')
        for file in PRODUCTS:need(digest(file_bytes(root,b/file))==bank['products'][file],f'{ident}: bank product mismatch {file}')
        need(art['sources']['zip_sha256']==bank['archive'] and art['sources']['def_sha256']==bank['definitionSource'],f'{ident}: art belongs to different source')
        dims={};pages={}
        for s in art['sprites']:
            r=s.get('region')
            if r is None:continue
            index=r['page'];need(type(index) is int and 0<=index<=255,'invalid page index')
            if index not in dims:
                filename=f'atlas-{index:03d}.png';data=file_bytes(root,a/filename)
                dims[index]=dimensions(data);pages[filename]=digest(data)
            w,h=dims[index];x,y,sw,sh=(r[k] for k in ('x','y','w','h'))
            need(all(type(v) is int for v in (x,y,sw,sh)) and 0<=x and 0<=y and sw>0 and sh>0 and x+sw<=w and y+sh<=h,'sprite rectangle outside atlas')
        need(bool(pages),f'{ident}: no atlas pages')
        roles.append(dict(id=ident,displayName=name,displayNameZh=zh,archive=bank['archive'],
            definitionSource=bank['definitionSource'],bankManifestSha256=digest(bm),artManifestSha256=digest(am),
            atlases=dict(sorted(pages.items()))))
    return {'schema':'wingph-imported-roster-v1','characters':roles}
def supersede_catalog(current, prior_wire):
    """Bind a verified recompile to the exact earlier index, never override custom rosters."""
    prior=json.loads(prior_wire)
    need(prior.get('schema')==current.get('schema')=='wingph-imported-roster-v1','upgrade schema mismatch')
    def identity(role):return {k:v for k,v in role.items() if k!='bankManifestSha256'}
    need([identity(r) for r in current['characters']]==[identity(r) for r in prior['characters']],'upgrade source roster mismatch')
    older=prior.get('supersedesCatalogSha256',[])
    need(isinstance(older,list) and len(older)<32 and len(set(older))==len(older) and all(isinstance(x,str) and re.fullmatch('[0-9a-f]{64}',x) for x in older),'invalid prior upgrade chain')
    return dict(current,supersedesCatalogSha256=sorted(set([digest(prior_wire),*older])))
def main():
    p=argparse.ArgumentParser();p.add_argument('data',type=Path);p.add_argument('labels',type=Path);p.add_argument('--supersedes',type=Path)
    args=p.parse_args();root=args.data.resolve();labels=json.loads(args.labels.read_text(encoding='utf-8'))
    output=build(root,labels)
    if args.supersedes:output=supersede_catalog(output,args.supersedes.read_bytes())
    tmp=root/'imported-roster.json.tmp';tmp.write_text(json.dumps(output,ensure_ascii=False,indent=2)+'\n',encoding='utf-8');tmp.replace(root/'imported-roster.json')
if __name__=='__main__':main()
