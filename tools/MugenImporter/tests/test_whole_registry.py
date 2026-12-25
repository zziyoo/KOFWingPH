import json
import unittest
from pathlib import Path
from mugen_importer.combat import compile_character

ROOT = Path(__file__).resolve().parents[3]
FIX = ROOT / 'tests/fixtures/whole-import'


class WholeRegistryTests(unittest.TestCase):
    def setUp(self):
        self.src = (FIX/'owned.cns').read_text()
        self.air = (FIX/'owned.air').read_text()
        self.domain = json.loads((FIX/'domain.json').read_text())
        self.policy = json.loads((ROOT/'tests/fixtures/generic-import/policy.json').read_text())

    def compile(self):
        return compile_character({'owned.cns':self.src}, self.air, self.policy,
                                 'OwnedMulti', 'owned-multi', source_domain=self.domain)

    def test_whole_entry_discovers_all_four_and_keeps_runtime_unverified(self):
        f,b,r = self.compile()
        self.assertEqual([], r['gaps'])
        self.assertEqual([73,77,88,164],r['coverage']['dependencyClosed'])
        self.assertEqual(r['coverage']['parsed'],r['coverage']['generated'])
        self.assertEqual([],r['coverage']['coreVerified'])
        self.assertEqual([],r['coverage']['windowsVerified'])
        self.assertEqual(4,len(f['moves']))
        self.assertEqual(4,len(f['commands']))
        self.assertEqual({m['moveId'] for m in f['moves']},set(b['moves']))

    def test_conflicting_inputs_do_not_claim_either_action(self):
        self.src=self.src.replace('command=y','command=x')
        f,b,r=self.compile()
        self.assertEqual([77,164],r['coverage']['dependencyClosed'])
        self.assertEqual(2,len(f['moves']))
        self.assertTrue(any('competing' in x['reason'] for x in r['gaps']))

    def test_missing_terminal_blocks_only_its_state(self):
        self.src=self.src.replace('[State 88, end]\ntype=ChangeState\ntrigger1=AnimTime=0\nvalue=0',
                                  '[State 88, end]\ntype=ChangeState\ntrigger1=AnimTime=0\nvalue=982')
        _,_,r=self.compile()
        self.assertNotIn(88,r['coverage']['dependencyClosed'])
        self.assertTrue(any('982' in x['reason'] and x['line']>0 for x in r['gaps']))

    def test_shared_variable_read_before_source_initialization_is_not_fabricated(self):
        self.src=self.src.replace('[State 88, initialize]\ntype=VarSet','[State 88, initialize]\ntype=VarAdd')
        _,_,r=self.compile()
        self.assertNotIn(88,r['coverage']['generated'])
        self.assertTrue(any('var(0)' in x['reason'] for x in r['gaps']))

    def test_duplicate_air_is_not_resolved_by_overwrite(self):
        self.air+='\n[Begin Action 901]\n200,0,0,0,7\n'
        _,_,r=self.compile()
        self.assertNotIn(73,r['coverage']['dependencyClosed'])
        self.assertIn(88,r['coverage']['dependencyClosed'])

    def test_native_adapter_cannot_shadow_a_defined_source_state(self):
        self.src+='\n[Statedef 0]\ntype=S\nmovetype=I\nanim=925\nctrl=0\n'
        _,_,r=self.compile()
        self.assertFalse(r['coverage']['dependencyClosed'])
        self.assertTrue(any('shadow source state 0' in g['reason'] for g in r['gaps']))

    def test_unresolved_command_branch_is_not_dropped(self):
        self.src=self.src.replace('triggerall=command="double"','triggerall=command="double" || command="unbound"')
        _,_,r=self.compile()
        self.assertNotIn(88,r['coverage']['generated'])
        self.assertTrue(any('unbound' in gap['reason'] for gap in r['gaps']))

    def test_no_external_constants_as_whole_character_configuration(self):
        self.domain['externalConstants']={'helper(1),var(5)':1}
        with self.assertRaisesRegex(ValueError,'external runtime constants'):
            self.compile()

    def test_held_command_must_correspond_to_its_physical_definition(self):
        self.src=self.src.replace('command=/F','command=/B')
        _,_,r=self.compile()
        self.assertNotIn(77,r['coverage']['generated'])
        self.assertTrue(any('holdfwd' in gap['reason'] for gap in r['gaps']))

    def test_ids_not_a_selection_list(self):
        self.src=self.src.replace('164','827')
        f,_,r=self.compile()
        self.assertIn(827,r['coverage']['dependencyClosed'])
        self.assertIn('OwnedMultiState827',{m['moveId'] for m in f['moves']})

    def test_missing_def_dependency_never_counts_closed_or_installed(self):
        from mugen_importer.combat import apply_archive_gaps
        f,b,r=self.compile()
        apply_archive_gaps(f,b,r,[{'file':'original.def','line':7,'field':'stcommon','reason':'unavailable'}])
        self.assertFalse(f['moves'] or f['commands'] or b['moves'] or r['installedInFighter'] or r['convertedStates'])
        self.assertEqual([],r['coverage']['dependencyClosed'])
        self.assertEqual([73,77,88,164],r['coverage']['generated'])
        self.assertTrue(all(not row['closed'] for row in r['states']))

    def test_goldens_are_output_of_this_entrypoint(self):
        f,b,_=self.compile()
        self.assertEqual(json.loads((FIX/'generated/fighter.json').read_text()),f)
        self.assertEqual(json.loads((FIX/'generated/binding.json').read_text()),b)

    def test_conflicting_base_animation_not_overwritten(self):
        self.policy['binding']={'schemaVersion':2,'states':{},'clips':{'source_73':{'action':123}}}
        _,b,r=self.compile()
        self.assertEqual({'action':123},b['clips']['source_73'])
        self.assertNotIn(73,r['coverage']['dependencyClosed'])
        self.assertTrue(any('conflict with base animation binding' in g['reason'] for g in r['gaps']))

    def test_unsupported_route_cannot_silently_lose_its_button_to_supported_body(self):
        self.src=self.src.replace('command=y','command=x').replace('anim=903','anim=99003')
        _,_,r=self.compile()
        self.assertIn(73,r['coverage']['generated'])
        self.assertNotIn(73,r['coverage']['dependencyClosed'])
        self.assertNotIn(88,r['coverage']['dependencyClosed'])

    def test_opaque_global_behavior_blocks_linkage_not_local_generation(self):
        self.src+='\n[Statedef -2]\n[State -2, override]\ntype=ChangeState\ntrigger1=1\nvalue=var(2)\n'
        _,_,r=self.compile()
        self.assertEqual(4,len(r['coverage']['generated']))
        self.assertFalse(r['coverage']['dependencyClosed'])
        self.assertTrue(any('global behavior unresolved at' in g['reason'] for g in r['gaps']))

    def test_ungated_neutral_route_cannot_be_ignored_if_other_bodies_lower(self):
        self.src=self.src.replace('triggerall=command="pose"','triggerall=1')
        f,_,r=self.compile()
        self.assertFalse(r['coverage']['dependencyClosed'])
        self.assertFalse(f['moves'])
        self.assertTrue(any('unbounded global entry' in g['reason'] for g in r['gaps']))

    def test_nonidentity_command_remap_is_not_credited_as_original_input(self):
        self.src+='\n[Remap]\nx=y\n'
        _,_,r=self.compile()
        self.assertFalse(r['coverage']['dependencyClosed'])
        self.assertTrue(any('CMD remap' in g['reason'] for g in r['gaps']))
