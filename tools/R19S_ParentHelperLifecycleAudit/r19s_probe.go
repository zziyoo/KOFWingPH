package main

// R19S parent-helper lifecycle probe (observation-only instrumentation).
// Built into an isolated copy of pinned Ikemen-GO 5dac5caf. It never changes
// engine decisions: it injects scenario button vectors at the same point as the
// prior R19R harness and records ordered lifecycle events plus frame snapshots
// for roots and helpers 40000, 7600, 99999 and 30000.

import (
	"encoding/json"
	"fmt"
	"math"
	"os"
)

var r19sVarSlots = map[string][]int32{
	"root":  {9, 10, 56, 57, 59},
	"7600":  {1, 2, 3},
	"99999": {0, 1, 2, 3, 8, 9, 40, 41},
	"30000": {59},
	"40000": {1, 3, 4, 10},
}

var r19sButtonIndex = map[string]int{
	"up": 0, "down": 1, "left": 2, "right": 3,
	"a": 4, "b": 5, "c": 6, "x": 7, "y": 8, "z": 9, "s": 10, "d": 11, "w": 12, "m": 13,
}

var r19sButtonBit = map[string]InputBits{
	"up": IB_PU, "down": IB_PD, "left": IB_PL, "right": IB_PR,
	"a": IB_A, "b": IB_B, "c": IB_C, "x": IB_X, "y": IB_Y, "z": IB_Z, "s": IB_S, "d": IB_D, "w": IB_W, "m": IB_M,
}

type r19sInputWindow struct {
	Seat       int      `json:"seat"`
	Buttons    []string `json:"buttons"`
	StartFrame *int     `json:"startFrame,omitempty"`
	EndFrame   *int     `json:"endFrame,omitempty"`
	StartRS2   *int     `json:"startRS2,omitempty"`
	LenRS2     *int     `json:"lenRS2,omitempty"`
}

type r19sScenario struct {
	Name         string            `json:"name"`
	MaxFrames    int               `json:"maxFrames"`
	Seed         *int              `json:"seed,omitempty"`
	Inputs       []r19sInputWindow `json:"inputs"`
	AssertInputs []r19sInputWindow `json:"assertInputs,omitempty"`
}

var (
	r19sReady     bool
	r19sActive    bool
	r19sTracePath string
	r19sScenPath  string
	r19sScen      r19sScenario
	r19sFile      *os.File
	r19sEncoder   *json.Encoder
	r19sFrame     int32 = -1
	r19sSeq       int64
	r19sPhase           = "init"
	r19sRunLabel        = ""
	r19sRunIdx          = -1
	r19sRS2First  int32 = -1
	r19sLastRound int32 = -1
	r19sMaxFrames       = 150
)

func r19sFail(format string, args ...any) {
	fmt.Fprintf(os.Stderr, "R19S_PROBE_ERROR "+format+"\n", args...)
	if r19sFile != nil {
		r19sFile.Close()
	}
	os.Exit(2)
}

func r19sEnsureReady() {
	if r19sReady {
		return
	}
	r19sReady = true
	r19sTracePath = os.Getenv("R19S_TRACE")
	if r19sTracePath == "" {
		return
	}
	r19sScenPath = os.Getenv("R19S_SCENARIO")
	if r19sScenPath != "" {
		raw, err := os.ReadFile(r19sScenPath)
		if err != nil {
			r19sFail("read scenario: %v", err)
		}
		if err := json.Unmarshal(raw, &r19sScen); err != nil {
			r19sFail("parse scenario: %v", err)
		}
	}
	if r19sScen.MaxFrames > 0 {
		r19sMaxFrames = r19sScen.MaxFrames
	}
	for _, win := range r19sScen.Inputs {
		if win.Seat < 0 || win.Seat >= MaxPlayerNo {
			r19sFail("scenario seat out of range: %d", win.Seat)
		}
		for _, b := range win.Buttons {
			if _, ok := r19sButtonIndex[b]; !ok {
				r19sFail("unknown scenario button %q", b)
			}
		}
	}
	for _, win := range r19sScen.AssertInputs {
		if win.Seat < 0 || win.Seat >= MaxPlayerNo {
			r19sFail("assertion seat out of range: %d", win.Seat)
		}
		for _, b := range win.Buttons {
			if _, ok := r19sButtonBit[b]; !ok {
				r19sFail("unknown assert button %q", b)
			}
		}
	}
	f, err := os.Create(r19sTracePath)
	if err != nil {
		fmt.Fprintf(os.Stderr, "R19S_PROBE_ERROR create trace: %v\n", err)
		os.Exit(2)
	}
	r19sFile = f
	r19sEncoder = json.NewEncoder(f)
	r19sActive = true
}

func r19sWrite(rec map[string]any) {
	if !r19sActive || r19sEncoder == nil {
		return
	}
	if err := r19sEncoder.Encode(rec); err != nil {
		r19sFail("encode trace: %v", err)
	}
}

func r19sNextSeq() int64 {
	r19sSeq++
	return r19sSeq
}

func r19sWindowActive(fwin *int, fend *int, srs2 *int, lrs2 *int) bool {
	if srs2 != nil {
		ln := 1
		if lrs2 != nil {
			ln = *lrs2
		}
		if r19sRS2First < 0 {
			return false
		}
		start := int(r19sRS2First) + *srs2
		return int(r19sFrame) >= start && int(r19sFrame) < start+ln
	}
	start := 0
	if fwin != nil {
		start = *fwin
	}
	end := math.MaxInt32
	if fend != nil {
		end = *fend
	}
	return int(r19sFrame) >= start && int(r19sFrame) < end
}

func r19sButtonBitsForSeat(seat int) [14]bool {
	var out [14]bool
	if !r19sActive || seat < 0 {
		return out
	}
	for _, win := range r19sScen.Inputs {
		if win.Seat != seat {
			continue
		}
		if r19sWindowActive(win.StartFrame, win.EndFrame, win.StartRS2, win.LenRS2) {
			for _, b := range win.Buttons {
				out[r19sButtonIndex[b]] = true
			}
		}
	}
	return out
}

func r19sBitsString(bits [14]bool) string {
	out := ""
	order := []string{"up", "down", "left", "right", "a", "b", "c", "x", "y", "z", "s", "d", "w", "m"}
	for i, name := range order {
		if bits[i] {
			out += name
		}
	}
	return out
}

func r19sAssertString(seat int) string {
	out := ""
	for _, win := range r19sScen.AssertInputs {
		if win.Seat != seat {
			continue
		}
		if r19sWindowActive(win.StartFrame, win.EndFrame, win.StartRS2, win.LenRS2) {
			for _, b := range win.Buttons {
				out += b
			}
		}
	}
	return out
}

func r19sApplyAssertInputs() {
	for _, win := range r19sScen.AssertInputs {
		if win.Seat < 0 || win.Seat >= len(sys.chars) || len(sys.chars[win.Seat]) == 0 {
			continue
		}
		if !r19sWindowActive(win.StartFrame, win.EndFrame, win.StartRS2, win.LenRS2) {
			continue
		}
		root := sys.chars[win.Seat][0]
		for _, b := range win.Buttons {
			root.inputFlag |= r19sButtonBit[b]
		}
	}
}

func r19sInjectInput(c *Char, original [14]bool) [14]bool {
	r19sEnsureReady()
	if !r19sActive || c == nil {
		return original
	}
	return r19sButtonBitsForSeat(c.playerNo)
}

func r19sRound3(v float32) float64 {
	return math.Round(float64(v)*1000) / 1000
}

func r19sWatched(c *Char) bool {
	if c == nil {
		return false
	}
	if c.helperIndex == 0 {
		return true
	}
	if c.helperIndex < 0 {
		return false
	}
	switch c.helperId {
	case 30000, 7600, 99999, 40000:
		return true
	}
	return false
}

func r19sLabel(c *Char) string {
	if c == nil {
		return "nil"
	}
	tag := "R"
	if c.helperIndex > 0 {
		tag = fmt.Sprintf("H%d", c.helperId)
	}
	return fmt.Sprintf("p%d/%s#%d", c.playerNo+1, tag, c.id)
}

func r19sKeyctrlMask(c *Char) int {
	m := 0
	for i, v := range c.keyctrl {
		if v {
			m |= 1 << i
		}
	}
	return m
}

func r19sVarSlotsFor(c *Char) []int32 {
	if c == nil {
		return nil
	}
	if c.helperIndex == 0 {
		return r19sVarSlots["root"]
	}
	switch c.helperId {
	case 7600:
		return r19sVarSlots["7600"]
	case 99999:
		return r19sVarSlots["99999"]
	case 30000:
		return r19sVarSlots["30000"]
	case 40000:
		return r19sVarSlots["40000"]
	}
	return nil
}

func r19sVarValues(c *Char) []int32 {
	slots := r19sVarSlotsFor(c)
	if slots == nil {
		return nil
	}
	out := make([]int32, len(slots))
	for i, idx := range slots {
		out[i] = c.varGet(idx).ToI()
	}
	return out
}

func r19sWatchVar(c *Char, i int32) bool {
	if c == nil {
		return false
	}
	if c.helperIndex == 0 {
		switch i {
		case 9, 10, 56, 57, 59:
			return true
		}
		return false
	}
	switch c.helperId {
	case 7600:
		return i >= 1 && i <= 3
	case 40000:
		return i == 1 || i == 3 || i == 4 || i == 10
	case 30000:
		return i == 59
	case 99999:
		return i >= 0 && i <= 41
	}
	return false
}

func r19sBrief(c *Char) map[string]any {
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
		"minus": int(c.minus),
		"v":     c.varGet(59).ToI(),
		"d":     c.csf(CSF_destroy),
		"pz":    c.pauseBool,
		"hp":    c.hitPauseTime,
		"sh":    c.ghv.hitshaketime,
		"pm":    c.pauseMovetime,
		"sm":    c.superMovetime,
		"ctrl":  c.scf(SCF_ctrl),
		"cmd":   c.cmd != nil,
		"kc":    r19sKeyctrlMask(c),
		"vr":    r19sVarValues(c),
	}
	if c.helperIndex > 0 {
		m["parentId"] = c.parentId
	}
	return m
}

func r19sSnapshot(c *Char) map[string]any {
	m := r19sBrief(c)
	root := sys.chars[c.playerNo][0]
	ownCmd := false
	if c.cmd != nil && root != nil && root.cmd != nil && len(c.cmd) > 0 && len(root.cmd) > 0 {
		ownCmd = &c.cmd[0] != &root.cmd[0]
	}
	m["own"] = ownCmd
	m["x"] = r19sRound3(c.pos[0])
	m["y"] = r19sRound3(c.pos[1])
	if root != nil {
		m["rv"] = root.varGet(59).ToI()
	}
	if c.cmd != nil && c.playerNo >= 0 && c.playerNo < len(c.cmd) && c.cmd[c.playerNo].Buffer != nil {
		ib := c.cmd[c.playerNo].Buffer
		m["ks"] = [3]int32{ib.cb, ib.zb, ib.sb}
		ownBuf := false
		if root != nil && root.cmd != nil && root.playerNo >= 0 && root.playerNo < len(root.cmd) && root.cmd[root.playerNo].Buffer != nil {
			ownBuf = c.cmd[c.playerNo].Buffer != root.cmd[root.playerNo].Buffer
		}
		m["ob"] = ownBuf
	}
	return m
}

func r19sSeatStrings(fn func(seat int) string) map[string]string {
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

func r19sRoundState() int32 {
	return sys.roundState()
}

func r19sTrace(phase string, c *Char) {
	r19sEnsureReady()
	if !r19sActive {
		return
	}
	if c != nil && !r19sWatched(c) {
		return
	}
	r19sPhase = phase
	actors := make([]any, 0, 12)
	for seat := 0; seat < len(sys.chars); seat++ {
		list := sys.chars[seat]
		for _, ch := range list {
			if ch == nil || !r19sWatched(ch) {
				continue
			}
			actors = append(actors, r19sSnapshot(ch))
		}
	}
	runOrder := make([]string, 0, len(sys.charList.runOrder))
	for _, ch := range sys.charList.runOrder {
		runOrder = append(runOrder, r19sLabel(ch))
	}
	rec := map[string]any{
		"rec":         "trace",
		"seq":         r19sNextSeq(),
		"frame":       r19sFrame,
		"phase":       phase,
		"run":         r19sRunLabel,
		"runIdx":      r19sRunIdx,
		"roundState":  sys.roundState(),
		"intro":       sys.intro,
		"roundNo":     sys.roundNo,
		"tickCount":   sys.tickCount,
		"matchTime":   sys.matchTime,
		"pausetime":   sys.pausetime,
		"supertime":   sys.supertime,
		"pauseEndCmd": sys.pauseendcmdbuftime,
		"superEndCmd": sys.superendcmdbuftime,
		"inj":         r19sSeatStrings(func(seat int) string { return r19sBitsString(r19sButtonBitsForSeat(seat)) }),
		"assert":      r19sSeatStrings(r19sAssertString),
		"runOrder":    runOrder,
		"actors":      actors,
	}
	r19sWrite(rec)
}

func r19sEvent(kind string, c *Char, fields map[string]any) {
	r19sEnsureReady()
	if !r19sActive {
		return
	}
	rec := map[string]any{
		"rec":        "event",
		"seq":        r19sNextSeq(),
		"frame":      r19sFrame,
		"phase":      r19sPhase,
		"run":        r19sRunLabel,
		"roundState": sys.roundState(),
		"tickCount":  sys.tickCount,
		"kind":       kind,
	}
	if c != nil {
		rec["actor"] = r19sBrief(c)
	}
	for k, v := range fields {
		rec[k] = v
	}
	r19sWrite(rec)
}

func r19sBeginTick() {
	r19sEnsureReady()
	if !r19sActive {
		return
	}
	r19sFrame++
	if r19sFrame == 0 {
		if r19sScen.Seed != nil {
			sys.randseed = int32(*r19sScen.Seed)
		}
		rec := map[string]any{
			"rec": "start", "seq": r19sNextSeq(), "frame": 0,
			"scenario": r19sScen.Name, "seed": sys.randseed,
			"maxFrames": r19sMaxFrames, "varSlots": r19sVarSlots,
		}
		r19sWrite(rec)
	}
	rs := sys.roundState()
	if rs != r19sLastRound {
		old := r19sLastRound
		r19sLastRound = rs
		r19sEvent("round_state", nil, map[string]any{"old": old, "new": rs, "intro": sys.intro})
	}
	if r19sRS2First < 0 && rs == 2 {
		r19sRS2First = r19sFrame
		r19sEvent("round_state2_first", nil, map[string]any{"intro": sys.intro, "roundNo": sys.roundNo})
	}
	r19sApplyAssertInputs()
	r19sPhase = "before-command"
	r19sTrace("before-command", nil)
}

func r19sBeginRun(c *Char, idx int) {
	if !r19sActive {
		return
	}
	r19sRunLabel = r19sLabel(c)
	r19sRunIdx = idx
	r19sPhase = "actionRun"
}

func r19sClearRun() {
	if !r19sActive {
		return
	}
	r19sRunLabel = ""
	r19sRunIdx = -1
}

func r19sEventStateChange(c *Char, oldNo, newNo int32) {
	if !r19sActive || !r19sWatched(c) {
		return
	}
	r19sEvent("state_change", c, map[string]any{"from": oldNo, "to": newNo})
}

func r19sEventVarWrite(c *Char, op string, idx, oldV, newV int32) {
	if !r19sActive || !r19sWatched(c) {
		return
	}
	r19sEvent("var_write", c, map[string]any{"op": op, "idx": idx, "old": oldV, "new": newV})
}

func r19sEventHelperCreate(parent, h *Char) {
	if !r19sActive || h == nil || parent == nil {
		return
	}
	r19sEvent("helper_create", parent, map[string]any{
		"helper": r19sBrief(h),
		"x":      r19sRound3(h.pos[0]),
		"y":      r19sRound3(h.pos[1]),
	})
}

func r19sEventDestroySelf(target, caller *Char, accepted, self bool) {
	if !r19sActive {
		return
	}
	if !(r19sWatched(target) || r19sWatched(caller)) {
		return
	}
	r19sEvent("destroyself_call", target, map[string]any{
		"accepted":       accepted,
		"self":           self,
		"caller":         r19sBrief(caller),
		"csDestroyAfter": target != nil && target.csf(CSF_destroy),
	})
}

func r19sEventCmdInit(c *Char, own bool) {
	if !r19sActive || c == nil || c.helperIndex == 0 || !r19sWatched(c) {
		return
	}
	r19sEvent("cmd_init", c, map[string]any{"own": own})
}

func r19sEventCharRemove(c *Char) {
	if !r19sActive || !r19sWatched(c) {
		return
	}
	r19sEvent("char_remove", c, map[string]any{})
}

func r19sFrameEnd() {
	if !r19sActive || r19sEncoder == nil {
		return
	}
	if !sys.tickNextFrame() {
		return
	}
	r19sTrace("end", nil)
	if int(r19sFrame) >= r19sMaxFrames-1 {
		r19sSeq++
		r19sWrite(map[string]any{
			"rec": "done", "seq": r19sSeq, "frame": r19sFrame,
			"scenario": r19sScen.Name, "maxFrames": r19sMaxFrames,
			"rs2FirstFrame": r19sRS2First,
		})
		_ = r19sFile.Sync()
		_ = r19sFile.Close()
		r19sEncoder = nil
		r19sActive = false
		fmt.Fprintln(os.Stderr, "R19S_PROBE_DONE", r19sScen.Name)
		os.Exit(0)
	}
}
