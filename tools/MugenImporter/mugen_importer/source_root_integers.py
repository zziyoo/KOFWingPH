"""Bounded proof of original owned CNS integer birth/round storage."""
import re
from .expressions import parse_expression, ExpressionError
from .source_coordinates import base_mugen1
from .source_objects import expect, variable, ObjectGap


def declare(link, domain, rows):
    selected=domain.get('rootIntegerSlots')
    if selected is None:return
    info=link.original.get('sourceInfo',{})
    anchor=rows[domain['rootNeutralState']][0] if rows.get(domain['rootNeutralState']) else link.original['states'][0]
    try:base_mugen1(info)
    except ValueError as err:raise ObjectGap(anchor,'IntPersistIndex',str(err)) from err
    member=info.get('characterCnsMember')
    expect(bool(member),anchor,'IntPersistIndex','native integer policy needs the DEF-selected CNS')
    sections=[s for s in link.original['otherSections'] if s['file']==member and
              (s['title']=='data' or s['title'].endswith('.data'))]
    expect(len(sections)<=1 and (not sections or sections[0]['title']=='data'),
           sections[0] if sections else anchor,'IntPersistIndex','ambiguous or localized CNS Data persistence policy')
    values=[v for k,v in sections[0]['entries'] if k=='intpersistindex'] if sections else []
    where=sections[0] if sections else anchor
    expect(len(values)<=1,where,'IntPersistIndex','duplicate source IntPersistIndex')
    raw=values[0] if values else '2147483647'
    expect(re.fullmatch(r'[0-9]{1,10}',raw) is not None and int(raw)<=2147483647,
           where,'IntPersistIndex','native IntPersistIndex needs a proved nonnegative int32')
    from .source_global_bank import slot_ref,root_assignment
    from .native_root_entry import initial_cells
    used={k for k,_ in initial_cells(link.round_entry)};root_writes=set(used)
    from .combat_profile import ast_document
    for row in (link.round_entry or {}).get('writes',()):
        if 'identityCondition' in row:
            used.update(f"var({int(n.args[0].value)})" for n in ast_document(row['identityCondition']).walk()
                        if n.kind=='rootvar' and n.value=='var')
    for root in ([*rows.get(-3,[]),*rows.get(-2,[])] if link.own_minus_three else rows.get(-2,[])):
        for ctl in root['controllers']:
            if ctl['type'] in ('varset','varadd'):
                try:slot,_,_=root_assignment(ctl,dict(ctl['entries']),domain.get('rootFloatSlots',[]))
                except ObjectGap:continue # regular controller gate reports this
                used.add(slot);root_writes.add(slot)
    for root in [*rows.get(domain['rootNeutralState'],[]),*rows.get(domain.get('nativeOpeningState'),[])]:
        for ctl in root['controllers']:
            if root['number']==domain.get('nativeOpeningState') and domain.get('nativeOpeningOwnRandom') is True and ctl['type']=='varrandom':
                from .native_random import opening_var_random
                try:slot,_,(lo,hi)=opening_var_random(ctl)
                except ValueError as error:raise ObjectGap(ctl,'varrandom',str(error)) from error
                expect(slot in {f'var({n})' for n in selected},ctl,'varrandom','own opening random write is not in the declared native root bank')
                used.add(slot);root_writes.add(slot)
                old=link.native_opening_random_ranges.get(slot,(lo,hi))
                link.native_opening_random_ranges[slot]=(min(old[0],lo),max(old[1],hi))
            for k,v in ctl['entries']:
                if not(k.startswith('trigger') or ctl['type']=='changeanim' and k=='value'):continue
                try:used.update(slot_ref(n) for n in parse_expression(v).walk())
                except ExpressionError:continue # the source trigger gate owns invalid expressions
    # A selected direct configuration Helper can supply an actual root
    # reference through ParentVarSet. Its complete body is proved separately
    # by the opening linker before any runtime plan can be published.
    configuration=link.creations.get(domain.get('rootOpeningConfigHelper'))
    if configuration is not None and configuration[1]['number']==-2:
        for body in rows.get(configuration[0],[]):
            for ctl in body['controllers']:
                if ctl['type']=='parentvarset':
                    try:slot,_,_=variable(ctl,dict(ctl['entries']))
                    except ObjectGap:continue
                    used.add(slot)
    expect(all(f'var({n})' in used for n in selected),anchor,'rootIntegerSlots',
           'unproved chosen slot has no authored root controller reference')
    link.native_integers={'slots':sorted(selected),'persistFrom':min(int(raw),60)}
    link.native_integer_proof={**link.native_integers,'origin':'authored' if values else 'source-default',
                               'sourceIntPersistIndex':int(raw),'file':member,'line':sections[0]['line'] if sections else None}

    floats=domain.get('rootFloatSlots')
    if floats is not None:
        from .native_round_host import persistence
        try:value,origin=persistence(sections,'floatpersistindex')
        except ValueError as error:raise ObjectGap(where,'FloatPersistIndex',str(error)) from error
        expect(all(f'fvar({n})' in root_writes for n in floats),anchor,'rootFloatSlots','unproved float slot has no authored root reference')
        extra=dict(floatSlots=sorted(floats),floatPersistFrom=min(60 if max(floats)>=40 else 40,int(value)))
        link.native_integers.update(extra)
        link.native_integer_proof.update(extra,sourceFloatPersistIndex=int(value),floatOrigin=origin)
