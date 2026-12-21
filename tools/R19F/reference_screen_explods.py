"""Independent source replay of published screen creation and ordering. No private archive or game installation."""
import argparse,hashlib,subprocess,tempfile
from pathlib import Path
from reference_held_explod_clock import PIN
BLOBS={'char': '82c17cfd35a9a404979b97f0aa708b10a441e837', 'anim': '5c9d9c061f2e47d33d06b25bb32fb76bbf4543f6', 'bytecode': 'f8e6981c11a59f191220192473ba185c3e5bb9f1', 'system': '3d1adce48d8ad64babb590fe865af41966612029'}
GEOMETRY=[
('literal',r'''package main
import "fmt"
const(Space_none=iota; Space_screen;Space_stage)
const(PT_None=iota;PT_P1;PT_P2;PT_Front;PT_Back;PT_Left;PT_Right)
type Char struct{id int32;facing,localscl float32;pos [3]float32}
func(c *Char)offsetX()float32{return 0};func(c *Char)offsetY()float32{return 0};func(c *Char)p2()*Char{return nil}
type camera struct{ScreenPos [2]float32;Scale float32}
func(c camera)GroundLevel()float32{return 0}
type System struct{cam camera;gameWidth,gameHeight,widthScale,heightScale float32;scrrect [4]int32};var sys System
type Explod struct{localcoord,vfacing float32; interPos [3]float32;id,bindId,sprpriority,layerno int32;space,postype int;facing,localscl float32;scale [2]float32;ontop bool;offset,relativePos,basePos [3]float32}
func(e *Explod)setAllPosX(x float32){e.basePos[0]=x};func(e *Explod)setAllPosY(x float32){e.basePos[1]=x};func(e *Explod)setAllPosZ(x float32){e.basePos[2]=x}
type value float32
func(v value)evalF(c *Char)float32{return float32(v)};func(v value)evalB(c *Char)bool{return v!=0}
'''),
('char', 1952, 2032),
('literal',r'''func applyScale(e *Explod,c *Char,exp []value){
'''),
('bytecode', 6855, 6858),
('literal',r'''}
func applyTop(e *Explod,c *Char,exp []value){
'''),
('bytecode', 6885, 6892),
('literal',r'''}
func (s *System) configure(aspectGame float32){baseHeight:=float32(240);gameWidth := baseHeight * aspectGame
'''),
('system', 707, 713),
('literal',r'''func (e *Explod) pose()(pos [2]float32, scaleOut [2]float32){facing:=e.facing;zscale:=float32(1);scale:=e.scale
'''),
('char', 2414, 2414),
('char', 2428, 2438),
('literal',r'''	return drawpos,drawscale
}
func main(){
 n:=0;ck:=func(label string,good bool){if !good{panic(label)};n++;fmt.Println(label)}
 abs:=func(v float32)float32{if v<0{return -v};return v}
 for _,wh:=range [][2]int32{{1280,720},{640,480},{900,1200}}{
  for seat:=0;seat<2;seat++{face:=float32(1-2*seat)
   sys.scrrect=[4]int32{0,0,wh[0],wh[1]};sys.configure(float32(wh[0])/float32(wh[1]));sys.cam.ScreenPos[0]=77*face;sys.cam.Scale=.75
   c:=Char{id:int32(seat+7),facing:face,localscl:1,pos:[3]float32{130*face,-19,0}}
   for _,lc:=range []float32{320,640}{
    e:=Explod{space:Space_none,postype:PT_Left,localscl:320/lc,localcoord:lc,facing:1,vfacing:1};e.setPos(&c);applyScale(&e,&c,[]value{7.5,2});applyTop(&e,&c,[]value{1});e.interPos=e.offset
    p,z:=e.pose();baseX:=(p[0]+sys.gameWidth/2)*sys.widthScale;baseY:=(p[1]+sys.gameHeight-240)*sys.heightScale
    expected:=float32(wh[1])/240
    ck("left upper gameplay viewport origin independent of seat and localcoord",abs(baseX)<.0001&&abs(baseY)<.0001)
    ck("nonuniform source image scale applied once per axis after local scale",abs(z[0]*sys.widthScale-7.5*(320/lc)*expected)<.0001&&abs(z[1]*sys.heightScale-2*(320/lc)*expected)<.0001)
    ck("top pass not world mirror",e.ontop&&e.layerno==1&&e.facing==1&&z[0]>0)
   }}}
 fmt.Printf("%d/%d compiled source pose checks; not GPU output\n",n,n)
}
'''),
]
ORDER=[
('literal',r'''package main
import("fmt";"sort")
type System struct{explods [2][]*Explod;explodDrawOrder []*Explod};var sys System;var q DrawList;var seen []int
type Explod struct{k int;ontop bool;timestamp,sortindex int}
type SpriteData struct{sortindex,syncGroup int;syncId,syncLayer,priority,layerno int32;under bool; k int}
type DrawList []*SpriteData
func(e *Explod)cueDraw(){layer:=int32(0);if e.ontop{layer=1};q=append(q,&SpriteData{k:e.k,sortindex:len(q),layerno:layer})}
'''),
('system', 3108, 3159),
('literal',r'''func (dl DrawList) draw(layerno int32, under bool, cameraX, cameraY, cameraScl float32) {
'''),
('anim', 1473, 1531),
('literal',r'''
	for _,idx:=range sortList{seen=append(seen,dl[idx].k)}}
func ck(k string,expected string){sys.explodCueDraw();q.draw(1,false,0,0,1);if fmt.Sprint(seen)!=expected{panic(fmt.Sprint(k," ",seen," not ",expected))};fmt.Println(k,seen);seen=nil;q=nil}
func main(){
 sys.explods=[2][]*Explod{{{k:1,ontop:true,timestamp:4},{k:2,ontop:true,timestamp:7}},{{k:3,ontop:true,timestamp:5}}};ck("older draw first across opposing creators","[1 3 2]");
 sys.explods=[2][]*Explod{{{k:4,ontop:true,timestamp:9},{k:5,ontop:true,timestamp:9}},{{k:6,ontop:true,timestamp:9}}};ck("equal tick tie uses player storage then insertion order","[4 5 6]");
 sys.explods=[2][]*Explod{{{k:4,ontop:true,timestamp:9},{k:5,ontop:true,timestamp:9}},{{k:8,ontop:false,timestamp:9},{k:6,ontop:true,timestamp:9}}};ck("normal effects stay out of top pass","[4 5 6]");
}
'''),
]

def run(src,go):
    rows={}
    for name,expected in BLOBS.items():
        raw=(src/(name+'.go')).read_bytes()
        if hashlib.sha1(b'blob '+str(len(raw)).encode()+b'\0'+raw).hexdigest()!=expected:
            raise ValueError('Not the pinned public source: '+name)
        rows[name]=raw.decode().splitlines()
    for seq in (GEOMETRY,ORDER):
        parts=[s[1] if s[0]=='literal' else '\n'.join(rows[s[0]][s[1]-1:s[2]])+'\n' for s in seq]
        with tempfile.TemporaryDirectory() as d:
            p=Path(d)/'main.go';p.write_text(''.join(parts));subprocess.run([str(go),'run',str(p)],check=True)
if __name__=='__main__':
    ap=argparse.ArgumentParser(description=__doc__);ap.add_argument('--source',required=True,type=Path);ap.add_argument('--go',required=True,type=Path)
    a=ap.parse_args();run(a.source,a.go)
