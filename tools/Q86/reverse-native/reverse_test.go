package main

import (
	"fmt"
	"testing"
)

// A is Zero. D is Krizalid. Keep the same observation order in either seat.
func reverseRound(t *testing.T, a, d *Char, step func(InputBits, InputBits)) {
	t.Helper()
	punches := 0
	for a.alive() {
		if !a.ctrl() || !d.ctrl() || a.ss.no != 0 || d.ss.no != 0 {
			t.Fatal("expected neutral control before the next punch")
		}
		punches++
		before := a.life
		step(0, IB_X)
		if d.ss.no != 200 {
			t.Fatal("expected a standing light punch")
		}
		for i := 1; i < 40; i++ {
			step(0, 0)
		}
		if a.life >= before || d.life != 1200 {
			t.Fatal("missing or unexpected contact")
		}
		if !a.alive() {
			break
		}
		for (d.pos[0]-a.pos[0])*a.facing > 70 {
			key := IB_PL
			if a.facing > 0 {
				key = IB_PR
			}
			step(key, 0)
		}
		step(0, 0)
	}
	for !sys.roundOver() {
		step(0, 0)
	}
	fmt.Printf("reverse punches=%d\n", punches)
	if punches != 50 || a.ss.no != 5150 || d.ss.no != 184 || d.cnsvar[2] != 3 ||
		sys.wins[d.teamside] != sys.roundNo || sys.winTeam != d.teamside || d.life != 1200 || a.life != 0 {
		t.Fatal("unexpected reverse round result")
	}
}

func reverseObservation(t *testing.T, a, d *Char, preD int32) {
	if d.ss.no == 184 && d.cnsvar[2] != 3 {
		t.Fatal("unexpected winning branch")
	}
	fmt.Printf(" pred=%d defence=%g/%g/%g/%t", preD, a.customDefense, a.finalDefense, a.fallDefenseMul, a.defenseMulDelay)
}
