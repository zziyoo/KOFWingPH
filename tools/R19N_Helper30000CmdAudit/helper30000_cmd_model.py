#!/usr/bin/env python3
"""Deterministic static-source-anchor-plus-model projection for R19N.

Consumes the desensitized corpus evidence and the native-function evidence
already produced by the sibling tools.  It never reads the archive or source.

The projection applies the measured single-step/clock rules to the opaque CMD
structures from var(59) write conditions, and replays helper-local State 30000
VarSet(-1) -> VarSet(+1) evaluation for a small set of synthetic input ticks.
It is a model, not a full engine or BattleCore run.
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path

MODEL_GRADE = 'static-source-anchor-plus-model'


def update_counters(counters, held):
    keys = ['U', 'D', 'L', 'R', 'B', 'F', 'a', 'b', 'c', 'x', 'y', 'z', 's', 'd', 'w', 'm']
    for k in keys:
        buf_key = k + 'b'
        is_held = k in held
        value = counters.get(buf_key, 0)
        if is_held != (value > 0):
            counters[buf_key] = 1 if is_held else -1
        else:
            counters[buf_key] = value + (1 if is_held else -1)
    return counters


def direction_state(counters, key):
    Ub, Db, Bb, Fb = (counters.get(k, 0) for k in ('Ub', 'Db', 'Bb', 'Fb'))
    if key == 'U':
        return min(-max(Bb, max(Db, Fb)), Ub)
    if key == 'D':
        return min(-max(Bb, max(Ub, Fb)), Db)
    if key == 'B':
        return min(-max(Db, max(Ub, Fb)), Bb)
    if key == 'F':
        return min(-max(Db, max(Ub, Bb)), Fb)
    if key == 'L':
        Rb, Lb = counters.get('Rb', 0), counters.get('Lb', 0)
        return min(-max(Db, max(Ub, Rb)), Lb)
    if key == 'R':
        Rb, Lb = counters.get('Rb', 0), counters.get('Lb', 0)
        return min(-max(Db, max(Ub, Lb)), Rb)
    return 0


def dollar_direction_state(counters, key):
    vals = [abs(counters.get(k, 0)) for k in ('Ub', 'Db', 'Bb', 'Fb')]
    target = {'U': 'Ub', 'D': 'Db', 'B': 'Bb', 'F': 'Fb'}.get(key)
    if target is None:
        return 0
    if counters.get(target, 0) > 0:
        return min(vals)
    return 0


def state_for_key(key_struct, counters):
    key = key_struct['key']
    if key in ('CK_U', 'CK_D', 'CK_B', 'CK_F', 'CK_L', 'CK_R'):
        letter = key[3]
        if key_struct.get('dollar'):
            return dollar_direction_state(counters, letter)
        if not key_struct.get('tilde'):
            return direction_state(counters, letter)
        return 0
    if key.startswith('CK_') and len(key) == 4 and key[3] in 'abcxyzsdwm':
        letter = key[3]
        return counters.get(letter + 'b', 0)
    raise ValueError('unsupported key in projection: ' + key)


def command_definition_active(definition, counters):
    if definition['stepCount'] != 1:
        raise ValueError('projection only supports single-step definitions')
    step = definition['steps'][0]
    results = []
    for key in step['keys']:
        t = state_for_key(key['flags'] | {'key': key['mappedKey']}, counters)
        if key['flags']['slash']:
            ok = t > 0
        else:
            ok = t == 1
        results.append(ok)
    return any(results) if step['logic'] == 'OR' else all(results)


def command_active(command, counters):
    return any(command_definition_active(d, counters) for d in command['definitions'])


def evaluate_write_conditions(corpus, active_refs, round_state, var59, root_var59):
    writes = {w['varWrite']: w for w in corpus['writeConditions']}
    neg = writes[-1]
    pos = writes[1]
    neg_branch_results = []
    for branch in neg['branches']:
        refs_ok = all(ref in active_refs for ref in branch['commandRefs'])
        gate = branch['roundStateGate']
        gate_ok = (gate is None) or (round_state in gate)
        neg_branch_results.append({'field': branch['field'], 'refsOk': refs_ok,
                                   'roundStateOk': gate_ok, 'ok': refs_ok and gate_ok})
    neg_fires = any(b['ok'] for b in neg_branch_results) and not neg.get('guardBlocks', False)
    after_neg = -1 if neg_fires else var59
    # Positive guard is the two !var(59) terms from triggerall; both read current values.
    guard_ok = after_neg == 0 and root_var59 == 0
    pos_branch_results = []
    for branch in pos['branches']:
        refs_ok = all(ref in active_refs for ref in branch['commandRefs'])
        pos_branch_results.append({'field': branch['field'], 'ok': refs_ok})
    pos_match = any(b['ok'] for b in pos_branch_results)
    pos_fires = guard_ok and pos_match
    final_var = 1 if pos_fires else after_neg
    return {
        'roundState': round_state,
        'var59Before': var59,
        'rootVar59': root_var59,
        'activeCommandRefs': sorted(active_refs, key=lambda x: int(x.split('_')[1])),
        'negativeBranches': neg_branch_results,
        'negativeFires': neg_fires,
        'negativeVarAfter': after_neg,
        'positiveGuardOk': guard_ok,
        'positiveBranches': pos_branch_results,
        'positiveMatchIgnoringGuard': pos_match,
        'positiveFires': pos_fires,
        'var59After': final_var,
    }


def replay(corpus, scenario):
    counters = {'Ub': 0, 'Db': 0, 'Bb': 0, 'Fb': 0, 'Lb': 0, 'Rb': 0, 'Nb': 0,
                'ab': 0, 'bb': 0, 'cb': 0, 'xb': 0, 'yb': 0, 'zb': 0,
                'sb': 0, 'db': 0, 'wb': 0, 'mb': 0}
    warmup = scenario.get('warmupHeldTicks', {})
    for key, count in warmup.items():
        for _ in range(count):
            update_counters(counters, set(key.split('+')) if key else set())
    var59 = scenario.get('initialVar59', 0)
    root_var59 = scenario.get('initialRootVar59', 0)
    rows = []
    for tick in scenario['ticks']:
        held = set(tick.get('held', []))
        update_counters(counters, held)
        active = {c['id'] for c in corpus['referencedCommands'] if command_active(c, counters)}
        result = evaluate_write_conditions(corpus, active, tick.get('roundState', scenario.get('roundState', 0)),
                                           var59, root_var59)
        result['tick'] = tick['tick']
        result['held'] = sorted(held)
        rows.append(result)
        var59 = result['var59After']
    return {'id': scenario['id'], 'description': scenario['description'],
            'initialVar59': scenario.get('initialVar59', 0),
            'initialRootVar59': scenario.get('initialRootVar59', 0),
            'warmupHeldTicks': warmup, 'ticks': rows,
            'finalVar59': var59}


def build_model(corpus, native):
    ref_summary = {
        'referencedNames': len(corpus['referencedCommands']),
        'referencedDefinitions': corpus['summary']['referencedDefinitions'],
        'allSingleStep': corpus['summary']['multiStepDefinitions'] == 0,
        'sameNameMultiDefinitionRefs': [c['id'] for c in corpus['referencedCommands']
                                        if c['sameNameMultiDefinition']],
        'pressDefinitions': corpus['summary']['behaviorCounts'].get('press', 0),
        'holdDefinitions': corpus['summary']['behaviorCounts'].get('hold', 0),
        'dollarDefinitions': corpus['summary']['flagCounts'].get('dollar', 0),
    }

    native_by_list = {k: {c['id']: c for c in native['native'][k]}
                      for k in ('parseCases', 'compatCases', 'stateCases',
                                'singleCases', 'pauseCases', 'listCases')}

    def tick_clock(case_id, group='singleCases'):
        case = native_by_list[group][case_id]
        return [{'tick': r['tick'], 'held': r['held'], 'completeframe': r['cmd']['completeframe'],
                 'curbuftime': r['cmd']['curbuftime']} for r in case['ticks']]

    measured_rules = {
        'singlePressTime1Buf1': {
            'nativeCase': 'single_press_time1_buf1',
            'ticks': tick_clock('single_press_time1_buf1'),
            'rule': 'one completeframe on press tick; curbuftime=1; drops to 0 next tick even while held',
        },
        'singlePressTime15Buf1': {
            'nativeCase': 'single_press_time15_buf1',
            'ticks': tick_clock('single_press_time15_buf1'),
            'rule': 'maxtime=15 does not lengthen the buffered latch of a completed single-step command',
        },
        'singlePressBuf3': {
            'nativeCase': 'single_press_time1_buf3',
            'ticks': tick_clock('single_press_time1_buf3'),
            'rule': 'curbuftime counts 3,2,1,0 on successive unpaused ticks',
        },
        'slashHold': {
            'nativeCase': 'slash_hold_a_buf1',
            'ticks': tick_clock('slash_hold_a_buf1'),
            'rule': 'slash step completes on every held tick (t>0); release tick is inactive',
        },
        'dollarDirectionState': {
            'nativeCase': 'state_dollar_F',
            'ticks': [{'tick': t['tick'], 'held': t['held'], 'state': t['state']}
                      for t in native_by_list['stateCases']['state_dollar_F']['ticks']],
            'rule': ('$ direction ignores conflicts by min(abs(counters)); conflict-entry tick can '
                     'return 1 without a new press of the target direction'),
        },
        'hitpauseBuffered': {
            'nativeCase': 'hitpause_buffered_with_extra',
            'ticks': tick_clock('hitpause_buffered_with_extra', 'pauseCases'),
            'rule': 'hitpause buffer flag true: complete tick stores buftime+extratime=2; timer frozen while hpbuf, then 2->1->0',
        },
        'hitpauseDisabled': {
            'nativeCase': 'hitpause_buffer_disabled',
            'ticks': tick_clock('hitpause_buffer_disabled', 'pauseCases'),
            'rule': 'buffer.hitpause=0 discards caller hpbuf/extratime before matching/decrement',
        },
        'pauseendBuffered': {
            'nativeCase': 'pauseend_buffered_with_extra',
            'ticks': tick_clock('pauseend_buffered_with_extra', 'pauseCases'),
            'rule': 'same freeze/+1 behavior when pausebuf arrives and buffer.pauseend is true',
        },
        'pauseendDisabled': {
            'nativeCase': 'pauseend_buffer_disabled',
            'ticks': tick_clock('pauseend_buffer_disabled', 'pauseCases'),
            'rule': 'buffer.pauseend=0 discards pausebuf/extratime',
        },
        'winMugenExtra': {
            'nativeCase': 'winmugen_extra_frame_plus_hitpause',
            'ticks': tick_clock('winmugen_extra_frame_plus_hitpause', 'pauseCases'),
            'rule': 'extratime=2 (hitpause + WinMugen extra frame) stores buftime+2=3; archive MugenVersion 1.0 excludes winbuf',
        },
        'compatSlashAnd': {
            'nativeCase': 'compat_slash_and_step_buftime5',
            'before': native_by_list['compatCases']['compat_slash_and_step_buftime5']['before'],
            'after': native_by_list['compatCases']['compat_slash_and_step_buftime5']['after'],
            'rule': 'Mugen compat propagates slash to every key of a non-OR step and then forces hold-only buftime to 1',
        },
        'compatSlashOr': {
            'nativeCase': 'compat_slash_or_step_buftime5',
            'after': native_by_list['compatCases']['compat_slash_or_step_buftime5']['after'],
            'rule': 'OR step skips slash propagation; buftime remains 5',
        },
        'multiStepSameTick': {
            'nativeCase': 'dir_to_button_F_a_same_tick',
            'ticks': tick_clock('dir_to_button_F_a_same_tick'),
            'rule': 'dir-to-button loop order is forward, so F and a pressed together complete in one tick',
        },
        'multiStepButtons': {
            'nativeCase': 'buttons_a_b_same_tick',
            'ticks': tick_clock('buttons_a_b_same_tick'),
            'rule': 'button-to-button loop order is reverse; simultaneous a+b does not complete; sequential a then b does',
        },
        'windowSweeps': {},
        'greater': {
            'nativeCases': ['greater_F_then_a_clean', 'greater_F_then_a_plus_b_extra'],
            'ticksClean': tick_clock('greater_F_then_a_clean'),
            'ticksExtra': tick_clock('greater_F_then_a_plus_b_extra'),
            'rule': ('native GreaterCheckFail canceled F,>a on the step-0 completion tick because the recent F '
                     'press is not allowed by step 1; this archive has zero multi-step/> commands'),
        },
        'sameNameVariants': {
            'nativeCases': ['same_name_or_variants'],
            'ticks': native_by_list['listCases']['same_name_or_variants']['ticks'],
            'rule': 'same-name variants form an OR at command lookup; ClearName(shared=true) clears in-progress siblings',
        },
        'sharedTrueFalse': {
            'nativeCases': ['shared_true_variant_cleared', 'shared_false_variant_kept'],
            'sharedTrue': native_by_list['listCases']['shared_true_variant_cleared']['ticks'],
            'sharedFalse': native_by_list['listCases']['shared_false_variant_kept']['ticks'],
            'rule': 'completion of sibling A clears B partial progress when buffer.shared=true, preserves it when false',
        },
    }
    for name, rows in native['native']['windowSweeps'].items():
        accepted = [r['gapNeutralTicks'] for r in rows if r['secondTick']['completeframe']]
        measured_rules['windowSweeps'][name] = {
            'acceptedNeutralGaps': accepted,
            'rejectedFromGap': (max(accepted) + 1) if accepted else 0,
            'formula': 'accepted neutral ticks = min(maxtime, maxsteptime) - 1',
        }

    # Check formula against every native sweep.
    formula_checks = []
    for name, rows in native['native']['windowSweeps'].items():
        accepted = [r['gapNeutralTicks'] for r in rows if r['secondTick']['completeframe']]
        parts = name.split('_')
        maxtime = int(parts[2].replace('time', ''))
        steptime = int(parts[3].replace('step', ''))
        expected = list(range(0, min(maxtime, steptime)))
        formula_checks.append({'sweep': name, 'expected': expected, 'observed': accepted,
                               'ok': expected == accepted})

    scenarios = [
        {
            'id': 'fresh_press_a_round0_negative_preempts_positive',
            'description': 'fresh button a press in roundState 0: C01+C02 and C13 positive branches all active; -1 VarSet runs first',
            'roundState': 0,
            'ticks': [{'tick': 1, 'held': ['a']}, {'tick': 2, 'held': ['a']}, {'tick': 3, 'held': []}],
        },
        {
            'id': 'fresh_press_a_round2_still_negative_via_ungated_pair',
            'description': 'fresh button a press in roundState 2: branch12 gated off, but branches1..11 carry no roundState gate and C01+C02 fire together',
            'roundState': 2,
            'ticks': [{'tick': 1, 'held': ['a']}, {'tick': 2, 'held': ['a']}, {'tick': 3, 'held': []}],
        },
        {
            'id': 'preheld_slash_a_round2_reaches_positive_branch1',
            'description': 'input already held before State 30000 evaluation (counter>1) with roundState 2: C13 slash branch12 blocked; +1 branch1 sees C13 while guard holds',
            'roundState': 2,
            'warmupHeldTicks': {'a': 2},
            'ticks': [{'tick': 1, 'held': ['a']}, {'tick': 2, 'held': ['a']}],
        },
        {
            'id': 'preheld_slash_a_round0_negative_branch12',
            'description': 'same pre-held slash input in roundState 0: negative branch12 is enabled and preempts positive branch1',
            'roundState': 0,
            'warmupHeldTicks': {'a': 2},
            'ticks': [{'tick': 1, 'held': ['a']}],
        },
        {
            'id': 'preheld_slash_a_round2_root_var_truthy_blocks_positive',
            'description': 'positive guard also requires root var(59) falsy; root truthy leaves helper var 0 unwritten',
            'roundState': 2,
            'initialRootVar59': 1,
            'warmupHeldTicks': {'a': 2},
            'ticks': [{'tick': 1, 'held': ['a']}],
        },
        {
            'id': 'dollar_F_conflict_tick_retriggers_pair_round2',
            'description': 'dollar F press then adding opposing B: state_dollar_F returns 1 again on the conflict-entry tick, activating C09 and C02 together',
            'roundState': 2,
            'initialVar59': 0,
            'ticks': [{'tick': 1, 'held': ['F']}, {'tick': 2, 'held': ['F']}, {'tick': 3, 'held': ['F', 'B']}],
        },
        {
            'id': 'dollar_F_conflict_tick_after_negative_latch_stays_negative',
            'description': 'same conflict sequence from helper var 0: tick1 press already latches -1, later ticks cannot flip to +1 because !var(59) guard fails',
            'roundState': 2,
            'ticks': [{'tick': 1, 'held': ['F']}, {'tick': 2, 'held': ['F']}, {'tick': 3, 'held': ['F', 'B']}],
        },
    ]
    replay_rows = [replay(corpus, s) for s in scenarios]

    model = {
        'audit': 'R19N helper30000 CMD semantics model projection',
        'evidenceGrade': MODEL_GRADE,
        'nativeEvidenceGrade': native['evidenceGrade'],
        'nativePin': native['pin'],
        'nativeAnchorTotal': native['anchorTotal'],
        'modelLimits': [
            'No full engine binary or NewKOF BattleCore run.',
            'Only helper-local State 30000 VarSet(-1) then VarSet(+1) evaluation is projected; helper creation, root sync and round reset remain in R19M evidence.',
            'Input feeding is canonical 14 logical booleans into updateInputTime; SOCD, fbFlip, controller remap, analog input and input delay are not modeled.',
            'Single-step definitions only; multi-step and > behavior are measured natively on synthetic patterns because archive-referenced commands contain none.',
            'Pause projections use measured Command.Step flags plus source anchors; hitpause/pause timing from full frame scheduler is not executed.',
        ],
        'archiveStructure': ref_summary,
        'measuredNativeRules': measured_rules,
        'windowFormulaChecks': formula_checks,
        'conditionWiring': {
            'negativeWrite': {
                'line': next(w['line'] for w in corpus['writeConditions'] if w['varWrite'] == -1),
                'gate': 'OR of trigger1..trigger12; each triggerN group is AND of its lines',
                'branches': [{'field': b['field'], 'logic': b['logic'], 'commandRefs': b['commandRefs'],
                              'roundStateGate': b['roundStateGate']}
                             for b in next(w['branches'] for w in corpus['writeConditions'] if w['varWrite'] == -1)],
                'result': 'sets helper-local var(59) = -1 when any branch holds',
            },
            'positiveWrite': {
                'line': next(w['line'] for w in corpus['writeConditions'] if w['varWrite'] == 1),
                'gate': 'triggerall (!var(59) && !root,var(59)) AND OR of trigger1/trigger2/trigger3',
                'branches': [{'field': b['field'], 'logic': b['logic'], 'commandRefs': b['commandRefs']}
                             for b in next(w['branches'] for w in corpus['writeConditions'] if w['varWrite'] == 1)],
                'result': 'sets helper-local var(59) = 1 only if negative write did not set var(59) and root var(59) is falsy',
            },
            'controllerOrder': ['VarSet var(59)=-1', 'VarSet var(59)=1', 'DestroySelf'],
            'observedConsequence': (
                'Because multi-variant cmd_02 covers the same 11 key variants as the paired single-key commands, '
                'a fresh press activates both cmd_02 and its paired cmd_XX on the same tick, so branches1..11 '
                'are reachable without a roundState gate; branch12 is the only negative branch gated to roundState 0/1, '
                'while positive branch1 activates on any cmd_13 slash hold.'),
        },
        'scenarios': replay_rows,
        'crossChecks': {
            'windowFormulaAllOk': all(c['ok'] for c in formula_checks),
            'allReferencedDefinitionsSingleStep': corpus['summary']['multiStepDefinitions'] == 0,
            'noReferencedReleaseOrCharge': (corpus['summary']['flagCounts'].get('tilde', 0) == 0
                                            and corpus['summary']['flagCounts'].get('chargeRequired', 0) == 0),
            'referencedCompatTransformsNoOp': corpus['summary']['compatTransformsChangedDefinitions'] == 0,
        },
    }
    return model


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--corpus', required=True)
    parser.add_argument('--native', required=True)
    parser.add_argument('--out', required=True)
    args = parser.parse_args()
    corpus = json.loads(Path(args.corpus).read_text(encoding='utf-8'))
    native = json.loads(Path(args.native).read_text(encoding='utf-8'))
    model = build_model(corpus, native)
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(model, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(f"wrote {out} scenarios={len(model['scenarios'])} formulaOk={model['crossChecks']['windowFormulaAllOk']}")


if __name__ == '__main__':
    main()
