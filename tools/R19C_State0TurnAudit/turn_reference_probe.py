"""State 0 Turn timing and predicate probe against pinned Ikemen GO.

Pinned public reference: ikemen-engine/Ikemen-GO commit
5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0.

Two evidence tiers are kept separate:
- ``native-function-measured``: unmodified pinned Go bodies (Char.ctrl,
  Char.rdDistX/distX, Char.rdDistZ/distZ, Char.shouldFaceP2, Char.autoTurn,
  Char.setFacing, BytecodeExp.lt with pinned BytecodeValue conversion methods,
  and turn.Run) executed in a minimal authored host.
- ``static-source-anchor-plus-model``: tick scheduling model for commandUpdate
  autoTurn -> current-state controllers (explicit Turn) -> changeStateEx
  autoTurn -> round FIGHT entry, with pinned source anchors verified.

No full engine, Godot or NewKOF runtime is executed; no original archive or
asset is read by this probe.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import os
import subprocess
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]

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
    i = brace
    in_line = False
    in_block = False
    quote = None
    while i < len(text):
        ch = text[i]
        nxt = text[i + 1] if i + 1 < len(text) else ''
        if in_line:
            if ch == '\n':
                in_line = False
        elif in_block:
            if ch == '*' and nxt == '/':
                in_block = False
                i += 1
        elif quote:
            if quote == '`':
                if ch == '`':
                    quote = None
            elif ch == '\\':
                i += 1
            elif ch == quote:
                quote = None
        elif ch == '/' and nxt == '/':
            in_line = True
            i += 1
        elif ch == '/' and nxt == '*':
            in_block = True
            i += 1
        elif ch in ('"', "'", '`'):
            quote = ch
        elif ch == '{':
            depth += 1
        elif ch == '}':
            depth -= 1
            if depth == 0:
                return text[start:i + 1]
        i += 1
    raise ValueError('unterminated function: ' + header)


def anchor_checks(files: dict[str, str]):
    checks = []

    def add(name, file, ok):
        checks.append({'name': name, 'file': file, 'ok': bool(ok)})

    char = files['char.go']
    bytecode = files['bytecode.go']
    compiler = files['compiler.go']
    system = files['system.go']
    add('char.ctrl_flag_and_status_exclusions', 'char.go',
        'return c.scf(SCF_ctrl) && !c.scf(SCF_standby) &&' in
        go_function(char, 'func (c *Char) ctrl() bool') and
        '!c.scf(SCF_dizzy) && !c.scf(SCF_guardbreak)' in char)
    add('char.set_ctrl_sets_raw_flag', 'char.go',
        'c.setSCF(SCF_ctrl)' in go_function(char, 'func (c *Char) setCtrl(') and
        'c.unsetSCF(SCF_ctrl)' in go_function(char, 'func (c *Char) setCtrl('))
    add('char.rd_dist_x_nil_undefined_and_facing', 'char.go',
        'return BytecodeUndefined()' in go_function(char, 'func (c *Char) rdDistX(') and
        'dist := c.facing * c.distX(rd, oc)' in go_function(char, 'func (c *Char) rdDistX(') and
        'dist = float32(int32(dist))' in go_function(char, 'func (c *Char) rdDistX('))
    add('char.dist_x_offset_and_epsilon_zero', 'char.go',
        'dist := (opos - cpos) / oc.localscl' in go_function(char, 'func (c *Char) distX(') and
        'if Abs(dist) < 0.0001 {' in go_function(char, 'func (c *Char) distX('))
    add('char.should_face_p2_backup_z_and_noturntarget', 'char.go',
        'e = sys.playerID(c.p2EnemyBackup)' in char and
        '!e.asf(ASF_noturntarget)' in char and
        'if sys.zEnabled() {' in char and
        'c.rdDistZ(e, c).ToF() < 0' in char)
    add('char.auto_turn_guards_anim_and_flip', 'char.go',
        'if c.helperIndex == 0 && !c.asf(ASF_noautoturn) && sys.stage.autoturn && c.shouldFaceP2()' in char and
        'c.changeAnim(5, c.playerNo, -1, "")' in char and
        'c.changeAnim(6, c.playerNo, -1, "")' in char and
        'c.setFacing(-c.facing)' in char)
    add('char.set_facing_flips_facing_and_vel_x', 'char.go',
        'c.facing *= -1' in go_function(char, 'func (c *Char) setFacing(') and
        'c.vel[0] *= -1' in go_function(char, 'func (c *Char) setFacing('))
    add('char.command_update_auto_turn_before_action_prepare', 'char.go',
        'func (cl *CharList) commandUpdate() {' in char and
        'if act && c.helperIndex == 0 && (c.scf(SCF_ctrl) || sys.roundState() > 2) &&' in char and
        'c.ss.no == 0 || c.ss.no == 11 || c.ss.no == 20 ||' in char and
        'c.autoTurn()' in char and
        'cl.commandUpdate()' in go_function(char, 'func (cl *CharList) action()'))
    add('char.change_state_ex_auto_turn_guard_before_anim_and_ctrl', 'char.go',
        'if c.minus <= 0 && c.scf(SCF_ctrl) && sys.roundState() <= 2 && c.stWgi().ikemenver[0] == 0 && c.stWgi().ikemenver[1] == 0 &&' in char and
        '(c.ss.stateType == ST_S || c.ss.stateType == ST_C) && !c.asf(ASF_nofacep2)' in char)
    cse = go_function(char, 'func (c *Char) changeStateEx(')
    add('char.change_state_ex_autoturn_precedes_state_change', 'char.go',
        cse.index('c.autoTurn()') < cse.index('if anim != -1 {') <
        cse.index('if ctrl >= 0 {') < cse.index('c.stateChange1(no, pn)'))
    add('char.state_change1_sets_state_no_and_time', 'char.go',
        'c.ss.prevno = c.ss.no' in char and 'c.ss.no = Max(0, no)' in char and
        'c.ss.time = 0' in char and 'c.stchtmp = true' in char)
    add('char.action_run_minus_order_and_control_phase', 'char.go',
        'c.minus = 0' in go_function(char, 'func (c *Char) actionRun()') and
        'c.ss.sb.run(c)' in go_function(char, 'func (c *Char) actionRun()') and
        'c.minus = 1' in go_function(char, 'func (c *Char) actionRun()'))
    add('char.rounds_existed_and_5900_range_defaults', 'char.go',
        'func (c *Char) roundsExisted() int32' in char and
        'return sys.roundsExisted[c.playerNo&1]' in char)

    add('bytecode.ctrl_trigger_uses_ctrl_method', 'bytecode.go',
        'case OC_ctrl:' in bytecode and 'sys.bcStack.PushB(c.ctrl())' in bytecode)
    add('bytecode.team_mode_trigger_sides_slot_and_minus_one', 'bytecode.go',
        'case OC_teammode:' in bytecode and
        'if c.teamside == -1 {' in bytecode and
        'TM_Single == TeamMode(be[i])' in bytecode and
        'sys.tmode[c.playerNo&1] == TeamMode(be[i])' in bytecode)
    add('bytecode.p2dist_x_uses_p2_and_rd_dist_x', 'bytecode.go',
        'case OC_ex_p2dist_x:' in bytecode and
        'sys.bcStack.Push(c.rdDistX(c.p2(), oc))' in bytecode)
    add('bytecode.lt_numeric_branch_undefined_to_zero', 'bytecode.go',
        'func (BytecodeExp) lt(v1 *BytecodeValue, v2 BytecodeValue)' in bytecode and
        'ValueType(Min(int32(v1.vtype), int32(v2.vtype))) == VT_Float' in bytecode and
        'v1.ToI() < v2.ToI()' in bytecode and
        'return 0' in go_function(bytecode, 'func (bv BytecodeValue) ToF() float32') and
        'return 0' in go_function(bytecode, 'func (bv BytecodeValue) ToI() int32'))
    add('bytecode.turn_controller_flips_redirected_facing', 'bytecode.go',
        'crun := getRedirectedChar(c, StateControllerBase(sc), turn_redirectid, "Turn")' in bytecode and
        'crun.setFacing(-crun.facing)' in bytecode)
    add('bytecode.var_range_set_default_zero_to_59', 'bytecode.go',
        'last := int32(59)' in go_function(bytecode, 'func (sc varRangeSet) Run(') and
        'first := int32(0)' in go_function(bytecode, 'func (sc varRangeSet) Run('))
    add('compiler.trigger_same_number_and_and_numbered_or', 'compiler.go',
        'trigger[tidx] = append(trigger[tidx], be)' in compiler and
        'OC_jnz8' in compiler and 'OC_jz8' in compiler and
        'if isAll {' in compiler)
    add('compiler.team_mode_values', 'compiler.go',
        'case "teammode":' in compiler and 'case "single":' in compiler and
        'TM_Single' in compiler and 'case "turns":' in compiler and 'TM_Turns' in compiler)
    add('compiler_functions.turn_only_redirect_param', 'compiler_functions.go',
        'func (c *CharCompiler) turn(' in files['compiler_functions.go'] and
        'turn_redirectid' in go_function(files['compiler_functions.go'], 'func (c *CharCompiler) turn(') and
        'sc.add(turn_, nil)' in files['compiler_functions.go'])
    add('system.round_state_fight_mapping', 'system.go',
        'func (s *System) roundState() int32' in system and
        'case sys.intro == 0 || sys.finishType == FT_NotYet:' in system and
        'return 2' in go_function(system, 'func (s *System) roundState() int32'))
    add('system.fight_entry_grants_ctrl_and_selfstates_zero', 'system.go',
        'p[0].setCtrl(true)' in go_function(system, 'func (s *System) stepRoundState()') and
        'p[0].selfState(0, -1, -1, 1, "")' in go_function(system, 'func (s *System) stepRoundState()'))
    add('system.round_reset_enters_5900_ctrl_zero', 'system.go',
        'p[0].selfState(5900, firstAnim, -1, 0, "")' in go_function(system, 'func (s *System) resetRound()'))
    add('system.next_round_increments_rounds_existed_before_reset', 'system.go',
        's.roundsExisted[i]++' in system and
        system.index('s.roundsExisted[i]++') < system.index('s.resetRound()', system.index('func (s *System) runNextRound()')))
    return checks


GO_HOST = r'''package main

import (
	"encoding/json"
	"fmt"
	"math"
)

func Abs(f float32) float32 { if f < 0 { return -f }; return f }
func Min(a, b int32) int32 { if a < b { return a }; return b }
func Btoi(b bool) int32 { if b { return 1 }; return 0 }

type ValueType int
const (
	VT_None ValueType = iota
	VT_Float
	VT_Int
	VT_Bool
	VT_String
	VT_Undefined
)
type BytecodeValue struct { vtype ValueType; value float64 }
type BytecodeExp []byte

type SystemCharFlag uint32
const (
	SCF_ctrl SystemCharFlag = 1 << iota
	SCF_standby
	SCF_dizzy
	SCF_guardbreak
)
type AssertSpecialFlag uint64
const (
	ASF_noautoturn AssertSpecialFlag = 1 << iota
	ASF_noturntarget
	ASF_nofacep2
)
type StateType int
const (
	ST_S StateType = iota
	ST_C
	ST_A
	ST_L
)
type StateState struct { stateType StateType; no int32; time int32; prevno int32 }
type CharGlobalInfo struct { ikemenver [3]uint16; mugenver [2]uint16 }
type Char struct {
	flags uint32
	asfFlags uint64
	helperIndex int
	playerNo int
	id int32
	facing float32
	vel [3]float32
	pos [3]float32
	localscl float32
	bindToId int32
	bindPos [2]float32
	bindPosAdd [2]float32
	bindFacing float32
	animNo int32
	ss StateState
	info *CharGlobalInfo
	animCalls []int32
	p2EnemyBackup int32
}
type StageHost struct { autoturn bool }
type System struct {
	stage StageHost
	zOn bool
	p2 *Char
	ids map[int32]*Char
}
var sys System

func (s *System) zEnabled() bool { return s.zOn }
func (s *System) playerID(id int32) *Char { if s.ids == nil { return nil }; return s.ids[id] }
func (c *Char) p2() *Char { return sys.p2 }
func (c *Char) stWgi() *CharGlobalInfo { if c.info == nil { return &CharGlobalInfo{} }; return c.info }
func (c *Char) scf(f SystemCharFlag) bool { return c.flags & uint32(f) != 0 }
func (c *Char) asf(f AssertSpecialFlag) bool { return c.asfFlags & uint64(f) != 0 }
func (c *Char) changeAnim(animNo int32, pn int, sprite int, ffx string) {
	c.animNo = animNo
	c.animCalls = append(c.animCalls, animNo)
}

type StateControllerBase []struct { id byte; exp []BytecodeExp }
func (scb StateControllerBase) run(c *Char, visit func(paramID byte, exp []BytecodeExp) bool) {
	for _, p := range scb {
		if !visit(p.id, p.exp) { break }
	}
}
type turn StateControllerBase
const (
	turn_ byte = iota
	turn_redirectid
)
func getRedirectedChar(c *Char, sc StateControllerBase, redirectID byte, scname string) *Char { return c }
'''

GO_EXTRACT = {
    'char.go': [
        'func (c *Char) ctrl() bool',
        'func (c *Char) setFacing(f float32)',
        'func (c *Char) rdDistX(rd *Char, oc *Char) BytecodeValue',
        'func (c *Char) distX(opp *Char, oc *Char) float32',
        'func (c *Char) rdDistZ(rd *Char, oc *Char) BytecodeValue',
        'func (c *Char) distZ(opp *Char, oc *Char) float32',
        'func (c *Char) shouldFaceP2() bool',
        'func (c *Char) autoTurn()',
    ],
    'bytecode.go': [
        'func (bv BytecodeValue) IsUndefined() bool',
        'func (bv BytecodeValue) ToF() float32',
        'func (bv BytecodeValue) ToI() int32',
        'func (bv BytecodeValue) ToB() bool',
        'func (bv *BytecodeValue) SetB(b bool)',
        'func BytecodeUndefined() BytecodeValue',
        'func BytecodeFloat(f float32) BytecodeValue',
        'func BytecodeInt(i int32) BytecodeValue',
        'func (BytecodeExp) lt(v1 *BytecodeValue, v2 BytecodeValue)',
        'func (sc turn) Run(c *Char, _ []int32) bool',
    ],
}

GO_CHECKS = r'''
func reset() {
	sys = System{}
	sys.stage.autoturn = true
}

func newChar() *Char {
	return &Char{localscl: 1, facing: 1, info: &CharGlobalInfo{}}
}

func makeP2(x, z float32) *Char {
	c := newChar(); c.id = 2; c.pos[0] = x; c.pos[2] = z; return c
}

func vtName(v BytecodeValue) string {
	if v.IsUndefined() { return "undefined" }
	return fmt.Sprintf("float:%v", v.ToF())
}

func ltZero(v BytecodeValue) bool {
	left := v
	(BytecodeExp{}).lt(&left, BytecodeInt(0))
	return left.ToB()
}

func main() {
	out := map[string]interface{}{}
	native := []interface{}{}

	// 1. ctrl() truth table
	ctrlRows := []interface{}{}
	for mask := 0; mask < 16; mask++ {
		reset()
		c := newChar()
		if mask&1 != 0 { c.flags |= uint32(SCF_ctrl) }
		if mask&2 != 0 { c.flags |= uint32(SCF_standby) }
		if mask&4 != 0 { c.flags |= uint32(SCF_dizzy) }
		if mask&8 != 0 { c.flags |= uint32(SCF_guardbreak) }
		ctrlRows = append(ctrlRows, map[string]interface{}{
			"flags": map[string]bool{"scfCtrl": mask&1 != 0, "standby": mask&2 != 0, "dizzy": mask&4 != 0, "guardbreak": mask&8 != 0},
			"result": c.ctrl(),
		})
	}
	native = append(native, map[string]interface{}{
		"id": "ctrl_trigger_truth_table", "evidenceGrade": "native-function-measured",
		"function": "Char.ctrl()", "rows": ctrlRows,
	})

	// 2. P2Dist X values through pinned rdDistX/distX
	type distSpec struct {
		id string; p2 *Char; facing, selfX, selfLocalscl, oppX, oppLocalscl, oppZ, selfZ float32
		ikemen bool; mugen1 bool; zOn bool
	}
	p2behind := makeP2(-100, 0); p2behind.localscl = 1
	p2tmp := makeP2(-100, 0)
	_ = p2tmp
	reset()
	p2X100 := makeP2(100, 0)
	old := makeP2(101, 0) // 100.9 later
	old.pos[0] = 100.9
	oldNeg := makeP2(100.9, 0)
	scaled := makeP2(100, 0); scaled.localscl = 1
	specs := []struct{
		id string; p *Char; facing, selfX, selfLoc, p2xSelfTest float32; info *CharGlobalInfo
	}{
		{"missing_p2", nil, 1, 0, 1, 0, nil},
		{"front_100", p2X100, 1, 0, 1, 0, nil},
		{"behind_100_facing_left", p2X100, -1, 0, 1, 0, nil},
		{"same_x_zero", makeP2(0, 0), 1, 0, 1, 0, nil},
		{"sub_epsilon_snaps_zero", makeP2(0.00005, 0), 1, 0, 1, 0, nil},
		{"localscl_self2", scaled, 1, 0, 2, 0, nil},
		{"old_version_truncates_positive", old, 1, 0, 1, 0, nil},
		{"old_version_truncates_negative", oldNeg, -1, 0, 1, 0, nil},
		{"new_version_keeps_fraction", old, 1, 0, 1, 0, &CharGlobalInfo{ikemenver: [3]uint16{0,0,0}, mugenver: [2]uint16{1,0}}},
	}
	distRows := []interface{}{}
	for _, sp := range specs {
		reset()
		c := newChar(); c.facing = sp.facing; c.pos[0] = sp.selfX; c.localscl = sp.selfLoc
		if sp.info != nil { c.info = sp.info }
		c.pos[2] = 0
		opp := sp.p
		sys.p2 = opp
		// Keep pointers alive; missing case uses nil.
		var v BytecodeValue
		if sp.id == "missing_p2" {
			sys.p2 = nil
			v = c.rdDistX(c.p2(), c)
		} else {
			v = c.rdDistX(c.p2(), c)
		}
		row := map[string]interface{}{
			"id": sp.id, "isUndefined": v.IsUndefined(), "kind": vtName(v),
			"toF": v.ToF(), "toI": v.ToI(), "ltZero": ltZero(v),
		}
		distRows = append(distRows, row)
	}
	native = append(native, map[string]interface{}{
		"id": "p2dist_x_values_and_lt_zero", "evidenceGrade": "native-function-measured",
		"function": "Char.rdDistX(Char.p2()) + BytecodeExp.lt(BytecodeInt(0))", "rows": distRows,
	})

	// 3. shouldFaceP2 cases
	type faceSpec struct {
		id string; facing, selfX, selfZ float32; p2x, p2z *float32; zOn bool
		p2Nil bool; p2NotTurn bool; backupNil bool; backupX, backupZ float32; backupNotTurn bool
	}
	f := func(v float32) *float32 { return &v }
	faceSpecs := []faceSpec{
		{"behind_facing_plus", 1, 0, 0, f(-100), f(0), false, false, false, false, 0, 0, false},
		{"ahead_facing_plus", 1, 0, 0, f(100), f(0), false, false, false, false, 0, 0, false},
		{"behind_facing_minus", -1, 0, 0, f(100), f(0), false, false, false, false, 0, 0, false},
		{"front_facing_minus", -1, 0, 0, f(-100), f(0), false, false, false, false, 0, 0, false},
		{"same_x_no_z", 1, 10, 0, f(10), f(-5), false, false, false, false, 0, 0, false},
		{"same_x_z_tiebreak_true", 1, 10, 0, f(10), f(-5), true, false, false, false, 0, 0, false},
		{"same_x_z_tiebreak_false", 1, 10, 0, f(10), f(5), true, false, false, false, 0, 0, false},
		{"same_x_center_z_pos_tiebreak_true", 1, 0, 0, f(0), f(5), true, false, false, false, 0, 0, false},
		{"missing_p2_no_backup", 1, 0, 0, nil, nil, false, true, false, true, 0, 0, false},
		{"missing_p2_backup_behind", 1, 0, 0, nil, nil, false, true, false, false, -100, 0, false},
		{"missing_p2_backup_ahead", 1, 0, 0, nil, nil, false, true, false, false, 100, 0, false},
		{"p2_noturntarget_with_backup_behind", 1, 0, 0, f(-100), f(0), false, false, true, false, -100, 0, false},
		{"missing_p2_backup_noturntarget", 1, 0, 0, nil, nil, false, true, false, false, -100, 0, true},
	}
	faceRows := []interface{}{}
	for _, sp := range faceSpecs {
		reset()
		c := newChar(); c.facing = sp.facing; c.pos[0] = sp.selfX; c.pos[2] = sp.selfZ
		sys.zOn = sp.zOn
		if !sp.p2Nil {
			p := makeP2(*sp.p2x, *sp.p2z)
			if sp.p2NotTurn { p.asfFlags |= uint64(ASF_noturntarget) }
			sys.p2 = p
		} else {
			sys.p2 = nil
		}
		if !sp.backupNil {
			b := makeP2(sp.backupX, sp.backupZ); b.id = 7
			if sp.backupNotTurn { b.asfFlags |= uint64(ASF_noturntarget) }
			c.p2EnemyBackup = 7
			sys.ids = map[int32]*Char{7: b}
		}
		faceRows = append(faceRows, map[string]interface{}{"id": sp.id, "result": c.shouldFaceP2()})
	}
	native = append(native, map[string]interface{}{
		"id": "should_face_p2_matrix", "evidenceGrade": "native-function-measured",
		"function": "Char.shouldFaceP2()", "rows": faceRows,
	})

	// 4. autoTurn cases
	type autoSpec struct { id string; stateType StateType; animNo int32; helper int; stageOff, noAuto, p2NotTurn, p2Ahead, p2NilBackup bool }
	autoSpecs := []autoSpec{
		{"stand_flips_and_anim5", ST_S, 0, 0, false, false, false, false, false},
		{"crouch_flips_and_anim6", ST_C, 0, 0, false, false, false, false, false},
		{"air_flips_without_anim_change", ST_A, 0, 0, false, false, false, false, false},
		{"anim_already_5_no_repeat_change", ST_S, 5, 0, false, false, false, false, false},
		{"helper_blocked", ST_S, 0, 1, false, false, false, false, false},
		{"noautoturn_flag_blocked", ST_S, 0, 0, false, true, false, false, false},
		{"stage_autoturn_false_blocked", ST_S, 0, 0, true, false, false, false, false},
		{"noturntarget_blocked", ST_S, 0, 0, false, false, true, false, false},
		{"p2_ahead_blocked", ST_S, 0, 0, false, false, false, true, false},
		{"missing_p2_backup_behind_flips", ST_S, 0, 0, false, false, false, false, true},
	}
	autoRows := []interface{}{}
	for _, sp := range autoSpecs {
		reset()
		c := newChar(); c.ss.stateType = sp.stateType; c.animNo = sp.animNo; c.helperIndex = sp.helper
		c.vel[0] = 5
		sys.stage.autoturn = !sp.stageOff
		if sp.noAuto { c.asfFlags |= uint64(ASF_noautoturn) }
		if !sp.p2NilBackup {
			p := makeP2(-100, 0)
			if sp.p2NotTurn { p.asfFlags |= uint64(ASF_noturntarget) }
			if sp.p2Ahead { p.pos[0] = 100 }
			sys.p2 = p
		} else {
			sys.p2 = nil
			b := makeP2(-100, 0); b.id = 7
			c.p2EnemyBackup = 7
			sys.ids = map[int32]*Char{7: b}
		}
		c.autoTurn()
		autoRows = append(autoRows, map[string]interface{}{
			"id": sp.id, "facing": c.facing, "animNo": c.animNo,
			"animCalls": c.animCalls, "velX": c.vel[0],
		})
	}
	native = append(native, map[string]interface{}{
		"id": "auto_turn_guard_and_effect_matrix", "evidenceGrade": "native-function-measured",
		"function": "Char.autoTurn()", "rows": autoRows,
	})

	// 5. setFacing and explicit Turn.Run
	faceSetRows := []interface{}{}
	for _, sp := range []struct{ id string; facing, vel, arg float32 }{
		{"flip_positive_to_negative", 1, 5, -1},
		{"flip_negative_to_positive", -1, -5, 1},
		{"same_sign_noop", 1, 5, 1},
		{"zero_arg_noop", 1, 5, 0},
	} {
		reset()
		c := newChar(); c.facing = sp.facing; c.vel[0] = sp.vel
		c.setFacing(sp.arg)
		faceSetRows = append(faceSetRows, map[string]interface{}{
			"id": sp.id, "facing": c.facing, "velX": c.vel[0],
		})
	}
	turnRows := []interface{}{}
	{
		reset()
		c := newChar(); c.facing = 1; c.vel[0] = 5
		sc := turn{{id: turn_, exp: nil}}
		sc.Run(c, nil)
		first := map[string]interface{}{"facing": c.facing, "velX": c.vel[0]}
		sc.Run(c, nil)
		turnRows = append(turnRows, map[string]interface{}{
			"id": "explicit_turn_twice", "afterFirst": first,
			"afterSecond": map[string]interface{}{"facing": c.facing, "velX": c.vel[0]},
		})
	}
	native = append(native, map[string]interface{}{
		"id": "set_facing_and_turn_controller", "evidenceGrade": "native-function-measured",
		"function": "Char.setFacing() + turn.Run()", "rows": []interface{}{
			map[string]interface{}{"id": "setFacing", "rows": faceSetRows},
			map[string]interface{}{"id": "turnRun", "rows": turnRows},
		},
	})

	out["nativeCases"] = native

	// 6. TeamMode mapping via pinned helper (source-anchor model for trigger branch)
	team := []interface{}{}
	for _, tm := range []struct{ name string; value int }{{"single",0},{"simul",1},{"turns",2},{"tag",3}} {
		team = append(team, map[string]interface{}{"name": tm.name, "value": tm.value,
			"allowedByState0Turn": tm.name == "single" || tm.name == "turns"})
	}
	out["teamModeModel"] = map[string]interface{}{
		"evidenceGrade": "static-source-anchor-plus-model",
		"rows": team,
		"teamsideMinusOneTreatedAs": "single",
	}
	b, err := json.MarshalIndent(out, "", "  ")
	if err != nil { panic(err) }
	fmt.Println(string(b))
}
'''


def build_go_program(files: dict[str, str]) -> str:
    parts = [GO_HOST]
    for name, headers in GO_EXTRACT.items():
        text = files[name]
        for header in headers:
            parts.append('\n' + go_function(text, header) + '\n')
    parts.append(GO_CHECKS)
    return '\n'.join(parts)


def run_native(source: Path, go: Path | None, dump_path: Path | None = None):
    files = load_pinned(source)
    checks = anchor_checks(files)
    bad = [c['name'] for c in checks if not c['ok']]
    if bad:
        raise ValueError('source anchor check failed: ' + ', '.join(bad))
    program = build_go_program(files)
    if dump_path:
        dump_path.write_text(program, encoding='utf-8')
    if go is None:
        raise ValueError('go executable path is required for native-function measurement')
    with tempfile.TemporaryDirectory() as tmp:
        path = Path(tmp) / 'turnprobe.go'
        path.write_text(program, encoding='utf-8')
        env = dict(os.environ)
        env['GO111MODULE'] = 'off'
        proc = subprocess.run([str(go), 'run', str(path)], capture_output=True, text=True, env=env)
        if proc.returncode:
            raise RuntimeError(proc.stderr or proc.stdout)
        native = json.loads(proc.stdout)
    return files, checks, native


# --------------------------------------------------------------------------
# Static-source-anchor timing model (explicitly not a full engine run)
# --------------------------------------------------------------------------

DEFAULTS = {
    'context': 'steady_state0',
    'ticks': 2,
    'roundState': 2,
    'stateNo': 0,
    'stateType': 'S',
    'animNo': 0,
    'animTime': 1,
    'ikemenVersion': False,
    'scfCtrl': False,
    'standby': False,
    'dizzy': False,
    'guardbreak': False,
    'stageAutoTurn': True,
    'noAutoTurn': False,
    'noFaceP2': False,
    'var59': 1,
    'var16': 0,
    'teamMode': 'single',
    'teamSide': 0,
    'selfX': 0,
    'selfZ': 0,
    'facing': 1,
    'velX': 0,
    'p2Present': True,
    'p2X': -100,
    'p2Z': 0,
    'p2NotTurnTarget': False,
    'backupValid': False,
    'backupX': 0,
    'backupZ': 0,
    'zEnabled': False,
    'oldStateType': 'S',
    'changeStateCtrl': 0,
    'changeStateAnim': -1,
    'priorStateNo': 5900,
}


def ctrl_value(s):
    return bool(s['scfCtrl'] and not s['standby'] and not s['dizzy'] and not s['guardbreak'])


def p2dist_x(s):
    if not s['p2Present']:
        return None
    dist = s['p2X'] - s['selfX']
    if abs(dist) < 0.0001:
        dist = 0.0
    return s['facing'] * dist


def effective_team_mode(s):
    return 'single' if s['teamSide'] == -1 else s['teamMode']


def should_face_p2(s):
    if s['p2Present']:
        target = (s['p2X'], s['p2Z'], s['p2NotTurnTarget'])
    elif s['backupValid']:
        target = (s['backupX'], s['backupZ'], False)
    else:
        return False
    x, z, blocked = target
    if blocked:
        return False
    dist = x - s['selfX']
    if abs(dist) < 0.0001:
        dist = 0.0
    dist *= s['facing']
    if s['zEnabled']:
        if dist < 0:
            return True
        if dist == 0:
            return (z - s['selfZ'] < 0) == (s['selfX'] * s['facing'] > 0)
        return False
    return dist < 0


def apply_flip(s):
    if s['facing'] != 0:
        s['facing'] *= -1
        s['velX'] *= -1


def auto_turn(s):
    reasons = []
    if not s['stageAutoTurn']:
        reasons.append('stage.autoturn=false')
    if s['noAutoTurn']:
        reasons.append('ASF_noautoturn')
    if not should_face_p2(s):
        reasons.append('shouldFaceP2=false')
    if reasons:
        return {'triggered': False, 'reasons': reasons}
    changed_anim = None
    if s['stateType'] == 'S' and s['animNo'] != 5:
        s['animNo'] = 5
        changed_anim = 5
    elif s['stateType'] == 'C' and s['animNo'] != 6:
        s['animNo'] = 6
        changed_anim = 6
    apply_flip(s)
    return {'triggered': True, 'animChangedTo': changed_anim}

def state0_turn_condition(s):
    p2d = p2dist_x(s)
    return {
        'var59Equals1': s['var59'] == 1,
        'ctrlEquals0': not ctrl_value(s),
        'teamModeAllowed': effective_team_mode(s) in ('single', 'turns'),
        'p2DistX': 'undefined' if p2d is None else round(p2d, 6),
        'p2DistXLtZero': p2d is not None and p2d < 0,
    }


def run_timing_case(case):
    s = dict(DEFAULTS)
    s.update(case.get('overrides', {}))
    ticks = []
    events = []

    if s['context'] == 'change_state_ex':
        before = {'facing': s['facing'], 'animNo': s['animNo'], 'ctrlValue': ctrl_value(s)}
        guard = {
            'minusLeZero': True,
            'rawCtrlTrue': bool(s['scfCtrl']),
            'roundStateLe2': s['roundState'] <= 2,
            'ikemenVersionZero': not s['ikemenVersion'],
            'oldStateTypeSC': s['oldStateType'] in ('S', 'C'),
            'noFaceP2False': not s['noFaceP2'],
        }
        auto = {'triggered': False, 'reasons': ['guard-failed']}
        if all(guard.values()):
            auto = auto_turn(s)
        events.append({
            'stage': 'changeStateEx.autoTurn',
            'before': before,
            'guard': guard,
            'autoTurn': auto,
            'after': {'facing': s['facing'], 'animNo': s['animNo']},
        })
        if s['changeStateAnim'] != -1:
            s['animNo'] = s['changeStateAnim']
        if s['changeStateCtrl'] >= 0:
            s['scfCtrl'] = s['changeStateCtrl'] != 0
        s['stateNo'] = 0
        s['stateType'] = 'S'
        s['animTime'] = 0
        events.append({
            'stage': 'changeState1',
            'ctrlParam': s['changeStateCtrl'],
            'ctrlValueAfter': ctrl_value(s),
            'stateNo': 0,
        })

    for tick in range(1, s['ticks'] + 1):
        stages = []
        if s['context'] == 'fight_entry' and tick == 1:
            before_ctrl = ctrl_value(s)
            s['scfCtrl'] = True  # stepRoundState: p[0].setCtrl(true)
            guard = {
                'minusLeZero': False,  # previous actionRun ended with c.minus = 1
                'rawCtrlTrue': True,
                'roundStateLe2': s['roundState'] <= 2,
                'ikemenVersionZero': not s['ikemenVersion'],
                'oldStateTypeSC': s['oldStateType'] in ('S', 'C'),
                'noFaceP2False': not s['noFaceP2'],
            }
            stages.append({
                'stage': 'stepRoundState.fightEntry',
                'beforeCtrlValue': before_ctrl,
                'setCtrlTrue': True,
                'selfState': {'stateNo': 0, 'anim': -1, 'ctrl': 1},
                'changeStateExAutoTurnGuard': guard,
                'changeStateExAutoTurn': {'triggered': False, 'reasons': ['guard-failed']},
            })
            s['stateNo'] = 0
            s['stateType'] = 'S'
            s['animTime'] = 0

        # commandUpdate autoTurn (state 0 is in the whitelist; state 52 animTime branch not exercised here)
        cmd_allowed_state = s['stateNo'] in (0, 11, 20, 52)
        if s['stateNo'] == 52 and s['animTime'] != 0:
            cmd_allowed_state = False
        cmd_gate_ok = cmd_allowed_state and (s['scfCtrl'] or s['roundState'] > 2)
        cmd_before = {'facing': s['facing'], 'animNo': s['animNo'], 'ctrlValue': ctrl_value(s),
                      'rawCtrl': bool(s['scfCtrl'])}
        if cmd_gate_ok:
            cmd_auto = auto_turn(s)
        else:
            reasons = []
            if not cmd_allowed_state:
                reasons.append('state-not-auto-turn-whitelist')
            if not (s['scfCtrl'] or s['roundState'] > 2):
                reasons.append('raw-ctrl-false-and-roundState-le-2')
            cmd_auto = {'triggered': False, 'reasons': reasons}
        stages.append({
            'stage': 'commandUpdate.autoTurn',
            'gateAllowed': cmd_gate_ok,
            'before': cmd_before,
            'autoTurn': cmd_auto,
            'after': {'facing': s['facing'], 'animNo': s['animNo']},
        })

        # current-state controllers: State 0 Turn (plus no other controllers modeled)
        cond_before = state0_turn_condition(s)
        fired = all((cond_before['var59Equals1'], cond_before['ctrlEquals0'],
                     cond_before['teamModeAllowed'], cond_before['p2DistXLtZero']))
        if fired:
            apply_flip(s)
            events.append({'tick': tick, 'stage': 'actionRun.State0Turn', 'fired': True})
        stages.append({
            'stage': 'actionRun.State0Turn',
            'condition': cond_before,
            'fired': fired,
            'after': {'facing': s['facing'], 'animNo': s['animNo']},
        })
        ticks.append({
            'tick': tick,
            'facing': s['facing'],
            'animNo': s['animNo'],
            'stages': stages,
        })

    flips = [e for e in events if e['stage'] == 'changeStateEx.autoTurn' and e.get('autoTurn', {}).get('triggered')]
    # Derive first flip stage from stages/events.
    flip_stages = []
    if s['context'] == 'change_state_ex' and events and events[0]['stage'] == 'changeStateEx.autoTurn' and events[0]['autoTurn']['triggered']:
        flip_stages.append({'stage': 'changeStateEx.autoTurn', 'tick': 0})
    for t in ticks:
        for st in t['stages']:
            if st['stage'] in ('stepRoundState.fightEntry', 'commandUpdate.autoTurn'):
                auto = st.get('autoTurn') or st.get('changeStateExAutoTurn')
                if auto and auto.get('triggered'):
                    flip_stages.append({'stage': st['stage'], 'tick': t['tick']})
            if st['stage'] == 'actionRun.State0Turn' and st['fired']:
                flip_stages.append({'stage': 'actionRun.State0Turn', 'tick': t['tick']})
    return {
        'id': case['id'],
        'description': case['description'],
        'evidenceGrade': MODEL_GRADE,
        'context': s['context'],
        'ticks': ticks,
        'changeStateEvents': [e for e in events if e.get('tick') is None],
        'flipStages': flip_stages,
        'finalFacing': s['facing'],
        'finalAnimNo': s['animNo'],
        'finalVelX': s['velX'],
    }


def run_timing_cases(cases_path: Path):
    cases = json.loads(Path(cases_path).read_text(encoding='utf-8'))
    return [run_timing_case(case) for case in cases]


def run_probe(source: Path, go: Path | None, cases_path: Path = HERE / 'fixtures/timing_cases.json'):
    files, checks, native = run_native(source, go)
    timing = run_timing_cases(cases_path)
    return {
        'schemaVersion': 1,
        'task': 'R19C-L State 0 Turn conditions and call timing',
        'referenceCommit': PIN,
        'referenceBlobs': {name: Pin for name, Pin in PINNED_BLOBS.items()},
        'evidenceGrades': {
            'nativeCases': NATIVE_GRADE,
            'timingModel': MODEL_GRADE,
            'fullEngineRun': 'not-run',
        },
        'fullEngineRun': {
            'performed': False,
            'reason': 'Complete pinned engine requires CGO + SDL2/Vulkan and a display; local '
                      'environment lacks a C compiler/SDL2/Vulkan display and no prebuilt binary '
                      'matches the pinned commit. No full-engine observation is claimed.',
        },
        'sourceAnchors': checks,
        'nativeCases': native['nativeCases'],
        'teamModeModel': native['teamModeModel'],
        'timingCases': timing,
        'timingModelBoundary': [
            'Model scheduling follows pinned source anchors; it is not an engine run.',
            'Only State 0 Turn trigger is modeled for current-state controllers.',
            'P2 selection is supplied as present/absent; p2 nearest-enemy ordering is evidenced in R19C task I.',
            'command pausing (super/pause) and hitpause gates are not modeled.',
        ],
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source', type=Path,
                        default=os.environ.get('R19C_REF_SOURCE') or os.environ.get('R19C_L_REF_SOURCE'))
    parser.add_argument('--go', type=Path,
                        default=os.environ.get('R19C_GO') or os.environ.get('R19C_L_GO'))
    parser.add_argument('--cases', type=Path, default=HERE / 'fixtures/timing_cases.json')
    parser.add_argument('--out', type=Path, default=HERE / 'turn_reference_evidence.json')
    parser.add_argument('--dump-go', type=Path)
    args = parser.parse_args()
    if not args.source:
        raise SystemExit('pinned reference source directory is required (--source or R19C_REF_SOURCE)')
    go = Path(args.go) if args.go else None
    result = run_probe(args.source, go, args.cases)
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(json.dumps(result, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')
    print(json.dumps({
        'nativeCases': len(result['nativeCases']),
        'timingCases': len(result['timingCases']),
        'anchorsOk': sum(1 for c in result['sourceAnchors'] if c['ok']),
        'anchorsTotal': len(result['sourceAnchors']),
        'fullEngineRun': result['fullEngineRun']['performed'],
    }, indent=2))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
