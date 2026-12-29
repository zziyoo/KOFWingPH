"""An authored finite phase budget, separate from source state Time and each animation cycle."""
from .source_objects import expect,literal

def declaration(link):
    rows=[s for s in link.original['otherSections'] if s['title'].startswith('newkof.roundexit')]
    if not rows:return None
    row=rows[0];pairs=row['entries'];values=dict(pairs)
    expect(len(rows)==1 and row['title']=='newkof.roundexit.v1' and len(values)==len(pairs) and
           set(values)=={'nominalticks','maximumticks','fadeticks','skipafterticks'},row,'roundExit','one exact round exit policy is required')
    wire={key:literal(values[key.lower()],row,key) for key in ('nominalTicks','maximumTicks','fadeTicks','skipAfterTicks')}
    expect(wire['nominalTicks']>=0 and 1<=wire['fadeTicks']<=120 and
           wire['nominalTicks']+wire['fadeTicks']<wire['maximumTicks']<=3600 and
           -1<=wire['skipAfterTicks']<wire['maximumTicks'],row,'roundExit','round exit must have a finite valid content, fade and skip budget')
    return wire
