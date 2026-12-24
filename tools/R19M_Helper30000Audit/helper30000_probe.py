#!/usr/bin/env python3
"""Fixed-source helper 30000 probe.

Pinned public reference: ikemen-engine/Ikemen-GO commit
5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0.

Native-function-measured cases extract and execute unmodified pinned Go
functions (numHelper, helperTrigger, isHelper, newHelper, CharList.add,
CharList.updateRunOrder) over synthetic in-memory helper worlds.  The full
frame timing, pause gate and real-archive wiring are static-source-anchor
model projections; no original archive is read by this probe.

No private character name, command literal, archive path or asset is embedded.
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


def anchor_checks(files: dict[str, str]):
    checks = []

    def add(name, file, ok):
        checks.append({'name': name, 'file': file, 'ok': bool(ok)})

    char = files['char.go']
    bytecode = files['bytecode.go']
    system = files['system.go']
    cf = files['compiler_functions.go']

    num = go_function(char, 'func (c *Char) numHelper(')
    add('char.numhelper_own_slots_active_id_filter', 'char.go',
        'sys.chars[c.playerNo][1:]' in num and '!h.csf(CSF_destroy)' in num
        and 'id <= 0 || h.helperId == id' in num and 'hid.IsUndefined()' in num)

    htr = go_function(char, 'func (c *Char) helperTrigger(')
    add('char.helper_trigger_creation_order_skips_destroy_other_seat', 'char.go',
        'sys.charList.creationOrder' in htr and 'h.helperIndex == 0 || h.playerNo != c.playerNo || h.csf(CSF_destroy)' in htr
        and 'id > 0 && h.helperId != id' in htr and 'idx < 0' in htr)

    ish = go_function(char, 'func (c *Char) isHelper(')
    add('char.ishelper_own_id_index_and_destroy_filter', 'char.go',
        'if c.helperIndex == 0' in ish and 'c.helperId == id' in ish
        and 'h.helperIndex == 0 || h.playerNo != c.playerNo || h.csf(CSF_destroy)' in ish
        and 'if count == idx' in ish)

    nh = go_function(char, 'func (c *Char) newHelper() (h *Char)')
    add('char.newhelper_lowest_free_slot_append_limit_teamside', 'char.go',
        'hidx := int(1)' in nh and 'sys.chars[c.playerNo][hidx].helperIndex < 0' in nh
        and 'sys.cfg.Config.HelperMax' in nh and 'return' in nh
        and 'sys.chars[c.playerNo] = append(sys.chars[c.playerNo], h)' in nh
        and 'h.parentId = c.id' in nh and 'h.controller = c.controller' in nh
        and 'h.teamside = c.teamside' in nh and 'h.prepareNextRound()' in nh
        and 'sys.charList.add(h)' in nh)

    uo = go_function(char, 'func (cl *CharList) updateRunOrder()')
    add('char.update_run_order_helper_attack_priority_and_id_tiebreak', 'char.go',
        'c.ss.moveType == MT_A' in uo and 'return 5' in uo and 'return 4' in uo
        and 'return 3' in uo and 'return 2' in uo and 'return 1' in uo
        and 'return 100' in uo and 'return -100' in uo
        and 'return chari.id < charj.id' in uo and 'ASF_runfirst | ASF_runlast' in uo)

    act = go_function(char, 'func (cl *CharList) action()')
    add('char.action_order_and_dynamic_helper_append', 'char.go',
        act.index('cl.updateRunOrder()') < act.index('cl.commandUpdate()')
        < act.index('c.actionPrepare()') < act.index('c.actionRun()')
        and 'for i := 0; i < len(cl.runOrder); i++' in act
        and 'We use an index-based loop instead of a range so that appended helpers are also processed' in act)
    add('char.action_prepare_and_finish_loops', 'char.go',
        'for _, c := range cl.runOrder {\n\t\tc.actionPrepare()' in act
        and 'for _, c := range cl.runOrder {\n\t\tc.actionFinish()' in act)

    ar = go_function(char, 'func (c *Char) actionRun()')
    add('char.action_run_minus1_before_current_and_pause_skip', 'char.go',
        ar.index('c.minus = -1') < ar.index('c.stateChange2()') < ar.index('c.ss.sb.run(c)')
        and 'if !c.pauseBool {' in ar and 'c.minus = -1' in ar
        and 'if c.ss.sb.playerNo == c.playerNo && c.keyctrl[0]' in ar)

    cmd = go_function(char, 'func (c *Char) command(')
    add('char.command_requires_keyctrl0_and_non_nil_cmd', 'char.go',
        'if !c.keyctrl[0] || c.cmd == nil' in cmd and 'return false' in cmd)

    tick = go_function(char, 'func (c *Char) tick()')
    add('char.tick_lazily_allocates_helper_cmd_by_keyctrl0', 'char.go',
        'if c.cmd == nil {' in tick and 'if c.keyctrl[0] {' in tick
        and 'c.cmd = make([]CommandList, len(sys.chars))' in tick
        and 'c.cmd[i].CopyList(sys.chars[c.playerNo][0].cmd[i])' in tick
        and 'c.cmd = sys.chars[c.playerNo][0].cmd' in tick)

    h_run = go_function(bytecode, 'func (sc helper) Run(')
    add('bytecode.helper_run_allocates_then_keyctrl_param_index', 'bytecode.go',
        h_run.index('h := crun.newHelper()') < h_run.index('StateControllerBase(sc).run(')
        and 'h.keyctrl[m-1] = true' in h_run and 'm > 0 && m <= int32(len(h.keyctrl))' in h_run
        and 'h.pauseMovetime = exp[0].evalI(c)' in h_run
        and 'h.superMovetime = exp[0].evalI(c)' in h_run
        and 'crun.helperInit(h, st, pt, pos, f, rp)' in h_run)

    h_init = go_function(char, 'func (c *Char) helperInit(')
    add('char.helper_init_changes_state_and_prepares_action', 'char.go',
        'h.changeStateEx(st, c.playerNo, 0, 1, "")' in h_init
        and 'h.actionPrepare()' in h_init
        and 'h.helperId < 0' in h_init)

    init_fn = go_function(char, 'func (c *Char) init(')
    add('char.init_helper_default_keyctrl_only_4', 'char.go',
        'c.keyctrl = [4]bool{false, false, false, true}' in init_fn
        and 'minus:       3' in init_fn and 'helperIndex: idx' in init_fn)

    ap = go_function(char, 'func (c *Char) actionPrepare()')
    add('char.action_prepare_pausebool_from_super_and_pause_movetime', 'char.go',
        'if sys.supertime > 0 {\n\t\t\tc.pauseBool = c.superMovetime == 0' in ap
        and '} else if sys.pausetime > 0 && c.pauseMovetime == 0 {' in ap
        and 'c.pauseBool = true' in ap)
    add('char.action_prepare_decrements_active_movetime', 'char.go',
        'if sys.supertime > 0 {' in ap and 'if c.superMovetime > 0 {' in ap
        and 'c.superMovetime--' in ap
        and '} else if sys.pausetime > 0 && c.pauseMovetime > 0 {' in ap
        and 'c.pauseMovetime--' in ap)
    add('char.action_prepare_requires_minus3', 'char.go',
        'if c.minus != 3 || c.csf(CSF_destroy) || c.scf(SCF_disabled)' in ap)

    pause = go_function(bytecode, 'func (sc pause) Run(')
    add('bytecode.pause_only_sets_caller_pause_time', 'bytecode.go',
        'crun.setPauseTime(t, mt)' in pause and 'for _, c := range' not in pause)
    pause_set = go_function(char, 'func (c *Char) setPauseTime(')
    add('char.set_pause_time_clamps_caller_movetime_only', 'char.go',
        'c.pauseMovetime = Max(0, movetime)' in pause_set
        and 'if c.pauseMovetime > pausetime {' in pause_set
        and 'c.pauseMovetime = 0' in pause_set
        and 'c.pauseMovetime--' in pause_set)
    sp_set = go_function(char, 'func (c *Char) setSuperPauseTime(')
    add('char.set_superpause_time_clamps_caller_movetime_only', 'char.go',
        'c.superMovetime = Max(0, movetime)' in sp_set
        and 'if c.superMovetime > pausetime {' in sp_set
        and 'c.superMovetime = 0' in sp_set)

    command_update = go_function(char, 'func (cl *CharList) commandUpdate()')
    add('char.command_update_pause_act_and_helper_keys', 'char.go',
        'if sys.supertime > 0 {\n\t\t\t\tact = c.superMovetime != 0' in command_update
        and '} else if sys.pausetime > 0 && c.pauseMovetime == 0 {\n\t\t\t\tact = false' in command_update
        and 'c.cmd[i].Step(c.controller < 0, helperbug, hpbuf, pausebuf, extratime)' in command_update)

    destroy_ctrl = go_function(bytecode, 'func (sc destroySelf) Run(')
    add('bytecode.destroyself_marks_and_stops_current_state', 'bytecode.go',
        'return crun.destroySelf(rec, rem, rtx) && self' in destroy_ctrl)
    dself = go_function(char, 'func (c *Char) destroySelf(')
    add('char.destroyself_sets_csf_destroy_helper_only', 'char.go',
        'if c.helperIndex <= 0 || c.asf(ASF_nodestroyself)' in dself
        and 'c.setCSF(CSF_destroy)' in dself)
    cl_update = go_function(char, 'func (cl *CharList) update()')
    add('char.char_list_update_removes_destroyed_on_tickframe', 'char.go',
        'if sys.tickFrame() {' in cl_update and 'if c.csf(CSF_destroy)' in cl_update
        and 'c.destroy()' in cl_update)

    reset = go_function(system, 'func (s *System) resetRound()')
    add('system.reset_round_destroys_nonpreserve_helpers_and_clears_vars', 'system.go',
        's.clearPlayerAssets(i, false)' in reset
        and 'p[0].varRangeSet(0, s.cgi[i].data.intpersistindex-1, 0)' in reset)
    clear_assets = go_function(system, 'func (s *System) clearPlayerAssets(')
    add('system.clear_player_assets_destroys_helpers_unless_preserve', 'system.go',
        'for _, h := range s.chars[pn][1:]' in clear_assets
        and 'if !h.preserve || forceDestroy' in clear_assets and 'h.destroy()' in clear_assets)

    add('char.intpersist_default_maxint32', 'char.go',
        'cd.intpersistindex = math.MaxInt32' in char)
    add('compiler.var_range_set_defaults_zero_to_59', 'bytecode.go',
        'last := int32(59) // Legacy default because MaxInt32 would stall the game' in bytecode
        and 'crun.varRangeSet(first, last, val)' in go_function(bytecode, 'func (sc varRangeSet) Run('))
    add('compiler.varrangeset_reads_optional_first_last', 'compiler_functions.go',
        'c.paramValue(is, sc, "first"' in go_function(cf, 'func (c *CharCompiler) varRangeSet(')
        and 'c.paramValue(is, sc, "last"' in go_function(cf, 'func (c *CharCompiler) varRangeSet('))

    mod = go_function(bytecode, 'func (sc modifyPlayer) Run(')
    add('bytecode.modify_player_teamside_targets_single_char_only', 'bytecode.go',
        'crun.teamside = ts' in mod and 'sys.charList.enemyNearChanged = true' in mod
        and 'crun.enemyNearP2Clear()' in mod and 'for _, h := range' not in mod)
    add('system.load_initial_teamside_from_player_slot_not_helper', 'system.go',
        'p.teamside = p.playerNo & 1' in system)

    step = go_function(system, 'func (s *System) action()')
    add('system.action_step_round_and_char_action', 'system.go',
        's.stepRoundState()' in step and 's.charList.action()' in step)
    return checks


GO_HARNESS = r'''
package main

import (
	"encoding/json"
	"fmt"
	"math"
	"os"
	"sort"
)

const (
	CSF_destroy uint32 = 1 << iota
	CSF_other
)

const (
	ASF_runfirst uint32 = 1 << iota
	ASF_runlast
)

const (
	MT_I = 0
	MT_A = 1
	MT_H = 2
)

type Error string
func (e Error) Error() string { return string(e) }

type BytecodeValue struct {
	undefined bool
	i int32
	f float64
	b bool
}
func BytecodeInt(v int32) BytecodeValue { return BytecodeValue{i: v} }
func BytecodeBool(v bool) BytecodeValue { return BytecodeValue{b: v} }
func BytecodeUndefined() BytecodeValue { return BytecodeValue{undefined: true} }
func (bv BytecodeValue) IsUndefined() bool { return bv.undefined }
func (bv BytecodeValue) ToI() int32 { if bv.undefined { return 0 }; return bv.i }
func (bv BytecodeValue) ToB() bool { if bv.undefined { return false }; return bv.i != 0 || bv.b }

type RemapPreset map[string]int32

type CharGlobalInfo struct { ikemenver [2]int }

type CharState struct { moveType int32 }

type Char struct {
	playerNo int
	helperIndex int
	helperType int
	id int32
	parentId int32
	helperId int32
	controller int
	teamside int
	localcoord float32
	localscl float32
	size struct{}
	life int32
	lifeMax int32
	powerMax int32
	dizzyPoints int32
	dizzyPointsMax int32
	guardPoints int32
	guardPointsMax int32
	redLife int32
	children []int32
	name string
	ownpal bool
	preserve bool
	remapSpr RemapPreset
	assertFlag uint32
	specialFlag uint32
	keyctrl [4]bool
	minus int8
	ss CharState
	gi *CharGlobalInfo
	prepareRounds int
	var59 int32
	prepareResetSeen bool
}

type CharList struct {
	creationOrder []*Char
	runOrder []*Char
	idMap map[int32]*Char
}

type Config struct { HelperMax int32 }
type ConfigWrap struct { Config Config }
type System struct {
	chars [][]*Char
	charList CharList
	cfg ConfigWrap
	console []string
	nextID int32
}

var sys System

func (c *Char) csf(f uint32) bool { return c.specialFlag&f != 0 }
func (c *Char) setCSF(f uint32) { c.specialFlag |= f }
func (c *Char) scf(f uint32) bool { return c.specialFlag&f != 0 }
func (c *Char) asf(f uint32) bool { return c.assertFlag&f != 0 }
func (c *Char) unsetASF(f uint32) { c.assertFlag &^= f }
func (c *Char) warn() string { return fmt.Sprintf("WARN(%d)", c.id) }
func (c *Char) stWgi() *CharGlobalInfo {
	if c.gi == nil { c.gi = &CharGlobalInfo{} }
	return c.gi
}
func (c *Char) prepareNextRound() {
	c.prepareRounds++
	c.var59 = 0
}
func (c *Char) init(n, idx int) {
	c.playerNo = n
	c.helperIndex = idx
	c.controller = n
	c.id = -1
	c.parentId = -1
	c.helperId = 0
	c.helperType = 1
	c.teamside = 0
	c.localcoord = 0
	c.localscl = 0
	c.size = struct{}{}
	c.life = 0
	c.lifeMax = 0
	c.powerMax = 0
	c.dizzyPoints = 0
	c.dizzyPointsMax = 0
	c.guardPoints = 0
	c.guardPointsMax = 0
	c.redLife = 0
	c.children = nil
	c.name = ""
	c.ownpal = false
	c.preserve = false
	c.remapSpr = nil
	c.assertFlag = 0
	c.specialFlag = 0
	c.keyctrl = [4]bool{false, false, false, true}
	c.ss = CharState{}
	c.gi = nil
	c.prepareRounds = 0
	c.var59 = 0
}
func newChar(n, idx int) *Char {
	c := &Char{}
	c.init(n, idx)
	return c
}
func (sys *System) appendToConsole(s string) { sys.console = append(sys.console, s) }
func (sys *System) newCharId() int32 {
	sys.nextID++
	return sys.nextID
}

__ADD_FUNC__

__NUMHELPER_FUNC__

__HELPER_TRIGGER_FUNC__

__ISHELPER_FUNC__

__NEWHELPER_FUNC__

__UPDATE_RUN_ORDER_FUNC__

func resetWorld(helperMax int32) {
	sys = System{}
	sys.cfg.Config.HelperMax = helperMax
	sys.chars = make([][]*Char, 2)
	sys.charList = CharList{idMap: map[int32]*Char{}}
	sys.nextID = 100
}

func attachRoot(c *Char) {
	sys.chars[c.playerNo] = append(sys.chars[c.playerNo], c)
	sys.charList.creationOrder = append(sys.charList.creationOrder, c)
	sys.charList.runOrder = append(sys.charList.runOrder, c)
	sys.charList.idMap[c.id] = c
}

func mkRoot(pn int, id int32, teamside int, controller int) *Char {
	c := &Char{playerNo: pn, helperIndex: 0, helperType: 0, id: id, controller: controller, teamside: teamside,
		keyctrl: [4]bool{true, true, true, true}, ss: CharState{moveType: MT_I}}
	c.life = 1000
	c.lifeMax = 1000
	return c
}

func mkHelper(pn int, id int32, helperId int32, slot int, destroyed bool, moveType int32) *Char {
	c := &Char{playerNo: pn, helperIndex: slot, helperType: 1, id: id, helperId: helperId,
		keyctrl: [4]bool{true, false, false, false}, ss: CharState{moveType: moveType}}
	if destroyed { c.specialFlag |= CSF_destroy }
	return c
}

func putSlot(pn int, slot int, c *Char) {
	for len(sys.chars[pn]) <= slot { sys.chars[pn] = append(sys.chars[pn], nil) }
	sys.chars[pn][slot] = c
}

func ids(list []*Char) []int32 {
	out := make([]int32, 0, len(list))
	for _, c := range list { out = append(out, c.id) }
	return out
}

func main() {
	out := map[string]interface{}{}

	// Case 1: missing helper / undefined argument.
	resetWorld(8)
	root := mkRoot(0, 1, 0, 0); attachRoot(root)
	out["numhelper_missing"] = root.numHelper(BytecodeValue{i: 30000}).ToI()
	ht := root.helperTrigger(30000, 0)
	out["helper_trigger_missing_nil"] = ht == nil
	out["ishelper_root_any"] = root.isHelper(-1, -1)
	out["numhelper_undefined_is_undefined"] = root.numHelper(BytecodeUndefined()).IsUndefined()

	// Case 2: ordering, seat scoping, destroy flags, ID/index queries.
	resetWorld(8)
	root = mkRoot(0, 1, 1, 0); attachRoot(root)
	hDestroyed := mkHelper(0, 10, 30000, 1, true, MT_A)
	hA := mkHelper(0, 11, 30000, 2, false, MT_A)
	hB := mkHelper(0, 12, 30000, 3, false, MT_A)
	hC := mkHelper(0, 13, 30100, 4, false, MT_I)
	hOtherSeat := mkHelper(1, 14, 30000, 1, false, MT_A)
	// Deliberately slot order differs from creation order.
	putSlot(0, 0, root); putSlot(0, 1, hDestroyed); putSlot(0, 2, hA); putSlot(0, 3, hB); putSlot(0, 4, hC)
	putSlot(1, 0, mkRoot(1, 2, -1, 1)); putSlot(1, 1, hOtherSeat)
	sys.charList.creationOrder = []*Char{root, hDestroyed, hA, hB, hC, hOtherSeat}
	sys.charList.idMap = map[int32]*Char{1: root, 2: sys.chars[1][0], 10: hDestroyed, 11: hA, 12: hB, 13: hC, 14: hOtherSeat}

	out["numhelper_30000_live_count"] = root.numHelper(BytecodeValue{i: 30000}).ToI()
	out["numhelper_0_live_count"] = root.numHelper(BytecodeValue{i: 0}).ToI()
	out["helper_trigger_first_id"] = root.helperTrigger(30000, 0).id
	out["helper_trigger_second_id"] = root.helperTrigger(30000, 1).id
	out["helper_trigger_third_is_nil"] = root.helperTrigger(30000, 2) == nil
	out["helper_trigger_any_id_first"] = root.helperTrigger(0, 0).id
	out["helper_trigger_specific_30100"] = root.helperTrigger(30100, 0).id
	out["helper_trigger_negative_index_nil"] = root.helperTrigger(30000, -1) == nil
	out["ishelper_id_only_true_even_destroyed"] = hDestroyed.isHelper(30000, math.MinInt32)
	out["ishelper_index0_live_A"] = hA.isHelper(30000, 0)
	out["ishelper_index1_live_B"] = hB.isHelper(30000, 1)
	out["ishelper_index1_live_A_false"] = hA.isHelper(30000, 1)
	out["ishelper_specific_destroyed_A_false"] = hDestroyed.isHelper(30000, 0)
	// Remove previous destroyed marker on hDestroyed to isolate A's destroy behavior.
	hDestroyed.specialFlag = 0
	hDestroyed.helperId = 29999
	hA.setCSF(CSF_destroy)
	out["helper_trigger_after_A_destroy_first_id"] = root.helperTrigger(30000, 0).id
	out["helper_trigger_after_A_destroy_second_nil"] = root.helperTrigger(30000, 1) == nil
	out["ishelper_after_A_destroy_index0_B_true"] = hB.isHelper(30000, 0)
	out["ishelper_after_A_destroy_index0_A_false"] = !hA.isHelper(30000, 0)
	out["numhelper_after_A_destroy_count"] = root.numHelper(BytecodeValue{i: 30000}).ToI()

	// Case 3: assert order for State 30000-like helper vs idle root.
	resetWorld(8)
	rIdle := mkRoot(0, 1, 0, 0); rIdle.ss.moveType = MT_I
	hAtt := mkHelper(0, 2, 30000, 1, false, MT_A)
	sys.charList.runOrder = []*Char{rIdle, hAtt}
	sys.charList.updateRunOrder()
	out["run_order_helperA_before_idle_root"] = ids(sys.charList.runOrder)

	// Case 4: full priority table and flag reset.
	resetWorld(8)
	r1 := mkRoot(0, 1, 0, 0); r1.ss.moveType = MT_I
	r2 := mkRoot(0, 2, 0, 0); r2.ss.moveType = MT_A
	r3 := mkRoot(0, 5, 0, 0); r3.ss.moveType = MT_I; r3.assertFlag = ASF_runfirst
	r4 := mkRoot(0, 6, 0, 0); r4.ss.moveType = MT_I; r4.assertFlag = ASF_runlast
	hA2 := mkHelper(0, 3, 30000, 1, false, MT_A)
	hI := mkHelper(0, 4, 30001, 2, false, MT_I)
	sys.charList.runOrder = []*Char{r4, hI, r1, r3, hA2, r2}
	sys.charList.updateRunOrder()
	out["run_order_priority_table"] = ids(sys.charList.runOrder)
	out["run_order_flags_cleared"] = (r3.assertFlag|r4.assertFlag) == 0

	// Case 5: newHelper reuses lowest free slot, appends creation order, copies parent fields.
	resetWorld(8)
	root = mkRoot(0, 1, 1, 0); root.lifeMax = 777; root.powerMax = 55; root.localcoord = 240; root.localscl = 2
	attachRoot(root)
	free1 := &Char{playerNo: 0, helperIndex: -1, id: 21, helperType: 1, var59: 99}
	live2 := mkHelper(0, 22, 30000, 2, false, MT_A); live2.keyctrl = [4]bool{true, false, false, false}
	free3 := &Char{playerNo: 0, helperIndex: -1, id: 23, helperType: 1, var59: 77}
	putSlot(0, 0, root); putSlot(0, 1, free1); putSlot(0, 2, live2); putSlot(0, 3, free3)
	sys.charList.creationOrder = []*Char{root, live2}
	sys.charList.runOrder = []*Char{root, live2}
	sys.charList.idMap = map[int32]*Char{1: root, 22: live2}
	hNew := root.newHelper()
	out["newhelper_reused_slot"] = hNew.helperIndex
	out["newhelper_reused_pointer_is_slot1"] = hNew == free1
	out["newhelper_slot_count_unchanged"] = len(sys.chars[0])
	out["newhelper_parent_copied"] = hNew.parentId
	out["newhelper_controller_copied"] = hNew.controller
	out["newhelper_teamside_copied"] = hNew.teamside
	out["newhelper_life_copied"] = hNew.lifeMax
	out["newhelper_localcoord_copied"] = hNew.localcoord
	out["newhelper_helperid_zero_before_param"] = hNew.helperId
	out["newhelper_prepare_called"] = hNew.prepareRounds
	out["newhelper_var_reset_by_init"] = hNew.var59
	out["newhelper_creation_order_last_is_new"] = sys.charList.creationOrder[len(sys.charList.creationOrder)-1] == hNew
	out["newhelper_children_last"] = root.children[len(root.children)-1] == hNew.id
	out["newhelper_new_id"] = hNew.id
	out["newhelper_keyctrl_default"] = hNew.keyctrl

	// Case 6: append when no free slot, and HelperMax refusal.
	resetWorld(1)
	root = mkRoot(0, 1, 1, 0); attachRoot(root)
	live1 := mkHelper(0, 2, 30000, 1, false, MT_A); live1.keyctrl = [4]bool{true, false, false, false}
	putSlot(0, 0, root); putSlot(0, 1, live1)
	sys.charList.creationOrder = []*Char{root, live1}; sys.charList.idMap = map[int32]*Char{1: root, 2: live1}
	refused := root.newHelper()
	out["newhelper_helpermax_refused_nil"] = refused == nil
	out["newhelper_helpermax_slot_count"] = len(sys.chars[0])
	out["newhelper_helpermax_creation_count"] = len(sys.charList.creationOrder)

	resetWorld(2)
	root = mkRoot(0, 1, 1, 0); attachRoot(root)
	live1 = mkHelper(0, 2, 30000, 1, false, MT_A); live1.keyctrl = [4]bool{true, false, false, false}
	putSlot(0, 0, root); putSlot(0, 1, live1)
	sys.charList.creationOrder = []*Char{root, live1}; sys.charList.idMap = map[int32]*Char{1: root, 2: live1}
	appended := root.newHelper()
	out["newhelper_appended_slot"] = appended.helperIndex
	out["newhelper_appended_slot_count"] = len(sys.chars[0])
	out["newhelper_appended_creation_last"] = sys.charList.creationOrder[len(sys.charList.creationOrder)-1] == appended

	raw, err := json.Marshal(out)
	if err != nil { fmt.Fprintln(os.Stderr, err); os.Exit(2) }
	fmt.Println("R19M_NATIVE_RESULT " + string(raw))
	_ = sort.Ints
}
'''


def build_go(files: dict[str, str]) -> str:
    char = files['char.go']
    bytecode = files['bytecode.go']
    funcs = {
        '__ADD_FUNC__': go_function(char, 'func (cl *CharList) add('),
        '__NUMHELPER_FUNC__': go_function(char, 'func (c *Char) numHelper('),
        '__HELPER_TRIGGER_FUNC__': go_function(char, 'func (c *Char) helperTrigger('),
        '__ISHELPER_FUNC__': go_function(char, 'func (c *Char) isHelper('),
        '__NEWHELPER_FUNC__': go_function(char, 'func (c *Char) newHelper() (h *Char)'),
        '__UPDATE_RUN_ORDER_FUNC__': go_function(char, 'func (cl *CharList) updateRunOrder()'),
    }
    code = GO_HARNESS
    for key, fn_text in funcs.items():
        code = code.replace(key, fn_text)
    return code


def run_native(go: Path, code: str):
    env = dict(os.environ)
    env['GO111MODULE'] = 'off'
    with tempfile.TemporaryDirectory() as tmp:
        main = Path(tmp) / 'main.go'
        main.write_text(code, encoding='utf-8')
        proc = subprocess.run([str(go), 'run', str(main)], cwd=tmp, env=env,
                              capture_output=True, text=True, timeout=180)
        if proc.returncode != 0:
            raise RuntimeError('go run failed: ' + proc.stderr[-2000:])
        for line in proc.stdout.splitlines():
            if line.startswith('R19M_NATIVE_RESULT '):
                return json.loads(line[len('R19M_NATIVE_RESULT '):])
    raise RuntimeError('native result line missing')


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--source', default=os.environ.get('R19C_REF_SOURCE') or os.environ.get('R19M_REF_SOURCE'))
    ap.add_argument('--go', default=os.environ.get('R19C_GO') or os.environ.get('R19M_GO') or 'go')
    ap.add_argument('--out', required=True)
    args = ap.parse_args()
    if not args.source:
        raise SystemExit('source path required (--source or R19C_REF_SOURCE)')
    source = Path(args.source)
    base = source / 'src' if (source / 'src').is_dir() else source
    files = load_pinned(source)
    pinned = {}
    for name in PINNED_BLOBS:
        raw = (base / name).read_bytes()
        pinned[name] = {'blobSha1': git_blob_sha1(raw), 'bytes': len(raw)}
    checks = anchor_checks(files)
    code = build_go(files)
    data = run_native(Path(args.go), code)
    result = {
        'schemaVersion': 1,
        'tool': 'R19M_Helper30000Audit',
        'referencePin': PIN,
        'evidenceGrades': {
            'nativeCases': NATIVE_GRADE,
            'fullFrameTiming': MODEL_GRADE,
            'fullEngineRun': 'not-executed',
        },
        'pinnedBlobs': pinned,
        'anchorChecks': checks,
        'anchorPassed': sum(1 for c in checks if c['ok']),
        'anchorTotal': len(checks),
        'nativeCases': {
            'caseIds': sorted(data.keys()),
            'results': data,
        },
        'notes': [
            'Native cases execute unmodified pinned Go function bodies with minimal synthetic receiver/world stubs; full Char.init/actionRun are not executed.',
            'Full frame ordering, pause gate and corpus wiring are static-source-anchor model projections documented in the audit doc.',
            'No original archive is read by this probe.',
        ],
    }
    Path(args.out).parent.mkdir(parents=True, exist_ok=True)
    Path(args.out).write_text(json.dumps(result, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')
    print(json.dumps({'anchorPassed': result['anchorPassed'], 'anchorTotal': result['anchorTotal'],
                      'nativeKeyCount': len(data)}, ensure_ascii=False))


if __name__ == '__main__':
    main()
