"""Lossless source inventory and dependency IR; parsing is not runtime acceptance."""
from collections import defaultdict
import hashlib
import re

from .air import parse_air
from .state200 import read_sections, Section
from .expressions import parse_expression, trigger_expression, ExpressionError


def state_header_axes(entries):
    """Pinned native constructor S/I/N; U inherits *only the named axis*.
    Negative states never enter this path. Keep invalid/ambiguous input inspectable.
    """
    axes={}
    for key,default,valid in (('type','S','SCAL'),('movetype','I','IAH'),('physics','N','SCAN')):
        raw=[v for k,v in entries if k==key]
        val=raw[0].upper() if len(raw)==1 else None
        origin=('default' if not raw else 'inherit' if val=='U' else 'explicit'
                if val is not None and len(val)==1 and val in valid else 'unknown')
        axes[key]={'origin':origin,'value':default if not raw else val}
    return axes


def target_state_edge(number, entries):
    """Report a cross-entity transfer, not an issuer's local ChangeState edge.

    Native TargetState.Run defaults both selectors to -1 (all); targetState
    resolves IDs again, clears each receiver's ctrl and requests stateChange1.
    No receiver state initialization/body is executed by that controller.
    The current executing library is distinct from the receiver's own library.
    """
    edge={'receiver':'retainedTargets','library':'issuer' if number in (-2,-4) else 'executingStateOwner',
          'entry':'deferBody','status':'literal'}
    if any(key=='redirectid' for key,_ in entries):
        return {**edge,'status':'unresolved','reason':'redirectID changes the issuer'}
    for name,default in (('value',None),('id',-1),('index',-1)):
        fields=[v.strip() for k,v in entries if k==name]
        if not fields and default is not None:
            edge[name]=default
            continue
        if len(fields)!=1 or not re.fullmatch(r'[+-]?[0-9]{1,10}',fields[0]):
            return {**edge,'status':'unresolved','reason':f'{name} is missing, duplicated or not a proved int32 literal'}
        value=int(fields[0])
        if not -2147483648 <= value <= 2147483647:
            return {**edge,'status':'unresolved','reason':f'{name} is outside int32'}
        edge['state' if name=='value' else name]=value
    if edge['state']<0:edge['status']='noTransfer'
    return edge


def build_ir(sources, air):
    ir={'format':1,'status':'source-parsed','runtimeComplete':False,'sourceFiles':{},
        'states':[],'commands':[],'otherSections':[],'parseIssues':[],'sourceFileOrder':list(sources)}
    if hasattr(sources,"source_info"):ir["sourceInfo"]=dict(sources.source_info)
    for file,text in sources.items():
        ir['sourceFiles'][file]=hashlib.sha256(text.encode('utf-8')).hexdigest()
        current=None
        for section in read_sections(text):
            row={'file':file,'line':section.line,'title':section.title,'entries':list(section.entries)}
            match=re.fullmatch(r'statedef\s+(-?\d+)',section.title)
            if match:
                current={**row,'number':int(match[1]),'controllers':[]}
                if current['number']>=0:current['headerAxes']=state_header_axes(row['entries'])
                ir['states'].append(current)
            elif section.title.startswith('state ') and current is not None:
                row.update(condition=None,stateDependencies=[],expressions=[],semantics={})
                try:row['condition']=trigger_expression(section.entries).document()
                except ExpressionError as e:
                    ir['parseIssues'].append({'file':file,'line':section.line,'field':'condition','reason':str(e)})
                fields=dict(section.entries)
                kind=fields.get('type','').lower()
                row['type']=kind
                for key in ('persistent','ignorehitpause'):
                    value=fields.get(key,'1' if key=='persistent' else '0')
                    row['semantics'][key]=value
                if kind=='targetstate':row['receiverStateTransfer']=target_state_edge(current['number'],section.entries)
                if kind=='targetbind':
                    from .source_target_bind import fields as bind_fields
                    binding={'receiver':'retainedTargets','library':'receiver','pairRequired':True,
                             'origin':{'file':file,'line':section.line}}
                    try:
                        compiled=bind_fields(fields)
                        binding.update(status='literal',operands={k:int(x['value']) for k,x in compiled.items()})
                    except (KeyError,ValueError) as error:
                        binding.update(status='unresolved',reason=str(error))
                    row['receiverBinding']=binding
                if kind in ('changestate','selfstate','helper','targetstate'):
                    field='stateno' if kind=='helper' else 'value'
                    value=fields.get(field,'')
                    if re.fullmatch(r'-?\d+',value):row['stateDependencies'].append(int(value))
                # Keep raw duplicate entries even when individual values cannot be parsed.
                for key,value in section.entries:
                    if key.startswith('trigger') or key=='type':continue
                    try:ast=parse_expression(value).document()
                    except ExpressionError:ast=None
                    row['expressions'].append({'field':key,'source':value,'ast':ast})
                current['controllers'].append(row)
            elif section.title=='command':ir['commands'].append(row)
            else:ir['otherSections'].append(row)
    ir['actions'],ir['airDiagnostics']=parse_air(air)
    ir['stateDependencies']={str(s['number']):sorted({d for c in s['controllers'] for d in c['stateDependencies']})
                             for s in ir['states']}
    ir['globalStates']=[{'file':s['file'],'line':s['line'],'number':s['number']}
                        for s in ir['states'] if s['number']<0]
    return ir


# The controller-name vocabulary from the pinned CNS compiler's scmap.
# It guards suppressed bodies against known native compilation errors;
# membership does NOT assert that a controller is implemented by NewKOF.
_NATIVE_CNS_CONTROLLER_NAMES=frozenset("""
afterimage afterimagetime allpalfx angleadd angledraw anglemul angleset appendtoclipboard
assertanalogvector assertcommand assertinput assertspecial attackdist attackmulset bgpalfx
bindtoparent bindtoroot bindtotarget camera changeanim changeanim2 changemovelist changestate
clearclipboard ctrlset defencemulset depth depthbound destroyself dialogue displaytoclipboard
dizzypointsadd dizzypointsset dizzyset envcolor envshake explod explodbindtime fallenvshake
forcefeedback gamemakeanim gethitvarset gravity groundleveloffset guardbreakset guardpointsadd
guardpointsset height helper hitadd hitby hitdef hitfalldamage hitfallset hitfallvel hitoverride
hitvelset lifeadd lifebaraction lifeset loadfile loadstate makedust mapadd mapreset mapset
matchrestart modifybgctrl modifybgctrl3d modifybgm modifyexplod modifyhitdef modifyplayer
modifyprojectile modifyreflection modifyreversaldef modifyshadow modifysnd modifystagebg
modifystagevar modifystoryboard modifytext movehitreset nothitby null offset overrideclsn palfx
parentmapadd parentmapset parentvaradd parentvarset pause playbgm playerpush playsnd posadd
posfreeze posset poweradd powerset printtoconsole projectile redlifeadd redlifeset remappal
remapsprite removeexplod removestoryboard removetext reversaldef rootmapadd rootmapset
rootvaradd rootvarset roundtimeadd roundtimeset runstate savefile savestate scoreadd screenbound
selfstate shaderset shiftinput sndpan sprpriority statetypeset stopsnd storyboard superpause
tagin tagout targetadd targetbind targetdizzypointsadd targetdrop targetfacing
targetguardpointsadd targetlifeadd targetpoweradd targetredlifeadd targetscoreadd targetstate
targetveladd targetvelset teammapadd teammapset text trans transformclsn transformsprite turn
varadd varrandom varrangeset varset veladd velmul velset victoryquote width zoom
""".split())


def select_archive_positive_states(ir):
    """Select only proved cross-file CNS nonnegative first definitions.

    The input inventory remains lossless. Same-file duplicates, negative
    states, unproved DEF scopes and syntax diagnostics retain old gates.
    Native CNS compiles even later cross-file definitions before discarding
    their executable bodies; this is not a certificate of native compilation.
    """
    info=ir.get('sourceInfo',{})
    order=info.get('stateCompilerOrder')
    members=info.get('stateCompilerMembers')
    if not (info.get('definitionMember') and not info.get('coordinateScopeError') and
            isinstance(order,list) and isinstance(members,list) and
            len(order)==len(members) and all(isinstance(f,str) and not f.lower().endswith('.zss') for f in order) and
            len(set(order))==len(order) and set(order)==set(members)):
        return ir,None
    ranks={name:i for i,name in enumerate(order)}
    if any(state['file'] not in ranks for state in ir['states']):
        return ir,None
    groups=defaultdict(list)
    for state in ir['states']:
        if 0<=state['number']<=2147483647:groups[state['number']].append(state)
    suppressed=set()
    receipts=[]
    for number,rows in sorted(groups.items()):
        if (len(rows)<2 or len({row['file'] for row in rows})!=len(rows) or
            any(c['condition'] is None for row in rows for c in row['controllers'])):
            continue
        chosen,*losers=sorted(rows,key=lambda row:ranks[row['file']])
        # Later files are still parsed by native CNS. An unknown controller
        # type is an error there, even though its body would never execute.
        if any(any(axis['origin']=='unknown' for axis in row['headerAxes'].values()) or
               any(c['type'] not in _NATIVE_CNS_CONTROLLER_NAMES or
                   sum(k=='type' for k,_ in c['entries'])!=1 for c in row['controllers'])
               for row in losers):
            continue
        def site(row):return {'file':row['file'],'line':row['line']}
        receipts.append({'state':number,'selected':site(chosen),'suppressed':[site(row) for row in losers]})
        suppressed.update((row['file'],row['line']) for row in losers)
    if not receipts:return ir,None
    states=[row for row in ir['states'] if (row['file'],row['line']) not in suppressed]
    effective={**ir,'states':states,'stateDependencies':{
        str(row['number']):sorted({d for c in row['controllers'] for d in c['stateDependencies']}) for row in states}}
    return effective,{'rule':'CNS-cross-file-nonnegative-first-definition','compilerOrder':list(order),
        'suppressedDefinitions':receipts}


def source_sections(ir):
    """Shared lowering input; reconstruct sections from serialized IR, never reparse source."""
    rows=[*ir['commands'],*ir['otherSections']]
    for state in ir['states']:
        rows.append(state)
        rows.extend(state['controllers'])
    order={name:i for i,name in enumerate(ir.get('sourceFileOrder',ir['sourceFiles']))}
    for row in sorted(rows,key=lambda r:(order[r['file']],r['line'])):
        yield row['file'],Section(row['title'],row['line'],[tuple(entry) for entry in row['entries']])


def selected_state(ir, number):
    matches=[s for s in ir['states'] if s['number']==number]
    if len(matches)!=1:raise ValueError('selected state must have exactly one source definition')
    return matches[0]


def summarize_gaps(gaps):
    """Group mechanism roots separately from cascading route/chain failures.

    Counts classify diagnostics, not independent engine features or completed moves.
    Stable IDs include the field and mechanism detail; examples retain source IDs.
    """
    roots=defaultdict(list);consequences=[]
    for index,gap in enumerate(gaps):
        reason=gap['reason'];lower=reason.lower()
        if any(s in lower for s in ('target state not compiled','source not compiled',
                                   'source has no complete entry','no compiled root entry',
                                   'uncompiled or competing automatic transition')):
            consequences.append(index);continue
        if 'unmapped controller fields:' in lower:
            category='controller-fields';detail=lower.split('unmapped controller fields:',1)[1].strip()
        elif 'unmapped controller:' in lower:
            category='controller-kind';detail=lower.split('unmapped controller:',1)[1].strip()
        elif 'expression' in lower:
            category='expression';detail=re.sub(r'var\(\d+\)|fvar\(\d+\)','variable',lower)
        elif 'trigger' in lower or 'condition' in lower:category='condition';detail=lower
        elif 'state property' in lower:category='state-property';detail=gap.get('field','')
        elif 'air' in lower or 'animation' in lower:category='animation';detail=lower
        elif 'command' in lower or 'buffer' in lower:category='command';detail=lower
        else:category='other';detail=lower
        # Normalize state/tick constants only for grouping diagnostic wording.
        detail=re.sub(r'\b\d+\b','#',detail)
        roots[(category,gap.get('field',''),detail)].append(index)
    groups=[]
    for (category,field,detail),indices in sorted(roots.items()):
        key=category+'|'+field+'|'+detail
        groups.append({'id':hashlib.sha256(key.encode()).hexdigest()[:16],'category':category,
                       'field':field,'mechanism':detail,'occurrences':len(indices),'gapIndices':indices})
    return {'occurrences':len(gaps),'independentRootGroups':len(groups),
            'repeatedRootOccurrences':sum(len(v)-1 for v in roots.values()),
            'upstreamConsequences':len(consequences),'upstreamGapIndices':consequences,'roots':groups}
