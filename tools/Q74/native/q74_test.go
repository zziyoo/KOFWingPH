package main

import (
	"fmt"
	"os"
	"strconv"
	"testing"
)

// Source-only harness in the engine package. No game loop, renderer, sound
// output or external screenpack is initialized. Never write to the checkout.
func TestQ74(t *testing.T) {
	cfg, err := loadConfig("q74-headless.ini")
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
	// Reserve the FX prefixes so default system ZSS parses without shipping
	// common art or sound banks. Collision uses each character's own AIR.
	sys.ffx["go"] = newFightFx()
	sys.ffx["go"].animTable = NewAnimationTable()
	sys.ffx["f"] = newFightFx()
	sys.ffx["f"].animTable = NewAnimationTable()
	sys.cmdFlags = map[string]string{"-nosound": ""}
	if os.Getenv("NOEXTRA") == "1" {
		sys.cfg.Common.States = nil
		sys.cfg.Common.Air = nil
		sys.cfg.Common.Cmd = nil
	}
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
	sys.fightScreen.round.ctrl_time = 2
	sys.fightScreen.round.start_waittime = 2
	sys.intro = 5
	sys.roundNo = 1
	sys.curRoundTime = -1
	sys.finishType = FT_NotYet
	sys.winTeam = -1
	sys.randseed = 1
	sys.xmin = -160
	sys.xmax = 160
	sys.cam.Scale = 1
	sys.stage = newStage("")
	sys.stage.scale = [2]float32{1, 1}
	sys.cam.stageCamera = sys.stage.stageCamera
	sys.cam.Init()
	sys.charList.clear()
	sys.numSimul = [2]int32{1, 1}
	defs := [2]string{"chars/kriz/Krizalid.def", "chars/zero/Zero2k0Boss.def"}
	p0 := 0
	if os.Getenv("SWAP") == "1" {
		defs[0], defs[1] = defs[1], defs[0]
		p0 = 1
	}
	long := os.Getenv("Q74LONG") == "1"
	roll := os.Getenv("Q74ROLL") == "1"
	gap, _ := strconv.Atoi(os.Getenv("GAP"))
	if long {
		gap = 45
		if roll {
			gap = 49
		}
		if p0 == 0 {
			sys.randseed = 1234567
		}
		sys.xmin, sys.xmax = -600, 600
	}
	if gap == 0 {
		gap = 70
	}
	for i, def := range defs {
		c := newChar(i, 0)
		sys.stage.p[i].facing = int32(1 - i*2)
		sys.stage.p[i].startx = int32(i*gap - gap/2)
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
		fmt.Printf("loaded seat=%d states=%d air=%d life=%d power=%d\n", i, len(gi.states), len(gi.animTable.anims), c.life, c.powerMax)
	}
	sys.initPlayerID()
	sys.SetupCharRoundStart()
	for i := 0; i < 2; i++ {
		c := sys.chars[i][0]
		sys.charList.add(c)
		c.posReset()
		c.setCtrl(false)
		c.clearState()
		c.prepareNextRound()
		for j := range c.cmd {
			c.cmd[j].BufReset()
		}
	}
	for i := 0; i < 2; i++ {
		sys.chars[i][0].selfState(5900, 0, -1, 0, "")
	}
	if long || os.Getenv("ZERO") == "1" {
		p0 = 1 - p0
	}
	a, d := sys.chars[p0][0], sys.chars[1-p0][0]
	tick := 0
	step := func(ka, kd InputBits) {
		sys.replayFile.ibit[p0], sys.replayFile.ibit[1-p0] = ka, kd
		sys.oldTickCount = tick - 1
		sys.tickCount = tick
		sys.tickCountF = float32(tick)
		sys.nextAddTime = 1
		if sys.intro <= sys.fightScreen.round.ctrl_time {
			// No presentation assets are selected for the headless screen.
			sys.fightScreen.round.roundDisplayPhase, sys.fightScreen.round.fightDisplayPhase = 2, 2
		}
		sys.stepRoundState()
		sys.specialFlag = 0
		// Keep the native input buffer, action queue, collision and hit clocks.
		sys.charList.action()
		sys.charUpdate()
		sys.globalCollision()
		sys.globalTick()
		sys.charList.xScreenBound()
		sys.explodUpdate()
		fmt.Printf("Q74 %d round=%d A=%d/%d/%d/%t/%d/%g/%g D=%d/%d/%d/%t/%d/%g/%g life=%d/%d pow=%d/%d shake=%d hit=%d hp=%d guarded=%t threat=%t helpers=%d", tick, sys.roundState(), a.ss.no, a.ss.time, a.animNo, a.ctrl(), a.ss.stateType, a.pos[0], a.vel[0], d.ss.no, d.ss.time, d.animNo, d.ctrl(), d.ss.stateType, d.pos[0], d.vel[0], a.life, d.life, a.power, d.power, d.ghv.hitshaketime, d.ghv.hittime, a.hitPauseTime, d.ghv.guarded, d.inguarddist, len(sys.charList.runOrder)-2)
		if roll {
			// CurrentFrame indexes curelem. drawFrame indexes drawidx,
			// which can still be the previous element after globalTick.
			fmt.Printf(" facing=%g/%g elem=%d/%d draw=%d/%d", a.facing, d.facing, a.anim.curelem+1, d.anim.curelem+1, a.anim.drawidx+1, d.anim.drawidx+1)
		}
		if long || roll {
			fmt.Printf(" input=%d/%d dhp=%d", ka, kd, d.hitPauseTime)
		}
		fmt.Println()
		tick++
	}
	dir := func(actor *Char, sign float32) InputBits {
		if actor.facing*sign == 1 {
			return IB_PR
		}
		return IB_PL
	}
	ready := func() {
		if a.ss.no != 0 || d.ss.no != 0 || !a.ctrl() || !d.ctrl() {
			t.Fatalf("expected two idle actors at %d", tick)
		}
	}
	for tick < 209 {
		step(0, 0)
	}
	ready()
	if long && roll {
		// Cross first. All later input uses the same live-facing and
		// live-distance decisions as the original long round.
		startFacing := a.facing
		step(0, IB_A|IB_X)
		for tick < 249 {
			step(0, 0)
		}
		ready()
		if a.facing != -startFacing || d.facing != startFacing || (d.pos[0]-a.pos[0])*a.facing <= 0 {
			t.Fatal("roll failed to exchange sides")
		}
	} else if roll {
		for tick <= 290 {
			var ka, kd InputBits
			if tick == 209 {
				ka = IB_A | IB_X
			}
			if tick == 255 {
				kd = IB_X
			}
			step(ka, kd)
		}
		ready()
		return
	}
	if !long {
		mode := os.Getenv("MODE")
		first, last, down := 209, 232, 251
		zero := os.Getenv("ZERO") == "1"
		if zero {
			last = 216
		}
		switch mode {
		case "hit":
			last = 208
		case "stand":
		case "low":
			down = 210
		case "late":
			first, down = 210, 211
			if zero {
				last = 215
			}
		case "switch":
			down = 213
		default:
			t.Fatal("unknown input")
		}
		for tick < 250 {
			var ka, kd InputBits
			if tick == 209 {
				ka = IB_X
			}
			if tick >= first && tick <= last {
				kd = dir(d, -1)
				if tick >= down {
					kd |= IB_PD
				}
			}
			step(ka, kd)
		}
		ready()
		wanted := [4]int32{1200, 1470, 21, 18}
		if mode != "hit" {
			wanted = [4]int32{1200, 1500, 10, 9}
		}
		if zero {
			wanted = [4]int32{1500, 1144, 62, 20}
			if mode == "late" {
				wanted = [4]int32{1500, 1200, 0, 0}
			}
			if mode == "switch" {
				wanted = [4]int32{1500, 1200, 62, 20}
			}
		}
		if [4]int32{a.life, d.life, a.power, d.power} != wanted {
			t.Fatal("unexpected short ledger")
		}
		return
	}
	// A is always the owner of the local common library. The second
	// actor is the public common user. Read distance from live engine state.
	play := func(actor *Char, key, other InputBits) {
		if actor == a {
			step(key, other)
		} else {
			step(other, key)
		}
	}
	approach := func(actor *Char, limit float32) {
		for n := 0; (d.pos[0]-a.pos[0])*a.facing > limit; n++ {
			if n >= 80 {
				t.Fatal("walk failed to approach")
			}
			play(actor, dir(actor, 1), 0)
		}
		step(0, 0)
	}
	attack := func(actor *Char, route string, duration int) {
		receiver := a
		if actor == a {
			receiver = d
		}
		for n := 0; n < duration; n++ {
			var key, guard InputBits
			if n == 0 || (route == "chain" && ((actor == a && (n == 8 || n == 16)) || (actor == d && n == 19))) {
				key = IB_X
			}
			if route != "chain" && (actor == a && n <= 7 || actor == d && n <= 23) {
				guard = dir(receiver, -1)
				if route == "low" && n >= 1 {
					guard |= IB_PD
				}
			}
			play(actor, key, guard)
		}
	}
	attack(a, "chain", 36)
	approach(d, 57)
	attack(d, "chain", 55)
	approach(a, 68)
	attack(a, "high", 24)
	approach(d, 68)
	attack(d, "low", 40)
	approach(a, 68)
	attack(d, "high", 40)
	ready()
	if [4]int32{a.life, d.life, a.power, d.power} != [4]int32{1440, 1032, 302, 142} {
		t.Fatal("unexpected long ledger")
	}
}
