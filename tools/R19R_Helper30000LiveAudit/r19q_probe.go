package main

// R19R helper 30000 live replay probe (observation-only instrumentation).
// Built into an isolated copy of pinned Ikemen-GO 5dac5caf. It never changes
// engine decisions: it injects the scenario's device button vector at the same
// stage as the prior combat-research harness and records frame snapshots plus
// ordered events (helper create, cmd buffer init, var(59) writes, DestroySelf
// call, char removal). Only roots and helpers with helperId 30000 are logged.

import (
	"encoding/json"
	"fmt"
	"math"
	"os"
)

var r19qLabels = []string{
	"single_c", "single_z", "single_start", "press_group", "hold_group",
	"aux_c_slash", "aux_z_slash", "pair_z_group", "pair_c_group",
	"dir_F", "dir_B", "dir_U", "dir_D",
}

var r19qButtonIndex = map[string]int{
	"up": 0, "down": 1, "left": 2, "right": 3,
	"a": 4, "b": 5, "c": 6, "x": 7, "y": 8, "z": 9, "s": 10, "d": 11, "w": 12, "m": 13,
}

var r19qButtonBit = map[string]InputBits{
	"up": IB_PU, "down": IB_PD, "left": IB_PL, "right": IB_PR,
	"a": IB_A, "b": IB_B, "c": IB_C, "x": IB_X, "y": IB_Y, "z": IB_Z, "s": IB_S, "d": IB_D, "w": IB_W, "m": IB_M,
}

type r19qInputWindow struct {
	Seat       int      `json:"seat"`
	Buttons    []string `json:"buttons"`
	StartFrame *int     `json:"startFrame,omitempty"`
	EndFrame   *int     `json:"endFrame,omitempty"`
	StartRS2   *int     `json:"startRS2,omitempty"`
	LenRS2     *int     `json:"lenRS2,omitempty"`
}

type r19qScenario struct {
	Name         string             `json:"name"`
	MaxFrames    int                `json:"maxFrames"`
	Seed         *int               `json:"seed,omitempty"`
	Inputs       []r19qInputWindow  `json:"inputs"`
	AssertInputs []r19qAssertWindow `json:"assertInputs,omitempty"`
}

type r19qAssertWindow struct {
	Seat       int      `json:"seat"`
	Buttons    []string `json:"buttons"`
	StartFrame *int     `json:"startFrame,omitempty"`
	EndFrame   *int     `json:"endFrame,omitempty"`
	StartRS2   *int     `json:"startRS2,omitempty"`
	LenRS2     *int     `json:"lenRS2,omitempty"`
}

var (
	r19qReady        bool
	r19qActive       bool
	r19qTracePath    string
	r19qScenarioPath string
	r19qNameMapPath  string
	r19qScen         r19qScenario
	r19qNameMap      map[string]string
	r19qFile         *os.File
	r19qEncoder      *json.Encoder
	r19qFrame        int32 = -1
	r19qSeq          int64
	r19qPhase              = "init"
	r19qRS2First     int32 = -1
	r19qLastRound    int32 = -1
	r19qMaxFrames          = 150
	r19qTrackedId          = int32(30000)
)

func r19qFail(format string, args ...any) {
	fmt.Fprintf(os.Stderr, "R19Q_PROBE_ERROR "+format+"\n", args...)
	if r19qFile != nil {
		r19qFile.Close()
	}
	os.Exit(2)
}

func r19qEnsureReady() {
	if r19qReady {
		return
	}
	r19qReady = true
	r19qTracePath = os.Getenv("R19Q_TRACE")
	if r19qTracePath == "" {
		return
	}
	r19qScenarioPath = os.Getenv("R19Q_SCENARIO")
	r19qNameMapPath = os.Getenv("R19Q_NAME_MAP")
	if r19qScenarioPath != "" {
		raw, err := os.ReadFile(r19qScenarioPath)
		if err != nil {
			r19qFail("read scenario: %v", err)
		}
		if err := json.Unmarshal(raw, &r19qScen); err != nil {
			r19qFail("parse scenario: %v", err)
		}
	}
	if r19qScen.MaxFrames > 0 {
		r19qMaxFrames = r19qScen.MaxFrames
	}
	if r19qNameMapPath != "" {
		raw, err := os.ReadFile(r19qNameMapPath)
		if err != nil {
			r19qFail("read name map: %v", err)
		}
		if err := json.Unmarshal(raw, &r19qNameMap); err != nil {
			r19qFail("parse name map: %v", err)
		}
	}
	if r19qNameMap == nil {
		r19qNameMap = map[string]string{}
	}
	for _, win := range r19qScen.Inputs {
		if win.Seat < 0 || win.Seat >= MaxPlayerNo {
			r19qFail("scenario seat out of range: %d", win.Seat)
		}
		for _, b := range win.Buttons {
			if _, ok := r19qButtonIndex[b]; !ok {
				r19qFail("unknown scenario button %q", b)
			}
		}
	}
	for _, win := range r19qScen.AssertInputs {
		if win.Seat < 0 || win.Seat >= MaxPlayerNo {
			r19qFail("assertion seat out of range: %d", win.Seat)
		}
		for _, b := range win.Buttons {
			if _, ok := r19qButtonBit[b]; !ok {
				r19qFail("unknown assert button %q", b)
			}
		}
	}
	f, err := os.Create(r19qTracePath)
	if err != nil {
		fmt.Fprintf(os.Stderr, "R19Q_PROBE_ERROR create trace: %v\n", err)
		os.Exit(2)
	}
	r19qFile = f
	r19qEncoder = json.NewEncoder(f)
	r19qActive = true
}

func r19qWrite(rec map[string]any) {
	if !r19qActive || r19qEncoder == nil {
		return
	}
	if err := r19qEncoder.Encode(rec); err != nil {
		r19qFail("encode trace: %v", err)
	}
}

func r19qNextSeq() int64 {
	r19qSeq++
	return r19qSeq
}

func r19qButtonBitsForSeat(seat int) [14]bool {
	var out [14]bool
	if !r19qActive || seat < 0 {
		return out
	}
	for _, win := range r19qScen.Inputs {
		if win.Seat != seat {
			continue
		}
		if r19qWindowActive(win.StartFrame, win.EndFrame, win.StartRS2, win.LenRS2) {
			for _, b := range win.Buttons {
				out[r19qButtonIndex[b]] = true
			}
		}
	}
	return out
}

func r19qInjectedString(bits [14]bool) string {
	out := ""
	order := []string{"up", "down", "left", "right", "a", "b", "c", "x", "y", "z", "s", "d", "w", "m"}
	for i, name := range order {
		if bits[i] {
			out += name
		}
	}
	return out
}

func r19qWindowActive(fwin *int, fend *int, srs2 *int, lrs2 *int) bool {
	if srs2 != nil {
		ln := 1
		if lrs2 != nil {
			ln = *lrs2
		}
		if r19qRS2First < 0 {
			return false
		}
		start := int(r19qRS2First) + *srs2
		return int(r19qFrame) >= start && int(r19qFrame) < start+ln
	}
	start := 0
	if fwin != nil {
		start = *fwin
	}
	end := math.MaxInt32
	if fend != nil {
		end = *fend
	}
	return int(r19qFrame) >= start && int(r19qFrame) < end
}

func r19qApplyAssertInputs() {
	for _, win := range r19qScen.AssertInputs {
		if win.Seat < 0 || win.Seat >= len(sys.chars) || len(sys.chars[win.Seat]) == 0 {
			continue
		}
		if !r19qWindowActive(win.StartFrame, win.EndFrame, win.StartRS2, win.LenRS2) {
			continue
		}
		root := sys.chars[win.Seat][0]
		for _, b := range win.Buttons {
			root.inputFlag |= r19qButtonBit[b]
		}
	}
}

func r19qInjectInput(c *Char, original [14]bool) [14]bool {
	r19qEnsureReady()
	if !r19qActive || c == nil {
		return original
	}
	return r19qButtonBitsForSeat(c.playerNo)
}

func r19qRound3(v float32) float64 {
	return math.Round(float64(v)*1000) / 1000
}

func r19qTracked(c *Char) bool {
	if c == nil {
		return false
	}
	return c.helperIndex == 0 || (c.helperIndex > 0 && (c.helperId == r19qTrackedId || c.helperId == 7600))
}

func r19qKeyctrlMask(c *Char) int {
	m := 0
	for i, v := range c.keyctrl {
		if v {
			m |= 1 << i
		}
	}
	return m
}

func r19qActorBrief(c *Char) map[string]any {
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
		"hId":   c.helperId,
		"state": c.ss.no,
		"st":    c.ss.time,
		"minus": int(c.minus),
		"var59": c.varGet(59).ToI(),
		"pause": c.pauseBool,
		"hitP":  c.hitPauseTime,
		"shake": c.ghv.hitshaketime,
		"pMove": c.pauseMovetime,
		"sMove": c.superMovetime,
		"csD":   c.csf(CSF_destroy),
		"ctrl":  c.scf(SCF_ctrl),
		"cmd":   c.cmd != nil,
	}
	if c.helperIndex > 0 {
		m["parentId"] = c.parentId
		m["kc"] = r19qKeyctrlMask(c)
	}
	return m
}

func r19qCmdList(c *Char) *CommandList {
	if c == nil || c.cmd == nil || c.playerNo < 0 || c.playerNo >= len(c.cmd) {
		return nil
	}
	return &c.cmd[c.playerNo]
}

func r19qActorSnapshot(c *Char, root *Char) map[string]any {
	m := r19qActorBrief(c)
	m["life"] = c.life
	m["disabled"] = c.scf(SCF_disabled)
	m["posX"] = r19qRound3(c.pos[0])
	ownCmd := false
	if c.cmd != nil && root != nil && root.cmd != nil && len(c.cmd) > 0 && len(root.cmd) > 0 {
		ownCmd = &c.cmd[0] != &root.cmd[0]
	}
	m["ownCmd"] = ownCmd
	m["inFlag"] = int(c.inputFlag)
	if c.helperIndex > 0 && root != nil {
		m["rootVar59"] = root.varGet(59).ToI()
	}
	cl := r19qCmdList(c)
	if cl != nil && cl.Buffer != nil {
		ib := cl.Buffer
		m["keys"] = [3]int32{ib.cb, ib.zb, ib.sb}
		rootCl := r19qCmdList(root)
		ownBuf := rootCl != nil && rootCl.Buffer != nil && cl.Buffer != rootCl.Buffer
		m["ownBuf"] = ownBuf
		groups := make([]int32, 0, len(r19qLabels)*2)
		for _, label := range r19qLabels {
			raw, ok := r19qNameMap[label]
			count, max := int32(0), int32(0)
			if ok && raw != "" {
				if idx, ok := cl.Names[raw]; ok && idx >= 0 && idx < len(cl.Commands) {
					for i := range cl.Commands[idx] {
						cu := cl.Commands[idx][i].curbuftime
						if cu > 0 {
							count++
						}
						if cu > max {
							max = cu
						}
					}
				}
			}
			groups = append(groups, count, max)
		}
		m["g"] = groups
	}
	return m
}

func r19qAssertedString(seat int) string {
	out := ""
	for _, win := range r19qScen.AssertInputs {
		if win.Seat != seat {
			continue
		}
		if r19qWindowActive(win.StartFrame, win.EndFrame, win.StartRS2, win.LenRS2) {
			for _, b := range win.Buttons {
				out += b
			}
		}
	}
	return out
}

func r19qAssertedSeatSummary() map[string]string {
	out := map[string]string{}
	maxSeats := 2
	if len(sys.chars) < maxSeats {
		maxSeats = len(sys.chars)
	}
	for seat := 0; seat < maxSeats; seat++ {
		out[fmt.Sprintf("p%d", seat+1)] = r19qAssertedString(seat)
	}
	return out
}

func r19qInjectedSeatSummary() map[string]string {
	out := map[string]string{}
	maxSeats := 2
	if len(sys.chars) < maxSeats {
		maxSeats = len(sys.chars)
	}
	for seat := 0; seat < maxSeats; seat++ {
		out[fmt.Sprintf("p%d", seat+1)] = r19qInjectedString(r19qButtonBitsForSeat(seat))
	}
	return out
}

func r19qTrace(phase string, c *Char) {
	r19qEnsureReady()
	if !r19qActive {
		return
	}
	if c != nil && !r19qTracked(c) {
		return
	}
	r19qPhase = phase
	actors := make([]any, 0, 4)
	for seat := 0; seat < len(sys.chars); seat++ {
		list := sys.chars[seat]
		if len(list) == 0 {
			continue
		}
		root := list[0]
		for _, ch := range list {
			if ch == nil || !r19qTracked(ch) {
				continue
			}
			actors = append(actors, r19qActorSnapshot(ch, root))
		}
	}
	rec := map[string]any{
		"rec":         "trace",
		"seq":         r19qNextSeq(),
		"frame":       r19qFrame,
		"phase":       phase,
		"roundState":  sys.roundState(),
		"intro":       sys.intro,
		"roundNo":     sys.roundNo,
		"tickCount":   sys.tickCount,
		"matchTime":   sys.matchTime,
		"pausetime":   sys.pausetime,
		"supertime":   sys.supertime,
		"pauseEndCmd": sys.pauseendcmdbuftime,
		"superEndCmd": sys.superendcmdbuftime,
		"inj":         r19qInjectedSeatSummary(),
		"assert":      r19qAssertedSeatSummary(),
		"actors":      actors,
	}
	if c != nil {
		rec["phaseChar"] = r19qActorBrief(c)
	}
	r19qWrite(rec)
}

func r19qEvent(kind string, c *Char, fields map[string]any) {
	r19qEnsureReady()
	if !r19qActive {
		return
	}
	rec := map[string]any{
		"rec":        "event",
		"seq":        r19qNextSeq(),
		"frame":      r19qFrame,
		"phase":      r19qPhase,
		"roundState": sys.roundState(),
		"tickCount":  sys.tickCount,
		"kind":       kind,
	}
	if c != nil {
		rec["actor"] = r19qActorBrief(c)
	}
	for k, v := range fields {
		rec[k] = v
	}
	r19qWrite(rec)
}

func r19qBeginTick() {
	r19qEnsureReady()
	if !r19qActive {
		return
	}
	r19qFrame++
	if r19qFrame == 0 {
		if r19qScen.Seed != nil {
			sys.randseed = int32(*r19qScen.Seed)
		}
		rec := map[string]any{
			"rec": "start", "seq": r19qNextSeq(), "frame": 0,
			"scenario": r19qScen.Name, "seed": sys.randseed,
			"labels": r19qLabels, "maxFrames": r19qMaxFrames,
		}
		r19qWrite(rec)
	}
	rs := sys.roundState()
	if rs != r19qLastRound {
		old := r19qLastRound
		r19qLastRound = rs
		if r19qFrame > 0 || old >= 0 {
			r19qEvent("round_state", nil, map[string]any{"old": old, "new": rs, "intro": sys.intro})
		}
	}
	if r19qRS2First < 0 && rs == 2 {
		r19qRS2First = r19qFrame
		r19qEvent("round_state2_first", nil, map[string]any{"intro": sys.intro, "roundNo": sys.roundNo})
	}
	r19qApplyAssertInputs()
	r19qPhase = "before-command"
	r19qTrace("before-command", nil)
}

func r19qEventHelperCreate(parent, h *Char) {
	if !r19qActive || h == nil || !(h.helperId == r19qTrackedId || h.helperId == 7600) {
		return
	}
	fields := map[string]any{
		"helper":    r19qActorBrief(h),
		"kc":        r19qKeyctrlMask(h),
		"pauseMove": h.pauseMovetime,
		"superMove": h.superMovetime,
		"posX":      r19qRound3(h.pos[0]),
		"posY":      r19qRound3(h.pos[1]),
		"facing":    r19qRound3(h.facing),
	}
	r19qEvent("helper_create", parent, fields)
}

func r19qEventDestroySelf(target, caller *Char, accepted, self bool) {
	if !r19qActive {
		return
	}
	if !(r19qTracked(target) || r19qTracked(caller)) {
		return
	}
	r19qEvent("destroyself_call", target, map[string]any{
		"accepted":       accepted,
		"self":           self,
		"caller":         r19qActorBrief(caller),
		"csDestroyAfter": target != nil && target.csf(CSF_destroy),
	})
}

func r19qEventCmdInit(c *Char, own bool) {
	if !r19qActive || c == nil || !(c.helperId == r19qTrackedId || c.helperId == 7600) {
		return
	}
	r19qEvent("cmd_init", c, map[string]any{"own": own})
}

func r19qEventCharRemove(c *Char) {
	if !r19qActive || !r19qTracked(c) {
		return
	}
	r19qEvent("char_remove", c, map[string]any{})
}

func r19qEventVarSet59(c *Char, op string, in, oldV, newV int32) {
	if !r19qActive || !r19qTracked(c) {
		return
	}
	r19qEvent("varset59", c, map[string]any{"op": op, "in": in, "old": oldV, "new": newV})
}

func r19qEventVarRange59(c *Char, first, last, oldV, newV int32) {
	if !r19qActive || !r19qTracked(c) {
		return
	}
	r19qEvent("varrange59", c, map[string]any{"first": first, "last": last, "old": oldV, "new": newV})
}

func r19qFrameEnd() {
	if !r19qActive || r19qEncoder == nil {
		return
	}
	if !sys.tickNextFrame() {
		return
	}
	r19qTrace("end", nil)
	if int(r19qFrame) >= r19qMaxFrames-1 {
		r19qSeq++
		r19qWrite(map[string]any{
			"rec": "done", "seq": r19qSeq, "frame": r19qFrame,
			"scenario": r19qScen.Name, "maxFrames": r19qMaxFrames,
			"rs2FirstFrame": r19qRS2First,
		})
		_ = r19qFile.Sync()
		_ = r19qFile.Close()
		r19qEncoder = nil
		r19qActive = false
		fmt.Fprintln(os.Stderr, "R19Q_PROBE_DONE", r19qScen.Name)
		os.Exit(0)
	}
}
