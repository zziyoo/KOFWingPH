#!/usr/bin/env python3
"""Native-function probe for source c/z/s logical keys, physical config and helper CMD routing.

Pinned public reference: ikemen-engine/Ikemen-GO commit
5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0.

Verifies Git blob SHA-1 of pinned source files, extracts unmodified Go type,
const and function bodies from input.go, input_sdl.go, char.go and bytecode.go,
compiles them with minimal host stubs (plus a local sdl constant package), and
executes synthetic physical keyboard / joystick input sequences.

Never reads the authorized archive. Command names inside the Go harness are
synthetic labels (G_C, G_Z, ...); raw archive names and private strings are not
embedded. Cases emitted by the Go harness have evidence grade
native-function-measured. All Go sources/build artifacts live only in a temp dir.
"""
from __future__ import annotations

import argparse
import configparser
import hashlib
import json
import os
import subprocess
import tempfile
from pathlib import Path

PIN = '5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0'
PINNED_BLOBS = {
    'input.go': '68f7f0bed4d277ee790f0c017d225ee7e3309f39',
    'input_sdl.go': '1b69268879fd3f3a3d6e9518ff7e5ea3f18a23e9',
    'common.go': 'a741eab79603480e04b31b126971a21dcec71e7c',
    'char.go': '82c17cfd35a9a404979b97f0aa708b10a441e837',
    'bytecode.go': 'f8e6981c11a59f191220192473ba185c3e5bb9f1',
    'system.go': '3d1adce48d8ad64babb590fe865af41966612029',
    'config.go': 'a898ad1b04ae2e2fc6aa9b45d3bccded8deea882',
    'compiler.go': 'd83faf938e32869c1da03ee37be7405e14140a58',
}
NATIVE_GRADE = 'native-function-measured'


def git_blob_sha1(raw: bytes) -> str:
    return hashlib.sha1(b'blob ' + str(len(raw)).encode() + b'\0' + raw).hexdigest()


def load_pinned(source: Path) -> tuple[dict[str, str], dict[str, str]]:
    base = source / 'src' if (source / 'src').is_dir() else source
    files, blobs = {}, {}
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
    return _braced(text, start, brace)


def go_struct(text: str, header: str) -> str:
    start = text.index(header)
    brace = text.index('{', start)
    return _braced(text, start, brace)


def go_const_after(text: str, marker: str) -> str:
    start = text.index(marker)
    brace = text.index('const (', start)
    end = text.index('\n)', brace) + 2
    return text[brace:end]


def _braced(text: str, start: int, brace: int) -> str:
    depth = 0
    for i in range(brace, len(text)):
        if text[i] == '{':
            depth += 1
        elif text[i] == '}':
            depth -= 1
            if depth == 0:
                return text[start:i + 1]
    raise ValueError('unterminated block at ' + str(start))


def block_after(text: str, exact_prefix: str) -> str:
    start = text.index(exact_prefix)
    brace = text.index('{', start)
    return _braced(text, start, brace)


def between(text: str, a: str, b: str) -> str:
    s = text.index(a)
    e = text.index(b, s + len(a))
    return text[s:e]


INPUT_STRUCTS = [
    'type CommandStepKey struct {',
    'type CommandKeyRemap struct {',
    'type KeyConfig struct {',
    'type InputReader struct {',
    'type InputBuffer struct {',
    'type CommandStep struct {',
    'type Command struct {',
    'type CommandList struct {',
]

INPUT_FUNCTIONS = [
    'func (ck CommandStepKey) IsDirectionPress() bool',
    'func (ck CommandStepKey) IsDirectionRelease() bool',
    'func (ck CommandStepKey) IsButtonPress() bool',
    'func (ck CommandStepKey) IsButtonRelease() bool',
    'func NewCommandKeyRemap() *CommandKeyRemap',
    'func (kc *KeyConfig) set(v [14]int)',
    'func (ir *InputReader) SocdResolution(U, D, B, F bool) (bool, bool, bool, bool)',
    'func NewInputReader() *InputReader',
    'func (ir *InputReader) Reset()',
    'func (ir *InputReader) LocalInput(in int) [14]bool',
    'func (ir *InputReader) ButtonAssistCheck(current [9]bool) [9]bool',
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
    'func (cl *CommandList) GetState(name string) bool',
    'func (cl *CommandList) Get(name string) []Command',
    'func (cl *CommandList) At(i int) []Command',
    'func (cl *CommandList) CopyList(src CommandList)',
    'func (cl *CommandList) BufReset()',
    'func GetKeyboardState(kc KeyConfig) [14]bool',
    'func GetJoystickState(kc KeyConfig) [14]bool',
    'func (cl *CommandList) InputUpdate(char *Char, controller int) bool',
    'func NormalizeAxes(axes *[6]int8) [6]float32',
]

CHAR_FUNCTIONS = [
    'func (c *Char) asf(asf AssertSpecialFlag) bool',
    'func (c *Char) command(pn, i int) bool',
    'func (c *Char) commandByName(name string) bool',
]

SDL_FUNCTIONS = [
    'func initLUTs()',
    'func StringToKey(s string) sdl.Keycode',
    'func KeyToString(k sdl.Keycode) string',
]


def anchor_checks(files: dict[str, str]) -> list[dict]:
    checks = []

    def add(name: str, file: str, ok: bool):
        checks.append({'name': name, 'file': file, 'ok': bool(ok)})

    inp = files['input.go']
    ch = files['char.go']
    bc = files['bytecode.go']
    sdl = files['input_sdl.go']
    cfg = files['config.go']
    comp = files['compiler.go']

    add('input.command_key_button_enum_order', 'input.go',
        ['CK_a', 'CK_b', 'CK_c', 'CK_x', 'CK_y', 'CK_z', 'CK_s', 'CK_d', 'CK_w', 'CK_m'] ==
        [x.strip().split()[0] for x in between(inp, '\tCK_a\n', ')\n').strip().splitlines()])

    add('input.button_parse_forces_dollar_star_false', 'input.go',
        "case 'a', 'b', 'c', 'x', 'y', 'z', 's', 'd', 'w', 'm':" in inp
        and 'dollar:     false,' in inp and 'star:       false,' in inp)

    add('input.local_input_merges_kb_joy_and_assists_czs', 'input.go',
        'c := keyIn[6] || joyIn[6]' in inp and 'z := keyIn[9] || joyIn[9]' in inp
        and 's := keyIn[10] || joyIn[10]' in inp and 'if sys.cfg.Input.ButtonAssist {' in inp
        and 'ir.ButtonAssistCheck([9]bool{a, b, c, x, y, z, s, d, w})' in inp)

    add('input.update_unpacks_buttons_6_9_10_to_c_z_s', 'input.go',
        'a, b, c := buttons[4], buttons[5], buttons[6]' in inp
        and 'x, y, z := buttons[7], buttons[8], buttons[9]' in inp
        and 's, d, w, m := buttons[10], buttons[11], buttons[12], buttons[13]' in inp
        and 'buttons = sys.aiInput[idx].Buttons()' in inp
        and 'buttons = cl.Buffer.InputReader.LocalInput(in)' in inp)

    add('input.state_ck_c_z_s_map_to_cb_zb_sb', 'input.go',
        'case CK_c:\n\t\t\treturn __.cb' in inp and 'case CK_z:\n\t\t\treturn __.zb' in inp
        and 'case CK_s:\n\t\t\treturn __.sb' in inp)

    add('input.ai_helper_non_slash_step_skipped', 'input.go',
        'if ai && isHelper {' in inp and 'MUGEN\'s internal AI can\'t use commands without the "/" symbol on helpers' in inp
        and 'if !hasSlash {\n\t\t\t\treturn\n\t\t\t}' in inp)

    add('sdl.luts_case_sensitive_and_reverse_maps', 'input_sdl.go',
        'if key, ok := StringToKeyLUT[s]; ok {' in sdl and 'return sdl.K_UNKNOWN' in sdl
        and 'sdl.K_RETURN:       "RETURN",' in sdl and 'sdl.K_c:            "c",' in sdl)

    add('config.sysset_and_load_order', 'config.go',
        'bC:       stoki(kc.C),' in cfg and 'bZ:       stoki(kc.Z),' in cfg
        and 'bS:       stoki(kc.Start),' in cfg and 'Start    string `ini:"start"`' in cfg
        and 'c.sysSet()' in cfg and 'overlayUserFirstWins(iniFile, userIniFile)' in cfg)

    add('char.default_keyctrl_root_true_helper_false', 'char.go',
        'c.keyctrl = [4]bool{true, true, true, true}' in ch
        and 'c.keyctrl = [4]bool{false, false, false, true}' in ch)

    add('char.command_checks_keyctrl0_then_curbuftime_and_aicheat', 'char.go',
        'if !c.keyctrl[0] || c.cmd == nil {\n\t\treturn false' in ch
        and 'for _, c := range cl {\n\t\tif c.curbuftime > 0 {\n\t\t\treturn true' in ch
        and 'if !c.asf(ASF_noaicheat) && c.controller < 0 && len(cl) > 0 {' in ch
        and 'if c.helperIndex != 0 || multiStep || multiKey {' in ch)

    add('char.tick_keyctrl0_creates_independent_cmd_and_buffer', 'char.go',
        'if c.keyctrl[0] {\n\t\t\tc.cmd = make([]CommandList, len(sys.chars))\n\t\t\tc.cmd[0].Buffer = NewInputBuffer()' in ch
        and 'c.cmd[i].CopyList(sys.chars[c.playerNo][0].cmd[i])' in ch
        and 'c.cmd = sys.chars[c.playerNo][0].cmd' in ch)

    add('char.command_update_helper_own_list_guard', 'char.go',
        'if (c.helperIndex == 0 || c.helperIndex > 0 && &c.cmd[0] != &root.cmd[0]) &&' in ch
        and 'c.cmd[i].Step(c.controller < 0, helperbug, hpbuf, pausebuf, extratime)' in ch)

    add('char.newhelper_copies_playerNo_and_controller', 'char.go',
        'h = newChar(c.playerNo, hidx)' in ch and 'h.controller = c.controller' in ch
        and 'h.init(c.playerNo, hidx)' in ch)

    add('bytecode.helper_keyctrl_sets_index_m_minus_1', 'bytecode.go',
        'm := e.run(c).ToI()' in bc and 'if m > 0 && m <= int32(len(h.keyctrl)) {' in bc
        and 'h.keyctrl[m-1] = true' in bc)

    oc_body = between(bc, '\t\tcase OC_command:\n', '\t\tcase OC_selfcommand:')
    add('bytecode.oc_command_uses_cmd_redir_and_char_command', 'bytecode.go',
        'if c.cmd != nil && cmdName.vtype == VT_String {' in oc_body
        and 'redir = oc.ss.sb.playerNo' in oc_body and 'pno = c.ss.sb.playerNo' in oc_body
        and 'cmdPos, found := c.cmd[redir].Names[cmdName.ToS()]' in oc_body
        and 'ok = found && c.command(pno, cmdPos)' in oc_body)

    add('compiler.command_literal_checked_at_compile_time', 'compiler.go',
        'if _, ok := c.cmdl.Names[c.token]; !ok {' in comp and '"Command doesn\'t exist: " + c.token' in comp)

    return checks


def build_go_source(files: dict[str, str], fixtures: dict) -> tuple[str, str]:
    sdl_src = files['input_sdl.go']
    init_body = go_function(sdl_src, 'func initLUTs()')
    import re
    keys = sorted(set(re.findall(r'sdl\.(K_[A-Za-z0-9_]+)', init_body)) | {'K_UNKNOWN'})
    buttons = []
    for b in re.findall(r'sdl\.(CONTROLLER_BUTTON_[A-Z_]+)', init_body):
        if b not in buttons:
            buttons.append(b)
    sdl_lines = ['package sdl', '', 'type Keycode int', 'type Keymod int', 'type GameControllerButton int', '',
                 'const (', '\tK_UNKNOWN Keycode = 0']
    for i, k in enumerate(keys, start=100):
        if k != 'K_UNKNOWN':
            sdl_lines.append(f'\t{k} Keycode = {i}')
    sdl_lines.append(')')
    sdl_lines.append('')
    sdl_lines.append('const (')
    for i, b in enumerate(buttons):
        sdl_lines.append(f'\t{b} GameControllerButton = {i}')
    sdl_lines.append(')')
    sdl_pkg = '\n'.join(sdl_lines) + '\n'

    types = ('type InputBits int16\n\ntype CommandKey byte\n\n' +
             '\n\n'.join(go_struct(files['input.go'], h) for h in INPUT_STRUCTS))
    ck_block = go_const_after(files['input.go'], 'type CommandKey byte')
    ib_block = go_const_after(files['input.go'], 'type InputBits int16')
    asf_block = go_const_after(files['char.go'], 'type AssertSpecialFlag uint64')
    in_funcs = '\n\n'.join(go_function(files['input.go'], h) for h in INPUT_FUNCTIONS)
    common_funcs = '\n\n'.join(go_function(files['common.go'], h)
                               for h in ('func Min[', 'func Max[', 'func Abs['))
    ch_funcs = '\n\n'.join(go_function(files['char.go'], h) for h in CHAR_FUNCTIONS)
    sdl_funcs = '\n\n'.join(go_function(sdl_src, h) for h in SDL_FUNCTIONS)
    ownership_block = block_after(files['char.go'], '\tif c.cmd == nil {\n\t\tif c.keyctrl[0] {')
    helper_keyctrl_slice = between(files['bytecode.go'], '\t\tcase helper_keyctrl:\n', '\t\tcase helper_id:').split('\n', 1)[1]
    oc_command_body = between(files['bytecode.go'], '\t\tcase OC_command:\n', '\t\tcase OC_selfcommand:').split('\n', 1)[1]

    repl = {
        '__FIXTURES_CONST__': 'const fixturesJSONConst = ' + json.dumps(json.dumps(fixtures)),
        '__TYPES__': types,
        '__CK_BLOCK__': ck_block,
        '__IB_BLOCK__': ib_block,
        '__ASF_BLOCK__': asf_block,
        '__COMMON_FUNCS__': common_funcs,
        '__INPUT_FUNCS__': in_funcs,
        '__CHAR_FUNCS__': ch_funcs,
        '__SDL_FUNCS__': sdl_funcs,
        '__OWNERSHIP_BLOCK__': ownership_block,
        '__HELPER_KEYCTRL_SLICE__': helper_keyctrl_slice,
        '__OC_COMMAND_BODY__': oc_command_body,
    }
    out = MAIN_TEMPLATE
    for k, v in repl.items():
        out = out.replace(k, v)
    return sdl_pkg, out


def run_probe(source: Path, go_bin: str, default_config: Path | None = None) -> dict:
    files, blobs = load_pinned(source)
    base = source / 'src' if (source / 'src').is_dir() else source
    dp = default_config or (base / 'resources' / 'defaultConfig.ini')
    parser = configparser.ConfigParser()
    parser.optionxform = str
    parser.read(dp, encoding='utf-8')
    low = {k.lower(): v for k, v in parser.items('Keys_P1')}
    low_j = {k.lower(): v for k, v in parser.items('Joystick_P1')}
    low_2 = {k.lower(): v for k, v in parser.items('Keys_P2')}
    order14 = ('up', 'down', 'left', 'right', 'a', 'b', 'c', 'x', 'y', 'z', 'start', 'd', 'w', 'menu')
    ba = parser.get('Input', 'ButtonAssist', fallback='1')
    socd = parser.get('Input', 'SOCDResolution', fallback='4')
    fixtures = {
        'keysP1': {k: low[k] for k in order14},
        'joyP1': {k: low_j[k] for k in order14},
        'keysP2': {k: low_2[k] for k in order14},
        'buttonAssistDefault': int(ba),
        'socdDefault': int(socd),
    }

    sdl_pkg, main_go = build_go_source(files, fixtures)
    with tempfile.TemporaryDirectory(prefix='r19o_probe_') as td:
        tmp = Path(td)
        (tmp / 'go.mod').write_text('module probe\n\ngo 1.23\n', encoding='utf-8')
        (tmp / 'sdl').mkdir()
        (tmp / 'sdl' / 'sdl.go').write_text(sdl_pkg, encoding='utf-8')
        (tmp / 'main.go').write_text(main_go, encoding='utf-8')
        env = dict(os.environ)
        env['CGO_ENABLED'] = '0'
        proc = subprocess.run([go_bin, 'run', '.'], cwd=tmp, env=env,
                              capture_output=True, text=True, timeout=180)
        if proc.returncode != 0:
            import re as _re
            nums = [int(m.group(1)) for m in _re.finditer(r'main\.go:(\d+)', proc.stderr)]
            lines = main_go.splitlines()
            ctx = []
            for n in nums[:5]:
                for i in range(max(1, n - 6), min(len(lines), n + 4) + 1):
                    ctx.append(f'{i}: {lines[i-1]}')
            raise RuntimeError('go probe failed:\n' + proc.stderr[-4000:] + '\n' + '\n'.join(ctx))
        result = json.loads(proc.stdout)
    result['reference'] = PIN
    result['evidenceGrade'] = NATIVE_GRADE
    result['pinnedBlobs'] = blobs
    result['defaultConfigSource'] = 'pinned defaultConfig.ini [Keys_P1]/[Joystick_P1]/[Keys_P2]/[Input]'
    result['anchors'] = anchor_checks(files)
    result['anchorSummary'] = {
        'total': len(result['anchors']),
        'passed': sum(1 for a in result['anchors'] if a['ok']),
    }
    if result['anchorSummary']['passed'] != result['anchorSummary']['total']:
        bad = [a['name'] for a in result['anchors'] if not a['ok']]
        raise AssertionError('failed source anchors: ' + repr(bad))
    return result


MAIN_TEMPLATE = r'''package main

import (
    "encoding/json"
    "fmt"
    "math"
    "os"
    "reflect"
    "strings"

    sdl "probe/sdl"
)

type Error string
func (e Error) Error() string { return string(e) }

type Key = sdl.Keycode

type probeCfgInput struct {
    ButtonAssist bool
    XinputTriggerSensitivity float32
    ControllerStickSensitivity float32
    SOCDResolution int
}
type probeCfg struct{ Input probeCfgInput }

type Input struct {
    maxJoys int
    joyPresent map[int]bool
    joyAxes map[int][6]float32
    joyBtns map[int][]byte
}
func (in Input) GetMaxJoystickCount() int { return in.maxJoys }
func (in Input) IsJoystickPresent(joy int) bool { return in.joyPresent[joy] }
func (in Input) GetJoystickAxes(joy int) [6]float32 { return in.joyAxes[joy] }
func (in Input) GetJoystickButtons(joy int) []byte { return in.joyBtns[joy] }

var input Input

var KeyToStringLUT map[sdl.Keycode]string
var StringToKeyLUT map[string]sdl.Keycode
var ButtonToStringLUT map[int]string
var buttonOrder []sdl.GameControllerButton
var StringToButtonLUT map[string]int

type probeAIInput struct{ out [14]bool; updates int }
func (a *probeAIInput) Update(level float32) { a.updates++ }
func (a *probeAIInput) Buttons() [14]bool { return a.out }

type probeReplay struct{}
func (r *probeReplay) readReplayInput(c int) [14]bool { return [14]bool{} }
func (r *probeReplay) readReplayInputAnalog(c int) [6]int8 { return [6]int8{} }
type probeNet struct{}
func (r *probeNet) readNetInput(c int) [14]bool { return [14]bool{} }
func (r *probeNet) readNetInputAnalog(c int) [6]int8 { return [6]int8{} }
type probeRollback struct{ session *int }
func (r *probeRollback) readRollbackInput(c int) [14]bool { return [14]bool{} }
func (r *probeRollback) readRollbackInputAnalog(c int) [6]int8 { return [6]int8{} }

type bcStackImpl struct{ items []BytecodeValue }
func (b *bcStackImpl) Push(v BytecodeValue) { b.items = append(b.items, v) }
func (b *bcStackImpl) Pop() BytecodeValue {
    v := b.items[len(b.items)-1]
    b.items = b.items[:len(b.items)-1]
    return v
}
func (b *bcStackImpl) PushB(x bool) { b.items = append(b.items, BytecodeValue{vtype: VT_Bool, b: x}) }

type BytecodeValue struct { vtype int; s string; b bool }
const VT_String = 1
const VT_Bool = 2
func (v BytecodeValue) ToS() string { return v.s }

type probeSys struct {
    cfg probeCfg
    paused bool
    middleMatch bool
    keyState map[Key]bool
    keyConfig []KeyConfig
    joystickConfig []KeyConfig
    inputRemap [16]int
    aiInput []*probeAIInput
    aiLevel [16]float32
    chars [][]*Char
    replayFile *probeReplay
    netConnection *probeNet
    rollback probeRollback
    bcStack bcStackImpl
}
func (s *probeSys) middleOfMatch() bool { return s.middleMatch }
func (s *probeSys) appendToConsole(msg string) {}
var sys probeSys

func Btoi(b bool) int32 { if b { return 1 }; return 0 }
func LogMessage(format string, a ...any) {}

type AssertSpecialFlag uint64

__ASF_BLOCK__

type CharGlobalInfo struct{ ikemenver [2]int }
type probeSB struct{ playerNo int }
type probeSS struct{ sb probeSB }

type Char struct {
    keyctrl [4]bool
    cmd []CommandList
    ss probeSS
    controller int
    playerNo int
    helperIndex int
    cpucmd int32
    inputFlag InputBits
    inputShift [][2]int
    fbFlip bool
    analogAxes [6]float32
    assertFlag AssertSpecialFlag
    ikemenver [2]int
}
func (c *Char) stWgi() *CharGlobalInfo { return &CharGlobalInfo{ikemenver: c.ikemenver} }

__TYPES__

__CK_BLOCK__

__IB_BLOCK__

type probeExp struct{ val int32 }
type probeVal struct{ x int32 }
func (e probeExp) run(c *Char) probeVal { return probeVal{e.val} }
func (v probeVal) ToI() int32 { return v.x }

__COMMON_FUNCS__

__SDL_FUNCS__

__INPUT_FUNCS__

__CHAR_FUNCS__

// ---- probe-only driver glue (not engine functions) ----

func runCmdOwnershipTick(c *Char) {
    __OWNERSHIP_BLOCK__
}

func runHelperKeyctrl(h *Char, exp []probeExp) {
    c := h
    _ = c
    switch 1 {
    case 1:
        __HELPER_KEYCTRL_SLICE__
    }
}

func runOCCommand(c *Char, name string) bool {
    oc := c
    sys.bcStack.items = nil
    sys.bcStack.Push(BytecodeValue{vtype: VT_String, s: name})
    __OC_COMMAND_BODY__
    v := sys.bcStack.Pop()
    return v.b
}

func resetHost() {
    sys.cfg = probeCfg{Input: probeCfgInput{
        ButtonAssist: false,
        XinputTriggerSensitivity: 0.5,
        ControllerStickSensitivity: 0.5,
        SOCDResolution: 4,
    }}
    sys.paused = false
    sys.middleMatch = true
    sys.keyState = map[Key]bool{}
    sys.aiInput = make([]*probeAIInput, 4)
    for i := range sys.aiInput { sys.aiInput[i] = &probeAIInput{} }
    sys.replayFile = nil
    sys.netConnection = nil
    sys.rollback = probeRollback{}
    sys.inputRemap = [16]int{}
    for i := range sys.inputRemap { sys.inputRemap[i] = i }
    sys.aiLevel = [16]float32{8, 8, 8, 8}
    initLUTs()
    input.maxJoys = 1
    input.joyPresent = map[int]bool{0: true}
    input.joyAxes = map[int][6]float32{0: {}}
    input.joyBtns = map[int][]byte{0: make([]byte, len(buttonOrder))}
}

func buildKeyConfig(entries map[string]string, joy int, isJoy bool) KeyConfig {
    order := []string{"up","down","left","right","a","b","c","x","y","z","start","d","w","menu"}
    var v [14]int
    for i, k := range order {
        if isJoy { v[i] = StringToButtonLUT[entries[k]] } else { v[i] = int(StringToKey(entries[k])) }
    }
    var kc KeyConfig
    kc.set(v)
    kc.Joy = joy
    return kc
}

func addCmd(cl *CommandList, name, spec string) {
    cm := newCommand()
    cm.name = name
    cm.maxtime = 1
    cm.maxbuftime = 1
    cm.maxsteptime = 1
    cm.buffer_hitpause = true
    cm.buffer_pauseend = true
    cm.buffer_shared = true
    err := cm.ReadCommandSymbols(spec, NewCommandKeyRemap())
    if err != nil { panic("parse " + spec + ": " + err.Error()) }
    cm.ApplyBackwardCompatibility("fixture")
    cl.Add(*cm)
}

func templateList() CommandList {
    cl := NewCommandList(NewInputBuffer())
    addCmd(cl, "G_C", "c")
    addCmd(cl, "G_Z", "z")
    addCmd(cl, "G_S", "s")
    addCmd(cl, "G_Y", "y")
    for _, s := range []string{"a","b","c","x","y","z","s","$F","$B","$U","$D"} { addCmd(cl, "G_P11", s) }
    for _, s := range []string{"/a","/b","/c","/x","/y","/z","/s","/$F","/$B","/$U","/$D"} { addCmd(cl, "G_H11", s) }
    addCmd(cl, "G_CHZ", "y+b")
    addCmd(cl, "G_CHZ", "z")
    addCmd(cl, "G_CHC", "x+a+y")
    addCmd(cl, "G_CHC", "c")
    addCmd(cl, "G_HOLDC", "/$c")
    addCmd(cl, "G_HOLDC_PLAIN", "/c")
    return *cl
}

var trackedNames = []string{"G_C","G_Z","G_S","G_P11","G_H11","G_Y","G_CHZ","G_CHC","G_HOLDC","G_HOLDC_PLAIN"}

type charSnap struct {
    CurBuf map[string][]int32 `json:"curBuf"`
    ByName map[string]bool `json:"byName"`
    ViaOC map[string]bool `json:"viaOC"`
    KeyBuf map[string]int32 `json:"keyBuf"`
    BufCB int32 `json:"cb"`
    BufZB int32 `json:"zb"`
    BufSB int32 `json:"sb"`
}

func snapChar(c *Char) charSnap {
    s := charSnap{CurBuf: map[string][]int32{}, ByName: map[string]bool{}, ViaOC: map[string]bool{}, KeyBuf: map[string]int32{}}
    for _, n := range trackedNames {
        cl := c.cmd[c.playerNo].Get(n)
        arr := make([]int32, len(cl))
        for i := range cl { arr[i] = cl[i].curbuftime }
        s.CurBuf[n] = arr
        s.ByName[n] = c.commandByName(n)
        s.ViaOC[n] = runOCCommand(c, n)
    }
    ib := c.cmd[0].Buffer
    s.BufCB, s.BufZB, s.BufSB = ib.cb, ib.zb, ib.sb
    s.KeyBuf = map[string]int32{"a": ib.ab, "b": ib.bb, "c": ib.cb, "x": ib.xb, "y": ib.yb, "z": ib.zb, "s": ib.sb}
    return s
}

func setupHumanHelper() (*Char, *Char) {
    root := &Char{playerNo: 0, helperIndex: 0, controller: 0, keyctrl: [4]bool{true,true,true,true}}
    tmpl := templateList()
    root.cmd = make([]CommandList, 2)
    for i := range root.cmd {
        root.cmd[i].Buffer = NewInputBuffer()
        root.cmd[i].CopyList(tmpl)
        root.cmd[i].BufReset()
    }
    sys.chars = make([][]*Char, 2)
    sys.chars[0] = []*Char{root}
    h := &Char{playerNo: 0, helperIndex: 1, controller: 0, keyctrl: [4]bool{false,false,false,true}}
    runHelperKeyctrl(h, []probeExp{{val: 1}})
    h.cmd = nil
    runCmdOwnershipTick(h)
    h.ss.sb.playerNo = 0
    return root, h
}

func stepChar(c *Char) {
    helperbug := c.helperIndex != 0 && c.ikemenver[0] == 0 && c.ikemenver[1] == 0
    if c.cmd[0].InputUpdate(c, c.controller) {
        for i := range c.cmd {
            c.cmd[i].Step(c.controller < 0, helperbug, false, false, 0)
        }
    }
}

func holdState(phys []string, joyPress string, joyAxis float32) {
    sys.keyState = map[Key]bool{}
    for _, p := range phys { sys.keyState[StringToKey(p)] = true }
    axes := [6]float32{}
    axes[5] = joyAxis
    btns := make([]byte, len(buttonOrder))
    if joyPress != "" {
        target := StringToButtonLUT[joyPress]
        for i, b := range buttonOrder { if int(b) == target { btns[i] = 1 } }
    }
    input.joyAxes[0] = axes
    input.joyBtns[0] = btns
}

func main() {
    var fixtures struct {
        KeysP1 map[string]string `json:"keysP1"`
        JoyP1 map[string]string `json:"joyP1"`
        KeysP2 map[string]string `json:"keysP2"`
        ButtonAssistDefault int `json:"buttonAssistDefault"`
        SocdDefault int `json:"socdDefault"`
    }
    __FIXTURES_CONST__
    if err := json.Unmarshal([]byte(fixturesJSONConst), &fixtures); err != nil { panic(err) }
    out := map[string]any{}
    resetHost()

    // 1. LUT and StringToKey semantics
    lut := map[string]any{}
    stringCases := []string{"c","z","d","s","x","a","b","y","RETURN","RSHIFT","return","Not used"}
    sc := map[string]any{}
    for _, s := range stringCases {
        k := StringToKey(s)
        sc[s] = map[string]any{
            "keyToString": KeyToString(k),
            "equalsC": k == StringToKey("c"),
            "equalsZ": k == StringToKey("z"),
            "equalsD": k == StringToKey("d"),
            "equalsS": k == StringToKey("s"),
            "equalsEnter": k == StringToKey("RETURN"),
            "isUnknown": k == sdl.K_UNKNOWN,
        }
    }
    lut["stringToKey"] = sc
    blut := map[string]int{}
    for _, t := range []string{"RT","RB","START","A","B","X","Y","LB","LT"} { blut[t] = StringToButtonLUT[t] }
    lut["stringToButton"] = blut
    kcP1 := buildKeyConfig(fixtures.KeysP1, -1, false)
    lut["keyConfigP1SlotIndices"] = map[string]int{
        "bA": 4, "bB": 5, "bC": 6, "bX": 7, "bY": 8, "bZ": 9, "bS": 10,
    }
    lut["p1BCSymIsPhysicalC"] = kcP1.bC == int(StringToKey("c")) && StringToKey("c") != StringToKey("z")
    lut["p1BZSymIsPhysicalD"] = kcP1.bZ == int(StringToKey("d"))
    lut["p1BSSymIsEnter"] = kcP1.bS == int(StringToKey("RETURN"))
    lut["buttonAssistDefaultFromConfig"] = fixtures.ButtonAssistDefault
    lut["socdDefaultFromConfig"] = fixtures.SocdDefault
    out["lut"] = lut

    // 2. Helper ownership & keyctrl=1 native execution
    resetHost()
    root, h := setupHumanHelper()
    own := map[string]any{
        "helperKeyctrl0AfterKeyctrlParam1": h.keyctrl[0],
        "helperKeyctrlOtherFlags": []bool{h.keyctrl[1], h.keyctrl[2]},
        "helperKeyctrl3Default": h.keyctrl[3],
        "helperOwnCmdSliceDistinctFromRoot": &h.cmd[0] != &root.cmd[0],
        "helperBufferDistinctFromRoot": h.cmd[0].Buffer != root.cmd[0].Buffer,
        "helperCmd1SharesHelperBuffer": h.cmd[1].Buffer == h.cmd[0].Buffer,
        "namesCopiedFromRoot": len(h.cmd[0].Names) == len(root.cmd[0].Names),
    }
    h2 := &Char{playerNo: 0, helperIndex: 2, controller: 0}
    runCmdOwnershipTick(h2)
    own["keyctrl0HelperSharesRootSlice"] = &h2.cmd[0] == &root.cmd[0]
    out["ownership"] = own

    kbCfg := buildKeyConfig(fixtures.KeysP1, -1, false)
    joyDisabled := buildKeyConfig(fixtures.JoyP1, -1, true)

    // 3. Keyboard physical mapping (ButtonAssist explicitly off to isolate raw mapping)
    kbResults := map[string]any{}
    for _, phys := range []string{"c","d","z","s","x","a","b","RETURN"} {
        resetHost()
        sys.keyConfig = []KeyConfig{kbCfg}
        sys.joystickConfig = []KeyConfig{joyDisabled}
        _, hh := setupHumanHelper()
        holdState([]string{phys}, "", 0)
        stepChar(hh)
        t1 := snapChar(hh)
        holdState(nil, "", 0)
        stepChar(hh)
        t2 := snapChar(hh)
        kbResults[phys] = map[string]any{"pressTick": t1, "releaseNextTick": t2}
    }
    out["keyboardPhys"] = kbResults

    // 4. Joystick physical -> LocalInput -> CMD
    joyResults := map[string]any{}
    for _, jc := range []struct{id string; btn string; axisIdx int; axisVal float32}{
        {"RT_axis5", "", 5, 1.0}, {"RT_wrong_axis4_control", "", 4, 1.0},
        {"RB_button", "RB", -1, 0.0}, {"START_button", "START", -1, 0.0}, {"A_button", "A", -1, 0.0},
    } {
        resetHost()
        sys.keyConfig = []KeyConfig{kbCfg}
        sys.joystickConfig = []KeyConfig{buildKeyConfig(fixtures.JoyP1, 0, true)}
        _, hh := setupHumanHelper()
        holdState(nil, jc.btn, 0)
        if jc.axisIdx >= 0 {
            ax := [6]float32{}
            ax[jc.axisIdx] = jc.axisVal
            input.joyAxes[0] = ax
        }
        stepChar(hh)
        joyResults[jc.id] = snapChar(hh)
    }
    out["joystickPhys"] = joyResults

    // 5. ButtonAssist (native LocalInput inside InputUpdate)
    runAssistSeq := func(id string, assist bool, paused bool, inMatch bool, seq []string) map[string]any {
        resetHost()
        sys.cfg.Input.ButtonAssist = assist
        sys.paused = paused
        sys.middleMatch = inMatch
        sys.keyConfig = []KeyConfig{kbCfg}
        sys.joystickConfig = []KeyConfig{joyDisabled}
        _, hh := setupHumanHelper()
        snaps := []charSnap{}
        for _, held := range seq {
            phys := []string{}
            if held != "" { phys = strings.Split(held, "+") }
            holdState(phys, "", 0)
            stepChar(hh)
            snaps = append(snaps, snapChar(hh))
        }
        return map[string]any{"id": id, "ticks": snaps}
    }
    out["assist"] = []map[string]any{
        runAssistSeq("assist_off_1tick_tap", false, false, true, []string{"c","","",""}),
        runAssistSeq("assist_on_1tick_tap", true, false, true, []string{"c","","",""}),
        runAssistSeq("assist_on_c_then_x", true, false, true, []string{"c","x","",""}),
        runAssistSeq("assist_paused_1tick_tap", true, true, true, []string{"c","","",""}),
        runAssistSeq("assist_outside_match_tap", true, false, false, []string{"c","","",""}),
    }

    // 6. Slash-dollar equivalence and hold traces
    cSlashDollar := newCommand()
    cSlashDollar.ReadCommandSymbols("/$c", NewCommandKeyRemap())
    cSlashPlain := newCommand()
    cSlashPlain.ReadCommandSymbols("/c", NewCommandKeyRemap())
    out["slashDollarEqualsPlainSlash"] = reflect.DeepEqual(cSlashDollar.steps, cSlashPlain.steps) &&
        !cSlashDollar.steps[0].keys[0].dollar && cSlashDollar.steps[0].keys[0].slash

    {
        resetHost()
        sys.keyConfig = []KeyConfig{kbCfg}
        sys.joystickConfig = []KeyConfig{joyDisabled}
        _, hh := setupHumanHelper()
        trace := []charSnap{}
        for _, held := range []string{"c","c","c","c","","","RETURN","RETURN","RETURN","",""} {
            p := []string{}
            if held != "" { p = []string{held} }
            holdState(p, "", 0)
            stepChar(hh)
            trace = append(trace, snapChar(hh))
        }
        out["holdTrace"] = trace
    }

    // 7. Chord and group name separation
    chordCases := map[string]any{}
    for _, tc := range []struct{id string; phys []string}{
        {"phys_d_only", []string{"d"}}, {"phys_c_only", []string{"c"}},
        {"phys_s_plus_x_chord_y_b", []string{"s","x"}},
        {"phys_a_z_s_three_chord_x_a_y", []string{"a","z","s"}},
    } {
        resetHost()
        sys.keyConfig = []KeyConfig{kbCfg}
        sys.joystickConfig = []KeyConfig{joyDisabled}
        _, hh := setupHumanHelper()
        holdState(tc.phys, "", 0)
        stepChar(hh)
        chordCases[tc.id] = snapChar(hh)
    }
    out["chords"] = chordCases

    // 8. AI branch, AI helper non-slash buffering restriction, AI cheat, keyctrl[0] gate
    gates := map[string]any{}
    {
        resetHost()
        sys.keyConfig = []KeyConfig{kbCfg}
        sys.joystickConfig = []KeyConfig{joyDisabled}
        _, hh := setupHumanHelper()
        hh.controller = -1
        hh.cpucmd = -1
        holdState([]string{"c"}, "", 0)
        stepChar(hh)
        gates["ai_controller_physical_c_ignored_empty_ai"] = snapChar(hh)

        resetHost()
        sys.keyConfig = []KeyConfig{kbCfg}
        sys.joystickConfig = []KeyConfig{joyDisabled}
        _, hh2 := setupHumanHelper()
        hh2.controller = -1
        hh2.cpucmd = -1
        sys.aiInput[0].out[6] = true
        holdState(nil, "", 0)
        stepChar(hh2)
        gates["ai_controller_ai_button_slot6_c_non_slash_vs_slash"] = snapChar(hh2)

        resetHost()
        sys.keyConfig = []KeyConfig{kbCfg}
        sys.joystickConfig = []KeyConfig{joyDisabled}
        _, hh3 := setupHumanHelper()
        hh3.controller = -1
        hh3.cpucmd = int32(hh3.cmd[0].Names["G_Z"])
        gates["ai_cheat_helper_G_Z_curbuf0"] = map[string]any{
            "byName": hh3.commandByName("G_Z"),
            "viaOC": runOCCommand(hh3, "G_Z"),
            "otherSingleName": hh3.commandByName("G_C"),
        }
        hh3.assertFlag = ASF_noaicheat
        gates["ai_cheat_with_noaiCheat_flag"] = map[string]any{
            "byName": hh3.commandByName("G_Z"),
            "viaOC": runOCCommand(hh3, "G_Z"),
        }
        hh3.assertFlag = 0
        hh3.controller = 0
        gates["human_controller_with_cpucmd_set"] = map[string]any{"byName": hh3.commandByName("G_Z")}
    }
    {
        resetHost()
        sys.keyConfig = []KeyConfig{kbCfg}
        sys.joystickConfig = []KeyConfig{joyDisabled}
        _, hh := setupHumanHelper()
        holdState([]string{"c"}, "", 0)
        stepChar(hh)
        before := hh.commandByName("G_C")
        hh.keyctrl[0] = false
        gates["keyctrl0_cleared_after_buffer"] = map[string]any{
            "before": before, "byNameAfter": hh.commandByName("G_C"), "viaOCAfter": runOCCommand(hh, "G_C"),
            "curBufStillPositive": hh.cmd[0].Commands[hh.cmd[0].Names["G_C"]][0].curbuftime > 0,
        }
    }
    out["gates"] = gates

    // 9. Runtime lookup of an unregistered name returns false via OC_command
    {
        resetHost()
        _, hh := setupHumanHelper()
        out["unregisteredNameOC"] = runOCCommand(hh, "G_UNREGISTERED_NAME")
    }

    enc := json.NewEncoder(os.Stdout)
    if err := enc.Encode(out); err != nil { panic(err) }
}
'''


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--source', required=True, help='pinned source root (or src dir)')
    ap.add_argument('--go', default='go', help='go executable')
    ap.add_argument('--output', help='write JSON to this path instead of stdout')
    args = ap.parse_args()
    res = run_probe(Path(args.source), args.go)
    text = json.dumps(res, ensure_ascii=False, indent=2, sort_keys=True) + '\n'
    if args.output:
        Path(args.output).write_bytes(text.encode('utf-8'))
    else:
        print(text)


if __name__ == '__main__':
    main()
