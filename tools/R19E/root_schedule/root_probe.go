// This file is copied only to an isolated, pinned Ikemen-GO source export.
package main

import (
	"compress/gzip"
	"encoding/json"
	"fmt"
	"maps"
	"os"
	"path/filepath"
	"strings"
)

type auditKeys struct {
	Side int
	From int
	To   int
	Keys string
}

type auditPlan struct {
	Aliases map[string]string
	Keys    []auditKeys
	Seed    int32
	Stop    int
	Round   int32
}

type auditContext struct {
	actor *Char
	state int32
	site  string
}

var auditConfig auditPlan
var auditWriter *gzip.Writer
var auditStream *os.File
var auditEncoder *json.Encoder
var auditTick = -1
var auditStart = -1
var auditRound int32
var auditRelative int
var auditOpen bool
var auditContextNow auditContext
var auditEvents [][]any
var auditLoads [][]any
var auditResets [][]any
var auditKeysSeen [2]string

func init() {
	raw, err := os.ReadFile(os.Getenv("ROOT_PLAN"))
	if err != nil {
		panic(err)
	}
	if err = json.Unmarshal(raw, &auditConfig); err != nil {
		panic(err)
	}
	auditStream, err = os.Create(os.Getenv("ROOT_TRACE"))
	if err != nil {
		panic(err)
	}
	auditWriter, err = gzip.NewWriterLevel(auditStream, gzip.BestSpeed)
	if err != nil {
		panic(err)
	}
	auditEncoder = json.NewEncoder(auditWriter)
}

func auditEncode(x any) {
	if err := auditEncoder.Encode(x); err != nil {
		panic(err)
	}
}

func auditFile(path string) string {
	name := strings.ToLower(filepath.Base(path))
	if key := auditConfig.Aliases[name]; key != "" {
		return key
	}
	return name
}

func auditLoad(pn int, path string) {
	if pn == 0 {
		auditLoads = append(auditLoads, []any{"file", auditFile(path)})
	}
}

func auditDefinition(pn int, path string, state int32, line int, sb *StateBytecode) {
	if pn == 0 {
		auditLoads = append(auditLoads, []any{"def", auditFile(path), state, line, sb.block.auditSites})
	}
}

func auditBody(c *Char) bool {
	return c != nil && c.playerNo == 0 && c.helperIndex == 0
}

func auditWho(c *Char) string {
	if c == nil {
		return "-"
	}
	if c.helperIndex == 0 {
		if c.playerNo == 0 {
			return "r"
		}
		return "p2"
	}
	return fmt.Sprintf("%dh%d#%d", c.playerNo+1, c.helperId, c.id)
}

func auditEvent(e ...any) {
	auditEvents = append(auditEvents, e)
}

func auditReset(c *Char, stage string) {
	if auditBody(c) {
		auditResets = append(auditResets, []any{stage, maps.Clone(c.cnsvar), maps.Clone(c.cnsfvar),
			maps.Clone(c.cnssysvar), maps.Clone(c.cnssysfvar)})
	}
}

func auditCommands(c *Char) [][]any {
	var result [][]any
	for _, group := range c.cmd[c.playerNo].Commands {
		for _, cm := range group {
			result = append(result, []any{cm.name, cm.maxtime, cm.maxbuftime, cm.buffer_hitpause, cm.buffer_pauseend})
		}
	}
	return result
}

func auditBegin() {
	auditTick++
	auditOpen = true
	auditEvents = nil
	auditKeysSeen = [2]string{"?", "?"}
	c := sys.chars[0][0]
	if auditTick == 0 {
		Srand(auditConfig.Seed)
		auditEncode(map[string]any{"loads": auditLoads, "int": c.gi().data.intpersistindex,
			"float": c.gi().data.floatpersistindex, "ver": c.gi().mugenver, "pal": c.gi().palno,
			"seed": sys.randseed, "controller": c.controller, "commands": auditCommands(c),
			"hpOption": c.gi().constants["input.pauseonhitpause"].ToF()})
	}
	if auditRound != sys.roundNo {
		auditRound = sys.roundNo
		auditStart = -1
	}
	if sys.roundState() == 2 && auditStart < 0 {
		auditStart = auditTick
	}
	auditRelative = -1
	if auditStart >= 0 {
		auditRelative = auditTick - auditStart
	}
	auditEvent("B", sys.roundState(), sys.pausetime, sys.supertime, sys.randseed, auditSnap(c))
}

func auditInput(c *Char, hardware [14]bool) [14]bool {
	if c == nil || !auditOpen || c.playerNo < 0 || c.playerNo > 1 {
		return hardware
	}
	var buttons [14]bool
	pressed := ""
	for _, key := range auditConfig.Keys {
		if c.playerNo+1 == key.Side && key.From <= auditRelative && auditRelative <= key.To {
			pressed += key.Keys
		}
	}
	for i, key := range "UDLRabcxyzsdwm" {
		buttons[i] = strings.ContainsRune(pressed, key)
	}
	if c.helperIndex == 0 {
		auditKeysSeen[c.playerNo] = pressed
	}
	return buttons
}

func auditBuffer(c *Char, act bool, hp bool, pause bool, extra bool) {
	if !auditBody(c) || !auditOpen {
		return
	}
	buffer := make(map[string]int32)
	for _, group := range c.cmd[c.playerNo].Commands {
		for _, command := range group {
			if command.curbuftime > buffer[command.name] {
				buffer[command.name] = command.curbuftime
			}
		}
	}
	auditEvent("C", act, hp, pause, extra, buffer)
}

func auditSnap(c *Char) []any {
	return []any{c.ss.no, c.ss.time, c.ctrl(), c.pauseBool, c.hitPauseTime, c.moveContact(),
		c.moveHit(), c.moveGuarded(), c.animNo, c.animElemNo(0).ToI(), c.animTime(), c.life,
		c.getPower(), c.pos[0], c.pos[1], c.facing, c.stchtmp, c.ss.stateType.TriggerValue(),
		c.ss.moveType.TriggerValue(), c.pauseMovetime, c.superMovetime, c.ghv.hitshaketime}
}

func auditPrepare(c *Char) {
	if auditBody(c) && auditOpen {
		auditEvent("A", auditSnap(c), c.cnsvar, c.cnsfvar, c.cnssysvar, c.cnssysfvar,
			c.ss.sb.playerNo, c.keyctrl, c.isPlayerType())
		// Encode immediately so the before-action maps do not alias later changes.
		auditEncode(map[string]any{"begin": auditTick, "round": auditRound, "t": auditRelative,
			"input": auditKeysSeen, "events": auditEvents, "resets": auditResets})
		auditEvents = nil
		auditResets = nil
	}
}

func auditScope(c *Char, sb *StateBytecode, initializing bool) func() {
	old := auditContextNow
	state := c.ss.no
	if !initializing && c.minus != 0 {
		state = int32(c.minus)
		if c.minus == -4 && sb == c.gi().states[-10] {
			state = -10
		}
	}
	auditContextNow = auditContext{actor: c, state: state}
	if auditOpen && auditBody(c) {
		if initializing {
			auditEvent("I", state, c.ss.sb.playerNo)
		} else {
			auditEvent("P", state, c.ss.no, c.ss.time, c.ctrl(), c.hitPauseTime, c.stchtmp, sb.playerNo, sb.block.ignorehitpause)
		}
	}
	return func() { auditContextNow = old }
}

func auditBlock(site string) func() {
	old := auditContextNow.site
	auditContextNow.site = site
	return func() { auditContextNow.site = old }
}

func auditGate(c *Char, site string, verdict string) {
	if auditOpen && auditBody(c) && site != "" {
		auditEvent("G", auditContextNow.state, site, verdict)
	}
}

func auditInside(c *Char, b *StateBlock, index int) {
	if index < len(b.auditSites) {
		auditContextNow.site = b.auditSites[index]
	}
}

func auditCommand(c *Char, name string, accepted bool) {
	if auditOpen && auditBody(auditContextNow.actor) {
		auditEvent("Q", auditContextNow.state, auditContextNow.site, auditWho(c), name, accepted)
	}
}

func auditDistance(c *Char, dist float32) {
	if auditOpen && auditBody(c) {
		auditEvent("D", auditContextNow.state, auditContextNow.site, dist)
	}
}

func auditChange(c *Char, to int32, pn int) {
	if auditOpen && auditBody(c) {
		auditEvent("S", auditContextNow.state, auditContextNow.site, auditWho(auditContextNow.actor),
			c.ss.no, c.ss.time, to, pn, c.ctrl(), c.hitPauseTime, c.moveContact(), c.animTime())
	}
}

func auditVar(c *Char, op string, kind string, idx int32, value any, present bool) {
	if auditOpen && (auditBody(c) || auditBody(auditContextNow.actor) || (c.playerNo == 0 && op != "read")) {
		auditEvent("V", auditContextNow.state, auditContextNow.site, auditWho(auditContextNow.actor),
			auditWho(c), op, kind, idx, value, present)
	}
}

func auditRange(c *Char, kind string, first int32, last int32, value any) {
	if auditOpen && (c.playerNo == 0 || auditBody(auditContextNow.actor)) {
		auditEvent("R", auditContextNow.state, auditContextNow.site, auditWho(auditContextNow.actor),
			auditWho(c), kind, first, last, value)
	}
}

func auditEnd() {
	if !auditOpen {
		return
	}
	auditOpen = false
	c := sys.chars[0][0]
	auditEncode(map[string]any{"end": auditTick, "events": auditEvents,
		"p1": auditSnap(c), "p2": auditSnap(sys.chars[1][0]), "vars": []any{c.cnsvar, c.cnsfvar, c.cnssysvar, c.cnssysfvar}})
	if auditRound >= auditConfig.Round && auditRelative >= auditConfig.Stop || auditTick > 2400 {
		if err := auditWriter.Close(); err != nil {
			panic(err)
		}
		if err := auditStream.Close(); err != nil {
			panic(err)
		}
		os.Exit(0)
	}
}
