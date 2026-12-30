"""Unrelated, original command banks exercise the owner-local selection rule."""
from unittest import TestCase
from exchange import unresolved_routes


def library(owner, order, prior, extended):
    return (dict(archive=owner, entries=[dict(target=n) for n in order]),
            dict(resources=dict(archiveSha256=owner), bodies=[dict(state=n) for n in extended]),
            dict(archiveSha256=owner, normals=[dict(state=n) for n in prior]))


class GroundSelection(TestCase):
    def test_keeps_controller_order_and_namespace(self):
        one = library("one", [306, 287, 311, 207], [287], [311])
        two = library("two", [306, 311, 207, 287], [207], [306])
        self.assertEqual(unresolved_routes(*one), [306, 207])
        self.assertEqual(unresolved_routes(*two), [311, 287])
        self.assertEqual(unresolved_routes(*library("three", [325], [325], [])), [])

    def test_mismatched_owner(self):
        commands, bank, _ = library("one", [206, 207], [206], [])
        _, _, other = library("two", [206, 207], [206], [])
        with self.assertRaisesRegex(ValueError, "owners"):
            unresolved_routes(commands, bank, other)

    def test_ambiguous_commands(self):
        with self.assertRaisesRegex(ValueError, "ambiguous"):
            unresolved_routes(*library("one", [268, 268], [], []))

    def test_two_existing_handlers(self):
        with self.assertRaisesRegex(ValueError, "ambiguous"):
            unresolved_routes(*library("one", [268], [268], [268]))

    def test_missing_command(self):
        with self.assertRaisesRegex(ValueError, "missing"):
            unresolved_routes(*library("one", [207], [], [204]))
