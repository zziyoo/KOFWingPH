#!/usr/bin/env python3
"""Native-function probe for command (CMD) parsing and clock semantics.

Pinned public reference: ikemen-engine/Ikemen-GO commit
5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0.

The probe verifies Git blob SHA-1 of the fixed source files, extracts the
unmodified Go function bodies from input.go/common.go, compiles them with
minimal type/stub scaffolding, and runs synthetic command fixtures.  It never
reads the authorized original archive; no archive names, command names or
private source excerpts are embedded here.

Evidence grade of cases emitted by the Go harness: native-function-measured.
The generated Go file and temporary build directory are not committed.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import subprocess
import tempfile
from pathlib import Path

PIN = '5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0'
PINNED_BLOBS = {
    'input.go': '68f7f0bed4d277ee790f0c017d225ee7e3309f39',
    'common.go': 'a741eab79603480e04b31b126971a21dcec71e7c',
    'char.go': '82c17cfd35a9a404979b97f0aa708b10a441e837',
    'compiler.go': 'd83faf938e32869c1da03ee37be7405e14140a58',
    'compiler_functions.go': '59d2e42218b59e916875348ceba8140f5f42ae17',
    'system.go': '3d1adce48d8ad64babb590fe865af41966612029',
}
NATIVE_GRADE = 'native-function-measured'


def git_blob_sha1(raw: bytes) -> str:
    return hashlib.sha1(b'blob ' + str(len(raw)).encode() + b'\0' + raw).hexdigest()


def load_pinned(source: Path) -> tuple[dict[str, str], dict[str, str]]:
    base = source / 'src' if (source / 'src').is_dir() else source
    files = {}
    blobs = {}
    for name, expected in PINNED_BLOBS.items():
        raw = (base / name).read_bytes()
        got = git_blob_sha1(raw)
        if got != expected:
            raise ValueError(f'not pinned {PIN}: {name} blob {got} != {expected}')
        blobs[name] = got
        files[name] = raw.decode('utf-8')
    return files, blobs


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


INPUT_FUNCTIONS = [
    'func (ck CommandStepKey) IsDirectionPress() bool',
    'func (ck CommandStepKey) IsDirectionRelease() bool',
    'func (ck CommandStepKey) IsButtonPress() bool',
    'func (ck CommandStepKey) IsButtonRelease() bool',
    'func NewCommandKeyRemap() *CommandKeyRemap',
    'func NewInputReader() *InputReader',
    'func (ir *InputReader) Reset()',
    'func NewInputBuffer() *InputBuffer',
    'func (ib *InputBuffer) Reset()',
    'func (ib *InputBuffer) updateInputTime(',
    'func (__ *InputBuffer) State(ck CommandStepKey) int32',
    'func (ib *InputBuffer) StateCharge(ck CommandStepKey) int32',
    'func (c *Command) GreaterCheckFail(i int, ibuf *InputBuffer) bool',
    'func newCommand() *Command',
    'func (c *Command) ReadCommandSymbols(',
    'func (c *Command) AutoGreaterExpand()',
    'func (c *Command) ApplyBackwardCompatibility(',
    'func (c *Command) Clear(bufreset bool)',
    'func (c *Command) Step(',
    'func (cs *CommandStep) IsSingleDirection() bool',
    'func (cs *CommandStep) IsDirToButton(next CommandStep) bool',
    'func (cs CommandStep) EqualSteps(n CommandStep) bool',
    'func NewCommandList(cb *InputBuffer) *CommandList',
    'func (cl *CommandList) ClearName(name string)',
    'func (cl *CommandList) Step(',
    'func (cl *CommandList) Add(c Command)',
    'func (cl *CommandList) Assert(name string, time int32) bool',
    'func (cl *CommandList) GetState(name string) bool',
    'func (cl *CommandList) Get(name string) []Command',
    'func (cl *CommandList) At(i int) []Command',
]

COMMON_FUNCTIONS = [
    'func Min[',
    'func Max[',
    'func Abs[',
]


def anchor_checks(files: dict[str, str]) -> list[dict]:
    checks = []

    def add(name: str, file: str, ok: bool):
        checks.append({'name': name, 'file': file, 'ok': bool(ok)})

    inp = files['input.go']
    common = files['common.go']
    char = files['char.go']
    comp = files['compiler.go']
    system = files['system.go']

    ncl = go_function(inp, 'func NewCommandList(')
    add('input.commandlist_defaults', 'input.go',
        'DefaultTime:           15' in ncl and 'DefaultStepTime:       -1' in ncl
        and 'DefaultAutoGreater:    true' in ncl and 'DefaultBufferTime:     1' in ncl
        and 'DefaultBufferHitpause: true' in ncl and 'DefaultBufferPauseEnd: true' in ncl
        and 'DefaultBufferShared:   true' in ncl)

    read = go_function(inp, 'func (c *Command) ReadCommandSymbols(')
    add('input.parse_and_or_mutually_exclusive', 'input.go',
        'Cannot use both \'+\' and \'|\' in the same command step' in read
        and 'cs.orLogic = true' in read and 'keyParts = strings.Split(stepkeys, "|")' in read
        and 'keyParts = strings.Split(stepkeys, "+")' in read)
    add('input.parse_prefix_symbols_and_charge', 'input.go',
        "case '>':" in read and "case '~':" in read and "case '/':" in read
        and "case '$':" in read and "case '*':" in read
        and 'parseChargeTime()' in read and "'$' and '*' symbols cannot be used together" in read)
    add('input.parse_directions_buttons_diagonals', 'input.go',
        "case 'B', 'D', 'F', 'L', 'R', 'U', 'N':" in read
        and "case 'a', 'b', 'c', 'x', 'y', 'z', 's', 'd', 'w', 'm':" in read
        and 'CK_UB' in read and 'CK_DR' in read and 'kr.a' in read and 'kr.m' in read)
    add('input.looporder_forward_only_for_dir_to_button_chains', 'input.go',
        'c.steps[i-1].IsDirToButton(c.steps[i])' in read
        and 'Forward order for an entire "IsDirToButton" sequence' in read
        and 'Reverse order for the rest' in read)

    ag = go_function(inp, 'func (c *Command) AutoGreaterExpand()')
    add('input.autogreater_expands_repeated_single_directions', 'input.go',
        'if !c.autogreater || len(c.steps) < 2' in ag
        and 'Expand repeat into ">~X, >X"' in ag and 'greater: true' in ag and 'tilde:  !curr.keys[0].tilde' in ag)

    compat = go_function(inp, 'func (c *Command) ApplyBackwardCompatibility(')
    add('input.compat_slash_propagates_only_and_steps', 'input.go',
        'if step.orLogic {' in compat and 'continue // Didn\'t exist in Mugen' in compat
        and 'slash propagated to whole step' in compat)
    add('input.compat_hold_only_forces_buftime_one', 'input.go',
        'holdOnly := true' in compat and 'if !k.slash {' in compat
        and 'holdOnly && c.maxbuftime != 1' in compat and 'c.maxbuftime = 1' in compat)

    state = go_function(inp, 'func (__ *InputBuffer) State(')
    add('input.state_press_hold_release_dollar_star_branches', 'input.go',
        'if !ck.tilde && simple {' in state and 'if !ck.tilde && star {' in state
        and 'if !ck.tilde && dollar {' in state and 'if ck.tilde && simple {' in state)
    charge = go_function(inp, 'func (ib *InputBuffer) StateCharge(')
    add('input.statecharge_release_uses_previous_counter', 'input.go',
        'ignoreRecent := func(buf int32) int32' in charge and 'return ib.Up' in charge
        and 'return ib.ap' in charge and 'return ib.Ub' in charge)

    step = go_function(inp, 'func (c *Command) Step(')
    add('input.step_buffer_flags_gate_extra_time', 'input.go',
        'if !c.buffer_hitpause {\n\t\thpbuf = false\n\t\textratime = 0' in step
        and 'if !c.buffer_pauseend {\n\t\tpausebuf = false\n\t\textratime = 0' in step
        and 'if c.curbuftime > 0 && !hpbuf && !pausebuf {' in step)
    add('input.step_helper_ai_requires_slash_for_mugen_helpers', 'input.go',
        'MUGEN\'s internal AI can\'t use commands without the "/" symbol on helpers' in step
        and 'if ai && isHelper {' in step and 'if !hasSlash {\n\t\t\t\treturn\n\t\t\t}' in step)
    add('input.step_time_window_and_buffer_after_complete', 'input.go',
        'if c.curtime < c.maxtime' in step and 'c.curbuftime = Max(c.curbuftime, c.maxbuftime+extratime)' in step
        and 'c.completeframe = len(c.completed) > 0 && c.completed[len(c.completed)-1]' in step)
    add('input.step_slash_vs_press_or_release_and_charge', 'input.go',
        'if k.slash {\n\t\t\t\t\tkeyOk = t > 0' in step
        and 'keyOk = t == 1' in step
        and 'k.chargetime > 1 && ibuf.StateCharge(k) < k.chargetime' in step)

    cl_step = go_function(inp, 'func (cl *CommandList) Step(')
    add('input.commandlist_step_clears_duplicates_by_name', 'input.go',
        'cl.Commands[i][j].Step(cl.Buffer, ai, isHelper, hpbuf, pausebuf, extratime)' in cl_step
        and 'completed[cl.Commands[i][j].name] = true' in cl_step
        and 'cl.ClearName(name)' in cl_step)
    cn = go_function(inp, 'func (cl *CommandList) ClearName(')
    add('input.clearname_only_shared_incomplete_siblings', 'input.go',
        'if !cmd.completeframe && cmd.buffer_shared && cmd.name == name' in cn
        and 'cmd.Clear(false)' in cn)
    add('input.add_groups_same_name_variants', 'input.go',
        'cl.Commands[i] = append(cl.Commands[i], c)' in go_function(inp, 'func (cl *CommandList) Add('))

    ccmd = go_function(char, 'func (c *Char) command(')
    add('char.command_buffer_truth_and_keyctrl_gate', 'char.go',
        'if !c.keyctrl[0] || c.cmd == nil' in ccmd and 'if c.curbuftime > 0 {' in ccmd
        and 'return true' in ccmd and 'c.controller < 0 && len(cl) > 0' in ccmd)

    loader = comp[comp.index('for _, is := range cmds {'):comp.index('// Reset string pool')]
    add('compiler.defaults_first_remap_first', 'compiler.go',
        'case "defaults":\n\t\t\t// Read default command parameters\n\t\t\tif defaults {' in comp
        and 'case "remap":' in comp and 'if remap {' in comp)
    add('compiler.command_sections_prefix_and_defaults', 'compiler.go',
        'if len(name) >= 7 && name[:7] == "command"' in comp
        and 'cm.maxtime = c.cmdl.DefaultTime' in loader
        and 'cm.maxbuftime = c.cmdl.DefaultBufferTime' in loader
        and 'cm.maxsteptime = c.cmdl.DefaultStepTime' in loader
        and 'is.ReadI32("time", &cm.maxtime)' in loader
        and 'is.ReadI32("steptime", &cm.maxsteptime)' in loader
        and 'if cm.maxsteptime <= 0 {\n\t\t\tcm.maxsteptime = cm.maxtime' in loader
        and 'if is.ReadI32("buffer.time", &i32) {\n\t\t\tcm.maxbuftime = Max(1, i32)' in loader
        and 'is.ReadBool("buffer.hitpause", &cm.buffer_hitpause)' in loader
        and 'is.ReadBool("buffer.pauseend", &cm.buffer_pauseend)' in loader
        and 'is.ReadBool("buffer.shared", &cm.buffer_shared)' in loader)
    add('compiler.mugen_compat_only_when_ikemenver_zero', 'compiler.go',
        'if gi.ikemenver[0] == 0 && gi.ikemenver[1] == 0 {\n\t\t\tcm.ApplyBackwardCompatibility(gi.name)' in comp)
    add('compiler.parse_errors_mugen_ignore_only_with_flag', 'compiler.go',
        'if sys.ignoreMostErrors && gi.ikemenver[0] == 0 && gi.ikemenver[1] == 0' in comp
        and 'Mugen characters ignore command definition errors' in comp)

    cu = go_function(char, 'func (cl *CharList) commandUpdate()')
    add('char.command_update_hitpause_and_pauseend_windows', 'char.go',
        'if c.hitPause() && c.gi().constants["input.pauseonhitpause"].ToF() != 0' in cu
        and 'hpbuf = true' in cu
        and 'if c.stWgi().ikemenver[0] == 0 && c.stWgi().ikemenver[1] == 0 && c.stWgi().mugenver[0] != 1' in cu
        and 'winbuf = true' in cu
        and 'if !act && sys.supertime <= sys.superendcmdbuftime' in cu
        and 'if !act && sys.pausetime <= sys.pauseendcmdbuftime' in cu
        and 'extratime := Btoi(hpbuf || pausebuf) + Btoi(winbuf)' in cu
        and 'helperbug := c.helperIndex != 0 && c.stWgi().ikemenver[0] == 0 && c.stWgi().ikemenver[1] == 0' in cu
        and 'c.cmd[i].Step(c.controller < 0, helperbug, hpbuf, pausebuf, extratime)' in cu)

    pause = go_function(char, 'func (c *Char) setPauseTime(')
    add('char.pause_movetime_clamped_caller_only', 'char.go',
        'c.pauseMovetime = Max(0, movetime)' in pause and 'if c.pauseMovetime > pausetime' in pause
        and 'c.pauseMovetime = 0' in pause and 'sys.pauseendcmdbuftime = 0' in pause)
    action = go_function(system, 'func (s *System) action()')
    add('system.pause_timers_decrement_before_char_action', 'system.go',
        action.index('if s.supertime > 0 {\n\t\t\ts.supertime--') < action.index('s.charList.action()')
        and action.index('} else if s.pausetime > 0 {\n\t\t\ts.pausetime--') < action.index('s.charList.action()'))

    add('common.min_max_abs_unmodified', 'common.go',
        'func Min[' in common and 'func Max[' in common and 'func Abs[' in common)
    return checks


GO_PRELUDE = r'''
package main

import (
    "encoding/json"
    "fmt"
    "math"
    "os"
    "sort"
    "strings"
)

type Error string
func (e Error) Error() string { return string(e) }

type probeSys struct{}
var sys probeSys
var compatLogs []string
func (probeSys) appendToConsole(s string) { compatLogs = append(compatLogs, s) }
func LogMessage(format string, a ...any) { compatLogs = append(compatLogs, fmt.Sprintf(format, a...)) }

type CommandKeyRemap struct { a, b, c, x, y, z, s, d, w, m CommandKey }
type InputReader struct { SocdAllow [4]bool; SocdFirst [4]bool; ButtonAssistBuffer [9]bool }
type InputBuffer struct {
    InputReader                            *InputReader
    Bb, Db, Fb, Ub, Lb, Rb, Nb             int32
    ab, bb, cb, xb, yb, zb, sb, db, wb, mb int32
    Bp, Dp, Fp, Up, Lp, Rp, Np             int32
    ap, bp, cp, xp, yp, zp, sp, dp, wp, mp int32
}
type CommandKey byte
const (
    CK_U CommandKey = iota; CK_D; CK_B; CK_F; CK_L; CK_R
    CK_UB; CK_UF; CK_DB; CK_DF; CK_UL; CK_UR; CK_DL; CK_DR; CK_N
    CK_a; CK_b; CK_c; CK_x; CK_y; CK_z; CK_s; CK_d; CK_w; CK_m
)
type CommandStepKey struct { key CommandKey; slash, tilde, dollar, star bool; chargetime int32 }
type CommandStep struct { keys []CommandStepKey; greater bool; orLogic bool }
type Command struct {
    name string; steps []CommandStep
    maxtime, curtime int32; maxbuftime, curbuftime int32; maxsteptime, cursteptime int32
    autogreater bool; buffer_hitpause, buffer_pauseend, buffer_shared bool
    completeframe bool; completed []bool; stepTimers []int32; loopOrder []int
}
type CommandList struct {
    Buffer *InputBuffer; Names map[string]int; Commands [][]Command
    DefaultTime, DefaultStepTime int32; DefaultAutoGreater bool
    DefaultBufferTime int32; DefaultBufferHitpause, DefaultBufferPauseEnd, DefaultBufferShared bool
}

__COMMON_FUNCS__

__INPUT_FUNCS__

// ---- probe-only helpers (not extracted engine code) ----

func keyName(k CommandKey) string {
    names := []string{"CK_U","CK_D","CK_B","CK_F","CK_L","CK_R","CK_UB","CK_UF","CK_DB","CK_DF","CK_UL","CK_UR","CK_DL","CK_DR","CK_N","CK_a","CK_b","CK_c","CK_x","CK_y","CK_z","CK_s","CK_d","CK_w","CK_m"}
    if int(k) < 0 || int(k) >= len(names) { return fmt.Sprintf("CK_%d", int(k)) }
    return names[k]
}

func keySnap(k CommandStepKey) map[string]any {
    return map[string]any{
        "key": keyName(k.key), "slash": k.slash, "tilde": k.tilde,
        "dollar": k.dollar, "star": k.star, "chargeTime": k.chargetime,
    }
}

func parseSnap(cm *Command) map[string]any {
    steps := make([]map[string]any, 0, len(cm.steps))
    for _, st := range cm.steps {
        keys := make([]map[string]any, 0, len(st.keys))
        for _, k := range st.keys { keys = append(keys, keySnap(k)) }
        steps = append(steps, map[string]any{"greater": st.greater, "orLogic": st.orLogic, "keys": keys})
    }
    order := append([]int(nil), cm.loopOrder...)
    return map[string]any{
        "steps": steps, "stepCount": len(steps), "loopOrder": order,
        "maxtime": cm.maxtime, "maxbuftime": cm.maxbuftime, "maxsteptime": cm.maxsteptime,
        "autoGreater": cm.autogreater, "bufferHitpause": cm.buffer_hitpause,
        "bufferPauseend": cm.buffer_pauseend, "bufferShared": cm.buffer_shared,
    }
}

func mkCmd(cmdstr string, maxtime, buftime, steptime int32, autogreater, hitpause, pauseend, shared bool) (*Command, error) {
    cm := newCommand()
    cm.name = "probe"
    cm.maxtime, cm.maxbuftime, cm.maxsteptime = maxtime, buftime, steptime
    cm.autogreater, cm.buffer_hitpause, cm.buffer_pauseend, cm.buffer_shared = autogreater, hitpause, pauseend, shared
    err := cm.ReadCommandSymbols(cmdstr, NewCommandKeyRemap())
    return cm, err
}

func heldFromString(s string) [14]bool {
    var b [14]bool
    if strings.TrimSpace(s) != "" {
        for _, part := range strings.Split(s, ",") {
            p := strings.TrimSpace(part)
            switch p {
            case "U": b[0] = true
            case "D": b[1] = true
            case "L", "B": b[2] = true
            case "R", "F": b[3] = true
            case "a": b[4] = true
            case "b": b[5] = true
            case "c": b[6] = true
            case "x": b[7] = true
            case "y": b[8] = true
            case "z": b[9] = true
            case "s": b[10] = true
            case "d": b[11] = true
            case "w": b[12] = true
            case "m": b[13] = true
            }
        }
    }
    return b
}

func applyHeld(ib *InputBuffer, held string) {
    b := heldFromString(held)
    U, D, L, R := b[0], b[1], b[2], b[3]
    a, bb, c, x, y, z := b[4], b[5], b[6], b[7], b[8], b[9]
    s, d, w, m := b[10], b[11], b[12], b[13]
    B, F := L, R
    ib.updateInputTime(U, D, L, R, B, F, a, bb, c, x, y, z, s, d, w, m)
}

func ibSnap(ib *InputBuffer) map[string]any {
    return map[string]any{
        "Ub": ib.Ub, "Db": ib.Db, "Bb": ib.Bb, "Fb": ib.Fb, "Lb": ib.Lb, "Rb": ib.Rb, "Nb": ib.Nb,
        "ab": ib.ab, "bb": ib.bb, "cb": ib.cb, "xb": ib.xb, "yb": ib.yb, "zb": ib.zb,
        "sb": ib.sb, "db": ib.db, "wb": ib.wb, "mb": ib.mb,
        "ap": ib.ap, "Up": ib.Up, "Fp": ib.Fp,
    }
}

func cmdSnap(cm *Command) map[string]any {
    completed := make([]int, 0, len(cm.completed))
    for i, v := range cm.completed { if v { completed = append(completed, i) } }
    timers := make([]int32, len(cm.stepTimers))
    copy(timers, cm.stepTimers)
    return map[string]any{
        "completeframe": cm.completeframe, "curtime": cm.curtime, "curbuftime": cm.curbuftime,
        "completed": completed, "stepTimers": timers,
    }
}

type tickSpec struct { held string; hpbuf, pausebuf bool; extratime int32; ai, isHelper bool }

func parseCase(id, cmdstr string, autogreater bool) map[string]any {
    cm, err := mkCmd(cmdstr, 15, 1, 15, autogreater, true, true, true)
    out := map[string]any{"id": id, "error": ""}
    if err != nil { out["error"] = err.Error() } else { out["parsed"] = parseSnap(cm) }
    return out
}

func compatCase(id, cmdstr string, maxtime, buftime, steptime int32) map[string]any {
    cm, err := mkCmd(cmdstr, maxtime, buftime, steptime, true, true, true, true)
    out := map[string]any{"id": id, "parseError": ""}
    if err != nil { out["parseError"] = err.Error(); return out }
    out["before"] = parseSnap(cm)
    compatLogs = nil
    cm.ApplyBackwardCompatibility("probe_char")
    out["after"] = parseSnap(cm)
    out["logCount"] = len(compatLogs)
    return out
}

func runSingle(id, cmdstr string, maxtime, buftime, steptime int32, autogreater, hitpause, pauseend, shared bool, ticks []tickSpec) map[string]any {
    ib := NewInputBuffer()
    cm, err := mkCmd(cmdstr, maxtime, buftime, steptime, autogreater, hitpause, pauseend, shared)
    if err != nil { return map[string]any{"id": id, "parseError": err.Error()} }
    rows := make([]map[string]any, 0, len(ticks))
    for i, t := range ticks {
        applyHeld(ib, t.held)
        cm.Step(ib, t.ai, t.isHelper, t.hpbuf, t.pausebuf, t.extratime)
        row := map[string]any{"tick": i + 1, "held": t.held, "hpbuf": t.hpbuf, "pausebuf": t.pausebuf,
            "extratime": t.extratime, "ai": t.ai, "isHelper": t.isHelper, "cmd": cmdSnap(cm), "buffer": ibSnap(ib)}
        rows = append(rows, row)
    }
    return map[string]any{"id": id, "parsed": parseSnap(cm), "ticks": rows}
}

func stateCase(id, cmdstr string, heldSeq []string) map[string]any {
    ib := NewInputBuffer()
    cm, err := mkCmd(cmdstr, 1, 1, 1, true, true, true, true)
    if err != nil { return map[string]any{"id": id, "parseError": err.Error()} }
    st := cm.steps[0]
    key := st.keys[0]
    rows := []map[string]any{}
    for i, held := range heldSeq {
        applyHeld(ib, held)
        rows = append(rows, map[string]any{"tick": i + 1, "held": held,
            "state": ib.State(key), "stateCharge": ib.StateCharge(key), "buffer": ibSnap(ib)})
    }
    return map[string]any{"id": id, "key": keySnap(key), "ticks": rows}
}

func gapSweep(cmdstr string, maxtime, buftime, steptime int32, maxGap int) []map[string]any {
    rows := []map[string]any{}
    for gap := 0; gap <= maxGap; gap++ {
        ib := NewInputBuffer()
        cm, err := mkCmd(cmdstr, maxtime, buftime, steptime, true, true, true, true)
        if err != nil { rows = append(rows, map[string]any{"gap": gap, "error": err.Error()}); continue }
        applyHeld(ib, "F")
        cm.Step(ib, false, false, false, false, 0)
        firstDone := cmdSnap(cm)
        var atSecond map[string]any
        for t := 0; t < gap; t++ {
            applyHeld(ib, "")
            cm.Step(ib, false, false, false, false, 0)
        }
        applyHeld(ib, "a")
        cm.Step(ib, false, false, false, false, 0)
        atSecond = cmdSnap(cm)
        rows = append(rows, map[string]any{"gapNeutralTicks": gap, "secondPressTick": gap + 2,
            "firstTick": firstDone, "secondTick": atSecond})
    }
    return rows
}

type variantSpec struct { cmdstr string; maxtime, buftime, steptime int32; hitpause, pauseend, shared bool }

func runList(id string, variants []variantSpec, ticks []tickSpec) map[string]any {
    cl := NewCommandList(NewInputBuffer())
    for _, v := range variants {
        cm, err := mkCmd(v.cmdstr, v.maxtime, v.buftime, v.steptime, true, v.hitpause, v.pauseend, v.shared)
        if err != nil { return map[string]any{"id": id, "parseError": err.Error()} }
        cm.name = "grp"
        cl.Add(*cm)
    }
    rows := []map[string]any{}
    for i, t := range ticks {
        applyHeld(cl.Buffer, t.held)
        cl.Step(t.ai, t.isHelper, t.hpbuf, t.pausebuf, t.extratime)
        snaps := []map[string]any{}
        for j := range cl.Commands {
            for k := range cl.Commands[j] {
                snaps = append(snaps, cmdSnap(&cl.Commands[j][k]))
            }
        }
        rows = append(rows, map[string]any{"tick": i + 1, "held": t.held,
            "groupState": cl.GetState("grp"), "variants": snaps, "buffer": ibSnap(cl.Buffer)})
    }
    return map[string]any{"id": id, "variantCount": len(cl.Commands[0]), "ticks": rows}
}

func main() {
    out := map[string]any{"grade": "native-function-measured"}

    out["parseCases"] = []map[string]any{
        parseCase("single_press_a", "a", true),
        parseCase("dollar_direction_F", "$F", true),
        parseCase("slash_hold_a", "/a", true),
        parseCase("slash_hold_F", "/F", true),
        parseCase("release_a", "~a", true),
        parseCase("charge_release_a", "~5a", true),
        parseCase("and_step_slash_propagation", "/D+a", true),
        parseCase("or_step_slash_no_propagation", "/D|a", true),
        parseCase("dir_to_button_same_tick", "F,a", true),
        parseCase("multi_step_buttons", "a,b", true),
        parseCase("greater_step", "F,>a", true),
        parseCase("autogreater_repeated_direction", "F,F", true),
        parseCase("no_autogreater_repeated_direction", "F,F", false),
        parseCase("invalid_plus_and_or", "F|a+b", true),
        parseCase("invalid_empty_second_step", "F,", true),
    }

    out["compatCases"] = []map[string]any{
        compatCase("compat_slash_and_step_buftime5", "/D+a", 15, 5, 15),
        compatCase("compat_slash_or_step_buftime5", "/D|a", 15, 5, 15),
        compatCase("compat_hold_only_a_buftime5", "/a", 15, 5, 15),
        compatCase("compat_single_a_buftime5", "a", 15, 5, 15),
        compatCase("compat_archive_slash_F_buftime1", "/F", 1, 1, 1),
    }

    out["stateCases"] = []map[string]any{
        stateCase("state_press_a", "a", []string{"a", "a", "", "", "a"}),
        stateCase("state_slash_a", "/a", []string{"a", "a", "a", "", ""}),
        stateCase("state_release_a", "~a", []string{"", "a", "a", "", "a"}),
        stateCase("state_charge_release_5a", "~5a", []string{"a", "a", "a", "a", "a", "", "a"}),
        stateCase("state_dollar_F", "$F", []string{"F", "F", "F,B", "F,B", "", "F"}),
    }

    out["singleCases"] = []map[string]any{
        runSingle("single_press_time1_buf1", "a", 1, 1, 1, true, true, true, true, []tickSpec{
            {held: "a"}, {held: "a"}, {held: ""}, {held: "a"},
        }),
        runSingle("single_press_time15_buf1", "a", 15, 1, 15, true, true, true, true, []tickSpec{
            {held: "a"}, {held: "a"}, {held: ""},
        }),
        runSingle("single_press_time1_buf3", "a", 1, 3, 1, true, true, true, true, []tickSpec{
            {held: "a"}, {held: "a"}, {held: "a"}, {held: "a"}, {held: ""}, {held: "a"},
        }),
        runSingle("slash_hold_a_buf1", "/a", 1, 1, 1, true, true, true, true, []tickSpec{
            {held: "a"}, {held: "a"}, {held: "a"}, {held: ""}, {held: "a"},
        }),
        runSingle("release_tilde_a", "~a", 1, 1, 1, true, true, true, true, []tickSpec{
            {held: "a"}, {held: "a"}, {held: ""}, {held: ""},
        }),
        runSingle("charge_release_5a_pass", "~5a", 1, 1, 1, true, true, true, true, []tickSpec{
            {held: "a"}, {held: "a"}, {held: "a"}, {held: "a"}, {held: "a"}, {held: ""},
        }),
        runSingle("charge_release_5a_short", "~5a", 1, 1, 1, true, true, true, true, []tickSpec{
            {held: "a"}, {held: "a"}, {held: "a"}, {held: "a"}, {held: ""},
        }),
        runSingle("dir_to_button_F_a_same_tick", "F,a", 3, 1, 3, true, true, true, true, []tickSpec{
            {held: "F,a"}, {held: ""},
        }),
        runSingle("buttons_a_b_same_tick", "a,b", 3, 1, 3, true, true, true, true, []tickSpec{
            {held: "a,b"}, {held: ""}, {held: "a"}, {held: "b"},
        }),
        runSingle("greater_F_then_a_clean", "F,>a", 3, 1, 3, true, true, true, true, []tickSpec{
            {held: "F"}, {held: "a"}, {held: ""},
        }),
        runSingle("greater_F_then_a_plus_b_extra", "F,>a", 3, 1, 3, true, true, true, true, []tickSpec{
            {held: "F"}, {held: "a,b"}, {held: ""},
        }),
        runSingle("helper_ai_no_slash_a", "a", 1, 1, 1, true, true, true, true, []tickSpec{
            {held: "a", ai: true, isHelper: true}, {held: ""},
        }),
        runSingle("helper_ai_with_slash_a", "/a", 1, 1, 1, true, true, true, true, []tickSpec{
            {held: "a", ai: true, isHelper: true}, {held: ""},
        }),
        runSingle("ai_root_no_slash_a", "a", 1, 1, 1, true, true, true, true, []tickSpec{
            {held: "a", ai: true, isHelper: false}, {held: ""},
        }),
    }

    out["pauseCases"] = []map[string]any{
        runSingle("hitpause_buffered_with_extra", "a", 1, 1, 1, true, true, true, true, []tickSpec{
            {held: "a", hpbuf: true, extratime: 1},
            {held: "", hpbuf: true, extratime: 1},
            {held: "", hpbuf: true, extratime: 1},
            {held: "", hpbuf: false, extratime: 0},
            {held: "", hpbuf: false, extratime: 0},
        }),
        runSingle("hitpause_buffer_disabled", "a", 1, 1, 1, true, false, true, true, []tickSpec{
            {held: "a", hpbuf: true, extratime: 1},
            {held: "", hpbuf: true, extratime: 1},
            {held: "", hpbuf: false, extratime: 0},
        }),
        runSingle("pauseend_buffered_with_extra", "a", 1, 1, 1, true, true, true, true, []tickSpec{
            {held: "a", pausebuf: true, extratime: 1},
            {held: "", pausebuf: true, extratime: 1},
            {held: "", pausebuf: false, extratime: 0},
            {held: "", pausebuf: false, extratime: 0},
        }),
        runSingle("pauseend_buffer_disabled", "a", 1, 1, 1, true, true, false, true, []tickSpec{
            {held: "a", pausebuf: true, extratime: 1},
            {held: "", pausebuf: true, extratime: 1},
            {held: "", pausebuf: false, extratime: 0},
        }),
        runSingle("winmugen_extra_frame_plus_hitpause", "a", 1, 1, 1, true, true, true, true, []tickSpec{
            {held: "a", hpbuf: true, extratime: 2},
            {held: "", hpbuf: true, extratime: 2},
            {held: "", hpbuf: false, extratime: 0},
            {held: "", hpbuf: false, extratime: 0},
            {held: "", hpbuf: false, extratime: 0},
        }),
    }

    out["windowSweeps"] = map[string]any{
        "F_a_time2_step2": gapSweep("F,a", 2, 1, 2, 5),
        "F_a_time10_step2": gapSweep("F,a", 10, 1, 2, 5),
        "F_a_time5_step5": gapSweep("F,a", 5, 1, 5, 7),
        "F_a_time10_step10": gapSweep("F,a", 10, 1, 10, 11),
        "F_a_time3_step10": gapSweep("F,a", 3, 1, 10, 5),
    }

    sharedTicks := []tickSpec{
        {held: "D"},
        {held: "a"},
        {held: "b"},
        {held: ""},
    }
    out["listCases"] = []map[string]any{
        runList("shared_true_variant_cleared", []variantSpec{
            {cmdstr: "a", maxtime: 5, buftime: 1, steptime: 5, hitpause: true, pauseend: true, shared: true},
            {cmdstr: "D,b", maxtime: 5, buftime: 1, steptime: 5, hitpause: true, pauseend: true, shared: true},
        }, sharedTicks),
        runList("shared_false_variant_kept", []variantSpec{
            {cmdstr: "a", maxtime: 5, buftime: 1, steptime: 5, hitpause: true, pauseend: true, shared: false},
            {cmdstr: "D,b", maxtime: 5, buftime: 1, steptime: 5, hitpause: true, pauseend: true, shared: false},
        }, sharedTicks),
        runList("same_name_or_variants", []variantSpec{
            {cmdstr: "a", maxtime: 1, buftime: 1, steptime: 1, hitpause: true, pauseend: true, shared: true},
            {cmdstr: "b", maxtime: 1, buftime: 1, steptime: 1, hitpause: true, pauseend: true, shared: true},
        }, []tickSpec{{held: "b"}, {held: ""}, {held: "a"}}),
    }

    enc := json.NewEncoder(os.Stdout)
    enc.SetIndent("", "  ")
    if err := enc.Encode(out); err != nil {
        panic(err)
    }
    _ = math.MaxInt32
    _ = sort.Ints
}
'''


def build_go(files: dict[str, str]) -> str:
    common = '\n\n'.join(go_function(files['common.go'], h) for h in COMMON_FUNCTIONS)
    inp = '\n\n'.join(go_function(files['input.go'], h) for h in INPUT_FUNCTIONS)
    prelude = GO_PRELUDE.replace('__COMMON_FUNCS__', common).replace('__INPUT_FUNCS__', inp)
    # Ensure unquoted package-level syntax; Go formatting is handled by gofmt via build.
    return prelude


def run_go(go_exe: Path, code: str, dump_go: Path | None = None) -> dict:
    with tempfile.TemporaryDirectory(prefix='r19n_go_') as tmp:
        folder = Path(tmp)
        (folder / 'main.go').write_text(code, encoding='utf-8')
        if dump_go:
            dump_go.write_text(code, encoding='utf-8')
        proc = subprocess.run([str(go_exe), 'run', 'main.go'], cwd=folder, capture_output=True, timeout=240)
        if proc.returncode != 0:
            err = proc.stderr.decode('utf-8', 'replace')
            raise RuntimeError('Go probe build/run failed:\n' + err[:8000])
        return json.loads(proc.stdout.decode('utf-8'))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--source', required=True, help='pinned Ikemen-GO src directory')
    parser.add_argument('--go', required=True, help='go executable')
    parser.add_argument('--out', required=True)
    parser.add_argument('--dump-go', default='')
    args = parser.parse_args()

    files, blobs = load_pinned(Path(args.source))
    checks = anchor_checks(files)
    failed = [c for c in checks if not c['ok']]
    if failed:
        raise SystemExit('anchor check failed: ' + json.dumps(failed))
    native = run_go(Path(args.go), build_go(files), Path(args.dump_go) if args.dump_go else None)
    doc = {
        'pin': PIN,
        'evidenceGrade': NATIVE_GRADE,
        'pinnedBlobs': blobs,
        'anchorChecks': checks,
        'anchorTotal': len(checks),
        'native': native,
    }
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(doc, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(f'wrote {out} anchors={len(checks)} parse={len(native["parseCases"])} compat={len(native["compatCases"])} '
          f'state={len(native["stateCases"])} single={len(native["singleCases"])} pause={len(native["pauseCases"])}')


if __name__ == '__main__':
    main()
