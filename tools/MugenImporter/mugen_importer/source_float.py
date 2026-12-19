"""Pinned source float64 literal -> finite binary32 motion boundary."""
import math
import re
import struct
from .source_objects import expect


def bits(raw, row, field):
    expect(isinstance(raw,str) and len(raw)<=128 and re.fullmatch(r'[+-]?(?:\d+(?:\.\d*)?|\.\d+)',raw),
           row,field,'source motion requires a bounded literal component')
    value=float(raw)
    expect(math.isfinite(value) and abs(value)<=256,row,field,'source motion exceeds its finite domain')
    return struct.unpack('<I',struct.pack('<f',value))[0]


def needs_float(rows):
    from fractions import Fraction
    for row in rows:
        values=dict(row['entries'])
        components=values.get('velset','').split(',') if 'velset' in values else []
        for c in row['controllers']:
            if c['type']=='velmul':return True
            if c['type'] in ('velset','veladd'):
                components.extend(v for k,v in c['entries'] if k in ('x','y'))
        for raw in components:
            try:
                if (Fraction(raw)*65536).denominator!=1:return True
            except ValueError:continue  # The actual parser reports the source location.
    return False
