#!/usr/bin/env python3
"""Execute authentic pinned palette and controller slices with controlled host/renderer stubs."""
import argparse
from pathlib import Path
import subprocess
import tempfile

PIN = "5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0"
BLOBS = {
    "char.go": "82c17cfd35a9a404979b97f0aa708b10a441e837",
    "image.go": "7db22faf80ebd5ca7a7fec528c5355628d578a2e",
    "system.go": "3d1adce48d8ad64babb590fe865af41966612029",
    "bytecode.go": "f8e6981c11a59f191220192473ba185c3e5bb9f1",
    "anim.go": "5c9d9c061f2e47d33d06b25bb32fb76bbf4543f6",
    "shaders/sprite.frag.glsl": "d07e26f552d54a8316fb1f5ec7e73f3578354284",
}


def source(repo):
    def read(*args):
        return subprocess.check_output(["git", "-C", str(repo), *args], text=True)
    parsed = {}
    for name, sha in BLOBS.items():
        label = f"{PIN}:src/{name}"
        if read("rev-parse", label).strip() != sha:
            raise ValueError(f"wrong pinned blob for {name}")
        parsed[name] = read("show", label).splitlines()
    def lines(name, start, end):
        return "\n".join(parsed[name][start-1:end]) + "\n"
    def char(first,last): return lines("char.go",first,last)
    def image(first,last): return lines("image.go",first,last)
    def bc(first,last): return lines("bytecode.go",first,last)
    return ("\n".join([GO_FIXTURE,
        image(27,107), image(164,261), image(283,417), image(472,549),
        image(817,850), char(6243,6291), char(9626,9753), char(5916,5918), char(14003,14027),
        "func publicPhases(c *Char) {\n" + char(12435,12470) + "}\n",
        "func keyctrlSetup(c,h *Char, exp []BytecodeExp) {switch byte(0){case 0:\n" + bc(6202,6207) + "} }\n",
        bc(6483,6616), bc(11947,11980), lines("anim.go",1005,1034),
        lines("system.go",2367,2394),
        "func birth(c,h *Char,rp [2]int32) {\n" + char(7236,7253) + "}\n",
        "func (c *Char) actionFinish() {\n" + char(12690,12697) + "} }\n",
        "func (c *Char) resetFX() {\n" + char(4042,4053) + "}\n",
        # Standalone test driver, original reference sequence is preserved.
        "func stepGlobal(s *System) {\n" + lines("system.go",2901,2905) + "}\n",
    ]))


GO_FIXTURE = r'''
package main
import ("fmt";"math";"slices")

type Texture any
type TransType int
const (TT_none TransType=iota;TT_sub)
const (CSF_destroy=1;SCF_disabled=2)
type ShaderPalFX struct {neg bool; gray,hue float32; invblend int32; add,mult [3]float32}
type Animation struct {palettedata *PaletteList;sff *Sff;spr *Sprite}
type Sprite struct {Pal []uint32;coldepth,palidx int}
type Sff struct {header struct{Version [4]byte}; sprites map[[2]int]*Sprite;palList PaletteList}
func (s *Sff) GetSprite(g,i int)*Sprite{return s.sprites[[2]int{g,i}]}
type StateBlock struct {playerNo int;tag string}
func (b StateBlock) run(c *Char){c.trace += b.tag}
type Info struct {states map[int]StateBlock;palettedata struct{palList *PaletteList};sff *Sff;remappedpal [2]int32;mugenver,ikemenver [2]int}
type Char struct {
 data *Info;palfx *PalFX;ownpal,disable,destroyed,pauseBool,hitPause,preserve bool
 minus,ignoreDarkenTime,helperIndex,helperType,playerNo,rounds int;teamside int;targets []int
 trace string; keyctrl [3]bool; ss struct{sb StateBlock}
 onRun func()
}
func (c *Char) actionPrepare(){}
func (c *Char) stateChange2(){}
func (c *Char) actionRun(){if c.onRun!=nil {c.onRun()}}
func (c *Char) gi()*Info{return c.data}
func (c *Char) stWgi()*Info{return c.data}
func (c *Char) roundsExisted()int{return c.rounds}
func (c *Char) setSCF(int){}
const SCF_standby=3
func (c *Char) getPalfx()*PalFX {if c.palfx==nil {c.palfx=newPalFX()};return c.palfx}
func (c *Char) destroy(){c.destroyed=true}
func (c *Char) csf(x int)bool{return x==CSF_destroy && c.destroyed}
func (c *Char) scf(x int)bool{return x==SCF_disabled && c.disable}
func (*Char) warn()string{return "fixture"}
type CharList struct{runOrder []*Char}
func (*CharList) updateRunOrder(){}
func (*CharList) commandUpdate(){}
type remover struct{}
func(remover) clear(int){}
func(remover) SetSize(int){}
func PointerSliceReset(xs []int)[]int{return nil}
type System struct {
 allPalFX *PalFX;charList CharList;chars [2][]*Char
 matchStoryboards remover;charSoundChannels [2]remover
 projs,explods,chartexts [2][]int;explodDrawOrder []int
}
func(*System) appendToConsole(string){}
var sys *System

type BytecodeExp float32
func (x BytecodeExp) evalI(*Char)int32{return int32(x)}
func (x BytecodeExp) run(*Char)BytecodeExp{return x}
func (x BytecodeExp) ToI()int32{return int32(x)}
func (x BytecodeExp) evalF(*Char)float32{return float32(x)}
func (x BytecodeExp) evalB(*Char)bool{return x!=0}
type Field struct{id byte;args []BytecodeExp}
type StateControllerBase []Field
func (sc StateControllerBase) run(_ *Char,f func(byte,[]BytecodeExp)bool) {for _, e:=range sc{if !f(e.id,e.args){return}}}
func getRedirectedChar(c *Char,_ StateControllerBase,_ byte,_ string)*Char{return c}
func Lerp(x,y,t float32)float32{return x+(y-x)*t}
func Abs(v int32)int32{if v<0{return -v};return v}
func Clamp(v,l,h int32)int32{if v<l{return l};if v>h{return h};return v}
func Btoi(v bool)int32{if v{return 1};return 0}

func ref(x ...BytecodeExp)[]BytecodeExp{return x}
func local(c *Char, time,color,r,m BytecodeExp) {
 palFX{{palFX_time,ref(time)},{palFX_color,ref(color)},{palFX_add,ref(r,0,0)},{palFX_mul,ref(m,256,256)}}.Run(c,nil)
}
func mapPal(c *Char, dest BytecodeExp) {
 remapPal{{remapPal_source,ref(1,1)},{remapPal_dest,ref(1,dest)}}.Run(c,nil)
}
func helper(p *Char, own bool)*Char{
 h:=&Char{data:p.data,ownpal:own,minus:1,helperIndex:1}
 birth(p,h,[2]int32{-1,0})
 return h
}
func setup()*Char {
 sys=&System{allPalFX:newPalFX()}
 g:=&Info{sff:&Sff{sprites:make(map[[2]int]*Sprite)}}
 g.sff.header.Version[0]=1
 // Source banks 0,1,2 vary. 3 and 4 are byte equal but independent.
 pl:=&g.sff.palList
 for i:=0;i<5;i++ { p:=make([]uint32,256);p[1]=0xff000000|uint32(i+10);if i==4 {copy(p,pl.palettes[3])}; pl.SetSource(i,p) }
 pl.PalTable=map[[2]uint16]int{{1,1}:0,{1,2}:1,{1,3}:2}
 g.palettedata.palList=pl
 g.sff.sprites[[2]int{0,0}]=&Sprite{coldepth:8,palidx:3}
 g.sff.sprites[[2]int{9000,0}]=&Sprite{coldepth:8,palidx:2}
 return &Char{data:g, ownpal:true,palfx:newPalFX(),minus:1,rounds:1}
}
var total int
func test(n string,b bool){if !b {panic(n)};total++;fmt.Println("PASS",n)}
func main() {
 r:=setup()
 mapPal(r,2)
 test("v1 base remap updates (1,1), 0,0 bank and 9000,0 bank only",
 slices.Equal(r.palfx.remap,[]int{1,1,1,1,4}))
 test("equal-color but unrelated bank 4 did not acquire base slot",
 r.palfx.remap[4]==4 && slices.Equal(r.data.palettedata.palList.palettes[3],r.data.palettedata.palList.palettes[4]))
 local(r,4,128,32,128);r.actionFinish()
 h:=helper(r,true);shared:=helper(r,false)
 test("ownpal=1 captures current map but never active local PalFX or remaining time",
 h.palfx!=r.palfx && slices.Equal(h.palfx.remap,r.palfx.remap) && !h.palfx.enable && h.palfx.time==0 && r.palfx.time==3)
 test("ownpal=0 aliases mapping and live palette effect",shared.palfx==r.palfx && shared.palfx.eColor==.5)
 local(shared,8,0,63,182)
 test("ordinary PalFX on !ownpal is ignored and cannot write parent timer/effect",r.palfx.time==3 && r.palfx.color==.5 && r.palfx.add[0]==32)
 mapPal(shared,3)
 test("RemapPal on !ownpal writes through to parent but not earlier independent object",r.palfx.remap[0]==2 && shared.palfx.remap[0]==2 && h.palfx.remap[0]==1)
 newH:=helper(r,true)
 test("independent object created after remap sees new map, still no active effect",newH.palfx.remap[0]==2 && !newH.palfx.enable)
 mapPal(h,1)
 test("independent object RemapPal never mutates parent or later siblings",h.palfx.remap[0]==0 && r.palfx.remap[0]==2 && newH.palfx.remap[0]==2)
 local(r,1,64,8,128)
 test("local PalFX resets fields but retains remap bank",r.palfx.remap[0]==2 && r.palfx.time==1 && r.palfx.eColor==.5)
 r.actionFinish()
 test("time=1 draw effective with zero remaining and refreshed color",r.palfx.enable && r.palfx.time==0 && r.palfx.eColor==.25 && r.palfxvar2(1)==64)
 r.actionFinish()
 test("next local finish disables time=0 with identity sample",!r.palfx.enable && r.palfx.sample().eColor==1 && r.palfxvar2(1)==256)
 local(r,-1,32,24,128);r.actionFinish();r.actionFinish()
 test("negative timer retained and effect repeats until reset",r.palfx.time==-1 && r.palfx.eColor==.125)
 local(r,4,128,32,128);r.actionFinish()
 shared.actionFinish();shared.actionFinish()
 test("sharing children don't spend the owner's timer again",r.palfx.time==3)
 r.pauseBool=true;r.actionFinish()
 test("a character's Pause/SuperPause blocked finish holds local time",r.palfx.time==3)
 r.pauseBool=false;r.hitPause=true;r.actionFinish()
 test("own HitPause is not the local finish palette clock predicate",r.palfx.time==2)
 allPalFX{{palFX_time,ref(2)},{palFX_color,ref(128)},{palFX_add,ref(4,0,0)},{palFX_mul,ref(128,256,256)}}.Run(r,nil)
 r.pauseBool=true
 sys.charList.runOrder=[]*Char{r,shared}
 stepGlobal(sys)
 test("AllPalFX ticks once after chars, even when local owner is paused",sys.allPalFX.time==1 && r.palfx.time==2)
 clean:=h.palfx.getFinalPalFx(TT_none,[2]int32{})
 mixed:=r.palfx.getFinalPalFx(TT_none,[2]int32{})
 test("independence is local; normal helper still gets AllPalFX",clean.gray==.5 && clean.add[0]==float32(4)/255 && clean.mult[0]==.5)
 test("local then global composition, not shared map and not RGB modulate",
 mixed.gray==.75 && mixed.add[0]==float32(36)/255 && mixed.mult[0]==.25)
 h.palfx.ignoreAllPalFX=true
 test("opt-out flag bypasses AllPalFX separate from palette ownership",h.palfx.getFinalPalFx(TT_none,[2]int32{}).gray==0)
 r.pauseBool=false;r.hitPause=false
 rootAnim:=Animation{palettedata:r.data.palettedata.palList,spr:&Sprite{palidx:0,coldepth:8}}
 p0,_:=rootAnim.pal(r.palfx)
 p1,_:=rootAnim.pal(h.palfx)
 test("render samples per-instance remapped bank, then restores base mapping",p0[1]==0xff00000c && p1[1]==0xff00000a && rootAnim.palettedata.paletteMap[0]==0)
 test("remap selects palette transparency as authored (index 0 stays alpha 0)",p0[0]>>24==0 && p1[0]>>24==0)
 r.onRun=func(){local(r,3,256,12,256); if len(sys.charList.runOrder)==1{
    first:=helper(r,true);mapPal(r,2); second:=helper(r,true)
    first.onRun=func(){local(first,7,96,19,256)}
    sys.charList.runOrder=append(sys.charList.runOrder,first,second)
 }}
 sys.charList.runOrder=[]*Char{r}
 stepGlobal(sys)
 first,second:=sys.charList.runOrder[1],sys.charList.runOrder[2]
 test("same tick: born before vs after ordered remap retain different maps",first.palfx.remap[0]==2 && second.palfx.remap[0]==1)
 test("same tick: appended independent helper runs own authored local effect without parent color",first.palfx.eColor==.375 && first.palfx.time==6 && !second.palfx.enable)
 surviving:=helper(r,true);surviving.preserve=true
 sys.chars[0]=[]*Char{r,first,surviving};sys.projs[0]=[]int{1}
 sys.clearPlayerAssets(0,false);r.resetFX();r.actionFinish()
 test("round reset removes ordinary indefinite helper, not preserve; root local clear retains map",
 first.destroyed && !surviving.destroyed && len(sys.projs[0])==0 && r.palfx.remap[0]==1 && !r.palfx.enable)
 sys.clearPlayerAssets(0,true)
 test("forced new match cleanup removes even preserve",surviving.destroyed)
 r.data.states=map[int]StateBlock{-4:{tag:"4"},-3:{tag:"3"},-2:{tag:"2"},-1:{tag:"1"}}
    run:=func(c *Char)string{c.trace=""; c.minus=3; c.ss.sb.tag="S"; publicPhases(c);return c.trace}
    ordinary:=helper(r,true);keyctrlSetup(r,ordinary,ref(0))
    test("normal Helper keyctrl=0 does not import global -2; host root does",run(ordinary)=="4S" && run(r)=="432S")
    keyctrlSetup(r,ordinary,ref(1))
    test("keyctrl value 1 enables only -1, not -2",run(ordinary)=="41S")
    keyctrlSetup(r,ordinary,ref(2))
    test("keyctrl value 2 explicitly authorizes normal helper -2",run(ordinary)=="421S")
    keyctrlSetup(r,ordinary,ref(3));ordinary.ss.sb.playerNo=9
    test("foreign state's owner blocks -3/-1 but not keyctrl-admitted -2",run(ordinary)=="42S")
    ordinary.pauseBool=true
    test("paused helper still reaches -4 but not the -2 block",run(ordinary)=="4")
    borrowed:=helper(r,true);borrowed.helperType=2
    test("player-type helper is an independent qualifier even without keyctrl",run(borrowed)=="432S")
    fmt.Printf("%d/%d pinned Go reference microcases; shader pinned, no engine/renderer execution\n",total,total)
}
'''


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("reference", type=Path, help="Git checkout containing the exact pinned reference")
    parser.add_argument("--go", default="go", help="Go 1.21+ (validated on Go 1.24.4)")
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix="newkof-reference-palette-") as directory:
        code = Path(directory) / "probe.go"
        code.write_text(source(args.reference), encoding="utf-8")
        subprocess.run([args.go, "run", str(code)], check=True)


if __name__ == "__main__":
    main()
