#!/usr/bin/env python3
"""Static source extraction of NewKOF input configuration, runtime admission and importer button paths for R19O.

Reads ONLY tracked repository files (no archive, no external machine paths).
Every cited line number is computed by searching current file lines and asserting
expected source anchors, so line citations cannot silently drift.

evidenceGrade of raw extracted blocks: repository-static-source
evidenceGrade of derived reachability tables: static-source-anchor-plus-model
(C# runtime is corroborated by running existing BattleCore tests separately; this
script itself does not execute C#).
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
from pathlib import Path

ROOT_DEFAULT = Path(__file__).resolve().parents[2]


def find_line(lines: list[str], needle: str, start: int = 0) -> int:
    for i in range(start, len(lines)):
        if needle in lines[i]:
            return i + 1
    raise AssertionError('line not found: ' + needle)


def line_obj(lines: list[str], needle: str) -> dict:
    n = find_line(lines, needle)
    return {'line': n, 'text': lines[n - 1].strip()[:140]}


def block_between(text: str, a: str, b: str) -> str:
    s = text.index(a)
    e = text.index(b, s + len(a))
    return text[s:e]


def extract_entries(block: str, enum_name: str) -> dict[str, list[str]]:
    out = {}
    for m in re.finditer(r'\[' + enum_name + r'\.(\w+)\]\s*=\s*new\(\)\s*\{([^}]*)\}', block):
        vals = [v.strip() for v in m.group(2).split(',') if v.strip()]
        if m.group(1) in out:
            assert out[m.group(1)] == vals, (m.group(1), out[m.group(1)], vals)
        out[m.group(1)] = vals
    return out


def run_static_audit(root: Path) -> dict:
    files = {
        'FrameInput.cs': 'core/BattleCore/Input/FrameInput.cs',
        'DirectionResolver.cs': 'core/BattleCore/Input/DirectionResolver.cs',
        'InputBindings.cs': 'scripts/Game/InputBindings.cs',
        'KeyboardInputMap.cs': 'scripts/KeyboardInputMap.cs',
        'SourceNativeButtonCommands.cs': 'core/BattleCore/Combat/SourceNativeButtonCommands.cs',
        'SourceObjectInput.cs': 'core/BattleCore/Combat/SourceObjectInput.cs',
        'SourceObjectPlan.cs': 'core/BattleCore/Combat/SourceObjectPlan.cs',
        'SourceObjectPlanLoader.cs': 'core/BattleCore/Data/SourceObjectPlanLoader.cs',
        'SourceControllerProgram.cs': 'core/BattleCore/Combat/SourceControllerProgram.cs',
        'SourceOpeningRetirement.cs': 'core/BattleCore/Combat/SourceOpeningRetirement.cs',
        'MoveListBuilder.cs': 'core/BattleCore/Authoring/MoveListBuilder.cs',
        'BattleScene.cs': 'scripts/BattleScene.cs',
        'FighterDataLoader.cs': 'core/BattleCore/Data/FighterDataLoader.cs',
        'combat.py': 'tools/MugenImporter/mugen_importer/combat.py',
        'object_latch.py': 'tools/MugenImporter/mugen_importer/object_latch.py',
        'source_cmd_hold.py': 'tools/MugenImporter/mugen_importer/source_cmd_hold.py',
        'opening_retirement.py': 'tools/MugenImporter/mugen_importer/opening_retirement.py',
        'action_profile.py': 'tools/MugenImporter/mugen_importer/action_profile.py',
    }
    texts, lines, sha = {}, {}, {}
    for k, rel in files.items():
        raw = (root / rel).read_bytes()
        sha[rel] = hashlib.sha256(raw).hexdigest()
        texts[rel] = raw.decode('utf-8')
        lines[rel] = texts[rel].splitlines()

    # InputBits values
    fi = texts[files['FrameInput.cs']]
    fi_l = lines[files['FrameInput.cs']]
    bit_vals = {}
    for m in re.finditer(r'(\w+)\s*=\s*1\s*<<\s*(\d+)', fi):
        bit_vals[m.group(1)] = 1 << int(m.group(2))
    attack_mask = bit_vals['LightPunch'] | bit_vals['HeavyPunch'] | bit_vals['LightKick'] | bit_vals['HeavyKick']
    assert attack_mask == 240 and bit_vals['Taunt'] == 256 and bit_vals['Start'] == 512

    # InputBindings
    ib_rel = files['InputBindings.cs']
    ib_t, ib_l = texts[ib_rel], lines[ib_rel]
    fight_block = block_between(ib_t, 'public enum FightAction', 'public enum MenuAction')
    fight_actions = re.findall(r'^\s*(\w+),?\s*$', fight_block, re.M)
    menu_block = block_between(ib_t, 'public enum MenuAction', 'public enum PlayerDevice')
    menu_actions = re.findall(r'^\s*(\w+),?\s*$', menu_block, re.M)
    defaults_body = block_between(ib_t, 'private static Dictionary<FightAction, List<Key>> Defaults(int player)',
                                  'private static Dictionary<FightAction, List<JoyButton>> PadDefaults')
    # P1 dictionary is first 'return new()\n{...};' block; use non-greedy brace group
    blocks = re.findall(r'return new\(\)\s*\{(.*?)\};', defaults_body, re.S)
    assert len(blocks) == 2, len(blocks)
    kb_p1 = extract_entries(blocks[0], 'FightAction')
    kb_p2 = extract_entries(blocks[1], 'FightAction')
    pad_body = block_between(ib_t, 'private static Dictionary<FightAction, List<JoyButton>> PadDefaults(int player)',
                             'public static InputBits ToBits(FightAction action)')
    pad_common = extract_entries(pad_body, 'FightAction')
    # Resolve ternary player==0 ? JoyButton.X : JoyButton.Y explicitly
    pad_p1, pad_p2 = {}, {}
    for m in re.finditer(r'\[FightAction\.(\w+)\]\s*=\s*new\(\)\s*\{([^}]*)\}', pad_body):
        raw_v = m.group(2).strip()
        vals = [v.strip() for v in raw_v.split(',')]
        a_list, b_list = [], []
        for v in vals:
            tm = re.fullmatch(r'player == 0 \? (JoyButton\.\w+) : (JoyButton\.\w+)', v)
            if tm:
                a_list.append(tm.group(1)); b_list.append(tm.group(2))
            else:
                a_list.append(v); b_list.append(v)
        pad_p1[m.group(1)], pad_p2[m.group(1)] = a_list, b_list
    menu_block_init = block_between(ib_t, 'public Dictionary<MenuAction, List<Key>> Menu { get; } = new()',
                                    'public Dictionary<FightAction, List<JoyButton>> P1Pad')
    menu_kbd = extract_entries(menu_block_init, 'MenuAction')
    menupad_init = block_between(ib_t, 'public Dictionary<MenuAction, List<JoyButton>> MenuPad { get; } = new()',
                                 'public PlayerDevice P1Device')
    menu_pad = extract_entries(menupad_init, 'MenuAction')

    tobits_body = block_between(ib_t, 'public static InputBits ToBits(FightAction action)', '// <summary>')
    tobits_str = {}
    for m in re.finditer(r'FightAction\.(\w+)\s*=>\s*([^,]+),', tobits_body):
        tobits_str[m.group(1)] = m.group(2).strip()

    def eval_bits_expr(expr: str) -> int:
        val = 0
        for term in expr.split('|'):
            t = term.strip()
            if t == 'InputBits.None':
                continue
            assert t.startswith('InputBits.'), t
            val |= bit_vals[t.split('.')[1]]
        return val

    tobits_val = {k: eval_bits_expr(v) for k, v in tobits_str.items()}
    for k in kb_p1:
        tobits_val.setdefault(k, eval_bits_expr(tobits_str[k]))

    def kbd_bits_for_key(player_map: dict[str, list[str]], key_name: str) -> list[str]:
        out = []
        for action, keys in player_map.items():
            if key_name in keys:
                out.append(action)
        return out

    def kbd_inputbits_mask(player_map: dict[str, list[str]], key_name: str) -> int:
        m = 0
        for action in kbd_bits_for_key(player_map, key_name):
            m |= tobits_val[action]
        return m

    probed_keys = ['Key.C', 'Key.Z', 'Key.S', 'Key.A', 'Key.D', 'Key.X', 'Key.B', 'Key.Enter', 'Key.KpEnter', 'Key.T',
                   'Key.J', 'Key.K', 'Key.U', 'Key.I', 'Key.O', 'Key.P', 'Key.H']
    kbd_probe = {}
    for k in probed_keys:
        p1_actions = kbd_bits_for_key(kb_p1, k)
        p2_actions = kbd_bits_for_key(kb_p2, k)
        kbd_probe[k] = {
            'p1FightActions': p1_actions,
            'p1InputBitsMask': kbd_inputbits_mask(kb_p1, k),
            'p1InputBitsNames': sorted({n for n, v in bit_vals.items() if v and (kbd_inputbits_mask(kb_p1, k) & v) and n != 'None'}),
            'p2FightActions': p2_actions,
            'p2InputBitsMask': kbd_inputbits_mask(kb_p2, k),
            'p1MenuActions': [a for a, keys in menu_kbd.items() if k in keys],
            'isBoundToAnyFightActionDefault': bool(p1_actions or p2_actions),
        }

    # Runtime wiring and masks
    snb_rel = files['SourceNativeButtonCommands.cs']
    snb_l = lines[snb_rel]
    sop_rel = files['SourceObjectPlan.cs']
    sop_l = lines[sop_rel]

    # InputBits.Start occurrences across core/ and scripts/ (.cs only)
    start_occurrences = []
    start_write_lines = []
    native_cmd_new_sites = []
    for base in ('core', 'scripts'):
        for cs in sorted((root / base).rglob('*.cs')):
            if 'obj' in cs.parts or 'bin' in cs.parts:
                continue
            rel = cs.relative_to(root).as_posix()
            for idx, ln in enumerate(cs.read_text(encoding='utf-8').splitlines(), 1):
                if 'InputBits.Start' in ln:
                    start_occurrences.append({'file': rel, 'line': idx, 'text': ln.strip()[:140]})
                    if '|=' in ln and 'InputBits.Start' in ln:
                        start_write_lines.append({'file': rel, 'line': idx})
                if re.search(r'new\s+SourceNativeButtonCommand\s*\(', ln):
                    native_cmd_new_sites.append({'file': rel, 'line': idx})

    # project.godot [input] section check
    godot_txt = (root / 'project.godot').read_text(encoding='utf-8')
    has_input_section = bool(re.search(r'^\[input[^\]]*\]', godot_txt, re.M))

    # Profiles buttonMapping
    profile_paths = [
        'tools/R19D/human-normal-attack.json',
        'tests/fixtures/combat-import/generated/real/profile.json',
        'tools/R19C/human-active-round-neutral.json',
    ]
    profiles_bm = {}
    for rel in profile_paths:
        p = root / rel
        if p.is_file():
            d = json.loads(p.read_text(encoding='utf-8'))
            profiles_bm[rel] = d.get('buttonMapping')

    # Importer anchors
    cpy_l = lines[files['combat.py']]
    ol_l = lines[files['object_latch.py']]
    sc_l = lines[files['source_cmd_hold.py']]
    or_l = lines[files['opening_retirement.py']]
    ap_l = lines[files['action_profile.py']]

    newkof_mapping = {
        'StartBits': bit_vals['Start'],
        'TauntBits': bit_vals['Taunt'],
        'AttackBitsMask': attack_mask,
        'rawPhysCKeyInBattleBitsP1': kbd_inputbits_mask(kb_p1, 'Key.C'),
        'rawPhysZKeyInBattleBitsP1': kbd_inputbits_mask(kb_p1, 'Key.Z'),
        'rawPhysEnterKeyInBattleBitsP1': kbd_inputbits_mask(kb_p1, 'Key.Enter'),
        'note': 'KeyboardInputMap.Read maps only TryAction (FightAction) via ToBits; MenuAction keys (Enter/Confirm, F1/Pause, pad Start/Pause) are not FightAction entries and contribute no FightAction bits through KeyboardAction.',
    }

    return {
        'audit': 'R19O NewKOF input configuration, runtime and importer static mapping for source c/z/s',
        'evidenceGrade': 'repository-static-source (raw blocks) + static-source-anchor-plus-model (derived masks)',
        'fileSha256': sha,
        'projectGodotInputMapSectionPresent': has_input_section,
        'inputBits': bit_vals,
        'attackButtonsMask': attack_mask,
        'directionResolverAnchors': {
            'attackButtonsDefinition': line_obj(lines[files['DirectionResolver.cs']], 'public const InputBits AttackButtons'),
        },
        'fightActions': fight_actions,
        'menuActions': menu_actions,
        'startInFightActions': 'Start' in fight_actions,
        'keyboardDefaultsP1': kb_p1,
        'keyboardDefaultsP2': kb_p2,
        'gamepadDefaultsP1': pad_p1,
        'gamepadDefaultsP2': pad_p2,
        'menuKeyboardDefaults': menu_kbd,
        'menuGamepadDefaults': menu_pad,
        'toBitsExpressions': tobits_str,
        'toBitsNumeric': tobits_val,
        'toBitsLine': find_line(ib_l, 'public static InputBits ToBits(FightAction action)'),
        'startBitProducedByToBits': any((m & bit_vals['Start']) for m in tobits_val.values()),
        'keyboardPhysicalKeyProbes': kbd_probe,
        'gamepadStartButtonInFightPadDefaults': any('JoyButton.Start' in v for v in list(pad_p1.values()) + list(pad_p2.values())),
        'gamepadStartInMenuPad': menu_pad.get('Pause'),
        'keyboardInputMapAnchors': {
            'menuHeldDirectionOnly': line_obj(lines[files['KeyboardInputMap.cs']], 'return heldFromMenu ? bits & DirectionBits : bits'),
            'keyboardActionViaTryAction': line_obj(lines[files['KeyboardInputMap.cs']], 'if (bindings.TryAction(player, key, out action))'),
        },
        'runtimeAdmission': {
            'sourceNativeButtonCommandCtorMask': line_obj(snb_l, 'union==0 || (union & ~DirectionResolver.AttackButtons)!=0'),
            'sourceNativeButtonCommandSampleMask': line_obj(snb_l, 'if((heldButtons&~DirectionResolver.AttackButtons)!=0'),
            'sourceNativeButtonCommandButtonsArray': line_obj(snb_l, 'private static readonly InputBits[] Buttons='),
            'sourceNativeButtonCommandNewSitesInCoreOrScripts': native_cmd_new_sites,
            'sourceNativeButtonCommandNewSiteCount': len(native_cmd_new_sites),
            'sourceObjectInputProfileAllowedButtons': line_obj(lines[files['SourceObjectInput.cs']], 'if(button is not (InputBits.LightPunch or InputBits.HeavyPunch or InputBits.LightKick or InputBits.HeavyKick)'),
            'planLoaderButtonSwitchAtoD': line_obj(lines[files['SourceObjectPlanLoader.cs']], '"A"=>InputBits.LightPunch,"B"=>InputBits.LightKick,'),
            'controllerProgramCommandWhitelist': line_obj(lines[files['SourceControllerProgram.cs']], '"command" => args.Length==0 && (value is "holdfwd"'),
            'controllerProgramPressStartEval': line_obj(lines[files['SourceControllerProgram.cs']], '"pressStart"=>(_physicalPressed&InputBits.Start)!=0'),
            'sourceObjectPlanPhysicalMask': line_obj(sop_l, 'var physical=raw & DirectionResolver.AttackButtons;'),
            'sourceObjectPlanHeldStartGate': line_obj(sop_l, 'bool heldStart=openingPalette && AcceptsOpeningStart(item) && (raw&InputBits.Start)!=0;'),
            'sourceObjectPlanPressedStartMerge': line_obj(sop_l, 'if(heldStart && !clock.Value.HeldNativeStart)pressed|=InputBits.Start;'),
            'sourceObjectPlanPressedPassedAsEdge': line_obj(sop_l, 'var updated=Tick(def,item,sampled,pressed,latched,space);'),
            'acceptsOpeningStartPredicate': line_obj(lines[files['SourceOpeningRetirement.cs']], 'private bool AcceptsOpeningStart(SourceObjectInstance i) =>'),
            'inputBitsStartOccurrencesInCoreAndScripts': start_occurrences,
            'inputBitsStartWriteLinesInCoreAndScripts': start_write_lines,
            'tauntDisplayedAsStartLabels': [
                line_obj(lines[files['MoveListBuilder.cs']], 'if ((bits & InputBits.Taunt) != 0) text.Append("START");'),
                line_obj(lines[files['BattleScene.cs']], 'if ((bits & InputBits.Taunt) != 0) text.Append("START ")'),
            ],
            'fighterDataLoaderButtonMask': line_obj(lines[files['FighterDataLoader.cs']], 'allowTaunt ? InputBits.Taunt : 0'),
        },
        'importer': {
            'actionProfileButtonMappingSource': line_obj(ap_l, "policy={'buttons':profile['buttonMapping']"),
            'combatPyUnsupportedButtonValueError': line_obj(cpy_l, "raise ValueError('unsupported command modifier/button: ' + part)"),
            'combatPyHeldButtonValueError': line_obj(cpy_l, "if held:raise ValueError('held button needs explicit held-chord mapping')"),
            'objectLatchNativeButtons': line_obj(ol_l, "_NATIVE_BUTTONS={'LightPunch':'A','LightKick':'B','HeavyPunch':'C','HeavyKick':'D'}"),
            'objectLatchLatchedGuard': line_obj(ol_l, "expect(button is not None and held==['holdfwd']"),
            'objectLatchLadderPolicyKey': line_obj(ol_l, "elif policy['buttons'].get(shape) in _NATIVE_BUTTONS"),
            'sourceCmdHoldLiveEdgeXYAB': line_obj(sc_l, "edge=live and re.fullmatch('[xyab]'"),
            'sourceCmdHoldSlashXYAB': line_obj(sc_l, "match=re.fullmatch(r'/\\$([xyab])'"),
            'openingRetirementCommandSRequirement': line_obj(or_l, "values['command']=='s' and values['time']=='1'"),
            'openingRetirementPressStartExpr': line_obj(or_l, 'return Expr("command","pressStart")'),
            'committedProfileButtonMappings': profiles_bm,
        },
        'crossSystemReachabilityModel': {
            'evidenceGrade': 'static-source-anchor-plus-model',
            'derived': newkof_mapping,
        },
    }


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--root', default=str(ROOT_DEFAULT))
    ap.add_argument('--output', required=True)
    args = ap.parse_args()
    res = run_static_audit(Path(args.root))
    Path(args.output).write_bytes((json.dumps(res, ensure_ascii=False, indent=2, sort_keys=True) + '\n').encode('utf-8'))


if __name__ == '__main__':
    main()
