"""Recompute every reference object graph; source and full diagnostics stay in private output.

The public report describes dependency metadata, never source text, pictures or generated character data.
Kind support is deliberately separate from admission of an actual source instruction or complete graph.
"""
import argparse
from collections import Counter,defaultdict
import hashlib
import json
from pathlib import Path
import sys

ROOT=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(ROOT/'tools/MugenImporter'))
from mugen_importer.combat import archive_inputs,compile_character,apply_archive_gaps
from mugen_importer.source_ir import build_ir

# Runtime families with implemented bounded domains, not permission to translate arbitrary parameters.
BOUNDED={'varset','varadd','parentvarset','parentvaradd','changestate','selfstate','destroyself','null',
         'velset','veladd','velmul','posset','posadd','turn','bindtoroot','playsnd','explod','removeexplod',
         'assertspecial','hitdef','helper','lifeset'}
BATTLE={'hitdef','projectile','targetstate','targetbind','targetvelset','targetveladd','targetlifeadd','targetpoweradd',
        'hitby','nothitby','hitoverride','hitvelset','hitfallset','hitfallvel','hitfalldamage','hitadd','movehitreset','reversaldef'}
PRESENT={'explod','removeexplod','modifyexplod','explodbindtime','playsnd','stopsnd','palfx','allpalfx','bgpalfx',
         'afterimage','afterimagetime','angleadd','angleset','angledraw','trans','sprpriority','envshake','envcolor','assertspecial'}
NEXT={
 'hitdef':'通用对象 HitDef 激活捕获与多状态攻防（复用根的动态载荷与接触纪元）',
 'projectile':'源 Projectile 到既有原生投射物的有界映射与所有权查询',
 'targetstate':'精确 Target 归属、借用状态库与受控状态交接',
 'targetbind':'通用 Target 绑定与相互绑定防护',
 'hitby':'受击资格与时间窗（复用普通动作无敌/护甲）',
 'nothitby':'受击资格与时间窗（复用普通动作无敌/护甲）',
 'hitoverride':'受击覆盖路由与真实接触响应',
 'statetypeset':'对象状态轴切换与状态机/碰撞姿态一致性',
 'sprpriority':'通用源精灵层次与排序',
 'changeanim':'有状态动画切换、继承与资源校验',
 'changeanim2':'借用动画库的所有权与呈现',
 'modifyexplod':'效果参数更新、变换、层次及有界资源继承',
 'palfx':'实例/共享色效与出生映射',
 'afterimage':'只读历史姿态采样与受限残影',
 'assertspecial':'逐旗标的战斗/场景作用域与复位',
 'explod':'效果速度/缩放/透明/层次/屏幕坐标的逐字段语义',
 'helper':'多位点/父子作用域/创建资格与已闭合对象体链接',
}

def walk(node):
    if not isinstance(node,dict):return
    if 'kind' in node:yield node
    for a in node.get('args',()):yield from walk(a)

def redirect_scope(node):
    # The expression IR also uses comma nodes for ordinary parameter tuples.
    # Only a real source scope belongs in the redirection dependency inventory.
    left=node.get('args',[{}])[0]
    value=left.get('value')
    if left.get('kind')=='symbol' and value in ('root','parent','enemy','enemynear','p2','partner','target'):
        return value
    if left.get('kind')=='call' and value in ('helper','playerid','target','enemynear','partner'):
        return value
    return None

def audit(sources,air,report):
    ir=build_ir(sources,air);states={s['number']:s for s in ir['states']}
    installed=set(report.get('coverage',{}).get('objectGenerated',()))
    closed=set(report.get('coverage',{}).get('dependencyClosed',()))
    local=set(map(int,report.get('localObjectStateProducts',{})))
    rows=[]
    for component in report['objectComponents']['components']:
        group=set(component['states']);controllers=[c for n in group if n in states for c in states[n]['controllers']]
        kinds=Counter(c['type'] for c in controllers);calls=Counter();symbols=Counter();slots=set();redirects=set();root_slots=set();helper_ids=set()
        for c in controllers:
            docs=[c.get('condition'),*[e.get('ast') for e in c.get('expressions',())]]
            for doc in docs:
                for n in walk(doc):
                    if n['kind']=='call':
                        calls[n['value']]+=1
                        if n['value'] in ('var','fvar') and n.get('args') and n['args'][0].get('kind')=='number':slots.add(n['value']+'('+n['args'][0]['value']+')')
                    elif n['kind']=='symbol':symbols[n['value']]+=1
                    elif n['kind']=='redirect':
                        redirect=redirect_scope(n)
                        if redirect is None:continue
                        redirects.add(redirect)
                        operand=n.get('args',[{},{}])[1]
                        if redirect in ('root','parent') and operand.get('kind')=='call' and operand.get('value') in ('var','fvar') and operand.get('args'):
                            root_slots.add(redirect+'.'+operand['value']+'('+operand['args'][0].get('value','dynamic')+')')
                    if n['kind']=='call' and n['value']=='helper' and n.get('args') and n['args'][0].get('kind')=='number':helper_ids.add(n['args'][0]['value'])
        incoming={s['number'] for s in ir['states'] if s['number'] not in group and any(group.intersection(c['stateDependencies']) for c in s['controllers'])}
        outgoing={d for c in controllers for d in c['stateDependencies'] if d>=0 and d not in group}
        creators=[{'owner':c['ownerState'],'entry':c['entryState'],'sourceId':c['sourceId'],
                   'lowered':i not in component['unloweredCreationSites']} for i,c in enumerate(component['creators'])]
        uncertain=[k for k in sorted(kinds) if k not in BOUNDED]
        birth_palette=any('ownpal' in dict(c['entries']) for s in ir['states'] for c in s['controllers'] if c['type']=='helper' and group.intersection(c['stateDependencies']))
        abilities={NEXT[k] for k in kinds if k in NEXT}
        if component['blockedCreatorOwners']:abilities.add('真实根状态准入、有序副作用与后继状态闭合')
        if birth_palette:abilities.add('创建者调色板观察、动态映射与出生资源归属')
        if 'fvar' in calls:abilities.add('动态源浮点表达式与值域（超出已支持精确整数子域）')
        if 'command' in symbols:abilities.add('源命令缓存与独立输入采样')
        if helper_ids:abilities.add('外部 Helper 提供者及其真实创建/全局来源闭合')
        expressions={
            'boundedRuntimeFamilies':sorted(set(calls)&{'var','fvar','ifelse','cond','abs','animelemtime','numhelper','numexplod'}),
            'sourceCallsRequiringDomainProof':sorted(set(calls)-{'var','ifelse','cond','abs','animelemtime','numhelper','numexplod'}),
            'symbols':sorted(symbols),'slots':sorted(slots),'redirects':sorted(redirects)}
        data={'states':sorted(group),'controllerKinds':dict(sorted(kinds.items())),
              'boundedImplementedControllerFamilies':sorted(set(kinds)&BOUNDED),'unsupportedControllerKinds':uncertain,
              'locallyGeneratedStates':sorted(group&local),'completeInstructionAdmission':False,
              'expressions':expressions,'unclosedPredecessors':sorted(incoming-closed-installed),
              'unclosedSuccessors':sorted(outgoing-closed-installed),'creationEntries':creators,
              'globalAndInputDependencies':{'slots':sorted(slots),'redirects':sorted(redirects),
                  'rootSlots':sorted(root_slots),'externalHelperIds':sorted(helper_ids),'commands':calls.get('command',0)+symbols.get('command',0),
                  'globalControllerCount':sum(len(s['controllers']) for s in ir['states'] if s['number'] in (-1,-2,-3))},
              'presentationDependencies':{'actions':component['animations'],'missingActions':component['missingActions'],
                  'incompleteSpriteActions':component['incompleteSpriteReferences'],'needsSound':'playsnd' in kinds,
                  'needsPalette':birth_palette or any('pal' in k for k in kinds) or any('ownpal' in dict(c['entries']) for c in controllers)},
              'neededGenericCapabilities':sorted(abilities),
              'dependencyClasses':{'battleCritical':sorted(set(kinds)&BATTLE)+(['变量/输入/全局来源闭合'] if slots or redirects else []),
                  'presentationCritical':sorted(set(kinds)&PRESENT),
                  'performanceSpecific':['胜利入口与真实后继准入'] if any(c['owner'] in (180,181,182,183,184) for c in creators) else []},
              'reuseForCombat':'高：攻击、受击或动态数据链' if set(kinds)&BATTLE or slots or redirects else '中：通用实例、动画与呈现生命周期',
              'dependencyClosed':component['dependencyClosed'],'finalLinked':component['finalLinked']}
        rows.append(data)
    return {'parsedStates':len([n for n in states if n>=0]),'localPrograms':len(local),'completeGraphs':sum(r['dependencyClosed'] for r in rows),
            'totalGraphs':len(rows),'finalLinkedGraphs':sum(r['finalLinked'] for r in rows),'graphs':rows}

def public_markdown(result):
    def listing(values):return '、'.join(map(str,values)) or '无'
    lines=['# R19-F37：截至 F36 的全对象图依赖复核','',
        f"同一授权 ZIP、完整 DEF、默认 ACT4 与原策略重新转换：解析 {result['parsedStates']} 状态，局部程序 {result['localPrograms']}，完整依赖闭合 {result['completeGraphs']}/{result['totalGraphs']}，最终链接图 {result['finalLinkedGraphs']}。",'',
        '**“具备受限实现”仅表示运行时有该控制器/表达式家族，不代表本源参数、前置来源或单条控制器已准入。除明确列出的局部程序外，没有把库存类型计作生成结果。** 以下只含依赖元数据；源码、完整诊断、局部产物与资产保留在私有输出。','']
    for i,g in enumerate(result['graphs'],1):
        e=g['expressions'];p=g['presentationDependencies'];d=g['dependencyClasses']
        lines += [f"## 图 {i}：状态 {listing(g['states'])}",'',
            '| 项目 | 当前结果 |','|---|---|',
            '| 具备受限实现的控制器 | '+listing(g['boundedImplementedControllerFamilies'])+' |',
            '| 未支持控制器 | '+listing(g['unsupportedControllerKinds'])+' |',
            '| 具备受限实现的表达式家族 | '+listing(e['boundedRuntimeFamilies'])+' |',
            '| 源符号（仍需各自上下文证明） | '+listing(e['symbols'])+' |',
            '| 仍需证明的函数/重定向 | '+listing(e['sourceCallsRequiringDomainProof'])+'；'+listing(e['redirects'])+' |',
            '| 本图局部程序 / 完整图 / 最终链接 | '+listing(g['locallyGeneratedStates'])+f" / {g['dependencyClosed']} / {g['finalLinked']} |",
            '| 未闭合前驱 / 后继 | '+listing(g['unclosedPredecessors'])+' / '+listing(g['unclosedSuccessors'])+' |',
            '| 创建入口 | '+listing([f"{c['owner']}→{c['entry']} (ID {c['sourceId']}, 已转换位点={c['lowered']})" for c in g['creationEntries']])+' |',
            '| 全局/输入 | 源槽 '+listing(e['slots'])+'；父/根槽 '+listing(g['globalAndInputDependencies']['rootSlots'])+'；外部 Helper '+listing(g['globalAndInputDependencies']['externalHelperIds'])+'；重定向 '+listing(e['redirects'])+f"；命令观察 {g['globalAndInputDependencies']['commands']}；全局控制器库存 {g['globalAndInputDependencies']['globalControllerCount']}（全语料共享依赖，非本图已通过数） |",
            '| 表现资源 | AIR '+listing(p['actions'])+'；缺 AIR '+listing(p['missingActions'])+'；精灵引用不完整 AIR '+listing(p['incompleteSpriteActions'])+f"；声音={p['needsSound']}，调色={p['needsPalette']} |",
            '| 战斗关键 | '+listing(d['battleCritical'])+' |',
            '| 表现关键 | '+listing(d['presentationCritical'])+' |',
            '| 仅特定演出使用 | '+listing(d['performanceSpecific'])+' |',
            '| 预计公共能力 | '+listing(g['neededGenericCapabilities'])+' |',
            '| 对其他战斗动作复用 | '+g['reuseForCombat']+' |','']
    lines += ['## 下一批最短路径','',
        '1. **对象攻击状态机与动态 HitDef**：先复用根攻击现有的六字段激活捕获、接触纪元和无效值拒绝，再让普通独立攻击对象使用同一载荷。先用原创普通攻击/特殊技/对象攻击验证，不以某个胜利分支为目标。',
        '2. **真实输入与根全局准入**：按准确创建者、源顺序、命令缓存和槽值域闭合输入对象；它同时解除普通派生、近身招式和动态暂停读值的前置链。',
        '3. **受击资格与 Target 所有权**：先做有限时间窗 HitBy/NotHitBy/HitOverride，再做精确 Target 绑定/状态交接。可复用普通动作无敌、护甲、投技与捕获式特殊技。',
        '4. **按需求补表现字段**：Explod 速度/变换/透明/层次、ChangeAnim、实例色效。它们是战斗与演出的共享能力；当前静态内嵌/选中 ACT 不能替代动态映射。',
        '', '现阶段真实完整对象图仍未闭合。F34–F36 的原创通过不填入上述真实链接/运行数；原包和资源不发布。F38 将以同一原创输入验证完整战斗配置，并保留 F23–F33 回归。']
    return '\n'.join(lines)+'\n'

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--archive',type=Path,required=True);p.add_argument('--def-file',required=True)
    p.add_argument('--private-out',type=Path,required=True);p.add_argument('--public-report',type=Path)
    a=p.parse_args();a.private_out.mkdir(parents=True,exist_ok=False)
    sources,air,missing,provenance=archive_inputs(a.archive,a.def_file,act_request='def-default')
    read=lambda path:json.loads((ROOT/path).read_text(encoding='utf-8'))
    policy=read('tests/fixtures/generic-import/policy.json');policy['attack']=read('tools/R19D/native-combat-policy.json');policy['attack'].pop('note',None)
    policy['binding']=read('tools/MugenImporter/profiles/terry98.binding.json')
    domain=read('tests/fixtures/whole-import/domain.json')
    domain['sourceObjects']={**domain.get('sourceObjects',{}),'schemaVersion':2}
    f,b,r=compile_character(sources,air,policy,'CoverageAudit','coverage-audit',source_domain=domain);apply_archive_gaps(f,b,r,missing)
    result=audit(sources,air,r);result['inputFingerprints']=provenance
    result['policySha256']=hashlib.sha256(json.dumps(policy,sort_keys=True).encode()).hexdigest()
    for leaf,value in [('import-report.json',r),('graph-audit.json',result)]:
        (a.private_out/leaf).write_text(json.dumps(value,ensure_ascii=False,indent=2),encoding='utf-8')
    if a.public_report:a.public_report.write_text(public_markdown(result),encoding='utf-8')
    print(json.dumps({k:v for k,v in result.items() if k not in ('graphs','inputFingerprints')},ensure_ascii=False))

if __name__=='__main__':main()
