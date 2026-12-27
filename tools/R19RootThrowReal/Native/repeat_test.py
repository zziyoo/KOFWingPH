"""Run with the private work directory, archive and generated F8 image."""
import argparse
from published_throw import published
import json
from pathlib import Path
import unittest

from audit_wakeup import pad_tape, read_room
from probe800 import pair
from repeat_audit import audit, load_image, project
from repeat_probe import trials
from wakeup_probe import compare


class RepeatEvidence(unittest.TestCase):
    def test_mirrored_physical_pads(self):
        for seat in (0, 1):
            other = 1-seat
            forward, back = (4, 8) if seat else (8, 4)
            cases = {n: pad_tape(s)["inputs"] for n, s in trials(seat)}
            self.assertEqual(len(cases), 12)
            for name, pads in cases.items():
                self.assertTrue(all(not p[other] for p in pads), name)
                self.assertEqual(pads[51][seat], forward | 256)
                self.assertEqual(pads[130][seat], back)
            self.assertEqual(cases["early"][215][seat], back | 256)
            self.assertEqual(cases["pursue"][215][seat], back)
            self.assertEqual(cases["pursue"][216][seat], back | 256)
            self.assertEqual(cases["late"][217][seat], back | 256)
            self.assertEqual(cases["triple"][381][seat], forward | 256)
            self.assertEqual(cases["rematch"][709:], cases["pursue"])

    def test_native_receipt(self):
        self.assertEqual(project(args.work, args.archive, image),
                         published("repeat-native.json"))

    def test_damage_clocks_ownership_and_masks(self):
        # Tamper only with in-memory observations. No state injection into Ikemen.
        for seat in (0, 1):
            for name, corruptions in (
                ("early", [(215, "mask-check", 1, 29, []), (225, "end", 0, 21, 0),
                           (225, "end", 1, 6, 0)]),
                ("rematch", [(216, "acquire", 0, 28, [0, 129, 1, 1]), (216, "p2", 1, 5, 1-seat),
                             (216, "end", 1, 18, False), (217, "bound", 1, 15, 0),
                             (265, "end", 1, 10, 0), (266, "paid", 1, 9, 1),
                             (266, "end", 0, 22, 1), (298, "self", 1, 4, 820),
                             (298, "end", 1, 5, seat), (298, "end", 1, 26, []),
                             (324, "end", 0, 16, [42]), (701, "end", 1, 17, 0),
                             (709, "end", 1, 10, 187), (760, "end", 1, 8, 12),
                             (975, "end", 1, 10, 1313)]),
                ("triple", [(381, "end", 1, 17, -1), (431, "paid", 1, 10, 0),
                            (463, "end", 1, 6, 0), (516, "end", 1, 26, [[56, 1]])]),
            ):
                spec = dict(trials(seat))[name]
                rows = pair(args.work, name, spec)
                audit(name, rows, spec, image)
                for t, tag, target, field, value in corruptions:
                    with self.subTest(t=t, field=field, seat=seat):
                        key = [t, tag, 1-seat if target else seat]
                        index, = [i for i, r in enumerate(rows) if r[:3] == key]
                        forged = rows.copy()
                        forged[index] = rows[index].copy()
                        forged[index][field] = value
                        with self.assertRaises(ValueError):
                            audit(name, forged, spec, image)
                paid = next(r for r in rows if r[1] == "paid")
                with self.assertRaisesRegex(ValueError, "operation counts"):
                    audit(name, rows+[paid], spec, image)

    def test_loaded_receiver_clock(self):
        for seat in (0, 1):
            spec = dict(trials(seat))["pursue"]
            plain, restored = (read_room(args.work / f"pursue-{seat}-{m}", spec, bool(m)) for m in (0, 1))
            compare(plain, restored)
            next(r for r in restored if r[:3] == [266, "loaded", 1-seat])[6] -= 1
            with self.assertRaisesRegex(ValueError, "restored state differs"):
                compare(plain, restored)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("work", type=Path)
    parser.add_argument("archive", type=Path)
    parser.add_argument("image", type=Path)
    args = parser.parse_args()
    image = load_image(args.image)
    unittest.main(argv=[__file__, "-v"])
