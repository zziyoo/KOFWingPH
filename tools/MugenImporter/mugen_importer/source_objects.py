"""F6 bounded linker: translate source-authored objects, not F1 audit projections."""
from collections import defaultdict
from contextlib import contextmanager
from copy import deepcopy
from fractions import Fraction
from dataclasses import dataclass, field
from typing import TYPE_CHECKING

if TYPE_CHECKING:
    from .winner_outro import Winner
import hashlib
import re
from .source_text import source_lines

from .combat import frac, rectangle
from .combat_profile import ast_document, constant, lower_expression, runtime_document, split_values
from .expressions import Expr, parse_expression
from .object_evidence import locations
from .state200 import collision_boxes


class ObjectGap(ValueError):
    def __init__(self, row, field, reason):
        self.row, self.field = row, field
        super().__init__(reason)


def expect(ok, row, field, reason):
    if not ok:
        raise ObjectGap(row, field, reason)


def literal(text, row, field, reason="literal source integer required"):
    expect(isinstance(text,str) and re.fullmatch(r"-?[0-9]{1,9}", text),row,field,reason)
    return int(text)


def clauses(expr, operator):
    if expr.kind in ('binary','group') and expr.value == operator:
        return [term for child in expr.args for term in clauses(child,operator)]
    return [expr]


def cond(row):
    expect(row.get("condition") is not None,row,"trigger","unparsed source predicate")
    return ast_document(row["condition"])


def clock(row, symbol):
    expr=cond(row)
    expect(expr.kind=="binary" and expr.value=="=" and expr.args[0]==Expr("symbol",symbol)
           and expr.args[1].kind=="number",row,"trigger","unsupported literal "+symbol+" phase")
    return literal(expr.args[1].value,row,"trigger")


def owned_parent_predicate(expr,total,initial):
    """Check the unlowered tree; a dead branch must not hide an unproved read."""
    def integer(n):
        if n.kind=='number' and not n.args and re.fullmatch(r'-?[0-9]+',n.value):
            v=int(n.value)
            return v if -2147483648<=v<=2147483647 else None
        if n.kind=='unary' and n.value in ('+','-') and len(n.args)==1 and n.args[0].kind=='number':
            v=integer(n.args[0])
            return (-v if n.value=='-' else v) if v is not None and v>=0 else None
        return None
    def local(n):
        if n.kind!='call' or n.value!='var' or len(n.args)!=1:return False
        a=n.args[0]
        if a.kind!='number' or a.args or not re.fullmatch(r'0|[1-9][0-9]?',a.value):return False
        k='var('+a.value+')'
        return int(a.value)<60 and k in initial
    def allowed(n):
        if n.kind=='number':return integer(n) in (0,1)
        if local(n):return True
        if n.kind=='unary' and n.value=='!' and len(n.args)==1:return allowed(n.args[0])
        if n.kind in ('group','binary') and n.value in ('&&','||') and len(n.args)==2:
            return all(allowed(a) for a in n.args)
        if n.kind=='binary' and n.value in ('=','!=') and len(n.args)==2:
            a,b=n.args
            if a==Expr('symbol','time'):
                t=integer(b)
                return n.value=='=' and b.kind=='number' and t is not None and 0<=t<total
            return local(a) and integer(b) is not None or local(b) and integer(a) is not None
        return False
    return allowed(expr)


def owned_parent_select(raw):
    """Exact two-seat parent TeamSide selection of canonical own integer slots."""
    try:expr=parse_expression(raw)
    except ValueError:return None
    if expr.kind!='call' or expr.value!='ifelse' or len(expr.args)!=3:return None
    cmp,yes,no=expr.args
    if (cmp.kind!='binary' or cmp.value!='=' or len(cmp.args)!=2 or
        cmp.args[0]!=Expr('redirect','',(Expr('symbol','parent'),Expr('symbol','teamside'))) or
        cmp.args[1] not in (Expr('number','1'),Expr('number','2'))):return None
    def slot(x):
        if (x.kind=='call' and x.value=='var' and len(x.args)==1 and x.args[0].kind=='number' and
            not x.args[0].args and re.fullmatch(r'(?:0|[1-9][0-9]?)',x.args[0].value) and int(x.args[0].value)<60):
            return Expr('symbol','var('+x.args[0].value+')')
        return None
    a,b=slot(yes),slot(no)
    if a is None or b is None or a==b:return None
    return Expr('ownedparentselect','',(cmp.args[1],a,b))


def validate_owned_parent_selects(parsed,predicate_limit,bounds):
    # Both IFELSE operands are evaluated by the native engine. Require one
    # earlier exact Time=0 literal writer per operand and no competing writer.
    writers=defaultdict(list)
    selected=[]
    for i,(c,kind,expr,slot,value) in enumerate(parsed):
        if kind=='varset':
            writers[slot].append((i,c,expr,value))
            if isinstance(value,Expr) and value.kind=='ownedparentselect':selected.append((i,c,expr,slot,value))
    expect(bool(selected),parsed[0][0],'value','parent-select scope needs an exact source selection')
    for index,c,expr,slot,value in selected:
        expect(len(writers[slot])==1 and dict(c['entries']).get('persistent','1') in ('0','1') and
               0<=clock(c,'time')<predicate_limit,c,'value','parent selection needs a unique exact clocked writer')
        for branch in value.args[1:]:
            src=branch.value
            rows=writers[src]
            expect(src!=slot and len(rows)==1,c,'value','parent selection operand requires one distinct literal writer')
            order,row,guard,lit=rows[0]
            expect(order<index and guard==parse_expression('Time=0') and type(lit) is int and
                   dict(row['entries']).get('persistent','1') in ('0','1'),c,'value',
                   'parent selection operand must be established by an earlier exact Time=0 literal store')
            bounds[slot].append(lit)


def variable(row, values):
    expect(("v" in values) != ("fv" in values) or len(
        [k for k in values if re.fullmatch(r"var\([0-9]+\)",k)]) == 1,
           row,"variable","one declared integer object variable required")
    if "v" in values and "fv" not in values:
        slot=literal(values["v"],row,"v")
        expr=values.get("value")
        keys={"v","value"}
    else:
        refs=[k for k in values if re.fullmatch(r"var\([0-9]+\)",k)]
        expect(len(refs)==1,row,"variable","unsupported float or indirect object slot")
        slot=int(refs[0][4:-1])
        expr=values[refs[0]]
        keys=set(refs)
    expect(0<=slot<=59 and isinstance(expr,str),row,"variable","unsupported integer object slot/value")
    return "var("+str(slot)+")",expr,keys


def clean(row, allowed, *, independent_pause=False):
    keys=[k for k,_ in row["entries"] if not k.startswith("trigger")]
    expect(len(keys)==len(set(keys)),row,"controller","duplicate object controller field")
    extra=set(keys)-set(allowed)-{"type","persistent","ignorehitpause"}
    expect(not extra,row,"controller","unmapped object controller fields: "+str(sorted(extra)))
    v=dict(row["entries"])
    expect((v.get("persistent","1") in ("0","1") or row["type"]=="helper" and re.fullmatch(r"\d{1,3}",v.get("persistent","1")) and 2<=int(v["persistent"])<=128) and v.get("ignorehitpause","0") in (("0","1") if independent_pause else ("0",)),
           row,"pause","unmapped source object persistence/pause")
    return v


def command_ref(expr):
    if (expr.kind,expr.value)==("binary","=") and expr.args[0]==Expr("symbol","command") and expr.args[1].kind=="string":
        return expr.args[1].value


def helper_ref(expr):
    if expr.kind=="redirect" and len(expr.args)==2:
        selector, ref=expr.args
        if selector.kind=="call" and selector.value=="helper" and len(selector.args)==1 and selector.args[0].kind=="number" and re.fullmatch(r"\d{1,9}",selector.args[0].value):
            return int(selector.args[0].value),ref


@dataclass
class ObjectLink:
    ir: dict
    original: dict
    sources: dict
    air: str
    nodes: dict = field(default_factory=dict)
    edges: list = field(default_factory=list)
    gaps: list = field(default_factory=list)
    parsed_bodies: set = field(default_factory=set)
    blocked_targets: set = field(default_factory=set)
    definitions: dict = field(default_factory=dict)
    rules: list = field(default_factory=list)
    command_routes: list = field(default_factory=list)
    slots: dict = field(default_factory=dict)
    creations: dict = field(default_factory=dict)
    physical: dict = field(default_factory=dict)
    global_order: dict = field(default_factory=dict)
    global_controllers: list = field(default_factory=list)
    root_ranges: dict = field(default_factory=dict)
    native_opening_random_ranges: dict = field(default_factory=dict)
    root_identity: dict | None = None
    identity_pair: bool = False
    root_palette_enabled: bool = False
    palette_pending: list = field(default_factory=list)
    root_palette_writes: list = field(default_factory=list)
    round_entry: dict | None = None
    native_integers: dict | None = None
    native_integer_proof: dict | None = None
    palette_bootstrap: dict | None = None
    palette_value_range: tuple | None = None
    palette_source_target: int | None = None
    opening_config: object | None = None
    opening_config_capture: tuple | None = None
    opening_retirement: object | None = None
    global_pending: list = field(default_factory=list)
    prefix_copies: list = field(default_factory=list)
    move_guards: dict = field(default_factory=dict)
    winner: "Winner | None" = None
    winner_result_slot: str | None = None
    native_state: int | None = None
    schema_version: int = 1
    root_only: bool = False
    own_minus_three: bool = False
    own_minus_three_with_root_creators: bool = False
    repeat_owned_root_creator: bool = False
    repeat_owned_root_creator_clock: bool = False
    repeat_owned_root_parent_write: bool = False
    repeat_owned_root_parent_predicate: bool = False
    repeat_owned_local_predicate_store: bool = False
    repeat_owned_local_header_defaults: bool = False
    repeat_owned_local_independent_air: bool = False
    repeat_owned_local_parent_select: bool = False
    repeat_owned_local_retained_outro: bool = False
    repeat_owned_local_nonretiring_neutral: bool = False
    repeat_owned_local_single_transition: bool = False
    repeat_owned_local_inherited_animation: bool = False
    repeat_owned_local_explicit_animation_restart: bool = False
    isolated_phase_inherited_animation: int | None = None
    isolated_phase_source_id: int | None = None
    isolated_phase_body: int | None = None
    isolated_phase_successor: int | None = None
    global_phases: dict = field(default_factory=dict)
    source_locations: dict = field(default_factory=dict)
    clips: dict = field(default_factory=dict)
    local_programs: dict = field(default_factory=dict)
    birth_palettes: dict = field(default_factory=dict)
    component_audit: tuple | None = None
    action_sites: dict = field(default_factory=dict)
    creator_presentation: dict = field(default_factory=dict)
    float_states: set = field(default_factory=set)
    alternate_definitions: dict = field(default_factory=dict)
    phases: dict = field(default_factory=dict)
    sounds: dict = field(default_factory=dict)
    round_exit: dict | None = None
    receiver_air: dict = field(default_factory=dict)
    attack_state_objects: set = field(default_factory=set)

    def all_definitions(self):return [*self.definitions.values(),*self.alternate_definitions.values()]

    def site(self,row,key=None):
        file=row["file"]; idx=row["line"]
        if file not in self.source_locations:
            self.source_locations[file]=locations(self.sources[file])
        anchors,fields=self.source_locations[file]
        site=dict(file=file,line=anchors.get(idx,idx),controllerLine=idx,
                  sourceSha256=self.original["sourceFiles"][file])
        if key:
            n=next((n for n,(name,_) in enumerate(row["entries"]) if name==key), None)
            indexes=fields.get(idx,[])
            if n is not None and n<len(indexes):site["fieldLine"]=indexes[n]
            site["field"]=key
        return site

    def node(self,key,kind,row,**data):
        self.nodes[key]={"id":key,"kind":kind,"site":self.site(row),**data}
        return key

    def animation(self,anim):
        key=f"air:{anim}"
        if key not in self.nodes:
            first=next((i for i,line in enumerate(source_lines(self.air),1) if
                        re.fullmatch(r"\s*\[\s*Begin\s+Action\s+"+str(anim)+r"\s*\]\s*",
                                     line.partition(";")[0],re.I)),None)
            self.nodes[key]={"id":key,"kind":"air-action","animation":anim,"site":{
                "file":"AIR","line":first,"sourceSha256":hashlib.sha256(self.air.encode()).hexdigest()}}
        return key

    def edge(self,kind,src,dst,row,key=None,phase=None):
        self.edges.append(dict(kind=kind,source=src,target=dst,site=self.site(row,key),phase=phase))

    def failure(self,error,stage="objectLink"):
        self.gaps.append({**self.site(error.row,error.field),"field":error.field,
                          "reason":str(error),"stage":stage,"severity":"blocking"})

    @contextmanager
    def checking(self, stage, target=None, *, object_state=None):
        """Isolate one proof obligation; a failed proof always vetoes final linking."""
        try:
            yield
        except ObjectGap as error:
            self.failure(error, stage)
            if object_state is not None:self.gaps[-1]["objectState"]=object_state
            if target in self.parsed_bodies:self.blocked_targets.add(target)

    def helper_state_read(self,sid):
        from .object_states import targets
        nums=targets(self.definitions[sid])
        # A paired recipient can borrow an opponent's state numbers, which are
        # not known during a one-archive import. Don't promise the local range.
        lo,hi=(0,2147483647) if self.transfer_runtime and sid in self.hit_state_objects else (min(nums),max(nums))
        return Expr('objectstate','',(constant(sid),constant(lo),constant(hi)))

    def resolve_operand(self,state,controller,field,expr):
        from . import source_global_bank as bank
        if self.schema_version==2 and bank.slot_ref(expr) in self.root_ranges:
            key=f"dynamic:{state}:{controller['file']}:{controller['line']}:{field}"
            self.node(key,"dynamic-attack-field",controller,field=field)
            self.edge("contains",f"state:{state}",key,controller,field,"hitdef-activation")
            return bank.read(expr,self,controller,field,key,"hitdef-activation/live-root")
        ref=helper_ref(expr)
        if ref:
            sid,value=ref
            expect(sid in self.creations,controller,field,"missing or ambiguous owned source object ID "+str(sid))
            target,_,_,_=self.creations[sid]
            if value==Expr("symbol","stateno"):
                expect(sid in self.definitions,controller,field,"object state range depends on ungenerated states")
                dst="object:"+str(target);out=self.helper_state_read(sid)
                edge="reads-object-state"
            else:
                expect(value.kind=="call" and value.value=="var" and len(value.args)==1 and
                       value.args[0].kind=="number" and re.fullmatch(r"\d{1,2}",value.args[0].value),
                       controller,field,"unsupported object slot selector")
                slot="var("+value.args[0].value+")"
                bounds=self.slots.get((sid,slot))
                expect(bounds is not None,controller,field,"object slot is not initialized/bounded: "+str(sid)+" "+slot)
                dst=f"slot:{sid}:{slot}";out=Expr("objectvar","var",(constant(sid),value.args[0],*(constant(x) for x in bounds)))
                edge="reads-object-variable"
            key=f"dynamic:{state}:{controller['file']}:{controller['line']}:{field}"
            self.node(key,"dynamic-attack-field",controller,field=field)
            self.edge(edge,key,dst,controller,field,"hitdef-activation/previous-object-commit")
            self.edge("contains",f"state:{state}",key,controller,field,"hitdef-activation")
            return out
        if expr.kind=="call" and expr.value=="numexplod" or expr.kind=="symbol" and expr.value=="numexplod":
            from .source_explods import query
            return query(expr)
        if expr.kind=="call" and expr.value=="numhelper":
            expect(len(expr.args)==1 and expr.args[0].kind=="number",controller,field,"dynamic object count target")
            sid=literal(expr.args[0].value,controller,field)
            expect(sid in self.creations,controller,field,"object count has unresolved authored identity")
            key=f"dynamic:{state}:{controller['file']}:{controller['line']}:{field}"
            self.node(key,"dynamic-attack-field",controller,field=field)
            self.edge("counts-owned-objects",key,f"object:{self.creations[sid][0]}",controller,field,
                      "hitdef-activation/previous-object-commit")
            self.edge("contains",f"state:{state}",key,controller,field,"hitdef-activation")
            return Expr("numhelper","",expr.args)
        from .source_targets import query
        target=query(expr)
        if target is not expr:return target
        if expr.kind=="redirect":
            raise ObjectGap(controller,field,"unresolved dynamic or unsupported object redirection")
        return Expr(expr.kind,expr.value,tuple(self.resolve_operand(state,controller,field,a) for a in expr.args))

    def finish(self,fighter,binding,report):
        from . import object_states
        coverage=report["coverage"]
        root_closed=set(coverage["dependencyClosed"])
        moves={m["moveId"]:m for m in fighter["moves"]}
        from .global_effect_count import qualify
        qualify(self,moves,report)
        definitions=self.all_definitions()
        owned_filter=next((d for d in definitions if d.get("combat") and
                           any(c["kind"]=="nothitby" for c in d["program"]["controllers"])),None)
        if owned_filter:
            def reads_targets(value):
                if isinstance(value,dict):
                    return value.get("kind") in ("targetdrop","targetstate","targetbind","numtarget","targetread") or any(
                        reads_targets(v) for v in value.values())
                return isinstance(value,list) and any(reads_targets(e) for e in value)
            def zero(value):
                return value in (0,"0") or (isinstance(value,dict) and value.get("numerator")==0 and
                                            isinstance(value.get("denominator"),int) and value["denominator"]>0)
            def out_of_scope(move):
                return (any(move.get(k) for k in ("throws","projectiles","reversals","strikeCapture")) or
                        any(not zero(a.get("launchVelocityY",0)) or a.get("forceKnockdown") or a.get("launchReaction")
                            for a in move.get("attacks",())) or reads_targets(move.get("sourceProgram",{})))
            def legacy_damage(attack):
                return any(attack.get(k) is not None for k in ("dynamicDamage","dynamicGuardDamage","retainedHitDef",
                                                               "damageAfterPriorContact","counterDamage"))
            root_attacks=(a for move in moves.values() for a in move.get("attacks",()))
            object_attacks=(a for d in definitions for phase in d.get("combat",{}).get("phases",())
                            for a in phase.get("attacks",()))
            problem=None
            if any(legacy_damage(a) for a in root_attacks) or any(legacy_damage(a) for a in object_attacks):
                problem="own pre-contact NotHitBy does not admit legacy damage adapters"
            elif self.hit_state_objects or any(out_of_scope(m) for m in moves.values()) or reads_targets(definitions):
                problem="own pre-contact NotHitBy requires a melee-only roster without live Targets"
            if problem:
                state=next(s for s in self.original["states"] if s["number"]==owned_filter["program"]["state"])
                writer=next(c for c in state["controllers"] if c["type"]=="nothitby")
                self.failure(ObjectGap(writer,"type",problem),"object-contact-scope")
                self.gaps[-1]["objectState"]=state["number"]
                report["gaps"].append(self.gaps[-1])
        for r in self.rules:
            if r["phase"] in ("RootMoveEntry","RootController") and r["rootMoveId"] not in moves:
                # A failed root closes no dependent sound, movement or object rule.
                if not self.gaps and not report["gaps"]:
                    raise ValueError("object creation gate generated no root move")
        guards={}
        if self.move_guards:
            for mid,move in moves.items():
                state=next((n for n in self.move_guards if mid==f"{fighter['fighterId']}State{n}"),None)
                guard=self.move_guards.get(state)
                cid=move["commandId"]
                if cid in guards and guards[cid]!=guard:
                    problem=ObjectGap(self.original["states"][0],"command","shared command routes disagree on root-level guard")
                    self.failure(problem,"root-route");report["gaps"].append(self.gaps[-1])
                guards[cid]=guard
        for rule in self.rules:
            if rule['phase']=='RootController' and rule['rootMoveId'] in moves:
                program=moves[rule['rootMoveId']].get('sourceProgram',{})
                if not any(c['kind']=='helper' and int(c['values']['site']['value'])==rule['controllerSite'] for c in program.get('controllers',())):
                    self.failure(ObjectGap(self.original['states'][0],'helper','action creation has no runtime controller'))
        for declared in self.phases:
            matches=[d for d in self.all_definitions() if d['sourceId']==declared]
            if len(matches)!=1:
                self.failure(ObjectGap(self.original['states'][0],'runtimePhases','execution phase policy has no unique fully generated object'))
        dims=None
        if self.transfer_runtime:
            info=self.original.get('sourceInfo',{})
            from .source_coordinates import coordinate_proof, require_mugen1_dialect
            failures=[]
            try:require_mugen1_dialect(info)
            except ValueError as error:failures.append(('mugenversion','paired target domain: '+str(error)))
            try:
                coord=coordinate_proof(info)
                dims=coord.dimensions
                if max(dims)>4096:raise ValueError('paired dimensions exceed 4096')
                if coord.height_origin=='source-default' and dims!=(320,240):
                    raise ValueError('scalar paired coordinate admission is limited to base 320,240')
            except ValueError as error:
                failures.append(('localcoord','paired target domain: '+str(error)))
            if failures:
                report['targetStatePairing']='rejected-source-domain'
                for field,reason in failures:
                    report['gaps'].append(dict(file=info.get('definitionMember','DEF'),line=info.get('definitionInfoLine'),
                        section='info',field=field,expression=info.get(field),reason=reason,stage='targetStateDomain',severity='blocking'))
        if self.root_palette_enabled and self.root_palette_writes:
            from .root_palette_source import ownership_gap
            reason=ownership_gap(self,moves)
            if reason:
                self.failure(ObjectGap(self.original["states"][0],"rootPalette",reason),"root-palette-ownership")
                report["gaps"].append(self.gaps[-1])
        if self.root_only or self.own_minus_three_with_root_creators:
            with self.checking("root-only"):
                root=self.original["states"][0]
                slots={f"var({n})" for n in (self.native_integers or {}).get("slots",())}
                expect(bool(slots) and slots==set(self.root_ranges) and bool(self.global_controllers) and
                       slots=={w['slot'] for w in self.global_controllers},root,"rootOnly",
                       "root-only requires a declared and written pure integer bank")
                if self.own_minus_three_with_root_creators:
                    expect(self.isolated_phase_body is not None and len(definitions)==len(self.rules)==1 and
                           self.rules[0]['phase']=='GlobalTick' and self.rules[0].get('order') is not None and
                           (self.repeat_owned_root_creator_clock and self.rules[0].get('pauseClock') is not None or
                            self.rules[0].get('pauseClock')=={'pauseMoveTime':0,'superMoveTime':0} and
                            not self.rules[0].get('ignoreHitPause')) and
                           not any(k in definitions[0] for k in ('input','combat','stateCombat','runtimePhases')) and
                           ('states' in definitions[0])==self.repeat_owned_local_single_transition and
                           self.parsed_bodies==({self.isolated_phase_body,self.isolated_phase_successor} if self.repeat_owned_local_single_transition else {self.isolated_phase_body}),root,"ownMinusThreeWithRootCreators",
                           "own phase creator needs exactly one isolated neutral body and direct admitted-clock -2 birth")
                    program=definitions[0]['program']
                    local_slots=set(program['initialVariables'])
                    def local(expr):
                        k,v,a=expr['kind'],expr['value'],expr['args']
                        if k=='number':return not a and bool(re.fullmatch(r'-?\d+',v))
                        if k=='symbol':return not a and (v=='time' or v in local_slots)
                        return (k in ('group','binary','unary') and
                                v in ('&&','||','=','!=','>','>=','<','<=','+','-','*','!') and
                                all(local(child) for child in a))
                    expect(all(re.fullmatch(r'var\(\d+\)',slot) and program['initialVariables'][slot]==0 for slot in local_slots) and
                           all(local(ctl['condition']) and all(local(v) or (self.repeat_owned_local_parent_select and
                               ctl['kind']=='varset' and v['kind']=='ownedparentselect' and all(local(a) for a in v['args']))
                               for v in ctl['values'].values()) for ctl in program['controllers']),root,"ownMinusThreeWithRootCreators",
                           "isolated Helper expressions must read only its local time and integer cells")
                else:
                    expect(not definitions and not self.rules and not self.parsed_bodies,root,"rootOnly",
                           "root-only cannot contain object bodies")
                expect(not self.command_routes and not self.prefix_copies and not self.winner and
                       "sourceNeutral" in fighter and not fighter["sourceNeutral"].get("automaticEntries"),
                       root,"rootOnly","root-only requires an actual neutral program without source object or competing lifecycle")
                if self.own_minus_three:
                    expect({w.get("phase",0) for w in self.global_controllers}=={-3,0},root,"ownMinusThree",
                           "own-minus-three needs actual writers in both distinct source phases")
                if self.repeat_owned_local_retained_outro:
                    roundstate=Expr('symbol','roundstate').document()
                    gate=Expr('binary','=',(Expr('symbol','roundstate'),constant(2))).document()
                    def terms(node):
                        if node['kind'] in ('binary','group') and node['value']=='&&':
                            return [t for a in node['args'] for t in terms(a)]
                        return [node]
                    def reads(node):
                        return node==roundstate or any(reads(a) for a in node['args'])
                    def battle_only(node):
                        ts=terms(node)
                        return ts.count(gate)==1 and not any(reads(t) for t in ts if t!=gate)
                    expect(all(battle_only(w['condition']) and not reads(w['value']) for w in self.global_controllers) and
                           all(v is None or not reads(v) for v in guards.values()) and
                           all(battle_only(r['condition']) for r in self.rules) and
                           all(c['kind']!='parentvarset' for v in (definitions[0],*definitions[0].get('states',())) for c in v['program']['controllers']),
                           root,"repeatOwnedLocalRetainedOutro",
                           "retained neutral requires exact active-fight gates and only local writes")
                    definitions[0]['runtimePhases']=['Battle','RoundOutro','RetainUntilReset']
                def pure(expr, allow_count=False):
                    kind=expr['kind'];op=expr['value'];args=expr['args']
                    if kind=='number':return True
                    if kind=='rootvar':
                        return op=='var' and len(args)==3 and f"var({args[0]['value']})" in slots and all(a['kind']=='number' for a in args)
                    if kind=='symbol':return (op in ('alive','ishelper','gametime') or self.repeat_owned_local_retained_outro and op=='roundstate') and not args
                    if kind=='numhelper':
                        return (allow_count and self.repeat_owned_root_creator and op=='' and
                                len(args)==1 and args[0]==constant(self.isolated_phase_source_id).document())
                    if kind=='unary':return op in ('!','+','-') and len(args)==1 and pure(args[0],allow_count)
                    if kind in ('group','binary'):
                        return op in ('&&','||','=','!=','>','>=','<','<=','+','-','*','**') and len(args)==2 and all(pure(a,allow_count) for a in args)
                    return False
                expect(all(pure(w['condition'],True) and pure(w['value']) for w in self.global_controllers) and
                       all(v is None or pure(v,True) for v in guards.values()) and
                       all(pure(r['condition'],True) for r in self.rules),root,"rootOnly","root-only global expression requires a pure same-seat integer operand")
            # finish occurs after the initial report separately collected the linker gaps.
            for gap in self.gaps:
                if gap not in report["gaps"]:report["gaps"].append(gap)
        linked=not (report["gaps"] or self.gaps or len(root_closed)+int("sourceNeutral" in fighter)!=len(report["states"]))
        if not linked:
            report["status"]="incomplete"
            coverage.update(objectDependencyClosed=[],linked=[])
            report.update(convertedStates=[],installedInFighter=[],unroutedStates=list(coverage["parsed"]))
            coverage["dependencyClosed"]=[]
            for row in report["states"]:row["closed"]=False
            fighter.update(moves=[],commands=[])
            binding.update(moves={},moveSounds={},effects={})
        else:
            coverage["objectDependencyClosed"]=sorted({n for d in self.all_definitions() for n in object_states.targets(d)})
            coverage["linked"]=sorted(root_closed)
            binding["clips"].update(self.clips)
            for definition in self.all_definitions():
                for variant in [definition,*definition.get('states',())]:
                    program=variant['program']
                    for index,c in enumerate(program['controllers']):
                        if c['kind']!='playsnd':continue
                        group,number,channel=(int(c['values'][key]['value']) for key in ('group','number','channel'))
                        identity=f'{group},{number}'
                        sound={'tick':0,'sound':self.sounds[identity],'original':identity}
                        if channel>=0:sound['channel']=channel
                        binding.setdefault('moveSounds',{})[f"sourceObjectSound_{program['state']}_{index}"]=[sound]
            report["sourceObjectPlan"]={"schemaVersion":self.schema_version,"fighterId":fighter["fighterId"],
                "definitions":self.all_definitions(),"spawnRules":[{k:v for k,v in r.items() if not k.startswith("_")} for r in self.rules],
                "commandRoutes":[{"sourceId":sid,"slot":slot,"commandId":moves[mid]["commandId"]}
                                 for sid,slot,mid in self.command_routes]}
            if self.root_only:report["sourceObjectPlan"]["rootOnly"]=True
            if self.root_only and self.own_minus_three:report["sourceObjectPlan"]["ownMinusThree"]=True
            if self.own_minus_three_with_root_creators:report["sourceObjectPlan"]["ownMinusThreeWithRootCreators"]=True
            if self.repeat_owned_root_creator:report["sourceObjectPlan"]["repeatOwnedRootCreator"]=True
            if self.repeat_owned_root_creator_clock:report["sourceObjectPlan"]["repeatOwnedRootCreatorClock"]=True
            if self.repeat_owned_root_parent_write:report["sourceObjectPlan"]["repeatOwnedRootParentWrite"]=True
            if self.repeat_owned_root_parent_predicate:report["sourceObjectPlan"]["repeatOwnedRootParentPredicate"]=True
            if self.repeat_owned_local_predicate_store:report["sourceObjectPlan"]["repeatOwnedLocalPredicateStore"]=True
            if self.repeat_owned_local_header_defaults:report["sourceObjectPlan"]["repeatOwnedLocalHeaderDefaults"]=True
            if self.repeat_owned_local_independent_air:report["sourceObjectPlan"]["repeatOwnedLocalIndependentAir"]=True
            if self.repeat_owned_local_parent_select:report["sourceObjectPlan"]["repeatOwnedLocalParentSelect"]=True
            if self.repeat_owned_local_retained_outro:report["sourceObjectPlan"]["repeatOwnedLocalRetainedOutro"]=True
            if self.repeat_owned_local_nonretiring_neutral:report["sourceObjectPlan"]["repeatOwnedLocalNonretiringNeutral"]=True
            if self.repeat_owned_local_single_transition:report["sourceObjectPlan"]["repeatOwnedLocalSingleTransition"]=True
            if self.repeat_owned_local_inherited_animation:report["sourceObjectPlan"]["repeatOwnedLocalInheritedAnimation"]=True
            if self.repeat_owned_local_explicit_animation_restart:
                report["sourceObjectPlan"]["repeatOwnedLocalExplicitAnimationRestart"]=True
            if self.transfer_runtime:
                air=sorted(self.receiver_air.items())
                report['sourceObjectPlan']['targetStateDomain']={'localCoord':list(dims),
                    'emptyReceiverAnimations':[n for n,elements in air if not any(elements)],
                    'receiverHurtboxes':[{'animation':n,'elements':elements} for n,elements in air],
                    'bindings':[self.transfer_bindings[n] for n in sorted(self.transfer_bindings)]}
                if self.target_bind_runtime:
                    report['sourceObjectPlan']['targetStateDomain']['bindingRuntime']=True
                report['targetStatePairing']='required-at-roster-load'
                report['status']='isolated-generated-requires-pair'
                # A single fighter file is a loadable local product, not a paired link.
                # Keep source-local closure separately; runtime receipts come from actual roster execution.
                coverage['intraArchiveRootClosed']=coverage['dependencyClosed']
                coverage['intraArchiveObjectClosed']=coverage['objectDependencyClosed']
                coverage.update(dependencyClosed=[],objectDependencyClosed=[],linked=[])
                for row in report['states']:
                    row['intraArchiveClosed']=row['closed'];row['closed']=False
                for row in report.get('routes',[]):
                    row['intraArchiveClosed']=row['closed'];row['closed']=False
            if self.root_identity is not None:
                report["sourceObjectPlan"]["rootIdentity"]=deepcopy(self.root_identity)
                if self.identity_pair:
                    report["rootIdentityPairing"]="required-at-roster-load"
                    report["status"]="isolated-generated-requires-pair"
                    coverage["intraArchiveRootClosed"]=coverage["dependencyClosed"]
                    coverage["intraArchiveObjectClosed"]=coverage["objectDependencyClosed"]
                    coverage.update(dependencyClosed=[],objectDependencyClosed=[],linked=[])
                    for row in report["states"]:
                        row["intraArchiveClosed"]=row["closed"];row["closed"]=False
                    for row in report.get("routes",[]):
                        row["intraArchiveClosed"]=row["closed"];row["closed"]=False
            if self.round_exit:report["sourceObjectPlan"]["roundExit"]=self.round_exit
            if self.winner and self.winner.selector:
                report["sourceObjectPlan"]["winnerSelector"]=self.winner.selector.wire
            if self.winner and self.winner.wait:
                report["sourceObjectPlan"]["winnerWaitFor"]={"sourceId":self.winner.wait.source_id}
            if self.winner and self.winner.roots:
                tracks=[track for _,_,track in self.winner.roots]
                report["sourceObjectPlan"]["winnerRootBranches"]=tracks
                if self.winner_result_slot is not None:
                    report["sourceObjectPlan"]["winnerClockEndpoints"]={"anchor":self.winner.state,"terminal":self.winner.terminal}
                    fighter["winnerClockSource"]={"anchor":self.winner.state,"terminal":self.winner.terminal,
                        "branches":[{"branch":t["branch"],"state":owner["number"],"animation":t["animation"],
                                     "writes":deepcopy(t.get("timeWinIntegerWrites",[]))} for owner,_,t in self.winner.roots]}
            if self.root_ranges:
                report["sourceObjectPlan"].update(rootVariableSlots=sorted(self.root_ranges),globalControllers=self.global_controllers)
            if self.root_palette_writes:
                report["sourceObjectPlan"]["rootPaletteControllers"]=self.root_palette_writes
            if self.round_entry is not None:
                report["sourceObjectPlan"]["nativeRoundEntry"]=self.round_entry
            if self.native_integers is not None:
                report["sourceObjectPlan"]["rootNativeIntegers"]=self.native_integers
            if self.palette_bootstrap is not None:
                report["sourceObjectPlan"]["rootPaletteBootstrap"]=self.palette_bootstrap
            active=[{"commandId":k,"condition":v} for k,v in guards.items() if v is not None]
            if active:report["sourceObjectPlan"]["commandGuards"]=active
        if self.root_palette_enabled:
            report["rootPaletteCoverage"]=dict(locallyGenerated=len(self.root_palette_writes),
                dependencyClosed=linked and not self.identity_pair,finalLinked=linked and not self.identity_pair,
                intraArchiveDependencyClosed=linked,coreVerified=False,windowsVerified=False)
        if self.root_identity is not None:
            report["rootIdentityCoverage"]={"localProvider":True,"peerRequired":self.identity_pair,
                "dependencyClosed":linked and not self.identity_pair,"finalLinked":linked and not self.identity_pair,
                "coreVerified":False,"windowsVerified":False}
        if self.native_integer_proof is not None:
            report["rootNativeIntegerCoverage"]=self.native_integer_proof
        coverage["parsedAllSourceStates"]=sorted({s["number"] for s in self.original["states"] if s["number"]>=0})
        coverage["objectParsed"]=sorted(self.parsed_bodies)
        coverage["objectGenerated"]=sorted({n for d in self.all_definitions() for n in object_states.targets(d)})
        report["localObjectStateProducts"]={str(n):p for n,p in self.local_programs.items()}
        coverage["objectGenerated"]=sorted(set(coverage["objectGenerated"])|self.local_programs.keys())
        # Even a malformed creator may have an unambiguous literal target
        # whose role/dependency is known. Never treat it as a root move.
        report["unresolvedObjectCreators"]=sorted(self.blocked_targets)
        from .object_obligations import inventory
        report["objectProgramInventory"]=inventory(self.original["states"],self.parsed_bodies,self.site)
        if self.winner:
            report["winnerOutroLifecycle"]={**self.winner.receipt,"finalLinked":linked and not self.transfer_runtime}
        components=object_states.component_receipts(self,linked,root_closed)
        if components is not None:
            if (self.transfer_runtime or self.identity_pair) and linked:
                for component in components['components']:
                    component['intraArchiveDependencyClosed']=component['dependencyClosed']
                    component.update(dependencyClosed=False,finalLinked=False)
            report["objectComponents"]=components
        if self.birth_palettes:
            from .palette_birth import products
            products(self,report)
        report["objectGraph"]={"schemaVersion":1,"nodes":list(self.nodes.values()),"edges":self.edges,
            "unresolved":list(report["gaps"]),"nativeLifecycleStates":[self.native_state] if self.native_state is not None else [],
            "headerAxes":{str(s["number"]):s["headerAxes"] for s in self.original["states"]
                          if s["number"] in self.parsed_bodies},"runtimeVerified":False}


def prepare(ir, sources, air, domain, policy, fighter_id):
    from . import global_objects
    from .helper_presentation import HelperPresentation
    from . import palette_birth
    link=ObjectLink(deepcopy(ir),ir,sources,air)
    link.schema_version=domain["schemaVersion"]
    link.root_only=domain.get("rootOnly") is True
    link.own_minus_three_with_root_creators=domain.get("ownMinusThreeWithRootCreators") is True
    link.repeat_owned_root_creator=domain.get("repeatOwnedRootCreator") is True
    link.repeat_owned_root_creator_clock=domain.get("repeatOwnedRootCreatorClock") is True
    link.repeat_owned_root_parent_write=domain.get("repeatOwnedRootParentWrite") is True
    link.repeat_owned_root_parent_predicate=domain.get("repeatOwnedRootParentPredicate") is True
    link.repeat_owned_local_predicate_store=domain.get("repeatOwnedLocalPredicateStore") is True
    link.repeat_owned_local_header_defaults=domain.get("repeatOwnedLocalHeaderDefaults") is True
    link.repeat_owned_local_independent_air=domain.get("repeatOwnedLocalIndependentAir") is True
    link.repeat_owned_local_parent_select=domain.get("repeatOwnedLocalParentSelect") is True
    link.repeat_owned_local_retained_outro=domain.get("repeatOwnedLocalRetainedOutro") is True
    link.repeat_owned_local_nonretiring_neutral=domain.get("repeatOwnedLocalNonretiringNeutral") is True
    link.repeat_owned_local_single_transition=domain.get("repeatOwnedLocalSingleTransition") is True
    link.repeat_owned_local_inherited_animation=domain.get("repeatOwnedLocalInheritedAnimation") is True
    link.repeat_owned_local_explicit_animation_restart=domain.get("repeatOwnedLocalExplicitAnimationRestart") is True
    link.own_minus_three=(link.root_only and domain.get("ownMinusThree") is True) or link.own_minus_three_with_root_creators
    if link.own_minus_three_with_root_creators:
        with link.checking("own-phase-creator"):
            sites=[(state,ctl) for state in ir['states'] for ctl in state['controllers'] if ctl['type']=='helper']
            anchor=ir['states'][0]
            expect(len(sites)==1,anchor,"helper","isolated own phase needs one direct root creator")
            owner,site=sites[0]
            fields=dict(site['entries'])
            lifetime_fields={'preserve'} if link.repeat_owned_local_retained_outro else set()
            expect(fields.get('preserve','0')=='0',site,'preserve',
                   'only literal preserve=0 is admitted for default round-reset lifetime')
            expect(owner['number']==-2 and fields.get('helpertype','normal').lower()=='normal' and
                   fields.get('keyctrl','0')=='0' and
                   (link.repeat_owned_root_creator_clock and {'pausemovetime','supermovetime'}<=set(fields) and
                    fields.get('ignorehitpause','0') in ('0','1') or
                    fields.get('ignorehitpause','0')=='0' and fields.get('pausemovetime')==fields.get('supermovetime')=='0') and
                   set(fields)<={'type','id','stateno','keyctrl','helpertype','pausemovetime','supermovetime','persistent','ignorehitpause'}|lifetime_fields|
                        {k for k in fields if re.fullmatch(r'trigger(?:all|[1-9]\d*)',k)},site,"helper",
                   "only a direct inputless normal -2 Helper with explicitly admitted pause budgets is admitted")
            if link.repeat_owned_root_creator_clock:
                global_objects.creator_clock(site)  # signed int32 literals, both explicit
            if link.repeat_owned_root_creator:
                sid=literal(fields.get('id'),site,'id')
                expect(sid>0,site,'id','repeat birth requires a positive literal source identity')
                count=Expr('call','numhelper',(constant(sid),))
                terms=list(clauses(cond(site),'&&'))
                gates=[n for n in terms if n==Expr('binary','=',(count,constant(0)))]
                expect(len(gates)==1,site,'trigger','repeat birth needs one mandatory exact owned NumHelper(id)=0 gate')
                link.isolated_phase_source_id=sid
            else:
                gates=[n for n in clauses(cond(site),'&&') if n.kind=='binary' and n.value=='=' and
                       n.args[0]==Expr('symbol','gametime') and n.args[1].kind=='number' and
                       re.fullmatch(r'\d{1,9}',n.args[1].value)]
                expect(len(gates)==1,site,'trigger','isolated birth needs a mandatory single GameTime equality')
            target=literal(fields.get('stateno'),site,'stateno')
            bodies=[state for state in ir['states'] if state['number']==target]
            expect(target>=0 and len(bodies)==1 and target!=domain.get('rootNeutralState') and
                   str(target) not in domain.get('nativeTerminals',{}) and
                   not any(target in ctl['stateDependencies'] for state in ir['states'] for ctl in state['controllers']
                           if ctl['type'] in ('changestate','selfstate')),site,"stateno","ambiguous or root-reachable isolated Helper body")
            body=bodies[0]
            header=dict(body['entries'])
            if link.repeat_owned_local_header_defaults:
                # Omitted axes are native constructor defaults, not explicit U inheritance.
                valid_header=(len(header)==len(body['entries']) and 'anim' in header and
                    set(header)<={'type','movetype','physics','anim','sprpriority'} and
                    all(header.get(k,v).upper()==v for k,v in (('type','S'),('movetype','I'),('physics','N'))))
                if 'sprpriority' in header:
                    expect(-8<=literal(header['sprpriority'],body,'sprpriority')<=8,body,'sprpriority',
                           'unsupported source sprite layer')
            else:
                valid_header=(set(header)=={'type','movetype','physics','anim'} and
                    [header[k].upper() for k in ('type','movetype','physics')]==['S','I','N'])
            expect(valid_header and global_objects.executable_cns_member(link.original.get("sourceInfo",{}),body['file']),
                   body,"statedef","isolated Helper requires its own executable stationary S/I/N body")
            allowed_body={'null','varset','varadd','destroyself'}|({'parentvarset'} if link.repeat_owned_root_parent_write else set())
            if link.repeat_owned_local_predicate_store:allowed_body.discard('varadd')
            if link.repeat_owned_local_nonretiring_neutral:
                allowed_body={'null','varset'}
            if link.repeat_owned_local_single_transition:
                edges=[c for c in body['controllers'] if c['type']=='changestate']
                expect(len(edges)==1,body,'statedef','single transition requires exactly one own ChangeState')
                edge=edges[0]
                dest=literal(clean(edge,{'value'}).get('value'),edge,'value')
                tick=clock(edge,'time')
                candidates=[r for r in ir['states'] if r['number']==dest]
                expect(1<=tick<=3600 and dest>=0 and dest!=target and dest!=domain.get('rootNeutralState') and
                       str(dest) not in domain.get('nativeTerminals',{}) and len(candidates)==1 and
                       not any(dest in c['stateDependencies'] for r in ir['states'] for c in r['controllers']
                               if c is not edge and c['type'] in ('changestate','selfstate','helper')),
                       edge,'value','single transition needs one distinct exclusive own successor')
                successor=candidates[0]
                h=dict(successor['entries'])
                inherit=link.repeat_owned_local_inherited_animation
                if inherit:
                    valid_anim='anim' not in h and 'sprpriority' not in h and 'sprpriority' not in header
                elif link.repeat_owned_local_explicit_animation_restart:
                    src_anim=literal(header['anim'],body,'anim')
                    dst_anim=literal(h.get('anim'),successor,'anim')
                    valid_anim=(target>0 and dest>0 and src_anim==dst_anim>0 and
                                'sprpriority' not in header and 'sprpriority' not in h)
                else:
                    # A negative sentinel cannot prove an explicit AIR restart,
                    # even if the archive contains a matching negative action.
                    src_anim=literal(header['anim'],body,'anim')
                    dst_anim=literal(h.get('anim'),successor,'anim')
                    valid_anim=src_anim>=0 and dst_anim>=0 and src_anim!=dst_anim
                expect(len(h)==len(successor['entries']) and valid_anim and
                       set(h)<= {'type','movetype','physics','anim','sprpriority'} and
                       all(h.get(k,v).upper()==v for k,v in (('type','S'),('movetype','I'),('physics','N'))) and
                       global_objects.executable_cns_member(link.original.get("sourceInfo",{}),successor['file']) and
                       bool(successor['controllers']) and all(c['type'] in ('varset','null') for c in successor['controllers']),
                       successor,'statedef','single successor needs selected explicit/inherited AIR and stationary own local rows')
                link.isolated_phase_successor=dest
                if inherit:
                    animation=literal(header['anim'],body,'anim')
                    expect(animation>=0,body,'anim','inherited AIR requires a nonnegative source action')
                    link.isolated_phase_inherited_animation=animation
                allowed_body.add('changestate')
            terminal_seen=False
            for ctl in body['controllers']:
                expect(not (terminal_seen and (ctl['type']=='parentvarset' or link.repeat_owned_local_predicate_store and ctl['type']=='varset')),ctl,'type',
                       'repeat variable write after a retirement controller needs its own native order proof')
                terminal_seen|=ctl['type']=='destroyself'
                expect(ctl['type'] in allowed_body and dict(ctl['entries']).get('ignorehitpause','0')=='0' and
                       not any(re.search(r'[:,]|\b(?:parent|root|enemy|helper|command)\b',v,re.I) and
                           not (link.repeat_owned_local_parent_select and ctl['type']=='varset' and
                                (k=='value' or re.fullmatch(r'var\([0-9]+\)',k)) and owned_parent_select(v) is not None)
                           for k,v in ctl['entries'] if k!='type'),
                       ctl,"type","isolated Helper body requires only local integer/retirement controllers")
            link.isolated_phase_body=target
    if link.root_only or link.own_minus_three_with_root_creators:
        with link.checking("root-only"):
            for state in ir["states"]:
                number=state["number"]
                allowed=({"null","varset","varadd"} if number==-2 or number==-3 and link.own_minus_three else
                         {"null","changestate"} if number==-1 else
                         {"null","changeanim","velset"} if number==domain.get("rootNeutralState") else
                         {"null","varset","varadd","hitdef","posadd","posset","velset","veladd","velmul","changeanim","changestate"} if number>=0 else set())
                if link.own_minus_three_with_root_creators:
                    if number==-2:allowed=allowed|{'helper'}
                    if number==link.isolated_phase_body:allowed={'null','varset','varadd','destroyself'}|({'parentvarset'} if link.repeat_owned_root_parent_write else set())|({'changestate'} if link.repeat_owned_local_single_transition else set())
                    if number==link.isolated_phase_successor:allowed={'null','varset'}
                for ctl in state["controllers"]:
                    expect(ctl["type"] in allowed and not any(":=" in v for _,v in ctl["entries"]),ctl,"rootOnly",
                           "root-only source needs its bounded root-local controller set without implicit writes")

    if domain.get("rootIdentityPredicates") is True:
        anchor=ir["states"][0]
        with link.checking("root-identity"):
            native=domain.get("nativeRoundEntry") is True
            expect(link.schema_version==2 and not any(k in domain for k in (
                "nativeRoundStartState","rootPaletteBootstrap","rootOpeningConfigHelper",
                "rootOpeningRetirement","winnerReturnTerminal","targetStateRuntime")) and
                (native and "rootNeutralState" in domain and "rootIntegerSlots" in domain or
                 not native and "rootNeutralState" not in domain),
                anchor,"rootIdentity","source root identity requires its isolated ordinary root writer or proved native two-root birth domain")
            info=ir.get("sourceInfo",{})
            identity=getattr(sources,"root_identity",None)
            expect(bool(info.get("definitionMember")) and not info.get("coordinateScopeError") and
                   isinstance(identity,dict) and set(identity)=={"name","authorName"},
                   anchor,"rootIdentity","missing or unproved authored DEF name/author scope")
            from .source_root_identity import valid_text
            expect(all(valid_text(v) for v in identity.values()),anchor,"rootIdentity","unproved root identity text")
            link.root_identity=dict(identity)
    if domain.get("rootPaletteFxRuntime") is True:
        link.root_palette_enabled=True
        from .root_palette_source import prove_scope
        with link.checking("root-palette-scope"):prove_scope(link,domain)
    link.hit_state_objects=set(domain.get("hitStateObjects",()))
    link.attack_state_objects=set(domain.get("attackStateObjects",()))
    link.transfer_runtime=domain.get("targetStateRuntime") is True
    link.transfer_bindings={}
    link.target_bind_runtime=domain.get("targetBindRuntime") is True
    if link.schema_version==2:
        from .object_phases import declarations
        with link.checking("object-phases"):link.phases=declarations(link)
        from .source_round_exit import declaration
        with link.checking("round-exit"):link.round_exit=declaration(link)
    state_rows=defaultdict(list)
    action_rows=defaultdict(list)
    commands=defaultdict(list)
    for s in link.ir["states"]:state_rows[s["number"]].append(s)
    for a in link.ir["actions"]:action_rows[a["action"]].append(a)
    for row in link.ir["commands"]:commands[dict(row["entries"]).get("name","").strip('"')].append(row)
    start=domain.get("nativeRoundStartState")
    link.native_state=start
    from . import winner_outro
    with link.checking("winner-lifecycle"):
        link.winner=winner_outro.prove(link,state_rows,action_rows,domain,policy)
    winner=link.winner.state if link.winner else None
    if link.root_palette_enabled and link.winner is not None:
        link.failure(ObjectGap(ir["states"][0],"rootPalette","source root PalFX winner lifecycle is not yet proved"),"root-palette-scope")
    if link.root_identity is not None and link.winner is not None:
        link.failure(ObjectGap(ir["states"][0],"rootIdentity","winner root identity phases are not yet proved"),"root-identity")
        link.root_identity=None
    winner_states={n for n in state_rows if link.winner and link.winner.accepts_owner(n)}
    input_model={}
    normalized=set()
    for state in link.original["states"]:
        for controller in state["controllers"]:
            if controller["type"]!="helper":continue
            raw=dict(controller["entries"]).get("stateno","")
            if re.fullmatch(r"\d{1,9}",raw) and int(raw) in state_rows:
                link.parsed_bodies.add(int(raw))

    def unique(index,key,row,field):
        entries=index[key]
        expect(len(entries)==1,row,field,"missing or ambiguous source definition: "+str(key))
        return entries[0]

    # Classify raw literal target roles before checking creators: a rejected
    # creator must not turn its body into a putative root CMD action.
    claims=defaultdict(list)
    for state in link.original["states"]:
        for controller in state["controllers"]:
            if controller["type"]=="helper":
                value=dict(controller["entries"]).get("id","")
                if re.fullmatch(r"\d{1,9}",value):
                    claims[int(value)].append(controller)
    admitted_sites={}
    presentation=HelperPresentation(link.original,sources) if link.schema_version==2 else None
    authored_root_palette=link.root_palette_enabled and any(c['type']=='palfx'
        for state in link.original['states'] if state['number']==-2 for c in state['controllers'])
    # Inventory every literal creation, even when the eventual body cannot lower.
    for s in link.ir["states"]:
        for c in s["controllers"]:
            if c["type"]!="helper":continue
            target_hint=dict(c["entries"]).get("stateno","")
            with link.checking("creator-identity",int(target_hint) if re.fullmatch(r"\d{1,9}",target_hint) else None):
                author_site=(c['file'],c['line'])
                allowed={"helpertype","id","stateno","keyctrl","pos","postype"}
                if link.schema_version==2:allowed.update({"pausemovetime","supermovetime","facing","name","ownpal"})
                if link.winner and link.winner.selector and author_site in link.winner.rules:
                    allowed.add("winnerbranch")
                value=global_objects.creator_values(c,s,link.original.get("sourceInfo",{}),rebuilt_retained_neutral=link.repeat_owned_local_retained_outro) if link.schema_version==2 and s["number"]==-2 else clean(c,allowed,independent_pause=link.schema_version==2)
                if presentation:
                    meta={}
                    if 'name' in value:
                        meta['sourceName']=presentation.label(c,value['name'])
                    if meta:
                        link.creator_presentation[author_site]=meta
                    if 'ownpal' in value:
                        selected=getattr(sources,'act_selection',None)
                        if not authored_root_palette and palette_birth.eligible(link,s,value):
                            proof=palette_birth.prove(link,s,c,value,state_rows,action_rows,presentation)
                            link.birth_palettes[author_site]=proof
                            meta.update(paletteMode='independent', paletteProof='selected-act-copy-at-birth',
                                        actSha256=proof['palette']['actSha256'])
                        else:
                            meta['paletteMode']=(presentation.independent_root_helper_palette(c,value['ownpal'])
                                if authored_root_palette else presentation.palette(c,value['ownpal']))
                            meta['paletteProof']='selected-static-act-sff-v1' if selected else 'embedded-static-sff-v1'
                        if selected is not None:
                            meta['actSlot']=selected.slot
                        link.creator_presentation[author_site]=meta
                sid=literal(value.get("id"),c,"id","dynamic source ID is unresolved")
                target=literal(value.get("stateno"),c,"stateno","dynamic object state is unresolved")
                expect(sid>=0 and target>=0,c,"id","negative object identity/state")
                expect(len(claims[sid])==1 or link.schema_version==2 and all(
                    any(site is candidate and owner['number']>=0 and owner['number']!=start and owner['number'] not in link.parsed_bodies
                        for owner in link.original['states'] for candidate in owner['controllers']) and
                    dict(site['entries']).get('keyctrl','0')==value.get('keyctrl','0') and
                    (dict(site['entries']).get('stateno')==value.get('stateno') or value.get('keyctrl','0')=='0')
                    for site in claims[sid]),c,"id","ambiguous multiple creators with unproved parent or input scopes")
                expect(value.get("helpertype","normal").lower()=="normal" and value.get("keyctrl","0") in ("0","1"),
                       c,"helpertype","unsupported object creation/input type")
                link.creations[sid]=(target,s,c,value)
                input_model[sid]=value.get("keyctrl")=="1"
                admitted_sites[author_site]=(sid,target,value)
    from . import object_states
    with link.checking("object-gethit-capability"):
        expect(link.hit_state_objects<=set(link.creations),link.ir["states"][0],"hitStateObjects","unresolved receiver capability owner")
        expect(link.attack_state_objects<=link.hit_state_objects and not (link.attack_state_objects and link.transfer_runtime),
               link.ir["states"][0],"attackStateObjects","owned A/H requires an explicit local hit-capable corpus, not a borrowed pairing")
    direct_bodies=set(link.parsed_bodies)
    reachable_bodies={m for n in direct_bodies for m in
                      (object_states.reachable(n,state_rows) if link.schema_version==2 else {n})}
    link.parsed_bodies.update(reachable_bodies)
    if link.hit_state_objects:
        from .object_gethit import ENTRIES
        for n in (*ENTRIES,5050) if link.target_bind_runtime else ENTRIES:reachable_bodies.update(object_states.reachable(n,state_rows))
        link.parsed_bodies.update(reachable_bodies)
    from .source_float import needs_float
    for entry in direct_bodies:
        corpus=object_states.reachable(entry,state_rows)
        if needs_float([state_rows[n][0] for n in corpus if len(state_rows[n])==1]):link.float_states.update(corpus)
    # A literal target can have both root and object provenance. Never strip an
    # authored root/terminal merely because an object also transitioned to it.
    other_reads={m for states in state_rows.values() for state in states if state["number"] not in reachable_bodies
                 for c in state["controllers"] if c["type"] in ("changestate","selfstate")
                 for m in c["stateDependencies"]}
    authored_states=direct_bodies|(reachable_bodies-other_reads-{int(x) for x in domain["nativeTerminals"]})
    with link.checking("object-inventory"):
        expect(link.root_only or bool(authored_states),link.ir["states"][0],"helper","object plan has no source-owned creators")
        expect(start not in authored_states,link.ir["states"][0],"roundStart",
               "native initializer cannot be an object state")
    for number,rows in state_rows.items():
        for s in rows:
            kind="object-state" if number in authored_states else "winner-outro-anchor" if number==winner else "winner-root-branch" if number in winner_states else "native-lifecycle" if number==start else "global-state" if number<0 else "root-state"
            link.node(("object:" if kind=="object-state" else "state:")+str(number),kind,s,number=number)
    with link.checking("root-identity"):
        anchor=start if start is not None else -2 if -2 in state_rows else next((n for n in state_rows if n>=0 and n not in authored_states),None)
        link.node("current-root","runtime-owner-root",unique(state_rows,anchor,link.ir["states"][0],"root"),
                  seatScope="per-fighter-typed-plan")
    for number,rows in state_rows.items():
        if len(rows)!=1:continue
        s=rows[0]
        sid=f"object:{number}" if number in authored_states else f"state:{number}"
        anim=dict(s["entries"]).get("anim","")
        if re.fullmatch(r"\d{1,9}",anim) and len(action_rows[int(anim)])==1:
            link.edge("uses-authored-air",sid,link.animation(int(anim)),s,"anim","state-entry")
    if link.schema_version==2:
        from . import source_global_bank as bank
        from . import source_root_integers,source_palette_bootstrap
        if domain.get('nativeRoundEntry'):
            from .native_root_entry import prove
            with link.checking("native-round-entry"):link.round_entry=prove(link,domain,state_rows,action_rows,policy,air)
        with link.checking("native-root-integers"):
            source_root_integers.declare(link,domain,state_rows)
        with link.checking("opening-palette-bootstrap"):
            source_palette_bootstrap.declare(link,domain,state_rows,sources)
        with link.checking("global-state"):
            if link.own_minus_three:
                for phase in (-3,-2):
                    rows=state_rows.get(phase,[])
                    expect(len(rows)==1,link.ir["states"][0],"ownMinusThree",
                           "own-minus-three requires unique authored Statedef -3 and -2")
                    owner=rows[0]
                    expect(global_objects.executable_cns_member(link.original.get("sourceInfo",{}),owner["file"]),
                           owner,"ownMinusThree","phase must belong to the DEF-referenced executable CNS corpus")
                bank.collect(link,[*state_rows[-3],*state_rows[-2]],normalized)
            else:
                bank.collect(link,state_rows.get(-2,[]),normalized)
            if link.phases:
                from .object_phases import parent_intervals
                parent_intervals(link,state_rows)
        if domain.get('nativeOpeningState') is not None:
            from .native_opening_neutral import prove
            with link.checking('native-opening-state'):
                prove(link,domain,state_rows,action_rows,policy,authored_states)
    if link.winner:
        from .winner_integer_writes import bind
        bind(link)
        link.node("settled-winner-event","authored-NewKOF-round-event",winner_outro.markers(link.original)[0])
        link.edge("opens-settled-winner-anchor","settled-winner-event",f"state:{winner}",winner_outro.markers(link.original)[0],"entry","post-KO/settled")
        for _,row,track in link.winner.roots:
            anim=track['animation']
            link.edge("opens-proved-winner-root","settled-winner-event",f"state:{track['sourceState']}",row,"state","post-decision/AIR")
            link.clips[f'sourceWinnerRoot_{anim}']={'action':anim,'clock':'move','loop':False}
    creation_sites=[]
    for s in link.ir['states']:
        for c in s['controllers']:
            site=(c['file'],c['line'])
            if c['type']=='helper' and site in admitted_sites:
                sid,target,value=admitted_sites[site]
                creation_sites.append((sid,(target,s,c,value)))
    cns_corpus_proved=False
    for sid,(target,owner,c,value) in creation_sites:
        with link.checking("creator-phase",target):
            origin=owner["number"]
            obj=unique(state_rows,target,c,"stateno")
            continuous=(origin==-2 and link.schema_version==2)
            action_site=link.schema_version==2 and origin>=0 and origin!=start and origin not in winner_states and origin not in authored_states and (cond(c)!=parse_expression('time=0') or dict(owner['entries']).get('movetype')=='A')
            if not continuous and not action_site and origin not in winner_states:
                phase=clock(c,"time")
                expect(value.get("persistent","1")=="0",c,"persistent","creation must be explicitly once per source state entry")
            key=f"spawn:{origin}:{sid}:{c['line']}";origin_key=("object:" if origin in authored_states else "state:")+str(origin)
            link.node(key,"creation-site",c,sourceId=sid,targetState=target)
            link.edge("contains",origin_key,key,c,phase="late-phase")
            link.edge("creates",key,f"object:{target}",c,"stateno","next-commit")
            link.edge("owned-by",key,"current-root",c,phase="fixed-owner/root")
            rule={"targetDefinitionId":f"object-{sid}-{target}"}
            if origin in winner_states:
                rule.update(link.winner.rules[(c["file"],c["line"])])
            elif continuous:
                global_objects.global_rule(link,owner,c,target,sid,rule,key)
                if link.own_minus_three_with_root_creators:rule['space']={'basis':'Parent','x':0,'y':0}
                info=link.original.get("sourceInfo",{})
                proof=global_objects.cns_negative_persistence(c,owner,info)
                if proof is not None:
                    if not cns_corpus_proved:
                        global_objects.require_executable_cns_corpus(link)
                        cns_corpus_proved=True
                    link.nodes[key]["controllerPersistence"]=proof
                if link.global_pending or link.palette_pending:rule["order"]=link.global_order[(c["file"],c["line"])]
            elif origin==start:
                expect(phase==0,c,"trigger","native round-start create must be at time=0")
                rule["phase"]="RoundStart"
            elif origin in authored_states:
                parent_ids=[p for p,d in link.creations.items() if d[0]==origin]
                expect(len(parent_ids)==1,c,"parent","ambiguous object parent")
                rule.update(phase="ParentTick",parentDefinitionId=f"object-{parent_ids[0]}-{origin}",
                            completedParentTicks=phase+1)
                link.edge("inherits-exact-parent-instance",key,f"object:{origin}",c,phase="late-phase")
            elif action_site:
                expect(value.get('postype','p1').lower()=='p1',c,'postype','action birth requires the actual creator basis')
                at=owner['controllers'].index(c)
                rule.update(phase='RootController',rootMoveId=f'{fighter_id}State{origin}',controllerSite=at,
                            _sourceSite=(c['file'],c['line']),space={'basis':'Parent','x':0,'y':0})
                if dict(obj['entries']).get('movetype')!='A':rule.setdefault('pauseClock',{'pauseMoveTime':0,'superMoveTime':0})
                link.action_sites[c['file'],c['line']]=rule
            elif origin>=0:
                expect(phase==0,c,"trigger","root object creation requires committed move entry")
                rule.update(phase="RootMoveEntry",rootMoveId=f"{fighter_id}State{origin}")
            else:
                raise ObjectGap(c,"trigger","unconverted global object creation cannot claim runtime closure")
            if link.palette_pending and 'ownpal' in value:
                expect(value['ownpal']=='1' and rule['phase'] in ('RootController','RootMoveEntry'),
                       c,'ownpal','independent root PalFX Helper requires a proved direct authored action creator')
                rule['paletteOwnership']='independent'
                link.nodes[key]['paletteOwnership']='independent'
            if link.schema_version==2:
                pause=global_objects.creator_clock(c)
                if pause is not None:
                    expect(dict(obj['entries']).get('movetype')!='A',c,'pausemovetime' if 'pausemovetime' in value else 'supermovetime',
                           'combat object pause clock needs proved animation/physics/contact phases')
                    rule['pauseClock']=pause
                    link.nodes[key]['pauseClock']=pause.copy()
            link.rules.append(rule)
            palette_birth.bind_site(link,rule,owner,c)
            if not action_site:normalized.add((c["file"],c["line"]))
    by_rule = {r["targetDefinitionId"]:r for r in link.rules}
    link.rules.sort(key=lambda r:{"RoundStart":0,"RootMoveEntry":1,"ParentTick":2,"GlobalTick":3,"RootController":4,"WinnerOutro":5}[r["phase"]])
    if start is not None:
        with link.checking("native-lifecycle"):
            initializer=unique(state_rows,start,link.ir["states"][0],"roundStart")
            expect({k for k,_ in initializer["entries"]} <= {"type","movetype","physics"} and
                   dict(initializer["entries"]) == {"type":"S","movetype":"I","physics":"N"},
                   initializer,"roundStart","native round-start header has unmodelled effects")
            found_exit=False
            for c in initializer["controllers"]:
                if (c["file"],c["line"]) in normalized:
                    expect(not found_exit,c,"roundStart","initializer cannot create after transition")
                    continue
                row=clean(c,{"ctrl","value"})
                expect(not found_exit and c["type"]=="changestate" and clock(c,"time")==0 and row.get("ctrl")=="1" and
                       domain["nativeTerminals"].get(row.get("value"))=="Standing",
                       c,"roundStart","native round-start requires a proved standing terminal and no other side effects")
                found_exit=True
            expect(found_exit,initializer,"roundStart","missing native initialization terminal")
    for sid,(target,owner,creator,_) in sorted(creation_sites,key=lambda entry:(entry[0],entry[1][0])):
        with link.checking("object-body",object_state=target):
            obj=unique(state_rows,target,creator,"stateno")
            header=dict(obj["entries"])
            if sid in link.hit_state_objects:
                from .object_gethit import lower as lower_receiver
                definition,slots,physical=lower_receiver(sid,obj,creator,action_rows,commands,policy,link,state_rows,lower_neutral)
            elif header.get("movetype")=="A":
                expect(not input_model[sid],creator,"keyctrl","a combat body cannot also masquerade as a neutral input helper")
                combat_creator=creator
                if (creator['file'],creator['line']) in link.action_sites:
                    # The source-ordered root controller already evaluates pos/facing in its live creator pose.
                    # Combat motion must start from that exact request, without reapplying a static spawn offset.
                    combat_creator=deepcopy(creator)
                    combat_creator['entries']=[(k,'0,0' if k=='pos' else v) for k,v in creator['entries']]
                definition,slots,physical=lower_combat(sid,obj,combat_creator,action_rows,commands,policy,link)
            else:
                # A creator coordinate and an object's own controller program
                # are independent proof obligations. Diagnose both, but never
                # publish a provider or its slot bounds if either is unproved.
                placement={"pos","postype"} & dict(creator["entries"]).keys()
                rule=by_rule.get(f"object-{sid}-{target}")
                proved=not placement
                if rule is not None and rule['phase'] in ('RootController','WinnerOutro'):proved=True
                elif placement:
                    with link.checking("object-placement",object_state=target):
                        expect(link.schema_version==2,creator,"pos","neutral placement requires v2")
                        raw=dict(creator["entries"])
                        expect(raw.get("postype","p1").lower()=="p1",creator,"postype",
                               "unproved neutral object position base: "+raw.get("postype",""))
                        info=link.original.get("sourceInfo",{})
                        coord=info.get("localcoord","320").replace(" ","").split(",")
                        expect(len(coord) in (1,2) and coord[0]=="320",creator,"pos","unproved source/world local coordinate scale")
                        x,y=pair(raw.get("pos","0,0"),creator,"pos")
                        expect(max(abs(x),abs(y))<=1_000_000,creator,"pos","logic-space offset exceeds import range")
                        # Existing ParentTick/RootMoveEntry creates after the source list.
                        # Refuse sampling a later, potentially moved pose instead of the creator site.
                        if owner['number']>=0:
                            controls=owner['controllers'];at=next(i for i,r in enumerate(controls) if (r['file'],r['line'])==(creator['file'],creator['line']))
                            expect(all(r['type'] not in ('posadd','posset','turn','velset','veladd','velmul','changestate','selfstate')
                                       for r in controls[at+1:]) and dict(owner['entries']).get('velset','0,0').replace(' ','')=='0,0'
                                   and dict(owner['entries']).get('physics','N').upper()=='N',creator,'pos',
                                   'source birth pose could change after this scheduled creation site')
                        space={"basis":"Parent","x":x,"y":y}
                        if rule is not None:rule["space"]=space
                        node=next((n for n in link.nodes.values() if n["kind"]=="creation-site" and n["site"]["file"]==creator["file"] and n["site"]["controllerLine"]==creator["line"]),None)
                        if node is not None:node["space"]=space
                        proved=True
                if link.schema_version==2:
                    definition,slots,physical=object_states.assemble(sid,target,creator,input_model[sid],action_rows,commands,policy,link,state_rows,lower_neutral)
                else:
                    definition,slots,physical=lower_neutral(sid,obj,creator,input_model[sid],action_rows,commands,policy,link)
                if not proved:continue
                if link.winner and link.winner.round_end and (creator['file'],creator['line']) in link.winner.rules:
                    definition['lifetime']=winner_outro.ROUND_END_LIFETIME
            if link.schema_version==2 and "combat" not in definition:
                variants=[definition,*definition.get("states",())]
                spatial_controls=[i for variant in variants for i in variant['program']['controllers']
                                  if i['kind'] in ('posset','posadd','turn','velset','veladd','velmul')]
                site=by_rule.get(definition['id'])
                needs_motion=any('initialVelocity' in v['program'] or 'initialSourceVelocity' in v['program'] or
                                 any(e.kind=='symbol' and e.value in ('posysign','velysign','posy')
                                     for ins in v['program']['controllers'] for e in ast_document(ins['condition']).walk())
                                 for v in variants)
                if (spatial_controls or needs_motion or definition.get('presentation') or any(i['kind']=='explod' for v in variants for i in v['program']['controllers'])) and site is not None:
                    # Source's omitted P1 + 0,0 placement, not the old live root-follow surrogate.
                    site.setdefault('space',{'basis':'Parent','x':0,'y':0})
                    if (needs_motion and any(i['kind'] in ('velset','veladd') for i in spatial_controls)
                            or any(i['ignoreHitPause'] for i in spatial_controls)):
                        site.setdefault('pauseClock',{'pauseMoveTime':0,'superMoveTime':0})
                for birth in link.rules:
                    if birth['targetDefinitionId']==definition['id'] and definition.get('presentation'):birth.setdefault('space',{'basis':'Parent','x':0,'y':0})
                    if birth['targetDefinitionId']==definition['id'] and any(v['program'].get('sourceFloatMotion') for v in variants):birth.setdefault('pauseClock',{'pauseMoveTime':0,'superMoveTime':0})
            if target==link.creations[sid][0]:link.definitions[sid]=definition
            else:link.alternate_definitions[definition['id']]=definition
            for slot,bounds in slots.items():link.slots[sid,slot]=bounds
            if physical:link.physical[sid]=physical
    with link.checking("object-alias"):
        seen_targets=set()
        for target,_,creator,_ in link.creations.values():
            expect(target not in seen_targets,creator,"stateno",
                   "distinct source IDs sharing state bodies require a multi-identity adapter")
            seen_targets.add(target)
    by_definition={d["id"]:d for d in link.all_definitions()}
    parents={rule["targetDefinitionId"]:rule for rule in link.rules if rule["phase"]=="ParentTick"}
    for defn in link.all_definitions():
        with link.checking("parent-dependency",defn["program"]["state"]):
            current=defn["id"]
            seen=set()
            while current in parents:
                parent=parents[current]
                row=link.creations[by_definition[current]["sourceId"]][2]
                expect(current not in seen,row,"parent","cyclic source object creation")
                seen.add(current)
                current=parent["parentDefinitionId"]
                expect(current in by_definition,row,"parent","parent body was not generated")
                expect(not by_definition[current].get('states'),row,'parent','nested creation needs active-state eligibility on a multistate parent')
                program=by_definition[current]["program"]
                terminals=[int(ins["condition"]["args"][1]["value"])+1 for ins in program["controllers"]
                           if ins["kind"]=="terminal"]
                # A terminal held pose does not expire a persistent parent's clock.
                limits=terminals if by_definition[current].get("lifetime")=="Persistent" else [by_definition[current]["totalFrames"],*terminals]
                tick=parent["completedParentTicks"]
                expect(tick>0 and (not limits or tick<min(limits)),row,"parent",
                       "parent creation is outside its nonterminal lifetime")
            writers=[(seq,idx,instr) for variant in [defn,*defn.get("states",())]
                     for seq in (variant["program"]["controllers"],) for idx,instr in enumerate(seq)
                     if instr["kind"] in ("parentvarset","parentvaradd")]
            for seq,idx,instr in writers:
                row=link.creations[defn["sourceId"]][2]
                rule=parents.get(defn["id"])
                slot=next(iter(instr["values"]))
                if rule is None:
                    expect(link.schema_version==2 and slot in link.root_ranges,row,"parent",
                           "ParentVar requires an authored exact root bank slot, not an invented default")
                    val=int(instr["values"][slot]["value"])
                    if link.repeat_owned_root_parent_write:
                        # Do not expand an authored global range on the strength of
                        # a deferred store. A root-copy participant or arithmetic
                        # destination requires a separate cross-phase proof.
                        from .source_global_bank import slot_ref
                        writers=[(ctl,value) for ctl,_,dst,value in link.global_pending if dst==slot]
                        def literal_store(value):
                            return (value.kind=="number" and not value.args or
                                    value.kind=="unary" and value.value in ("+","-") and
                                    len(value.args)==1 and value.args[0].kind=="number")
                        expect(instr["kind"]=="parentvarset" and slot in
                               {f"var({n})" for n in (link.native_integers or {}).get("slots",())} and
                               bool(writers) and all(ctl["type"]=="varset" and literal_store(value)
                                                     for ctl,value in writers) and
                               not any(slot_ref(value)==slot for _,_,_,value in link.global_pending),
                               row,"parent","repeat ParentVarSet needs an independently written literal root integer interval")
                    if instr["kind"]=="parentvaradd":
                        # Immediate mandatory pair in the same program invocation. A possible
                        # skipped setter (including persistence) cannot prove a root accumulation.
                        prev=seq[idx-1] if idx else {}
                        expect(prev.get("kind")=="parentvarset" and slot in prev["values"]
                               and prev["condition"]==instr["condition"] and prev["persistent"]==instr["persistent"]==1
                               and prev["ignoreHitPause"]==instr["ignoreHitPause"],row,"parent",
                               "unbounded root ParentVarAdd requires an immediately dominating same-slot assignment")
                        val+=int(prev["values"][slot]["value"])
                    lo,hi=link.root_ranges[slot]
                    expect(lo<=val<=hi,row,"parent","object write escapes proved live root interval for "+slot)
                    link.edge("writes-exact-root-parent",f"object:{defn['program']['state']}","root:"+slot,row,"stateno","late-owner-instance")
                    continue
                parent=by_definition[rule["parentDefinitionId"]]

                expect(slot in parent["program"]["initialVariables"] and slot not in link.physical.get(parent['sourceId'],{}),
                       row,"parent","ParentVar requires a declared non-latch parent slot")
                # Runtime accepts writes, yet a parent write could invalidate a dynamic reader's range.
                link.slots.pop((parent["sourceId"],slot),None)
                link.edge("writes-exact-parent-variable",f"object:{defn['program']['state']}",
                          f"slot:{parent['sourceId']}:{slot}",row,"stateno","parent-late-commit")
    multi_entry={sid for sid in link.creations if len({target for key,(target,*_) in creation_sites if key==sid})>1}
    for key in list(link.slots):
        if key[0] in multi_entry:link.slots.pop(key)
    if link.schema_version==2:
        # An independently checked nested ParentVar may have revoked an object
        # variable range; never certify a global read using an earlier proof.
        bank.lower_writers(link,normalized,policy)
        if link.root_palette_enabled:
            from .root_palette_source import lower_writers as lower_palette
            lower_palette(link,normalized)
        from .automatic_root import prefix as minus_one_prefix
        minus_one_prefix(link,domain,normalized)
        with link.checking("global-state"):
            expect(link.root_only or any(rule["phase"] in ("GlobalTick","RootController","WinnerOutro") for rule in link.rules),link.ir["states"][0],
                   "sourceObjects","v2 requires an actual source GlobalTick or RootController creator" if not link.winner else "no validated v2 creator")
    for s in link.ir["states"]:
        n=s["number"]
        if n in authored_states or n==start or n in winner_states:continue
        for c in s["controllers"]:
            if (c["file"],c["line"]) in normalized:
                c.update(type="null",entries=[("type","null"),("trigger1","0")],stateDependencies=[],
                         condition=constant(0).document())
            elif n==-1 and c["type"]=="changestate":
                with link.checking("root-route"):
                    target=literal(dict(c["entries"]).get("value"),c,"value","unproved dynamic command route")
                    expect(target not in authored_states and target!=start,c,"value","object/lifecycle state cannot be a root CMD action")
                    from .automatic_root import automatic
                    if automatic(c,target,domain.get('rootNeutralState')):
                        # A player-independent global branch is never a named-command alternative.
                        node=link.node(f"automatic:{c['file']}:{c['line']}","automatic-root-transition",c)
                        link.edge("contains","state:-1",node,c,phase="after-minus-two/source-order")
                        link.edge("enters-authored-neutral",node,f"state:{target}",c,phase="before-current-state")
                        continue
                    if link.schema_version==2:bank.route_guard(c,target,link)
                    e=cond(c)
                    if any(x.kind=="redirect" for x in e.walk()):
                        rewrite_route(c,target,e,commands,policy,link,fighter_id)
                    else:
                        node=link.node(f"route:{c['file']}:{c['line']}","command-route",c)
                        link.edge("contains","state:-1",node,c,phase="root-selection")
                        link.edge("opens-root-entry",node,f"state:{target}",c,"value","root-selection")
    if link.schema_version==2:
        object_states.standalone_products(link,state_rows,action_rows,commands,policy,lower_neutral)
        link.component_audit=object_states.audit_components(link,state_rows,action_rows)
        if link.winner:
            with link.checking("winner-resources"):
                winner_outro.require_sprites(link,state_rows)
    opening_states=set()
    if link.round_entry:
        opening_states.add(5900)
        for key in ('openingNeutral','openingSuccessor'):
            if link.round_entry.get(key):opening_states.add(link.round_entry[key]['state'])
        opening_states.update(p['state'] for p in link.round_entry.get('openingBranches',{}).get('states',()))
    link.ir["states"]=[s for s in link.ir["states"] if s["number"] not in authored_states and s["number"]!=start and s["number"] not in winner_states and s["number"] not in opening_states]
    return link


def lower_neutral(sid,obj,creator,input_enabled,action_rows,commands,policy,link,*,authored_timeline=False,scope_rows=None,latch_scope=None,allow_presentation=True,actor_hit=None,actor_own_filter=None):
    target=obj["number"];header=dict(obj["entries"])
    float_motion=target in link.float_states
    if float_motion:expect(link.original.get("sourceInfo",{}).get("mugenversion") in ("1.0","1.1"),obj,"velset","binary32 motion requires a proved source dialect")
    initial_velocity=None
    if link.schema_version==2:
        # The combat shadow changes entries, so derive these from the actual typed row.
        from .object_states import wire_axes
        axes=wire_axes(obj,hit_capable=sid in getattr(link,"hit_state_objects",set()),attack_capable=sid in link.attack_state_objects)
        if "velset" in header:
            from .object_position import velocity_raw
            parts=split_values(header['velset'])
            expect(len(parts)==2,obj,'velset','expected authored velocity pair')
            from .source_float import bits
            initial_velocity={axis:(bits(raw,obj,'velset') if float_motion else velocity_raw(raw,obj,'velset')) for axis,raw in zip(('x','y'),parts)}
            expect(authored_timeline or not any(initial_velocity.values()),obj,'velset',
                   'nonzero entry velocity requires an authored object timeline')
            del header["velset"]
        for key,wire,default in [('type','type','S'),('movetype','moveType','I'),('physics','physics','N')]:
            header[key]=axes[wire] if axes[wire] not in (None,'U') else default
    layer=literal(header.pop('sprpriority','0'),obj,'sprpriority')
    expect(-8<=layer<=8,obj,'sprpriority','unsupported source sprite layer')
    move_types=("I","H","A") if sid in link.attack_state_objects and actor_hit else ("I","H") if sid in getattr(link,"hit_state_objects",set()) else ("I",)
    expect(set(header)<={"type","movetype","physics","anim","ctrl"} and header.get("type") in (("S","C","A") if authored_timeline else ("S","C"))
           and header.get("movetype") in move_types and header.get("physics","N")=="N" and header.get("ctrl","0")=="0",
           obj,"statedef","unsupported neutral header or object combat requires adapter")
    anim=(link.isolated_phase_inherited_animation if link.repeat_owned_local_inherited_animation and target==link.isolated_phase_successor else literal(header.get("anim"),obj,"anim"))
    rows=action_rows[anim]
    expect(len(rows)==1,obj,"anim","missing or duplicated object AIR action")
    a=rows[0]
    durations=[f["time"] for f in a["frames"]]
    loop=a['loop_start']
    authored_timeline=authored_timeline or (link.schema_version==2 and loop is not None)
    held=bool(link.schema_version==2 and durations and durations[-1]==-1)
    independent_air=link.repeat_owned_local_independent_air and target in (link.isolated_phase_body,link.isolated_phase_successor)
    if independent_air:
        expect(loop is None and (not authored_timeline or link.repeat_owned_local_single_transition) and not held,
               obj,"anim","independent default AIR requires positive durations and no explicit loop point")
        authored_timeline=True
    if held:durations=durations[:-1]+[1] # end frame is held, not an expiry tick
    expect((loop is None or not held and 0<=loop<len(durations)) and durations and all(0<t<=3600 for t in durations)
           and sum(durations)<=3600,obj,"anim","object lifetime requires finite authored AIR")
    expect(not any(collision_boxes(a,1)) and not any(collision_boxes(a,2)),obj,"anim",
           "neutral object cannot suppress authored attack or hurt boxes")
    starts=[]; total=0
    for d in durations:starts.append(total);total+=d
    predicate_limit=total
    nonretiring=independent_air and link.repeat_owned_local_nonretiring_neutral
    if nonretiring:
        # Bound controller trigger ages, not the lifetime. No destructive,
        # transitioning, or parent-observing controller is admitted here.
        predicate_limit=3601
        expect(bool(obj['controllers']),obj,"statedef","nonretiring neutral requires actual exact-clock rows")
        for c in obj['controllers']:
            expect((c['type'] in ('null','varset') or link.repeat_owned_local_single_transition and target==link.isolated_phase_body and c['type']=='changestate') and 0<=clock(c,'time')<predicate_limit and
                   dict(c['entries']).get('persistent','1') in ('0','1') and
                   dict(c['entries']).get('ignorehitpause','0')=='0',
                   c,"trigger","nonretiring neutral rows require exact Time=0..3600 and local one-shot semantics")
    elif independent_air:
        terminals=[c for c in obj['controllers'] if c['type']=='destroyself']
        expect(len(terminals)==1 and terminals[0] is obj['controllers'][-1],
               obj,"statedef","independent AIR requires one final exact retirement controller")
        terminal=terminals[0]
        tick=clock(terminal,"time")
        expect(total<=tick<=3600 and dict(terminal['entries']).get('persistent','1') in ('0','1'),
               terminal,"trigger","independent retirement must be a bounded exact Time at or after the AIR first pass")
        predicate_limit=tick+1
    from .object_latch import input_profile,latch_decay,latch_edge
    wait=link.winner.wait if link.winner and link.winner.wait else None
    if wait and (sid!=wait.source_id or target not in wait.states):wait=None
    # Verified owned source slots start at zero on allocation. The actual
    # authored writes run normally; ChangeState keeps the existing same bank.
    declared=list(latch_scope or {})+(sorted(wait.slots) if wait else [])
    initial={slot:0 for slot in declared};bounds=defaultdict(list);outputs=[];physical={};face=False
    retirement=link.opening_retirement if target==link.palette_source_target else None
    if retirement:initial.update({retirement.flag:0,retirement.counter:0})
    if link.schema_version==2:
        from .object_states import object_invariants,object_value
        source_version=link.original.get('sourceInfo',{}).get('mugenversion')
        invariants=object_invariants(scope_rows or [obj],link,source_version)
        # This is one native instance bank, not a new bank at each state head.
        # A proved slot's birth value is zero even in a state that does not write it.
        # Its first state's actual writes still execute in source order.
        for slot in invariants:initial.setdefault(slot,0)
    from .source_targets import uses_target
    def target_operand(raw):
        try:return uses_target(parse_expression(raw))
        except ValueError:return False  # This scan grants no expression; actual lowering validates it.
    target_reads=any(target_operand(raw) for row in scope_rows or [obj] for c in row["controllers"] for _,raw in c["entries"])
    if sid in link.phases or sid in getattr(link,"hit_state_objects",set()) or target_reads:
        for source_row in scope_rows or [obj]:
            for instruction in source_row['controllers']:
                if instruction['type']=='varset':initial.setdefault(variable(instruction,dict(instruction['entries']))[0],0)
    parsed=[]; own_projection=False; own_hit_filter=False
    def independently_born():
        births=[r for r in link.rules if r["targetDefinitionId"]==f"object-{sid}-{target}"]
        return bool(births) and all(r["phase"] in ("RoundStart","RootMoveEntry","RootController","GlobalTick") and
                                    "parentDefinitionId" not in r and "pauseClock" in r for r in births)
    spatial=(link.schema_version==2 and (authored_timeline or any(c["type"] in ("posset","posadd","bindtoroot") for c in obj["controllers"]) or
             any(c["type"]=="turn" for c in obj["controllers"]) and not input_enabled))
    for c in obj["controllers"]:
        kind=c["type"]
        if link.schema_version==2 and kind in ("changestate","selfstate") and cond(c)==parse_expression("!ishelper"):
            fields=clean(c,{"value"})
            target_state=literal(fields.get("value"),c,"value","dynamic object state target is not proved")
            link.edge("unreachable-in-helper-context",f"object:{target}",f"state:{target_state}",c,"value",
                      "object-only/ishelper-always-true")
            continue
        if link.schema_version==2 and kind in ("changestate","selfstate"):
            fields=clean(c,{"value"})
            dest=literal(fields.get("value"),c,"value","dynamic object state target is not proved")
            expect(dest>=0,c,"value","invalid object state target")
            link.edge("self-corpus-target" if kind=="selfstate" else "current-corpus-target",
                      f"object:{target}",f"object:{dest}",c,"value","on-condition/own-state-entry")
            parsed.append((c,kind,cond(c),"target",dest));continue
        if kind=='bindtoroot' and link.schema_version==2:
            fields=clean(c,{'time','pos','facing'})
            parts=split_values(fields.get('pos','0,0'))
            expect(len(parts)==2,c,'pos','BindToRoot needs two literal axes')
            values={'time':literal(fields.get('time','1'),c,'time'),'x':literal(parts[0],c,'pos'),'y':literal(parts[1],c,'pos'),
                    'facing':literal(fields.get('facing','0'),c,'facing')}
            expect(values['time']>=-1 and values['facing'] in (-1,0,1) and abs(values['x'])<=1000000 and abs(values['y'])<=1000000,
                   c,'bindtoroot','BindToRoot outside proved time/facing/position domain')
            parsed.append((c,kind,cond(c),None,{key:constant(v).document() for key,v in values.items()}));continue
        if kind=='playsnd' and link.schema_version==2:
            fields=clean(c,{'value','channel'})
            parts=split_values(fields.get('value',''))
            expect(len(parts)==2,c,'value','object sound requires a literal owned SND identity')
            group=literal(parts[0].removeprefix('s').removeprefix('S'),c,'value');number=literal(parts[1],c,'value')
            channel=literal(fields.get('channel','-1'),c,'channel')
            resource=policy.get('soundResources',{}).get(f'{group},{number}')
            expect(isinstance(resource,str) and resource.startswith('res://') and resource.endswith('.wav'),c,'value','object sound lacks an authorized owned sound resource')
            link.sounds[f'{group},{number}']=resource
            expect(group>=0 and number>=0 and -1<=channel<=31,c,'value','object sound outside bounded identity/channel domain')
            parsed.append((c,kind,cond(c),None,{key:constant(v).document() for key,v in {'group':group,'number':number,'channel':channel}.items()}));continue
        if kind in ("explod","removeexplod") and link.schema_version==2:
            from .source_explods import lower
            parsed.append((c,kind,cond(c),None,lower(c,action_rows,link,helper=True)))
            continue
        if kind=='targetdrop' and link.schema_version==2:
            from .source_targets import drop_values
            fields=clean(c,{'excludeid','keepone'})
            parsed.append((c,kind,cond(c),None,drop_values({k:v for k,v in fields.items() if k in ('excludeid','keepone')})));continue
        if kind=="hitdef" and actor_hit:
            parsed.append((c,kind,cond(c),None,actor_hit))
            continue
        if kind=="helper":
            site=(c['file'],c['line'])
            expect(any((row['file'],row['line'])==site and any(rule['targetDefinitionId']==f'object-{child_sid}-{ct}'
                       for rule in link.rules) for child_sid,(ct,owner,row,_) in link.creations.items()),
                   c,'helper','nested creator was not lowered at its actual source site')
            continue # emitted once via verified exact parent instance
        if kind=='assertspecial' and link.schema_version==2:
            from .global_bar_assertion import is_bar,lower as lower_bar
            if is_bar(c):
                expect(independently_born() and not actor_hit and not input_enabled and len(scope_rows or [obj])==1,c,'flag','global HUD assertion needs a direct independently clocked neutral helper')
                predicate=lower_bar(link,c,target)
                parsed.append((c,kind,predicate,None,{'nobardisplay':constant(1).document()}))
                continue
            from .object_obligations import flag_semantics
            fields=clean(c,{'flag','flag2','flag3'})
            flags={value.lower() for key,value in fields.items() if key in ('flag','flag2','flag3')}
            from .own_projection import OWN_PAIR, prove as own_projection_proof
            if flags&OWN_PAIR:
                from .global_objects import creator_clock
                expect(independently_born(),c,"flag",
                       "own projection requires a direct independently clocked creator at every source creation site")
                expect(not own_projection and not input_enabled and actor_hit is None and allow_presentation and
                       sid not in link.phases and sid not in link.hit_state_objects and (authored_timeline or held) and
                       len(scope_rows or [obj])==1 and (header["type"],header["movetype"],header["physics"])==("S","I","N") and
                       creator_clock(creator) is not None,c,"flag",
                       "own projection requires one independently clocked own neutral object program")
                configuration=link.opening_config is not None and target==link.opening_config.target
                predicate=own_projection_proof(link,c,target,configuration=configuration)
                own_projection=True
                parsed.append((c,kind,predicate,None,{flag:constant(1).document() for flag in sorted(OWN_PAIR)}))
                continue
            expect((flags=={'noautoturn'} and (not input_enabled or authored_timeline)) or (sid in link.phases and link.round_exit and flags and flags<= {'roundnotover','roundnotskip'}),c,'flag',
                   'unsupported object AssertSpecial semantics: '+', '.join(sorted({flag_semantics(f) for f in flags})))
            parsed.append((c,kind,cond(c),None,{flag:constant(1).document() for flag in sorted(flags)}))
            continue
        if kind in ("hitby","nothitby") and actor_own_filter and (c["file"],c["line"])==actor_own_filter[0]:
            _,predicate,values=actor_own_filter
            parsed.append((c,kind,predicate,None,values))
            continue
        if kind=="nothitby" and link.schema_version==2 and allow_presentation:
            from .own_hit_eligibility import prove as own_hit_proof
            from .global_objects import creator_clock
            expect(independently_born() and creator_clock(creator) is not None,c,"type",
                   "own NotHitBy requires a direct independently clocked creator at every source creation site")
            expect(not own_hit_filter and not input_enabled and actor_hit is None and sid not in link.phases and
                   sid not in link.hit_state_objects and (authored_timeline or held) and len(scope_rows or [obj])==1 and
                   (header["type"],header["movetype"],header["physics"])==("S","I","N"),c,"type",
                   "own NotHitBy requires one independently clocked neutral helper and one slot writer")
            configuration=link.opening_config is not None and target==link.opening_config.target
            # Lowering visits each committed creation site separately. A
            # candidate from cns= data alone cannot publish the shared body.
            predicate,values=own_hit_proof(link,c,target,configuration=configuration,creator=creator)
            own_hit_filter=True
            parsed.append((c,kind,predicate,None,values))
            continue
        if kind in ('hitby','nothitby','hitoverride'):
            raise ObjectGap(c,'type','object hit eligibility and protection require an incoming-contact model')
        if kind=='null' and link.schema_version==2:
            clean(c,set());parsed.append((c,'null',cond(c),None,None));continue
        if authored_timeline and kind in ('velset','veladd','velmul'):
            from .object_position import velocity_values
            clean(c,{'x','y'})
            if float_motion:
                from .source_float import bits
                fields={key:raw for key,raw in c['entries'] if key in ('x','y')}
                expect(bool(fields),c,'vel','velocity controller has no authored axes')
                values={key:Expr('float32',str(bits(raw,c,key))).document() for key,raw in fields.items()}
            else:values=velocity_values(c)
            parsed.append((c,kind,cond(c),None,values))
            continue
        if spatial and kind in ("posset","posadd","turn"):
            from .object_position import position_values
            fields=clean(c,set() if kind=="turn" else {"x","y"},independent_pause=True)
            parsed.append((c,kind,cond(c),None,position_values(c,kind)))
            continue
        if kind=="turn":
            settings=clean(c,set())
            expect(input_enabled and not face and settings.get("persistent","1")=="1" and
                   cond(c)==parse_expression("p2dist x<0"),c,"trigger",
                   "object turn needs native own-facing late opponent phase")
            # F3 turns after controller execution. The bounded source contract requires the
            # Turn stanza to be before all input evaluation; raw input uses phase-entry facing.
            expect(not parsed,c,"turn","object turn must appear before input controllers")
            face=True;continue
        if kind=='varrangeset':
            from .native_range_set import literal_range_set
            try:operation=literal_range_set(dict(c['entries']))
            except ValueError as error:raise ObjectGap(c,'value',str(error)) from error
            clean(c,{'first','last',operation.field})
            def unpad(key):return re.sub(r'\(0([0-9])\)',r'(\1)',key)
            expect(not any(k!=unpad(k) and unpad(k) in operation.slots for k in invariants),c,'variable','padded variable alias overlaps a range writer')
            expect(link.schema_version==2 and all(slot in invariants for slot in operation.slots),c,'variable','VarRangeSet needs proved instance-owned slots')
            expect(not set(operation.slots)&set(latch_scope or physical),c,'variable','VarRangeSet may not overwrite an input latch')
            for slot in operation.slots:
                bounds[slot].append(operation.value)
                link.node(f'slot:{sid}:{slot}','object-variable',c,sourceId=sid,slot=slot)
                link.edge('writes-object-variable',f'object:{target}',f'slot:{sid}:{slot}',c,operation.field,'late-phase')
            parsed.append((c,kind,cond(c),None,operation.document()))
        elif kind=='varrandom':
            from .native_random import literal_var_random
            clean(c,{'v','range'})
            try:slot,value,value_bounds=literal_var_random(dict(c['entries']))
            except ValueError as error:raise ObjectGap(c,'value',str(error)) from error
            expect(link.schema_version==2 and slot in invariants,c,'variable',
                   'VarRandom requires a proved instance-wide integer bank')
            bounds[slot].extend(value_bounds)
            parsed.append((c,'varset',cond(c),slot,value))
            link.node(f"slot:{sid}:{slot}","object-variable",c,sourceId=sid,slot=slot)
            link.edge('writes-object-variable',f'object:{target}',f'slot:{sid}:{slot}',c,'range','late-phase')
        elif kind in ("varset","varadd","parentvarset","parentvaradd"):
            values=dict(c["entries"]);slot,raw,allowed=variable(c,values);clean(c,allowed)
            if kind=="varset":
                local_store=link.repeat_owned_local_predicate_store and target in (link.isolated_phase_body,link.isolated_phase_successor)
                if local_store:
                    expect(allowed=={slot} or allowed=={"v","value"} and values["v"]==slot[4:-1],
                           c,"variable","repeat local store needs a canonical literal integer cell")
                    select=owned_parent_select(raw) if link.repeat_owned_local_parent_select and not nonretiring else None
                    value=select if select is not None else literal(raw,c,"value","repeat local store requires a signed integer literal")
                    value_bounds=(0,) if select is not None else (value,value)
                    initial[slot]=0
                elif link.schema_version==2:
                    value,value_bounds=object_value(raw,sid,c,link,initial,invariants,source_version)
                else:
                    value=literal(raw,c,"value","dynamic object write needs a proved arithmetic interval")
                    value_bounds=(value,value)
                expr=cond(c)
                if local_store:
                    # Validate the full predicate after all literal local writers declare their cells.
                    pass
                elif any(x==Expr("symbol","command") for x in expr.walk()) and not (retirement and retirement.owns(c)):
                    expect(input_enabled and slot not in physical,c,'trigger','unresolved multiple writers to one physical latch')
                    button,expr=latch_edge(c,expr,commands,policy)
                    expect(isinstance(value,int) and 0<value<=3600,c,'value','object latch requires a bounded positive duration')
                    initial[slot]=0
                    physical[slot]=button
                elif link.schema_version==2 and (expr==constant(1) or target_reads or
                    link.opening_config and target==link.opening_config.target or retirement and retirement.owns(c)):
                    # Scoped integer bank of a newly allocated native helper is zero. Preserve
                    # the actual constant write as a controller; never publish it as an early read.
                    initial[slot]=0
                else:
                    t=clock(c,"time")
                    expect(t>=0 and (authored_timeline or t<total),c,"trigger","object write is outside authored lifetime")
                    if t==0 and value==0:initial[slot]=0
                bounds[slot].extend(value_bounds)
                parsed.append((c,kind,expr,slot,value))
                link.node(f"slot:{sid}:{slot}","object-variable",c,sourceId=sid,slot=slot)
                link.edge("writes-object-variable",f"object:{target}",f"slot:{sid}:{slot}",c,"value","late-phase")
            elif kind=="varadd":
                expr=cond(c)
                if retirement and retirement.owns(c):
                    value=1
                elif link.schema_version==2 and slot in (latch_scope or physical):
                    expr,value,minimum=latch_decay(c,expr,slot,raw,commands,policy)
                    bounds[slot].append(1+minimum)
                else:
                    value=literal(raw,c,"value","dynamic object write needs a proved arithmetic interval")
                    expect(slot in initial and expr==parse_expression(slot+">0") and value==-1,c,"variable",
                           "only nonnegative one-tick source decay is proved")
                parsed.append((c,kind,expr,slot,value))
                link.edge("decays-object-variable",f"object:{target}",f"slot:{sid}:{slot}",c,"value","late-phase")
            else:
                value=literal(raw,c,"value","dynamic parent write needs a proved arithmetic interval")
                expr=cond(c)
                if (link.repeat_owned_root_parent_predicate and target==link.isolated_phase_body and kind=="parentvarset"):
                    # All owned slot declarations are known only after parsing the body.
                    # Validate before lowering in the output pass below.
                    pass
                elif target!=link.palette_source_target and (link.schema_version!=2 or expr!=constant(1)):
                    t=clock(c,"time")
                    expect(0<=t<total,c,"trigger","parent write is outside authored lifetime")
                parsed.append((c,kind,expr,slot,value))
        elif kind=="destroyself":
            clean(c,set())
            if not authored_timeline:
                t=clock(c,"time")
                expect(0<=t<=total-1,c,"trigger","object destroy is outside authored lifetime")
            parsed.append((c,"terminal",cond(c),None,None))
            node=link.node(f"destroy:{target}:{c['line']}","destruction-site",c)
            link.edge("destroys",node,f"object:{target}",c,phase="late-phase")
        else:
            raise ObjectGap(c,"type","unsupported neutral object controller: "+kind)
    if own_projection or own_hit_filter:
        boundary="own projection" if own_projection else "own NotHitBy"
        for row,kind,_,_,_ in parsed:
            expect(kind not in ("changestate","selfstate"),row,"type",
                   boundary+" does not permit a runtime state transition, even back to the same state")
    bindings=latch_scope or physical
    expect(bool(bindings)==input_enabled,creator,"keyctrl","keyctrl requires proven independent source input latch")
    explicit_input=authored_timeline or len(bindings)>1 or (input_enabled and target==link.palette_source_target)
    expect(link.schema_version==2 or not explicit_input,creator,'keyctrl','multiple input slots require v2')
    if link.repeat_owned_local_parent_select and target==link.isolated_phase_body and not nonretiring:
        validate_owned_parent_selects(parsed,predicate_limit,bounds)
    for c,kind,expr,slot,value in parsed:
        if target in (link.isolated_phase_body,link.isolated_phase_successor) and (link.repeat_owned_root_parent_predicate and kind=="parentvarset" or
                link.repeat_owned_local_predicate_store and kind=="varset" or independent_air and kind=="null"):
            expect(owned_parent_predicate(expr,predicate_limit,initial),c,"trigger",
                   "repeat variable predicate requires only declared owned integer reads and exact local boolean terms")
        if kind=='varset' and slot in bindings:
            edge=expr.kind=='group' and expr.value=='&&' and expr.args[0].kind=='command' and expr.args[0].value.startswith('press')
            expect(edge,c,'variable','non-input writer could overwrite a physical latch')
            if not explicit_input:expr=Expr('group','&&',(Expr('command','press'),expr.args[1]))
        try:
            if spatial:
                from .object_position import position_expr
                expr=position_expr(expr,link.original.get("sourceInfo",{}),c)
            if sid in getattr(link,"hit_state_objects",set()):
                from .source_targets import receiver_expression
                expr=receiver_expression(expr,allow_bound=link.target_bind_runtime)
            admitted={**initial,**({"alive":0} if sid in getattr(link,"hit_state_objects",set()) else {}),**({'winko':0,'wintime':0,'roundstate':0,**({'matchover':0} if link.round_exit else {})} if sid in link.phases else {}),**({'facing':0,'posy':0,'p2behind':0,'posysign':0,'velysign':0} if spatial else {})}
            if target==link.palette_source_target:admitted["palno"]=0
            if retirement:admitted["roundstate"]=0
            # WinKO is otherwise not authorized in the battle expression
            # model. Only the single source-proved retained-helper transition
            # gets the native outcome symbol; no generic timer substitution.
            if retirement and (c['file'],c['line'])==retirement.decision:
                lowered=retirement.predicate.document()
            else:
                lowered=cond(c).document() if wait and (c['file'],c['line'])==wait.transition_site else runtime_document(
                    lower_expression(expr,{},initial,{}),admitted,predicate=True)
        except ValueError as error:
            raise ObjectGap(c,"trigger",str(error)) from error
        expect(kind!="varset" or slot in initial,c,"variable","slot requires an explicit initial zero or scoped F3 edge latch")
        values=value if kind in ("varrangeset","hitdef","posset","posadd","turn","velset","veladd","velmul","assertspecial","hitby","nothitby","explod","removeexplod","bindtoroot","playsnd","targetdrop") else ({slot:(value if isinstance(value,Expr) else constant(value)).document()} if slot is not None else {})
        if actor_own_filter is not None:
            from .own_hit_eligibility import verify_contact_program_row
            verify_contact_program_row(c,kind,lowered,values,initial)
        if link.target_bind_runtime:
            from .source_target_bind import prove_state_reads
            try:prove_state_reads(lowered,values)
            except ValueError as error:raise ObjectGap(c,"targetRead",str(error)) from error
        outputs.append({"kind":kind,"condition":lowered,"persistent":int(dict(c["entries"]).get("persistent","1")),
                        "ignoreHitPause":dict(c["entries"]).get("ignorehitpause","0")=="1","values":values})
    expect(len(outputs)<=128,obj,"statedef","object controller budget exceeded")
    p={"format":1,"state":target,"animation":anim,"frameStarts":starts,
       "initialStateType":header["type"],"initialMoveType":header["movetype"],"initialVariables":initial,
       "attackOwners":[],"controllers":outputs}
    if float_motion:p['sourceFloatMotion']=True
    if initial_velocity is not None:p['initialSourceVelocity' if float_motion else 'initialVelocity']=initial_velocity
    if authored_timeline and not held:p['objectLoopTick']=starts[loop or 0]
    definition={"totalFrames":total,"program":p}
    if sid is not None:definition.update(id=f"object-{sid}-{target}",sourceId=sid)
    if link.schema_version==2 and (sid in link.attack_state_objects or not any(c["type"]=="hitdef" for c in obj["controllers"])):
        definition["headerAxes"]=axes
    if link.repeat_owned_local_explicit_animation_restart and target==link.isolated_phase_successor:
        # Keep the authored value separate from the normalized program (also present for omitted anim).
        definition["explicitAnimation"]=anim
    if held or authored_timeline:definition["lifetime"]="Persistent"
    if link.opening_config and target==link.opening_config.target:
        expect(definition.get("lifetime")=="Persistent",obj,"anim","opening configuration requires genuine persistent AIR")
    if sid in link.phases:
        expect(definition.get("lifetime")=="Persistent",obj,"runtimePhases","phase objects need explicit source-owned lifetime")
        definition["runtimePhases"]=link.phases[sid]
    if bindings:definition['input']=input_profile(bindings,policy,face,explicit=explicit_input)
    # Presentation is an explicit definition capability. Neutral objects with authored
    # positive sprite keys use the same runtime visual loader as combat objects.
    if allow_presentation and link.schema_version==2 and any(f['group']>=0 and f['image']>=0 for f in a['frames']):
        expect(not link.opening_config or target!=link.opening_config.target or
               own_projection and link.opening_config.unconditional_own_projection,
               obj,'anim','opening configuration presentation requires its own source proof')
        definition['presentation']=True
        clip={'action':anim,'clock':'move','loop':authored_timeline and not held,'layer':layer}
        name=f'sourceObject_{anim}'
        expect(name not in link.clips or link.clips[name]==clip,obj,'anim','conflicting object presentation binding')
        link.clips[name]=clip
    return definition,{slot:(min(0,*values),max(0,*values)) for slot,values in bounds.items() if slot in initial},bindings


def rewrite_route(c,target,expr,commands,policy,link,fighter_id):
    parts=clauses(expr,"&&")
    merged=[p for p in parts if p.kind in ("group","binary") and p.value=="||"]
    expect(len(merged)==1 and len(merged[0].args)==2,c,"entry","unmapped object CMD disjunction")
    direct,alternative=merged[0].args
    name=command_ref(direct)
    expect(name is not None and len(commands[name])==1,c,"entry","object route has no unique authored direct CMD")
    expect(alternative.kind=="binary" and alternative.value==">" and alternative.args[1]==constant(0),
           c,"entry","object route must read a uniquely authored positive slot")
    ref=helper_ref(alternative.args[0])
    expect(ref is not None,c,"entry","dynamic object route selector")
    sid,slot=ref
    physical=link.physical.get(sid)
    key="var("+slot.args[0].value+")" if slot.kind=="call" and slot.value=="var" and len(slot.args)==1 else None
    expect(physical is not None and key in physical,c,"entry","object route requires proved physical input slot")
    direct_row=dict(commands[name][0]["entries"])
    expect(direct_row.get("command")=="/F+"+physical[key] and direct_row.get("time")=="1" and
           direct_row.get("buffer.time","1")=="1",c,"entry","direct CMD differs from the object's physical latch")
    expect(dict(c["entries"]).keys()<={"type","triggerall","trigger1","value"},c,"entry",
           "unmapped route attributes or competing trigger groups")
    filtered=[p for p in parts if p is not merged[0]]
    expect(set(filtered)=={parse_expression("statetype=S"),parse_expression("ctrl")} and len(filtered)==2,
           c,"entry","object route currently requires a controlled standing posture")
    defid=f"state:{target}"
    route=link.node("route:"+str(target),"command-route",c,command=name)
    link.edge("opens-root-entry",route,defid,c,"value","root-selection")
    link.edge("reads-object-variable",route,f"slot:{sid}:{key}",c,"trigger1","root-selection/previous-object-commit")
    link.command_routes.append((sid,key,f"{fighter_id}State{target}"))
    new_entries=[("type","ChangeState"),("triggerall","statetype=S"),("triggerall","ctrl"),
                 ("trigger1",'command="'+name+'"'),("value",str(target))]
    from .expressions import trigger_expression
    c.update(entries=new_entries,condition=trigger_expression(new_entries).document())


def pair(text,row,field):
    fields=split_values(text)
    expect(len(fields)==2,row,field,"expected authored pair")
    return tuple(literal(v,row,field) for v in fields)


def lower_combat(sid,obj,creator,action_rows,commands,policy,link):
    """One independent combat phase, with an opt-in, ordered actor HitDef capture."""
    target=obj["number"]
    float_motion=target in link.float_states
    if float_motion:expect(link.original.get("sourceInfo",{}).get("mugenversion") in ("1.0","1.1"),obj,"velset","binary32 motion requires a proved source dialect")
    header=dict(obj["entries"])
    expect(set(header)<={"type","movetype","physics","anim","ctrl","velset","sprpriority"} and
           header.get("type")=="S" and header.get("physics","N")=="N" and header.get("ctrl","0")=="0",
           obj,"statedef","unsupported combat object's posture/physics/control")
    placement=dict(creator["entries"])
    expect(placement.get("postype","p1")=="p1",creator,"postype","unsupported combat spawn anchoring")
    x,y=pair(placement.get("pos","0,0"),creator,"pos")
    vx,vy=pair(header.get("velset","0,0"),obj,"velset")
    expect(-4096<=x<=4096 and -2048<=y<=0,creator,"pos","combat spawn position exceeds supported bounds")
    expect(abs(vx)<=256 and abs(vy)<=256,obj,"velset","combat velocity exceeds supported bounds")
    anim=literal(header.get("anim"),obj,"anim")
    matches=action_rows[anim]
    expect(len(matches)==1,obj,"anim","missing or duplicated object combat AIR")
    action=matches[0]
    attack_frames=collision_boxes(action,1,normalize_edges=True)
    hurtboxes=collision_boxes(action,2,normalize_edges=True)
    expect(bool(hurtboxes and hurtboxes[0]) and all(hr==hurtboxes[0] for hr in hurtboxes)
           and all(r[0]!=r[2] and r[1]!=r[3] for r in hurtboxes[0]),obj,"anim",
           "varying/degenerate combat hurtboxes need explicit source phases")
    acts=[];neutral=[]
    health=None;hit=None;retirement=None;protection=None;own_filter=None
    total=sum(f["time"] for f in action["frames"])
    for c in obj["controllers"]:
        kind=c["type"]
        if kind=="lifeset":
            row=clean(c,{"value"})
            expect(health is None and not acts and clock(c,"time")==0 and row.get("persistent")=="0",
                   c,"value","combat object's start health needs one time-zero setter before attack")
            health=literal(row.get("value"),c,"value")
            expect(1<=health<=100000,c,"value","object health exceeds supported bounds")
        elif kind in ("hitby","nothitby"):
            from .own_hit_eligibility import prove as prove_own_filter,prove_empty_hitby,repeated_contact_clock
            expect(own_filter is None,c,"type","only one own or legacy NotHitBy/HitBy slot writer is supported")
            if link.schema_version==2 and repeated_contact_clock(cond(c)):
                births=[r for r in link.rules if r["targetDefinitionId"]==f"object-{sid}-{target}"]
                expect(births and all(r["phase"] in ("RoundStart","RootMoveEntry","RootController","GlobalTick") and
                                     "parentDefinitionId" not in r and "pauseClock" not in r for r in births),c,"type",
                       "the own pre-contact slot needs a direct combat creation without an independent pause clock")
                expect(protection is None and not link.transfer_runtime and not link.target_bind_runtime and
                       all(row["type"] in ("null","varset","varadd","lifeset","hitdef","destroyself","nothitby","hitby") for row in obj["controllers"]),
                       c,"type","the own pre-contact slot requires one pure, untransferred object controller program")
                if kind=="hitby":
                    predicate,filter_values=prove_empty_hitby(link,c,target,creator=creator,contact_total=total)
                else:
                    predicate,filter_values=prove_own_filter(link,c,target,configuration=False,creator=creator,contact_total=total)
                own_filter=((c["file"],c["line"]),predicate,filter_values)
                neutral.append(c)
                continue
            expect(kind=="nothitby",c,"type","empty HitBy requires the bounded pre-contact owned slot")
            row=clean(c,{"value","time"})
            expect(protection is None and link.schema_version==2 and
                   link.original.get('sourceInfo',{}).get('mugenversion') in ('1.0','1.1'),
                   c,'type','one owned slot-0 NotHitBy in a bounded MUGEN 1.x battle state required')
            # One literal local-time activation. Default time is one. No refresh, per-box,
            # player redirection, external state, ignorehitpause, or competing slot writes.
            start=clock(c,'time')
            duration=literal(row.get('time','1'),c,'time')
            attrs=[a.strip().upper() for a in row.get('value','').split(',')]
            poses=attrs[0];classes=attrs[1:]
            expect(poses and all(x in 'SCA' for x in poses) and len(set(poses))==len(poses)
                   and all(x in ('NA','SA','HA') for x in classes) and len(classes)==len(set(classes)),
                   c,'value','unsupported or ambiguous NotHitBy attributes')
            expect(0<=start and 1<=duration<=3600,c,'time','only a positive finite source window is proved')
            protection=dict(start=start,duration=duration,postures=''.join(x for x in 'SCA' if x in poses),
                            classes=sorted(classes))
            slot=link.node(f'object-slot:{target}:0','object-negative-hit-slot',c,ownerState=target,window=protection)
            link.edge('qualifies-incoming-contact',f'object:{target}',slot,c,'value','local-pre-contact')
        elif kind=="hitdef":
            expect(hit is None and health is not None,c,"type","only one independently authored object HitDef supported")
            hit=c; acts.append(c)
        elif kind=="destroyself":
            expect(retirement is None,c,"type","multiple independent combat object terminal branches need lowering")
            retirement=clock(c,"time");neutral.append(c)
        else:neutral.append(c)
    expect(health is not None and hit is not None,obj,"statedef","combat object has no authored health or HitDef")
    expect(retirement==total-1,obj,"anim","combat object termination must match authored last AIR tick")
    if protection:
        expect(protection['start']+protection['duration']<=total,obj,'time','NotHitBy interval outlives its proved object state')
    activation=clock(hit,"time")
    elapsed=0
    boxes_at={}
    for frame,boxes in zip(action["frames"],attack_frames):
        for tick in range(elapsed,elapsed+frame["time"]):
            if boxes:boxes_at[tick]=boxes
        elapsed+=frame["time"]
    expect(bool(boxes_at) and 0<activation==min(boxes_at) and max(boxes_at)<retirement,hit,"trigger",
           "object HitDef must begin at first active box and end before authored destruction")
    shape_at=defaultdict(list)
    for tick,boxes in boxes_at.items():
        for box in boxes:shape_at[tuple(box)].append(tick)
    # Only the collision descriptor gets structural scalars. When any operand is
    # dynamic, the body is gated by the executing object's typed activation.
    from .object_states import object_invariants,object_value
    version=link.original.get("sourceInfo",{}).get("mugenversion")
    invariant=object_invariants([obj],link,version)
    static_hit=deepcopy(hit); capture={}
    fields=clean(hit,OBJECT_HIT_FIELDS)
    for field,keys in [('damage',('damage','guarddamage')),('pausetime',('hitpauseattacker','hitpausedefender')),
                       ('guard.pausetime',('guardpauseattacker','guardpausedefender'))]:
        raw=fields.get(field,fields.get('pausetime','0,0') if field=='guard.pausetime' else '0,0')
        try:parts=split_values(raw)
        except ValueError as e:raise ObjectGap(hit,field,str(e)) from e
        expect(len(parts)==2,hit,field,'object HitDef requires two proved tuple components')
        static=[]
        for key,expr in zip(keys,parts):
            if re.fullmatch(r'[+-]?\d+',expr.strip()):static.append(expr);continue
            expect(link.schema_version==2,hit,field,'object activation requires schema v2')
            # The pre-contact actor pass can only observe its own committed instance
            # slots and explicitly qualified, pre-CMD global root slots.
            try:tree=parse_expression(expr)
            except ValueError as e:raise ObjectGap(hit,field,str(e)) from e
            expect(all(n.kind!='redirect' or n.args[0]==Expr('symbol','root') for n in tree.walk()),
                   hit,field,'unproved object-relative redirection in dynamic HitDef')
            value,(lo,hi)=object_value(expr,sid,hit,link,{k:0 for k in invariant},invariant,version)
            expect(0<=lo<=hi<=(100000 if field=='damage' else 60),hit,field,'unproved object HitDef range')
            capture[key]=(value if isinstance(value,Expr) else constant(value)).document()
            for operand in (value.walk() if isinstance(value,Expr) else ()):
                if operand.kind=='bounded' and operand.args[0].kind=='symbol':
                    slot=operand.args[0].value
                    link.edge('reads-actor-slot',f'object:{target}',f'slot:{sid}:{slot}',hit,field,'object-hitdef-activation')
            static.append('0')
        static_hit['entries']=[(k,v) for k,v in static_hit['entries'] if k!=field]+[(field,','.join(static))]
    if "id" in fields:
        target_id=literal(fields["id"],hit,"id");expect(target_id>=0,hit,"id","negative HitDef selection ID is unproved")
        capture["id"]=constant(target_id).document()
        capture.setdefault("damage",constant(literal(dict(static_hit["entries"])["damage"].split(",")[0],hit,"damage")).document())
    if capture:
        expect(header.get('movetype')=='A',obj,'movetype','dynamic object HitDef requires an explicitly attacking source state')
        expect(all(c['type'] in ('lifeset','hitdef','varset','varadd','null','destroyself','nothitby','hitby','targetdrop') for c in obj['controllers']),
               hit,'type','dynamic object pre-contact pass does not admit external writes or side effects')
        neutral=[c for c in obj['controllers'] if c['type']!='lifeset' and
                 (c['type'] not in ('nothitby','hitby') or own_filter and (c["file"],c["line"])==own_filter[0])]
    attacks=[]
    for box,ticks in shape_at.items():
        expect(ticks==list(range(ticks[0],ticks[-1]+1)),hit,"box",
               "noncontiguous authored contact span needs explicit phase provenance")
        attacks.append(combat_attack_descriptor(static_hit,box,ticks,policy))
    # Retain only the proven source lifecycle program in the built-in interpreter.
    # Visual, motion and strike each use the F5 combat state, not fake root actions.
    shadow=deepcopy(obj)
    shadow["entries"]=[(k, "I" if k=="movetype" else v) for k,v in obj["entries"] if k not in ("velset","sprpriority")]
    shadow["controllers"]=neutral
    no_collision=deepcopy(action)
    no_collision["collisions"]=[]
    definition,slots,physical=lower_neutral(sid,shadow,creator,False,{anim:[no_collision]},commands,policy,link,
                                           allow_presentation=False,actor_hit=capture,actor_own_filter=own_filter)
    definition.pop("headerAxes",None)
    definition["combat"]={"maxHealth":health,"spawnX":frac(x),"spawnY":frac(-y),"velocityX":frac(vx),
         "velocityY":frac(-vy),"gravity":frac(0),"phases":[{"firstTick":0,"sourceState":target,"animation":anim,
              "hurtboxes":[rectangle(r) for r in hurtboxes[0]],"attacks":attacks}]}
    if protection:definition['combat']['phases'][0]['sourceNotHitBy']=protection
    if capture:
        index=next(i for i,c in enumerate(definition['program']['controllers']) if c['kind']=='hitdef')
        definition['combat']['phases'][0]['sourceHitDefController']=index
    node=link.node("combat:"+str(target),"object-combat-phase",hit,stateNumber=target,animation=anim)
    link.edge("contains",f"object:{target}",node,hit,"type","independent-combat-phase")
    link.edge("activates-combat-shape",node,link.animation(anim),hit,"trigger1","contact-window")
    layer=literal(header.get("sprpriority","0"),obj,"sprpriority")
    expect(-8<=layer<=8,obj,"sprpriority","unsupported source sprite layer")
    clip={"action":anim,"clock":"move","loop":False,"layer":layer}
    expect(f"sourceObject_{anim}" not in link.clips or link.clips[f"sourceObject_{anim}"]==clip,obj,"anim",
           "conflicting authored object animation binding")
    link.clips[f"sourceObject_{anim}"]=clip
    return definition,slots,physical


OBJECT_HIT_FIELDS={"attr","damage","guardflag","hitflag","pausetime","guard.pausetime",
                   "ground.hittime","guard.hittime","ground.velocity","guard.velocity","getpower","givepower","id"}

def combat_attack_descriptor(row,box,ticks,policy):
    hit=clean(row,OBJECT_HIT_FIELDS)
    expect(hit.get("attr","").replace(" ","").upper()=="S,NA" and hit.get("hitflag","MAF").upper()=="MAF",
           row,"attr","unsupported source object HitDef attribute/class")
    flag=hit.get("guardflag","").upper()
    heights={"MA":"Mid","HA":"High","LA":"Low","M":"Mid","H":"High","L":"Low"}
    expect(flag in heights,row,"guardflag","unsupported source object block eligibility")
    damage=pair(hit.get("damage","0,0"),row,"damage")
    pause=pair(hit.get("pausetime","0,0"),row,"pausetime")
    guard=pair(hit.get("guard.pausetime",hit.get("pausetime","0,0")),row,"guard.pausetime")
    expect(min(damage)>=0 and max(damage)<=100000,row,"damage","object damage exceeds bounds")
    expect(min(*pause,*guard)>=0 and max(*pause,*guard)<=60,row,"pausetime","object pause exceeds bounds")
    stun=literal(hit.get("ground.hittime"),row,"ground.hittime")
    block=literal(hit.get("guard.hittime"),row,"guard.hittime")
    expect(0<stun<=3600 and 0<block<=3600,row,"ground.hittime","invalid object hit/guard stun")
    knockback=literal(hit.get("ground.velocity","0"),row,"ground.velocity")
    guardback=literal(hit.get("guard.velocity","0"),row,"guard.velocity")
    expect(-256<=knockback<=0 and -256<=guardback<=0,row,"ground.velocity","unsupported object contact motion")
    get=pair(hit.get("getpower",""),row,"getpower")
    give=pair(hit.get("givepower",""),row,"givepower")
    expect(min(*get,*give)>=0,row,"getpower","negative source resource change cannot be silently dropped")
    left,top,right,bottom=box
    expect(left<right and top<bottom,row,"box","invalid authored attack rectangle")
    result=deepcopy(policy["attack"])
    result.update(offsetForward=frac(Fraction(left+right,2)),offsetUp=frac(Fraction(-top-bottom,2)),
        halfWidth=frac(Fraction(right-left,2)),halfHeight=frac(Fraction(bottom-top,2)),
        firstActiveFrame=ticks[0],lastActiveFrame=ticks[-1],damage=damage[0],guardDamage=damage[1],height=heights[flag],
        hitstunFrames=stun,blockstunFrames=block,groundKnockback=frac(-knockback),blockKnockback=frac(-guardback),
        groundGuardOnly="A" not in flag,rejectsLyingTargets=True,contactGroup=1,
        hitstopByOutcome={"hit":dict(zip(("attackerFrames","defenderFrames"),pause)),
                          "block":dict(zip(("attackerFrames","defenderFrames"),guard))},
        getPowerHit=get[0],getPowerGuard=get[1],givePowerHit=give[0],givePowerGuard=give[1])
    return result
