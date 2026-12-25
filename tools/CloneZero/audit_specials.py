"""Audit Clone Zero's non-normal CMD routes (specials / supers / MAX) and record
complete source evidence, controller counts and cross-state / Helper / Projectile
dependency graphs.  Evidence is never truncated.

Output: docs/clone-zero-import/specials-audit.json
"""
from __future__ import annotations

import json
import re
from collections import Counter, deque
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PARSED = ROOT / 'local-mugen/r17/parsed/clone-zero-2000.json'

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
    'helper_state_machine': 'Helper 独立状态机/跨状态脚本依赖',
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
    'cross_state': '跨状态脚本依赖（ChangeState/SelfState/TargetState 链）',
    'counter_window': '反制/擦弹窗口（ReversalDef/HitOnOverride/AssertSpecial）',
    'hitby': 'HitBy/NotHitBy 命中免疫窗口',
    'pause': 'Pause 全局/局部停顿控制器',
    'super_pause': 'SuperPause 超必杀停顿（含 p2defmul/movetime）',
    'target_state': 'TargetState/TargetBind/TargetLifeAdd/TargetDrop 等目标状态控制',
    'hit_priority': 'HitDef priority 拼招优先级',
    'palette_effect': '调色板与 AfterImage/EnvShake/Explod 等表现型控制器',
}

PRIMARY_TYPES = {
    'helper', 'projectile', 'hitdef', 'pause', 'superpause', 'hitby', 'nothitby', 'reversaldef',
    'targetstate', 'targetbind', 'targetlifeadd', 'targetdrop', 'targetpoweradd', 'targetvelset',
    'targetveladd', 'attackdist', 'turn', 'width', 'posadd', 'posset', 'velset', 'veladd', 'velmul',
    'assertspecial', 'afterimage', 'afterimagetime', 'envshake', 'envcolor', 'palfx', 'allpalfx',
    'trans', 'sprpriority', 'explod', 'removeexplod', 'playerpush', 'poweradd', 'changestate',
    'selfstate', 'ctrlset', 'statetypeset',
}
TARGET_TYPES = {
    'targetstate', 'targetbind', 'targetlifeadd', 'targetdrop', 'targetpoweradd', 'targetvelset',
    'targetveladd', 'targetvelmul', 'targetfacing', 'targetreset', 'targetlife',
}


def fields(section):
    return {f['key'].lower(): f['value'] for f in section['fields']}


def triggers_of(section):
    return [x['value'] for x in section['fields'] if x['key'].lower().startswith('trigger')]


def as_int(text):
    if text is None:
        return None
    try:
        return int(str(text).strip())
    except ValueError:
        return None


def state_refs_in_text(text):
    refs = []
    for m in re.finditer(r'stateno\s*=\s*\[?\s*(-?\d+)\s*(?:,\s*(-?\d+)\s*)?\]?', text, re.I):
        lo = int(m.group(1))
        hi = int(m.group(2)) if m.group(2) else lo
        if lo <= hi and abs(lo) < 100000 and abs(hi) < 100000:
            refs.extend([lo] if lo == hi else [lo, hi])
    return refs


def load_states(parsed):
    """Return positive/negative statedef tables with explicit section ownership.

    In MUGEN `[State -2, ...]` is global even when placed after a positive statedef,
    so the section's own state number wins over the preceding [Statedef N] block.
    """
    states = {}
    for file in parsed:
        if not file['path'].lower().endswith(('.cns', '.cmd')):
            continue
        owner = None
        short = file['path'].split('/')[-1]
        for section in file['sections']:
            header = section['section']
            m = re.fullmatch(r'statedef\s+(-?\d+)', header, re.I)
            if m:
                owner = int(m.group(1))
                states.setdefault(owner, {
                    'state': owner, 'file': short, 'line': section['line'],
                    'header': fields(section), 'controllers': []})
                states[owner]['header'] = fields(section)
                continue
            if not header.lower().startswith('state'):
                continue
            ms = re.match(r'state\s+(-?\d+)', header, re.I)
            ctrl_owner = int(ms.group(1)) if ms else owner
            if ctrl_owner is None:
                continue
            d = fields(section)
            states.setdefault(ctrl_owner, {
                'state': ctrl_owner, 'file': short, 'line': section['line'],
                'header': {}, 'controllers': []})
            states[ctrl_owner]['controllers'].append({
                'state': ctrl_owner, 'file': short, 'line': section['line'],
                'section': header, 'type': d.get('type', '').lower(), 'fields': d,
                'triggers': triggers_of(section),
            })
    return states


def controller_summary(ctrl):
    return {'file': ctrl['file'], 'line': ctrl['line'], 'section': ctrl['section'],
            'type': ctrl['type'], 'fields': ctrl['fields'], 'triggers': ctrl['triggers']}


def build_route_audit(state_no, states, cmd_routes):
    root = states.get(state_no)
    if root is None:
        return {'state': state_no, 'status': 'missing-source-state'}
    # Explicit transition graph: ChangeState/SelfState/Helper/HitDef p2/p1/Projectile p2/TargetState.
    edges = []
    visited = set()
    queue = deque([state_no])
    while queue:
        current = queue.popleft()
        if current in visited or current not in states:
            continue
        visited.add(current)
        for ctrl in states[current]['controllers']:
            t = ctrl['type']
            f = ctrl['fields']
            targets = []
            if t == 'changestate':
                v = as_int(f.get('value'))
                if v is not None and v > 0:
                    targets.append((v, 'change_state'))
            elif t == 'selfstate':
                v = as_int(f.get('value'))
                if v is not None and v > 0:
                    targets.append((v, 'self_state'))
            elif t == 'helper':
                v = as_int(f.get('stateno') or f.get('value'))
                if v is not None and v > 0:
                    targets.append((v, 'helper'))
            elif t == 'hitdef':
                for key, kind in (('p2stateno', 'hitdef_p2_state'), ('p1stateno', 'hitdef_p1_state')):
                    v = as_int(f.get(key))
                    if v is not None and v > 0:
                        targets.append((v, kind))
            elif t == 'projectile':
                v = as_int(f.get('p2stateno'))
                if v is not None and v > 0:
                    targets.append((v, 'projectile_p2_state'))
            elif t in TARGET_TYPES and t == 'targetstate':
                v = as_int(f.get('value'))
                if v is not None and v > 0:
                    targets.append((v, 'target_state'))
            for target, kind in targets:
                edges.append({'from': current, 'to': target, 'kind': kind,
                              'file': ctrl['file'], 'line': ctrl['line'], 'section': ctrl['section']})
                if target not in visited:
                    queue.append(target)

    nodes = []
    controller_counts = Counter()
    all_controllers = []
    for st in sorted(visited):
        info = states[st]
        types = Counter(c['type'] for c in info['controllers'])
        controller_counts.update(types)
        nodes.append({'state': st, 'file': info['file'], 'line': info['line'],
                      'anim': info['header'].get('anim'), 'controllerCount': len(info['controllers']),
                      'controllerTypes': dict(sorted(types.items()))})
        for ctrl in info['controllers']:
            all_controllers.append({**controller_summary(ctrl), 'state': st})

    needs = set()
    evidence = []
    hit_defs, hit_by, pauses, super_pauses, target_ctrls = [], [], [], [], []
    helpers, projectiles = [], []
    trigger_state_refs = []

    def add(cap, ctrl, detail=None):
        needs.add(cap)
        evidence.append({
            'capability': cap, 'state': ctrl['state'], 'file': ctrl['file'], 'line': ctrl['line'],
            'type': ctrl['type'], 'detail': detail if detail is not None else
            ' '.join(f'{k}={v}' for k, v in ctrl['fields'].items() if k != 'type')})

    for ctrl in all_controllers:
        t, f = ctrl['type'], ctrl['fields']
        text = ' '.join(f'{k}={v}' for k, v in f.items())
        joined_triggers = ' '.join(ctrl['triggers']).lower()
        for ref in state_refs_in_text(joined_triggers):
            trigger_state_refs.append({'state': ctrl['state'], 'file': ctrl['file'], 'line': ctrl['line'],
                                       'refs': [ref], 'triggers': ctrl['triggers']})
        if t == 'hitdef':
            hit_defs.append({
                'state': ctrl['state'], 'file': ctrl['file'], 'line': ctrl['line'],
                'id': f.get('id'), 'damage': f.get('damage'), 'attr': f.get('attr'),
                'guardflag': f.get('guardflag'), 'hitflag': f.get('hitflag'),
                'priority': f.get('priority'), 'p2stateno': f.get('p2stateno'),
                'p1stateno': f.get('p1stateno'), 'numhits': f.get('numhits'), 'time': f.get('time'),
                'pausetime': f.get('pausetime'), 'guard.pausetime': f.get('guard.pausetime'),
                'ground.velocity': f.get('ground.velocity'), 'air.velocity': f.get('air.velocity'),
                'ground.hittime': f.get('ground.hittime'), 'ground.slidetime': f.get('ground.slidetime'),
                'guard.ctrltime': f.get('guard.ctrltime'), 'air.hittime': f.get('air.hittime'),
                'ground.type': f.get('ground.type'), 'animtype': f.get('animtype'),
                'fall': f.get('fall'), 'fall.recover': f.get('fall.recover'),
                'getpower': f.get('getpower'), 'givepower': f.get('givepower'),
                'triggers': ctrl['triggers'],
            })
            if 'var(' in str(f.get('damage', '')) or 'fvar(' in str(f.get('damage', '')):
                add('dynamic_damage', ctrl, f.get('damage'))
            if f.get('p2stateno'):
                add('p2stateno', ctrl, f.get('p2stateno'))
            if f.get('numhits') or f.get('time'):
                add('multi_hit', ctrl, f"numhits={f.get('numhits')} time={f.get('time')}")
            if f.get('priority'):
                add('hit_priority', ctrl, f.get('priority'))
            if 'var(' in text.lower() or 'fvar(' in text.lower():
                add('variable_condition', ctrl, text)
        if t == 'helper':
            helpers.append({**controller_summary(ctrl), 'state': ctrl['state']})
            add('helper', ctrl)
            if as_int(f.get('stateno')) is not None:
                needs.add('helper_state_machine')
        if t == 'projectile':
            projectiles.append({**controller_summary(ctrl), 'state': ctrl['state']})
            add('projectile', ctrl)
        if t in ('hitby', 'nothitby'):
            hit_by.append({**controller_summary(ctrl), 'state': ctrl['state']})
            add('hitby', ctrl)
        if t in ('reversaldef', 'hitonoverride'):
            add('counter_window', ctrl)
        if t == 'pause':
            pauses.append({**controller_summary(ctrl), 'state': ctrl['state']})
            add('pause', ctrl)
        if t == 'superpause':
            super_pauses.append({**controller_summary(ctrl), 'state': ctrl['state']})
            add('super_pause', ctrl)
        if t in TARGET_TYPES:
            target_ctrls.append({**controller_summary(ctrl), 'state': ctrl['state']})
            add('target_state', ctrl)
        if t == 'attackdist':
            add('attackdist', ctrl)
        if t == 'turn':
            add('turn', ctrl)
        if t in ('posadd', 'posset', 'velset', 'veladd', 'velmul'):
            add('posadd', ctrl)
        if t == 'width':
            add('width', ctrl)
        if t in ('afterimage', 'afterimagetime', 'envshake', 'envcolor', 'palfx', 'allpalfx',
                 'trans', 'sprpriority', 'explod', 'removeexplod', 'playsnd'):
            add('palette_effect', ctrl)
        if t in ('varset', 'varadd', 'varrangeset', 'varrandom', 'varrangeadd', 'parentvarset',
                 'varsetvar', 'fvar', 'sysvar') or 'var(' in text.lower() or 'fvar(' in text.lower():
            add('variable_condition', ctrl, text)
        if t in ('assertspecial',) and f.get('flag', '').lower() != 'noairguard':
            add('state_script', ctrl)
        if t in ('changestate', 'selfstate') and any(
                tok in joined_triggers for tok in ('var(', 'fvar(', 'command', 'stateno')):
            add('state_script', ctrl, ' | '.join(ctrl['triggers']))
        if any(tok in joined_triggers for tok in ('var(', 'fvar(', 'sysvar(', 'command',
                                                    'p2stateno', 'projhit', 'numhelper', 'numproj')):
            add('variable_condition', ctrl, ' | '.join(ctrl['triggers']))

    # Cross-state / route trigger evidence.
    if len(visited) > 1 or edges:
        needs.add('cross_state')
    for route in cmd_routes:
        joined = ' '.join(route['triggers']).lower()
        if any(tok in joined for tok in ('var(', 'fvar(', 'sysvar(', 'numhelper', 'numproj',
                                         'power', 'life', 'command', 'animelem', 'movecontact')):
            add('state_script', {'state': state_no, 'file': 'Zero2k0.cmd', 'line': route['line'],
                                 'type': 'cmd_route'}, ' | '.join(route['triggers']))

    multi_hit_states = sorted({h['state'] for h in hit_defs if any(
        h2['state'] == h['state'] for h2 in hit_defs) and
        sum(1 for h2 in hit_defs if h2['state'] == h['state']) > 1})
    num_hits_values = sorted({h['numhits'] for h in hit_defs if h.get('numhits')})
    if len(hit_defs) > 1:
        needs.add('multi_hit')
        evidence.append({
            'capability': 'multi_hit', 'state': state_no, 'file': root['file'], 'line': root['line'],
            'type': 'summary',
            'detail': f"{len(hit_defs)} HitDef controllers across states "
                      f"{sorted({h['state'] for h in hit_defs})}; multi states {multi_hit_states}; "
                      f"numhits {num_hits_values}"})
    root_types = sorted(set(c['type'] for c in root['controllers']))
    return {
        'state': state_no,
        'name': ROUTE_NAMES[state_no][0],
        'cmdRoute': ROUTE_NAMES[state_no][1],
        'cmdRoutes': cmd_routes,
        'sourceFile': root['file'],
        'sourceLine': root['line'],
        'anim': root['header'].get('anim'),
        'rootControllerTypes': root_types,
        'rootControllerCount': len(root['controllers']),
        'reachableStates': nodes,
        'stateEdges': edges,
        'triggerStateRefs': trigger_state_refs,
        'controllerCounts': dict(sorted(controller_counts.items())),
        'hitDefs': hit_defs,
        'hitDefCount': len(hit_defs),
        'multiHitDefStates': multi_hit_states,
        'numHitsValues': num_hits_values,
        'hitByControllers': hit_by,
        'pauseControllers': pauses,
        'superPauseControllers': super_pauses,
        'targetStateControllers': target_ctrls,
        'helperControllers': helpers,
        'projectileControllers': projectiles,
        'controllers': all_controllers,
        'evidence': evidence,
        'requiredCapabilities': [CAPABILITY[n] for n in sorted(needs)],
        'capabilityKeys': sorted(needs),
        'status': 'blocked' if needs else 'review',
    }


def main():
    parsed = json.loads(PARSED.read_text(encoding='utf-8'))
    states = load_states(parsed)
    cmd = next(f for f in parsed if f['path'].lower().endswith('.cmd'))
    routes = {}
    owner = None
    for section in cmd['sections']:
        m = re.fullmatch(r'statedef\s+(-?\d+)', section['section'], re.I)
        if m:
            owner = int(m.group(1))
            continue
        if owner == -1 and section['section'].lower().startswith('state'):
            d = fields(section)
            value = as_int(d.get('value'))
            if value in ROUTE_NAMES:
                routes.setdefault(value, []).append({
                    'line': section['line'],
                    'triggers': [x['value'] for x in section['fields']
                                 if x['key'].lower().startswith('trigger')]})

    result = [build_route_audit(state, states, routes.get(state, [])) for state in sorted(ROUTE_NAMES)]
    global_types = Counter(c['type'] for c in states.get(-2, {}).get('controllers', []))
    out = ROOT / 'docs/clone-zero-import/specials-audit.json'
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps({
        'note': 'Complete non-normal CMD route dependency audit; evidence lists are untruncated.',
        'globalStateMinus2': {'controllerCount': len(states.get(-2, {}).get('controllers', [])),
                              'controllerTypes': dict(sorted(global_types.items()))},
        'routes': result,
    }, ensure_ascii=False, indent=1) + '\n', encoding='utf-8')
    for r in result:
        print(r['state'], r['name'], r['status'], r.get('capabilityKeys'),
              'reachable', [n['state'] for n in r.get('reachableStates', [])][:12],
              'hitdefs', r.get('hitDefCount'))


if __name__ == '__main__':
    main()
