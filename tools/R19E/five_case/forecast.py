"""Conditional next-stage estimates from measured failures and static exclusions."""
import ast
from collections import Counter
from inspect import getsource

from mugen_importer.combat_profile import compile_battle_profile


def hit_fields():
    # Read the literal allow-list from the pinned attack adapter. Do not infer
    # support from all native controller names or from older object inventories.
    tree = ast.parse(getsource(compile_battle_profile))
    fields, = [ast.literal_eval(node.value) for node in ast.walk(tree)
               if isinstance(node, ast.Assign) and isinstance(node.value, ast.Set)
               and any(getattr(key, 'value', None) == 'guardflag' for key in node.value.elts)]
    return fields | {'type', 'persistent', 'ignorehitpause'}


def surface_limits(ir, capabilities):
    """Narrow risk screen, NOT a second compiler or a declaration of incompatibility."""
    allowed = hit_fields()
    results = {}
    counts = Counter()
    tracked = {'fall', 'fall.recover', 'fall.recovertime', 'air.fall', 'guard.ctrltime',
               'guard.slidetime', 'guard.cornerpush.veloff', 'p1stateno', 'p2stateno', 'p2facing'}
    for state in ir['states']:
        n = state['number']
        adapter = capabilities.get(n)
        if not adapter:
            continue
        header = dict(state['entries'])
        flags = set()
        pose = header.get('type')
        physics = header.get('physics', 'N')
        if adapter == 'attack':
            if (pose, physics) not in {('A', 'A'), ('S', 'N'), ('C', 'N')}:
                flags.add('pose')
            extras = {key for c in state['controllers'] if c['type'] == 'hitdef'
                      for key, _ in c['entries'] if not key.startswith('trigger') and key not in allowed}
            if extras:
                flags.add('payload')
                counts.update(extras & tracked)
                if extras - tracked:
                    counts['other'] += 1
        elif pose not in ('S', 'C') or physics not in ('N', 'S', 'C'):
            flags.add('pose')
        # Include expressions other than the literal default as review points.
        # There is no assumption that the expression evaluates to a nonzero value.
        for field in ('ctrl', 'juggle', 'poweradd'):
            if header.get(field, '0') != '0':
                flags.add(field)
        results[n] = '|'.join(sorted(flags))
    return results, counts


CREATORS = {'creator-palette', 'creator-fields', 'creator-id', 'creator-phase'}
ROUTES = {'root-slot', 'route-condition'}
SCENARIOS = {
    'routing': ROUTES,
    'routing-and-successors': ROUTES | {'indirect-entry'},
    'creators': CREATORS,
    'creators-and-sprites': CREATORS | {'sprite-index'},
}


def shortlist(label, ir, gates, capabilities, outside, limits, graphs):
    """Identify the type of work in each shortlist without granting any terminal."""
    candidates = []
    for state in ir['states']:
        n = state['number']
        if not capabilities.get(n) or not gates[n] or not gates[n] <= SCENARIOS['routing-and-successors']:
            continue
        if outside[n] or limits[n]:
            continue
        body = state['controllers']
        last = body[-1] if body else None
        return_shape = bool(last and last['type'] == 'changestate' and last['stateDependencies'] == [0]
                            and dict(last['entries']).get('ctrl') == '1')
        candidates.append(dict(case=label, state=n, adapter=capabilities[n], returnShape=return_shape))
    targets = []
    for graph in graphs:
        tags = set((graph['direct'] + '|' + graph['viaOwnerOnly']).split('|')) - {''}
        if tags and tags <= SCENARIOS['creators-and-sprites'] and not graph['outsideKinds']:
            targets.append(graph)
    summary = dict(case=label, roots=len(candidates),
                   attacks=sum(r['adapter'] == 'attack' for r in candidates),
                   finite=sum(r['adapter'] == 'finite-nonattack' for r in candidates),
                   lastControlledZero=sum(r['returnShape'] for r in candidates),
                   graphs=len(targets), graphsWithBlockedOwner=sum(bool(g['blockedOwners']) for g in targets))
    return summary, candidates


def estimate(paths, graphs):
    scenarios = {tag: {tag} for path in paths for tag in path['causes'].split('|') if tag}
    scenarios.update(SCENARIOS)
    for name, changes in sorted(scenarios.items()):
        touched = [p for p in paths if set(p['causes'].split('|')) & changes]
        sole = [p for p in touched if set(p['causes'].split('|')) <= changes]
        screened = [p for p in sole if not p['dispatchGap'] and not p['locallyGenerated']
                    and (p['adapter'] or p['role'] == 'object') and p['first'] != 'untraced-entry']
        graph_reach = 0
        graph_sole = 0
        graph_screened = 0
        for row in graphs:
            causes = set((row['direct'] + '|' + row['viaOwnerOnly']).split('|')) - {''}
            if causes & changes:
                graph_reach += 1
                if causes <= changes:
                    graph_sole += 1
                    if not row['outsideKinds']:
                        graph_screened += 1
        yield dict(scenario=name, stateReach=sum(p['states'] for p in touched),
                   observedOnly=sum(p['states'] for p in sole),
                   rootByKind=sum(p['states'] for p in screened if p['role'] == 'root'),
                   rootHeaderRisk=sum(p['states'] for p in screened if set(p['review'].split('|')) - {'', 'payload'}),
                   rootPayloadRisk=sum(p['states'] for p in screened if 'payload' in p['review']),
                   rootAfterReview=sum(p['states'] for p in screened if p['role'] == 'root' and not p['review']),
                   objectByKind=sum(p['states'] for p in screened if p['role'] == 'object'),
                   graphReach=graph_reach, graphObservedOnly=graph_sole, graphByKind=graph_screened)
