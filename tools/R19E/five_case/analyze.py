"""Attribute measured gates and count static dispatch gaps on this pinned corpus."""
import argparse
from collections import Counter, defaultdict
import csv
from pathlib import Path

from replay import replay
from forecast import estimate, shortlist, surface_limits
from prepare import ROOT, save
from mugen_importer.source_ir import _NATIVE_CNS_CONTROLLER_NAMES
from mugen_importer.source_motion import MOTION_KINDS


# Potential branches in the pinned profile functions. Inclusion makes no claim
# about triggers, parameters, context, ordering, reachability or successful lowering.
# combat_profile.py:379-509, action_profile.py:163-170, source_motion.py:180-224.
DISPATCH = {
    'attack': set(MOTION_KINDS) | set("""
        varrangeset varrandom varset varadd explod removeexplod helper statetypeset
        assertspecial targetstate targetbind targetdrop attackdist hitdef playsnd
        changestate movehitreset null""".split()),
    'finite-nonattack': {'ctrlset', 'playsnd', 'changestate', 'null'},
    'loop-motion': set(MOTION_KINDS) | {'helper', 'assertspecial', 'changestate'},
    # Union of v2 neutral and combat branches (source_objects.py:1015-1227,1373-1423).
    # A branch that only raises (e.g. HitOverride) does not count.
    'object': set(MOTION_KINDS) | set("""
        changestate selfstate bindtoroot playsnd explod removeexplod targetdrop hitdef
        helper assertspecial hitby nothitby null turn varrangeset varrandom varset
        varadd parentvarset parentvaradd destroyself lifeset""".split()),
}


def site(row):
    return row['file'], row.get('controllerLine', row['line'])


def direct_gate(gap, incoming):
    """The standard receipt has exactly one state-tagged failure per root."""
    reason = gap['reason']
    field = gap['field']
    if field == 'anim' or reason.startswith('invalid literal for int()'):
        return 'animation'
    if reason.startswith('no literal source command route'):
        return 'indirect-entry' if incoming else 'untraced-entry'
    if field == 'entry' or reason.startswith('unresolved dynamic target'):
        return 'route-condition'
    if reason.startswith('authored object state'):
        return 'creator-cascade'
    if reason.startswith('missing source state'):
        return 'absent-target'
    if reason.startswith('unconsumed expression token'):
        return 'syntax'
    return {'targetBind': 'target', 'targetStateTransfer': 'target', 'capability': 'state-axes',
            'statedef': 'duplicate', 'action-profile': 'animation', 'combat-profile': 'attack-entry'}[field]


def creator_gate(gap):
    if gap['stage'] == 'creator-phase':
        return 'creator-phase'
    if gap['stage'] == 'object-alias':
        return 'creator-id'
    return {'ownpal': 'creator-palette', 'helper': 'creator-fields',
            'controller': 'creator-fields', 'id': 'creator-id'}[gap['field']]


def controllers(label, sites, gaps, roots, objects, capabilities, graph_ids):
    """One count per selected source controller, even when it has many diagnostics."""
    unmatched = {site(g) for g in gaps if g['reason'].startswith('unconverted global controller or dynamic route:')}
    diagnostics = {site(g) for g in gaps}
    counts = defaultdict(Counter)
    outside_states = defaultdict(set)
    outside_graphs = defaultdict(set)
    outside = defaultdict(set)
    for key, (owner, controller) in sites.items():
        kind = controller['type']
        if kind not in _NATIVE_CNS_CONTROLLER_NAMES:
            raise ValueError('unreviewed controller name')
        row = counts[kind]
        row['siteDiagnostic'] += key in diagnostics
        if owner < 0:
            row['negative'] += 1
            row['unconverted'] += key in unmatched
            continue
        role = 'root' if owner in roots else 'object'
        row[role] += 1
        adapter = capabilities[owner] if owner in roots else 'object'
        if adapter is None:
            row['unselected'] += 1
        elif kind not in DISPATCH[adapter]:
            row[role + 'Outside'] += 1
            outside_states[kind, role].add(owner)
            outside[owner].add(kind)
            if owner in objects:
                outside_graphs[kind].add(graph_ids[owner])
    records = [dict(case=label, kind=kind, negative=c['negative'], globalUnconverted=c['unconverted'],
                    root=c['root'], rootNoAdapter=c['unselected'], rootOutside=c['rootOutside'],
                    rootStatesOutside=len(outside_states[kind, 'root']), object=c['object'],
                    objectOutside=c['objectOutside'], objectStatesOutside=len(outside_states[kind, 'object']),
                    graphsOutside=len(outside_graphs[kind]), diagnosticSites=c['siteDiagnostic'])
               for kind, c in sorted(counts.items())]
    if sum(row['globalUnconverted'] for row in records) != len(unmatched):
        raise ValueError('unmatched negative-state source site')
    return records, outside


def gate_sets(report, sites, roots, objects):
    """Index actionable local findings. Do not spread a global veto to every state."""
    incoming = set()
    for owner, ctrl in sites.values():
        if ctrl['type'] in ('changestate', 'selfstate'):
            incoming.update(n for n in ctrl['stateDependencies'] if n != owner)
    primary = {}
    gates = defaultdict(set)
    creators = defaultdict(set)
    groups = Counter()
    for gap in report['gaps']:
        stage = gap.get('stage')
        reason = gap['reason']
        key = site(gap)
        if 'state' in gap:
            n = gap['state']
            if n in primary or n not in roots:
                raise ValueError('unexpected root gate multiplicity')
            tag = direct_gate(gap, n in incoming)
            primary[n] = tag
            if tag != 'creator-cascade':
                gates[n].add(tag)
            detail = tag
            if tag == 'animation':
                if reason.startswith('unproved inherited animation'):
                    detail += '.inherited'
                elif gap['field'] == 'adapter':
                    detail += '.integer-conversion'
                elif gap['field'] == 'action-profile':
                    detail += '.duration'
                else:
                    detail += '.missing-or-duplicate'
            elif tag == 'target':
                detail += '.bind' if gap['field'] == 'targetBind' else '.transfer'
            elif tag == 'route-condition':
                if reason.startswith('entry needs runtime route evaluation'):
                    detail += '.runtime'
                elif gap['field'] == 'dependency':
                    detail += '.dynamic'
                else:
                    detail += '.posture-or-command'
            groups['root.' + detail] += 1
        elif stage in ('creator-identity', 'creator-phase', 'object-alias'):
            tag = creator_gate(gap)
            creators[key].add(tag)
            groups[tag] += 1
        elif stage == 'object-body':
            gates[gap['objectState']].add('object-body')
            groups[stage] += 1
        elif stage == 'root-route':
            tag = 'root-slot' if reason.startswith('unresolved or not interval-proved root slot') else 'route-condition'
            for target in sites[key][1]['stateDependencies']:
                if target in roots:
                    gates[target].add(tag)
            groups['route.' + tag] += 1
        elif stage:
            groups[stage] += 1
        elif gap['field'] == 'condition':
            owner = sites[key][0]
            if owner >= 0:
                gates[owner].add('syntax')
            groups['condition'] += 1
        elif gap['field'] == 'global':
            groups['unconverted-global' if reason.startswith('unconverted global') else 'preemption'] += 1
        elif gap['field'] == 'entry':
            if reason.startswith('entry route references'):
                target, = sites[key][1]['stateDependencies']
                groups['route-to-object' if target in objects else 'absent-route-target'] += 1
            else:
                groups['competition'] += 1
        else:
            groups[gap['field']] += 1
    if primary.keys() != roots or sum(groups.values()) != len(report['gaps']):
        raise ValueError('unreconciled diagnostic partition')
    for key, tags in creators.items():
        owner, ctrl = sites[key]
        target, = ctrl['stateDependencies']
        if ctrl['type'] != 'helper' or target not in objects:
            raise ValueError('creator attribution lost its literal object')
        gates[target].update(tags)
    for gap in report['gaps']:
        if 'state' in gap and primary[gap['state']] == 'creator-cascade':
            tags = creators[site(gap)]
            if len(tags) != 1:
                raise ValueError('creator cascade needs a unique source diagnosis')
            gates[gap['state']].update(tags)
    return primary, gates, groups, creators


def combine(tags):
    return '|'.join(sorted(tags))


def graph_gates(label, ir, report, gates, creators, outside):
    data = report['objectComponents']
    rows = []
    headers = {s['number']: dict(s['entries']) for s in ir['states']}
    for index, graph in enumerate(data['components'], 1):
        members = set(graph['states'])
        missed = {site(graph['creators'][i]['site']) for i in graph['unloweredCreationSites']}
        if missed - creators.keys():
            raise ValueError('unexplained creation failure')
        for n in graph['missingActions']:
            gates[n].add('animation')
        unresolved = set(graph['incompleteSpriteReferences'])
        for n in members:
            action = headers[n].get('anim', '')
            if action.isascii() and action.isdecimal() and int(action) in unresolved:
                gates[n].add('sprite-index')
        for item in graph['motionGaps']:
            gates[item['state']].add('object-motion')
        resolutions = Counter(frame['resolution'] for action in unresolved
                              for frame in data['animations'][str(action)]['frames'])
        issues = sum(data['animations'][str(a)]['spriteSourceIssue'] is not None for a in unresolved)
        tags = set().union(*(gates[n] for n in members))
        upstream = set()
        for owner in graph['blockedCreatorOwners']:
            if owner < 0:
                upstream.add('negative-owner')
            else:
                upstream.update(gates[owner])
        rows.append(dict(case=label, graph=index, states=len(members),
                         local=len(members.intersection(report['phaseCoverage']['locallyGenerated']['object'])),
                         incompletePrograms=len(graph['incompletePrograms']), creators=len(graph['creators']),
                         unlowered=len(missed), blockedOwners=len(graph['blockedCreatorOwners']),
                         missingActions=len(graph['missingActions']), incompleteSpriteActions=len(unresolved),
                         indexErrors=issues, missingFrames=resolutions['missing'], ambiguousFrames=resolutions['ambiguous'],
                         direct=combine(tags), viaOwnerOnly=combine(upstream - tags),
                         outsideKinds=combine(set().union(*(outside[n] for n in members)))))
    return rows


def priority(label, primary, gates, graphs, roots, objects, outside):
    # One-hop only. An owner gate and its own failed Helper site can point
    # at the same graph. Count it once, and keep creator fan-out explicit.
    observed = {n: tags for n, tags in gates.items() if tags}
    direct = [set(filter(None, row['direct'].split('|'))) for row in graphs]
    inherited = [set(filter(None, row['viaOwnerOnly'].split('|'))) for row in graphs]
    graph_tags = [a | b for a, b in zip(direct, inherited)]
    all_tags = set().union(*observed.values(), *graph_tags)
    rows = []
    for tag in sorted(all_tags):
        affected = {n for n in observed if tag in observed[n]}
        first = {n for n, value in primary.items() if value == tag}
        cascades = {n for n in affected if primary.get(n) == 'creator-cascade' and tag.startswith('creator-')}
        owner_graphs = sum(tag in other for other in inherited)
        body_graphs = sum(tag in own for own in direct)
        single = {n for n in affected if observed[n] == {tag}}
        rows.append(dict(case=label, gate=tag, rootFirst=len(first), rootCascade=len(cascades),
                         rootAdditional=len((affected & roots) - first - cascades),
                         objectDirect=len(affected & objects), stateReach=len(affected),
                         singleState=len(single), singleWithDispatchGap=sum(bool(outside[n]) for n in single),
                         graphDirect=body_graphs, graphViaOwnerOnly=owner_graphs,
                         graphReach=owner_graphs + body_graphs,
                         singleGraph=sum(tags == {tag} for tags in graph_tags)))
    return rows


def explain(label, ir, facts, report, tables):
    phases = report['phaseCoverage']
    roots = set(phases['parsed']['root'])
    objects = set(phases['parsed']['object'])
    graphs = report['objectComponents']['components']
    graph_ids = {n: i for i, graph in enumerate(graphs, 1) for n in graph['states']}
    capabilities = {row['state']: row['capability'] for row in report['states']}
    sites = {site(c): (s['number'], c) for s in ir['states'] for c in s['controllers']}
    if (roots & objects or roots | objects != set(report['coverage']['parsedAllSourceStates'])
            or len(roots | objects) != facts['uniqueNonnegative'] or objects != graph_ids.keys()
            or sum(len(g['states']) for g in graphs) != len(objects)
            or len(sites) != sum(len(s['controllers']) for s in ir['states'])):
        raise ValueError('role, graph or controller inventory mismatch')
    kinds, outside = controllers(label, sites, report['gaps'], roots, objects, capabilities, graph_ids)
    primary, gates, groups, creators = gate_sets(report, sites, roots, objects)
    graph_rows = graph_gates(label, ir, report, gates, creators, outside)
    ranks = priority(label, primary, gates, graph_rows, roots, objects, outside)
    tables['controllers'].extend(kinds)
    tables['graphs'].extend(graph_rows)
    tables['priority'].extend(ranks)
    for reason, count in sorted(groups.items()):
        tables['diagnostics'].append(dict(case=label, reason=reason, count=count))
    limits, fields = surface_limits(ir, capabilities)
    for key, count in sorted(fields.items()):
        tables['hit-fields'].append(dict(case=label, field=key, attackStates=count))
    local_paths = []
    for role, numbers in [('root', roots), ('object', objects)]:
        paths = Counter((primary.get(n, ''), combine(gates[n]), capabilities.get(n) or '',
                         bool(outside[n]), n in phases['locallyGenerated'][role], limits.get(n, '')) for n in numbers)
        for (first, causes, adapter, extra, local, review), count in sorted(paths.items()):
            local_paths.append(dict(case=label, role=role, first=first, causes=causes, adapter=adapter,
                                    dispatchGap=extra, locallyGenerated=local, review=review, states=count))
    tables['paths'].extend(local_paths)
    scenarios = list(estimate(local_paths, graph_rows))
    tables['estimates'].extend(dict(case=label, **row) for row in scenarios)
    summary, local_ids = shortlist(label, ir, gates, capabilities, outside, limits, graph_rows)
    by_name = {row['scenario']: row for row in scenarios}
    if (summary['roots'] != by_name['routing-and-successors']['rootAfterReview']
            or summary['graphs'] != by_name['creators-and-sprites']['graphByKind']):
        raise ValueError('per-state and aggregate estimates disagree')
    tables['shortlist'].append(summary)
    totals = {key: sum(row[key] for row in kinds) for key in (
        'negative', 'globalUnconverted', 'rootNoAdapter', 'rootOutside', 'objectOutside', 'diagnosticSites')}
    counts = {p + r.title(): len(phases[p][r]) for p in (
        'parsed', 'locallyGenerated', 'dependencyClosed', 'finalLinked', 'blockedUpstream')
              for r in ('root', 'object')}
    facts['missingFields'] = combine(facts['missingFields'])
    tables['matrix'].append(dict(
        case=label, **facts, selectedControllers=len(sites), **counts, **totals,
        unconvertedKinds=sum(row['globalUnconverted'] > 0 for row in kinds),
        rootStatesOutside=sum(bool(outside[n]) for n in roots),
        objectStatesOutside=sum(bool(outside[n]) for n in objects),
        graphs=len(graphs), closedGraphs=sum(g['dependencyClosed'] for g in graphs),
        linkedGraphs=sum(g['finalLinked'] for g in graphs), gaps=len(report['gaps'])))
    return local_ids


def aggregate(rows, column, by):
    grouped = defaultdict(Counter)
    for row in rows:
        counts = grouped[row[column]]
        counts['cases'] += 1
        for key, value in row.items():
            if key not in ('case', column):
                counts[key] += value
        if column == 'kind':
            counts['negativeRejectedCases'] += row['globalUnconverted'] > 0
            counts['outsideCases'] += row['rootOutside'] + row['objectOutside'] > 0
    return [{column: name, **counts} for name, counts in sorted(
        grouped.items(), key=lambda item: (*(-item[1][field] for field in by), item[0]))]


def analyze(work, destination):
    if not destination.resolve().is_relative_to((ROOT / 'build').resolve()) or destination.exists():
        raise ValueError('choose an unused output directory under build/')
    tables = defaultdict(list)
    candidates = []
    for label, ir, facts, report in replay(work, 'standard'):
        candidates.extend(explain(label, ir, facts, report, tables))
    tables['priority-all'] = aggregate(tables['priority'], 'gate', ['stateReach', 'graphReach'])
    tables['controllers-all'] = aggregate(tables['controllers'], 'kind', ['globalUnconverted', 'rootOutside'])
    tables['estimates-all'] = aggregate(tables['estimates'], 'scenario', ['rootAfterReview', 'graphByKind', 'stateReach'])
    for label, _, _, report in replay(work, 'ordered'):
        gaps = report['gaps']
        echoes = {g['state'] for g in gaps if g['reason'].startswith('global behavior unresolved at ')}
        tables['ordered'].append(dict(
            case=label, gaps=len(gaps), routes=len(report['routes']),
            orderedRouteErrors=sum(g['field'] == 'ordered-route' for g in gaps),
            globalEchoRoots=len(echoes), echoedWithoutProduct=len(echoes - set(report['coverage']['generated']))))
    for label, ir, _, report in replay(work, 'neutral'):
        proof = report['rootNeutralCoverage']
        if not proof['parsed'] or not any(s['number'] == 0 for s in ir['states']):
            raise ValueError('missing authored neutral')
        fields = {g['field'] for g in report['gaps'] if g.get('state') == 0}
        if fields - {'localcoord', 'statedef', 'entry', 'anim', 'trigger', 'stand.friction', 'changeanim',
                     'type', 'controller', 'variable', 'dependency'}:
            raise ValueError('unreviewed neutral field')
        tables['neutral'].append(dict(case=label, diagnosedFields=combine(fields),
                                      generated=len(proof['locallyGenerated']), linked=len(proof['finalLinked']),
                                      shadowGaps=sum(g['reason'].startswith('native adapter would shadow')
                                                     for g in report['gaps'])))
    destination.mkdir(parents=True, exist_ok=False)
    save(destination / 'local-candidates.json', candidates)
    for name, rows in tables.items():
        with (destination / f'{name}.csv').open('x', encoding='ascii', newline='') as stream:
            writer = csv.DictWriter(stream, fieldnames=list(rows[0]), lineterminator='\n')
            writer.writeheader()
            writer.writerows(rows)
        print(f'{name}: {len(rows)} rows')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--work', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    analyze(args.work, args.output)
