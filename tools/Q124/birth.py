"""Compile an explicit first-round root palette against the same owner as 0/20."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT/'tools/Q64'), str(ROOT/'tools/Q66'), str(ROOT/'tools/R19E')]
from owned_motion import PACKS, archive_inputs, compile_owned, q65_bytes, require
from mugen_importer.act_selection import sff_v1_base_slots
from mugen_importer.combat import compile_character
from mugen_importer.pcx import read_act
from mugen_importer.sff import read_sff

# These are tested source selections, not additional global or input permissions.
REQUESTS = {'Terry98': {1: '1', 2: '2', 4: 'def-default', 12: '12'},
            'CloneZero2000': {1: '1', 2: '2', 7: 'def-default', 12: '12'}}


def wire(data):
    return json.dumps(data, sort_keys=True, separators=(',', ':')).encode()


def digest(data):
    return sha256(data).hexdigest()


def selection(source, air):
    """First-round SFFv1 RemapPal(1,1 -> 1,PalNo). No shared Helper proof."""
    selected = source.act_selection
    corpus = getattr(source, '_birth_inputs', None)
    require(corpus and selected is source._archive_act and source.sprite_source is source._archive_sprite and
            corpus == (tuple(source.items()), air, json.dumps(source.source_info, sort_keys=True)),
            'missing or substituted birth inputs')
    require(source.sprite_source and source.sprite_source[0], 'missing or ambiguous SFF')
    data = source.sprite_source[1]
    sprites = read_sff(data)
    # char.go remaps both key sprites independently. They need not share one
    # physical bank. This says nothing about any other sprite or an ownpal copy.
    sff_v1_base_slots(sprites)
    keys = [(s.group, s.image) for s in sprites]
    require(keys.count((0, 0)) == 1 and keys.count((9000, 0)) <= 1, 'ambiguous root palette keys')
    table = read_act(selected.contents)
    rgba = b''.join(table[i:i+3] + bytes([255 if i else 0]) for i in range(0, 768, 3))
    return dict(slot=selected.slot, actSha256=digest(selected.contents),
                sffSha256=digest(data), rgbaSha256=digest(rgba))


def document(owner, archive, definition, palette, plan=None):
    return wire(dict(scope='owned-root-birth-v1', owner=owner, archiveSha256=archive,
                     definitionSha256=definition, **palette, localPlanSha256=plan,
                     dependencyClosed=False, finalLinked=False))


def historical():
    """Public Q7 evidence for verification only. Never used as archive input."""
    evidence = json.loads((ROOT/'docs/integration-q7/native.json').read_bytes())
    return {int(key): document('Terry98', evidence['archive'], evidence['definition'],
            dict(slot=int(key), actSha256=p['act'], sffSha256=p['sff'], rgbaSha256=p['table']), p['program'])
            for key, p in evidence['paletteSlots'].items()}


def current_policy(owner):
    # The old matrix also reads C2 for a historical comparison. The current
    # policy has its own full digest and is available in a shallow checkout.
    import batch_blocker_matrix as matrix
    policy = matrix.read('tests/fixtures/generic-import/policy.json')
    native = matrix.read('tools/R19D/native-combat-policy.json')
    native.pop('note')
    policy.update(native)
    binding = matrix.read('tools/'+matrix.PROFILES[owner]+'.binding.json')
    for key in ('moves', 'moveSounds', 'effects'):
        binding.pop(key, None)
    policy['binding'] = binding
    require(matrix.config_sha(policy) == matrix.Q_POLICIES[owner], 'current Q7 policy drift')
    return policy


def local_objects(owner, source, air, palette):
    """Regenerate the existing Q7 local programs. Never invent creator moves."""
    import batch_blocker_matrix as matrix
    fighter, binding, report = compile_character(source, air, current_policy(owner),
        owner, owner.lower(), source_domain=matrix.domain_for('standard'))
    require(report['status'] == 'incomplete' and not (report.get('sourceObjectPlan') or
            report['releaseAccepted'] or fighter['commands'] or fighter['moves'] or binding['moves']),
            'unproved installation')
    sites = report['objectBirthProducts']
    require(sites and all(s['birthDependencyClosed'] and not s['finalLinked'] and
            s['rule']['birthPalette'] == {k: palette[k] for k in ('slot', 'actSha256', 'sffSha256')} and
            {sprite['paletteRgbaSha256'] for sprite in s['palette']['sprites']} == {palette['rgbaSha256']}
            for s in sites), 'independent object and root palette disagree')
    return wire(dict(schemaVersion=2, fighterId=fighter['fighterId'],
                     definitions=[s['definition'] for s in sites],
                     spawnRules=[s['rule'] for s in sites], commandRoutes=[]))


def compile_selection(path, owner, engine, request):
    source, air, missing, prov = archive_inputs(path, act_request=request)
    require(not missing and prov['zipSha256'] == PACKS[owner], 'wrong or incomplete owner')
    palette = selection(source, air)
    slot = palette['slot']
    require(slot in REQUESTS[owner], 'unreviewed slot')
    motion = q65_bytes(owner, compile_owned(source, air, prov, engine))
    # The two existing local programs have independent receipt pins. A root
    # motion alone cannot supply their ACT, palette table or creator links.
    plan = local_objects(owner, source, air, palette) if owner == 'Terry98' else None
    birth = document(owner, prov['zipSha256'], prov['definitionSha256'], palette,
                     digest(plan) if plan else None)
    if plan:
        require(historical()[slot] == birth, 'Q7 independent palette or program drift')
    return slot, birth, motion, plan


def generate(archives, owner, engine, out):
    require(not out.exists() and not any(out.resolve().is_relative_to(p.resolve())
            for p in (ROOT, archives, engine)), 'new private output required')
    paths = [p for p in archives.glob('*.zip') if digest(p.read_bytes()) == PACKS[owner]]
    require(len(paths) == 1, 'missing or ambiguous authorized archive for '+owner)
    values = {}
    for expected, request in REQUESTS[owner].items():
        slot, birth, motion, plan = compile_selection(paths[0], owner, engine, request)
        require(slot == expected and values.setdefault('motion', motion) == motion,
                'default drift or inconsistent motion')
        values[f'birth-{slot}'] = birth
        if plan:
            values[f'local-{slot}'] = plan
    if owner == 'Terry98':
        from verify_motion import legacy_bytes
        values['motion-legacy'] = legacy_bytes(owner, values['motion'])
    out.mkdir(mode=0o700)
    for key, data in values.items():
        (out/(key+'.json')).write_bytes(data)
        print(owner, key, digest(data))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ('engine', 'archives', 'out'):
        parser.add_argument('--'+key, type=Path, required=True)
    parser.add_argument('--owner', required=True, choices=REQUESTS)
    generate(**vars(parser.parse_args()))
