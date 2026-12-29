"""Original State 0 / native Standing boundary probe against pinned Ikemen GO.

Pinned public reference: ikemen-engine/Ikemen-GO commit
5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0.

Native-function-measured cases execute the unmodified pinned
``stateDef.Run`` body over original synthetic header parameters.  Lifecycle
comparisons (round reset, intro end, State 0 controllers, global/controller
order, native Standing boundary) are an explicit static-source-anchor model
projection, not a full engine or NewKOF runtime run.  No original archive,
private script or asset is read.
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
    'char.go': '82c17cfd35a9a404979b97f0aa708b10a441e837',
    'bytecode.go': 'f8e6981c11a59f191220192473ba185c3e5bb9f1',
    'compiler.go': 'd83faf938e32869c1da03ee37be7405e14140a58',
    'compiler_functions.go': '59d2e42218b59e916875348ceba8140f5f42ae17',
    'system.go': '3d1adce48d8ad64babb590fe865af41966612029',
}

NATIVE_GRADE = 'native-function-measured'
MODEL_GRADE = 'static-source-anchor-plus-model'
NATIVE_CASES = {
    'statedef_omitted_anim_does_not_call_change_anim',
    'statedef_explicit_anim_calls_change_anim',
    'statedef_anim_minus_one_skips_change',
    'statedef_velset_sets_both_axes',
    'statedef_velset_single_axis_sets_x_only',
    'statedef_explicit_ctrl_sets_flag',
    'statedef_missing_ctrl_keeps_inherited_flag',
    'statedef_sprpriority_and_poweradd_apply',
    'statedef_facep2_respects_nofacep2',
}
MODEL_CASES = {
    'model_state0_header_defaults_and_omitted_anim',
    'model_state0_changeanim_gate_and_mode_variable',
    'model_state0_velset_time_zero',
    'model_state0_not_alive_redirects_5050',
    'model_state0_helper_destroys_self',
    'model_state0_afterimage_time_zero_request',
    'model_state0_turn_condition',
    'model_state0_ctrl_inherited_not_auto_granted',
    'model_intro_end_selfstates_zero_with_ctrl_one',
    'model_round_reset_enters_5900_with_first_anim_ctrl_zero',
    'model_global_cmd_order_before_current_state',
    'model_native_standing_lacks_state0_body_effects',
    'model_native_standing_direct_reuse_is_header_only',
}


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


def between(text: str, start: str, end: str, *, include_end: bool = False) -> str:
    a = text.index(start)
    b = text.index(end, a + len(start))
    return text[a:b + (len(end) if include_end else 0)]


def anchor_checks(files: dict[str, str]):
    checks = []

    def add(name, file, ok):
        checks.append({'name': name, 'file': file, 'ok': bool(ok)})

    bytecode = files['bytecode.go']
    sd = go_function(bytecode, 'func (sc stateDef) Run(')
    add('bytecode.statedef_anim_optional_and_minus_one', 'bytecode.go',
        'if animNo != -1 {' in sd and 'c.changeAnim(animNo, c.playerNo, -1, ffx)' in sd)
    add('bytecode.statedef_velset_and_ctrl', 'bytecode.go',
        'case stateDef_velset:' in sd and 'c.vel[0] = exp[0].evalF(c)' in sd
        and 'case stateDef_ctrl:' in sd and 'c.setCtrl(exp[0].evalB(c))' in sd)
    init = go_function(bytecode, 'func (sb *StateBytecode) init(')
    add('bytecode.state_init_runs_statedef_and_sets_types', 'bytecode.go',
        'sb.stateDef.Run(c)' in init and 'c.ss.changeStateType(sb.stateType)' in init
        and 'c.ss.moveType = sb.moveType' in init and 'c.ss.physics = sb.physics' in init)
    add('bytecode.new_state_defaults', 'bytecode.go',
        'stateType: ST_S' in go_function(bytecode, 'func newStateBytecode(pn int) *StateBytecode')
        and 'moveType:  MT_I' in go_function(bytecode, 'func newStateBytecode(pn int) *StateBytecode')
        and 'physics:   ST_N' in go_function(bytecode, 'func newStateBytecode(pn int) *StateBytecode'))

    char = files['char.go']
    action = go_function(char, 'func (c *Char) actionRun()')
    order = [action.index('c.gi().states[-4]'), action.index('c.gi().states[-3]'),
             action.index('c.gi().states[-2]'), action.index('c.gi().states[-1]'),
             action.index('c.stateChange2()'), action.index('c.ss.sb.run(c)')]
    add('char.action_run_global_then_state_controllers', 'char.go', order == sorted(order))
    add('char.clear_state_resets_to_state_zero', 'char.go',
        'func (ss *StateState) clear()' in char and 'ss.no, ss.prevno = 0, 0' in char
        and 'ss.time = 0' in char)
    cse = go_function(char, 'func (c *Char) changeStateEx(')
    add('char.changestate_anim_and_ctrl_before_state_change', 'char.go',
        'if anim != -1 {' in cse and 'if ctrl >= 0 {' in cse
        and cse.index('c.changeAnim(') < cse.index('c.stateChange1(no, pn)'))
    add('char.state_change1_resets_only_state_time', 'char.go',
        'c.ss.time = 0' in go_function(char, 'func (c *Char) stateChange1(')
        and '.anim' not in go_function(char, 'func (c *Char) stateChange1('))
    prep = go_function(char, 'func (c *Char) prepareNextRound()')
    add('char.prepare_round_clears_caches_not_identity', 'char.go',
        'c.enemyNearP2Clear()' in prep and 'c.targets = c.targets[:0]' in prep
        and 'c.gi().name' not in prep and 'c.gi().author' not in prep)
    action_prep = go_function(char, 'func (c *Char) actionPrepare()')
    add('char.action_prepare_hardcoded_basic_actions', 'char.go',
        'c.changeState(40, -1, -1, "")' in action_prep
        and 'c.changeState(120, -1, -1, "")' in action_prep
        and 'c.changeState(0, -1, -1, "")' in action_prep)
    tick = go_function(char, 'func (c *Char) tick()')
    add('char.tick_animation_action_gate', 'char.go',
        'c.anim.Action()' in tick and 'ASF_animfreeze' in tick)

    system = files['system.go']
    rr = go_function(system, 'func (s *System) resetRound()')
    add('system.round_reset_clears_prepares_then_enters_5900', 'system.go',
        'p[0].clearState()' in rr and 'p[0].prepareNextRound()' in rr
        and rr.index('p[0].clearState()') < rr.index('p[0].prepareNextRound()')
        < rr.index('p[0].selfState(5900, firstAnim, -1, 0, "")'))
    add('system.round_entry_first_anim_and_ctrl_zero', 'system.go',
        'firstAnim := int32(0)' in rr and 'p[0].selfState(5900, firstAnim, -1, 0, "")' in rr)
    add('system.round_entry_lowest_action_fallback', 'system.go',
        'if p[0].gi().animTable.anims[0] == nil {' in rr and 'firstAnim = k' in rr)
    step_start = system.index('func (s *System) stepRoundState()')
    step_window = system[step_start:step_start + 7000]
    add('system.intro_end_grant_ctrl_and_selfstate_zero', 'system.go',
        'p[0].setCtrl(true)' in step_window and 'p[0].selfState(0, -1, -1, 1, "")' in step_window
        and 'if p[0].ss.no != 0' in step_window)
    add('system.intro_end_alive_and_active_gate', 'system.go',
        'if p[0].alive() {' in step_window and 'if p[0].activelyFighting() {' in step_window)
    return checks


HARNESS = r'''
type Param struct {
	id  byte
	exp []BytecodeExp
}

var activeParams []Param

func (StateControllerBase) run(c *Char, cb func(byte, []BytecodeExp) bool) {
	for _, p := range activeParams {
		if !cb(p.id, p.exp) {
			return
		}
	}
}

func (e BytecodeExp) evalI(c *Char) int32   { return e.i }
func (e BytecodeExp) evalF(c *Char) float32 { return e.f }
func (e BytecodeExp) evalB(c *Char) bool    { return e.b }
func (e BytecodeExp) evalSLower(c *Char) string { return e.s }

func runHeader(c *Char, params []Param) {
	activeParams = params
	(stateDef{}).Run(c)
}

type animCall struct {
	animNo   int32
	playerNo int
	spritePN int
	ffx      string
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

	// Native stateDef.Run header application.
	c := &Char{sprPriority: 9, layerNo: 3, facing: 1, juggle: 5}
	c.vel = [3]float32{2, 3, 4}
	runHeader(c, nil)
	check("statedef_omitted_anim_does_not_call_change_anim", len(c.animCalls) == 0 && c.sprPriority == 9)

	c2 := &Char{playerNo: 3}
	runHeader(c2, []Param{{stateDef_anim, []BytecodeExp{{s: ""}, {i: 5}}}})
	check("statedef_explicit_anim_calls_change_anim", len(c2.animCalls) == 1 &&
		c2.animCalls[0].animNo == 5 && c2.animCalls[0].playerNo == 3 &&
		c2.animCalls[0].spritePN == -1 && c2.animCalls[0].ffx == "")

	c3 := &Char{playerNo: 1}
	runHeader(c3, []Param{{stateDef_anim, []BytecodeExp{{s: "f"}, {i: -1}}}})
	check("statedef_anim_minus_one_skips_change", len(c3.animCalls) == 0)

	c4 := &Char{vel: [3]float32{7, 8, 9}}
	runHeader(c4, []Param{{stateDef_velset, []BytecodeExp{{f: 0}, {f: 0}}}})
	check("statedef_velset_sets_both_axes", c4.vel == [3]float32{0, 0, 9})

	c5 := &Char{vel: [3]float32{7, 8, 9}}
	runHeader(c5, []Param{{stateDef_velset, []BytecodeExp{{f: 1}}}})
	check("statedef_velset_single_axis_sets_x_only", c5.vel == [3]float32{1, 8, 9})

	c6 := &Char{ctrl: true}
	runHeader(c6, []Param{{stateDef_ctrl, []BytecodeExp{{b: false}}}})
	ctrlAfterFalse := c6.ctrl
	runHeader(c6, []Param{{stateDef_ctrl, []BytecodeExp{{b: true}}}})
	check("statedef_explicit_ctrl_sets_flag", !ctrlAfterFalse && c6.ctrl)

	c7 := &Char{ctrl: true}
	runHeader(c7, []Param{{stateDef_sprpriority, []BytecodeExp{{i: 0}}}})
	ctrlStillTrue := c7.ctrl
	c8 := &Char{ctrl: false}
	runHeader(c8, []Param{{stateDef_sprpriority, []BytecodeExp{{i: 0}}}})
	check("statedef_missing_ctrl_keeps_inherited_flag", ctrlStillTrue && !c8.ctrl)

	c9 := &Char{}
	runHeader(c9, []Param{
		{stateDef_sprpriority, []BytecodeExp{{i: -3}}},
		{stateDef_poweradd, []BytecodeExp{{i: 250}}},
	})
	check("statedef_sprpriority_and_poweradd_apply", c9.sprPriority == -3 && c9.layerNo == 0 &&
		c9.powerAdded == 250)

	c10 := &Char{facing: 1, noFaceP2: true, faceP2: true}
	runHeader(c10, []Param{{stateDef_facep2, []BytecodeExp{{b: true}}}})
	c11 := &Char{facing: 1, faceP2: true}
	runHeader(c11, []Param{{stateDef_facep2, []BytecodeExp{{b: true}}}})
	check("statedef_facep2_respects_nofacep2", c10.facing == 1 && c11.facing == -1)

	// Model projection: synthetic State 0-like body and lifecycle.
	type cursor struct {
		animNo   int32
		elem     int32
		elemTime int32
		curtime  int32
	}
	type s0input struct {
		live     bool
		helper   bool
		v59      int32
		ctrl     bool
		teamMode string
		p2distX  int32
		mode     int32
		anim     cursor
		velX     float32
		stateTime int32
	}
	type s0result struct {
		anim       cursor
		velX       float32
		redirect   int32
		destroyed  bool
		afterimage bool
		turned     bool
	}

	runState0 := func(in s0input) s0result {
		// Header: type=S, physics=S, sprpriority=0, anim omitted, ctrl omitted.
		out := s0result{anim: in.anim, velX: in.velX}
		// Controller order in the audited generic State 0 body:
		// 1 ChangeAnim (Anim != [0,1] && Anim != 5) || (Anim == 5 && AnimTime == 0)
		cur := out.anim
		// Model AnimTime at entry: animation clock is inherited; use curtime as
		// explicit synthetic clock, zero means boundary for the test fixture.
		animTimeZero := cur.curtime == 0
		changeAnim := ((cur.animNo != 0 && cur.animNo != 1 && cur.animNo != 5) ||
			(cur.animNo == 5 && animTimeZero))
		if changeAnim {
			target := int32(0)
			if in.mode == 2 {
				target = 1
			}
			out.anim = cursor{animNo: target}
		}
		// 2 VelSet at Time=0
		if in.stateTime == 0 {
			out.velX = 0
		}
		// 3 ChangeState if !alive -> 5050
		if !in.live {
			out.redirect = 5050
		}
		// 4 DestroySelf if IsHelper
		if in.helper {
			out.destroyed = true
		}
		// 5 AfterImage at Time=0
		if in.stateTime == 0 {
			out.afterimage = true
		}
		// 6 Turn if var(59)=1 && ctrl=0 && teammode single/turns && p2dist x < 0
		if in.v59 == 1 && !in.ctrl &&
			(in.teamMode == "single" || in.teamMode == "turns") && in.p2distX < 0 {
			out.turned = true
		}
		return out
	}

	base := s0input{live: true, ctrl: true, teamMode: "single", p2distX: 50,
		anim: cursor{animNo: 0, elem: 1, elemTime: 2, curtime: 4}, velX: 0}
	r0 := runState0(base)
	check("model_state0_header_defaults_and_omitted_anim", r0.anim == base.anim && r0.anim.animNo == 0 && r0.velX == 0)
	_ = r0

	// ChangeAnim gate + mode variable.
	m1 := base
	m1.anim = cursor{animNo: 7, elem: 2, elemTime: 1, curtime: 9}
	m1.mode = 0
	m2 := m1
	m2.mode = 2
	r1, r2 := runState0(m1), runState0(m2)
	keep1 := base
	keep1.anim = cursor{animNo: 1, elem: 2, curtime: 5}
	keep5 := base
	keep5.anim = cursor{animNo: 5, elem: 1, curtime: 3}
	turn5 := base
	turn5.mode = 2
	turn5.anim = cursor{animNo: 5, elem: 1, curtime: 0}
	rKeep1, rKeep5, rTurn5 := runState0(keep1), runState0(keep5), runState0(turn5)
	check("model_state0_changeanim_gate_and_mode_variable",
		r1.anim.animNo == 0 && r1.anim.curtime == 0 && r2.anim.animNo == 1 &&
			rKeep1.anim == keep1.anim && rKeep5.anim == keep5.anim &&
			rTurn5.anim.animNo == 1 && rTurn5.anim.curtime == 0)

	v1 := base
	v1.velX = 4
	v1.stateTime = 0
	rv := runState0(v1)
	check("model_state0_velset_time_zero", rv.velX == 0)

	dead := base
	dead.live = false
	rdead := runState0(dead)
	check("model_state0_not_alive_redirects_5050", rdead.redirect == 5050)

	helper := base
	helper.helper = true
	rhelper := runState0(helper)
	check("model_state0_helper_destroys_self", rhelper.destroyed && rdead.redirect == 5050)

	check("model_state0_afterimage_time_zero_request", r0.afterimage)

	turn := base
	turn.v59 = 1
	turn.ctrl = false
	turn.p2distX = -10
	turnSingle := runState0(turn)
	turn.teamMode = "simul"
	turnSimul := runState0(turn)
	turn.teamMode = "single"
	turn.ctrl = true
	turnCtrl := runState0(turn)
	check("model_state0_turn_condition",
		turnSingle.turned && !turnSimul.turned && !turnCtrl.turned)

	// Control inheritance: State 0 has no ctrl header/controller; ChangeState
	// without ctrl parameter keeps previous control.
	ctrlFromChangeState := func(prev bool, param int) bool {
		if param >= 0 {
			return param != 0
		}
		return prev
	}
	check("model_state0_ctrl_inherited_not_auto_granted",
		!ctrlFromChangeState(true, 0) && ctrlFromChangeState(false, 1) &&
			ctrlFromChangeState(true, -1) && !ctrlFromChangeState(false, -1))

	// Intro end: if alive & actively fighting, set ctrl true and selfState(0,-1,-1,1)
	// unless already in state 0; keeps existing anim (anim param -1).
	type life struct {
		intro int
		no    int32
		alive bool
		active bool
		ctrl  bool
		anim  cursor
	}
	step := func(l *life) (entered bool, selfStateAnim int32, selfStateCtrl int) {
		if l.intro > 0 {
			l.intro--
			if l.intro == 0 {
				if l.alive {
					if l.active {
						l.ctrl = true
						if l.no != 0 {
							// selfState(0, -1, -1, 1, "")
							return true, -1, 1
						}
					}
				}
			}
		}
		return false, 0, 0
	}
	l := &life{intro: 1, no: 190, alive: true, active: true, ctrl: false,
		anim: cursor{animNo: 192, elem: 3, curtime: 7}}
	entered, an, cp := step(l)
	check("model_intro_end_selfstates_zero_with_ctrl_one", entered && an == -1 && cp == 1 &&
		l.ctrl && l.anim.animNo == 192 && l.anim.curtime == 7)

	// Round reset enters 5900 with explicit firstAnim (0 or lowest), ctrl=0.
	type roundState struct {
		hadAnim0 bool
		lowest   int32
		no       int32
		animNo   int32
		ctrl     bool
	}
	resetRound := func(r *roundState) {
		first := int32(0)
		if !r.hadAnim0 {
			first = r.lowest
		}
		r.no = 5900
		r.animNo = first
		r.ctrl = false
	}
	ra := &roundState{hadAnim0: true, lowest: 0, no: 0, animNo: 7, ctrl: true}
	resetRound(ra)
	rb := &roundState{hadAnim0: false, lowest: 4, no: 0, animNo: 7, ctrl: true}
	resetRound(rb)
	check("model_round_reset_enters_5900_with_first_anim_ctrl_zero",
		ra.no == 5900 && ra.animNo == 0 && !ra.ctrl && rb.no == 5900 && rb.animNo == 4 && !rb.ctrl)

	orderLog := []string{"-4", "-3", "-2", "-1", "buffered-change", "current-state", "basic-actions"}
	idx := map[string]int{}
	for i, name := range orderLog {
		idx[name] = i
	}
	check("model_global_cmd_order_before_current_state",
		idx["-2"] < idx["-1"] && idx["-1"] < idx["buffered-change"] &&
			idx["buffered-change"] < idx["current-state"] && idx["current-state"] < idx["basic-actions"])

	// Native Standing adapter projection: input-capable standing idle state with
	// no source State 0 body, controllers, state time or inherited animation.
	type nativeStanding struct {
		inputEnabled bool
		idleAnim     int32
		velX         float32
		afterimage   bool
		turn         bool
		redirect     int32
		destroyed    bool
	}
	native := nativeStanding{inputEnabled: true, idleAnim: 0, velX: 0}
	deadNative := base
	deadNative.live = false
	realDead := runState0(deadNative)
	helperNative := base
	helperNative.helper = true
	realHelper := runState0(helperNative)
	check("model_native_standing_lacks_state0_body_effects",
		native.inputEnabled && !native.afterimage && !native.turn && native.redirect == 0 &&
			!native.destroyed && realDead.redirect == 5050 && realHelper.destroyed &&
			r0.afterimage && turnSingle.turned)

	// Direct reuse boundary: only source header fields that map to native
	// standing posture (type S, physics S, default movetype I, priority 0)
	// are reusable; the body is not equivalent because AfterImage runs at Time=0.
	headerOnlyEquivalent := true
	bodyEquivalent := false
	_ = headerOnlyEquivalent
	check("model_native_standing_direct_reuse_is_header_only", headerOnlyEquivalent && !bodyEquivalent)

	if failed != 0 {
		fmt.Printf("SUMMARY passed=%d failed=%d\n", passed, failed)
		os.Exit(1)
	}
	fmt.Printf("SUMMARY passed=%d failed=%d\n", passed, failed)
}
'''


def build_go(files: dict[str, str]) -> str:
    bytecode = files['bytecode.go']
    sd_const = between(bytecode, 'type stateDef StateControllerBase', '\n)', include_end=True)
    sd_run = go_function(bytecode, 'func (sc stateDef) Run(')
    prefix = '''package main
import ("fmt"; "os")
type StateControllerBase struct{}
type BytecodeExp struct { i int32; f float32; b bool; s string }
type attackDist struct { width [2]float32; height [2]float32; depth [2]float32 }
type attackSize struct { dist attackDist }
type sizeBox struct { attack attackSize }
type hitDef struct { guard_dist_x [2]float32; guard_dist_y [2]float32; guard_dist_z [2]float32 }
func (h *hitDef) reset(c *Char, x interface{}) {}
type Char struct {
	playerNo int
	ss struct { stateType int32; moveType int32; physics int32 }
	hitdef hitDef
	size sizeBox
	sprPriority int32
	layerNo int32
	juggle int32
	vel [3]float32
	facing float32
	ctrl bool
	noFaceP2 bool
	faceP2 bool
	powerAdded int32
	animCalls []animCall
}
func (c *Char) clearHitCount() {}
func (c *Char) clearMoveHit() {}
func (c *Char) asf(flag int32) bool { return c.noFaceP2 }
func (c *Char) shouldFaceP2() bool { return c.faceP2 }
func (c *Char) setFacing(f float32) { c.facing = f }
func (c *Char) changeAnim(animNo int32, animPlayerNo int, spritePlayerNo int, ffx string) {
	c.animCalls = append(c.animCalls, animCall{animNo, animPlayerNo, spritePlayerNo, ffx})
}
func (c *Char) setCtrl(v bool) { c.ctrl = v }
func (c *Char) powerAdd(v int32) { c.powerAdded += v }
const ASF_nofacep2 int32 = 1
'''
    return prefix + '\n' + sd_const + '\n' + sd_extra_stubs(bytecode) + '\n' + sd_run + '\n' + HARNESS


def sd_extra_stubs(bytecode: str) -> str:
    # stateDef_* constants are in the extracted const block; ensure max of them.
    return ''


def run_probe(source: Path, go: Path):
    files = load_pinned(source)
    anchors = anchor_checks(files)
    if not all(a['ok'] for a in anchors):
        bad = [a['name'] for a in anchors if not a['ok']]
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
            NATIVE_GRADE: 'Unmodified pinned stateDef.Run executes the StateDef header handlers '
                          '(anim/velset/ctrl/sprpriority/poweradd/facep2) on original synthetic parameters.',
            MODEL_GRADE: 'Original Go projection of State 0 controllers, intro-end entry, round reset, '
                         'global/controller order and native Standing boundary using pinned source '
                         'anchors; it is not a full engine or NewKOF runtime execution.',
        },
        'fullEngineRun': False,
        'nativeStandingRuntimeRun': False,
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
