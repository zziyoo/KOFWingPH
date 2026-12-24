#!/usr/bin/env python3
"""Independent regression tests for the R19O source c/z/s input mapping audit.

Run from the repository root:
  python -B -m unittest tools.R19O_HelperCzsInputAudit.test_czs_input_audit -v

Static evidence, model unit tests and JSON desensitization checks always run.
Optional byte-for-byte regeneration runs when environment variables are set:
  R19O_TERRY_ZIP   (fallback R19C_TERRY_ZIP): authorized archive zip path
  R19O_REF_SOURCE  (fallback R19C_REF_SOURCE): pinned Ikemen GO root or src dir
  R19O_GO          (fallback R19C_GO): Go executable path
  R19O_LOCAL_ENGINE: optional local bundled engine dir (default: sibling
                     stage26-native-engine/engine next to the archive)
"""
from __future__ import annotations

import importlib.util
import json
import os
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
TOOLS = ROOT / 'tools' / 'R19O_HelperCzsInputAudit'
EVID = ROOT / 'docs' / 'r19o'
MD_PATH = ROOT / 'docs' / 'R19O_HELPER_CZS_INPUT_MAPPING.md'
N_CORPUS = ROOT / 'docs' / 'r19n' / 'helper30000-cmd-corpus-evidence.json'

PIN = '5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0'
ARCHIVE_SHA = '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
EXPECTED_BLOBS = {
    'bytecode.go': 'f8e6981c11a59f191220192473ba185c3e5bb9f1',
    'char.go': '82c17cfd35a9a404979b97f0aa708b10a441e837',
    'common.go': 'a741eab79603480e04b31b126971a21dcec71e7c',
    'compiler.go': 'd83faf938e32869c1da03ee37be7405e14140a58',
    'config.go': 'a898ad1b04ae2e2fc6aa9b45d3bccded8deea882',
    'input.go': '68f7f0bed4d277ee790f0c017d225ee7e3309f39',
    'input_sdl.go': '1b69268879fd3f3a3d6e9518ff7e5ea3f18a23e9',
    'system.go': '3d1adce48d8ad64babb590fe865af41966612029',
}
SENSITIVE_TOKENS = (
    'c:/users', 'c:\\users', '/users/', '/home/', '32360', 'local-mugen',
    'terry.zip', 'desktop/newkof', 'build/isolated',
)


def load_json(name):
    return json.loads((EVID / name).read_text(encoding='utf-8'))


def read_lf(p: Path) -> bytes:
    return p.read_bytes().replace(b'\r\n', b'\n')


def dumps_canonical(obj) -> bytes:
    return (json.dumps(obj, ensure_ascii=False, indent=2, sort_keys=True) + '\n').encode('utf-8')


def env_any(*names):
    for n in names:
        v = os.environ.get(n)
        if v:
            return v
    return None


def load_module(filename, modname):
    spec = importlib.util.spec_from_file_location(modname, TOOLS / filename)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


model_mod = load_module('czs_corpus_audit.py', 'r19o_corpus_mod')
project_var59_write = model_mod.project_var59_write


class SanitizationTests(unittest.TestCase):
    def check_clean(self, raw: bytes):
        self.assertFalse([b for b in raw if b >= 128], 'non-ASCII bytes found')
        text = raw.decode('utf-8').lower()
        for tok in SENSITIVE_TOKENS:
            self.assertNotIn(tok.lower(), text)

    def test_evidence_json_pure_ascii_and_no_local_paths(self):
        for name in ('helper-czs-native-evidence.json', 'helper-czs-corpus-evidence.json',
                     'helper-czs-newkof-mapping.json'):
            with self.subTest(name=name):
                self.check_clean((EVID / name).read_bytes())

    def test_report_pure_ascii_and_no_local_paths(self):
        self.check_clean(MD_PATH.read_bytes())

    def test_name_groups_emit_no_raw_name_or_command_strings(self):
        c = load_json('helper-czs-corpus-evidence.json')
        for g in c['nameGroups']:
            self.assertNotIn('name', g)
            self.assertNotIn('command', g)
            self.assertNotIn('cstr', g)
            for d in g['definitions']:
                self.assertNotIn('name', d)
                self.assertNotIn('command', d)


class Var59ModelUnitTests(unittest.TestCase):
    def test_minus1_wins_over_plus1_for_c_z_start_press(self):
        for single, trig in (('ng_single_c', 'trigger3'), ('ng_single_z', 'trigger6'),
                             ('ng_start_named', 'trigger7')):
            with self.subTest(single=single):
                r = project_var59_write({single, 'ng_press11', 'ng_hold11'}, 2, 0, 0)
                self.assertEqual(r['finalHelperVar59'], -1)
                self.assertEqual(r['minusMatchedBranches'], [trig])
                self.assertFalse(r['plusApplied'])
                self.assertFalse(r['plusGuardSatisfiedAfterMinusWrite'])
                self.assertEqual(r['evidenceGrade'], 'static-source-anchor-plus-model')

    def test_hold_after_press_expiry_round2_gives_plus1(self):
        r = project_var59_write({'ng_hold11'}, 2, 0, 0)
        self.assertEqual(r['finalHelperVar59'], 1)
        self.assertEqual(r['minusMatchedBranches'], [])
        self.assertEqual(r['plusBranchesMatchedIgnoringGuard'], ['trigger1'])
        self.assertTrue(r['plusApplied'])

    def test_hold_roundstate_gate_boundaries_0_1_minus1_else_plus1(self):
        for rs, expected in ((0, -1), (1, -1), (2, 1), (3, 1)):
            with self.subTest(roundState=rs):
                r = project_var59_write({'ng_hold11'}, rs, 0, 0)
                self.assertEqual(r['finalHelperVar59'], expected)
                self.assertEqual(r['minusMatchedBranches'], ['trigger12'] if expected == -1 else [])

    def test_helper_and_root_guards(self):
        # Nonzero helper var(59) blocks +1 and is preserved when -1 branch does not fire.
        for init_v in (-1, 1, 2, -5):
            r = project_var59_write({'ng_hold11'}, 2, init_v, 0)
            self.assertEqual(r['finalHelperVar59'], init_v)
            self.assertFalse(r['plusApplied'])
        # Nonzero root var(59) blocks +1 but does NOT block -1 (minus controller has no triggerall).
        r_root = project_var59_write({'ng_hold11'}, 2, 0, -1)
        self.assertEqual(r_root['finalHelperVar59'], 0)
        self.assertFalse(r_root['plusApplied'])
        r_both = project_var59_write({'ng_single_c', 'ng_press11'}, 2, 0, -1)
        self.assertEqual(r_both['finalHelperVar59'], -1)
        self.assertFalse(r_both['plusApplied'])

    def test_single_without_press11_group_only_matches_plus1(self):
        for single in ('ng_single_c', 'ng_single_z', 'ng_start_named'):
            r = project_var59_write({single}, 2, 0, 0)
            self.assertEqual(r['finalHelperVar59'], 1)
            self.assertEqual(r['minusMatchedBranches'], [])
            self.assertEqual(r['plusBranchesMatchedIgnoringGuard'], ['trigger3'])


class NativeEvidenceTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.n = load_json('helper-czs-native-evidence.json')

    def test_anchors_blobs_and_grade(self):
        self.assertEqual(self.n['evidenceGrade'], 'native-function-measured')
        self.assertEqual(self.n['reference'], PIN)
        self.assertEqual(self.n['anchorSummary'], {'passed': 16, 'total': 16})
        self.assertTrue(all(a['ok'] for a in self.n['anchors']))
        self.assertEqual(self.n['pinnedBlobs'], EXPECTED_BLOBS)

    def test_keyboard_physical_mapping_not_letters_czs(self):
        kp = self.n['keyboardPhys']
        pc = kp['c']['pressTick']
        self.assertEqual((pc['cb'], pc['byName']['G_C'], pc['byName']['G_Z'], pc['byName']['G_S']), (1, True, False, False))
        self.assertEqual(pc['keyBuf']['c'], 1)
        self.assertFalse(pc['viaOC']['G_Z'] is True or pc['viaOC']['G_S'] is True)

        pd = kp['d']['pressTick']
        self.assertEqual((pd['zb'], pd['byName']['G_Z'], pd['byName']['G_C']), (1, True, False))

        pr = kp['RETURN']['pressTick']
        self.assertEqual((pr['sb'], pr['byName']['G_S'], pr['byName']['G_C']), (1, True, False))

        pz = kp['z']['pressTick']
        self.assertEqual((pz['byName']['G_Z'], pz['byName']['G_C'], pz['keyBuf']['a']), (False, False, 1))
        self.assertTrue(pz['byName']['G_P11'])  # physical Z feeds engine CK_a

        ps = kp['s']['pressTick']
        self.assertEqual((ps['byName']['G_S'], ps['byName']['G_C'], ps['keyBuf']['y']), (False, False, 1))
        self.assertTrue(ps['byName']['G_Y'])  # physical S feeds engine CK_y

        for k in kp:
            self.assertFalse(any(kp[k]['releaseNextTick']['byName'].values()), k)

    def test_joystick_mapping_and_rt_axis(self):
        jp = self.n['joystickPhys']
        self.assertEqual((jp['RT_axis5']['cb'], jp['RT_axis5']['byName']['G_C']), (1, True))
        self.assertFalse(any(jp['RT_wrong_axis4_control']['byName'].values()))
        self.assertEqual((jp['RB_button']['zb'], jp['RB_button']['byName']['G_Z']), (1, True))
        self.assertEqual((jp['START_button']['sb'], jp['START_button']['byName']['G_S']), (1, True))
        self.assertEqual(jp['A_button']['keyBuf']['a'], 1)
        lut = self.n['lut']
        self.assertEqual((lut['stringToButton']['RT'], lut['stringToButton']['RB'], lut['stringToButton']['START']), (20, 10, 6))
        self.assertTrue(lut['stringToKey']['return']['isUnknown'])
        self.assertTrue(lut['stringToKey']['Not used']['isUnknown'])
        self.assertTrue(lut['stringToKey']['RETURN']['equalsEnter'])
        self.assertEqual(lut['buttonAssistDefaultFromConfig'], 1)
        self.assertEqual(lut['keyConfigP1SlotIndices'], {'bA': 4, 'bB': 5, 'bC': 6, 'bX': 7, 'bY': 8, 'bZ': 9, 'bS': 10})

    def test_button_assist_one_tick_delay_and_bypass(self):
        by_id = {a['id']: a for a in self.n['assist']}
        c_seq = lambda aid: [t['byName']['G_C'] for t in by_id[aid]['ticks'][:3]]
        self.assertEqual(c_seq('assist_off_1tick_tap'), [True, False, False])
        self.assertEqual(c_seq('assist_on_1tick_tap'), [False, True, False])  # delayed 1 frame, not lost
        self.assertEqual(c_seq('assist_paused_1tick_tap'), [True, False, False])
        self.assertEqual(c_seq('assist_outside_match_tap'), [True, False, False])

    def test_hold_trace_and_chord_union(self):
        ht = self.n['holdTrace']
        self.assertTrue(ht[0]['byName']['G_C'] and ht[0]['byName']['G_P11'])
        for h in ht[1:4]:
            self.assertFalse(h['byName']['G_C'])
            self.assertFalse(h['byName']['G_P11'])
            self.assertTrue(h['byName']['G_H11'])
        self.assertFalse(ht[4]['byName']['G_H11'])
        # Ticks 6-8 press physical RETURN (engine Start): G_S pulses once and G_H11 slot 6 holds.
        self.assertTrue(ht[6]['byName']['G_S'] and ht[6]['byName']['G_H11'])
        self.assertFalse(ht[6]['byName']['G_C'])
        self.assertEqual(ht[7]['curBuf']['G_H11'][6], 1)
        self.assertFalse(ht[7]['byName']['G_S'])
        self.assertFalse(ht[9]['byName']['G_H11'])

        ch = self.n['chords']
        self.assertTrue(ch['phys_s_plus_x_chord_y_b']['byName']['G_CHZ'])
        self.assertFalse(ch['phys_s_plus_x_chord_y_b']['byName']['G_Z'])
        self.assertTrue(ch['phys_a_z_s_three_chord_x_a_y']['byName']['G_CHC'])
        self.assertFalse(ch['phys_a_z_s_three_chord_x_a_y']['byName']['G_C'])
        # Same-name union: a single c press also satisfies the chord name variant.
        self.assertTrue(ch['phys_c_only']['byName']['G_CHC'])
        self.assertTrue(ch['phys_d_only']['byName']['G_CHZ'])

    def test_gates_ai_buffer_aicheat_keyctrl(self):
        g = self.n['gates']
        self.assertFalse(any(g['ai_controller_physical_c_ignored_empty_ai']['byName'].values()))
        ai_h = g['ai_controller_ai_button_slot6_c_non_slash_vs_slash']['byName']
        self.assertFalse(ai_h['G_C'])
        self.assertFalse(ai_h['G_P11'])
        self.assertTrue(ai_h['G_H11'] and ai_h['G_HOLDC'] and ai_h['G_HOLDC_PLAIN'])
        ac = g['ai_cheat_helper_G_Z_curbuf0']
        self.assertTrue(ac['byName'] and ac['viaOC'])
        self.assertFalse(ac['otherSingleName'])
        self.assertFalse(any(g['ai_cheat_with_noaiCheat_flag'].values()))
        self.assertFalse(g['human_controller_with_cpucmd_set']['byName'])
        kc = g['keyctrl0_cleared_after_buffer']
        self.assertTrue(kc['before'] and kc['curBufStillPositive'])
        self.assertFalse(kc['byNameAfter'] or kc['viaOCAfter'])

    def test_ownership_and_compile_helpers(self):
        own = self.n['ownership']
        for k in ('helperBufferDistinctFromRoot', 'helperCmd1SharesHelperBuffer',
                  'helperKeyctrl0AfterKeyctrlParam1', 'helperKeyctrl3Default',
                  'helperOwnCmdSliceDistinctFromRoot', 'keyctrl0HelperSharesRootSlice', 'namesCopiedFromRoot'):
            self.assertTrue(own[k], k)
        self.assertEqual(own['helperKeyctrlOtherFlags'], [False, False])
        self.assertTrue(self.n['slashDollarEqualsPlainSlash'])
        self.assertFalse(self.n['unregisteredNameOC'])


class CorpusEvidenceTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.c = load_json('helper-czs-corpus-evidence.json')
        cls.ng = {g['nameGroupId']: g for g in cls.c['nameGroups']}

    def test_archive_metadata_and_start_name_facts(self):
        c = self.c
        self.assertEqual(c['evidenceGrade'], 'archive-metadata')
        self.assertEqual(c['archiveSha256'], ARCHIVE_SHA)
        self.assertIn('shift_jis', c['cmdTextEncoding'])
        self.assertEqual((c['totalCommandSections'], c['nameGroupCountTotalInCmd']), (88, 66))
        self.assertFalse(c['singleLetterSCommandNameExists'])
        self.assertEqual(c['singleLetterSQueryLiteralOccurrencesInTriggers'], 0)
        self.assertEqual(c['crossCheckWithN']['nCommandIdsVerifiedBySectionLine'],
                         ['cmd_02', 'cmd_04', 'cmd_07', 'cmd_08', 'cmd_13'])
        self.assertTrue(c['crossCheckWithN']['parametersAndKeysMatchedN'])
        self.assertEqual(len(self.ng), 17)

    def test_c_z_start_name_groups_and_external_refs(self):
        c = self.ng['ng_single_c']
        self.assertEqual((c['definitionLines'], c['commandExpressionRefCount'], c['var59WriteRefsCount']), ([306], 3, 2))
        z = self.ng['ng_single_z']
        self.assertEqual((z['definitionLines'], z['commandExpressionRefCount'], z['var59WriteRefsCount']), ([321], 3, 2))
        for grp, ln in ((c, 1051), (z, 1052)):
            ext = [r for r in grp['commandExpressionRefs'] if not r['inHelper30000State']]
            self.assertEqual(len(ext), 1)
            self.assertEqual((ext[0]['lhs'], ext[0]['stateNo'], ext[0]['line']), ('enemy,command', -2, ln))

        s = self.ng['ng_start_named']
        self.assertEqual(s['definitionLines'], [326])
        self.assertTrue(s['equalsPublicStartWord'])
        self.assertFalse(s['nameShape']['equalsCommandString'])
        self.assertEqual((s['nameShape']['length'], s['commandExpressionRefCount']), (5, 4))
        self.assertFalse(s['isSingleLetterSName'])
        ext_s = {(r['memberBase'], r['line'], r['stateNo']) for r in s['commandExpressionRefs'] if not r['inHelper30000State']}
        self.assertEqual(ext_s, {('Helper.cns', 1662, 7600), ('Terry.cmd', 1493, -1)})

    def test_press11_hold11_aux_and_chord_groups(self):
        p = self.ng['ng_press11']
        self.assertEqual(p['definitionCount'], 11)
        self.assertEqual((p['commandExpressionRefCount'], p['var59WriteRefsCount']), (12, 12))
        self.assertTrue(all(r['inHelper30000State'] and r['stateNo'] == 30000 for r in p['commandExpressionRefs']))

        h = self.ng['ng_hold11']
        self.assertEqual(h['definitionCount'], 11)
        self.assertEqual([r['line'] for r in h['commandExpressionRefs']], [2751, 2757])
        self.assertTrue(all(r['inHelper30000State'] for r in h['commandExpressionRefs']))

        self.assertEqual(self.ng['ng_holdc_dollar_slash']['commandExpressionRefCount'], 4)
        self.assertEqual(self.ng['ng_holdc_dollar_slash']['var59WriteRefsCount'], 0)
        self.assertEqual(self.ng['ng_holdz_dollar_slash']['commandExpressionRefCount'], 0)  # dead definition

        cz = self.ng['ng_pair_z_chord']
        cc = self.ng['ng_pair_c_chord']
        self.assertEqual((cz['definitionLines'], cz['commandExpressionRefCount'], cz['var59WriteRefsCount']), ([251, 256], 4, 0))
        self.assertEqual((cc['definitionLines'], cc['commandExpressionRefCount'], cc['var59WriteRefsCount']), ([261, 266], 2, 0))
        self.assertFalse(cz['nameShape']['ascii'] or cc['nameShape']['ascii'])
        for g in (cz, cc):
            self.assertTrue(all(not r['inHelper30000State'] for r in g['commandExpressionRefs']))

    def test_var59_branches_remap_and_model_consistency(self):
        w = self.c['var59WriteConditions']
        self.assertEqual([(x['line'], x['varWrite']) for x in w], [(2738, -1), (2754, 1)])
        minus_br = {b['field']: b for b in w[0]['branches']}
        self.assertEqual(minus_br['trigger3']['nameGroupIdsQueried'], ['ng_press11', 'ng_single_c'])
        self.assertEqual(minus_br['trigger6']['nameGroupIdsQueried'], ['ng_press11', 'ng_single_z'])
        self.assertEqual(minus_br['trigger7']['nameGroupIdsQueried'], ['ng_press11', 'ng_start_named'])
        self.assertEqual(minus_br['trigger12']['roundStateGate'], [0, 1])
        self.assertIsNone(w[0]['triggerAllGuard'])
        self.assertIsNotNone(w[1]['triggerAllGuard'])
        self.assertEqual(len(w[1]['branches']), 3)

        rem = self.c['remap']['sections'][0]
        self.assertTrue(rem['allExplicitIdentity'])
        self.assertEqual(rem['explicitLettersSorted'], ['a', 'b', 'c', 's', 'x', 'y', 'z'])
        self.assertEqual(rem['undeclaredDefaultIdentityLetters'], ['d', 'm', 'w'])

        scen = self.c['modelProjection']['scenarios']
        self.assertEqual(len(scen), 12)
        for s in scen:
            with self.subTest(scenario=s['id']):
                r = s['result']
                got = project_var59_write(set(s['activeNameGroups']), r['roundState'],
                                          r['initialHelperVar59'], r['rootVar59'])
                self.assertEqual(got, r)
        by_id = {s['id']: s['result']['finalHelperVar59'] for s in scen}
        self.assertEqual(by_id['hold_c_after_press_buffer_expired_round2'], 1)
        self.assertEqual(by_id['fresh_c_press_round2_post_assist'], -1)
        self.assertEqual(by_id['physical_Z_gives_a_group_not_z'], -1)
        self.assertEqual(by_id['press_z_alone_without_press11_group'], 1)
        self.assertEqual(by_id['hold_c_during_round0_or_1'], -1)

    def test_local_bundled_engine_comparison(self):
        le = self.c['localBundledEngine']
        self.assertTrue(le['available'])
        self.assertEqual(le['localEngineDirNameOnly'], 'engine')
        self.assertTrue(le['onlyInputUpdateDiffIsResearchInputHook'])
        self.assertEqual(le['inputUpdateDiffLinesLFNormalized'], ['+\tbuttons = researchInput(char, buttons)'])
        self.assertEqual(le['researchInputHookLineInCombatResearchGo'], 941)
        self.assertTrue(le['researchInputHooksAnchorsVerified'])
        for k in ('ocCommandSliceIdentical', 'helperKeyctrlSliceIdentical', 'charCommandIdentical',
                  'charCommandUpdateIdentical', 'charTickIdentical', 'allExceptInputUpdateIdentical',
                  'localKeysP1EqualsPinnedDefault', 'localKeysP2EqualsPinnedDefault', 'localJoyP1EqualsPinnedDefault'):
            self.assertTrue(le[k], k)
        self.assertEqual(le['pinnedDefaultKeysP1'],
                         {'a': 'z', 'b': 'x', 'c': 'c', 'start': 'RETURN', 'x': 'a', 'y': 's', 'z': 'd'})
        self.assertEqual(le['pinnedDefaultJoyP1'],
                         {'a': 'A', 'b': 'B', 'c': 'RT', 'start': 'START', 'x': 'X', 'y': 'Y', 'z': 'RB'})


class NewKOFMappingTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.m = load_json('helper-czs-newkof-mapping.json')

    def test_static_audit_rerun_byte_identical(self):
        mod = load_module('newkof_input_audit.py', 'r19o_newkof_mod')
        res = mod.run_static_audit(ROOT)
        self.assertEqual(dumps_canonical(res), read_lf(EVID / 'helper-czs-newkof-mapping.json'))

    def test_input_bits_and_tobits(self):
        m = self.m
        self.assertEqual(m['inputBits'], {
            'Up': 1, 'Down': 2, 'Left': 4, 'Right': 8, 'LightPunch': 16, 'HeavyPunch': 32,
            'LightKick': 64, 'HeavyKick': 128, 'Taunt': 256, 'Start': 512,
        })
        self.assertEqual(m['attackButtonsMask'], 240)
        self.assertFalse(m['startBitProducedByToBits'])
        self.assertFalse(m['startInFightActions'])
        self.assertNotIn('Start', m['fightActions'])
        for action, val in m['toBitsNumeric'].items():
            self.assertEqual(val & 512, 0, action)
        self.assertEqual(m['toBitsNumeric']['Avoid'], 80)
        self.assertEqual(m['toBitsNumeric']['Blowback'], 160)
        self.assertEqual(m['toBitsNumeric']['MaxActivate'], 112)
        self.assertEqual(m['toBitsNumeric']['Taunt'], 256)

    def test_keyboard_physical_key_probes(self):
        kp = self.m['keyboardPhysicalKeyProbes']
        for k in ('Key.C', 'Key.Z', 'Key.B', 'Key.X'):
            self.assertEqual(kp[k]['p1InputBitsMask'], 0)
            self.assertEqual(kp[k]['p2InputBitsMask'], 0)
            self.assertFalse(kp[k]['isBoundToAnyFightActionDefault'])
        for k in ('Key.Enter', 'Key.KpEnter'):
            self.assertEqual(kp[k]['p1InputBitsMask'], 0)
            self.assertEqual(kp[k]['p1MenuActions'], ['Confirm'])
        self.assertEqual(kp['Key.S']['p1InputBitsMask'], 2)
        self.assertEqual(kp['Key.D']['p1InputBitsMask'], 8)
        self.assertEqual(kp['Key.T']['p1InputBitsMask'], 256)
        self.assertEqual(kp['Key.H']['p1InputBitsMask'], 112)
        self.assertEqual(self.m['crossSystemReachabilityModel']['derived']['rawPhysCKeyInBattleBitsP1'], 0)
        self.assertEqual(self.m['crossSystemReachabilityModel']['derived']['rawPhysZKeyInBattleBitsP1'], 0)
        self.assertEqual(self.m['crossSystemReachabilityModel']['derived']['rawPhysEnterKeyInBattleBitsP1'], 0)

    def test_gamepad_menu_and_project_godot(self):
        m = self.m
        self.assertFalse(m['gamepadStartButtonInFightPadDefaults'])
        self.assertEqual(m['menuGamepadDefaults']['Pause'], ['JoyButton.Start'])
        self.assertEqual(m['menuKeyboardDefaults']['Confirm'], ['Key.Enter', 'Key.KpEnter'])
        self.assertEqual(m['gamepadDefaultsP1']['LightPunch'], ['JoyButton.A'])
        self.assertEqual(m['gamepadDefaultsP1']['LightKick'], ['JoyButton.X'])
        self.assertEqual(m['gamepadDefaultsP1']['HeavyPunch'], ['JoyButton.B'])
        self.assertEqual(m['gamepadDefaultsP1']['HeavyKick'], ['JoyButton.Y'])
        self.assertFalse(m['projectGodotInputMapSectionPresent'])

    def test_runtime_admission_and_importer(self):
        ra = self.m['runtimeAdmission']
        self.assertEqual(ra['sourceNativeButtonCommandNewSiteCount'], 0)
        self.assertEqual(ra['inputBitsStartWriteLinesInCoreAndScripts'],
                         [{'file': 'core/BattleCore/Combat/SourceObjectPlan.cs', 'line': 767}])
        self.assertEqual([o['line'] for o in ra['inputBitsStartOccurrencesInCoreAndScripts']], [747, 762, 767])
        self.assertEqual(len(ra['tauntDisplayedAsStartLabels']), 2)
        for o in ra['tauntDisplayedAsStartLabels']:
            self.assertIn('InputBits.Taunt', o['text'])
        self.assertIn('AttackButtons', ra['sourceNativeButtonCommandCtorMask']['text'])
        self.assertIn('AttackButtons', ra['sourceNativeButtonCommandSampleMask']['text'])
        self.assertEqual(ra['sourceNativeButtonCommandButtonsArray']['line'], 63)
        self.assertEqual(ra['fighterDataLoaderButtonMask']['line'], 890)
        self.assertIn('allowTaunt ? InputBits.Taunt', ra['fighterDataLoaderButtonMask']['text'])

        imp = self.m['importer']
        self.assertEqual(imp['committedProfileButtonMappings'], {
            'tests/fixtures/combat-import/generated/real/profile.json': {'x': 'LightPunch', 'y': 'HeavyPunch'},
            'tools/R19C/human-active-round-neutral.json': {'s': 'Taunt'},
            'tools/R19D/human-normal-attack.json': {'x': 'LightPunch', 'y': 'HeavyPunch'},
        })
        self.assertIn('held button needs explicit held-chord mapping', imp['combatPyHeldButtonValueError']['text'])
        self.assertEqual(imp['openingRetirementPressStartExpr']['line'], 66)
        self.assertEqual(imp['sourceCmdHoldLiveEdgeXYAB']['line'], 30)


class EnvironmentReproductionTests(unittest.TestCase):
    def test_corpus_audit_regeneration_byte_identical(self):
        archive = env_any('R19O_TERRY_ZIP', 'R19C_TERRY_ZIP')
        ref = env_any('R19O_REF_SOURCE', 'R19C_REF_SOURCE')
        if not archive or not ref or not Path(archive).is_file():
            self.skipTest('archive or pinned source env not set')
        ref_p = Path(ref)
        default_cfg = (ref_p / 'src' if (ref_p / 'src').is_dir() else ref_p) / 'resources' / 'defaultConfig.ini'
        if not default_cfg.is_file():
            self.skipTest('pinned defaultConfig.ini not found')
        local_engine = env_any('R19O_LOCAL_ENGINE') or str(Path(archive).resolve().parent / 'stage26-native-engine' / 'engine')
        if not (Path(local_engine) / 'src' / 'input.go').is_file():
            self.skipTest('local bundled engine directory not available for full byte comparison')
        res = model_mod.run_archive_audit(Path(archive), N_CORPUS, default_cfg, Path(local_engine))
        self.assertEqual(dumps_canonical(res), read_lf(EVID / 'helper-czs-corpus-evidence.json'))

    def test_native_probe_regeneration_byte_identical(self):
        ref = env_any('R19O_REF_SOURCE', 'R19C_REF_SOURCE')
        go_bin = env_any('R19O_GO', 'R19C_GO')
        if not ref or not go_bin or not Path(go_bin).is_file():
            self.skipTest('pinned source or Go executable env not set')
        probe_mod = load_module('czs_reference_probe.py', 'r19o_probe_mod')
        res = probe_mod.run_probe(Path(ref), go_bin)
        self.assertEqual(res['anchorSummary'], {'passed': 16, 'total': 16})
        self.assertEqual(dumps_canonical(res), read_lf(EVID / 'helper-czs-native-evidence.json'))


if __name__ == '__main__':
    unittest.main()
