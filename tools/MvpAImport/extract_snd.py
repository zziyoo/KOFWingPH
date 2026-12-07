"""Extract one Elecbyte SND sample (group,index) to a standalone WAV file."""

import argparse
import struct
from pathlib import Path


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--snd', type=Path, required=True)
    parser.add_argument('--group', type=int, required=True)
    parser.add_argument('--index', type=int, required=True)
    parser.add_argument('--out', type=Path, required=True)
    args = parser.parse_args()

    data = args.snd.read_bytes()
    if len(data) < 24 or data[:12] != b'ElecbyteSnd\x00':
        raise SystemExit(f'not an Elecbyte SND: {args.snd}')
    _version, _version2, count, offset = struct.unpack_from('<HHII', data, 12)
    for _ in range(count):
        if offset + 16 > len(data):
            break
        next_offset, length, group, index = struct.unpack_from('<IIii', data, offset)
        if group == args.group and index == args.index:
            wav = data[offset + 16:offset + 16 + length]
            if wav[:4] != b'RIFF' or b'WAVE' not in wav[:16]:
                raise SystemExit(f'sample {group},{index} is not RIFF/WAVE')
            args.out.parent.mkdir(parents=True, exist_ok=True)
            args.out.write_bytes(wav)
            print(f'{args.snd.name}: {group},{index} -> {args.out} ({len(wav)} bytes)')
            return
        offset = next_offset
        if offset == 0:
            break
    raise SystemExit(f'sample {args.group},{args.index} not found in {args.snd}')


if __name__ == '__main__':
    main()
