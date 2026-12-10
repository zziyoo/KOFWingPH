"""Generate E5 super/explosion placeholder SFX (project-owned synthesis, no samples).

Usage:
  python tools/MvpEValidation/generate_e5_sfx.py
"""

from __future__ import annotations

import math
import struct
import wave
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RATE = 44100


def tone(freq, seconds, volume=0.35, decay=8.0, harmonics=(1.0, 0.35, 0.15)):
    samples = []
    total = int(RATE * seconds)
    for i in range(total):
        t = i / RATE
        env = math.exp(-decay * t) * min(1.0, t * 400)
        value = sum(h * math.sin(2 * math.pi * freq * (k + 1) * t)
                    for k, h in enumerate(harmonics))
        samples.append(volume * env * value / sum(harmonics))
    return samples


def noise(seconds, volume=0.35, decay=18.0, lowpass=0.22, seed=7):
    import random
    rng = random.Random(seed)
    samples = []
    total = int(RATE * seconds)
    prev = 0.0
    for i in range(total):
        t = i / RATE
        env = math.exp(-decay * t) * min(1.0, t * 500)
        prev += lowpass * ((rng.random() * 2 - 1) - prev)
        samples.append(volume * env * prev)
    return samples


def sweep(start, end, seconds, volume=0.28, decay=4.0):
    samples = []
    total = int(RATE * seconds)
    phase = 0.0
    for i in range(total):
        t = i / RATE
        freq = start + (end - start) * (i / total)
        phase += 2 * math.pi * freq / RATE
        env = math.exp(-decay * t) * min(1.0, t * 250)
        samples.append(volume * env * math.sin(phase))
    return samples


def mix(*tracks):
    length = max(len(t) for t in tracks)
    return [sum(t[i] if i < len(t) else 0.0 for t in tracks) for i in range(length)]


def write(path: Path, samples):
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), 'wb') as wav:
        wav.setnchannels(1)
        wav.setsampwidth(2)
        wav.setframerate(RATE)
        frames = b''.join(struct.pack('<h', int(max(-1.0, min(1.0, s)) * 32767)) for s in samples)
        wav.writeframes(frames)


def main():
    out = ROOT / 'data' / 'audio' / 'battle'
    write(out / 'max-burst.wav', mix(sweep(220, 880, 0.35, 0.30, 3.5), tone(440, 0.3, 0.2, 6)))
    write(out / 'super-flash.wav', mix(tone(660, 0.4, 0.24, 4), tone(990, 0.35, 0.18, 5)))
    write(out / 'explosion.wav', mix(noise(0.5, 0.55, 9.0, 0.18, seed=11),
                                     tone(70, 0.5, 0.4, 5), tone(110, 0.3, 0.2, 7)))
    print('E5 sfx written to', out)


if __name__ == '__main__':
    main()
