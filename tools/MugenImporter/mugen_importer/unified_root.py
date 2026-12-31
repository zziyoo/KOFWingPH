"""Bind four private legacy root products to one selected DEF, not a roster."""
from hashlib import sha256
import json,re
from .command_bank import ENGINE,need

NAMES=('source-command-bank.json','source-ordered-selection.json','source-ordered-negative.json','source-action-bank.json')
SCHEMAS=('source-command-bank-v1','source-ordered-selection-v1','source-ordered-negative-v1','source-action-bank-v1')

def compile_manifest(command,selection,negative,action,provenance,*,root_identity=None):
    wires=(command,selection,negative,action)
    docs=[json.loads(w) for w in wires]
    hashes={name:sha256(w).hexdigest() for name,w in zip(NAMES,wires)}
    archive=provenance['zipSha256'];definition=provenance['definition'];defsha=provenance['definitionSha256'];cmd=docs[0]['commandSource']
    need(all(isinstance(x,str) and re.fullmatch(r'[0-9a-f]{64}',x) for x in (archive,defsha,cmd)) and isinstance(definition,str) and bool(definition), 'invalid unified source identity')
    need(all(d.get('schema')==schema and d.get('engine')==ENGINE and d.get('archive')==archive for d,schema in zip(docs,SCHEMAS)), 'different root archive or engine')
    s,n,a=docs[1:]
    need(s['source']==cmd and n['commandSource']==cmd and a['commandSource']==cmd and s['commandBank']==hashes[NAMES[0]] and n['commandBank']==hashes[NAMES[0]], 'unbound root command products')
    need(a['definition']==definition and a['definitionSource']==defsha, 'different selected DEF owner')
    manifest=dict(schema='source-unified-root-v1',engine=ENGINE,archive=archive,definition=definition,definitionSource=defsha,commandSource=cmd,products=hashes,scope='ordered-root-only',battleAdmitted=False)
    if root_identity is not None:
        from .source_root_identity import valid_text
        need(isinstance(root_identity,dict) and set(root_identity)=={'name','authorName'} and all(valid_text(x) for x in root_identity.values()),'unproved unified DEF root labels')
        manifest['rootIdentity']=dict(root_identity)
    return manifest
