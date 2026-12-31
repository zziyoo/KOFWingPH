package main

import (
	"encoding/json"
	"math"
	"os"
	"sort"
	"testing"
)

// A test-only entry into the pinned engine. This file is copied into a private
// working directory. No engine character, controller or expression is replaced.
type actionTick struct {
	TickNo, HitPause, Hit, Guarded, Reversed int32
	Commands                                 []string
	Counts                                   *struct{ Hits, UniqueHits, Guards int32 }
}

type actionCase struct {
	Seat                                                    int
	State, Previous, Ticks, Seed, Power, MaxPower, Life     int32
	Facing, Gap, Front, Back, Velocity, InitialY, InitialVy float32
	Animation                                               *int32
	Control                                                 *bool
	VariableWrites                                          map[int32]int32
	Tape                                                    []actionTick
	Keys                                                    []uint16
	Limit                                                   *int
	Variables                                               [60]int32
	Floats                                                  [40]float32
}

func actionRoot(t *testing.T, def string) (*Char, *Char) {
	t.Helper()
	cfg, err := loadConfig("source-action-headless.ini")
	if err != nil {
		t.Fatal(err)
	}
	sys.cfg = *cfg
	sys.setGameSize(320, 240)
	sys.fightScreen.localcoord = [2]int32{320, 240}
	sys.fightScreen.sff = newSff()
	sys.fightScreen.snd = newSnd()
	sys.fightScreen.animTable = NewAnimationTable()
	sys.fightScreen.fnt = map[int]*Fnt{}
	for _, name := range []string{"go", "f"} {
		sys.ffx[name] = newFightFx()
		sys.ffx[name].animTable = NewAnimationTable()
	}
	sys.cmdFlags = map[string]string{"-nosound": ""}
	sys.cfg.Common.States = nil
	sys.cfg.Common.Air = nil
	sys.cfg.Common.Fx = nil
	sys.cfg.Common.Shaders = nil
	sys.sel.gameParams = newGameParams()
	sys.replayFile = &ReplayFile{}
	sys.resetRemapInput()
	sys.fightScreen.round = newFightScreenRound(newSnd())
	for i := range sys.fightScreen.actions {
		sys.fightScreen.actions[i] = newFightScreenAction()
	}
	sys.fightScreen.round.fadeIn, sys.fightScreen.round.fadeOut = newFade(), newFade()
	sys.roundNo = 1
	sys.curRoundTime = -1
	sys.finishType, sys.winTeam = FT_NotYet, -1
	sys.xmin, sys.xmax = -600, 600
	sys.cam.Scale = 1
	sys.stage = newStage("")
	sys.stage.autoturn = true
	sys.stage.scale = [2]float32{1, 1}
	sys.cam.stageCamera = sys.stage.stageCamera
	sys.cam.Init()
	sys.charList.clear()
	sys.numSimul = [2]int32{1, 1}
	for i := 0; i < 2; i++ {
		c := newChar(i, 0)
		sys.stage.p[i].facing = int32(1 - 2*i)
		c.teamside = i
		c.stillLoading = true
		gi := &sys.cgi[i]
		if err = c.load(def, gi); err != nil {
			t.Fatal(err)
		}
		gi.states, err = newCharCompiler().Compile(c, def, gi)
		if err != nil {
			t.Fatal(err)
		}
		c.stillLoading = false
		gi.palno = 1
		c.resetModifyPlayer()
		sys.chars[i] = []*Char{c}
	}
	sys.initPlayerID()
	sys.SetupCharRoundStart()
	for i := 0; i < 2; i++ {
		c := sys.chars[i][0]
		sys.charList.add(c)
		c.posReset()
		c.clearState()
		c.prepareNextRound()
		c.setCtrl(true)
		c.ss.sb = newStateBytecode(i)
		c.ss.no, c.ss.physics = 0, ST_S
		c.changeAnim(0, i, -1, "")
		for j := range c.cmd {
			c.cmd[j].BufReset()
		}
	}
	sys.intro = 0
	return sys.chars[0][0], sys.chars[1][0]
}

func actionSample(c *Char, q actionCase, tick int32) {
	// Supply external facts only, never the expected state, variables, AIR or motion.
	sys.matchTime = tick
	var sample actionTick
	for _, s := range q.Tape {
		if s.TickNo == tick {
			sample = s
		}
	}
	c.hitPauseTime = sample.HitPause
	if sample.Counts != nil {
		c.hitCount, c.uniqHitCount, c.guardCount = sample.Counts.Hits, sample.Counts.UniqueHits, sample.Counts.Guards
	}
	if !c.hitPause() {
		c.widthPlayer, c.widthEdge = [2]float32{}, [2]float32{}
		c.unsetCSF(CSF_posfreeze)
	}
	if !c.hitPause() || c.stWgi().mugenver[0] == 1 {
		c.unsetASF(ASF_nofacep2 | ASF_noautoturn)
	}
	c.mctype, c.mctime = MC_Hit, sample.Hit
	if sample.Guarded > 0 {
		c.mctype, c.mctime = MC_Guarded, sample.Guarded
	}
	if sample.Reversed > 0 {
		c.mctype, c.mctime = MC_Reversed, sample.Reversed
	}
	if len(q.Keys) != 0 {
		// Native command lists retain their timers across physical samples.
		return
	}
	for j := range c.cmd {
		cl := &c.cmd[j]
		cl.BufReset()
		for _, name := range sample.Commands {
			commands := cl.Get(name)
			for n := range commands {
				commands[n].curbuftime = 1
			}
		}
	}
}

func actionKeys(c *Char, mask uint16) []string {
	key := func(i uint) bool { return mask&(1<<i) != 0 }
	b, f := key(2), key(3)
	if c.facing < 0 {
		b, f = f, b
	}
	cl := &c.cmd[c.playerNo]
	cl.Buffer.updateInputTime(key(0), key(1), key(2), key(3), b, f,
		key(4), key(5), key(6), key(7), key(8), key(9), key(10), key(11), key(12), key(13))
	cl.Step(false, false, false, false, 0)
	active := []string{}
	for name, i := range cl.Names {
		if c.command(c.playerNo, i) {
			active = append(active, name)
		}
	}
	sort.Strings(active)
	return active
}

func actionPositive(t *testing.T, c *Char) map[string]any {
	c.stateChange2()
	c.minus = 0
	c.ss.sb.run(c)
	if !c.hitPause() {
		c.posUpdate()
		if c.ss.physics == ST_A && c.vel[1] > 0 && c.pos[1] >= 0 && c.ss.no != 105 {
			c.changeState(52, -1, -1, "")
		}
		c.ss.time++
	}
	if c.anim == nil || len(c.anim.frames) == 0 {
		t.Fatal("no native AIR")
	}
	return actionObserve(c)
}

// Run the authored -1 and own-root positive phase from a physical tape.
// No destination, command name, or per-frame observation enters this path.
func actionPhysical(t *testing.T, enc *json.Encoder, c, p *Char, q actionCase) {
	if q.State != 0 || q.Control != nil || q.Animation != nil || q.VariableWrites != nil || q.Tape != nil {
		t.Fatal("unexpected selector output on physical input path")
	}
	if !c.keyctrl[0] || c.controller < 0 {
		t.Fatal("physical input requires human root command control")
	}
	selection, ok := c.gi().states[-1]
	if !ok {
		t.Fatal("missing native -1")
	}
	p.setPower(q.Power)
	for _, root := range []*Char{c, p} {
		root.minus = -1
		root.changeState(root.ss.no, -1, -1, "")
		actionPositive(t, root)
	}
	boundary := len(q.Keys) - 1
	total := boundary + int(q.Ticks)
	if q.Limit != nil {
		// Compare only the successful prefix. The failing controller and any
		// global side effects that it requests are outside this test.
		if *q.Limit < 0 || *q.Limit >= total {
			t.Fatal("invalid partial physical trace length")
		}
		total = *q.Limit
	}
	for i := 0; i < total; i++ {
		actionSample(c, q, int32(i))
		var mask uint16
		if i <= boundary {
			mask = q.Keys[i]
		}
		names := actionKeys(c, mask)
		c.minus = -1
		selection.run(c)
		var selected *int32
		if c.stchtmp {
			state := c.ss.no
			selected = &state
		}
		if (i == boundary) != (selected != nil) {
			t.Fatalf("unexpected native selection boundary at tick %d", i)
		}
		self := actionPositive(t, c)
		actionSample(p, actionCase{}, int32(i))
		actionPositive(t, p)
		if err := enc.Encode(map[string]any{"selected": selected, "commands": names, "step": self}); err != nil {
			t.Fatal(err)
		}
	}
}

func actionObserve(c *Char) map[string]any {
	anim := c.anim
	frame := anim.curFrame()
	row := map[string]any{
		"state": c.ss.no, "prev": c.ss.prevno, "time": c.ss.time,
		"air": c.animNo, "clock": anim.curtime, "animTime": anim.AnimTime(),
		"elem": anim.curelem + 1, "elemTime": anim.curelemtime,
		"frame": []int32{frame.Group, frame.Number, frame.Xoffset, frame.Yoffset, frame.Time, int32(frame.Hscale), int32(frame.Vscale)},
		"appearance": []uint32{uint32(frame.TransType), uint32(frame.SrcAlpha), uint32(frame.DstAlpha),
			math.Float32bits(frame.Xscale), math.Float32bits(frame.Yscale), math.Float32bits(frame.Angle)},
		"attack": append([][4]float32{}, frame.Clsn1...), "hurt": append([][4]float32{}, frame.Clsn2...),
		"face": c.facing, "ctrl": c.ctrl(), "physics": c.ss.physics.TriggerValue(),
		"st": c.ss.stateType.TriggerValue(), "mt": c.ss.moveType.TriggerValue(),
		"width": []uint32{math.Float32bits(c.widthPlayer[0]), math.Float32bits(c.widthPlayer[1]),
			math.Float32bits(c.widthEdge[0]), math.Float32bits(c.widthEdge[1])},
		"power": c.getPower(), "priority": c.sprPriority, "juggle": c.juggle,
		"pos":  []uint32{math.Float32bits(c.pos[0]), math.Float32bits(c.pos[1]), math.Float32bits(c.vel[0]), math.Float32bits(c.vel[1])},
		"seed": sys.randseed, "hit": nil,
	}
	var ints [60]int32
	var floats [40]uint32
	for i := range ints {
		ints[i] = c.varGet(int32(i)).ToI()
	}
	for i := range floats {
		floats[i] = math.Float32bits(c.fvarGet(int32(i)).ToF())
	}
	row["ivars"], row["fvars"] = ints, floats
	row["contact"] = []int32{c.moveHit(), c.moveGuarded(), c.moveReversed()}
	row["counts"] = []int32{c.hitCount, c.uniqHitCount, c.guardCount}
	local := func(group int32) [][4]uint32 {
		boxes := c.getClsnLocal(group)
		result := make([][4]uint32, len(boxes))
		for i, b := range boxes {
			for j, v := range b.rect {
				result[i][j] = math.Float32bits(v)
			}
		}
		return result
	}
	row["localAttack"], row["localHurt"], row["player"] = local(1), local(2), local(3)[0]
	h := c.hitdef
	row["attackDistance"] = [2]uint32{math.Float32bits(h.guard_dist_x[0]), math.Float32bits(h.guard_dist_x[1])}
	if h.attr != 0 {
		row["hit"] = []int32{h.hitdamage, h.guarddamage, h.pausetime[0], h.pausetime[1], h.guard_pausetime[0], h.guard_pausetime[1]}
	}
	if !c.hitPause() {
		c.updateCurFrame()
		anim.Action()
	}
	row["nextClock"] = anim.curtime
	row["nextElem"] = anim.curelem + 1
	return row
}

func TestSourceActionPhase(t *testing.T) {
	data, err := os.ReadFile(os.Getenv("ACTION_CASE"))
	if err != nil {
		t.Fatal(err)
	}
	var q actionCase
	if err = json.Unmarshal(data, &q); err != nil {
		t.Fatal(err)
	}
	c, p := actionRoot(t, os.Getenv("ACTION_DEF"))
	if q.Seat == 1 {
		c, p = p, c
	}
	c.facing, p.facing = q.Facing, -q.Facing
	c.pos, p.pos = [3]float32{0, q.InitialY, 0}, [3]float32{q.Gap * q.Facing, 0, 0}
	c.vel = [3]float32{q.Velocity, q.InitialVy, 0}
	c.ss.no = q.Previous
	if q.Previous == 11 {
		c.ss.stateType, c.ss.physics = ST_C, ST_C
	}
	c.changeAnim(q.Previous, c.playerNo, -1, "")
	c.setPower(q.Power)
	for k, v := range q.Variables {
		c.cnsvar[int32(k)] = v
	}
	for k, v := range q.Floats {
		c.cnsfvar[int32(k)] = v
	}
	for k, v := range q.VariableWrites {
		c.cnsvar[k] = v
	}
	sys.randseed = q.Seed
	out, err := os.OpenFile(os.Getenv("ACTION_OUT"), os.O_WRONLY|os.O_CREATE|os.O_EXCL, 0600)
	if err != nil {
		t.Fatal(err)
	}
	defer out.Close()
	enc := json.NewEncoder(out)
	size := func(b [4]float32) [4]uint32 {
		return [4]uint32{math.Float32bits(b[2]), math.Float32bits(-b[0]), math.Float32bits(b[1]), math.Float32bits(b[3])}
	}
	dist := c.size.attack.dist.width
	if err = enc.Encode(map[string]any{"life": c.lifeMax, "power": c.powerMax,
		"scaleX": math.Float32bits(c.size.xscale), "scaleY": math.Float32bits(c.size.yscale), "height": math.Float32bits(-c.size.standbox[1]),
		"attackDistance": [2]uint32{math.Float32bits(dist[0]), math.Float32bits(dist[1])},
		"standing":       size(c.size.standbox), "crouching": size(c.size.crouchbox), "airborne": size(c.size.airbox)}); err != nil {
		t.Fatal(err)
	}
	if q.Ticks == 0 {
		return
	}
	if len(q.Keys) != 0 {
		actionPhysical(t, enc, c, p, q)
		return
	}
	for i := int32(0); i < q.Ticks; i++ {
		actionSample(c, q, i)
		if i == 0 {
			// The external command selector already chose this transition.
			var anim, ctrl int32 = -1, -1
			if q.Animation != nil {
				anim = *q.Animation
			}
			if q.Control != nil {
				ctrl = Btoi(*q.Control)
			}
			c.minus = -1
			c.changeState(q.State, anim, ctrl, "")
		}
		if err = enc.Encode(actionPositive(t, c)); err != nil {
			t.Fatal(err)
		}
	}
}
