"""Link repeated grounded HitDef sites to their own CMD entries, AIR and defenders.

Consumes only original source and authenticated, non-observational products.
The resulting JSON contains private source material. Keep it outside the tree.
"""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path
import json
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / 'tools' / name) for name in ('Q92', 'MugenImporter')]
import normals as base
from mugen_importer.ground_body_product import compile_bank, encode, require

PINS = {
    'commands': 'c4d234dcf5fb1db7b381ab73d35c27bcbc3e6aed8a5ef57887e763f69fe877df',
    'normals': '0e96fc4ac9b730f6c6b04b4d9a5fddd7d11a202c356c98781b5d874b489756e2',
    'crouch': 'c9ede99137a577c72cb0956e2ac3502b191582df6637e73ff446ac49fd6290fb',
}
SOURCE = '9c7ad3c08dab83ac0fa0938d1af56054ef44266b8253fbad945bebdd7521365c'
SESSION = 'd10bafe30ec0e62efb607848a42fdc7aab702fcb1d1a94752d151f9419db2cbc'
ROOT_BANK = '2f5610133a1d2c04889b7d1be5a9225ac9f9b3fc21c7ff8cfb20cb373d1b0f9a'


def product(folder, name, digest=None):
    raw = (folder / (name + '.json')).read_bytes()
    require(sha256(raw).hexdigest() == (digest or PINS[name]), 'ground link mismatch: ' + name)
    return json.loads(raw)


def unresolved_routes(commands, bank, contact):
    """Subtract linked bodies in the current archive's namespace only."""
    owner = commands['archive']
    require(owner == bank['resources']['archiveSha256'] == contact['archiveSha256'],
            'command and body owners disagree')
    routes = [r['target'] for r in commands['entries']]
    linked = [r['state'] for r in contact['normals']] + [r['state'] for r in bank['bodies']]
    require(len(set(routes)) == len(routes) and len(set(linked)) == len(linked)
            and set(linked) <= set(routes), 'ambiguous or missing ground route')
    return [n for n in routes if n not in linked]


def load(archives, engine, owner, expected, carrier=None):
    archive, = [p for p in archives.glob('*.zip') if sha256(p.read_bytes()).hexdigest() == expected]
    src, air, missing, prov = base.archive_inputs(archive, ikemen_root=engine)
    require(not missing and prov['zipSha256'] == expected and
            sha256(src.sprite_source[1]).hexdigest() == owner['resources']['spriteSha256'],
            'unresolved animation or archive')
    ir = base.build_ir(src, air)
    size, = [dict(s['entries']) for s in ir['otherSections']
             if s['file'] == prov['dependencies']['cns'] and s['title'] == 'size']
    # Native defaults from the pinned char.go. Width.value adds to both
    # widthPlayer and widthEdge. Only symmetric ground separation is linked.
    require(float(size['xscale']) == float(size['yscale']) == 1 and
            int(size['ground.front']) == owner['constants']['front'] and int(size['height']) > 0 and
            'weight' not in size and 'pushfactor' not in size, 'unsupported size or push defaults')
    if carrier:
        require(all(carrier[side] == int(size['ground.' + side]) for side in ('front', 'back')),
                'unverified receiver margins')
    return ir, src, dict(archive=expected, front=int(size['ground.front']), height=int(size['height']),
                         weight=100, pushFactor=1)


def link(ir, source, entry, sprites, known_sparks):
    state = source['state']
    body, = [r for r in ir['states'] if r['number'] == state]
    require(body['entries'] and source['header'] == dict(body['entries']) and
            len(body['entries']) == len(source['header']) and source['header']['type'] == 'S',
            'ambiguous or unsupported attack header')
    track = base._track(ir, sprites, int(source['header']['anim']))
    require(track['durations'] == source['durations'], 'AIR clock mismatch')
    sounds, sparks, controllers = set(), set(), []
    for site, compiled in zip(body['controllers'], source['controllers'], strict=True):
        kind = compiled['kind']
        require(kind == site['type'] and site['file'] == body['file'] and
                len(compiled['groups']) == 1 and compiled['site'] == len(controllers), 'controller order')
        if kind in ('width', 'hitby'):
            effect = compiled['payload']
            if kind == 'width':
                require(effect['value'][1] == 0 and 0 < effect['value'][0] <= 32, 'unsupported Width')
            else:
                require(effect == dict(value='SCA', time=1), 'unsupported HitBy')
            row = dict(kind=kind, line=site['line'], effect=effect, all=compiled['all'], group=compiled['groups'][0])
        else:
            require(kind in ('hitdef', 'changestate'), 'unlinked state effect')
            row = base._controller(site, sounds, sparks, False)
            require(row['all'] == compiled['all'] and row['group'] == compiled['groups'][0], 'trigger mismatch')
            if kind == 'hitdef':
                require(row['effect']['attr'] == 's,na' and row['effect']['guardflag'] == 'ma',
                        'unlinked attribute or guard posture')
        controllers.append(row)
    require(sparks <= known_sparks and [r['line'] for r in controllers] ==
            sorted({r['line'] for r in controllers}), 'unbound spark or ambiguous controller')
    return dict(state=state, header=source['header'], entryLine=entry['line'],
                controllers=controllers, track=track), sounds


def generate(archives, engine, products):
    normal, commands = product(products, 'normals'), product(products, 'commands')
    defense = product(products, 'crouch')
    root = product(products, 'root', ROOT_BANK)
    contact = product(products, 'session', SESSION)['contact']
    remaining = {key: unresolved_routes(cmd, normal[key], contact[key])
                 for key, cmd in zip(('owned', 'peer'), commands['owners'], strict=True)}
    _, _, owned = load(archives, None, normal['owned'], base.PACKS['CloneZero2000'], root['carrier'])
    ir, src, peer = load(archives, engine, normal['peer'], base.PEER)
    # Keep source -1 order. The pinned Q122 bank covers the peer's remaining
    # roots. The single trip still needs a different receiver contract.
    bank = compile_bank(ir, peer['archive'], remaining['peer'], engine, engine / 'data/common.const')
    require(sha256(bank).hexdigest() == SOURCE, 'changed controller inventory')
    doc = json.loads(bank)
    cmd = commands['owners'][1]
    require(cmd['archive'] == peer['archive'] and
            defense['owned']['resources']['archiveSha256'] == owned['archive'], 'foreign host library')
    sprites = base.Counter((s.group, s.image) for s in base.read_sff(src.sprite_source[1]))
    known = {s['action'] for s in normal['peer']['sparks']}
    moves = []
    for source in doc['bodies']:
        if sum(r['kind'] == 'hitdef' for r in source['controllers']) < 2:
            continue
        state = source['state']
        route, = [r for r in cmd['entries'] if r['target'] == state]
        target, = [r for r in doc['routes'] if r['target'] == state]
        require((route['all'], route['groups']) == (target['all'], target['groups']), 'CMD binding')
        move, sounds = link(ir, source, route, sprites, known)
        require(sounds <= set(map(tuple, normal["peer"]["resources"]["sounds"])), "unbound source sound")
        moves.append(move)
    require(moves, 'no repeated activation to link')
    for key, unresolved in remaining.items():
        added = {move['state'] for move in moves} if key == 'peer' else set()
        print(key, 'unresolved command targets', [n for n in unresolved if n not in added])
    return encode(dict(format=1, authority=PINS, bank=SOURCE, owned=owned, peer=peer, moves=moves,
                       dependencyClosed=False, finalLinked=False))


if __name__ == '__main__':
    p = ArgumentParser()
    for key in ('archives', 'engine', 'products', 'out'):
        p.add_argument('--' + key, type=Path, required=True)
    args = p.parse_args()
    require(not args.out.resolve().is_relative_to(ROOT), 'private output required')
    wire = generate(args.archives, args.engine, args.products)
    with args.out.open('xb') as file:
        file.write(wire)
    print('exchange', sha256(wire).hexdigest(), len(wire))
