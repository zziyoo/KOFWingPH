package main

import (
	"fmt"
	"os"
	"testing"
)

// No GPU work is submitted. Native resetRound ends with a renderer fence.
// Fail if any actual renderer operation is attempted in this test.
type q80Screen struct{ Renderer }

func (q80Screen) Await() {}

func TestQ80(t *testing.T) {
	jump := os.Getenv("Q80JUMP") == "1"
	exchange := os.Getenv("Q80EXCHANGE") == "1"
	air := os.Getenv("Q80AIR") == "1"
	if jump && exchange || air && (jump || exchange) {
		t.Fatal("choose one opening")
	}
	cfg, err := loadConfig("q80-headless.ini")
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
	fs := &sys.fightScreen
	fs.round = readFightScreenRound(IniSection{}, fs.sff, fs.animTable, fs.snd, fs.fnt)
	fs.time = newFightScreenTime()
	fs.timer = newFightScreenTimer()
	fs.match = newFightScreenMatch()
	sys.matchWins = [2]int32{2, 2}
	sys.maxRoundTime = -1
	sys.allPalFX, sys.bgPalFX = newPalFX(), newPalFX()
	sys.sel.charlist = make([]SelectChar, 2)
	sys.sel.stagelist = make([]SelectStage, 1)
	sys.sel.selectedStageNo = 1
	gfx = q80Screen{}
	speaker = &SDLSpeaker{} // Only the mutex for clearAllSound. No device is opened.
	for i := range sys.fightScreen.actions {
		fs.actions[i] = newFightScreenAction()
		fs.winCounts[i] = newFightScreenWinCount()
		fs.winIcons[i] = readFightScreenWinIcon("", IniSection{}, fs.sff, fs.animTable, fs.fnt)
		fs.combos[i] = newFightScreenCombo()
		fs.scores[i] = newFightScreenScore()
		fs.aiLevels[i] = newFightScreenAiLevel()
	}
	sys.fightScreen.round.fadeIn, sys.fightScreen.round.fadeOut = newFade(), newFade()
	sys.fightScreen.round.ctrl_time = 2
	sys.fightScreen.round.start_waittime = 2
	sys.roundNo = 1
	sys.randseed = 1
	sys.xmin = -160
	sys.xmax = 160
	sys.cam.Scale = 1
	sys.stage = newStage("")
	sys.stage.sff = newSff()
	sys.stage.scale = [2]float32{1, 1}
	sys.cam.stageCamera = sys.stage.stageCamera
	sys.cam.Init()
	sys.charList.clear()
	sys.numSimul = [2]int32{1, 1}
	defs := [2]string{"chars/kriz/Krizalid.def", "chars/zero/Zero2k0Boss.def"}
	p0 := 1
	if os.Getenv("SWAP") == "1" {
		defs[0], defs[1] = defs[1], defs[0]
		p0 = 0
	}
	gap := 70
	if air {
		gap = 90
	}
	for i, def := range defs {
		c := newChar(i, 0)
		sys.stage.p[i].facing = int32(1 - i*2)
		sys.stage.p[i].startx = int32(i*gap - gap/2)
		c.teamside = i
		c.selectNo = i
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
		sys.charList.add(sys.chars[i][0])
	}
	// Omit queued texture uploads before the native round reset.
	sys.mainThreadTask = make(chan func(), 65536)
	sys.resetRound()
	sys.roundBackup.Save()
	fmt.Printf("fade=%d\n", fs.round.fadeOut.duration())
	a, d := sys.chars[p0][0], sys.chars[1-p0][0]
	// A is the owner of the local common library, D the public common user.
	// Every probe step is one logical action tick, independent of rendering.
	tick, local, seed := 0, 0, int32(1)
	step := func(ka, kd InputBits) {
		if tick > 8000 {
			t.Fatal("timeout")
		}
		sys.replayFile.ibit[p0], sys.replayFile.ibit[1-p0] = ka, kd
		sys.oldTickCount = local - 1
		sys.tickCount = local
		sys.tickCountF = float32(local)
		sys.nextAddTime = 1
		if sys.intro <= fs.round.ctrl_time {
			fs.round.roundDisplayPhase, fs.round.fightDisplayPhase = 2, 2
			fs.round.koDisplayPhase, fs.round.winDisplayPhase = 2, 2
		}
		sys.stepRoundState()
		pre := a.ss.no
		if sys.supertime != 0 || sys.pausetime != 0 || sys.supertimebuffer < 0 || sys.pausetimebuffer < 0 {
			t.Fatal("unexpected global pause in the logical-step probe")
		}
		sys.specialFlag = 0
		sys.charList.action()
		sys.charUpdate()
		// Read the frame used in collision before globalTick can advance
		// the AIR clock. Box counts are A Clsn1 and D Clsn2.
		var attack string
		if air {
			c1, c2 := -1, -1
			if a.curFrame != nil {
				c1 = len(a.curFrame.Clsn1)
			}
			if d.curFrame != nil {
				c2 = len(d.curFrame.Clsn2)
			}
			// The raw hitdef fields can remain set outside an active attack.
			hd := &a.hitdef
			attack = fmt.Sprintf(" hitdef=%d/%d/%d/%d/%d/%d/%d/%d activebox=%d/%d guarddist=%g",
				hd.id, hd.attr, a.atktmp, hd.p2clsncheck, hd.hitdamage, hd.guarddamage, hd.hitflag, hd.guardflag, c1, c2, hd.guard_dist_x[0])
			if a.ss.no == 600 {
				boxes := 0
				if a.ss.time >= 4 && a.ss.time <= 15 {
					boxes = 1
				}
				if hd.id != 600 || hd.attr <= 0 || a.atktmp != 1 || hd.p2clsncheck != 2 || c1 != boxes || c2 <= 0 {
					t.Fatalf("invalid aerial attack or collision frames at tick %d", tick)
				}
			}
		}
		sys.globalCollision()
		sys.globalTick()
		sys.charList.xScreenBound()
		sys.explodUpdate()
		if sys.getSlowtime() > 0 {
			sys.slowtime--
		}
		// Count forward advances between observed end seeds without
		// executing an extra random call on the engine.
		calls := 0
		for seed != sys.randseed {
			seed = int32((int64(seed) * 16807) % 2147483647)
			calls++
			if calls > 100000 {
				t.Fatalf("seed discontinuity %d", sys.randseed)
			}
		}
		fmt.Printf("Q80 %d r=%d t=%d round=%d intro=%d play=%d match=%d speed=%d pre=%d", tick, sys.roundNo, local, sys.roundState(), sys.intro, sys.curPlayTime, sys.matchTime, sys.slowtime, pre)
		for i, c := range []*Char{a, d} {
			fmt.Printf(" %s=%d/%d/%d/%t/%d/%g/%g/%g/%g/%g/%d/%d/%d/%d", []string{"A", "D"}[i], c.ss.no, c.ss.time, c.animNo, c.ctrl(), c.ss.stateType, c.pos[0], c.vel[0], c.pos[1], c.vel[1], c.facing, c.anim.curelem+1, c.anim.drawidx+1, c.ss.moveType, c.ss.physics)
		}
		fmt.Printf(" life=%d/%d pow=%d/%d pause=%d/%d shake=%d hit=%d ghv=%g/%g/%g/%t/%g/%g/%d/%d/%d/%d", a.life, d.life, a.power, d.power, a.hitPauseTime, d.hitPauseTime, d.ghv.hitshaketime, d.ghv.hittime, d.ghv.xvel, d.ghv.yvel, d.ghv.yaccel, d.ghv.fallflag, d.ghv.fall_xvelocity, d.ghv.fall_yvelocity, d.ghv.fall_time, d.ghv.fallcount, d.ghv.animtype, d.ghv.damage)
		fmt.Printf(" helpers=%d wins=%d/%d winner=%d finish=%d over=%t/%t wait=%d/%d input=%d/%d seed=%d calls=%d", len(sys.charList.runOrder)-2, sys.wins[p0], sys.wins[1-p0], sys.winTeam, sys.finishType, sys.roundOver(), sys.matchOver(), sys.winwaittime, sys.winposetime, ka, kd, sys.randseed, calls)
		fmt.Printf(" vars=%d/%d/%d/%d prev=%d/%d notover=%t fade=%d", a.cnsvar[1], a.cnsvar[14], a.cnsvar[9], a.cnsvar[17], a.ss.prevno, d.ss.prevno, sys.gsf(GSF_roundnotover), fs.round.fadeOut.timeRemaining)
		for j, pn := range []int{p0, 1 - p0} {
			fmt.Printf(" %s=", []string{"fxA", "fxD"}[j])
			for n, e := range sys.explods[pn] {
				if n > 0 {
					fmt.Print("/")
				}
				fmt.Print(e.id)
			}
		}
		for _, h := range sys.charList.runOrder {
			if h.helperIndex > 0 {
				fmt.Printf(" h%d=%d/%d/%d/%d", h.id, h.helperId, h.ss.no, h.ss.time, h.animNo)
			}
		}
		if jump || exchange || air {
			fmt.Printf(" jump=%d/%d/%d", a.cnsvar[3], a.cnsvar[4], a.cnssysvar[1])
		}
		if exchange || air {
			fmt.Printf(" ashake=%d ahit=%d aghv=%g/%g/%g/%t/%g/%g/%d/%d/%d/%d", a.ghv.hitshaketime, a.ghv.hittime, a.ghv.xvel, a.ghv.yvel, a.ghv.yaccel, a.ghv.fallflag, a.ghv.fall_xvelocity, a.ghv.fall_yvelocity, a.ghv.fall_time, a.ghv.fallcount, a.ghv.animtype, a.ghv.damage)
		}
		if air {
			// The second guarddist entry is D's actual result after collision.
			fmt.Printf("%s/%t", attack, d.inguarddist)
		}
		fmt.Println()
		tick++
		local++
	}
	closeGap := func() {
		for (d.pos[0]-a.pos[0])*a.facing > 70 {
			key := IB_PL
			if d.facing > 0 {
				key = IB_PR
			}
			step(0, key)
		}
		step(0, 0)
	}
	for r := int32(1); r <= 2; r++ {
		if sys.roundNo != r || a.ss.no != 5900 || d.ss.no != 5900 || a.life != 1500 || d.life != 1200 {
			t.Fatal("round mismatch")
		}
		for sys.roundState() != 2 || !a.ctrl() || !d.ctrl() {
			step(0, 0)
		}
		// The control-granting tick was the first neutral tick of five.
		for i := 0; i < 4; i++ {
			step(0, 0)
		}
		if jump {
			step(IB_PU, 0)
			if a.ss.no != 40 || a.cnsvar[4] != 0 {
				t.Fatal("expected jump startup on Up")
			}
			for i := 1; i <= 80; i++ {
				step(0, 0)
				if a.cnsvar[4] != 1 ||
					i == 5 && (a.ss.no != 50 || a.animNo != 44) ||
					i == 29 && (a.ss.no != 52 || a.animNo != 47 || a.pos[1] != 0) ||
					i >= 34 && (a.ss.no != 0 || !a.ctrl()) {
					t.Fatalf("unexpected jump path in round %d at offset %d", r, i)
				}
			}
		}
		if exchange {
			q80Exchange(t, a, d, step)
		}
		if air {
			q80AirOpening(t, a, d, step)
			closeGap()
		}
		punches := 0
		for d.alive() {
			punches++
			step(IB_X, 0)
			for i := 0; i < 24; i++ {
				step(0, 0)
			}
			if !d.alive() {
				break
			}
			closeGap()
		}
		for !sys.roundOver() {
			step(0, 0)
		}
		life, ap, dp, victory := int32(1500), 1364*r, 440*r, 180+r
		if jump || air {
			victory = 181
		}
		if exchange {
			life, ap, dp, victory = 1470, 1453*r, 491*r, 183-r
		}
		if sys.wins[p0] != r || sys.winTeam != p0 || punches != 22 || d.life != 0 || a.life != life ||
			a.power != ap || d.power != dp || sys.intro != -256 || d.ss.no != 5150 || a.ss.no != victory {
			t.Fatal("unexpected result")
		}
		sys.mainThreadTask = make(chan func(), 65536)
		if !sys.runNextRound() {
			t.Fatal("match interrupted")
		}
		fmt.Printf("next r=%d intro=%d state=%d/%d life=%d/%d power=%d/%d seed=%d end=%t\n", sys.roundNo, sys.intro, a.ss.no, d.ss.no, a.life, d.life, a.power, d.power, sys.randseed, sys.fightLoopEnd)
		local = 0
	}
	expected := 2636
	if jump {
		expected += 2 * 81
	}
	if exchange {
		expected = 3078
	}
	if air {
		expected = 2816
	}
	if !sys.matchOver() || !sys.fightLoopEnd || tick != expected {
		t.Fatal("missing second win")
	}
}

// Insert a full jump, a hit on A and one standing block by each player.
// Both horizontal keys and the length of each approach come from the live match.
func q80Exchange(t *testing.T, a, d *Char, step func(InputBits, InputBits)) {
	t.Helper()
	direction := func(c *Char, forward bool) InputBits {
		if (c.facing > 0) == forward {
			return IB_PR
		}
		return IB_PL
	}
	approach := func(c *Char) {
		for (d.pos[0]-a.pos[0])*a.facing > 68 {
			if c == a {
				step(direction(a, true), 0)
			} else {
				step(0, direction(d, true))
			}
		}
		step(0, 0)
	}
	punch := func(attacker *Char, ticks, block, contact int, reaction int32) {
		defender := a
		if attacker == a {
			defender = d
		}
		for i := 0; i < ticks; i++ {
			var button, back InputBits
			if i == 0 {
				button = IB_X
			}
			if i < block {
				back = direction(defender, false)
			}
			if attacker == a {
				step(button, back)
			} else {
				step(back, button)
			}
			if i == contact && defender.ss.no != reaction {
				t.Fatalf("unexpected exchange reaction %d, expected %d", defender.ss.no, reaction)
			}
		}
	}
	for i := 0; i < 6; i++ {
		step(IB_PU, 0)
	}
	if a.ss.no != 50 || a.animNo != 41 || a.cnsvar[4] != 0 {
		t.Fatal("expected full jump on held Up")
	}
	for i := 0; i < 75; i++ {
		step(0, 0)
	}
	if a.ss.no != 0 || !a.ctrl() || a.pos[1] != 0 {
		t.Fatal("full jump did not recover")
	}
	punch(d, 40, 0, 2, 5000)
	approach(a)
	punch(a, 24, 8, 3, 150)
	approach(d)
	punch(d, 40, 24, 2, 150)
	approach(a)
	if a.life != 1470 || d.life != 1200 || !a.ctrl() || !d.ctrl() {
		t.Fatal("unexpected life or control after exchange")
	}
}

// Hold Up for six ticks, wait 15, tap X once, wait 59. Do not override
// the compiled HitDef, animation, motion, controls or contact result.
func q80AirOpening(t *testing.T, a, d *Char, step func(InputBits, InputBits)) {
	t.Helper()
	ap, dp := a.power, d.power
	for i := 0; i < 81; i++ {
		var key InputBits
		if i < 6 {
			key = IB_PU
		} else if i == 21 {
			key = IB_X
		}
		step(key, 0)
		if d.ss.no != 0 || !d.ctrl() || a.life != 1500 || d.life != 1200 ||
			a.power != ap || d.power != dp || a.hitPauseTime != 0 || d.hitPauseTime != 0 {
			t.Fatalf("unexpected contact in aerial opening at offset %d", i)
		}
		switch {
		case i < 5:
			if a.ss.no != 40 || a.ctrl() {
				t.Fatal("expected jump startup")
			}
		case i < 21:
			if a.ss.no != 50 || a.animNo != 41 || !a.ctrl() {
				t.Fatal("expected full jump before punch")
			}
		case i < 37:
			if a.ss.no != 600 || a.ss.time != int32(i-20) || a.animNo != 600 || a.ctrl() || d.inguarddist != (i < 36) {
				t.Fatalf("unexpected aerial punch at offset %d", i)
			}
		case i < 42:
			if a.ss.no != 52 || a.animNo != 47 || a.ctrl() != (i > 37) || a.pos[1] != 0 || a.vel[1] != 0 {
				t.Fatal("expected landing and control recovery")
			}
		default:
			if a.ss.no != 0 || !a.ctrl() {
				t.Fatal("expected return to neutral")
			}
		}
	}
}
