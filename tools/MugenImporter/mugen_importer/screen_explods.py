"""Narrow legacy left-screen top pass. Numeric scale is represented exactly in 1/1024 source units."""
import hashlib,re,struct
from fractions import Fraction
from .combat_profile import split_values
from .source_text import source_lines

def sprite_axes(link):
    from .sff import read_sff
    if getattr(link,'_screen_axes',None) is not None:return link._screen_axes
    src=getattr(link.sources,'sprite_source',None)
    if not src or not src[0]:raise ValueError('unproved source SFF for screen projection')
    from .atlas import Shelf,DEFAULT_ATLAS_SIZE
    shelf=Shelf(DEFAULT_ATLAS_SIZE);by_key={};rects=[]
    selected=getattr(link.sources,'act_selection',None)
    link._screen_asset_identity=hashlib.sha256(src[1]).digest()+(hashlib.sha256(selected.contents).digest() if selected is not None else bytes(32))
    for sprite in read_sff(src[1]):
        if sprite.linked_to is not None:r=rects[sprite.linked_to]
        else:
            if sprite.pcx is None or len(sprite.pcx)<128:raise ValueError('invalid SFF PCX header')
            x0,y0,x1,y1=struct.unpack_from('<4H',sprite.pcx,4);w=x1-x0+1;h=y1-y0+1
            if min(w,h)<=0:raise ValueError('invalid SFF PCX dimensions')
            r=shelf.place(w,h)
        rects.append(r);key=(sprite.group,sprite.image)
        by_key[key]=None if key in by_key else (sprite.x,sprite.y,r["w"],r["h"],r["page"],r["x"],r["y"])
    link._screen_axes=by_key
    return by_key

def lower(row,fields,action,link):
    from .source_objects import expect
    def require(ok,field,reason):expect(ok,row,field,reason)
    require(fields.get('ontop','0')=='1' and fields.get('bindtime','1')=='-1' and
            fields.get('ownpal','0')=='1' and fields.get('facing','1')=='1' and
            'pos' not in fields,'postype','Left-screen needs legacy top pass, static screen binding, default facing/position and independent palette')
    raws=split_values(fields.get('scale','1,1'));require(len(raws)==2,'scale','Left-screen needs two literal positive scale axes')
    scaled=[]
    for raw in raws:
        require(isinstance(raw,str) and len(raw)<=24 and re.fullmatch(r'[+]?[0-9]+(?:\.[0-9]+)?',raw),'scale','Non-literal or negative source scale')
        q=Fraction(raw)*1024
        require(q.denominator==1 and 0<q<=2048*1024,'scale','Scale is outside the exactly representable projection domain')
        scaled.append(int(q))
    # General AIR importer intentionally omits blend/interpolation detail. For this projection inspect the actual
    # whole action block, not just a lossy parsed frame. Trailing empty comma fields do not declare behavior.
    headers=re.compile(r'^\[\s*begin\s+action\s+(-?\d+)\s*\]$',re.I)
    selected=False;headers_seen=0;seen=0;layout=bytearray()
    try:axes=sprite_axes(link)
    except ValueError as error:require(False,'anim',str(error))
    layout.extend(link._screen_asset_identity)
    for raw in source_lines(link.air):
        line=raw.partition(';')[0].strip()
        if not line:continue
        if line.startswith('['):
            h=headers.fullmatch(line);selected=bool(h and int(h[1])==action['action']);headers_seen+=int(selected);continue
        if selected:
            parts=[s.strip() for s in line.split(',')]
            require(len(parts)>=5 and all(re.fullmatch(r'[-+]?\d+',s) for s in parts[:5]) and
                    all(not s for s in parts[5:]) and all(int(v)>=0 for v in parts[:2]),'anim',
                    'Left-screen AIR needs actual five-field, nonblank, unflipped, uninterpolated source elements')
            coords=[int(v) for v in parts[:5]]
            require(all(-(2**31)<=v<2**31 for v in coords),'anim','Screen AIR operands exceed signed 32-bit source range')
            axis=axes.get(tuple(coords[:2]));require(axis is not None,'anim','Missing or ambiguous source SFF axis for screen AIR')
            layout.extend(struct.pack('<12i',*coords,*axis));seen+=1
    require(headers_seen==1 and seen==len(action['frames']) and seen>0,'anim','Stale or ambiguous left-screen AIR projection')
    from .source_coordinates import base_mugen1
    try:coord=base_mugen1(link.original.get("sourceInfo",{})).width
    except ValueError as error:require(False,'localcoord',str(error))
    # A compact literal witness for detecting accidentally crossed generated files, not a source signature.
    words=struct.unpack('>8i',hashlib.sha256(layout).digest())
    return dict(screenscalex=scaled[0],screenscaley=scaled[1],screenlocalcoord=coord,
                **{f'screenair{i}':v for i,v in enumerate(words)})
