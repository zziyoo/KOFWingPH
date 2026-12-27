"""Read the published throw audit data without importing the old branch history."""
import json
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[3]
F7 = 'ae5f12f0718ee05d8f3e398becb83dd914bf4e8f'
F8 = '2c73f41c8a70a90a782658a65069aad4775c351e'
F9 = 'bfd8748047c4a2cccf6a96d1eb0b02ae4a6514af'


def published(name):
    if name in ('windows.json', 'receipt.json'):
        revision, folder = F7, 'r19-root-throw-recovery-bind-schedule'
    else:
        folder = 'r19-root-throw-real'
        revision = {
            'native.json': F7,
            'normal-native.json': F8, 'normal-replay.json': F8, 'dash.json': F8,
            'repeat-view.json': F9, 'repeat-native.json': F9,
        }[name]
    relative = f'docs/{folder}/{name}'
    data = subprocess.check_output(['git', 'show', f'{revision}:{relative}'], cwd=ROOT)
    local = ROOT / relative
    if local.exists() and local.read_bytes().replace(b'\r\n', b'\n') != data.replace(b'\r\n', b'\n'):
        raise ValueError(f'Conflicting local reference {name}')
    return json.loads(data)
