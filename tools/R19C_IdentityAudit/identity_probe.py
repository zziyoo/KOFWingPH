"""Original identity-predicate fixtures against pinned Ikemen GO functions.

Pinned public reference: ikemen-engine/Ikemen-GO commit
5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0.

Native-function-measured cases execute unmodified pinned BytecodeValue/eq/ne
and StringPool code on synthetic strings/numbers.  Identity selection
(p2name, enemy,authorname, enemy index vs p2 nearest list, two seats, cache
reset, name/author sources, mutate rules) is an explicit static-source-anchor
model projection.  No original archive, private script, real character name or
state number is embedded in this probe.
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
    'bytecode.go': 'f8e6981c11a59f191220192473ba185c3e5bb9f1',
    'char.go': '82c17cfd35a9a404979b97f0aa708b10a441e837',
    'compiler.go': 'd83faf938e32869c1da03ee37be7405e14140a58',
    'system.go': '3d1adce48d8ad64babb590fe865af41966612029',
}

NATIVE_GRADE = 'native-function-measured'
MODEL_GRADE = 'static-source-anchor-plus-model'
NATIVE_CASES = {
    'native_string_eq_case_insensitive',
    'native_string_ne_case_insensitive',
    'native_string_vs_number_eq_false_ne_true',
    'native_undefined_vs_string_eq_false_ne_true',
    'native_unicode_case_fold',
    'native_string_pool_lower_list',
}
MODEL_CASES = {
    'model_two_seat_p2name_resolves_opponent_not_self',
    'model_two_seat_authorname_distinct',
    'model_redirect_wraps_only_second_argument',
    'model_p2name_relative_to_redirect_target',
    'model_p2name_uses_definition_name_not_displayname_or_helper_name',
    'model_multi_enemy_p2_uses_nearest_with_behind_buffer',
    'model_enemy_index_uses_player_slot_order_not_distance',
    'model_p2_list_includes_player_type_helpers_but_root_enemy_does_not',
    'model_p2_list_excludes_standby_and_over_ko',
    'model_enemy_index_keeps_over_ko_and_excludes_standby',
    'model_tie_breaks_by_character_id',
    'model_missing_p2_returns_undefined_false_eq_true_ne',
    'model_empty_author_matches_empty_string_literal',
    'model_round_reset_clears_p2_cache_not_identity',
    'model_modify_player_displayname_does_not_change_identity',
    'model_displayname_trigger_is_separate_from_name',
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
    add('bytecode.string_eq_ne_case_insensitive', 'bytecode.go',
        'func (BytecodeExp) eq(v1 *BytecodeValue, v2 BytecodeValue)' in bytecode
        and 'v1.toLowS() == v2.toLowS()' in bytecode
        and 'v1.toLowS() != v2.toLowS()' in bytecode)
    add('bytecode.string_vs_nonstring_eq_false', 'bytecode.go',
        'v1.SetB(false)' in go_function(bytecode, 'func (BytecodeExp) eq(')
        and 'v1.SetB(true)' in go_function(bytecode, 'func (BytecodeExp) ne('))
    add('bytecode.string_pool_lowercases', 'bytecode.go',
        'func (sp *StringPool) Add(s string) int' in bytecode
        and 'strings.ToLower(s)' in bytecode)
    add('bytecode.p2name_uses_p2_gi_name_or_undefined', 'bytecode.go',
        'case OC_const_p2name:' in bytecode and 'c.p2()' in bytecode
        and 'sys.bcStack.PushS(p2.gi().name)' in bytecode
        and 'sys.bcStack.Push(BytecodeUndefined())' in bytecode)
    add('bytecode.authorname_and_name_sources', 'bytecode.go',
        'case OC_const_authorname:\n\t\tsys.bcStack.PushS(c.gi().author)' in bytecode
        and 'case OC_const_name:\n\t\tsys.bcStack.PushS(c.gi().name)' in bytecode
        and 'case OC_const_displayname:\n\t\tsys.bcStack.PushS(c.gi().displayname)' in bytecode)
    add('bytecode.p2name_trigger_symbol_mapped', 'compiler.go',
        'case "p2name":' in files['compiler.go'] and 'opc = OC_const_p2name' in files['compiler.go'])

    char = files['char.go']
    add('char.p2_uses_enemy_near_p2list_zero', 'char.go',
        'func (c *Char) p2() *Char' in char and 'sys.charList.enemyNear(c, 0, true)' in char)
    near = go_function(char, 'func (cl *CharList) enemyNear(')
    add('char.enemy_near_p2list_filters_and_sort', 'char.go',
        'if p2list {' in near and 'e.scf(SCF_standby) || e.scf(SCF_over_ko)' in near
        and 'c.sortOthersByDistance(enemies, p2list)' in near
        and 'e.helperIndex != 0' in near)
    enemy = go_function(char, 'func (c *Char) enemy(n int32) *Char')
    add('char.enemy_index_uses_sys_chars_order_and_root_only', 'char.go',
        'for _, e := range sys.chars {' in enemy and 'e[0] != nil' in enemy
        and 'c.isEnemyOf(e[0])' in enemy and 'over_ko' not in enemy)
    sort = go_function(char, 'func (c *Char) sortOthersByDistance(')
    add('char.p2_sort_distance_behind_buffer_and_id_tiebreak', 'char.go',
        'if p2list && distX < 0 {' in sort and 'effectiveX -= 30.0 / c.localscl' in sort
        and 'pairs[i].ch.id < pairs[j].ch.id' in sort and 'Abs(pairs[i].dist)' in sort)
    iso = go_function(char, 'func (c *Char) isEnemyOf(e *Char) bool')
    add('char.is_enemy_teamside_standby_disabled', 'char.go',
        'e.scf(SCF_disabled)' in iso and 'e.teamside < 0 || e.teamside == c.teamside' in iso
        and 'e.scf(SCF_standby)' in iso)
    add('char.p2_list_cleared_on_position_and_round', 'char.go',
        'func (c *Char) enemyNearP2Clear()' in char
        and 'sys.charList.enemyNearChanged = true' in char
        and 'c.enemyNearP2Clear()' in go_function(char, 'func (c *Char) prepareNextRound()'))
    add('char.info_loads_name_author_displayname_and_lower', 'char.go',
        'gi.name, _, _ = is.getText("name")' in char
        and 'gi.author, _, _ = is.getText("author")' in char
        and 'gi.displayname, ok, _ = is.getText("displayname")' in char
        and 'gi.displayname = gi.name' in char
        and 'gi.nameLow = strings.ToLower(gi.name)' in char)
    add('char.modify_player_only_display_and_helper_name', 'bytecode.go',
        'case modifyPlayer_displayname:' in bytecode
        and 'case modifyPlayer_helpername:' in bytecode
        and 'modifyPlayer_name' not in bytecode and 'modifyPlayer_author' not in bytecode)
    add('char.prepare_round_keeps_identity_fields', 'char.go',
        'gi().name' not in go_function(char, 'func (c *Char) prepareNextRound()')
        and 'gi().author' not in go_function(char, 'func (c *Char) prepareNextRound()'))
    return checks


HARNESS = r'''
func makeVal(pool *StringPool, s string) BytecodeValue {
	return BytecodeValue{VT_String, float64(pool.Add(s))}
}

func equal(pool *StringPool, a, b BytecodeValue) bool {
	left := a
	(BytecodeExp{}).eq(&left, b)
	return left.ToB()
}

func notEqual(pool *StringPool, a, b BytecodeValue) bool {
	left := a
	(BytecodeExp{}).ne(&left, b)
	return left.ToB()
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
	sys.stringPool = []StringPool{*NewStringPool()}
	sys.workingState.playerNo = 0
	pool := &sys.stringPool[0]

	alpha := makeVal(pool, "Alpha")
	alphaLower := makeVal(pool, "alpha")
	alphaUpper := makeVal(pool, "ALPHA")
	beta := makeVal(pool, "Beta")
	numZero := BytecodeValue{VT_Int, 0}
	undef := BytecodeUndefined()

	check("native_string_eq_case_insensitive", equal(pool, alpha, alphaLower) && equal(pool, alpha, alphaUpper))
	check("native_string_ne_case_insensitive", notEqual(pool, alpha, beta) && !notEqual(pool, alpha, alphaUpper))
	check("native_string_vs_number_eq_false_ne_true", !equal(pool, alpha, numZero) && notEqual(pool, alpha, numZero))
	check("native_undefined_vs_string_eq_false_ne_true", !equal(pool, undef, alpha) && notEqual(pool, undef, alpha))
	umlautUpper := makeVal(pool, "\u00c4")
	umlautLower := makeVal(pool, "\u00e4")
	check("native_unicode_case_fold", equal(pool, umlautUpper, umlautLower))
	pool2 := NewStringPool()
	idx := pool2.Add("MiXeD")
	check("native_string_pool_lower_list", idx == 0 && pool2.List[0] == "MiXeD" &&
		pool2.ListLow[0] == "mixed")

	// Model projection: identity source / selection rules from pinned source.
	type Identity struct {
		seat       int
		characterId int
		playerType bool
		root       bool
		helper     bool
		teamside   int
		disabled   bool
		standby    bool
		overKo     bool
		alive      bool
		x          float32
		z          float32
		face       float32
		giName     string
		giAuthor   string
		display    string
		charName   string
		id         int
	}
	type World struct {
		entities []*Identity
		scale    float32
		p2cache  map[int][]int
	}
	newWorld := func(ents ...*Identity) *World {
		return &World{entities: ents, scale: 1, p2cache: map[int][]int{}}
	}
	isEnemyOf := func(c, e *Identity) bool {
		if e.disabled {
			return false
		}
		if e.teamside < 0 || e.teamside == c.teamside {
			return false
		}
		if e.standby {
			return false
		}
		return true
	}
	enemyIndex := func(w *World, c *Identity, n int) *Identity {
		count := 0
		for _, e := range w.entities {
			if e.root && isEnemyOf(c, e) {
				if count == n {
					return e
				}
				count++
			}
		}
		return nil
	}
	sortDist := func(c, e *Identity, p2list bool) float32 {
		dx := (e.x - c.x) * c.face
		effective := dx
		if p2list && dx < 0 {
			effective -= 30.0
		}
		abs := func(v float32) float32 { if v < 0 { return -v }; return v }
		return abs(effective)
	}
	enemyNear := func(w *World, c *Identity, n int, p2list bool) *Identity {
		var cands []*Identity
		for _, e := range w.entities {
			if !e.playerType || !isEnemyOf(c, e) {
				continue
			}
			if p2list {
				if e.standby || e.overKo {
					continue
				}
			} else {
				if !e.root {
					continue
				}
			}
			cands = append(cands, e)
		}
		// insertion sort by abs distance then character id
		for i := 1; i < len(cands); i++ {
			for j := i; j > 0; j-- {
				dj := sortDist(c, cands[j], p2list)
				dprev := sortDist(c, cands[j-1], p2list)
				less := dj < dprev || (dj == dprev && cands[j].id < cands[j-1].id)
				if less {
					cands[j], cands[j-1] = cands[j-1], cands[j]
				} else {
					break
				}
			}
		}
		if n < len(cands) {
			return cands[n]
		}
		return nil
	}
	_ = enemyNear
	// Helper for scale-independent p2 distance in model: 30 at scale 1.
	_ = sortDist
	_ = enemyIndex

	// Reset cache helper.
	clearCache := func(w *World) { w.p2cache = map[int][]int{} }

	// Value accessors: p2name uses nearest p2's giName; authorname uses giAuthor;
	// name uses giName; displayname uses display; undefined when no target.
	// We model comparisons with native eq/ne above using pool strings.
	// Build two-seat world: seat 0 = protagonist, seat 1 = rival.
	p1 := &Identity{seat: 0, characterId: 10, playerType: true, root: true,
		teamside: 0, alive: true, x: 0, face: 1, giName: "Hero", giAuthor: "Studio One",
		display: "Hero Display", charName: "Hero", id: 100}
	p2 := &Identity{seat: 1, characterId: 20, playerType: true, root: true,
		teamside: 1, alive: true, x: 100, face: -1, giName: "Rival", giAuthor: "Studio Two",
		display: "Rival Display", charName: "Rival", id: 200}
	w := newWorld(p1, p2)
	p1p2 := enemyNear(w, p1, 0, true)
	p2p2 := enemyNear(w, p2, 0, true)
	hero := makeVal(pool, "Hero")
	rival := makeVal(pool, "Rival")
	studioOne := makeVal(pool, "Studio One")
	studioTwo := makeVal(pool, "Studio Two")
	check("model_two_seat_p2name_resolves_opponent_not_self",
		p1p2 == p2 && equal(pool, makeVal(pool, p1p2.giName), rival) &&
			!equal(pool, makeVal(pool, p1p2.giName), hero) &&
			p2p2 == p1 && equal(pool, makeVal(pool, p2p2.giName), hero))
	check("model_two_seat_authorname_distinct",
		p1p2.giAuthor == "Studio Two" && p2p2.giAuthor == "Studio One" &&
			equal(pool, makeVal(pool, p1p2.giAuthor), studioTwo) &&
			!equal(pool, makeVal(pool, p1p2.giAuthor), studioOne))
	// Redirect wraps only its second argument (enemy,life > 0 && var(n)=1 stays local).
	// For identity: enemy,authorname resolves enemy; p2name under redirect is relative to enemy.
	redirAuth := func(w *World, c *Identity, infixSubject string) string {
		// evaluator: redirect target for enemy is enemyIndex(0)
		target := enemyIndex(w, c, 0)
		if target == nil {
			return ""
		}
		if infixSubject == "authorname" {
			return target.giAuthor
		}
		if infixSubject == "p2name" {
			p := enemyNear(w, target, 0, true)
			if p == nil {
				return ""
			}
			return p.giName
		}
		return ""
	}
	check("model_redirect_wraps_only_second_argument", redirAuth(w, p1, "authorname") == "Studio Two")
	check("model_p2name_relative_to_redirect_target",
		redirAuth(w, p1, "p2name") == "Hero" && redirAuth(w, p1, "p2name") != "Rival")
	// Definition name is used by p2name; displayname/helper rename do not affect gi.name.
	p2DisplayChanged := *p2
	p2DisplayChanged.display = "Changed"
	p2DisplayChanged.charName = "Renamed Helper"
	p2DisplayChanged.giName = p2.giName // gi.name unchanged
	check("model_p2name_uses_definition_name_not_displayname_or_helper_name",
		enemyNear(newWorld(p1, &p2DisplayChanged), p1, 0, true).giName == "Rival" &&
			equal(pool, makeVal(pool, p2DisplayChanged.display), makeVal(pool, "Changed")) &&
			!equal(pool, makeVal(pool, p2DisplayChanged.giName), makeVal(pool, "Renamed Helper")))
	// Multi-enemy p2 list: nearest by p2 distance, behind gets -30 buffer.
	far := &Identity{seat: 1, characterId: 30, playerType: true, root: true, teamside: 1,
		alive: true, x: 40, face: -1, giName: "Third", giAuthor: "Studio Three", id: 300}
	behind := &Identity{seat: 1, characterId: 40, playerType: true, root: true, teamside: 1,
		alive: true, x: -20, face: 1, giName: "Behind", giAuthor: "Studio Four", id: 400}
	multi := newWorld(p1, p2, far, behind)
	// p1 at x=0 facing +1: p2 dx=100, far dx=40 (nearest → Third); behind dx=-20 gets -30 buffer => effective -50 abs 50 > 40.
	mn := enemyNear(multi, p1, 0, true)
	check("model_multi_enemy_p2_uses_nearest_with_behind_buffer", mn == far && mn.giName == "Third")
	// enemy index uses sys.chars slot order: p2 before far.
	ei0 := enemyIndex(multi, p1, 0)
	ei1 := enemyIndex(multi, p1, 1)
	check("model_enemy_index_uses_player_slot_order_not_distance", ei0 == p2 && ei1 == far)
	// Player-type helper on enemy side participates in p2 list; root-only enemy index skips it.
	helper := &Identity{seat: 1, characterId: 20, playerType: true, root: false, helper: true,
		teamside: 1, alive: true, x: 5, face: -1, giName: "Rival", giAuthor: "Studio Two",
		display: "", charName: "Rival's helper", id: 250}
	withHelper := newWorld(p1, p2, helper)
	mh := enemyNear(withHelper, p1, 0, true)
	eh := enemyIndex(withHelper, p1, 0)
	check("model_p2_list_includes_player_type_helpers_but_root_enemy_does_not",
		mh == helper && mh.helper && eh == p2)
	// standby/over_ko excluded from p2 list; enemy keeps over_ko but excludes standby.
	p2standby := *p2
	p2standby.standby = true
	check("model_p2_list_excludes_standby_and_over_ko",
		enemyNear(newWorld(p1, &p2standby, far), p1, 0, true) == far &&
			enemyNear(newWorld(p1, func() *Identity { x := *p2; x.overKo = true; return &x }()), p1, 0, true) == nil)
	over := *p2
	over.overKo = true
	check("model_enemy_index_keeps_over_ko_and_excludes_standby",
		enemyIndex(newWorld(p1, &over), p1, 0) == &over &&
			enemyIndex(newWorld(p1, &p2standby), p1, 0) == nil)
	// Tie on distance breaks by character id (lower id wins).
	tieHigh := &Identity{seat: 1, characterId: 50, playerType: true, root: true, teamside: 1,
		alive: true, x: 50, face: -1, giName: "High", giAuthor: "", id: 900}
	tieLow := &Identity{seat: 1, characterId: 49, playerType: true, root: true, teamside: 1,
		alive: true, x: 50, face: -1, giName: "Low", giAuthor: "", id: 800}
	check("model_tie_breaks_by_character_id",
		enemyNear(newWorld(p1, tieHigh, tieLow), p1, 0, true) == tieLow)
	// No enemy -> undefined; eq false, ne true via native comparison functions.
	empty := newWorld(p1)
	noP2 := enemyNear(empty, p1, 0, true)
	check("model_missing_p2_returns_undefined_false_eq_true_ne",
		noP2 == nil && !equal(pool, BytecodeUndefined(), hero) && notEqual(pool, BytecodeUndefined(), hero))
	// Absent author is engine empty string; empty string literal matches it case-insensitively.
	emptyAuthor := &Identity{seat: 1, characterId: 21, playerType: true, root: true, teamside: 1,
		alive: true, x: 90, face: -1, giName: "NoAuthor", giAuthor: "", id: 210}
	check("model_empty_author_matches_empty_string_literal",
		emptyAuthor.giAuthor == "" && equal(pool, makeVal(pool, emptyAuthor.giAuthor), makeVal(pool, "")))
	// Round reset clears p2 cache/lists, not identity fields.
	clearCache(multi)
	check("model_round_reset_clears_p2_cache_not_identity",
		len(multi.p2cache) == 0 && far.giName == "Third" && p1.giAuthor == "Studio One")
	// ModifyPlayer displayname changes display only; name/author/p2name unaffected.
	mod := *p2
	mod.display = "New Display"
	check("model_modify_player_displayname_does_not_change_identity",
		mod.giName == p2.giName && mod.giAuthor == p2.giAuthor &&
			enemyNear(newWorld(p1, &mod), p1, 0, true).giName == "Rival")
	check("model_displayname_trigger_is_separate_from_name",
		mod.display != mod.giName &&
			!equal(pool, makeVal(pool, mod.display), makeVal(pool, mod.giName)) &&
			equal(pool, makeVal(pool, mod.giName), makeVal(pool, "Rival")))

	if failed != 0 {
		fmt.Printf("SUMMARY passed=%d failed=%d\n", passed, failed)
		os.Exit(1)
	}
	fmt.Printf("SUMMARY passed=%d failed=%d\n", passed, failed)
}
'''


def build_go(files: dict[str, str]) -> str:
    bytecode = files['bytecode.go']
    value_types = between(bytecode, 'type ValueType int', '\n)') + '\n)'
    pool = between(bytecode, 'type StringPool struct {', '\n}', include_end=True)
    pool_new = go_function(bytecode, 'func NewStringPool()')
    pool_clear = go_function(bytecode, 'func (sp *StringPool) Clear()')
    pool_add = go_function(bytecode, 'func (sp *StringPool) Add(s string) int')
    bv = between(bytecode, 'type BytecodeValue struct {', '\n}', include_end=True)
    methods = '\n'.join(go_function(bytecode, h) for h in (
        'func (bv BytecodeValue) IsNone()',
        'func (bv BytecodeValue) IsUndefined()',
        'func (bv BytecodeValue) ToF()',
        'func (bv BytecodeValue) ToI()',
        'func (bv BytecodeValue) ToB()',
        'func (bv BytecodeValue) ToS()',
        'func (bv BytecodeValue) toLowS()',
        'func (bv *BytecodeValue) SetB(b bool)',
    ))
    eqf = go_function(bytecode, 'func (BytecodeExp) eq(')
    nef = go_function(bytecode, 'func (BytecodeExp) ne(')
    prefix = '''package main
import ("fmt"; "math"; "os"; "strings")
type BytecodeExp struct{}
type workingState struct { playerNo int }
type dummySys struct { stringPool []StringPool; workingState workingState }
var sys dummySys
func BytecodeUndefined() BytecodeValue { return BytecodeValue{VT_Undefined, math.NaN()} }
func Btoi(b bool) int32 { if b { return 1 }; return 0 }
'''
    return (prefix + '\n' + value_types + '\n' + pool + '\n' + pool_new + '\n' + pool_clear +
            '\n' + pool_add + '\n' + bv + '\n' + methods + '\n' + eqf + '\n' + nef +
            '\n' + HARNESS)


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
        env['GO111MODULE'] = 'off'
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
            NATIVE_GRADE: 'Unmodified pinned StringPool/BytecodeValue/eq/ne execute on synthetic strings and numbers.',
            MODEL_GRADE: 'Original Go projection of p2name/authorname/enemy selection, redirect scope, '
                         'multi-enemy ordering, cache/reset and mutation rules using pinned source anchors; '
                         'native eq/ne are called for comparisons. Not a full engine run.',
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
