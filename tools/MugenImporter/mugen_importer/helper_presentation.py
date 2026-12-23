"""Bounded Helper presentation proof; neither palette state nor names become combat keys."""
import re

from .source_objects import expect
from .sff import read_sff

ACTION_FIELDS = frozenset(('helpertype','id','stateno','keyctrl','pos','postype','facing',
                           'pausemovetime','supermovetime','name','ownpal'))
NAME_READ = re.compile(r'(?<![\w.])helpername(?![\w.])', re.ASCII | re.IGNORECASE)
PALETTE_READ = re.compile(r"\bhelpervar\s*\(\s*ownpal\s*\)", re.ASCII | re.IGNORECASE)
PALETTE_CONTROLLERS = frozenset(('palfx','allpalfx','remappal','remapsprite','modifyplayer'))


class HelperPresentation:
    def __init__(self, ir, sources):
        self.sources = sources
        self.controllers = tuple(c for state in ir['states'] for c in state['controllers'])
        self._palette_gap = None
        self._palette_checked = False

    def label(self, row, raw):
        match = re.fullmatch(r'"([^"\\\x00-\x1f\x7f]{0,128})"', raw)
        expect(match is not None, row, 'name', 'Helper name must be a bounded literal label')
        read = next((c for c in self.controllers if any(
            key != 'name' and (key == 'helpername' or NAME_READ.search(value))
            for key, value in c['entries'])), None)
        expect(read is None, row, 'name', f"dynamic HelperName observation is not mapped at {read['file']}:{read['line']}" if read else '')
        return match[1]

    def palette(self, row, raw):
        expect(raw in ('0', '1'), row, 'ownpal', 'Helper ownpal requires a literal 0 or 1')
        if not self._palette_checked:
            self._palette_gap = self._static_palette_gap()
            self._palette_checked = True
        expect(self._palette_gap is None, row, 'ownpal', self._palette_gap)
        return 'independent' if raw == '1' else 'shared'

    def independent_root_helper_palette(self,row,raw):
        # A fresh literal ownpal=1 Helper has its own identity color; the
        # bounded root PalFX owner and the body still have to close separately.
        expect(raw=='1',row,'ownpal','root PalFX requires explicit independent Helper color')
        gap=self._static_palette_gap(independent_local_color=True)
        expect(gap is None,row,'ownpal',gap)
        return 'independent'

    def native_opening_explod_palette(self,row,raw):
        """The fixed native commitExplod owns a fresh color effect; only remap is inherited."""
        expect(raw in ('0','1'),row,'ownpal','Opening Explod ownpal requires a literal 0 or 1')
        ignore_local=raw=='1'
        gap=self._static_palette_gap(independent_local_color=ignore_local)
        expect(gap is None,row,'ownpal',gap)
        return sum(c['type']=='palfx' for c in self.controllers) if ignore_local else 0

    def _static_palette_gap(self,*,independent_local_color=False):
        fields = getattr(self.sources, 'external_palette_fields', None)
        if fields is None:
            return 'ownpal requires proven DEF and embedded SFF palette provenance'
        if fields and getattr(self.sources,'act_selection',None) is None:
            return 'ownpal requires external/default palette selection and birth remap proof: ' + ', '.join(fields)
        for c in self.controllers:
            if any(key not in ('name','ownpal') and PALETTE_READ.search(value) for key,value in c['entries']):
                return f"ownpal requires HelperVar(OwnPal) evaluation at {c['file']}:{c['line']}"
            # A local actor PalFX cannot supply this independently born effect's
            # color definition. Its own source controller is still audited by
            # the actual owner/whole-character linker. Global tint, remap and
            # the unproved observations above remain strict.
            if independent_local_color and c['type']=='palfx':continue
            if c['type'] in PALETTE_CONTROLLERS:
                return f"ownpal requires dynamic palette semantics: {c['type']} at {c['file']}:{c['line']}"
        sprite = getattr(self.sources, 'sprite_source', None)
        if not sprite or not sprite[0]:
            return 'ownpal requires a unique DEF sprite file'
        try:
            if not read_sff(sprite[1]):
                return 'ownpal requires a nonempty embedded SFF v1 palette source'
        except ValueError as error:
            return f'ownpal requires verified SFF v1: {error}'
        return None
