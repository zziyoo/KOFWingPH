"""Compile the unique authored legacy CMD state -1 into ordered data, not admission."""
from hashlib import sha256
import json
import re

from .expressions import parse_expression, ExpressionError, Expr
from .state200 import read_sections
from .command_bank import ENGINE, COMPILER_PIN, need


def expression(raw):
    try:
        # Legacy ProjHit/Guarded/Contact = 0|1, [operator] age.
        # The pinned compiler compares the contact timer only when it is
        # nonnegative, and negates the *whole* guarded comparison for =0.
        # Admit only a complete literal form; other comma syntax remains
        # subject to normal expression validation, never a fabricated timer.
        match=re.fullmatch(r"\s*(projhit|projguarded|projcontact)([0-9]{0,10})\s*=\s*([01])\s*,\s*(<=|>=|!=|=|<|>)?\s*([+-]?[0-9]{1,10})\s*",raw,re.I|re.ASCII) if len(raw)<=2048 else None
        if match:
            name,suffix,truth,op,age=match.groups()
            identifier=int(suffix or '0');value=int(age)
            if identifier>2147483647 or not -2147483648<=value<=2147483647:
                return Expr('unsupported','legacy projectile comparison outside integer range').document()
            timer=Expr('call',name.lower()+'time',(Expr('number',str(identifier)),))
            guarded=Expr('binary','&&',(Expr('binary','>=',(timer,Expr('number','0'))),
                Expr('binary',op or '=', (timer,Expr('number',str(value))))))
            return (Expr('unary','!', (guarded,)) if truth=='0' else guarded).document()
        # Pinned CNS expPostNot emits boolean-not after an atomic value
        # in legacy ignoreMostErrors mode. Keep the general expression
        # parser strict and admit only a complete standalone atom here.
        postfix = re.fullmatch(r"\s*([A-Za-z_][\w.]*\s*(?:\(\s*[+-]?\d+\s*\))?)\s*(!+)\s*",raw)
        if postfix and len(raw)<=2048:
            raw=postfix[2]+postfix[1]
        return parse_expression(raw).document()
    except ExpressionError as error:
        return Expr('unsupported', str(error)).document()


def controller(sec, guard_masks=False):
    all_, groups, attrs, gaps, effect_gaps = [], {}, {}, [], []
    for key, value in sec.entries:
        if key == 'triggerall':
            all_.append(expression(value))
        elif re.fullmatch(r'trigger[1-9]\d*', key):
            group = int(key[7:])
            if group > 128:
                gaps.append('trigger group outside budget')
            else:
                groups.setdefault(group, []).append(expression(value))
        elif key.startswith('trigger'):
            gaps.append('unknown trigger field')
        elif key in attrs:
            # Pinned CNS defaults to ignoreMostErrors and keeps the first
            # duplicate; only identical literal pause flags are admitted here.
            if key=='ignorehitpause' and attrs[key]==value and re.fullmatch(r'[+-]?\d{1,10}', value):
                continue
            (gaps if key in ('type','ignorehitpause','persistent') else effect_gaps).append('ambiguous repeated controller field')
        else:
            attrs[key] = value
    if not groups or sorted(groups) != list(range(1, len(groups) + 1)):
        gaps.append('noncontiguous numbered trigger groups')
    if len(all_) + sum(map(len, groups.values())) > 128:
        gaps.append('controller trigger budget exceeded')
    kind = attrs.pop('type', '').lower()
    explicit_pause = 'ignorehitpause' in attrs
    pause = attrs.pop('ignorehitpause', '0')
    if re.fullmatch(r'[+-]?\d{1,10}', pause) is None:
        # The pinned legacy CNS compiler calls Atoi(data), not its
        # expression compiler, for this flag. An authored parenthesized
        # value has no leading digits and therefore yields false.
        if not (pause.strip().startswith('(') and pause.strip().endswith(')') and
                expression(pause)['kind']!='unsupported'):
            gaps.append('unproved ignorehitpause')
        pause = '0'
    # The pinned CNS compiler disregards persistent on negative states.
    attrs.pop('persistent', None)
    effect = {'kind': kind}
    if kind == 'changestate' and 'value' in attrs and set(attrs) <= {'value', 'anim', 'ctrl'}:
        effect['destination'] = expression(attrs['value'])
        for field in ('anim', 'ctrl'):
            if field in attrs:
                effect[field] = expression(attrs[field])
    elif kind in ('varset', 'varadd'):
        # The pinned legacy varSetSub only consumes the variable target and
        # value; these two old motion fields are native-ignored parameters.
        compatibility={k:attrs.pop(k) for k in ('pausemovetime','supermovetime') if k in attrs
                       and re.fullmatch(r'[+-]?\d{1,10}',attrs[k])}
        if compatibility:effect['ignoredLegacyFields']=compatibility
        if set(attrs) == {'v', 'value'}:
            effect.update(index=expression(attrs['v']), value=expression(attrs['value']))
        elif set(attrs) == {'fv', 'value'}:
            effect.update(kind='f'+kind,index=expression(attrs['fv']),value=expression(attrs['value']))
        elif len(attrs) == 1 and (match := re.fullmatch(r'fvar\((.+)\)', next(iter(attrs)))):
            effect.update(kind='f'+kind,index=expression(match[1]),value=expression(next(iter(attrs.values()))))
        elif len(attrs) == 1 and (match := re.fullmatch(r'var\((\d+)\)', next(iter(attrs)))):
            effect.update(index=expression(match[1]), value=expression(next(iter(attrs.values()))))
        else:
            effect = {'kind': 'unsupported', 'sourceKind': kind}
    elif guard_masks and kind == 'envcolor' and set(attrs)=={'value','time','under'} and re.sub(r'\s+','',attrs['value'])=='255,255,255' and attrs['time']==attrs['under']=='1':
        effect={'kind':'envcolor-local','red':255,'green':255,'blue':255,'time':1,'under':1}
    elif guard_masks and kind == 'afterimage' and attrs == {'time':'1'} and int(pause)==0:
        effect={'kind':'reaction-afterimage','time':1}
    elif guard_masks and kind == 'afterimage' and int(pause) in (0,1):
        from .action_bank import operands
        fields=dict(attrs)
        if explicit_pause:fields['ignorehitpause']=pause
        try:effect={'kind':'afterimage-local','values':operands('afterimage',fields)}
        except ValueError:effect={'kind':'unsupported','sourceKind':kind}
    elif guard_masks and kind == 'nothitby' and set(attrs) <= {'value','value2','time'}:
        slots=[k for k in ('value','value2') if k in attrs]
        mask=re.sub(r'\s+','',attrs[slots[0]]).upper() if len(slots)==1 else ''
        if mask in (',AT','SCA'):
            effect={'kind':'guard-throw-mask' if mask==',AT' else 'root-exclusion-mask','slot':0 if slots[0]=='value' else 1,'mask':mask,'time':expression(attrs.get('time','1'))}
        else:effect={'kind':'unsupported','sourceKind':kind}
    elif kind == 'varrandom' and 'v' in attrs and set(attrs)<={'v','range'}:
        from .combat_profile import split_values
        bounds=split_values(attrs['range']) if 'range' in attrs else ['1000']
        if 1<=len(bounds)<=2 and all(bounds):
            effect={'kind':'varrandom','index':expression(attrs['v']),'range':[expression(v) for v in bounds]}
        else:effect={'kind':'unsupported','sourceKind':kind}
    elif kind == 'defencemulset' and 'value' in attrs and set(attrs)<={'value','multype','onhit'} and attrs.get('multype','0') in ('0','1'):
        # All admitted ordered banks prove the legacy (MUGEN) DEF dialect.
        effect={'kind':'defencemulset','value':expression(attrs['value']),
                'multype':expression(attrs.get('multype','0')),'onhit':expression(attrs.get('onhit','1'))}
    elif kind == 'helper':
        from .combat_profile import split_values
        # The pinned legacy Helper compiler has no sprpriority parameter.
        # Only normal keyctrl 0 or 1, same-scale P1 helpers are admitted here.
        allowed={'id','stateno','helpertype','keyctrl','name','postype','pos','facing','ownpal','pausemovetime','supermovetime','sprpriority'}
        pos=split_values(attrs.get('pos','0,0'))
        name=attrs.get('name','""')
        if (set(attrs)<=allowed and {'id','stateno'}<=set(attrs) and attrs.get('helpertype','normal').lower()=='normal'
            and attrs.get('keyctrl','0') in ('0','1') and attrs.get('postype','p1').lower() in ('p1','left','right')
            and len(pos)==2 and re.fullmatch(r'"[^"\\]{0,128}"',name)
            and re.fullmatch(r'[+-]?\d{1,10}',attrs.get('sprpriority','0'))):
            effect={'kind':'helper-root','name':name[1:-1],'x':expression(pos[0]),'y':expression(pos[1])}
            if attrs.get('keyctrl','0')=='1':effect['keyctrl']=expression('1')
            if attrs.get('postype','p1').lower()!='p1':effect['postype']=attrs['postype'].lower()
            for field,default in {'id':'0','stateno':'0','facing':'1','ownpal':'0','pausemovetime':'0','supermovetime':'0'}.items():
                effect[field]=expression(attrs.get(field,default))
        else:effect={'kind':'unsupported','sourceKind':kind}
    elif kind == 'targetstate' and 'value' in attrs and set(attrs)<={'value','id'}:
        effect={'kind':'targetstate-root','id':expression(attrs.get('id','-1')),'destination':expression(attrs['value'])}
    elif kind in ('poweradd','powerset') and set(attrs)=={'value'}:
        effect={'kind':kind+'-root','value':expression(attrs['value'])}
    elif kind == 'attackmulset' and set(attrs)=={'value'}:
        effect={'kind':'attackmulset','value':expression(attrs['value'])}
    elif kind == 'modifyexplod' and 'scale' in attrs and set(attrs)<={'id','scale'}:
        from .combat_profile import split_values
        scale=split_values(attrs['scale'])
        if len(scale)==2 and all(scale):
            effect={'kind':'modifyexplod-root','id':expression(attrs.get('id','-1')),
                    'scalex':expression(scale[0]),'scaley':expression(scale[1])}
            if explicit_pause:
                effect['ignorehitpause']=expression(pause)
        else:effect={'kind':'unsupported','sourceKind':kind}
    elif kind == 'removeexplod' and set(attrs)<={'id'}:
        effect={'kind':'removeexplod-root','id':expression(attrs.get('id','-1'))}
    elif kind == 'explod':
        from .combat_profile import split_values
        # Legacy CNS's ignored name is not an object identity; native uses ID.
        if 'name' in attrs and re.fullmatch(r'"[ -~]{0,128}"',attrs['name']):
            attrs.pop('name')
        allowed={'anim','id','postype','pos','bindtime','removetime','ownpal','ontop',
                 'pausemovetime','supermovetime','sprpriority','facing','scale'}
        pos=split_values(attrs.get('pos','0,0'))
        scale=split_values(attrs.get('scale','1,1'))
        if attrs.get('postype','p1').lower()=='p2':
            random=split_values(attrs['random']) if 'random' in attrs else []
            literal=lambda v: re.fullmatch(r'\d{1,6}(?:\.\d{1,6})?',v) is not None
            if ('anim' in attrs and set(attrs)<=allowed|{'random','supermove'} and len(pos)==len(scale)==2
                and len(random) in (0,2) and all(literal(v) for v in random)
                and attrs.get('bindtime','1')=='1' and attrs.get('supermove','0') in ('0','1')
                and not ('supermove' in attrs and 'supermovetime' in attrs)):
                effect={'kind':'explod-root','postype':'p2','x':expression(pos[0]),'y':expression(pos[1]),
                        'scalex':expression(scale[0]),'scaley':expression(scale[1])}
                for field,default in {'anim':'0','id':'0','bindtime':'1','removetime':'-2','ownpal':'0','ontop':'0',
                                      'pausemovetime':'0','supermovetime':'-1' if attrs.get('supermove')=='1' else '0','sprpriority':'0','facing':'1'}.items():
                    effect[field]=expression(attrs.get(field,default))
                effect['ignorehitpause']=expression(pause if explicit_pause else '1')
                if random:effect.update(randomx=expression(random[0]),randomy=expression(random[1]))
            else:effect={'kind':'unsupported','sourceKind':kind}
        elif ('anim' in attrs and 'id' in attrs and set(attrs)<=allowed and
            attrs.get('postype','p1').lower() in ('p1','left','right') and len(pos)==len(scale)==2):
            effect={'kind':'explod-root','postype':attrs.get('postype','p1').lower(),
                    'x':expression(pos[0]),'y':expression(pos[1]),
                    'scalex':expression(scale[0]),'scaley':expression(scale[1])}
            for field,default in {'anim':'0','id':'-1','bindtime':'1','removetime':'-2','ownpal':'0','ontop':'0',
                                  'pausemovetime':'0','supermovetime':'0','sprpriority':'0','facing':'1'}.items():
                effect[field]=expression(attrs.get(field,default))
            effect['ignorehitpause']=expression(pause if explicit_pause else '1')
        else:effect={'kind':'unsupported','sourceKind':kind}
    elif kind == 'playsnd':
        from .combat_profile import split_values
        # Native compiler emits Value first and then the optional parameters
        # in this exact order. Retain evaluated metadata, not a playback claim.
        ordered=('channel','lowpriority','pan','abspan','volume','volumescale','freqmul','loop','priority',
                 'loopstart','loopend','startposition','loopcount','stopongethit','stoponchangestate')
        parts=split_values(attrs.get('value',''))
        prefix=re.fullmatch(r'([sSfF]?)(.+)',parts[0]) if len(parts)==2 else None
        if prefix and parts[1] and set(attrs)<={'value',*ordered}:
            effect={'kind':'playsnd-local','bank':prefix[1].upper() or 'S',
                    'group':expression(prefix[2]),'sample':expression(parts[1])}
            for key in ordered:
                if key in attrs:effect[key]=expression(attrs[key])
        else:effect={'kind':'unsupported','sourceKind':kind}
    elif kind == 'stopsnd' and set(attrs)=={'channel'}:
        effect={'kind':'stopsnd-local','channel':expression(attrs['channel'])}
    elif kind in ('velset','veladd','velmul','posset','posadd') and attrs and set(attrs)<={'x','y'}:
        effect={'kind':kind+'-root',**{k:expression(attrs[k]) for k in ('x','y') if k in attrs}}
    elif kind == 'width' and attrs and set(attrs)<={'edge','player','value'}:
        from .combat_profile import split_values
        keys=[k for k in ('edge','player') if k in attrs] or ['value']
        vectors={k:split_values(attrs[k]) for k in keys}
        if all(1<=len(v)<=2 and all(v) for v in vectors.values()):
            effect={'kind':'width-root',**{k:[expression(x) for x in v] for k,v in vectors.items()}}
        else:effect={'kind':'unsupported','sourceKind':kind}
    elif kind == 'pause' and 'time' in attrs and set(attrs)<={'time','movetime','pausebg','endcmdbuftime'}:
        if attrs.get('movetime','0')=='0' and attrs.get('pausebg','1')=='1' and attrs.get('endcmdbuftime','0')=='0':
            effect={'kind':'pause-root','time':expression(attrs['time'])}
        else:effect={'kind':'unsupported','sourceKind':kind}
    elif kind == 'afterimagetime' and set(attrs)=={'time'} and re.fullmatch(r'[+-]?[0-9]{1,4}',attrs['time']):
        effect={'kind':'afterimagetime-local','time':int(attrs['time'])}
    elif kind == 'assertspecial' and 'flag' in attrs and set(attrs)<={'flag','flag2','flag3'}:
        flags=[attrs[k].lower() for k in ('flag','flag2','flag3') if k in attrs]
        if flags==['nomusic']:
            effect={'kind':'assertspecial-nomusic'}
        elif all(f in ('noairguard','nojugglecheck','noshadow','unguardable') for f in flags):
            effect={'kind':'assertspecial-local','flags':flags}
        else:effect={'kind':'unsupported','sourceKind':kind}
    elif kind in ('displaytoclipboard','appendtoclipboard') and 'text' in attrs and set(attrs)<={'text','params'}:
        # The native compiler evaluates params before formatting the debug text.
        # A top-level legacy subject comma belongs to its expression, not the list.
        from .combat_profile import split_values
        raw=attrs.get('params','')
        quoted=attrs['text']
        # The pinned compiler uses Go strconv.Unquote. Admit the common
        # unambiguous ASCII escapes; retain decoded text with typed params.
        encoded=quoted[1:-1] if quoted.startswith('"') and quoted.endswith('"') else None
        if encoded is not None and len(encoded)<=1024 and re.fullmatch(r'(?:[ !#-\[\]-~]|\\[nrt"\\])*',encoded) and '"' not in raw and '\\' not in raw:
            decoded=re.sub(r'\\([nrt"\\])',lambda m: {'n':'\n','r':'\r','t':'\t','"':'"','\\':'\\'}[m[1]],encoded)
            pieces=split_values(raw) if raw else []
            values=[];i=0;valid=True
            while i<len(pieces):
                part=pieces[i];i+=1
                if re.fullmatch(r'(?:enemy|enemynear|helper|root|parent|target|partner|playerid)(?:\(\d+\))?',part,re.I):
                    if i>=len(pieces):valid=False;break
                    part+=','+pieces[i];i+=1
                if not part:valid=False;break
                values.append(expression(part))
            if valid and len(values)<=100 and len(decoded)<=512:
                effect.update(text=decoded,params=values)
            else:effect={'kind':'unsupported','sourceKind':kind}
        else:effect={'kind':'unsupported','sourceKind':kind}
    # Native Null compiler returns nullStateController without evaluating attributes.
    elif kind != 'null':
        effect = {'kind': 'unsupported', 'sourceKind': kind}
    if effect_gaps:
        effect={'kind':'unsupported','sourceKind':kind,'reason':'; '.join(effect_gaps)}
    return dict(line=sec.line, all=all_, groups=[groups[x] for x in sorted(groups)],
                ignoreHitPause=int(pause) != 0, gap='; '.join(gaps), effect=effect)


def compile_selection(sources, air, bank_wire, archive):
    bank = json.loads(bank_wire)
    info = getattr(sources, 'source_info', {})
    member = info.get('commandMember')
    need(member in sources and not info.get('coordinateScopeError'), 'unproved DEF command owner')
    need(bank['schema'] == 'source-command-bank-v1' and bank['engine'] == ENGINE and
         bank['compilerSource'] == COMPILER_PIN and bank['legacy'] and bank['archive'] == archive and
         bank['commandSource'] == sha256(sources[member].encode()).hexdigest(), 'command/selection source mismatch')
    defs = []
    for name, source in sources.items():
        if name.lower().endswith('.zss'):
            raise ValueError('unproved ZSS global ordering')
        sections = read_sections(source)
        for idx, sec in enumerate(sections):
            if sec.title == 'statedef -1':
                defs.append((name, sections, idx))
    need(len(defs) == 1 and defs[0][0] == member, 'state -1 must have one proved authored CMD owner')
    _, sections, start = defs[0]
    rows = []
    for sec in sections[start+1:]:
        if sec.title.startswith('statedef '):
            break
        if sec.title.startswith('state '):
            rows.append(controller(sec))
    need(0 < len(rows) <= 4096, 'invalid selection controller inventory')
    return dict(schema='source-ordered-selection-v1', engine=ENGINE, archive=archive,
                commandBank=sha256(bank_wire).hexdigest(), source=bank['commandSource'],
                controllers=rows, scope='authored root state -1 only; caller owns eligibility, live facts and state execution; no roster admission')


def compile_negative(sources, air, bank_wire, archive):
    """Collect unique legacy -3/-2 bodies from the verified DEF compiler domain.

    Cross-file duplicate negative bodies are deliberately not guessed. Reached
    unsupported controllers remain in place and must cause a runtime refusal.
    """
    selection = compile_selection(sources, air, bank_wire, archive)
    info = sources.source_info
    members = info.get('stateCompilerMembers')
    common = getattr(sources, 'native_common', None)
    common_sha = None
    if members is None and common is not None:
        from .common_states import CommonSource, content, PIN, FILE
        need(isinstance(common, CommonSource) and common is getattr(sources, '_archive_common', None)
             and common.archive == content(sources) and common.air == sha256(air.encode()).hexdigest()
             and common.info == tuple(info.items()), 'unproved external state member')
        # The pinned fallback is ZSS and its inventory is exclusively positive.
        headers = re.findall(r'(?im)^\s*\[statedef\s+([+-]?\d+)\s*[;\]]', common.text)
        need(len(headers)==53 and len(set(headers))==53 and all(int(n)>=0 for n in headers),
             'unproved negative state in external common member')
        # Native legacy negoverride retains the first negative body when
        # the same authored ST member is read more than once (Krizalid).
        members = list(dict.fromkeys(member for _, member in common.order))
        common_sha = PIN[FILE]
    need(info.get('definitionMember') and not info.get('coordinateScopeError') and isinstance(members,list)
         and len(members)==len(set(members)) and info['commandMember'] in members
         and all(m in sources and not m.lower().endswith('.zss') for m in members),
         'unproved DEF executable state member inventory')
    phases = {-3: [], -2: []}
    for name,source in sources.items():
        sections = read_sections(source)
        for i,sec in enumerate(sections):
            match = re.fullmatch(r'statedef\s+(-\d+)',sec.title)
            if not match:continue
            n = int(match[1])
            need(name in members, 'negative state outside DEF executable state members')
            need(n in (-3,-2,-1), 'unproved additional negative state')
            if n == -1:continue
            need(not sec.entries, 'unproved negative StateDef header')
            rows=[]
            for child in sections[i+1:]:
                if child.title.startswith('statedef '):break
                if child.title.startswith('state '):rows.append(controller(child,guard_masks=True))
            need(len(rows)<=4096, 'negative controller budget exceeded')
            phases[n].append(dict(state=n,member=name,source=sha256(source.encode()).hexdigest(),line=sec.line,controllers=rows))
    need(all(len(p)<=1 for p in phases.values()), 'duplicate negative StateDef owner')
    return dict(schema='source-ordered-negative-v1',engine=ENGINE,archive=archive,
                commandBank=selection['commandBank'],commandSource=selection['source'],commonSource=common_sha,
                executableMembers=[dict(member=m,source=sha256(sources[m].encode()).hexdigest()) for m in sorted(members)],
                phases=[p[0] if p else dict(state=n,member=None,source=None,line=None,controllers=[])
                        for n,p in phases.items()],
                scope='authored legacy -3/-2 only; unsupported reached effects refuse; no positive state execution or roster admission')
