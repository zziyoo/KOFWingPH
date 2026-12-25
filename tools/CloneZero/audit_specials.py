"""Audit Clone Zero's non-normal CMD routes (specials / supers / MAX) and record
precise source evidence plus the minimal runtime capability each route needs.

Output: docs/clone-zero-import/specials-audit.json
"""
from __future__ import annotations

import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PARSED = ROOT / 'local-mugen/r17/parsed/clone-zero-2000.json'

# Route metadata: state -> (display name, CMD route line in Zero2k0.cmd)
ROUTE_NAMES = {
    250: ('ふっとばし（吹飞攻击）', 'Zero2k0.cmd:826'),
    255: ('ガードキャンセルふっとばし（防御取消吹飞）', 'Zero2k0.cmd:815'),
    260: ('幻魔刻翔（通常）', 'Zero2k0.cmd:791'),
    265: ('幻魔刻翔（取消）', 'Zero2k0.cmd:768'),
    700: ('緊急回避 前（紧急回避·前）', 'Zero2k0.cmd:755'),
    750: ('緊急回避 後（紧急回避·后）', 'Zero2k0.cmd:742'),
    900: ('カウンターモード発動（反击模式 ABC）', 'Zero2k0.cmd:731'),
    950: ('アーマーモード発動（装甲模式 BCD）', 'Zero2k0.cmd:720'),
    1000: ('斬風燕破・叛鏡（超必杀）', 'Zero2k0.cmd:653'),
    1100: ('斬風燕破・殺魔（空中必杀）', 'Zero2k0.cmd:629'),
    1200: ('斬風燕破・凰牙（空中取消必杀）', 'Zero2k0.cmd:605'),
    1300: ('斬風燕破・翔覇（超必杀）', 'Zero2k0.cmd:581'),
    1400: ('疾火煌陣（MAX超必杀）', 'Zero2k0.cmd:557'),
    1500: ('魔舞紅躁（特殊技）', 'Zero2k0.cmd:533'),
    2000: ('獄鎖斬陣（MAX超必杀）', 'Zero2k0.cmd:505'),
    2100: ('白羅滅精（MAX超必杀）', 'Zero2k0.cmd:477'),
}

CAPABILITY = {
    'helper': 'Helper 实体（生成/销毁、独立状态机与 HitDef/Projectile 子对象）',
    'projectile': 'Projectile 实体（飞行道具生成、碰撞、生命与回收）',
    'variable_condition': '运行时变量表达式求值（var/fvar/sysvar 作为入口与控制器条件）',
    'dynamic_damage': '动态伤害表达式与取整模式（Ceil 与模式倍率）',
    'multi_hit': '单招多段 HitDef / 重复命中组与连段修正',
    'p2stateno': '命中后强制目标进入自定义受击状态（p2stateno/ChangeAnim2）',
    'attackdist': '攻击距离/威胁窗口运行时改写（AttackDist 控制器）',
    'turn': '招式起手转向（Turn 控制器）',
    'posadd': '招式内位移（PosAdd/VelSet/VelAdd 时序）',
    'width': '招式内受击框/宽度临时改写（Width 控制器）',
    'state_script': '任意 State 控制器脚本（VarSet/VarAdd/ChangeState/AssertSpecial 等）',
    'counter_window': '反制/擦弹窗口（NotHitBy/ReversalDef/AssertSpecial）',
    'palette_effect': '调色板与 AfterImage/EnvShake 等表现型控制器',
}


def fields(section):
    return {f['key']: f['value'] for f in section['fields']}


def main():
    parsed = json.loads(PARSED.read_text(encoding='utf-8'))
    states = {}
    for f in parsed:
        if not f['path'].lower().endswith(('.cns', '.cmd')):
            continue
        owner = None
        for s in f['sections']:
            m = re.fullmatch(r'statedef\s+(-?\d+)', s['section'], re.I)
            if m:
                owner = int(m.group(1))
                states.setdefault(owner, {'path': f['path'], 'header': {}, 'controllers': [], 'line': s['line']})
                states[owner]['header'] = fields(s)
                continue
            if owner is not None and s['section'].lower().startswith('state'):
                states[owner]['controllers'].append((f['path'], s['line'], s['section'], fields(s),
                                                     [x['value'] for x in s['fields'] if x['key'].startswith('trigger')]))

    # CMD state -1 routes into the audited states.
    routes = {}
    cmd = next(f for f in parsed if f['path'].lower().endswith('.cmd'))
    owner = None
    for s in cmd['sections']:
        m = re.fullmatch(r'statedef\s+(-?\d+)', s['section'], re.I)
        if m:
            owner = int(m.group(1))
            continue
        if owner == -1 and s['section'].lower().startswith('state'):
            d = fields(s)
            try:
                value = int(d.get('value', -1))
            except ValueError:
                continue
            if value in ROUTE_NAMES:
                trig = [x['value'] for x in s['fields'] if x['key'].startswith('trigger')]
                routes.setdefault(value, []).append({'line': s['line'], 'triggers': trig})

    result = []
    for state in sorted(ROUTE_NAMES):
        name, route_ref = ROUTE_NAMES[state]
        st = states.get(state)
        if not st:
            result.append({'state': state, 'name': name, 'route': route_ref, 'status': 'missing-source-state'})
            continue
        controllers = st['controllers']
        ctypes = [c[3].get('type', '').lower() for c in controllers]
        needs = set()
        evidence = []

        def add(cap, path, line, detail):
            needs.add(cap)
            evidence.append({'capability': cap, 'file': path, 'line': line, 'detail': detail})

        for path, line, section, d, trig in controllers:
            ctype = d.get('type', '').lower()
            text = ' '.join(f'{k}={v}' for k, v in d.items())
            if ctype == 'helper':
                add('helper', path, line, text)
            if ctype == 'projectile':
                add('projectile', path, line, text)
            if ctype in ('varset', 'varadd', 'parentvarset', 'varsetvar') or 'var(' in text or 'fvar(' in text or 'sysvar(' in text:
                add('variable_condition', path, line, text)
            if ctype in ('varrangeset', 'varrandom', 'varrangeadd'):
                add('variable_condition', path, line, text)
            if ctype == 'hitdef':
                if 'damage' in d and ('var(' in d.get('damage', '') or 'fvar(' in d.get('damage', '')):
                    add('dynamic_damage', path, line, d.get('damage'))
                if d.get('p2stateno'):
                    add('p2stateno', path, line, d.get('p2stateno'))
                if d.get('numhits') or d.get('time'):
                    add('multi_hit', path, line, text)
                if 'getpower' in d and 'var(' in d.get('getpower', ''):
                    add('variable_condition', path, line, d.get('getpower'))
            if ctype == 'attackdist':
                add('attackdist', path, line, text)
            if ctype == 'turn':
                add('turn', path, line, text)
            if ctype in ('posadd', 'posset', 'velset', 'veladd', 'velmul'):
                add('posadd', path, line, text)
            if ctype == 'width':
                add('width', path, line, text)
            if ctype in ('nothitby', 'reversaldef', 'hitonoverride', 'assertspecial'):
                if ctype == 'assertspecial' and d.get('flag', '').lower() in ('noairguard',):
                    continue
                add('counter_window', path, line, text)
            if ctype in ('afterimage', 'afterimagetime', 'envshake', 'palfx', 'allpalfx', 'trans', 'sprpriority'):
                add('palette_effect', path, line, text)
            if ctype in ('changestate', 'selfstate') and any('var(' in t.lower() or 'command' in t.lower() for t in trig):
                add('state_script', path, line, text)
        # Header / controller variable conditions in triggers.
        for path, line, section, d, trig in controllers:
            joined = ' '.join(trig).lower()
            if any(tok in joined for tok in ('var(', 'fvar(', 'sysvar(', 'command', 'p2stateno', 'projhit', 'numhelper', 'numproj')):
                add('variable_condition', path, line, ' | '.join(trig))
        # Route triggers themselves may require variables/state/command windows.
        for route in routes.get(state, []):
            joined = ' '.join(route['triggers']).lower()
            if any(tok in joined for tok in ('var(', 'fvar(', 'sysvar(', 'numhelper', 'numproj', 'power', 'life', 'command', 'animelem', 'movecontact')):
                add('state_script', 'Zero2k0.cmd', route['line'], ' | '.join(route['triggers']))

        result.append({
            'state': state,
            'name': name,
            'cmdRoute': route_ref,
            'cmdRoutes': routes.get(state, []),
            'sourceFile': st['path'],
            'sourceLine': st['line'],
            'anim': st['header'].get('anim'),
            'controllerTypes': sorted(set(ctypes)),
            'controllerCount': len(controllers),
            'evidence': evidence[:40],
            'requiredCapabilities': [CAPABILITY[n] for n in sorted(needs)],
            'capabilityKeys': sorted(needs),
            'status': 'blocked' if needs else 'review',
        })

    out = ROOT / 'docs/clone-zero-import/specials-audit.json'
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps({
        'note': 'All non-normal CMD routes for Clone Zero remain blocked in stage 1; '
                'no placeholder move/attack data is authored for them.',
        'routes': result,
    }, ensure_ascii=False, indent=1) + '\n', encoding='utf-8')
    for r in result:
        print(r['state'], r['name'], r['status'], r.get('capabilityKeys'))


if __name__ == '__main__':
    main()
