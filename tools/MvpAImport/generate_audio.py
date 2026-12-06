"""Generate original placeholder UI/battle audio (no third-party samples).

These are intentionally small synthesized clips so the MVP can prove the audio
event/bus pipeline. Replace them with licensed assets later; the JSON/event IDs do
not change.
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


def noise(seconds, volume=0.35, decay=18.0, lowpass=0.22):
    import random
    random.seed(7)
    samples = []
    total = int(RATE * seconds)
    prev = 0.0
    for i in range(total):
        t = i / RATE
        env = math.exp(-decay * t) * min(1.0, t * 500)
        prev += lowpass * ((random.random() * 2 - 1) - prev)
        samples.append(volume * env * prev)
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


def loop_bgm(seconds, notes):
    """Simple arpeggio bed, exactly `seconds` long for a clean Godot loop."""
    total = int(RATE * seconds)
    out = [0.0] * total
    step = int(RATE * 0.25)
    for i in range(total):
        pass
    for n, freq in enumerate(notes):
        start = n * step
        for i in range(step * 4):
            if start + i >= total:
                break
            t = i / RATE
            env = math.exp(-5 * t) * 0.16
            out[start + i] += env * (math.sin(2 * math.pi * freq * t)
                                     + 0.25 * math.sin(2 * math.pi * freq * 2 * t))
    # bass drone
    for i in range(total):
        t = i / RATE
        out[i] += 0.05 * math.sin(2 * math.pi * (notes[0] / 2) * t) * (0.7 + 0.3 * math.sin(t * 0.7))
    return out


def main():
    out = ROOT / 'data' / 'audio'
    write(out / 'ui' / 'move.wav', tone(660, 0.07, 0.18, 22))
    write(out / 'ui' / 'confirm.wav', mix(tone(520, 0.16, 0.28, 10), tone(780, 0.16, 0.2, 12)))
    write(out / 'ui' / 'back.wav', mix(tone(420, 0.14, 0.25, 12), tone(300, 0.16, 0.18, 10)))
    write(out / 'battle' / 'hit.wav', mix(noise(0.18, 0.5, 22), tone(150, 0.16, 0.35, 18)))
    write(out / 'battle' / 'guard.wav', mix(noise(0.12, 0.35, 26), tone(320, 0.1, 0.18, 24)))
    write(out / 'battle' / 'ko.wav', mix(tone(110, 0.9, 0.35, 4), tone(165, 0.7, 0.2, 5)))
    write(out / 'battle' / 'round.wav', mix(tone(392, 0.28, 0.25, 6), tone(523, 0.35, 0.2, 6)))
    write(out / 'battle' / 'fight.wav', mix(tone(523, 0.4, 0.3, 5), tone(784, 0.5, 0.2, 5)))
    write(out / 'bgm' / 'menu.wav', loop_bgm(8.0, [220, 277, 330, 277, 247, 294, 370, 294]))
    write(out / 'bgm' / 'select.wav', loop_bgm(8.0, [196, 247, 294, 247, 220, 262, 330, 262]))
    write(out / 'bgm' / 'stage0.wav', loop_bgm(8.0, [196, 233, 262, 233, 175, 220, 262, 220]))
    write(out / 'bgm' / 'kfm.wav', loop_bgm(8.0, [147, 196, 247, 196, 165, 220, 262, 220]))
    write(out / 'bgm' / 'stage1.wav', loop_bgm(8.0, [175, 220, 262, 220, 196, 247, 294, 247]))
    print('audio written to', out)


if __name__ == '__main__':
    main()
