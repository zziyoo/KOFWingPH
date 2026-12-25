"""Reproduce the registered E3 failure with no edits, patches or mocked input."""
import argparse
from collections import Counter
import json
from pathlib import Path
import traceback

from prepare import batch, read


def reproduce(work):
    manifest = work / 'ordered.json'
    case, = [row for row in batch.load_manifest(manifest) if row['caseId'] == 'Krizalid']
    label = case['caseId']
    receipt = read(work / 'ordered-receipt.json')
    result, = [row for row in receipt['cases'] if row['caseId'] == label]
    if (receipt['manifestSha256'] != batch.digest(manifest)
            or receipt['compilerSha256'] != batch.compiler_fingerprint()
            or result['status'] != 'compile-error' or result['failureStage'] != 'compilation'
            or result['phaseCounts'] is not None or result['objectGraphs'] is not None):
        raise ValueError('expected original unmeasured E3 receipt')
    for key in ('archive', 'policy', 'sourceDomain'):
        if batch.digest(work / case[key]) != result[key + 'Sha256']:
            raise ValueError(f'{key} changed after batch')
    source, air, missing, provenance = batch.archive_inputs(work / case['archive'], case['defFile'])
    if provenance['definitionSha256'] != result['definitionSha256']:
        raise ValueError('DEF changed after batch')
    try:
        batch.compile_character(source, air, read(work / case['policy']), label, label.lower(),
                                source_domain=read(work / case['sourceDomain']))
    except TypeError as exc:
        frame, line = list(traceback.walk_tb(exc.__traceback__))[-1]
        if frame.f_code.co_name != 'compile_registered_character' or line != 657:
            raise
        scope = frame.f_locals
        # Inspect the original failing frame. Do not stringify exception text,
        # filenames, command names, field values, or the source itself.
        errors = Counter()
        for error in scope['route_errors']:
            if error['reason'].startswith('unresolved literal CMD:'):
                kind = 'literal-cmd'
            elif error['reason'].startswith('unproved CMD competition:'):
                kind = 'competition'
            else:
                continue
            for route in scope['route_rows']:
                if (route['source'] is None and route['target'] == error['state']
                        and route['row']['file'] == error['file'] and route['row']['line'] == error['line']):
                    errors[kind] += 1
        return dict(caseId=label, failureStage=result['failureStage'], exception='TypeError',
                    function=frame.f_code.co_name, line=line, missingFields=[g['field'] for g in missing],
                    neutralRouteErrors=dict(errors), unknownGlobals=len(scope['unknown_globals']),
                    rootStates=len(scope['states']), generated=len(scope['products']),
                    unclosedContainsNone=None in scope['unclosed'],
                    blockedElementTypes=dict(Counter(type(item).__name__ for item in scope['blocked'])))
    raise ValueError('expected pinned E3 compilation failure')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--work', type=Path, required=True)
    print(json.dumps(reproduce(parser.parse_args().work), indent=2, sort_keys=True))
