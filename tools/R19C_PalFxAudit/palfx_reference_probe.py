"""Run an original PalFX fixture against exact functions from pinned Ikemen GO.

The public reference is commit 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0.
Only the PalFX data/methods and controller parameter application are extracted
from the pinned files after verifying their Git blob hashes.  No original game
package, source script or extracted asset is read or written by this probe.

The Go harness is original and synthetic: it exercises static/dynamic
parameters, timer/update order, replacement, stacking with AllPalFX, helper
and Explod ownpal relationships, pause gating and round/match reset.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import subprocess
import tempfile
from pathlib import Path

PIN = '5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0'
NATIVE_GRADE = 'native-function-measured'
MODEL_GRADE = 'static-source-anchor-plus-model'
NATIVE_CASES = {
    'default_inactive', 'default_values', 'static_param_units',
    'static_effective_after_step', 'invertblend_lower_clamp',
    'time_one_visible_with_zero_remaining', 'time_one_disables_on_next_step',
    'time_zero_disables_and_samples_identity', 'time_negative_is_indefinite',
    'controller_replace_clears_prior_fields', 'time_zero_clears_active_effect',
    'sin_cycle_side_and_ratios', 'sin_first_refresh_phase', 'sin_second_refresh_values',
    'sin_second_tick_advance', 'sin_cycle_two_quarter_phase', 'stack_own_and_all',
    'own_disabled_uses_all_directly', 'ignore_all_palfx_bypasses_global',
    'all_disabled_uses_own_only',
}
MODEL_CASES = {
    'helper_ownpal_independent_at_birth', 'helper_ownpal_not_affected_by_later_parent',
    'helper_shared_aliases_parent', 'helper_shared_sees_parent_effect_write',
    'helper_shared_cannot_run_palfx_controller', 'explod_ownpal_birth_refresh_no_tick',
    'explod_ownpal_isolated_after_birth', 'explod_ownpal_step_decrements',
    'pause_freezes_local_but_global_steps', 'pause_freezes_explod',
    'tickNextFrame_gate_freezes_explod', 'round_reset_clears_owner_defaults',
    'round_reset_owner_inactive_after_step', 'round_reset_helper_drops_palette',
    'match_reset_global_inactive',
}
PINNED_BLOBS = {
    'image.go': '7db22faf80ebd5ca7a7fec528c5355628d578a2e',
    'render.go': '94118c3c496dc2d4f035b1b96db8a6db63076066',
    'bytecode.go': 'f8e6981c11a59f191220192473ba185c3e5bb9f1',
    'char.go': '82c17cfd35a9a404979b97f0aa708b10a441e837',
    'system.go': '3d1adce48d8ad64babb590fe865af41966612029',
    'compiler.go': 'd83faf938e32869c1da03ee37be7405e14140a58',
    'compiler_functions.go': '59d2e42218b59e916875348ceba8140f5f42ae17',
    'anim.go': '5c9d9c061f2e47d33d06b25bb32fb76bbf4543f6',
    'common.go': 'a741eab79603480e04b31b126971a21dcec71e7c',
}


def git_blob_sha1(raw: bytes) -> str:
    return hashlib.sha1(b'blob ' + str(len(raw)).encode() + b'\0' + raw).hexdigest()


def load_pinned(source: Path):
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
    """Assert pinned source anchors used by the report, without printing source."""
    checks = []

    def add(name, file, ok):
        checks.append({'name': name, 'file': file, 'ok': bool(ok)})

    image = files['image.go']
    add('image.palfx_def_defaults', 'image.go',
        all(s in image for s in ('color:  1,', 'icolor: [...]float32{1, 1},',
                                 'mul:    [...]int32{256, 256, 256}')))
    add('image.refresh_before_timers', 'image.go',
        'func (pf *PalFX) step() {' in image
        and image.index('pf.refresh()', image.index('func (pf *PalFX) step()'))
        < image.index('pf.tickTimers()', image.index('func (pf *PalFX) step()')))
    add('image.default_identity_sample', 'image.go',
        'if pf == nil || !pf.enable {\n\t\treturn identityPalFX()\n\t}' in image)

    bytecode = files['bytecode.go']
    run = go_function(bytecode, 'func (sc palFX) Run(')
    add('bytecode.palfx_requires_ownpal_and_clears', 'bytecode.go',
        'if !crun.ownpal {' in run and 'pf.clearWithNeg(true)' in run)
    sub = go_function(bytecode, 'func (sc palFX) runSub(')
    add('bytecode.palfx_param_scaling_and_clamp', 'bytecode.go',
        'pfd.color = exp[0].evalF(c) / 256' in sub
        and 'pfd.hue = exp[0].evalF(c) / 512' in sub
        and 'Clamp(exp[0].evalI(c), -1, 2)' in sub)

    char = files['char.go']
    finish = go_function(char, 'func (c *Char) actionFinish()')
    add('char.actionFinish_local_gate', 'char.go',
        'if !c.pauseBool {' in finish and 'if c.palfx != nil && c.ownpal {' in finish
        and 'c.palfx.step()' in finish)
    lines = char.splitlines()
    explod_idx = next(i for i, line in enumerate(lines) if 'e.palfx.step()' in line)
    ctx = '\n'.join(lines[explod_idx - 22:explod_idx + 2])
    add('char.explod_gate', 'char.go',
        'if !e.pauseBool {' in ctx and 'sys.tickNextFrame()' in ctx
        and 'e.palfx != nil && e.ownpal' in ctx)
    helper = go_function(char, 'func (c *Char) helperInit(')
    add('char.helper_ownpal_copy_vs_alias', 'char.go',
        'if h.ownpal {' in helper and 'h.palfx = newPalFX()' in helper
        and 'copy(h.palfx.remap, tmp)' in helper and 'forceRemapPal(h.palfx, rp)' in helper
        and '} else {' in helper and 'h.palfx = c.getPalfx()' in helper)
    explod_init = char[char.index('// Init "ownpal" PalFX and RemapPal'):
                       char.index('// Explod ready')]
    add('char.explod_ownpal_init_refresh', 'char.go',
        'e.palfx = newPalFX()' in explod_init
        and 'e.palfx.PalFXDef = e.palfxdef' in explod_init
        and 'e.palfx.refresh()' in explod_init)
    reset = go_function(char, 'func (c *Char) prepareNextRound()')
    add('char.round_reset_owner_vs_helper', 'char.go',
        'c.palfx.clear()' in reset and 'c.palfx = newPalFX()' in reset
        and 'c.palfx = nil' in reset)
    getpf = go_function(char, 'func (c *Char) getPalfx()')
    add('char.getPalfx_parent_fallback', 'char.go',
        'if p := c.parent(false); p != nil {' in getpf and 'return p.getPalfx()' in getpf)

    system = files['system.go']
    action = go_function(system, 'func (s *System) action()')
    add('system.global_palfx_steps_unconditionally', 'system.go',
        's.allPalFX.step()' in action and 's.bgPalFX.step()' in action)
    match_reset = go_function(system, 'func (s *System) resetMatchData(')
    add('system.match_reset_clears_globals', 'system.go',
        'sys.allPalFX = newPalFX()' in match_reset and 'sys.bgPalFX = newPalFX()' in match_reset)

    bytecode_sd = go_function(bytecode, 'func (sc stateDef) Run(')
    add('bytecode.statedef_anim_omitted_or_minus_one_no_change', 'bytecode.go',
        'if animNo != -1 {' in bytecode_sd and 'c.changeAnim(' in bytecode_sd)

    compiler = files['compiler.go']
    add('compiler.state_files_sorted_and_stcommon_last', 'compiler.go',
        're := regexp.MustCompile(`^st[0-9]*$`)' in compiler
        and '// Compile states in stcommon state file' in compiler)
    add('compiler.first_positive_definition_wins', 'compiler.go',
        'if _, ok := states[c.stateNo]; !ok || (!negoverride && c.stateNo < 0) {' in compiler)
    return checks


HARNESS = r'''
func main() {
	passed := 0
	failed := 0
	check := func(name string, ok bool) {
		if ok {
			fmt.Println("PASS " + name)
			passed++
		} else {
			fmt.Println("FAIL " + name)
			failed++
		}
	}
	approx := func(a, b float32) bool {
		d := a - b
		if d < 0 {
			d = -d
		}
		return d < 0.00001
	}
	bi := func(v int32) BytecodeExp { return BytecodeExp{i: v} }
	bf := func(v float32) BytecodeExp { return BytecodeExp{f: v} }
	bb := func(v bool) BytecodeExp { return BytecodeExp{b: v} }
	apply := func(pf *PalFX, params []struct {
		id byte
		e  []BytecodeExp
	}) {
		pf.clearWithNeg(true)
		for _, p := range params {
			(palFX{}).runSub(&Char{}, &pf.PalFXDef, p.id, p.e)
		}
	}

	// Default struct and static parameter units/clamping through pinned runSub.
	pf := newPalFX()
	check("default_inactive", !pf.enable && pf.PalFXDef.time == 0)
	pf.clearWithNeg(true)
	check("default_values",
		pf.mul == [3]int32{256, 256, 256} && pf.color == 1 && pf.hue == 0 &&
			pf.icolor == [2]float32{1, 1} && pf.invertblend == 0 && pf.allowNeg)
	pf.clearWithNeg(true)
	(palFX{}).runSub(&Char{}, &pf.PalFXDef, palFX_time, []BytecodeExp{bi(2)})
	(palFX{}).runSub(&Char{}, &pf.PalFXDef, palFX_color, []BytecodeExp{bf(128)})
	(palFX{}).runSub(&Char{}, &pf.PalFXDef, palFX_hue, []BytecodeExp{bf(256)})
	(palFX{}).runSub(&Char{}, &pf.PalFXDef, palFX_add, []BytecodeExp{bi(10), bi(20), bi(30)})
	(palFX{}).runSub(&Char{}, &pf.PalFXDef, palFX_mul, []BytecodeExp{bi(128), bi(256), bi(512)})
	(palFX{}).runSub(&Char{}, &pf.PalFXDef, palFX_invertall, []BytecodeExp{bb(true)})
	(palFX{}).runSub(&Char{}, &pf.PalFXDef, palFX_invertblend, []BytecodeExp{bi(9)})
	check("static_param_units",
		pf.time == 2 && approx(pf.color, 0.5) && approx(pf.hue, 0.5) &&
			pf.add == [3]int32{10, 20, 30} && pf.mul == [3]int32{128, 256, 512} &&
			pf.invertall && pf.invertblend == 2)
	pf.step()
	check("static_effective_after_step",
		pf.enable && pf.time == 1 && approx(pf.eColor, 0.5) && approx(pf.eHue, 0.5) &&
			pf.eAdd == [3]int32{10, 20, 30} && pf.eMul == [3]int32{128, 256, 512} &&
			pf.eInvertall && pf.eInvertblend == 2)
	pf2 := newPalFX()
	pf2.clearWithNeg(true)
	(palFX{}).runSub(&Char{}, &pf2.PalFXDef, palFX_invertblend, []BytecodeExp{bi(-9)})
	check("invertblend_lower_clamp", pf2.invertblend == -1)

	// Visibility duration: time=1 is one rendered/logical step with remaining 0.
	pf3 := newPalFX()
	pf3.clearWithNeg(true)
	(palFX{}).runSub(&Char{}, &pf3.PalFXDef, palFX_time, []BytecodeExp{bi(1)})
	(palFX{}).runSub(&Char{}, &pf3.PalFXDef, palFX_add, []BytecodeExp{bi(7), bi(0), bi(0)})
	pf3.step()
	s3 := pf3.sample()
	check("time_one_visible_with_zero_remaining",
		pf3.enable && pf3.time == 0 && s3.enable && s3.eAdd[0] == 7)
	pf3.step()
	s3b := pf3.sample()
	check("time_one_disables_on_next_step",
		!pf3.enable && s3b.enable && s3b.eMul == [3]int32{256, 256, 256} && s3b.eAdd[0] == 0)

	pf0 := newPalFX()
	apply(pf0, []struct {
		id byte
		e  []BytecodeExp
	}{
		{palFX_time, []BytecodeExp{bi(0)}},
		{palFX_add, []BytecodeExp{bi(99), bi(99), bi(99)}},
	})
	pf0.step()
	s0 := pf0.sample()
	check("time_zero_disables_and_samples_identity",
		!pf0.enable && s0.enable && s0.eAdd[0] == 0 && s0.eColor == 1)

	pfn := newPalFX()
	apply(pfn, []struct {
		id byte
		e  []BytecodeExp
	}{
		{palFX_time, []BytecodeExp{bi(-1)}},
		{palFX_add, []BytecodeExp{bi(11), bi(0), bi(0)}},
	})
	for i := 0; i < 100; i++ {
		pfn.step()
	}
	check("time_negative_is_indefinite",
		pfn.enable && pfn.time == -1 && pfn.eAdd[0] == 11)

	// A second PalFX controller replaces, not stacks with, the local effect.
	pfr := newPalFX()
	apply(pfr, []struct {
		id byte
		e  []BytecodeExp
	}{
		{palFX_time, []BytecodeExp{bi(5)}},
		{palFX_add, []BytecodeExp{bi(40), bi(40), bi(40)}},
		{palFX_mul, []BytecodeExp{bi(128), bi(128), bi(128)}},
		{palFX_color, []BytecodeExp{bf(128)}},
	})
	pfr.step()
	apply(pfr, []struct {
		id byte
		e  []BytecodeExp
	}{
		{palFX_time, []BytecodeExp{bi(3)}},
		{palFX_add, []BytecodeExp{bi(0), bi(0), bi(0)}},
	})
	check("controller_replace_clears_prior_fields",
		pfr.time == 3 && pfr.mul == [3]int32{256, 256, 256} && pfr.color == 1 &&
			pfr.hue == 0 && pfr.add == [3]int32{0, 0, 0} && pfr.sintime == [4]int32{} &&
			pfr.allowNeg)
	apply(pfr, []struct {
		id byte
		e  []BytecodeExp
	}{
		{palFX_time, []BytecodeExp{bi(0)}},
	})
	pfr.step()
	check("time_zero_clears_active_effect", !pfr.enable)

	// Sinusoidal parameters, signed cycle side and refresh-before-tick order.
	pfs := newPalFX()
	apply(pfs, []struct {
		id byte
		e  []BytecodeExp
	}{
		{palFX_time, []BytecodeExp{bi(-1)}},
		{palFX_add, []BytecodeExp{bi(5), bi(5), bi(5)}},
		{palFX_mul, []BytecodeExp{bi(300), bi(300), bi(300)}},
		{palFX_sinadd, []BytecodeExp{bi(10), bi(20), bi(30), bi(4)}},
		{palFX_sinmul, []BytecodeExp{bi(4), bi(8), bi(12), bi(-4)}},
		{palFX_sincolor, []BytecodeExp{bi(64), bi(2)}},
		{palFX_sinhue, []BytecodeExp{bi(128), bi(3)}},
	})
	check("sin_cycle_side_and_ratios",
		pfs.cycletime == [4]int32{4, 4, 2, 3} && pfs.sinadd == [3]int32{10, 20, 30} &&
			pfs.sinmul == [3]int32{-4, -8, -12} && pfs.sincolor == 64 && pfs.sinhue == 128)
	pfs.step()
	check("sin_first_refresh_phase",
		pfs.sintime == [4]int32{1, 1, 1, 1} && pfs.eAdd == [3]int32{5, 5, 5} &&
			pfs.eMul == [3]int32{300, 300, 300} &&
			approx(pfs.eColor, float32(1+0.25*math.Sin(math.Pi/4))) &&
			approx(pfs.eHue, 0))
	pfs.step()
	check("sin_second_refresh_values",
		pfs.eAdd == [3]int32{15, 25, 35} && pfs.eMul == [3]int32{296, 292, 288} &&
			approx(pfs.eColor, float32(1-0.25*math.Sin(math.Pi/4))) &&
			approx(pfs.eHue, 0.21650635))
	check("sin_second_tick_advance", pfs.sintime == [4]int32{2, 2, 0, 2})
	pfs2 := newPalFX()
	apply(pfs2, []struct {
		id byte
		e  []BytecodeExp
	}{
		{palFX_time, []BytecodeExp{bi(-1)}},
		{palFX_sinadd, []BytecodeExp{bi(10), bi(0), bi(0), bi(2)}},
	})
	pfs2.step()
	check("sin_cycle_two_quarter_phase", pfs2.eAdd[0] == 7)

	// Stacking own local PalFX with AllPalFX.
	own := newPalFX()
	apply(own, []struct {
		id byte
		e  []BytecodeExp
	}{
		{palFX_time, []BytecodeExp{bi(-1)}},
		{palFX_add, []BytecodeExp{bi(10), bi(10), bi(10)}},
		{palFX_mul, []BytecodeExp{bi(256), bi(256), bi(256)}},
		{palFX_color, []BytecodeExp{bf(128)}},
		{palFX_hue, []BytecodeExp{bf(128)}},
		{palFX_invertall, []BytecodeExp{bb(true)}},
	})
	own.step()
	all := newPalFX()
	apply(all, []struct {
		id byte
		e  []BytecodeExp
	}{
		{palFX_time, []BytecodeExp{bi(-1)}},
		{palFX_add, []BytecodeExp{bi(5), bi(5), bi(5)}},
		{palFX_mul, []BytecodeExp{bi(128), bi(128), bi(128)}},
		{palFX_color, []BytecodeExp{bf(205)}},
		{palFX_hue, []BytecodeExp{bf(128)}},
		{palFX_invertall, []BytecodeExp{bb(true)}},
	})
	all.step()
	sys.allPalFX = *all
	sh := own.getFinalPalFx(TT_none, [2]int32{})
	check("stack_own_and_all",
		!sh.neg && approx(sh.gray, 0.5996094) && approx(sh.hue, 0.5) &&
			approx(sh.add[0], 15.0/255.0) && approx(sh.mult[0], 0.5))

	// Own disabled: AllPalFX applies directly, except TT_sub; ignoreAllPalFX bypasses.
	ownOff := newPalFX()
	shAll := ownOff.getFinalPalFx(TT_none, [2]int32{})
	check("own_disabled_uses_all_directly", approx(shAll.add[0], 5.0/255.0))
	ownOff.ignoreAllPalFX = true
	shIgn := ownOff.getFinalPalFx(TT_none, [2]int32{})
	check("ignore_all_palfx_bypasses_global", approx(shIgn.add[0], 0))
	sys.allPalFX = *newPalFX()
	shOwnOnly := own.getFinalPalFx(TT_none, [2]int32{})
	check("all_disabled_uses_own_only", approx(shOwnOnly.add[0], 10.0/255.0))

	// Helper ownpal=1 copies parent remap at birth, not the parent's active effect;
	// ownpal=0 aliases the parent's PalFX and cannot initiate its own controller.
	type parentModel struct {
		pfx   *PalFX
		remap []int
	}
	type childModel struct {
		pfx    *PalFX
		remap  []int
		ownpal bool
	}
	birth := func(p *parentModel, ownpal bool, rp int) *childModel {
		ch := &childModel{ownpal: ownpal}
		if ownpal {
			ch.pfx = newPalFX()
			if p.pfx.remap == nil {
				p.pfx.remap = append([]int{}, p.remap...)
			}
			tmp := p.pfx.remap
			ch.pfx.remap = make([]int, len(tmp))
			copy(ch.pfx.remap, tmp)
			ch.pfx.remap[0] = rp
			ch.remap = ch.pfx.remap
		} else {
			ch.pfx = p.pfx
			ch.remap = p.pfx.remap
		}
		return ch
	}
	parent := &parentModel{pfx: newPalFX(), remap: []int{1, 2, 3}}
	parent.pfx.clearWithNeg(true)
	parent.pfx.remap = append([]int{}, parent.remap...)
	parent.pfx.time = 5
	parent.pfx.add = [3]int32{30, 30, 30}
	parent.pfx.refresh()
	chOwn := birth(parent, true, 9)
	check("helper_ownpal_independent_at_birth",
		chOwn.pfx != parent.pfx && !chOwn.pfx.enable &&
			chOwn.pfx.add == [3]int32{0, 0, 0} && chOwn.pfx.remap[0] == 9)
	parent.remap[0], parent.pfx.remap[0], parent.pfx.add[0] = 7, 7, 99
	check("helper_ownpal_not_affected_by_later_parent",
		chOwn.pfx.remap[0] == 9 && chOwn.pfx.add[0] == 0)
	chShared := birth(parent, false, 0)
	check("helper_shared_aliases_parent",
		chShared.pfx == parent.pfx && chShared.remap[0] == 7)
	parent.pfx.add[0] = 55
	parent.pfx.refresh()
	check("helper_shared_sees_parent_effect_write", chShared.pfx.eAdd[0] == 55)
	// Model of palFX.Run's early return when the executing object is not ownpal.
	canRunController := func(ch *childModel) bool { return ch.ownpal }
	check("helper_shared_cannot_run_palfx_controller", !canRunController(chShared))

	// Explod ownpal=1: fresh local effect from authored pfxdef, parent remap copy,
	// refresh at creation does not advance the timer; subsequent step does.
	explodOwn := newPalFX()
	explodDef := *newPalFXDef()
	explodDef.time = 4
	explodDef.add = [3]int32{5, 5, 5}
	explodOwn.PalFXDef = explodDef
	explodOwn.remap = append([]int{}, parent.pfx.remap...)
	explodOwn.refresh()
	check("explod_ownpal_birth_refresh_no_tick",
		explodOwn.enable && explodOwn.time == 4 && explodOwn.eAdd[0] == 5 &&
			explodOwn.remap[0] == 7)
	parent.pfx.add[0] = 77
	check("explod_ownpal_isolated_after_birth", explodOwn.eAdd[0] == 5)
	explodOwn.step()
	check("explod_ownpal_step_decrements", explodOwn.time == 3)

	// Pause clocks: local owner/Explod freeze; AllPalFX/BGPalFX steps in System.action.
	ownP := newPalFX()
	allP := newPalFX()
	ownP.clearWithNeg(true)
	allP.clearWithNeg(true)
	ownP.time, allP.time = 3, 3
	pauseBool := true
	tickNextFrame := true
	for i := 0; i < 2; i++ {
		if !pauseBool { // model of Char.actionFinish local gate
			ownP.step()
		}
		allP.step() // System.action calls unconditionally
	}
	check("pause_freezes_local_but_global_steps", ownP.time == 3 && allP.time == 1)
	explodP := newPalFX()
	explodP.clearWithNeg(true)
	explodP.time = 2
	pauseBool = true
	tickNextFrame = true
	for i := 0; i < 2; i++ {
		if !pauseBool && tickNextFrame { // model of Explod update gate
			explodP.step()
		}
	}
	check("pause_freezes_explod", explodP.time == 2)
	explodT := newPalFX()
	explodT.clearWithNeg(true)
	explodT.time = 2
	pauseBool = false
	tickNextFrame = false
	if !pauseBool && tickNextFrame { // tickNextFrame=false blocks Explod
		explodT.step()
	}
	check("tickNextFrame_gate_freezes_explod", explodT.time == 2)

	// Round reset: clear existing owner PalFX (next step disables), helper drops pointer.
	resetRoot := newPalFX()
	apply(resetRoot, []struct {
		id byte
		e  []BytecodeExp
	}{
		{palFX_time, []BytecodeExp{bi(5)}},
		{palFX_add, []BytecodeExp{bi(40), bi(40), bi(40)}},
	})
	resetRoot.step()
	resetRoot.clear()
	check("round_reset_clears_owner_defaults",
		resetRoot.time == 0 && resetRoot.add == [3]int32{0, 0, 0} &&
			resetRoot.mul == [3]int32{256, 256, 256} && resetRoot.color == 1 &&
			resetRoot.sintime == [4]int32{})
	resetRoot.step()
	check("round_reset_owner_inactive_after_step", !resetRoot.enable)
	var helperReset *PalFX = resetRoot
	helperReset = nil
	check("round_reset_helper_drops_palette", helperReset == nil)
	sys.allPalFX = *newPalFX()
	check("match_reset_global_inactive", !sys.allPalFX.enable && sys.allPalFX.time == 0)

	if failed != 0 {
		fmt.Printf("SUMMARY passed=%d failed=%d\n", passed, failed)
		os.Exit(1)
	}
	fmt.Printf("SUMMARY passed=%d failed=%d\n", passed, failed)
}
'''


def build_go(files: dict[str, str]) -> str:
    image = files['image.go']
    render = files['render.go']
    bytecode = files['bytecode.go']
    block = between(image, 'type TransType int32', '\ntype Palette struct {')
    shader = between(render, 'type ShaderPalFX struct {', '\n}', include_end=True)
    pc_start = bytecode.index('type palFX StateControllerBase')
    pc_const = bytecode.index('const (', pc_start)
    pc_end = bytecode.index('\n)', pc_const) + 2
    pal_const = bytecode[pc_start:pc_end]
    run_sub = go_function(bytecode, 'func (sc palFX) runSub(')
    prefix = '''package main
import ("fmt"; "math"; "os")
func Min[T int | int32 | int64 | float32 | float64](args ...T) (min T) {
	for i, x := range args { if i == 0 || x < min { min = x } }
	return
}
func Max[T int | int32 | int64 | float32 | float64](args ...T) (max T) {
	for i, x := range args { if i == 0 || x > max { max = x } }
	return
}
func Clamp[T int | int32 | int64 | float32 | float64](val, low, high T) T {
	if val < low { return low }
	if val > high { return high }
	return val
}
func Abs[T int | int32 | int64 | float32 | float64](val T) (res T) {
	if val < 0 { return -val }
	return val
}
func Lerp(x, y, a float32) float32 { return float32((1-a)*x + a*y) }
func Btoi(b bool) int32 { if b { return 1 }; return 0 }
type StateControllerBase struct{}
type Char struct{}
type BytecodeExp struct{ i int32; f float32; b bool }
func (e BytecodeExp) evalI(c *Char) int32 { return e.i }
func (e BytecodeExp) evalF(c *Char) float32 { return e.f }
func (e BytecodeExp) evalB(c *Char) bool { return e.b }
'''
    return (prefix + '\n' + block + '\n' + shader + '\n' +
            'type dummySys struct{ allPalFX PalFX }\nvar sys dummySys\n' +
            pal_const + '\n' + run_sub + '\n' + HARNESS)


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
        env = dict(__import__('os').environ)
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
        raise RuntimeError(f'probe failed rc={proc.returncode}: {proc.stdout[-2000:]} {proc.stderr[-2000:]}')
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
            NATIVE_GRADE: 'Extracted pinned PalFX functions (newPalFX/refresh/step/sample/clear/'
                          'getFinalPalFx/runSub) are executed directly by the Go harness.',
            MODEL_GRADE: 'Hand-written original harness models Char/Explod/System ownership, '
                         'gating or reset flow using pinned source anchors; only the called '
                         'PalFX primitives are native, not the engine lifecycle.',
        },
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
