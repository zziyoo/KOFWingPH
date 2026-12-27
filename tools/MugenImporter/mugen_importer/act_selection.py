"""Select one proven DEF-relative ACT slot; never invent a runtime remap."""
from dataclasses import dataclass
from hashlib import sha256
from pathlib import PurePosixPath
import re


@dataclass(frozen=True)
class ActSelection:
    selection:str
    slot:int
    member:str
    contents:bytes
    occupied:tuple[int,...]

    def receipt(self):
        return dict(selection=self.selection,slot=self.slot,actMember=self.member,
                    actSha256=sha256(self.contents).hexdigest(),occupiedDefaultSlots=list(self.occupied),
                    palettePolicy='sff-v1-base-remap',runtimeRemap=False)


def select_act(archive, members, definition, sections, request, occupied):
    """Caller input is a resolved palette number, not a button/keymap request."""
    if type(request) is not str:
        raise ValueError('ACT selection must be a canonical slot string or def-default')
    if (type(occupied) not in (tuple, list) or len(occupied) > 12 or
            any(type(v) is not int or not 1 <= v <= 12 for v in occupied) or
            len(set(occupied)) != len(occupied)):
        raise ValueError('occupied ACT slots must be distinct integers in 1..12')
    slots={}
    defaults=[]
    for section in sections:
        if section.title.endswith(('.files','.info')) and any(k.startswith('pal') for k,_ in section.entries):
            raise ValueError('localized DEF palette tables are outside this selection contract')
        if section.title=='info':
            defaults.extend(v for k,v in section.entries if k=='pal.defaults')
        if section.title!='files':
            continue
        for key,src in section.entries:
            if not key.startswith('pal'):
                continue
            m=re.fullmatch(r'pal([1-9]|1[0-2])',key)
            if not m or int(m[1]) in slots:
                raise ValueError('duplicate or unproved external DEF palette slot')
            slots[int(m[1])]=src
    if len(defaults) > 1:
        raise ValueError('ambiguous authored Pal.Defaults declaration')
    if request=='def-default':
        if len(defaults)!=1:
            raise ValueError('default ACT selection requires one authored Pal.Defaults list')
        numbers=[x.strip() for x in defaults[0].split(',')]
        if len(set(numbers)) != len(numbers) or not numbers or any(not re.fullmatch(r'[1-9]|1[0-2]',n) for n in numbers):
            raise ValueError('invalid authored Pal.Defaults slot list')
        slot=next((int(n) for n in numbers if int(n) not in occupied),None)
        if slot is None:
            raise ValueError('no unoccupied authored default ACT slot; no random fallback')
        selection='def-default'
    else:
        if not re.fullmatch(r'[1-9]|1[0-2]',request) or occupied:
            raise ValueError('explicit ACT selection needs a resolved slot 1..12 without default-occupation arguments')
        slot=int(request)
        selection='caller'
    raw=slots.get(slot)
    if not raw:
        raise ValueError('selected slot has no DEF-relative ACT declaration')
    ref=PurePosixPath(raw.strip('"').replace('\\','/'))
    local=PurePosixPath(definition.filename.replace('\\','/')).parent/ref
    if ref.is_absolute() or '..' in ref.parts or ':' in str(ref):
        raise ValueError('unsafe DEF-relative ACT reference')
    item=members.get(str(local).lower())
    if item is None:
        raise ValueError('selected DEF-relative ACT member is missing')
    if item.file_size not in (768,772):
        raise ValueError('selected ACT member is not a 256-color table')
    return ActSelection(selection,slot,item.filename,archive.read(item),tuple(sorted(occupied)))


def sff_v1_base_slots(sprites):
    """Bank IDs depend on authored storage and links, not palette RGB equality."""
    banks=[]
    previous=None
    for i,sprite in enumerate(sprites):
        if sprite.linked_to is not None:
            banks.append(banks[sprite.linked_to])
        elif sprite.same_palette:
            if previous is None:
                raise ValueError('selected ACT requires proved initial embedded palette bank')
            banks.append(previous)
        else:
            previous=i
            banks.append(i)
    if not banks or not any((s.group,s.image)==(0,0) for s in sprites):
        raise ValueError('selected ACT requires an authored 0,0 reference bank')
    # SFF v1 RemapPal 1,1 additionally targets the source body/portrait key banks.
    # Shared descendants and linked records keep the bank of their actual source.
    remapped={banks[0]}
    remapped.update(bank for bank,sprite in zip(banks,sprites)
                    if (sprite.group,sprite.image) in ((0,0),(9000,0)))
    return banks,remapped
