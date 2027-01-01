"""Read AIR actions in source order, preserving collision declarations as reference."""
import re
from .source_text import source_lines

_ACTION = re.compile(r'^\[\s*begin\s+action\s+(-?\d+)\s*\]$', re.I)
_CLSN = re.compile(r'^clsn[12](?:default)?(?:\s*\[\s*\d+\s*\])?\s*[:=]', re.I)


def parse_air(text):
    actions, diagnostics, seen = [], [], set()
    current = None
    for line_no, raw in enumerate(source_lines(text), 1):
        line = raw.split(';', 1)[0].strip()
        if not line:
            continue
        match = _ACTION.match(line)
        if match:
            number = int(match.group(1))
            if number in seen:
                diagnostics.append(f'line {line_no}: duplicate action {number}')
            seen.add(number)
            current = {'action': number, 'frames': [], 'loop_start': None, 'collisions': []}
            actions.append(current)
        elif line.startswith('['):
            current = None
        elif current is None:
            continue
        elif line.lower() == 'loopstart':
            current['loop_start'] = len(current['frames'])
        elif _CLSN.match(line):
            current['collisions'].append({'before_frame': len(current['frames']), 'source': line})
        elif ',' in line:
            parts = [p.strip() for p in line.split(',')]
            try:
                group, image, x, y, time = map(int, parts[:5])
                if time < -1:
                    raise ValueError('time below -1')
                flip = parts[5].upper() if len(parts) > 5 and parts[5].upper() in ('H', 'V', 'HV', 'VH') else ''
                current['frames'].append({'group': group, 'image': image, 'x': x, 'y': y,
                                          'time': time, 'flip': flip})
            except (ValueError, IndexError) as ex:
                diagnostics.append(f'line {line_no}: invalid frame: {ex}: {line}')
    return actions, diagnostics


def select_equivalent_air_blocks(text):
    """Admit complete, independently parsed first definitions and duplicates.

    The pinned native AnimCompiler.compileAction keeps the first stored action
    even when a later action has different geometry. Empty, malformed or
    unimplemented bodies remain outside this proof because native recursion or
    absent compilation could change the winner. Compare full authored rows.
    Blank suppressed physical rows so every retained source line stays put.
    """
    lines=source_lines(text,keepends=True)
    blocks={}
    current=None
    def close(end):
        if current is not None:
            number,start=current
            blocks.setdefault(number,[]).append((start,end))
    for i,raw in enumerate(lines):
        line=raw.partition(';')[0].strip()
        if not line.startswith('['):continue
        close(i);current=None
        header=_ACTION.fullmatch(line)
        if header and header[1].isascii():current=(int(header[1]),i)
    close(len(lines))

    def signature(span, *, suppressed=False):
        start,end=span
        rows=[];loops=0
        for raw in lines[start+1:end]:
            row=raw.partition(';')[0].strip()
            if not row:continue
            if row.lower()=='loopstart':
                loops+=1
            elif re.fullmatch(r'clsn[12](?:default)?\s*:\s*[0-9]+',row,re.I):
                pass
            elif re.fullmatch(r'clsn[12]\[\s*[0-9]+\s*\]\s*=\s*-?[0-9]+\s*,\s*-?[0-9]+\s*,\s*-?[0-9]+\s*,\s*-?[0-9]+',row,re.I):
                pass
            else:
                parts=[part.strip() for part in row.split(',')]
                while parts and not parts[-1]:parts.pop()
                if (len(parts) not in (5,6) or any(not re.fullmatch(r'-?[0-9]+',v) for v in parts[:5]) or
                    (len(parts)==6 and parts[5].upper() not in ('H','V','HV','VH'))):
                    return None
            rows.append(re.sub(r'\s+','',row).lower())
        actions,diag=parse_air(''.join(lines[start:end]))
        if diag or len(actions)!=1 or not actions[0]['frames'] or loops>1:return None
        action=actions[0];frames=action['frames'];loop=action['loop_start']
        if loop is not None and not 0<=loop<len(frames):return None
        if any(frame['time']<=0 and not (i==len(frames)-1 and frame['time']==-1)
               for i,frame in enumerate(frames)):return None
        from .state200 import collision_boxes
        try:
            collision_boxes(action,1,normalize_edges=True,allow_degenerate=suppressed)
            collision_boxes(action,2,normalize_edges=True,allow_degenerate=suppressed)
        except ValueError:
            return None
        return tuple(rows)

    suppressed=[];receipt=[];visual_first=False;collision_first=False
    for number,spans in sorted(blocks.items()):
        if number<0 or number>2147483647 or len(spans)<2:continue
        first,*later=spans
        proofs=[signature(first),*(signature(span,suppressed=True) for span in later)]
        if any(proof is None for proof in proofs):continue
        equivalent=all(proof==proofs[0] for proof in proofs[1:])
        visual_only=not equivalent and all(not row.startswith('clsn') for proof in proofs for row in proof)
        row={'action':number,'selectedLine':first[0]+1,'suppressedLines':[s+1 for s,_ in later]}
        if visual_only:row['visualOnly']=True;visual_first=True
        elif not equivalent:row['collisionFirst']=True;collision_first=True
        receipt.append(row)
        suppressed.extend(later)
    if not receipt:return text,None
    for start,end in suppressed:
        for i in range(start,end):lines[i]='\n' if lines[i].endswith('\n') else ''
    return ''.join(lines),{'rule':'valid-collision-first-air-definition' if collision_first else 'valid-visual-first-air-definition' if visual_first else 'equivalent-first-air-definition','actions':receipt}
