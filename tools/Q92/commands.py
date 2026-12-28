"""Bind isolated physical buttons to ordered ground CMD sites in the private owners."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT/'tools/Q80'))
from jump import ENGINE, PACKS, archive_inputs, build_ir, encode, expr, require
from mixed_opening import PEER


def compile_keys(ir, member):
    buttons = {}
    for row in ir['commands']:
        fields = dict(row['entries'])
        token = fields['command']
        name = fields['name'].strip('"')
        if not re.fullmatch(r'[abxyD]|/\$[abxyD]|/\$D,[abxy]', token):
            continue
        require(row['file']==member and len(row['entries'])==3 and fields['time']=='1' and
                name not in buttons, 'ambiguous single press')
        buttons[name] = dict(line=row['line'], token=token)
    for key in 'xyab':
        require(buttons[key]['token']==key and sum(b['token']=='/$'+key for b in buttons.values())==1,
                'missing physical button or hold')
    require(buttons['holddown']['token']=='/$D','missing crouch command')
    return buttons


def compile_entry(row):
    all_terms, groups = [], {}
    for name, value in row['entries']:
        if name in ('type','value'):
            continue
        if name=='triggerall':
            all_terms.append(expr(value))
        else:
            require(re.fullmatch(r'trigger[1-9][0-9]*', name), 'unlinked transfer modifier')
            groups.setdefault(int(name[7:]), []).append(expr(value))
    require(groups and list(groups)==list(range(1,len(groups)+1)), 'gapped command alternatives')
    return dict(line=row['line'], target=int(dict(row['entries'])['value']),
                all=all_terms, groups=list(groups.values()))


def owner(path, engine, digest):
    source, air, missing, prov = archive_inputs(path, ikemen_root=engine) if digest==PEER else archive_inputs(path)
    require(not missing and prov['zipSha256']==digest, 'incomplete source')
    ir = build_ir(source,air)
    member = ir['sourceInfo']['commandMember']
    minus, = [s for s in ir['states'] if s['number']==-1]
    require(minus['file']==member and
            not any(r['title'] in ('remap','defaults') and r['file']==member for r in ir['otherSections']),
            'unverified command owner')
    entries = []
    sites = minus['controllers']
    for index, c in enumerate(sites):
        fields = dict(c['entries'])
        if c['type']!='changestate' or not re.fullmatch(r'(2[0-4]|4[0-4])[015]',fields.get('value','')):
            continue
        if not any(re.search(r'command\s*=\s*"[abxy]"',v,re.I) for k,v in c['entries'] if k=='triggerall'):
            continue
        require(c['file']==member and sum(k=='value' for k,v in c['entries'])==1, 'foreign command')
        # Other commands can have old parser diagnostics. Never admit a
        # diagnostic within the selected command, including trigger groups.
        end = sites[index+1]['line'] if index+1 < len(sites) else sys.maxsize
        require(not any(i['file']==member and c['line']<=i['line']<end for i in ir['parseIssues']),
                'unparsed attack command')
        entries.append(compile_entry(c))
    # Keep unsupported alternatives in the ordered inventory. A nearer
    # unlinked choice may never fall through to a linked far normal.
    require(len(entries)==12 and len(set(c['target'] for c in entries))==12,
            'incomplete ground command inventory')
    return dict(archive=digest, cmd=ir['sourceFiles'][member], keys=compile_keys(ir,member), entries=entries)


def compile_commands(archives, engine):
    for member, digest in ENGINE.items():
        require(sha256((engine/member).read_bytes()).hexdigest()==digest, 'unverified engine')
    sides=[]
    for digest in (PACKS['CloneZero2000'],PEER):
        path, = [p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest()==digest]
        sides.append(owner(path, engine, digest))
    return dict(scope='ground-button-entries-v1', owners=sides, dependencyClosed=False, finalLinked=False)


if __name__=='__main__':
    parser=ArgumentParser(description=__doc__)
    for key in ('archives', 'engine', 'out'):
        parser.add_argument('--'+key,type=Path,required=True)
    args=parser.parse_args()
    require(not args.out.resolve().is_relative_to(ROOT), 'use a private path outside the checkout')
    wire=encode(compile_commands(args.archives,args.engine))
    args.out.parent.mkdir(parents=True, exist_ok=True)
    with args.out.open('xb') as out:
        out.write(wire)
    print('commands', sha256(wire).hexdigest())
