"""Inventory is not proof of conversion. Presentation gaps stay blocking until rendered."""
from collections import Counter
import re


def inventory(states, objects, site):
    """Classify *all* body instructions independently of isolated compiler errors."""
    out={}
    for row in states:
        if row['number'] not in objects:continue
        key=str(row['number'])
        for c in row['controllers']:
            entries=dict(c['entries']);kind=c['type']; category='behavior'
            if kind in ('playsnd','stopsnd','sndpan','envcolor','palfx','afterimage','afterimagetime',
                        'modifyexplod','explod','removeexplod','sprpriority'):
                category='presentation'
            if kind=='assertspecial':
                flags={v.lower() for k,v in c['entries'] if re.fullmatch(r'flag[23]?',k)}
                if flags and flags<={'invisible','noshadow','nobardisplay','nofg','nobg','globalnoshadow'}:
                    category='presentation'
            # Explod counts/times can govern real state and lifetime transitions.
            if any(re.search(r'\b(numexplod|explodvar)\b',v,re.I) for k,v in c['entries'] if k.startswith('trigger')):
                category='behavior-depends-on-presentation'
            record={'kind':kind,'role':category,'site':site(c,'type')}
            out.setdefault(key,[]).append(record)
    return out
