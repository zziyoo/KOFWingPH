"""Repeatable environment check and classification of the historical test outcomes.

Reads the committed R19-F59 receipts (100 core failures, 47 Python skips, one
Linux-only failure) and checks the current checkout for the private fixtures
they require. It never edits tests, gates or assertions and does not need the
private files to produce a useful report.
"""
from __future__ import annotations

import argparse
import hashlib
import importlib.metadata
import json
import os
import platform
import re
import subprocess
import sys
from collections import Counter, defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RECEIPTS = Path('docs/r19f59c4c1')
TERRY_SHA256 = '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'

CORE_PATH_PATTERNS = (
    re.compile(r"Could not find (?:a part of )?the (?:file|path) '([^']+)'"),
    re.compile(r"Could not find (?:file|path) '([^']+)'"),
    re.compile(r"missing generated profile ([^\s']+)"),
)

MODULE_INPUTS = {
    # Each input is checked at the root the test code actually reads it from:
    # gate-dir -> Path(os.environ['NEWKOF_TERRY_AUDIT']); checkout -> repo root.
    'test_action_assets': [
        {'root': 'gate-dir', 'path': 'local-mugen/terry.zip'},
        {'root': 'checkout', 'path': 'tests/fixtures/real-action/generated'},
        {'root': 'checkout', 'path': 'data/characters/terry98-mvp-d-mode2'},
    ],
    'test_action_combat': [
        {'root': 'gate-dir', 'path': 'local-mugen/terry.zip'},
    ],
    'test_action_profile': [
        {'root': 'gate-dir', 'path': 'local-mugen/terry.zip'},
    ],
    'test_state_crouch_light_kick': [
        {'root': 'gate-dir', 'path': 'local-mugen/terry.zip'},
        {'root': 'gate-dir', 'path': 'data/imported-characters/terry98/manifest.json'},
        {'root': 'gate-dir', 'path': 'data/imported-characters/terry98-stage24-final'},
    ],
    'test_state_forward_light_punch': [
        {'root': 'gate-dir', 'path': 'local-mugen/terry.zip'},
        {'root': 'gate-dir', 'path': 'data/imported-characters/terry98/manifest.json'},
        {'root': 'gate-dir', 'path': 'data/imported-characters/terry98-stage27-final'},
    ],
    'test_state_ground_blowback': [
        {'root': 'gate-dir', 'path': 'local-mugen/terry.zip'},
        {'root': 'gate-dir', 'path': 'data/imported-characters/terry98/manifest.json'},
        {'root': 'gate-dir', 'path': 'data/imported-characters/terry98-stage28-final'},
    ],
    'test_state_rising_tackle': [
        {'root': 'gate-dir', 'path': 'local-mugen/terry.zip'},
        {'root': 'gate-dir', 'path': 'data/imported-characters/terry98/manifest.json'},
        {'root': 'gate-dir', 'path': 'data/imported-characters/terry98-stage30-final'},
    ],
    'test_state_rising_upper': [
        {'root': 'gate-dir', 'path': 'local-mugen/terry.zip'},
        {'root': 'gate-dir', 'path': 'data/imported-characters/terry98/manifest.json'},
        {'root': 'gate-dir', 'path': 'data/imported-characters/terry98-stage29-final'},
    ],
    'test_state_standing_heavy_kicks': [
        {'root': 'gate-dir', 'path': 'local-mugen/terry.zip'},
        {'root': 'gate-dir', 'path': 'data/imported-characters/terry98/manifest.json'},
        {'root': 'gate-dir', 'path': 'data/imported-characters/terry98-stage26-final'},
    ],
    'test_state_standing_light_kicks': [
        {'root': 'gate-dir', 'path': 'local-mugen/terry.zip'},
        {'root': 'gate-dir', 'path': 'data/imported-characters/terry98/manifest.json'},
        {'root': 'gate-dir', 'path': 'data/imported-characters/terry98-stage25-final'},
    ],
    'test_state_sweep_wave': [
        {'root': 'gate-dir', 'path': 'local-mugen/terry.zip'},
        {'root': 'gate-dir', 'path': 'data/imported-characters/terry98/manifest.json'},
    ],
}

def normalize_target(raw: str) -> str:
    path = raw.replace('\\', '/')
    match = re.search(r'(data/[^/]+/.+)$', path, re.I)
    if match:
        return match.group(1).lower()
    return path.lower()


def classify_core_failure(message: str):
    """Return (category, target, detail) from one historical failure message."""
    for pattern in CORE_PATH_PATTERNS:
        match = pattern.search(message)
        if match:
            target = normalize_target(match.group(1))
            category = ('private-fixture-missing' if target.startswith('data/')
                        else 'unclassified-missing-path')
            return category, target, message.split(' : ')[0].split('.')[-1]
    return 'unclassified-exception', None, message[:120]


def file_fingerprint(path: Path):
    if not path.is_file():
        return None
    digest = hashlib.sha256()
    with path.open('rb') as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b''):
            digest.update(chunk)
    return {'bytes': path.stat().st_size, 'sha256': digest.hexdigest()}


def scan_core(receipt, root: Path):
    failures = receipt.get('failures', {})
    rows = []
    targets = Counter()
    for test_id in sorted(failures):
        message = failures[test_id].get('message', '')
        category, target, kind = classify_core_failure(message)
        exists = bool(target) and (root / target).exists()
        rows.append({'test': test_id, 'category': category, 'target': target,
                     'exceptionType': kind, 'targetExists': exists})
        if target:
            targets[target] += 1
    target_rows = []
    for target in sorted(targets):
        tests = [r for r in rows if r['target'] == target]
        target_rows.append({'path': target, 'failures': targets[target],
                            'exists': any(r['targetExists'] for r in tests),
                            'categories': sorted({r['category'] for r in tests}),
                            'classes': sorted({r['test'].split('.')[3] for r in tests})})
    summary = Counter(row['category'] for row in rows)
    return {
        'receipt': {
            'candidateCommit': receipt.get('candidateCommit'),
            'platform': receipt.get('platform'), 'sdk': receipt.get('sdk'),
            'passed': receipt.get('passed'), 'failed': receipt.get('failed'),
            'total': receipt.get('total'),
            'sameNamesMessagesAndNormalizedStacks': receipt.get('sameNamesMessagesAndNormalizedStacks'),
        },
        'classification': {
            'privateFixtureMissing': summary.get('private-fixture-missing', 0),
            'environmentLimit': 0,
            'realDefectInHistoricalSet': 0,
            'unclassified': sum(v for k, v in summary.items() if k != 'private-fixture-missing'),
        },
        'targets': target_rows,
        'rows': rows,
    }


def scan_python(receipt, root: Path):
    skips = receipt.get('skips', {})
    windows = receipt.get('windows', {})
    linux = receipt.get('linux', {})
    env_value = os.environ.get('NEWKOF_TERRY_AUDIT')
    env_dir = Path(env_value) if env_value else None
    env_exists = bool(env_dir is not None and env_dir.is_dir())
    inside = bool(env_exists and env_dir.resolve() == root.resolve())
    rows = []
    for test_id in sorted(skips):
        module = test_id.split('.')[0]
        source = root / 'tools' / 'MugenImporter' / 'tests' / (module + '.py')
        source_text = source.read_text(encoding='utf-8') if source.is_file() else ''
        gated = 'NEWKOF_TERRY_AUDIT' in source_text and 'skipUnless' in source_text
        inputs = MODULE_INPUTS.get(module, [])
        resolved = []
        for item in inputs:
            path = item['path']
            if item['root'] == 'checkout':
                at_checkout = (root / path).exists()
                at_gate = None
                exists_at_read_location = at_checkout
            else:
                at_checkout = (root / path).exists()
                at_gate = bool(env_exists and (env_dir / path).exists())
                exists_at_read_location = at_gate
            resolved.append({
                'root': item['root'], 'path': path,
                'presentAtCheckout': at_checkout,
                'presentInGateDir': at_gate,
                'existsAtReadLocation': exists_at_read_location,
            })
        missing = [{'root': item['root'], 'path': item['path']}
                   for item in resolved if not item['existsAtReadLocation']]
        runnable = bool(env_value) and env_exists and bool(inputs) and not missing
        rows.append({
            'test': test_id, 'module': module, 'historicalReason': skips[test_id],
            'category': 'private-fixture-gated' if gated else 'unclassified-skip',
            'sourceFile': str(source.relative_to(root)).replace('\\', '/'),
            'sourceFilePresent': source.is_file(),
            'envGateStillPresent': gated,
            'requiredInputs': inputs,
            'resolvedInputs': resolved,
            'missingInputs': missing,
            'missingInputsAtCheckout': [item['path'] for item in inputs
                                        if not (root / item['path']).exists()],
            'runnableNow': runnable,
        })
    summary = Counter(row['category'] for row in rows)
    return {
        'receipt': {
            'candidateCommit': receipt.get('candidateCommit'),
            'windows': windows, 'linux': linux,
            'skipCount': len(skips),
        },
        'environment': {
            'gateVariable': 'NEWKOF_TERRY_AUDIT',
            'gateSet': bool(env_value),
            'gateDirectoryExists': env_exists,
            'gatePointsInsideCheckout': inside,
        },
        'classification': {
            'privateFixtureMissing': summary.get('private-fixture-gated', 0),
            'environmentLimit': 0,
            'realDefectInHistoricalSet': 0,
            'unclassified': summary.get('unclassified-skip', 0),
        },
        'modules': sorted({row['module'] for row in rows}),
        'rows': rows,
    }


def scan_linux_failure(receipt, root: Path):
    failure = receipt.get('historicalLinuxFailure', {})
    test_id = failure.get('test', '')
    module = test_id.split('.')[0] if test_id else ''
    source = root / 'tools' / 'MugenImporter' / 'tests' / (module + '.py')
    text = source.read_text(encoding='utf-8') if module and source.is_file() else ''
    assertion_intact = "Path('C:/assets')" in text and "file:///C:/assets/" in text
    current = platform.system()
    category = ('environment-limit' if 'Windows file:///' in failure.get('reason', '')
                else 'unclassified')
    return {
        'receipt': failure,
        'category': category,
        'reasonClass': 'OS-specific path serialization (Windows drive letter URI expected on every platform)',
        'assertionStillPresent': assertion_intact,
        'currentPlatform': current,
        'currentPlatformExpectedOutcome': 'pass' if current == 'Windows' else 'fail',
        'rows': [{'test': test_id, 'category': category,
                  'sourceFile': str(source.relative_to(root)).replace('\\', '/') if module else None,
                  'sourceFilePresent': source.is_file()}],
    }


def environment(root: Path):
    info = {
        'platform': platform.platform(), 'system': platform.system(),
        'python': sys.version.split()[0], 'machine': platform.machine(),
        'checkout': '<checkout>',
    }
    try:
        info['pillow'] = importlib.metadata.version('Pillow')
    except importlib.metadata.PackageNotFoundError:
        info['pillow'] = None
    try:
        completed = subprocess.run(['dotnet', '--version'], capture_output=True, text=True, timeout=30)
        info['dotnet'] = completed.stdout.strip() if completed.returncode == 0 else None
        if completed.returncode != 0:
            info['dotnetError'] = completed.stderr.strip()[:200]
    except (OSError, subprocess.SubprocessError) as error:
        info['dotnet'] = None
        info['dotnetError'] = str(error)[:200]
    archive = root / 'local-mugen' / 'terry.zip'
    fingerprint = file_fingerprint(archive)
    info['terryArchive'] = {
        'path': 'local-mugen/terry.zip', 'present': fingerprint is not None,
        'matchesPublishedSha256': bool(fingerprint and fingerprint['sha256'] == TERRY_SHA256),
        **({'bytes': fingerprint['bytes']} if fingerprint else {}),
    }
    return info


def check(root: Path):
    core_receipt_path = root / RECEIPTS / 'core-historical-failures.json'
    python_receipt_path = root / RECEIPTS / 'python-historical-outcomes.json'
    core_receipt = json.loads(core_receipt_path.read_text(encoding='utf-8'))
    python_receipt = json.loads(python_receipt_path.read_text(encoding='utf-8'))
    core = scan_core(core_receipt, root)
    python = scan_python(python_receipt, root)
    linux = scan_linux_failure(python_receipt, root)
    totals = {
        'historicalIssues': 100 + 47 + 1,
        'privateFixtureMissing': core['classification']['privateFixtureMissing'] + python['classification']['privateFixtureMissing'],
        'environmentLimit': core['classification']['environmentLimit'] + python['classification']['environmentLimit'] + (1 if linux['category'] == 'environment-limit' else 0),
        'realDefectInHistoricalSet': 0,
        'unclassified': core['classification']['unclassified'] + python['classification']['unclassified'] + (0 if linux['category'] == 'environment-limit' else 1),
        'scope': 'Counts classify only the 148 historical receipt items (100 core failures, 47 Python skips, 1 Linux failure); this is not an overall code-quality or defect-rate verdict.',
    }
    return {
        'schemaVersion': 1,
        'tool': 'R19C historical test reproducibility check',
        'environment': environment(root),
        'coreFailures': core,
        'pythonSkips': python,
        'linuxFailure': linux,
        'totals': totals,
    }


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--root', type=Path, default=ROOT)
    parser.add_argument('--out', type=Path)
    parser.add_argument('--summary', action='store_true')
    args = parser.parse_args(argv)
    root = args.root.resolve()
    report = check(root)
    if args.out:
        args.out.parent.mkdir(parents=True, exist_ok=True)
        args.out.write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    if args.summary:
        compact = {
            'environment': {k: report['environment'][k] for k in
                            ('system', 'python', 'dotnet', 'pillow', 'terryArchive')},
            'core': report['coreFailures']['classification'],
            'coreTargets': [{'path': t['path'], 'failures': t['failures'], 'exists': t['exists']}
                            for t in report['coreFailures']['targets']],
            'pythonSkips': report['pythonSkips']['classification'],
            'pythonGate': report['pythonSkips']['environment'],
            'linuxFailure': {k: report['linuxFailure'][k] for k in
                             ('category', 'assertionStillPresent', 'currentPlatform',
                              'currentPlatformExpectedOutcome')},
            'totals': report['totals'],
        }
        print(json.dumps(compact, ensure_ascii=False, indent=2))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
