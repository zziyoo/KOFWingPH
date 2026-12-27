"""Read-only dependency audit and roadmap evidence for the authorized Terry source.

Reads the committed 72-group diagnostic table and, when an authorized archive is
provided, verifies state ownership, opening reachability and var(39) dataflow.
Optional --policy/--domain recompile the unified character to confirm per-state
first-failure groups.  It emits metadata only and never edits shared code.
"""
from __future__ import annotations

import argparse
import bisect
import hashlib
import json
import re
import sys
import zipfile
from collections import Counter, defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
_IMPORTER = ROOT / 'tools' / 'MugenImporter'
if str(_IMPORTER) not in sys.path:
    sys.path.insert(0, str(_IMPORTER))
from mugen_importer.expressions import parse_expression  # noqa: E402

TERRY_SHA256 = '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
VAR39_TOKEN = re.compile(r'(?<![A-Za-z0-9_])var\(39\)', re.I)

# Every committed 72-group id is assigned to exactly one implementation cluster.
CLUSTERS = {
    'direct_source_dedup': {
        'title': '源顺序/重复定义直接语义（State 190/191 双定义、重复 AIR 动作）',
        'classification': 'direct-source-semantics',
        'order': 1,
        'ids': ['97ede4808ed7bdc3', 'a43a96011134a32b'],
        'acceptance': '按固定参考首定义生效（Terry St 先于 StCommon；AIR 首段生效），重复项保留诊断；190/191 选主后可由 5900 状态图进入，重复 AIR 不再报未知/歧义；原包计数不变。',
        'regression': '原创跨 St/StCommon 双定义（190/191）与重复 AIR 动作夹具：首定义被选中、后者被抑制且有诊断，状态链 5900→190→191 可闭合到终端；重复 AIR 只保留首段帧语义。',
        'dependencies': [],
    },
    'state_header_anim': {
        'title': 'StateDef 省略 anim 的进入语义（保留当前动画）',
        'classification': 'public-capability',
        'order': 2,
        'ids': ['e46672ba54f568cf'],
        'acceptance': '固定参考 stateDef_anim 仅在显式 anim≠-1 时 ChangeAnim；省略/anim=-1 不改变当前动画。88 个仅卡此根的首发状态应能进入下一层依赖审计；只有生成并依赖闭合的夹具状态才能计入真正收益。',
        'regression': '原创相邻状态夹具：前一状态设置动画 A，下一 StateDef 省略 anim，进入后当前动画仍为 A；显式 anim=-1 同样不改；显式 anim=B 才切换；含检查点/重放。',
        'dependencies': [],
    },
    'terminal_state0': {
        'title': 'Source State 0 终端/根中立策略（避免 native adapter 遮蔽源状态 0）',
        'classification': 'public-capability',
        'order': 3,
        'ids': ['d853eafd6d538252'],
        'acceptance': '明确并实现 State 0 契约：要么以 rootNeutralState 证明源 State 0 的全部控制器/动画/资源并允许 54 个返回 0 的状态，要么声明受控终端策略且不伪造状态；状态 0 与返回它的夹具在依赖闭合计数中真实闭合，而非只删 gap。',
        'regression': '原创状态 A 以字面 ChangeState→0 返回；在显式 rootNeutralState/terminal 合约下 A 与 0 都闭合，换入未证明的 State 0 仍拒绝。',
        'dependencies': ['state_header_anim'],
    },
    'palfx_palette': {
        'title': '局部 PalFX 与对象 ownpal 调色板证明（D 取证接口）',
        'classification': 'public-capability',
        'order': 4,
        'ids': ['ec1a1b7a87aef238'],
        'acceptance': '按 R19C_PALFX_EVIDENCE 的受限接口实现/证明局部 PalFX、时钟、叠加、ownpal 关系；门禁从“语料存在即拒绝”改为按可达站点/观察证明（至少区分 189 不可达开场与 5120/5201 可达）；夹具对象出生/回放像素等价，禁止静默删除 746。',
        'regression': '原创 ownpal 对象与带时长的局部 PalFX：创建/重写/暂停/回合重置/快照回放逐 tick 等价；同源门禁对 5900 与 189/5120 站点产生可复核的不同证明结果。',
        'dependencies': ['state_header_anim', 'global_controller_engine'],
    },
    'cascade': {
        'title': '上游连带项（对象创建站点未 lowering、无字面 CMD 入口）',
        'classification': 'upstream-cascade',
        'order': 99,
        'ids': ['ce63ce50b1861310', '03520cfa764b932b'],
        'acceptance': '不单独开发；上游创建/入口机制闭合后重跑，确认这些组自然消失或转化为真实下一层阻塞；不得通过删除诊断或伪造入口计为闭合。',
        'regression': '重跑同一 72 组收据并与修复前比较：仅上游目标生成/闭合后对应连带组变化，未影响状态保持报告。',
        'dependencies': ['palfx_palette', 'object_helper_fields', 'cmd_route_engine'],
    },
    'object_helper_fields': {
        'title': '对象 Helper 字段与多身份归属（ownpal/sprpriority/size.xscale/yscale/ID 共享状态）',
        'classification': 'public-capability',
        'order': 5,
        'ids': ['a10925584ef3eeff', 'e20b1728efe8f32c', '5464f0f98cf6f2c0',
                '3e4e8b2117e3cc62', 'c6443ccbca2321d9'],
        'acceptance': '所有声明的 Helper 对象字段按源求值/快照，多个源 ID 共享状态体时保持独立身份与归属；23 个对象图中受影响的图真实闭合或给出下一层阻塞。',
        'regression': '原创两个不同 ID 的 Helper 共享同一状态体，各自 ownpal/sprpriority/size 设置独立、创建顺序与销毁互不串值。',
        'dependencies': ['palfx_palette', 'global_controller_engine'],
    },
    'object_target_transfer': {
        'title': '对象 TargetState 接收者转移与返回图',
        'classification': 'public-capability',
        'order': 6,
        'ids': ['da087f5cf48a93cf'],
        'acceptance': 'TargetState 在 executingStateOwner/library 语义下把目标接收者送入正确状态并恢复/返回，受影响 6 个对象状态可闭合，不得用根状态替代。',
        'regression': '原创配对 Helper 目标接收者：命中后 TargetState 切换目标对象状态、完成返回且与根状态隔离。',
        'dependencies': ['global_controller_engine', 'object_helper_fields'],
    },
    'object_attack_suppression': {
        'title': '中立对象对攻击/受击框的源抑制语义',
        'classification': 'public-capability',
        'order': 7,
        'ids': ['4159f59aee4c125b'],
        'acceptance': '在对象状态中按源状态属性/断言抑制攻击或受击框，闭合 30200/30250 对象图；不得全局关闭 Clsn。',
        'regression': '原创对象状态带 Clsn1/Clsn2 与源抑制条件，验证抑制前/后判定框存在性与实际命中差异。',
        'dependencies': ['state_header_anim'],
    },
    'cmd_route_engine': {
        'title': 'CMD 入口有序路由/竞争与动态目标（全局 -1 与运行期 var 目标）',
        'classification': 'public-capability',
        'order': 8,
        'ids': ['11802b3ac912ee11', 'ae68bb55c6705474', 'ccf8fa253f7e245f',
                '1e6f09671e2ade90'],
        'acceptance': '每条注册路由可证明有界优先/互斥或运行时实际选择；0 个未证明动态目标；32 个动态 var 路由状态可解析并在原创 CMD 夹具中按输入/变量命中正确的唯一目标。',
        'regression': '原创 CMD：无界全局入口竞争被拒绝；有序条件与 var 目标在双席不同输入/变量下命中预期状态，单输入只触发一个候选。',
        'dependencies': ['variable_bank_proof', 'global_controller_engine'],
    },
    'variable_bank_proof': {
        'title': '根/对象整数槽区间证明与全局变量操作范围',
        'classification': 'public-capability',
        'order': 9,
        'ids': ['3ffa3e4c5d540fb1', '555cfbf78a32ce45', '12e62ea22d8150a3'],
        'acceptance': '每个被读/写的根与对象整数槽携带可证明的区间/声明归属；无法证明的写入拒绝，192 个根槽触发读与 54 个全局对象变量操作有确定证明结果。',
        'regression': '原创根/对象槽写入与读取夹具：覆盖全集、单点、越界与不同席位；越界或未声明直接拒绝，合法区间在快照/回滚后保持。',
        'dependencies': ['state_header_anim'],
    },
    'global_expression_runtime': {
        'title': '全局/状态表达式运行期符号、重定向与区间谓词',
        'classification': 'public-capability',
        'order': 10,
        'ids': ['0f0656d9862dc38d', 'ef04799cbc118b35', 'edb891ee1489c1cb',
                '5590518fe2980ed7', 'b5e98fb0ad4007c4', '375d7128bf610abb',
                '424be61397e65b07', 'b8faeb8d8038d7f9', 'e755c62595e0f5d6',
                '62cfc8da05229d3e', '8036fa27ddd67f9c', '9787e79c07fc0ac0',
                'cb59f8da3d25b232', 'dc6636b987cb8eea'],
        'acceptance': '每个被列出的符号/重定向/区间只有实际求值语义与快照支持后才开放；以固定参考单方法探针覆盖符号读值与短路；未开放符号保持诊断，不按 14 个组重复计工作量。',
        'regression': '原创表达式夹具按符号类别（roundstate/name/animtime/movetype/redirect/interval/roundsexisted/time-phase）逐类断言求值、重定向作用域与短路。',
        'dependencies': ['variable_bank_proof', 'global_controller_engine'],
    },
    'global_controller_engine': {
        'title': '全局根控制器 -1/-2/-3 的有序执行与通用控制器语义',
        'classification': 'public-capability',
        'order': 11,
        'ids': ['7270c12e92874403', 'c3dadd93bd76ce4b', 'd597ef6ba6400bd4',
                'f875b7f5051af253', 'aed44170899142cf', '8acfa1b204352b40',
                '86ae1a0c29ea1f58', '8a8d1acc394376ab', '20aee0b1eaa82edc',
                'b0b19d3ef0affbbc', 'fe1abed9beae64b9', '27213740553c6283',
                'a80e3b970073a5b2', 'a7298ba92a7869be', '75e5ea8275407e3b',
                '87669b40c43c5e18', '17c38bd4ff76a231', '876dabd7b7ec161b',
                'b210ca764086b8b3', '34c2d10e0e18b810', '19327d01e633250f',
                'c58088fb404a4c0a', 'd9f3a1fb9bf90417', 'c5909654aafcc10f',
                'f19e64701237f8f1'],
        'acceptance': '全局 -1/-2/-3 控制器按固定参考顺序、相位、hitpause/pause 资格与原子快照执行；每个实际开放的控制器类型有字段级语义测试；实际对象图闭合数/状态依赖闭合数作为收益，不以组数计。',
        'regression': '原创全局状态夹具覆盖 -3/-2/-1 顺序、写后读、暂停/命中停顿资格、回滚重放；逐类增加控制器语义（变量、生命/气、声音、位移、断言、对象/特效、调色板、目标状态等），每类红→绿。',
        'dependencies': ['variable_bank_proof', 'global_expression_runtime', 'state_header_anim'],
    },
    'runtime_type_adapters': {
        'title': '状态类型/运动类型/物理组合适配器（S/H/S、A/H/N、C/H/C）',
        'classification': 'public-capability',
        'order': 12,
        'ids': ['503f07aa331201e7', '53a409e70f71ec86', 'fcea43368c3794b7'],
        'acceptance': '仅在明确源组合的物理/受击状态语义被验证时扩展适配器；每类夹具闭合后才计入生成状态，不因 3 个组批量宣称支持全部受击状态。',
        'regression': '原创三个状态组合夹具分别验证类型/运动/物理在受击、格挡、空中过渡中的实际字段与转换。',
        'dependencies': ['global_controller_engine', 'state_header_anim'],
    },
    'explicitly_unsupported_or_invalid': {
        'title': '明确不支持或非法源语义（调试剪贴板、根 CMD 指向对象/生命周期、非法身份/锁存形态）',
        'classification': 'explicitly-unsupported',
        'order': 98,
        'ids': ['ea8ff002a723e728', 'ff05d73809d88923', '45926a063d72afa5',
                'dae4832b823829dd', '94dbb77039359b7f', '52a44ac980cb5303',
                '88bc7db9803c609a', '5c359deae1315c85', '17707e5eda645dc5'],
        'acceptance': '保持显式拒绝/诊断，不计入待开发机制或闭合目标；如未来有具体合法源证明再单独立项。剪辑板调试输出不进入战斗状态；根 CMD→对象/生命周期、非法 keyctrl/重复字段/错误锁存形态不伪装为根动作。',
        'regression': '负向夹具：每个非法/不支持输入继续产生对应诊断，不生成可运行动作或伪造状态。',
        'dependencies': [],
    },
}

HITDEFATTR_STATUS = {
    'task': 'B / HitDefAttr literal-mask parser correction (integrated by Astra/Codex)',
    'parseIssueSitesBefore': 5,
    'parseIssueSitesAfter': 0,
    'diagnosticGroupsBefore': 73,
    'diagnosticGroupsAfter': 72,
    'conditionParsedUniqueStatesBefore': 255,
    'conditionParsedUniqueStatesAfter': 256,
    'status': 'pending-final-integration-review; not a new development task',
}


def sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def physical_lines(text: str):
    return re.split(r'\r\n|\n|\r', text)


def parse_def(text: str):
    sections = {}
    current = None
    for raw in physical_lines(text):
        line = raw.split(';', 1)[0].strip()
        if not line:
            continue
        if line.startswith('[') and line.endswith(']'):
            current = line[1:-1].strip().lower()
            sections.setdefault(current, {})
            continue
        if '=' in line and current is not None:
            k, v = line.split('=', 1)
            sections[current][k.strip().lower()] = v.strip()
    return sections


def compile_state_files(files: dict):
    order = []
    st = [(k, v) for k, v in files.items() if re.fullmatch(r'st\d*', k)]
    st.sort(key=lambda kv: (0 if kv[0] == 'st' else 1, int(kv[0][2:] or 0)))
    order += [v.replace('\\', '/') for _, v in st]
    for key in ('cmd', 'stcommon'):
        if key in files:
            order.append(files[key].replace('\\', '/'))
    return order


def canonical_ast_target(node):
    kind = node.get('kind')
    if kind == 'symbol':
        return str(node.get('value')).lower()
    if kind == 'number':
        return str(node.get('value'))
    if kind == 'call':
        return (str(node.get('value')).lower() + '(' +
                ','.join(canonical_ast_target(a) for a in node.get('args', [])) + ')')
    return '<unknown>'


SUPPORTED_AST_KINDS = {
    'number', 'string', 'symbol', 'call', 'binary', 'unary', 'redirect',
    'assign', 'interval', 'legacy-animelem', 'attr-mask',
}


def render_redacted_ast(node, stats):
    """Render an expression AST with string literals and unknown nodes redacted."""
    kind = node.get('kind')
    args = node.get('args') or []
    if kind == 'number':
        return str(node.get('value'))
    if kind == 'string':
        stats['stringLiterals'] += 1
        return '"<redacted>"'
    if kind == 'symbol':
        name = str(node.get('value')).lower()
        stats['symbols'].add(name)
        return name
    if kind == 'call':
        name = str(node.get('value')).lower()
        stats['symbols'].add(name)
        return name + '(' + ','.join(render_redacted_ast(a, stats) for a in args) + ')'
    if kind == 'redirect' and len(args) >= 2:
        target = canonical_ast_target(args[0])
        stats['redirectTargets'].add(target)
        render_redacted_ast(args[0], stats)
        inner = render_redacted_ast(args[1], stats)
        return f'redirect[{target}]({inner})'
    if kind == 'binary' and len(args) >= 2:
        return (f"({render_redacted_ast(args[0], stats)} {node.get('value')} "
                f"{render_redacted_ast(args[1], stats)})")
    if kind == 'unary' and args:
        return f"{node.get('value')}({render_redacted_ast(args[0], stats)})"
    if kind == 'assign' and len(args) >= 2:
        return (f"assign({render_redacted_ast(args[0], stats)},"
                f"{render_redacted_ast(args[1], stats)})")
    if kind == 'interval' and len(args) >= 3:
        return (f"interval({render_redacted_ast(args[0], stats)} "
                f"{node.get('value')} "
                f"[{render_redacted_ast(args[1], stats)},"
                f"{render_redacted_ast(args[2], stats)}])")
    if kind == 'legacy-animelem' and len(args) >= 2:
        return (f"animelem({render_redacted_ast(args[0], stats)},"
                f"{render_redacted_ast(args[1], stats)} {node.get('value')})")
    if kind == 'attr-mask':
        return f"<attr-mask:{node.get('value')}>"
    stats['unknownNodes'] += 1
    stats['unknownKinds'].add(str(kind))
    return f'<unknown:{kind}>'


def empty_ast_stats():
    return {'symbols': set(), 'redirectTargets': set(), 'stringLiterals': 0,
            'unknownNodes': 0, 'unknownKinds': set()}


def condition_summary(ctl):
    """Generate a redacted condition summary from the real AST, never from line numbers."""
    groups = {}
    symbols = set()
    redirect_targets = set()
    string_literals = 0
    unknown_nodes = 0
    parse_errors = 0
    unknown_kinds = set()
    for key, value in ctl['entries']:
        if not key.startswith('trigger'):
            continue
        stats = empty_ast_stats()
        try:
            document = parse_expression(value).document()
        except Exception:
            rendered = '<parse-error>'
            parse_errors += 1
        else:
            rendered = render_redacted_ast(document, stats)
            symbols.update(stats['symbols'])
            redirect_targets.update(stats['redirectTargets'])
            string_literals += stats['stringLiterals']
            unknown_nodes += stats['unknownNodes']
            unknown_kinds.update(stats['unknownKinds'])
        groups.setdefault(key, []).append(rendered)
    return {
        'source': 'real-ast-redacted',
        'groups': {k: groups[k] for k in sorted(groups)},
        'symbols': sorted(symbols),
        'redirectTargets': sorted(redirect_targets),
        'stringLiterals': string_literals,
        'unknownNodes': unknown_nodes,
        'parseErrors': parse_errors,
        'unknownKinds': sorted(unknown_kinds),
        'status': 'complete' if parse_errors == 0 and unknown_nodes == 0 else 'partial-unknown',
    }


def var39_scope_analysis(document):
    """Return (scopes, unknown_nodes); scope None is the local slot, str is redirect target."""
    scopes = []
    unknown = 0

    def walk(node, scope):
        nonlocal unknown
        kind = node.get('kind')
        args = node.get('args') or []
        if kind not in SUPPORTED_AST_KINDS:
            unknown += 1
            return
        if kind == 'redirect' and len(args) >= 2:
            target = canonical_ast_target(args[0])
            walk(args[0], scope)
            walk(args[1], target)
            return
        if (kind == 'call' and str(node.get('value')).lower() == 'var'
                and len(args) == 1 and args[0].get('kind') == 'number'
                and str(args[0].get('value')) == '39'):
            scopes.append(scope)
        for child in args:
            if isinstance(child, dict):
                walk(child, scope)

    walk(document, None)
    return scopes, unknown


def parse_source(text: str, member: str, rank: int):
    lines = physical_lines(text)
    states = []
    controllers = []
    current_state = None
    current_ctl = None

    def close_ctl():
        nonlocal current_ctl
        if current_ctl is not None and current_state is not None:
            current_ctl['state'] = current_state['number']
            controllers.append(current_ctl)
        current_ctl = None

    for line_no, raw in enumerate(lines, 1):
        code = raw.split(';', 1)[0].strip()
        if not code:
            continue
        if code.startswith('[') and code.endswith(']'):
            tag = code[1:-1].strip()
            m = re.fullmatch(r'statedef\s+(-?\d+)', tag, re.I)
            if m:
                close_ctl()
                current_state = {'number': int(m.group(1)), 'member': member,
                                 'line': line_no, 'rank': rank, 'entries': []}
                states.append(current_state)
                continue
            if re.match(r'state\b', tag, re.I) or re.fullmatch(r'state\s*', tag, re.I):
                close_ctl()
                if current_state is None:
                    continue
                current_ctl = {'member': member, 'line': line_no, 'entries': [],
                               'stateRank': current_state['rank'],
                               'stateLine': current_state['line'],
                               'stateMember': current_state['member']}
                continue
            close_ctl()
            current_state = None
            continue
        if current_state is None or '=' not in code:
            continue
        k, v = [x.strip() for x in code.split('=', 1)]
        kl = k.lower()
        if current_ctl is not None:
            current_ctl['entries'].append((kl, v))
        else:
            current_state['entries'].append((kl, v))
    close_ctl()
    for ctl in controllers:
        d = dict(ctl['entries'])
        ctl['type'] = d.get('type', '').lower()
    return states, controllers


def parse_source_files(members: dict, def_member: str):
    def_text = members[def_member].decode('gbk', errors='replace')
    sections = parse_def(def_text)
    files_section = sections.get('files', {})
    order = compile_state_files(files_section)
    base = def_member.rsplit('/', 1)[0] + '/' if '/' in def_member else ''
    resolved = []
    for item in order:
        key = base + item if base + item in members else item
        if key not in members:
            raise ValueError('missing state file ' + item)
        resolved.append(key)
    states, controllers = [], []
    for rank, member in enumerate(resolved):
        s, c = parse_source(members[member].decode('latin1'), member, rank)
        states.extend(s)
        controllers.extend(c)
    return sections, resolved, states, controllers


def trigger_summary(ctl):
    groups = {}
    symbols = set()
    for key, value in ctl['entries']:
        if not key.startswith('trigger'):
            continue
        groups[key] = groups.get(key, 0) + 1
        stripped = re.sub(r'"(?:[^"\\]|\\.)*"', ' "" ', value)
        for name in re.findall(r'[A-Za-z_][A-Za-z_0-9]*(?:\([^)]*\))?', stripped):
            base = name.split('(', 1)[0].lower()
            if base not in ('true', 'false'):
                symbols.add(base)
    strings = sum(len(re.findall(r'"(?:[^"\\]|\\.)*"', v)) for k, v in ctl['entries']
                  if k.startswith('trigger'))
    return {'groupCounts': dict(sorted(groups.items())), 'symbols': sorted(symbols),
            'stringLiterals': strings, 'literalOnly': not symbols}


def metadata_value(value):
    known={'left','right','p1','p2','front','back','screen','life','lifemax','gametime'}
    return value if re.fullmatch(r'[+\-]?\d+(?:\.\d+)?(?:\s*,\s*[+\-]?\d+(?:\.\d+)?){0,3}',value) or value.lower() in known else 'dynamic'


def metadata_reason(value):
    # Keep the explicit historical diagnostic classes, not arbitrary source expressions.
    if value == "'anim'" or re.fullmatch(
        r'(?:ambiguous duplicate source state|native adapter would shadow source state|no literal source command route to state) \d+', value):
        return value
    return '<redacted diagnostic>'


def static_analysis(members: dict, def_member: str, groups_doc: dict):
    sections, order, states, controllers = parse_source_files(members, def_member)
    state_defs = defaultdict(list)
    for st in states:
        state_defs[st['number']].append(st)
    for defs in state_defs.values():
        defs.sort(key=lambda s: (s['rank'], s['line']))

    duplicates = {}
    for number, defs in sorted(state_defs.items()):
        if len(defs) > 1:
            if number<0:
                duplicates[str(number)]={'selected':None,'suppressed':[],
                    'rule':'negative-state-precedence-unresolved',
                    'definitions':[{'member':d['member'],'line':d['line']} for d in defs]}
                continue
            duplicates[str(number)] = {
                'selected': {'member': defs[0]['member'], 'line': defs[0]['line']},
                'suppressed': [{'member': d['member'], 'line': d['line']} for d in defs[1:]],
                'rule': 'first definition in reference compile order wins',
            }

    # Controllers owned by duplicate positive states follow the selected definition only.
    selected_def = {num: defs[0] for num, defs in state_defs.items() if num >= 0}
    selected_keys = {num: (d['rank'], d['line']) for num, d in selected_def.items()}
    controllers = [c for c in controllers
                   if c['state'] < 0 or
                   (c.get('stateRank'), c.get('stateLine')) == selected_keys.get(c['state'])]

    edges = defaultdict(set)
    for ctl in controllers:
        if ctl['type'] in ('changestate', 'selfstate'):
            val = dict(ctl['entries']).get('value', '').strip()
            if re.fullmatch(r'-?\d+', val):
                edges[ctl['state']].add(int(val))

    def reachable(start):
        seen = {start}
        queue = [start]
        while queue:
            node = queue.pop()
            for target in edges.get(node, ()):
                if target not in seen:
                    seen.add(target)
                    queue.append(target)
        return sorted(seen)

    from_5900 = reachable(5900)

    opening_ctls = [c for c in controllers if c['state'] == 5900]
    opening_rows = []
    for ctl in opening_ctls:
        d = dict(ctl['entries'])
        row = {'line': ctl['line'], 'member': ctl['member'], 'type': ctl['type']}
        if any(k.startswith('trigger') for k, _ in ctl['entries']):
            row['conditionSummary'] = condition_summary(ctl)
        if ctl['type'] == 'varset':
            writes = {k: metadata_value(v) for k, v in ctl['entries'] if k != 'type' and not k.startswith('trigger')}
            row['writes'] = writes
            row['triggers'] = trigger_summary(ctl)
        elif ctl['type'] == 'changestate':
            val = d.get('value', '').strip()
            row['literalTarget'] = int(val) if re.fullmatch(r'-?\d+', val) else None
        elif ctl['type'] == 'explod':
            row['parameters'] = {k: metadata_value(v) for k, v in ctl['entries']
                                 if k in ('anim', 'ownpal', 'ontop', 'postype', 'id')}
        elif ctl['type'] in ('lifeset', 'varrangeset', 'changeanim'):
            val = d.get('value')
            row['triggerGroups'] = trigger_summary(ctl)['groupCounts']
            if val is not None:
                row['valueLiteral'] = val if re.fullmatch(r'-?\d+', val.strip()) else 'nonliteral'
            row['fieldNames'] = sorted({k for k, _ in ctl['entries']})
        opening_rows.append(row)

    # var(39) dataflow from the real AST scope: redirect wraps only its second arg.
    var39 = {'writes': [], 'localReads': [], 'redirectedReads': [], 'unknownReads': []}
    for ctl in controllers:
        d = dict(ctl['entries'])
        write_scope = ('redirectid:' + metadata_value(d['redirectid'])) if 'redirectid' in d else 'local'
        for k, v in ctl['entries']:
            if k == 'var(39)' and ctl['type'] == 'varset':
                var39['writes'].append({'member': ctl['member'], 'line': ctl['line'],
                                        'state': ctl['state'], 'value': metadata_value(v),
                                        'scope': write_scope})
            if not isinstance(v, str) or not VAR39_TOKEN.search(v):
                continue
            try:
                document = parse_expression(v).document()
            except Exception:
                var39['unknownReads'].append({
                    'member': ctl['member'], 'line': ctl['line'], 'state': ctl['state'],
                    'controller': ctl['type'], 'field': k,
                    'reason': 'expression-parse-error',
                })
                continue
            scopes, unknown_nodes = var39_scope_analysis(document)
            for scope in scopes:
                row = {'member': ctl['member'], 'line': ctl['line'], 'state': ctl['state'],
                       'controller': ctl['type'], 'field': k}
                if scope is None:
                    var39['localReads'].append(row)
                else:
                    row['redirectScope'] = scope
                    var39['redirectedReads'].append(row)
            if unknown_nodes:
                var39['unknownReads'].append({
                    'member': ctl['member'], 'line': ctl['line'], 'state': ctl['state'],
                    'controller': ctl['type'], 'field': k,
                    'reason': 'unsupported-ast-node',
                })
    # Only AST-confirmed local var(39) reads may count as global consumers.
    local_read_keys = {(row['member'], row['line'], row['field'])
                       for row in var39['localReads']
                       if str(row.get('field', '')).startswith('trigger')}
    consumers = [c for c in controllers
                 if c['state'] == -2 and c['type'] == 'lifeset'
                 and any((c['member'], c['line'], k) in local_read_keys
                         for k, _ in c['entries'] if k.startswith('trigger'))]
    var39['globalConsumers'] = [{
        'member': c['member'], 'line': c['line'], 'state': c['state'], 'type': c['type'],
        'ignorehitpause': metadata_value(dict(c['entries'])['ignorehitpause']) if 'ignorehitpause' in dict(c['entries']) else None,
        'triggerGroups': trigger_summary(c)['groupCounts'],
        'writesLifeField': 'value' in dict(c['entries']),
    } for c in consumers]

    state190 = {
        'selected': duplicates.get('190', {}).get('selected'),
        'suppressed': duplicates.get('190', {}).get('suppressed'),
        'selectedOutgoingLiteralTargets': sorted(edges.get(190, ())),
        'reachableFrom5900': 190 in from_5900,
        'state191': duplicates.get('191'),
    }
    unity = {
        'architecture': 'input-order fixed reference state compilation',
        'stateHeadsTotal': len(states),
        'positiveStateHeads': sum(1 for s in states if s['number'] >= 0),
        'globalStateHeads': sum(1 for s in states if s['number'] < 0),
        'distinctStateIds': len(state_defs),
        'duplicates': duplicates,
        'state190': state190,
        'state189ReachableFrom5900': 189 in from_5900,
        'predecessorsOf189': sorted({s for s, ts in edges.items() if 189 in ts}),
        'literalReachableFrom5900': from_5900,
        'openingControllers': opening_rows,
        'var39': var39,
        'groupsDocCounts': groups_doc['counts'],
    }
    return unity


def cluster_report(groups_doc):
    groups = {g['id']: g for g in groups_doc['groups']}
    assigned = {}
    errors = []
    for key, meta in CLUSTERS.items():
        for gid in meta['ids']:
            if gid not in groups:
                errors.append(f'{key}: unknown group {gid}')
            if gid in assigned:
                errors.append(f'duplicate assignment {gid}')
            assigned[gid] = key
    missing = sorted(set(groups) - set(assigned))
    if missing:
        errors.append('unassigned groups: ' + ','.join(missing))
    if errors:
        raise ValueError('; '.join(errors))
    result = []
    for key, meta in sorted(CLUSTERS.items(), key=lambda kv: kv[1]['order']):
        rows = [groups[g] for g in meta['ids']]
        positive = sorted({o for r in rows for o in r['sourceOwners'] if o >= 0})
        result.append({
            'cluster': key, 'title': meta['title'], 'classification': meta['classification'],
            'order': meta['order'], 'groupCount': len(rows),
            'occurrences': sum(r['occurrences'] for r in rows),
            'positiveOwnerStateCount': len(positive),
            'positiveOwnerStatesSample': positive[:20],
            'groupIds': meta['ids'],
            'categories': dict(sorted(Counter(r['category'] for r in rows).items())),
            'fields': dict(sorted(Counter(r['field'] for r in rows).items())),
            'acceptance': meta['acceptance'], 'regression': meta['regression'],
            'dependencies': meta['dependencies'],
        })
    return result


def compile_report(archive: Path, def_file: str, policy_path: Path, domain_path: Path, groups_doc: dict):
    sys.path.insert(0, str(ROOT / 'tools/MugenImporter'))
    from mugen_importer.combat import archive_inputs, compile_character, apply_archive_gaps
    from mugen_importer.source_ir import build_ir, summarize_gaps
    policy = json.loads(policy_path.read_text(encoding='utf-8-sig'))
    domain = json.loads(domain_path.read_text(encoding='utf-8-sig'))
    sources, air, missing, prov = archive_inputs(archive, def_file, act_request='def-default')
    ir = build_ir(sources, air)
    fighter, binding, report = compile_character(sources, air, policy, 'DependencyAudit',
                                                 'dependency-audit', source_domain=domain)
    apply_archive_gaps(fighter, binding, report, missing)
    summary = summarize_gaps(report['gaps'])
    computed_ids = {r['id'] for r in summary['roots']}
    doc_ids = {g['id'] for g in groups_doc['groups']}
    if computed_ids != doc_ids:
        raise ValueError('computed diagnostic groups differ from committed 72-group table')
    # Map gaps to owning state via statedef line intervals per member.
    states = [s for s in ir['states'] if s['number'] >= 0]
    by_member = defaultdict(list)
    for s in states:
        by_member[s['file']].append(s)
    for rows in by_member.values():
        rows.sort(key=lambda s: s['line'])

    def owner(member, line):
        rows = by_member.get(member, [])
        lines = [s['line'] for s in rows]
        idx = bisect.bisect_right(lines, line) - 1
        return rows[idx]['number'] if idx >= 0 else None

    root_for_gap = {}
    for root in summary['roots']:
        for idx in root['gapIndices']:
            root_for_gap[idx] = root['id']
    state_roots = defaultdict(set)
    state_root_counts = Counter()
    state_gap_rows = defaultdict(list)
    for idx, gap in enumerate(report['gaps']):
        st = owner(gap['file'], gap['line'])
        if st is None:
            continue
        gid = root_for_gap[idx]
        state_roots[st].add(gid)
        state_root_counts[st] += 1
        state_gap_rows[st].append((gid, gap['field'], metadata_reason(gap['reason'])))
    anim_id = 'e46672ba54f568cf'
    shadow_id = 'd853eafd6d538252'
    nonneg = sorted({s['number'] for s in states})
    payload = {
        'parseIssueSites': len(ir['parseIssues']),
        'groupsDocCounts': groups_doc['counts'],
        'computedRootGroups': len(summary['roots']),
        'computedGapOccurrences': summary['occurrences'],
        'computedUpstreamConsequences': summary['upstreamConsequences'],
        'nonnegativeDistinctStates': len(nonneg),
        'statesWithFirstFailureGap': len([n for n in nonneg if n in state_roots]),
        'statesWithoutGap': len([n for n in nonneg if n not in state_roots]),
        'singleRootStates': len([n for n in nonneg if len(state_roots.get(n, ())) == 1]),
        'onlyAnimOmittedRootStates': sorted(n for n in nonneg if state_roots.get(n) == {anim_id}),
        'onlyShadowState0RootStates': sorted(n for n in nonneg if state_roots.get(n) == {shadow_id}),
        'state5900Gaps': [list(x) for x in state_gap_rows.get(5900, [])],
        'state190Gaps': [list(x) for x in state_gap_rows.get(190, [])],
        'state191Gaps': [list(x) for x in state_gap_rows.get(191, [])],
        'state189Gaps': [list(x) for x in state_gap_rows.get(189, [])],
        'topStateGapCounts': [list(x) for x in state_root_counts.most_common(5)],
    }
    return json.loads(json.dumps(payload, ensure_ascii=False))


def build_static_opening_findings(unity):
    """Generate redacted findings from analyzed metadata, not fixed per-line prose."""
    summary = []
    changes = [c for c in unity['openingControllers'] if c['type'] == 'changestate']
    if changes:
        targets = sorted({c['literalTarget'] for c in changes if c.get('literalTarget') is not None})
        summary.append(
            f"State 5900 literal ChangeState targets={targets}; literal reachable set="
            f"{unity['literalReachableFrom5900']}; state189ReachableFrom5900="
            f"{unity['state189ReachableFrom5900']}; predecessorsOf189="
            f"{unity['predecessorsOf189']}.")
    if unity['duplicates']:
        parts = []
        for number, dup in sorted(unity['duplicates'].items()):
            sel = dup['selected']
            sup = dup['suppressed']
            parts.append(
                f"{number}: selected={sel['member'].rsplit('/', 1)[-1]}:{sel['line']} "
                f"suppressed=[{', '.join(x['member'].rsplit('/', 1)[-1] + ':' + str(x['line']) for x in sup)}]")
        summary.append('Duplicate positive states follow first-definition-in-compile-order: '
                       + '; '.join(parts) + '.')
    for ctl in unity['openingControllers']:
        if ctl['type'] == 'varset' and 'conditionSummary' in ctl:
            cs = ctl['conditionSummary']
            groups_text = '; '.join(f"{k}=" + ' & '.join(v) for k, v in cs['groups'].items())
            summary.append(
                f"State 5900 controller line {ctl['line']} writes={ctl.get('writes')} under "
                f"{len(cs['groups'])} trigger groups (AST redacted): {groups_text}; "
                f"symbols={cs['symbols']}; redirectTargets={cs['redirectTargets']}; "
                f"stringLiterals={cs['stringLiterals']}; unknown="
                f"{cs['unknownNodes'] + cs['parseErrors']}.")
    flow = unity['var39']
    summary.append(
        f"var(39) AST scope flow: writes={len(flow['writes'])}, "
        f"localReads={len(flow['localReads'])}, redirectedReads={len(flow['redirectedReads'])}, "
        f"unknownReads={len(flow['unknownReads'])}. Redirected opponent slots and helper "
        "fvar(39) are distinct from the local flag.")
    summary.append(
        "This artifact is static/AST metadata analysis; runtime symbol support, complete "
        "engine execution and pixel playback are not verified here.")
    return {'source': 'generated-from-static-analysis', 'summary': summary}


def build_evidence(groups_path: Path, archive: Path | None, def_file: str = 'Terry-KOF98.def',
                   policy_path: Path | None = None, domain_path: Path | None = None):
    groups_doc = json.loads(groups_path.read_text(encoding='utf-8'))
    if len(groups_doc['groups']) != 72:
        raise ValueError('expected 72 diagnostic groups')
    clusters = cluster_report(groups_doc)
    result = {
        'schemaVersion': 1,
        'tool': 'R19C dependency audit and roadmap evidence',
        'groupsDocument': {
            'counts': groups_doc['counts'],
            'groupCount': len(groups_doc['groups']),
            'categoryCounts': dict(sorted(Counter(g['category'] for g in groups_doc['groups']).items())),
        },
        'hitDefAttrStatus': HITDEFATTR_STATUS,
        'clusters': clusters,
        'clusterTotals': {
            'groups': sum(c['groupCount'] for c in clusters),
            'occurrences': sum(c['occurrences'] for c in clusters),
            'classificationCounts': dict(sorted(Counter(c['classification'] for c in clusters).items())),
        },
        'versionOrdering': [
            '0: pending final integration review only (HitDefAttr B; no new work)',
            '1-2: source-order duplicate/state-header capability; re-audit first',
            '3-4: State 0 terminal contract; PalFX/ownpal proof per D evidence',
            '5-7: object fields/identity/target transfer/attack suppression',
            '8-10: CMD route engine, variable-bank proofs, runtime expressions',
            '11-12: global controller engine, runtime type adapters',
            '98-99: explicitly unsupported/invalid; cascade items never counted independently',
        ],
        'runtimeAcceptancePerformed': False,
    }
    if archive is not None:
        raw = archive.read_bytes()
        if sha256(raw) != TERRY_SHA256:
            raise ValueError('unexpected archive SHA-256')
        with zipfile.ZipFile(archive) as zf:
            members = {n: zf.read(n) for n in zf.namelist() if not n.endswith('/')}
        def_member = next(n for n in sorted(members)
                          if n.rsplit('/', 1)[-1].lower() == def_file.lower())
        result['archiveSha256'] = sha256(raw)
        result['unity'] = static_analysis(members, def_member, groups_doc)
        if policy_path and domain_path:
            result['reportAnalysis'] = compile_report(archive, def_file, policy_path, domain_path, groups_doc)
    if 'unity' in result:
        result['staticOpeningFindings'] = build_static_opening_findings(result['unity'])
    else:
        result['staticOpeningFindings'] = {
            'source': 'not-generated',
            'archiveProvided': False,
            'summary': ['No archive supplied; archive-sourced opening evidence was not generated.'],
        }
    return result


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--groups', type=Path,
                   default=ROOT / 'docs/r19c/hitdefattr-dependency-groups.json')
    p.add_argument('--archive', type=Path)
    p.add_argument('--def-file', default='Terry-KOF98.def')
    p.add_argument('--policy', type=Path)
    p.add_argument('--domain', type=Path)
    p.add_argument('--out', type=Path)
    args = p.parse_args(argv)
    result = build_evidence(args.groups, args.archive, args.def_file, args.policy, args.domain)
    text = json.dumps(result, ensure_ascii=False, indent=2) + '\n'
    if args.out:
        args.out.parent.mkdir(parents=True, exist_ok=True)
        args.out.write_text(text, encoding='utf-8')
    print(json.dumps({'groups': result['groupsDocument']['groupCount'],
                      'clusters': len(result['clusters']),
                      'clusterTotals': result['clusterTotals'],
                      'hitDefAttr': result['hitDefAttrStatus']}, ensure_ascii=False, indent=2))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
