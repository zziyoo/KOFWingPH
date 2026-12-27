"""Exact reached-but-inert native neutral presentation case.

Not an AfterImage runtime or a blanket visual-controller exception. The fixed
public native queue proof is recorded in R19C_NATIVE_NEUTRAL_AFTERIMAGE.md.
Only a complete single-site ordinary native root corpus has no observable
history in this exact default time-one lane.
"""
from .expressions import parse_expression
from .global_objects import executable_cns_member
from .source_text import source_lines
from .whole_registry import SourceGap

REFERENCE='5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0'


def prove(row,controller,condition,link):
    def require(ok,message):
        if not ok:raise SourceGap(controller,'afterimage','source neutral: '+message)
    fields=dict(controller['entries'])
    # Even ignorehitpause=0 is not an innocuous explicit default: the source
    # AfterImage controller has its own recording pause field as well.
    require(len(controller['entries'])==3 and set(fields)=={'type','trigger1','time'} and
            fields['time']=='1' and condition==parse_expression('time=0'),
            'only exact local AfterImage time=1 at Time=0 with all other source defaults is proved')
    require(link is not None and link.schema_version==2 and link.round_entry is not None and
            (link.round_entry['target']==row['number'] or row['number']==0 and
             link.round_entry.get('openingHost') is True and bool(link.round_entry.get('openingNeutral'))) and
            link.native_integers is not None and
            not (link.transfer_runtime or link.target_bind_runtime or link.winner is not None or
                 link.palette_bootstrap is not None or link.opening_config is not None or link.opening_retirement is not None),
            'inert default AfterImage requires its own proved ordinary native root entry and closed lifecycle')
    info=link.original.get('sourceInfo',{});states=link.original['states'];members=info.get('stateCompilerMembers')
    require(isinstance(members,list) and bool(members) and all(m in link.sources for m in members) and
            all(executable_cns_member(info,s['file']) for s in states),
            'cannot prove all executable DEF state members for AfterImage history exclusion')
    # Deliberately inspect the raw DEF-selected files as well. The unified
    # positive-state precedence step can hide alternate bodies from the IR;
    # this narrow certificate never infers absence of history from that view.
    raw_sites=[]
    for member in members:
        header=None
        for line,raw in enumerate(source_lines(link.sources[member]),1):
            text=raw.partition(';')[0].strip()
            if text.startswith('['):header=line;continue
            key,sep,value=text.partition('=')
            if not sep:continue
            key=key.strip().lower();value=value.strip().lower()
            require('afterimage' not in key,'raw executable source has an additional afterimage history parameter')
            if key=='type' and 'afterimage' in value:raw_sites.append((member,header,value))
    require(raw_sites==[(controller['file'],controller['line'],'afterimage')],
            'raw executable source contains alternate, retimed or unproved afterimage history')
    sites=[]
    for s in states:
        for c in s['controllers']:
            if c['type'] in ('afterimage','afterimagetime'):sites.append((s,c))
            require(not any('afterimage' in k.lower() for k,_ in c['entries']),
                    'unproved additional effect history parameter or inherited afterimage path')
    require(len(sites)==1 and sites[0][0]['number']==row['number'] and
            (sites[0][1]['file'],sites[0][1]['line'])==(controller['file'],controller['line']),
            'an additional AfterImage, AfterImageTime or other history owner prevents the zero-draw proof')
    return dict(file=controller['file'],line=controller['line'],kind='afterimage-time-one-default-zero-draw',
                reference=REFERENCE,sourceReached=True,scope='ordinary-native-root/complete-single-site-corpus',
                commonHost='fixed-default-reference-no-other-trail-source',customCommonHostVerified=False,
                time=1,timegap=1,framegap=4,length=20,evidenceGrade='native-function-measured-plus-closed-corpus')
