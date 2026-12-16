"""Inventory source dependencies, mechanism controllers and Terry command-route gaps."""
import json
from pathlib import Path
import re
from PIL import Image, ImageDraw, ImageSequence
from import_characters import ROOT, CHARACTERS, decode_source, sections, save_json, digest
from build_profiles import fields, states, frac


def main():
    sheet = Image.new('RGB', (1000, 800), '#333333')
    draw = ImageDraw.Draw(sheet)
    for row, (visual, fighter, name, _, _) in enumerate(CHARACTERS):
        directory = ROOT / 'data/characters' / visual
        manifest = json.loads((directory / 'manifest.json').read_text(encoding='utf-8'))
        draw.text((4, row*200+3), visual, fill='white')
        for col, key in enumerate([(0,0),(11,0),(11,1),(50,1),(9000,0),(9000,1)]):
            sprite = next((s for s in manifest['sprites'] if (s['group'],s['image']) == key), None)
            if key == (0,0) and sprite is None:
                sprite = next(s for s in manifest['sprites'] if s['group'] == 0)
            if sprite:
                r = sprite['region']
                with Image.open(directory / f'atlas-{r["page"]:03}.png') as page:
                    image = page.convert('RGBA').crop((r['x'],r['y'],r['x']+r['w'],r['y']+r['h']))
                image.thumbnail((150,160))
                sheet.paste(image,(col*165+5,row*200+23),image)
            draw.text((col*165+4,row*200+183),str(key),fill='white')
    sheet.save(ROOT / 'docs/r17/identity-contact-sheet.png')
    comparisons = []
    for visual in ['krizalid','clone-zero-2000']:
        path = next((ROOT / 'local-mugen/r17/raw' / visual).rglob('蹲防.gif'))
        with Image.open(path) as gif:
            frames = [f.convert('RGBA') for f in ImageSequence.Iterator(gif)]
        comparisons.append({'character':visual,'file':path.name,'fileSha256':digest(path.read_bytes()),
            'framePixelSha256':[digest(f.tobytes()) for f in frames]})
    save_json(ROOT / 'docs/r17/crouch-identity-audit.json', {'files':comparisons,
        'firstFramePixelsEqual':comparisons[0]['framePixelSha256'][0] == comparisons[1]['framePixelSha256'][0],
        'sameCharacterByVisualInspection':True,
        'zeroAir11UsesIdleSprites':True,'zeroSffHasCrouchGroup10to12':False,
        'binding':'self idle action 0 with magenta silhouette placeholder; never external GIF'})
    for visual, fighter, name, _, _ in CHARACTERS:
        parsed = json.loads((ROOT / 'local-mugen/r17/parsed' / f'{visual}.json').read_text(encoding='utf-8'))
        raw = ROOT / 'local-mugen/r17/raw' / visual
        defs = [f for f in parsed if f['path'].lower().endswith('.def')]
        file_section = next(s for f in defs for s in f['sections'] if s['section'].lower() == 'files')
        root = raw / Path(defs[0]['path']).parent
        dependencies = []
        for f in file_section['fields']:
            target = root / f['value'].strip('"').replace('\\', '/')
            dependencies.append({'key': f['key'], 'path': f['value'], 'presentInArchive': target.is_file()})
        mechanisms, routes = [], []
        for file in parsed:
            owner = None
            for s in file['sections']:
                match = re.fullmatch(r'statedef\s+(-?\d+)', s['section'], re.I)
                if match: owner = int(match[1])
                v = fields(s)
                kind = v.get('type', '').lower()
                if kind in ('reversaldef','projectile','hitoverride','hitby','nothitby','hitvelset','targetstate'):
                    mechanisms.append({'state': owner, 'path': file['path'], **s})
                if file['path'].lower().endswith('.cmd') and owner == -1 and kind == 'changestate':
                    routes.append({'path': file['path'], **s})
        save_json(ROOT / 'docs/r17/contracts' / f'{visual}.json', {
            'fighterId': fighter, 'dependencies': dependencies, 'commandRoutes': routes,
            'mechanismControllers': mechanisms,
            'runtimeTranslationStatus': 'Only the twelve registered normal-action visual/input previews are translated. '
                'These controller records are source evidence, not executable NewKOF moves.'})

    source = next((ROOT / 'local-mugen/terry98-source').rglob('Terry.cmd'))
    src = sections(decode_source(source.read_bytes()))
    owner = None; routes = []
    for s in src:
        match = re.fullmatch(r'statedef\s+(-?\d+)', s['section'], re.I)
        if match: owner = int(match[1])
        v = fields(s)
        if owner == -1 and v.get('type', '').lower() == 'changestate' and v.get('value', '').isdigit():
            routes.append({'state': int(v['value']), **s})
    modes = {}
    for directory, filename in [('terry98-mvp-d-default','default'), ('terry98-mvp-d-mode2','mode2')]:
        path = ROOT / 'data/characters' / directory / f'{filename}.fighter.json'
        data = json.loads(path.read_text(encoding='utf-8-sig'))
        represented = {int(m[0]) for move in data['moves'] if (m := re.findall(r'\d+', move['moveId']))}
        gaps = [route for route in routes if 1000 <= route['state'] < 4000 and route['state'] not in represented]
        modes[filename] = {'fighterId': data['fighterId'], 'profileSha256': digest(path.read_bytes()),
            'moveIds': [m['moveId'] for m in data['moves']], 'unrepresentedSourceRoutes': gaps}
    save_json(ROOT / 'docs/r17/terry-route-gaps.json', {'source': source.relative_to(ROOT).as_posix(),
        'sourceSha256': digest(source.read_bytes()), 'modes': modes,
        'interpretation': 'Unrepresented CMD state entry is a translation/review task. Source trigger mode/palette '
            'and AI conditions must be checked before calling it a required player move. Helper/follow-up '
            'states and simplified input aliases are not counted as independent commands.'})

    example = json.loads((ROOT / 'data/fighters/Kai.json').read_text(encoding='utf-8-sig'))
    example.update(schemaVersion=2, fighterId='R17EditorExample', displayName='编辑器接口示例（合成测试数值）', useCommandPriority=True)
    launch = {'impactFrames': 2, 'bounceHorizontalRetention': frac('0.5'), 'bounceVerticalVelocity': frac(4),
        'bounceGravity': frac(1), 'lieDownFrames': 10, 'wakeupFrames': 5, 'riseFrames': 3,
        'lieImpactFrames': 2, 'transitionGravitySteps': 1,
        'groundTech': {'inputBufferFrames': 5, 'durationFrames': 10, 'slideFrames': 4,
            'initialSpeed': frac(2), 'velocityRetention': frac('0.9'), 'protectionFrames': 4,
            'postRecoveryProtectionFrames': 3, 'buttons': ['LightPunch','LightKick'], 'requireAllButtonEdges': False},
        'airTech': {'buttons': ['LightPunch','LightKick'], 'minimumReactionFrames': 4, 'minimumHeight': frac(20),
            'durationFrames': 5, 'protectionFrames': 2, 'horizontalSpeed': frac(3), 'upwardSpeed': frac(2),
            'gravity': frac(1), 'descendingOnly': True}}
    attack = example['moves'][0]['attacks'][0]
    attack.update(launchVelocityX=frac(2), launchVelocityY=frac(8), knockdownFrames=10, wakeupFrames=5,
                  launchGravity=frac(1), launchReaction=launch)
    projectile = example['moves'][-1]['projectiles'][0]
    projectile['interaction'] = {'reflectable': True, 'destructibleByStrikes': True,
        'clashesWithProjectiles': True, 'clashHits': 3, 'priority': 1, 'freezeDuringSuperPause': True}
    example['moves'][1].update(powerCost=1000, powerCostFrame=0, superTier='Normal', superPause={'time': 10, 'movetime': 1})
    command = dict(example['commands'][0]); command.update(commandId='Reflect', directions=[], buttons=['HeavyPunch'])
    example['commands'].append(command)
    example['moves'].append({'moveId': 'Reflect', 'displayName': '反射接口示例', 'commandId': 'Reflect',
        'allowedFrom': 'Standing,Crouching', 'startupFrames': 1, 'activeFrames': 8, 'recoveryFrames': 10,
        'attacks': [], 'cancels': [], 'throws': [], 'projectiles': [],
        'reversals': [{'firstFrame': 1, 'lastFrame': 8, 'sourceHitstop': 0, 'targetHitstop': 0,
            'projectileResponse': 'Reflect', 'boxes': [{'minX': frac(-20), 'maxX': frac(60), 'minY': frac(0), 'maxY': frac(100)}]}]})
    example['ai'] = {'preferredDistance': frac(100)}
    save_json(ROOT / 'docs/examples/R17EditorExample.fighter.json', example)
    print('source contracts, Terry route gaps and synthetic authoring example written')


if __name__ == '__main__': main()
