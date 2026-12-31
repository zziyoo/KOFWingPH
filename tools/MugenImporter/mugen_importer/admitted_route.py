"""Compile explicitly certified source-route packages without publishing assets.

The profile registry limits executable proof to known source/engine products;
unsupported archives remain eligible for the normal importer inventory only.
"""
from argparse import ArgumentParser
from hashlib import sha256
from importlib.util import spec_from_file_location, module_from_spec
from pathlib import Path
from tempfile import TemporaryDirectory
import json
import sys

from . import mixed_route

ROOT=Path(__file__).resolve().parents[3]
TOOLS=ROOT/'tools'
PROFILE='power-charge-chain'
ARCHIVE='299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
ENGINE='5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0'
PRODUCTS={
    'chain.json':'c0baf84e56cc897328c35771fa916ec3d6751ac3fc2655eedaa562717fa4b982',
    'launchpair.json':'f73c4dc58a59aeabcf3d02dfaaab0d280794acbd31a25f3b3099bed9db3ac11f',
    'pair.json':'3eccac0959d15aa2b23da8408a5df176602cf7d72cc13b6513dad64f44dde242',
    'contact.json':'5d9ea3e20d9666a416ee9d8d95613a0c9a4c605b490bf65529d83465679b7295',
    'gate.json':'962518a393e54270ff91174465bd912aa28bfdb99382192764e50356ff7d7d74',
    'wake.json':'8d6179056b33dfc83c6d545c8e61a5d4fbfdea74f5666d09b0642b80ae6e0240',
    'body.json':'55268b99c8c5bfb85154bc4bc3948e66419d6cd79c4853095b10b38972941d77',
}

def _need(ok, reason):
    if not ok:
        raise ValueError(reason)

def _load(label, path):
    spec=spec_from_file_location(label,path)
    _need(spec is not None and spec.loader is not None,'missing source compiler')
    module=module_from_spec(spec)
    spec.loader.exec_module(module)
    return module

def _power_charge(archive, engine):
    # Bind the already verified source compilers, not hand-authored product JSON.
    launch=_load('_route_launch_compiler',TOOLS/'Q282/launch_pair.py')
    pair=_load('_route_borrowed_pair_compiler',TOOLS/'Q277/product.py')
    gate=_load('_route_contact_gate_compiler',TOOLS/'Q278/contact_gate.py')
    wake=_load('_route_wake_compiler',TOOLS/'Q278/product.py')
    bank=launch.load(archive,engine)
    serialize=launch.canonical
    _need(bank.archive==ARCHIVE,'source archive identity changed during compile')
    body=serialize(pair.compile_body(bank,bank,5620))
    binding=serialize(pair.contact_binding(bank,bank,1552,5620))
    pair_bytes=serialize(pair.product(bank,engine,1552,5620,0,10,2,1))
    chain=serialize(launch.chain_product(bank,engine,[1550,1551,1552],5620))
    launch_bytes=serialize(launch.build(bank,engine,archive))
    gate_bytes=serialize(gate.gate(bank,engine,pair_bytes,1552,5620,[(0,0),(5050,5050)]))
    wake_bytes=serialize(wake.common(bank,engine,pair_bytes,True,5120,0,0,0,5110))
    return dict(zip(PRODUCTS,(chain,launch_bytes,pair_bytes,binding,gate_bytes,wake_bytes,body),strict=True))

REGISTRY={PROFILE:(ARCHIVE,_power_charge,PRODUCTS)}
PAIR_REGISTRY={mixed_route.PROFILE:((mixed_route.ISSUER,mixed_route.RECEIVER),mixed_route.compile_products,mixed_route.PRODUCTS)}

def archive_digest(archive,*,max_bytes=128*1024*1024):
    archive=Path(archive).resolve()
    _need(archive.is_file() and archive.stat().st_size<=max_bytes,'invalid authorized archive')
    digest=sha256()
    with archive.open('rb') as f:
        for chunk in iter(lambda:f.read(1024*1024),b''):
            digest.update(chunk)
    return digest.hexdigest()

def matching_profiles(digest,receiver_digest=None):
    if receiver_digest is not None:
        return sorted(name for name,(identity,_,_) in PAIR_REGISTRY.items() if identity==(digest,receiver_digest))
    return sorted(name for name,(identity,_,_) in REGISTRY.items() if identity==digest)


def compile_route(archive,engine,output,profile,*,receiver_archive=None):
    archive=Path(archive).resolve();engine=Path(engine).resolve();output=Path(output).resolve()
    _need(not output.is_relative_to(ROOT) and not output.exists(),'private new output directory required')
    digest=archive_digest(archive)
    receiver=Path(receiver_archive).resolve() if receiver_archive is not None else None
    receiver_digest=archive_digest(receiver) if receiver is not None else None
    if profile=='auto':
        matches=matching_profiles(digest,receiver_digest)
        _need(len(matches)==1,'auto selection requires exactly one certified source route; use the whole-character diagnosis')
        profile=matches[0]
    registry=PAIR_REGISTRY if receiver is not None else REGISTRY
    _need(profile in registry,'unsupported admitted route profile for this source count')
    expected,compile_products,pins=registry[profile]
    actual=(digest,receiver_digest) if receiver is not None else digest
    _need(actual==expected,'archive identities not admitted for this route; use ordinary source inventory')
    previous_path=sys.path[:]
    try:
        products=compile_products(archive,receiver,engine) if receiver is not None else compile_products(archive,engine)
    finally:
        sys.path[:]=previous_path
    _need(set(products)==set(pins),'incomplete route products')
    for name,raw in products.items():
        _need(sha256(raw).hexdigest()==pins[name],'unproved source product '+name)
    manifest=dict(schema='source-admitted-route-v1',profile=profile,archive=expected,engine=ENGINE,
        products=pins,wholeRole=False,formalRoster=False,
        scope='human-mode2-versus-quiet-mode0; fixed-stage; normal-vars; neutral-recovery')
    if receiver is not None:
        manifest.pop('archive')
        manifest.update(schema='source-admitted-route-v2',archives=dict(issuer=expected[0],receiver=expected[1]),
            host='mixed-owned-battle',scope='bounded-zero-krizalid-ground-contact-living-return; fixed-stage; physical-seat-mirror')
    raw=json.dumps(manifest,ensure_ascii=True,sort_keys=True,separators=(',',':')).encode('utf-8')
    output.parent.mkdir(parents=True,exist_ok=True)
    with TemporaryDirectory(prefix='.route-',dir=output.parent) as temp:
        stage=Path(temp)/'package';stage.mkdir(mode=0o700)
        for name,product in products.items():
            (stage/name).write_bytes(product)
        (stage/'manifest.json').write_bytes(raw)
        _need(not output.exists(),'output already exists')
        stage.rename(output)
    return sha256(raw).hexdigest()

def main():
    parser=ArgumentParser(description=__doc__)
    parser.add_argument('zip_path',type=Path)
    parser.add_argument('output',type=Path)
    parser.add_argument('--admitted-route',choices=['auto',*sorted(REGISTRY),*sorted(PAIR_REGISTRY)],required=True)
    parser.add_argument('--engine',type=Path,required=True)
    parser.add_argument('--receiver-archive',type=Path,help='explicit second semantic owner; physical seat may differ')
    a=parser.parse_args()
    try:
        digest=compile_route(a.zip_path,a.engine,a.output,a.admitted_route,receiver_archive=a.receiver_archive)
    except (ValueError,KeyError,OSError) as error:
        parser.exit(1,'Admitted route refused: '+str(error)+'\n')
    selected=json.loads((a.output/'manifest.json').read_bytes())['profile']
    print('Admitted route package',selected,digest,'wholeRole=false')
