"""R9: extract the authentic Terry SND samples used by the formal player profiles.

Root cause fixed in R9: the presentation layer used to play `terry-attack.wav`
(Terry.snd 9,0) for every move whose MoveId contained "Heavy"/"Blowback"/
"Rising"/"PowerWave".  Original evidence:

* Helper.cns [Statedef 7000/7010] PlaySnd `s9,0` at time = 4 -> the
  **super-move activation flash** sound, not a normal attack voice.
* Terry-H.cns [Statedef 750] PlaySnd `s10,13` (MAX voice) + `s8,1` (MAX burst).
* Terry.cns [Statedef 250/255/650] PlaySnd `s10,11` (CD / JCD swing voice).
* Terry-H.cns supers: `s10,30/31/32` (Power/High Angle Geyser),
  `s10,49/50` + `s12,9/10` (Buster Wolf), `s3,1`, `s4,0`, `s6,1`, `s12,8`.

This script copies those samples verbatim (RIFF/WAVE payload) into
`data/audio/voice/` so the formal profiles can bind them per move tick.

Usage:
  python tools/MvpEValidation/extract_terry_voice_r9.py [--check]
"""

from __future__ import annotations

import argparse
import hashlib
import struct
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SOURCE = (
    ROOT / "local-mugen" / "terry98-source" / "B1.5泰利（98版）" / "Terry.snd"
)
OUT = ROOT / "data" / "audio" / "voice"

# name -> (group, index, original identity note)
SAMPLES = {
    "terry-attack.wav": (9, 0, "Helper 7000/7010 time=4 super activation flash"),
    "terry-blowback.wav": (10, 11, "State 250/255/650 AnimElem=1 CD/JCD swing"),
    "terry-max-voice.wav": (10, 13, "State 750 AnimElem=1 MAX activation voice"),
    "terry-max-burst.wav": (8, 1, "State 750 AnimElem=3 MAX burst"),
    "terry-geyser.wav": (10, 30, "State 3000/3010/3050 Power Geyser voice"),
    "terry-geyser-finish.wav": (10, 31, "State 3000/3010/3050 geyser burst"),
    "terry-geyser-hit.wav": (6, 1, "State 3000/3010 geyser impact"),
    "terry-geyser-crash.wav": (12, 8, "State 3000/3010 geyser crash"),
    "terry-highangle.wav": (10, 32, "State 3100/3110/3150 High Angle voice"),
    "terry-rise.wav": (3, 1, "State 3101/3151 rising whoosh"),
    "terry-land.wav": (4, 0, "State 3102/3152 landing"),
    "terry-buster.wav": (10, 49, "State 3200/3250 Buster Wolf voice"),
    "terry-buster-finish.wav": (10, 50, "State 3205/3255 Buster Wolf explosion voice"),
    "terry-buster-hit.wav": (12, 9, "State 3200/3250 rush impact"),
    "terry-buster-explosion.wav": (12, 10, "State 3205/3255 explosion"),
}


def read_samples() -> dict[tuple[int, int], bytes]:
    data = SOURCE.read_bytes()
    if len(data) < 24 or data[:12] != b"ElecbyteSnd\x00":
        raise SystemExit(f"not an Elecbyte SND: {SOURCE}")
    _version, _version2, count, offset = struct.unpack_from("<HHII", data, 12)
    samples: dict[tuple[int, int], bytes] = {}
    for _ in range(count):
        if offset + 16 > len(data):
            break
        next_offset, length, group, index = struct.unpack_from("<IIii", data, offset)
        payload = data[offset + 16:offset + 16 + length]
        if payload[:4] != b"RIFF" or b"WAVE" not in payload[:16]:
            raise SystemExit(f"sample {group},{index} is not RIFF/WAVE")
        samples[(group, index)] = payload
        offset = next_offset
        if offset == 0:
            break
    return samples


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest().upper()


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true",
                        help="only verify existing files match the SND payload")
    args = parser.parse_args()

    samples = read_samples()
    missing = [(group, index) for (group, index, _) in SAMPLES.values()
               if (group, index) not in samples]
    if missing:
        raise SystemExit(f"missing samples in Terry.snd: {sorted(missing)}")

    OUT.mkdir(parents=True, exist_ok=True)
    for name, (group, index, note) in SAMPLES.items():
        payload = samples[(group, index)]
        target = OUT / name
        if args.check:
            if not target.exists():
                raise SystemExit(f"missing {target}")
            if target.read_bytes() != payload:
                raise SystemExit(f"payload mismatch for {target}")
            print(f"OK {name} s{group},{index} {sha256(target)[:12]} ({note})")
            continue
        target.write_bytes(payload)
        print(f"wrote {name} <- Terry.snd {group},{index} {len(payload)}B "
              f"{sha256(target)[:12]} ({note})")


if __name__ == "__main__":
    main()
