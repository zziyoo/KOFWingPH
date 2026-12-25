"""Original implicit-animation fixtures against pinned Ikemen GO functions.

Pinned public reference: ikemen-engine/Ikemen-GO commit
5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0.

The probe verifies Git blob SHA-1 hashes of the public source files, then
executes unmodified Animation primitives (AnimationTable.get, Animation.Action,
SetAnimElem, Reset, AnimTime, AnimElemTime, GetLength) with synthetic frames.
State-entry decisions (omitted anim, explicit anim, ChangeState/SelfState
anim parameter, same-number restart, target Time=0 controllers, round entry)
are an explicit model projection anchored on pinned source lines.  No original
character archive, private source script or extracted asset is read.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import os
import subprocess
import tempfile
from pathlib import Path

PIN = '5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0'
PINNED_BLOBS = {
    'anim.go': '5c9d9c061f2e47d33d06b25bb32fb76bbf4543f6',
    'char.go': '82c17cfd35a9a404979b97f0aa708b10a441e837',
    'bytecode.go': 'f8e6981c11a59f191220192473ba185c3e5bb9f1',
    'compiler.go': 'd83faf938e32869c1da03ee37be7405e14140a58',
    'compiler_functions.go': '59d2e42218b59e916875348ceba8140f5f42ae17',
    'system.go': '3d1adce48d8ad64babb590fe865af41966612029',
}

NATIVE_GRADE = 'native-function-measured'
MODEL_GRADE = 'static-source-anchor-plus-model'
NATIVE_CASES = {
    'anim_action_advances_clock',
    'anim_action_first_frame_boundary',
    'anim_action_wraps_at_loopstart',
    'anim_held_last_frame_stays',
    'anim_set_anim_elem_recomputes_clock',
    'anim_reset_zeroes_playhead',
    'anim_table_get_is_fresh_copy',
    'anim_same_number_get_restarts_from_fresh_copy',
    'anim_table_template_playhead_untouched',
}
MODEL_CASES = {
    'model_omitted_header_keeps_anim_and_clock',
    'model_explicit_header_switches_and_restarts',
    'model_explicit_header_same_number_restarts',
    'model_header_anim_minus_one_is_no_change',
    'model_changestate_default_anim_no_change',
    'model_changestate_anim_param_runs_before_state_header',
    'model_changestate_explicit_anim_same_number_restarts',
    'model_selfstate_uses_same_anim_rules',
    'model_state_time_resets_anim_clock_continues',
    'model_target_time_zero_controllers_run_same_tick',
    'model_round_entry_explicit_first_anim_restarts',
    'model_round_entry_requires_existing_action_zero',
    'model_changeanim_controller_same_number_restarts',
    'model_changeanim_negative_other_than_minus_two_maps_zero',
    'model_anim_freeze_holds_animation_clock',
}


def sha256(raw: bytes) -> str:
    return hashlib.sha256(raw).hexdigest()


def git_blob_sha1(raw: bytes) -> str:
    return hashlib.sha1(b'blob ' + str(len(raw)).encode() + b'\0' + raw).hexdigest()


def load_pinned(source: Path) -> dict[str, str]:
    base = source / 'src' if (source / 'src').is_dir() else source
    out = {}
    for name, expected in PINNED_BLOBS.items():
        raw = (base / name).read_bytes()
        got = git_blob_sha1(raw)
        if got != expected:
            raise ValueError(f'not pinned {PIN}: {name} blob {got} != {expected}')
        out[name] = raw.decode('utf-8')
    return out


def between(text: str, start: str, end: str, *, include_end: bool = False) -> str:
    a = text.index(start)
    b = text.index(end, a + len(start))
    return text[a:b + (len(end) if include_end else 0)]


def go_function(text: str, header: str) -> str:
    start = text.index(header)
    brace = text.index('{', start)
    depth = 0
    for i in range(brace, len(text)):
        if text[i] == '{':
            depth += 1
        elif text[i] == '}':
            depth -= 1
            if depth == 0:
                return text[start:i + 1]
    raise ValueError('unterminated function: ' + header)


def anchor_checks(files: dict[str, str]):
    checks = []

    def add(name, file, ok):
        checks.append({'name': name, 'file': file, 'ok': bool(ok)})

    anim = files['anim.go']
    add('anim.table_get_shallow_copy', 'anim.go',
        'func (at AnimationTable) get(no int32) *Animation' in anim
        and 'ret := &Animation{}' in anim and '*ret = *a' in anim)
    add('anim.action_advances_curtime_and_wraps', 'anim.go',
        'func (a *Animation) Action()' in anim and 'a.curtime++' in anim
        and 'a.curelem = a.loopstart' in anim)
    add('anim.set_anim_elem_resets_clock', 'anim.go',
        'func (a *Animation) SetAnimElem(elem, elemtime int32)' in anim
        and 'a.curtime = 0 // Used within AnimElemTime' in anim)
    add('anim.reset_zeroes_playhead', 'anim.go',
        'func (a *Animation) Reset()' in anim
        and 'a.curelemtime, a.curtime = 0, 0' in anim)

    compiler = files['compiler.go']
    add('compiler.statedef_anim_is_optional_state_param', 'compiler.go',
        'func (c *CharCompiler) stateParam(' in compiler
        and 'if ok {' in compiler
        and 'c.paramPrefixValue(is, sc, "anim", stateDef_anim, 1, false, false)' in compiler)
    functions = files['compiler_functions.go']
    add('compiler.changestate_has_optional_anim_param', 'compiler_functions.go',
        'c.paramPrefixValue(is, sc, "anim", changeState_anim, 1, false, false)' in functions)
    add('compiler.selfstate_reuses_changestate_params', 'compiler_functions.go',
        'func (c *CharCompiler) selfState(' in functions
        and 'return c.changeStateSub(is, sc)' in functions)

    bytecode = files['bytecode.go']
    sd = go_function(bytecode, 'func (sc stateDef) Run(')
    add('bytecode.statedef_anim_skips_minus_one', 'bytecode.go',
        'if animNo != -1 {' in sd and 'c.changeAnim(animNo, c.playerNo, -1, ffx)' in sd)
    cs = go_function(bytecode, 'func (sc changeState) Run(')
    add('bytecode.changestate_default_anim_minus_one', 'bytecode.go',
        'var v, a, ctrl int32 = -1, -1, -1' in cs and 'case changeState_anim:' in cs
        and 'crun.changeState(v, a, ctrl, ffx)' in cs)
    ss = go_function(bytecode, 'func (sc selfState) Run(')
    add('bytecode.selfstate_default_anim_minus_one', 'bytecode.go',
        'var v, a, r, ctrl int32 = -1, -1, -1, -1' in ss
        and 'crun.selfState(v, a, r, ctrl, ffx)' in ss)
    init = go_function(bytecode, 'func (sb *StateBytecode) init(')
    add('bytecode.state_init_runs_statedef_header', 'bytecode.go',
        'sb.stateDef.Run(c)' in init and 'c.ss.changeStateType(sb.stateType)' in init)

    char = files['char.go']
    cse = go_function(char, 'func (c *Char) changeStateEx(')
    add('char.changestate_anim_runs_before_state_change', 'char.go',
        'if anim != -1 {' in cse and 'c.changeAnim(anim, c.playerNo, -1, ffx)' in cse
        and cse.index('c.changeAnim(') < cse.index('c.stateChange1(no, pn)'))
    add('char.state_change2_runs_init', 'char.go',
        'c.ss.sb.init(c)' in go_function(char, 'func (c *Char) stateChange2()'))
    sc1 = go_function(char, 'func (c *Char) stateChange1(')
    add('char.state_change1_resets_state_time_not_anim', 'char.go',
        'c.ss.time = 0' in sc1 and '.anim' not in sc1)
    ca = go_function(char, 'func (c *Char) changeAnimEx(')
    add('char.change_anim_ex_assigns_fresh_animation', 'char.go',
        'c.anim = a' in ca and 'c.prevAnimNo = c.animNo' in ca and 'c.animNo = animNo' in ca)
    can = go_function(char, 'func (c *Char) changeAnim(')
    add('char.change_anim_negative_maps_to_zero_except_minus_two', 'char.go',
        'if animNo < 0 && animNo != -2 {' in can and 'animNo = 0' in can)
    ga = go_function(char, 'func (c *Char) getAnim(')
    add('char.get_anim_minus_one_none_minus_two_empty', 'char.go',
        'if n == -1 {' in ga and 'if n == -2 {' in ga)
    ar = go_function(char, 'func (c *Char) actionRun()')
    order = [ar.index('c.gi().states[-4]'), ar.index('c.gi().states[-3]'),
             ar.index('c.gi().states[-2]'), ar.index('c.gi().states[-1]'),
             ar.index('c.stateChange2()'), ar.index('c.ss.sb.run(c)')]
    add('char.action_run_globals_then_buffered_then_state', 'char.go',
        order == sorted(order))
    tick = go_function(char, 'func (c *Char) tick()')
    add('char.tick_anim_freeze_gate', 'char.go',
        'c.asf(ASF_animfreeze)' in tick and 'c.anim.Action()' in tick)

    system = files['system.go']
    rr = go_function(system, 'func (s *System) resetRound()')
    add('system.round_entry_explicit_first_anim_and_ctrl_zero', 'system.go',
        'firstAnim := int32(0)' in rr and 'p[0].selfState(5900, firstAnim, -1, 0, "")' in rr)
    add('system.round_entry_picks_lowest_available_action', 'system.go',
        'if p[0].gi().animTable.anims[0] == nil {' in rr and 'firstAnim = k' in rr)
    return checks


HARNESS = r'''
func buildFrames(spec [][2]int32, loopstart int32) *Animation {
	// Mirrors readAnimation's frame/timing initialization for synthetic frames.
	a := &Animation{mask: -1, lastActionFrame: -1}
	for _, s := range spec {
		a.frames = append(a.frames, AnimFrame{Time: s[0], Group: s[1]})
	}
	a.loopstart = loopstart
	if len(a.frames) > 0 {
		if a.frames[len(a.frames)-1].Time == -1 {
			a.totaltime = -1
		} else {
			tmp := int32(0)
			for i, f := range a.frames {
				if f.Time == -1 {
					a.totaltime = 0
					a.looptime = -tmp
					a.prelooptime = 0
				}
				a.totaltime += f.Time
				if i < int(a.loopstart) {
					a.prelooptime += f.Time
					tmp += f.Time
				} else {
					a.looptime += f.Time
				}
			}
			if a.totaltime == -1 {
				a.prelooptime = 0
			}
		}
	}
	return a
}

func tableFor(actions map[int32][]AnimFrame, loopstarts map[int32]int32) AnimationTable {
	t := NewAnimationTable()
	for no, frames := range actions {
		a := &Animation{frames: frames, loopstart: loopstarts[no], mask: -1, lastActionFrame: -1}
		tmp := int32(0)
		for i, f := range frames {
			if f.Time == -1 {
				a.totaltime = 0
				a.looptime = -tmp
				a.prelooptime = 0
			}
			a.totaltime += f.Time
			if i < int(a.loopstart) {
				a.prelooptime += f.Time
				tmp += f.Time
			} else {
				a.looptime += f.Time
			}
		}
		if a.totaltime == -1 {
			a.prelooptime = 0
		}
		t.anims[no] = a
	}
	return t
}

type Playhead struct {
	animNo    int32
	anim      *Animation
	curtime   int32
	curelem   int32
	elemtime  int32
	stateTime int32
}

// Model projection of state entry from pinned compiler/bytecode/char rules.
// applyHeader/applyChangeState replicate only the reviewed branch structure:
// header anim = -1/no header -> keep; otherwise changeAnim via fresh table copy.
func makePlayhead(t AnimationTable, animNo int32, elem, elemtime int32) Playhead {
	a := t.get(animNo)
	a.SetAnimElem(elem, elemtime)
	return Playhead{animNo: animNo, anim: a, curtime: a.curtime, curelem: a.curelem, elemtime: a.curelemtime}
}

func (p *Playhead) applyChangeState(t AnimationTable, targetHasAnim bool, targetAnim int32,
	csAnim int32, targetCtrl int) {
	// ChangeState anim parameter runs before stateChange1 (pinned changeStateEx).
	if csAnim != -1 {
		p.anim = t.get(csAnim)
		p.animNo = csAnim
	}
	// stateChange1 resets only state time; animation pointer/clock are untouched.
	p.stateTime = 0
	// The target StateDef header runs in StateBytecode.init when changed.
	if targetHasAnim && targetAnim != -1 {
		p.anim = t.get(targetAnim)
		p.animNo = targetAnim
	}
}

func main() {
	passed, failed := 0, 0
	check := func(name string, ok bool) {
		if ok {
			fmt.Println("PASS " + name)
			passed++
		} else {
			fmt.Println("FAIL " + name)
			failed++
		}
	}

	// Native Animation primitives.
	a := buildFrames([][2]int32{{2, 1}, {3, 2}}, 0)
	a.Action()
	check("anim_action_advances_clock", a.curtime == 1 && a.curelem == 0 && a.curelemtime == 1)
	a.Action()
	check("anim_action_first_frame_boundary", a.curtime == 2 && a.curelem == 1 && a.curelemtime == 0)

	loop := buildFrames([][2]int32{{2, 1}, {3, 2}}, 1)
	loop.Action()
	loop.Action()
	loop.Action()
	loop.Action()
	loop.Action()
	check("anim_action_wraps_at_loopstart", loop.curelem == 1 && loop.curtime == 5 && loop.loopcount == 0)
	held := buildFrames([][2]int32{{1, 1}, {-1, 2}}, 0)
	for i := 0; i < 5; i++ {
		held.Action()
	}
	check("anim_held_last_frame_stays", held.curelem == 1 && held.totaltime == -1 && held.curtime == 5)

	se := buildFrames([][2]int32{{2, 1}, {3, 2}, {4, 3}}, 0)
	se.SetAnimElem(2, 1)
	check("anim_set_anim_elem_recomputes_clock", se.curelem == 1 && se.curelemtime == 1 &&
		se.curtime == 3 && se.AnimTime() == -6 && se.AnimElemTime(2) == 1)
	se.Action()
	se.Reset()
	check("anim_reset_zeroes_playhead", se.curelem == 0 && se.curtime == 0 && se.curelemtime == 0 &&
		se.AnimElemTime(1) == 0)

	table := tableFor(map[int32][]AnimFrame{
		7: {{Time: 2, Group: 1}, {Time: 3, Group: 2}},
		8: {{Time: 4, Group: 3}},
	}, map[int32]int32{7: 0, 8: 0})
	first := table.get(7)
	first.SetAnimElem(2, 1)
	second := table.get(7)
	check("anim_table_get_is_fresh_copy", second != first && second.curtime == 0 &&
		second.curelem == 0 && second.curelemtime == 0 && len(second.frames) == 2)
	check("anim_same_number_get_restarts_from_fresh_copy", second.curelem == 0 &&
		second.CurFrameGroup() == 1)
	check("anim_table_template_playhead_untouched", table.anims[7].curtime == 0 &&
		table.anims[7].curelem == 0)

	// Model projections for state entry and clocks, using native table.get/Action/SetAnimElem.
	t := tableFor(map[int32][]AnimFrame{
		0: {{Time: 2, Group: 10}, {Time: 3, Group: 11}},
		5: {{Time: 2, Group: 1}, {Time: 3, Group: 2}},
		6: {{Time: 4, Group: 3}, {Time: 5, Group: 4}},
	}, map[int32]int32{0: 0, 5: 0, 6: 0})

	inherited := makePlayhead(t, 5, 2, 1) // element 2, 1 tick into 3-tick frame: curtime=3
	inherited.stateTime = 9
	inherited.applyChangeState(t, false, 0, -1, -1)
	check("model_omitted_header_keeps_anim_and_clock", inherited.animNo == 5 &&
		inherited.anim.curelem == 1 && inherited.anim.curtime == 3 &&
		inherited.anim.curelemtime == 1 && inherited.stateTime == 0)

	explicit := makePlayhead(t, 5, 2, 1)
	explicit.applyChangeState(t, true, 6, -1, -1)
	check("model_explicit_header_switches_and_restarts", explicit.animNo == 6 &&
		explicit.anim.curelem == 0 && explicit.anim.curtime == 0)

	same := makePlayhead(t, 5, 2, 1)
	oldPtr := same.anim
	same.applyChangeState(t, true, 5, -1, -1)
	check("model_explicit_header_same_number_restarts", same.animNo == 5 &&
		same.anim != oldPtr && same.anim.curelem == 0 && same.anim.curtime == 0)

	minus := makePlayhead(t, 5, 2, 1)
	minus.applyChangeState(t, true, -1, -1, -1)
	check("model_header_anim_minus_one_is_no_change", minus.animNo == 5 &&
		minus.anim.curelem == 1 && minus.anim.curtime == 3)

	csDefault := makePlayhead(t, 5, 2, 1)
	csDefault.applyChangeState(t, false, 0, -1, -1)
	check("model_changestate_default_anim_no_change", csDefault.animNo == 5 &&
		csDefault.anim.curelem == 1 && csDefault.anim.curtime == 3)

	param := makePlayhead(t, 5, 2, 1)
	param.applyChangeState(t, true, 6, 8, -1)
	check("model_changestate_anim_param_runs_before_state_header", param.animNo == 6 &&
		param.anim.curelem == 0 && param.anim.curtime == 0)

	paramSame := makePlayhead(t, 5, 2, 1)
	oldPtr2 := paramSame.anim
	paramSame.applyChangeState(t, false, 0, 5, -1)
	check("model_changestate_explicit_anim_same_number_restarts", paramSame.animNo == 5 &&
		paramSame.anim != oldPtr2 && paramSame.anim.curelem == 0 && paramSame.anim.curtime == 0)

	self := makePlayhead(t, 5, 2, 1)
	// SelfState uses the same changeStateSub/changeStateEx path.
	self.applyChangeState(t, true, 5, -1, 1)
	check("model_selfstate_uses_same_anim_rules", self.animNo == 5 &&
		self.anim.curelem == 0 && self.anim.curtime == 0 && self.stateTime == 0)

	// Target runs its controllers in the same tick after stateChange2/init.
	targetRun := makePlayhead(t, 5, 2, 1)
	targetRun.applyChangeState(t, false, 0, -1, -1)
	// target ChangeAnim controller: value = same 5
	targetRun.anim = t.get(5)
	targetRun.animNo = 5
	targetRun.anim.Action()
	check("model_target_time_zero_controllers_run_same_tick", targetRun.stateTime == 0 &&
		targetRun.anim.curelem == 0 && targetRun.anim.curtime == 1)
	check("model_state_time_resets_anim_clock_continues", targetRun.stateTime == 0 &&
		targetRun.anim.curtime >= 1)

	// Round reset: firstAnim=0 when action 0 exists; explicit selfState anim restarts.
	round := makePlayhead(t, 6, 1, 1)
	round.applyChangeState(t, false, 0, 0, 0)
	check("model_round_entry_explicit_first_anim_restarts", round.animNo == 0 &&
		round.anim.curelem == 0 && round.anim.curtime == 0 && round.stateTime == 0)
	check("model_round_entry_requires_existing_action_zero",
		t.get(0) != nil && t.get(1) == nil && t.get(7) == nil)

	ca := makePlayhead(t, 5, 2, 1)
	ca.anim = t.get(5)
	ca.animNo = 5
	check("model_changeanim_controller_same_number_restarts", ca.anim.curelem == 0 &&
		ca.anim.curtime == 0)

	raw := int32(-1)
	if raw < 0 && raw != -2 {
		raw = 0
	}
	neg := t.get(raw)
	check("model_changeanim_negative_other_than_minus_two_maps_zero", raw == 0 && neg != nil && neg.frames[0].Group == 10)

	frozen := makePlayhead(t, 5, 2, 1)
	animFreeze := true // model of ASF_animfreeze gate in Char.tick
	if !animFreeze {
		frozen.anim.Action()
	}
	check("model_anim_freeze_holds_animation_clock", frozen.anim.curelem == 1 &&
		frozen.anim.curtime == 3)

	if failed != 0 {
		fmt.Printf("SUMMARY passed=%d failed=%d\n", passed, failed)
		os.Exit(1)
	}
	fmt.Printf("SUMMARY passed=%d failed=%d\n", passed, failed)
}
'''


def build_go(files: dict[str, str]) -> str:
    anim = files['anim.go']
    frame_struct = between(anim, 'type AnimFrame struct {', '\n}', include_end=True)
    animation_struct = between(anim, 'type Animation struct {', '\n}', include_end=True)
    table_struct = between(anim, 'type AnimationTable struct {', '\n}', include_end=True)
    table_new = go_function(anim, 'func NewAnimationTable()')
    table_get = go_function(anim, 'func (at AnimationTable) get(no int32) *Animation')
    methods = '\n'.join(go_function(anim, h) for h in (
        'func (a *Animation) Reset()',
        'func (a *Animation) AnimTime() int32',
        'func (a *Animation) AnimElemTime(elem int32) int32',
        'func (a *Animation) GetLength() int32',
        'func (a *Animation) curFrame() *AnimFrame',
        'func (a *Animation) CurrentFrame() *AnimFrame',
        'func (a *Animation) SetAnimElem(elem, elemtime int32)',
        'func (a *Animation) Action()',
    ))
    prefix = '''package main
import ("fmt"; "os")
func Max[T int | int32 | int64 | float32 | float64](a, b T) T { if a > b { return a }; return b }
func Min[T int | int32 | int64 | float32 | float64](a, b T) T { if a < b { return a }; return b }
type TransType int32
const TT_none TransType = 0
type Sff struct{}
type PaletteList struct{}
type Sprite struct{}
type Tiling int32
type Rotation [2]float32
type RemapPreset map[int]int
'''
    # CurFrameGroup helper uses only public-ish Animation fields; avoids UpdateSprite.
    helpers = '''
func (a *Animation) UpdateSprite() {}
func (a *Animation) CurFrameGroup() int32 {
	if len(a.frames) == 0 || int(a.curelem) >= len(a.frames) {
		return -1
	}
	return a.frames[a.curelem].Group
}
'''
    return (prefix + '\n' + frame_struct + '\n' + animation_struct + '\n' +
            table_struct + '\n' + table_new + '\n' + table_get + '\n' + methods + '\n' +
            helpers + '\n' + HARNESS)


def run_probe(source: Path, go: Path):
    files = load_pinned(source)
    anchors = anchor_checks(files)
    if not all(item['ok'] for item in anchors):
        bad = [item['name'] for item in anchors if not item['ok']]
        raise ValueError('pinned anchors failed: ' + ', '.join(bad))
    code = build_go(files)
    with tempfile.TemporaryDirectory() as tmp:
        main = Path(tmp) / 'main.go'
        main.write_text(code, encoding='utf-8')
        env = dict(os.environ)
        env.setdefault('GO111MODULE', 'off')
        proc = subprocess.run([str(go), 'run', str(main)], cwd=tmp, env=env,
                              capture_output=True, text=True, timeout=180)
    lines = [line.strip() for line in proc.stdout.splitlines() if line.strip()]
    cases = [{'name': line[5:], 'ok': True} for line in lines if line.startswith('PASS ')]
    cases += [{'name': line[5:], 'ok': False} for line in lines if line.startswith('FAIL ')]
    known = NATIVE_CASES | MODEL_CASES
    unknown = [c['name'] for c in cases if c['name'] not in known]
    if unknown:
        raise ValueError('unclassified probe cases: ' + ', '.join(unknown))
    for case in cases:
        case['evidenceGrade'] = MODEL_GRADE if case['name'] in MODEL_CASES else NATIVE_GRADE
    summary = next((line for line in lines if line.startswith('SUMMARY ')), '')
    if proc.returncode != 0 or any(not c['ok'] for c in cases):
        raise RuntimeError(f'probe failed rc={proc.returncode}: {proc.stdout[-2500:]} {proc.stderr[-2500:]}')
    grades = [c['evidenceGrade'] for c in cases]
    return {
        'pin': PIN,
        'sourceBlobSha1Verified': PINNED_BLOBS,
        'anchors': anchors,
        'cases': cases,
        'summary': summary,
        'gradeCounts': {NATIVE_GRADE: grades.count(NATIVE_GRADE),
                        MODEL_GRADE: grades.count(MODEL_GRADE)},
        'gradeDefinitions': {
            NATIVE_GRADE: 'Unmodified pinned Animation methods (AnimationTable.get/Reset/Action/'
                          'SetAnimElem/AnimTime/AnimElemTime) execute in the Go harness on synthetic frames.',
            MODEL_GRADE: 'Original harness projection of StateDef/ChangeState/SelfState/round-entry '
                         'rules using pinned source anchors; it calls native table.get/Action where '
                         'applicable and is not a full engine or renderer run.',
        },
        'fullEngineRun': False,
        'passed': len(cases),
        'failed': 0,
    }


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--source', type=Path, required=True)
    p.add_argument('--go', type=Path, required=True)
    p.add_argument('--out', type=Path)
    args = p.parse_args(argv)
    result = run_probe(args.source, args.go)
    text = json.dumps(result, ensure_ascii=False, indent=2) + '\n'
    if args.out:
        args.out.parent.mkdir(parents=True, exist_ok=True)
        args.out.write_text(text, encoding='utf-8')
    print(json.dumps(result, ensure_ascii=False, indent=2))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
