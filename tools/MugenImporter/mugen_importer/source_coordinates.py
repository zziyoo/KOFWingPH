"""Strict coordinate evidence for admitted character combat adapters.

Pinned Ikemen Char.load resets [320,240] before reading [Info]. Its ReadI32
only assigns supplied nonempty tokens. This is a bounded proof, not an attempt
to recreate the original engine's permissive numeric parser or locale logic.
"""
from dataclasses import dataclass
import re


@dataclass(frozen=True)
class SourceCoordinates:
    width: int
    height: int
    height_origin: str

    @property
    def dimensions(self):
        return (self.width, self.height)


def coordinate_proof(info):
    error = info.get('coordinateScopeError')
    if error:
        raise ValueError(error)
    raw = info.get('localcoord')
    match = re.fullmatch(r'[ \t]*([0-9]{1,4})(?:[ \t]*,[ \t]*([0-9]{1,4}))?[ \t]*', raw) if isinstance(raw,str) else None
    if not match:
        raise ValueError('requires an explicit positive source localcoord width or width,height')
    x, y = match.groups()
    width, height = int(x), 240 if y is None else int(y)
    if min(width,height)<1:
        raise ValueError('source localcoord components must be positive (no clamp)')
    return SourceCoordinates(width,height,'source-default' if y is None else 'authored')


def require_mugen1_dialect(info):
    if info.get('mugenversion')!='1.0' or 'ikemenversion' in info:
        raise ValueError('requires explicit MUGEN 1.0 without an unproved IkemenVersion override')


def base_mugen1(info):
    require_mugen1_dialect(info)
    proof=coordinate_proof(info)
    if proof.dimensions!=(320,240):
        raise ValueError('requires base source coordinate dimensions 320,240')
    return proof


def coordinate_receipt(info):
    result=dict(file=info.get('definitionMember','DEF'),line=info.get('definitionInfoLine'),
                raw=info.get('localcoord'),mugenVersion=info.get('mugenversion'))
    if 'ikemenversion' in info:result['ikemenVersion']=info['ikemenversion']
    try:proof=coordinate_proof(info)
    except ValueError as error:return {**result,'status':'unproved','reason':str(error)}
    return {**result,'status':'parsed','dimensions':list(proof.dimensions),'heightOrigin':proof.height_origin}
