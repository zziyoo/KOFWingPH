package main

// R19T State 30000 guard-controller probe (observation-only instrumentation).
// Built into an isolated copy of pinned Ikemen-GO 5dac5caf. It never changes
// engine decisions: it injects scenario button vectors at the shared seat
// sampling point and records ordered lifecycle/controller events plus frame
// snapshots for roots and helpers.

import (
	"encoding/json"
	"fmt"
	"math"
	"os"
)

var r19tButtonIndex = map[string]int{
	"up": 0, "down": 1, "left": 2, "right": 3,
	"a": 4, "b": 5, "c": 6, "x": 7, "y": 8, "z": 9, "s": 10, "d": 11, "w": 12, "m": 13,
}

var r19tButtonBit = map[string]InputBits{
	"up": IB_PU, "down": IB_PD, "left": IB_PL, "right": IB_PR,
	"a": IB_A, "b": IB_B, "c": IB_C, "x": IB_X, "y": IB_Y, "z": IB_Z, "s": IB_S, "d": IB_D, "w": IB_W, "m": IB_M,
}

type r19tInputWindow struct {
	Seat       int      `json:"seat"`
	Buttons    []string `json:"buttons"`
	StartFrame *int     `json:"startFrame,omitempty"`
	EndFrame   *int     `json:"endFrame,omitempty"`
	StartRS2   *int     `json:"startRS2,omitempty"`
	LenRS2     *int     `json:"lenRS2,omitempty"`
}

type r19tScenario struct {
	Name         string            `json:"name"`
	MaxFrames    int               `json:"maxFrames"`
	Seed         *int              `json:"seed,omitempty"`
	Inputs       []r19tInputWindow `json:"inputs"`
	AssertInputs []r19tInputWindow `json:"assertInputs,omitempty"`
}

var (
	r19tReady     bool
	r19tActive    bool
	r19tTracePath string
	r19tScenPath  string
	r19tScen      r19tScenario
	r19tFile      *os.File
	r19tEncoder   *json.Encoder
	r19tFrame     int32 = -1
	r19tSeq       int64
	r19tPhase           = "init"
	r19tRunLabel        = ""
	r19tRunIdx          = -1
	r19tRS2First  int32 = -1
	r19tLastRound int32 = -1
	r19tMaxFrames       = 150
)

func r19tFail(format string, args ...any) {
	fmt.Fprintf(os.Stderr, "R19T_PROBE_ERROR "+format+"\n", args...)
	if r19tFile != nil {
		r19tFile.Close()
	}
	os.Exit(2)
}

func r19tEnsureReady() {
	if r19tReady {
		return
	}
	r19tReady = true
	r19tTracePath = os.Getenv("R19T_TRACE")
	if r19tTracePath == "" {
		return
	}
	r19tScenPath = os.Getenv("R19T_SCENARIO")
	if r19tScenPath != "" {
		raw, err := os.ReadFile(r19tScenPath)
		if err != nil {
			r19tFail("read scenario: %v", err)
		}
		if err := json.Unmarshal(raw, &r19tScen); err != nil {
			r19tFail("parse scenario: %v", err)
		}
	}
	if r19tScen.MaxFrames > 0 {
		r19tMaxFrames = r19tScen.MaxFrames
	}
	for _, win := range r19tScen.Inputs {
		if win.Seat < 0 || win.Seat >= MaxPlayerNo {
			r19tFail("scenario seat out of range: %d", win.Seat)
		}
		for _, b := range win.Buttons {
			if _, ok := r19tButtonIndex[b]; !ok {
				r19tFail("unknown scenario button %q", b)
			}
		}
	}
	for _, win := range r19tScen.AssertInputs {
		if win.Seat < 0 || win.Seat >= MaxPlayerNo {
			r19tFail("assertion seat out of range: %d", win.Seat)
		}
		for _, b := range win.Buttons {
			if _, ok := r19tButtonBit[b]; !ok {
				r19tFail("unknown assert button %q", b)
			}
		}
	}
	f, err := os.Create(r19tTracePath)
	if err != nil {
		fmt.Fprintf(os.Stderr, "R19T_PROBE_ERROR create trace: %v\n", err)
		os.Exit(2)
	}
	r19tFile = f
	r19tEncoder = json.NewEncoder(f)
	r19tActive = true
}

func r19tWrite(rec map[string]any) {
	if !r19tActive || r19tEncoder == nil {
		return
	}
	if err := r19tEncoder.Encode(rec); err != nil {
		r19tFail("encode trace: %v", err)
	}
}

func r19tNextSeq() int64 {
	r19tSeq++
	return r19tSeq
}

func r19tWindowActive(fwin *int, fend *int, srs2 *int, lrs2 *int) bool {
	if srs2 != nil {
		ln := 1
		if lrs2 != nil {
			ln = *lrs2
		}
		if r19tRS2First < 0 {
			return false
		}
		start := int(r19tRS2First) + *srs2
		return int(r19tFrame) >= start && int(r19tFrame) < start+ln
	}
	start := 0
	if fwin != nil {
		start = *fwin
	}
	end := math.MaxInt32
	if fend != nil {
		end = *fend
	}
	return int(r19tFrame) >= start && int(r19tFrame) < end
}

func r19tButtonBitsForSeat(seat int) [14]bool {
	var out [14]bool
	if !r19tActive || seat < 0 {
		return out
	}
	for _, win := range r19tScen.Inputs {
		if win.Seat != seat {
			continue
		}
		if r19tWindowActive(win.StartFrame, win.EndFrame, win.StartRS2, win.LenRS2) {
			for _, b := range win.Buttons {
				out[r19tButtonIndex[b]] = true
			}
		}
	}
	return out
}

func r19tBitsString(bits [14]bool) string {
	out := ""
	order := []string{"up", "down", "left", "right", "a", "b", "c", "x", "y", "z", "s", "d", "w", "m"}
	for i, name := range order {
		if bits[i] {
			out += name
		}
	}
	return out
}

func r19tAssertString(seat int) string {
	out := ""
	for _, win := range r19tScen.AssertInputs {
		if win.Seat != seat {
			continue
		}
		if r19tWindowActive(win.StartFrame, win.EndFrame, win.StartRS2, win.LenRS2) {
			for _, b := range win.Buttons {
				out += b
			}
		}
	}
	return out
}

func r19tApplyAssertInputs() {
	for _, win := range r19tScen.AssertInputs {
		if win.Seat < 0 || win.Seat >= len(sys.chars) || len(sys.chars[win.Seat]) == 0 {
			continue
		}
		if !r19tWindowActive(win.StartFrame, win.EndFrame, win.StartRS2, win.LenRS2) {
			continue
		}
		root := sys.chars[win.Seat][0]
		for _, b := range win.Buttons {
			root.inputFlag |= r19tButtonBit[b]
		}
	}
}

func r19tInjectInput(c *Char, original [14]bool) [14]bool {
	r19tEnsureReady()
	if !r19tActive || c == nil {
		return original
	}
	return r19tButtonBitsForSeat(c.playerNo)
}

func r19tRound3(v float32) float64 {
	return math.Round(float64(v)*1000) / 1000
}

func r19tLabel(c *Char) string {
	if c == nil {
		return "nil"
	}
	tag := "R"
	if c.helperIndex > 0 {
		tag = fmt.Sprintf("H%d", c.helperId)
	}
	return fmt.Sprintf("p%d/%s#%d", c.playerNo+1, tag, c.id)
}

func r19tKeyctrlMask(c *Char) int {
	m := 0
	for i, v := range c.keyctrl {
		if v {
			m |= 1 << i
		}
	}
	return m
}

func r19tHitByList(c *Char) []any {
	out := make([]any, 0, 2)
	if c == nil {
		return out
	}
	for i, hb := range c.hitby {
		if hb.time == 0 {
			continue
		}
		out = append(out, map[string]any{
			"i":     i,
			"flag":  hb.flag,
			"time":  hb.time,
			"not":   hb.not,
			"pno":   hb.playerno,
			"pid":   hb.playerid,
			"stack": hb.stack,
			"cgrp":  hb.clsn_group,
			"cidx":  hb.clsn_index,
		})
	}
	return out
}

func r19tGuardDist(c *Char) []float64 {
	return []float64{
		r19tRound3(c.hitdef.guard_dist_x[0]),
		r19tRound3(c.hitdef.guard_dist_x[1]),
		r19tRound3(c.hitdef.guard_dist_y[0]),
		r19tRound3(c.hitdef.guard_dist_y[1]),
		r19tRound3(c.hitdef.guard_dist_z[0]),
		r19tRound3(c.hitdef.guard_dist_z[1]),
	}
}

func r19tBrief(c *Char) map[string]any {
	if c == nil {
		return nil
	}
	role := "root"
	if c.helperIndex > 0 {
		role = "helper"
	}
	m := map[string]any{
		"p":     c.playerNo + 1,
		"role":  role,
		"idx":   c.helperIndex,
		"id":    c.id,
		"h":     c.helperId,
		"st":    c.ss.no,
		"tm":    c.ss.time,
		"mt":    c.ss.moveType.TriggerValue(),
		"stt":   c.ss.stateType.TriggerValue(),
		"f":     r19tRound3(c.facing),
		"x":     r19tRound3(c.pos[0]),
		"y":     r19tRound3(c.pos[1]),
		"v":     c.varGet(59).ToI(),
		"d":     c.csf(CSF_destroy),
		"pz":    c.pauseBool,
		"hp":    c.hitPauseTime,
		"sh":    c.ghv.hitshaketime,
		"pm":    c.pauseMovetime,
		"sm":    c.superMovetime,
		"atk":   int(c.atktmp),
		"igd":   c.inguarddist,
		"cmd":   c.cmd != nil,
		"kc":    r19tKeyctrlMask(c),
		"ctrl":  c.scf(SCF_ctrl),
		"lf":    c.life,
		"uh":    c.unhittableTime,
		"gd":    r19tGuardDist(c),
		"ha":    c.hitdef.attr,
		"hr":    c.hitdef.reversal_attr,
		"hitby": r19tHitByList(c),
	}
	if c.helperIndex > 0 {
		m["parentId"] = c.parentId
	}
	return m
}

func r19tSnapshot(c *Char) map[string]any {
	m := r19tBrief(c)
	if m == nil {
		return nil
	}
	root := sys.chars[c.playerNo][0]
	ownCmd := false
	if c.cmd != nil && root != nil && root.cmd != nil && len(c.cmd) > 0 && len(root.cmd) > 0 {
		ownCmd = &c.cmd[0] != &root.cmd[0]
	}
	m["own"] = ownCmd
	if root != nil {
		m["rv"] = root.varGet(59).ToI()
	}
	return m
}

func r19tSeatStrings(fn func(seat int) string) map[string]string {
	out := map[string]string{}
	maxSeats := 2
	if len(sys.chars) < maxSeats {
		maxSeats = len(sys.chars)
	}
	for seat := 0; seat < maxSeats; seat++ {
		out[fmt.Sprintf("p%d", seat+1)] = fn(seat)
	}
	return out
}

func r19tTrace(phase string, c *Char) {
	r19tEnsureReady()
	if !r19tActive {
		return
	}
	r19tPhase = phase
	actors := make([]any, 0, 16)
	for seat := 0; seat < len(sys.chars); seat++ {
		for _, ch := range sys.chars[seat] {
			if ch == nil || ch.helperIndex < 0 {
				continue
			}
			actors = append(actors, r19tSnapshot(ch))
		}
	}
	runOrder := make([]string, 0, len(sys.charList.runOrder))
	for _, ch := range sys.charList.runOrder {
		runOrder = append(runOrder, r19tLabel(ch))
	}
	rec := map[string]any{
		"rec":         "trace",
		"seq":         r19tNextSeq(),
		"frame":       r19tFrame,
		"phase":       phase,
		"run":         r19tRunLabel,
		"runIdx":      r19tRunIdx,
		"roundState":  sys.roundState(),
		"intro":       sys.intro,
		"roundNo":     sys.roundNo,
		"tickCount":   sys.tickCount,
		"matchTime":   sys.matchTime,
		"pausetime":   sys.pausetime,
		"supertime":   sys.supertime,
		"pauseEndCmd": sys.pauseendcmdbuftime,
		"superEndCmd": sys.superendcmdbuftime,
		"inj":         r19tSeatStrings(func(seat int) string { return r19tBitsString(r19tButtonBitsForSeat(seat)) }),
		"assert":      r19tSeatStrings(func(seat int) string { return r19tAssertString(seat) }),
		"runOrder":    runOrder,
		"actors":      actors,
	}
	r19tWrite(rec)
}

func r19tEvent(kind string, c *Char, fields map[string]any) {
	r19tEnsureReady()
	if !r19tActive {
		return
	}
	rec := map[string]any{
		"rec":        "event",
		"seq":        r19tNextSeq(),
		"frame":      r19tFrame,
		"phase":      r19tPhase,
		"run":        r19tRunLabel,
		"roundState": sys.roundState(),
		"tickCount":  sys.tickCount,
		"kind":       kind,
	}
	if c != nil {
		rec["actor"] = r19tBrief(c)
	}
	for k, v := range fields {
		rec[k] = v
	}
	r19tWrite(rec)
}

func r19tBeginTick() {
	r19tEnsureReady()
	if !r19tActive {
		return
	}
	r19tFrame++
	if r19tFrame == 0 {
		if r19tScen.Seed != nil {
			sys.randseed = int32(*r19tScen.Seed)
		}
		rec := map[string]any{
			"rec": "start", "seq": r19tNextSeq(), "frame": 0,
			"scenario": r19tScen.Name, "seed": sys.randseed,
			"maxFrames": r19tMaxFrames,
		}
		r19tWrite(rec)
	}
	rs := sys.roundState()
	if rs != r19tLastRound {
		old := r19tLastRound
		r19tLastRound = rs
		r19tEvent("round_state", nil, map[string]any{"old": old, "new": rs, "intro": sys.intro})
	}
	if r19tRS2First < 0 && rs == 2 {
		r19tRS2First = r19tFrame
		r19tEvent("round_state2_first", nil, map[string]any{"intro": sys.intro, "roundNo": sys.roundNo})
	}
	r19tApplyAssertInputs()
	r19tPhase = "before-command"
	r19tTrace("before-command", nil)
}

func r19tBeginRun(c *Char, idx int) {
	if !r19tActive {
		return
	}
	r19tRunLabel = r19tLabel(c)
	r19tRunIdx = idx
	r19tPhase = "actionRun"
}

func r19tClearRun() {
	if !r19tActive {
		return
	}
	r19tRunLabel = ""
	r19tRunIdx = -1
}

func r19tEventStateChange(c *Char, oldNo, newNo int32) {
	if !r19tActive || c == nil {
		return
	}
	r19tEvent("state_change", c, map[string]any{"from": oldNo, "to": newNo})
}

func r19tEventVarWrite(c *Char, op string, idx, oldV, newV int32) {
	if !r19tActive || c == nil {
		return
	}
	r19tEvent("var_write", c, map[string]any{"op": op, "idx": idx, "old": oldV, "new": newV})
}

func r19tEventHelperCreate(parent, h *Char) {
	if !r19tActive || h == nil || parent == nil {
		return
	}
	r19tEvent("helper_create", parent, map[string]any{
		"helper": r19tSnapshot(h),
	})
}

func r19tEventDestroySelf(target, caller *Char, accepted, self bool) {
	if !r19tActive {
		return
	}
	r19tEvent("destroyself_call", target, map[string]any{
		"accepted":       accepted,
		"self":           self,
		"caller":         r19tBrief(caller),
		"csDestroyAfter": target != nil && target.csf(CSF_destroy),
	})
}

func r19tEventCmdInit(c *Char, own bool) {
	if !r19tActive || c == nil {
		return
	}
	r19tEvent("cmd_init", c, map[string]any{"own": own})
}

func r19tEventCharRemove(c *Char) {
	if !r19tActive || c == nil {
		return
	}
	r19tEvent("char_remove", c, map[string]any{})
}

func r19tEventHitBy(c *Char, slot int, applied bool, attr, time int32, pno int, pid int32, stk bool, cgrp, cidx int32, not bool, prevActive bool, prevTime, prevFlag int32) {
	if !r19tActive || c == nil {
		return
	}
	r19tEvent("hitby_apply", c, map[string]any{
		"slot":         slot,
		"applied":      applied,
		"attr":         attr,
		"time":         time,
		"playerno":     pno,
		"playerid":     pid,
		"stack":        stk,
		"clsnGroup":    cgrp,
		"clsnIndex":    cidx,
		"not":          not,
		"prevActive":   prevActive,
		"prevTime":     prevTime,
		"prevFlag":     prevFlag,
	})
}

func r19tEventAttackDist(c *Char, before, after [6]float32, axes []string, argCounts []int) {
	if !r19tActive || c == nil {
		return
	}
	b := make([]float64, 6)
	a := make([]float64, 6)
	for i := 0; i < 6; i++ {
		b[i] = r19tRound3(before[i])
		a[i] = r19tRound3(after[i])
	}
	r19tEvent("attackdist_apply", c, map[string]any{
		"before":    b,
		"after":     a,
		"axes":      axes,
		"argCounts": argCounts,
	})
}

func r19tFrameEnd() {
	if !r19tActive || r19tEncoder == nil {
		return
	}
	if !sys.tickNextFrame() {
		return
	}
	r19tTrace("end", nil)
	if int(r19tFrame) >= r19tMaxFrames-1 {
		r19tSeq++
		r19tWrite(map[string]any{
			"rec": "done", "seq": r19tSeq, "frame": r19tFrame,
			"scenario": r19tScen.Name, "maxFrames": r19tMaxFrames,
			"rs2FirstFrame": r19tRS2First,
		})
		_ = r19tFile.Sync()
		_ = r19tFile.Close()
		r19tEncoder = nil
		r19tActive = false
		fmt.Fprintln(os.Stderr, "R19T_PROBE_DONE", r19tScen.Name)
		os.Exit(0)
	}
}
