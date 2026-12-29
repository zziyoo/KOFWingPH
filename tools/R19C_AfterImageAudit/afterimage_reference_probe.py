"""Execute selected pinned native AfterImage functions, not a whole engine.

The caller supplies the exact public Ikemen GO source directory. No private
archive or network fetch is needed. Only synthetic sprites/queue are stubbed;
the default constructor, setup, recording, activity and cue decisions are
compiled verbatim from verified reference blobs.
"""
import argparse,hashlib,json,re,subprocess,tempfile
from pathlib import Path

REFERENCE='5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0'
BLOBS={'char.go':'82c17cfd35a9a404979b97f0aa708b10a441e837',
       'bytecode.go':'f8e6981c11a59f191220192473ba185c3e5bb9f1',
       'compiler_functions.go':'59d2e42218b59e916875348ceba8140f5f42ae17',
       'compiler.go':'d83faf938e32869c1da03ee37be7405e14140a58',
       'config.go':'a898ad1b04ae2e2fc6aa9b45d3bccded8deea882',
       'defaultConfig.ini':'b1952cdd4d78cfa149134f1dce6d1aaff10c015d',
       'script.go':'cf86cdb935afbfb940f4ee776b404b19d7f71877',
       'common1.cns.zss':'886d4dc74f5d404d21fbf137a8a571f988b90cc5',
       'functions.zss':'1c1b87a7f21a6878349d07bf8c4d357e909b3574',
       'action.zss':'705668b018e90cea02b77eaca8511885635dd0e2',
       'demo.zss':'1e3ae2c4d0591fb3661a358958114082685be7f8',
       'dizzy.zss':'7f9801b285a5e1633d3626c34f540903ac8ca1f8',
       'guardbreak.zss':'95de4f275e54e21c6431d8fc3cc2cdb172978246',
       'score.zss':'00c7eb11ffba9776e775286b5a233003223f0f3e',
       'system.zss':'b7d7380faa1920e18705599366e34e40baa17c95',
       'tag.zss':'6e21193f6c069a7f6560d04bae15be477eaad53b',
       'training.zss':'d983f9d553cad548f40c12474a9b1ace6a624e13'}
SYMBOLS=('type AfterImage struct','func newAfterImage()', 'func (ai *AfterImage) setup(',
         'func (ai *AfterImage) recAfterImg(', 'func (ai *AfterImage) isActive(',
         'func (ai *AfterImage) recAndCue(')

def extract(source,name):
    a=re.search(r'^'+re.escape(name),source,re.M)
    if a is None:raise ValueError('missing pinned function: '+name)
    b=re.search(r'^\}$',source[a.start():],re.M)
    if b is None:raise ValueError('unterminated pinned function: '+name)
    return source[a.start():a.start()+b.end()]+'\n'

# Only the surrounding data plumbing is synthetic. In particular, recording,
# ring size/index, counters, activity/expiry, cue tests and per-seat queue
# increments are not reimplemented. The queue is a counter, not a renderer.
STUB=r'''package main
import ("encoding/json";"fmt")
const MaxAimgLength=60
type TransType int
const TT_default TransType=0
type Texture struct{}
func (*Texture) step(){}
type CustomShaderRenderData struct{}
type CustomShader struct{name string;sTime int32;tex1,tex2 Texture}
func (CustomShader) renderData(bool) CustomShaderRenderData{return CustomShaderRenderData{}}
type PalFX struct {enable,allowNeg,eInvertall bool;eColor,eHue float32;eInvertblend,invertblend int32;eAdd,eMul [3]int32;remap []int}
func newPalFX()*PalFX{return &PalFX{}}
type PaletteList struct{}
func (*PaletteList) SwapPalMap(*[]int){}
type Sprite struct{Pal []uint32}
func newSprite()*Sprite{return &Sprite{}}
func (s *Sprite) GetPal(*PaletteList)[]uint32{return s.Pal}
type Sff struct{palList PaletteList}
type AnimFrame struct{Clsn1,Clsn2 []float32}
type Animation struct {spr *Sprite;frames []AnimFrame;drawidx,curelem int;palettedata *PaletteList;sff *Sff;interpolate_offset,interpolate_scale,interpolate_angle,interpolate_blend []int32}
type SpriteData struct{anim *Animation;customShader CustomShaderRenderData;syncId,priority int32;pfx *PalFX;trans TransType;alpha [2]int32}
type CharInfo struct{ikemenver [2]uint16}
type Char struct{info CharInfo}
func (c *Char) stOgi()*CharInfo{return &c.info}
type DrawList struct{draws int}
func (d *DrawList) add(s *SpriteData){if s.anim==nil||s.anim.spr==nil{panic("synthetic draw lost its sprite")};d.draws++}
var sys struct{chars [2][]*Char;afterImageCount [2]int;cfg struct{Config struct{AfterImageMax int}};spriteList DrawList}
func Min(a,b int32)int32{if a<b{return a};return b}
func Clamp(a,b,c int32)int32{if a<b{return b};if a>c{return c};return a}
'''
MAIN=r'''
type Sample struct {ReferenceFamily,Schedule string;Time,TimeGap,FrameGap int32;Draws [2]int;MaxRecords [2]int32;ActiveSamples [2]int;ResetCount [2]int}
func run(old bool,schedule string,time,gap int32) Sample {
    result:=Sample{ReferenceFamily:"ikemen",Schedule:schedule,Time:time,TimeGap:gap,FrameGap:4}
    if old{result.ReferenceFamily="mugen"}
    var effects [2]*AfterImage;var chars [2]Char;var sprites [2]*SpriteData
    for i:=0;i<2;i++{
        if !old{chars[i].info.ikemenver[0]=1};sys.chars[i]=[]*Char{&chars[i]}
        sprites[i]=&SpriteData{anim:&Animation{spr:&Sprite{Pal:[]uint32{0xff4977ff}},frames:[]AnimFrame{{Clsn1:[]float32{1},Clsn2:[]float32{2}}},palettedata:&PaletteList{}},priority:10,pfx:newPalFX()}
    }
    fresh:=func(i int){a:=newAfterImage();a.time=time;a.timegap=gap;a.setup(&chars[i]);effects[i]=a;result.ResetCount[i]++}
    fresh(0);fresh(1);if effects[0].framegap!=4||effects[0].length!=20||effects[0].timegap!=gap||!effects[0].ignorehitpause{panic("unexpected source defaults")}
    sys.cfg.Config.AfterImageMax=100;sys.spriteList.draws=0
    for tick:=0;tick<120;tick++ {
        sys.afterImageCount=[2]int{}
        for seat:=0;seat<2;seat++ {
            if schedule=="rebuild" && tick>0 && (tick+seat)%7==0{fresh(seat)}
            a:=effects[seat];if a==nil{continue};if !a.isActive(){effects[seat]=nil;continue}
            result.ActiveSamples[seat]++
            rec,hit:=true,false
            switch schedule {case "alternating":rec=(tick+seat)%2==0;case "hitpause":rec=false;hit=(tick+seat)%3!=0;case "resume":rec=tick>20+seat;case "no-record":rec=false}
            sprites[seat].priority=int32(10+(tick+seat)%3)
            a.recAndCue(sprites[seat],seat,rec,hit)
            if a.reccount>result.MaxRecords[seat]{result.MaxRecords[seat]=a.reccount}
            result.Draws[seat]+=sys.afterImageCount[seat]
        }
    }
    if sys.spriteList.draws!=result.Draws[0]+result.Draws[1]{panic("actual queue count mismatch")}
    return result
}
func main(){
    out:=[]Sample{}
    for _,old:=range []bool{true,false}{
        for _,schedule:=range []string{"continuous","alternating","hitpause","resume","no-record","rebuild"}{out=append(out,run(old,schedule,1,1))}
        out=append(out,run(old,"continuous",2,1),run(old,"continuous",3,1),run(old,"continuous",-1,1),run(old,"continuous",1,2))
    }
    b,e:=json.Marshal(out);if e!=nil{panic(e)};fmt.Println(string(b))
}
'''

def run(reference):
    sources={};checkout=(reference/'src/char.go').is_file()
    for name,sha in BLOBS.items():
        relative=('data/'+name if name.endswith('.zss') else 'src/resources/'+name if name=='defaultConfig.ini' else 'src/'+name) if checkout else name
        data=(reference/relative).read_bytes();actual=hashlib.sha1(b'blob '+str(len(data)).encode()+b'\0'+data).hexdigest()
        if actual!=sha:raise ValueError('unverified public reference blob '+name)
        sources[name]=data.decode()
    char=sources['char.go'];bc=sources['bytecode.go'];compiler=sources['compiler_functions.go']
    # The fixed compiler can additionally load common states outside a DEF.
    # Prove the unmodified default common host, never a caller's arbitrary
    # configured state list, external modules or changed screenpack scripts.
    common=sources['defaultConfig.ini'].split('[Common]',1)[1].split('[Options]',1)[0]
    rows=re.findall(r'^States\s*=\s*(.+)$',common,re.M);assert len(rows)==1
    default_members=[Path(n.strip()).name for n in rows[0].split(',')]
    assert len(default_members)==9 and set(default_members)=={n for n in BLOBS if n.endswith('.zss') and n!='common1.cns.zss'}
    common_reads={name:sources[name].lower().count('afterimage') for name in (*default_members,'common1.cns.zss')}
    assert not any(common_reads.values())
    assert re.search(r'^Modules\s*=\s*$',common,re.M) and re.search(r'^Lua\s*=\s*loop\(\)\s*$',common,re.M)
    assert 'afterimage' not in sources['script.go'].lower() and '.aimg' not in sources['script.go']
    assert 'SortedKeys(sys.cfg.Common.States)' in sources['compiler.go']
    assert 'assignFrom(userIniFile)' in sources['config.go'] # modified hosts are expressly not proved
    actual_run=extract(bc,'func (sc afterImage) Run(')
    setter=extract(bc,'func (sc afterImage) runSub(')
    redirect=extract(bc,'func getRedirectedChar(')
    source_anchors={'freshRoot': 'crun.aimg = newAfterImage()' in actual_run,
        'defaultTimeOne':'crun.aimg.time = 1' in actual_run,
        'explicitTimeWritesLane':'case afterImage_time:\n\t\tai.time = exp[0].evalI(c)' in setter,
        'setupAfterParameters':'crun.aimg.setup(crun)' in actual_run,
        'localActorDefault':('getRedirectedChar(c, StateControllerBase(sc), afterImage_redirectid' in actual_run and '\tcrun := c' in redirect and 'if paramID == redirectID' in redirect and 'return crun' in redirect),
        'sourceCompilerTime':'prefix+"time",\n\t\tafterImage_time, VT_Int, 1, false' in compiler,
        'sourceCompilerTimeGap':'prefix+"timegap",\n\t\tafterImage_timegap, VT_Int, 1, false' in compiler,
        'sourceCompilerFrameGap':'prefix+"framegap",\n\t\tafterImage_framegap, VT_Int, 1, false' in compiler,
        'drawPhase':'c.aimg.recAndCue(charSD, c.playerNo, rec, sys.tickNextFrame() && c.hitPause())' in char,
        'expiredRootClears':'c.aimg = nil' in char}
    if not all(source_anchors.values()):raise ValueError('reference anchor mismatch')
    with tempfile.TemporaryDirectory(prefix='afterimage-reference-probe-') as tmp:
        p=Path(tmp)/'probe.go';p.write_text(STUB+'\n'+''.join(extract(char,n) for n in SYMBOLS)+'\n'+MAIN)
        cp=subprocess.run(['go','run',str(p)],capture_output=True,text=True)
        if cp.returncode:raise ValueError(cp.stderr)
        rows=json.loads(cp.stdout)
    plain=[r for r in rows if r['Time']==1 and r['TimeGap']==1];positive=[r for r in rows if r['Time']!=1 or r['TimeGap']!=1]
    assert len(rows)==20 and len(plain)==12 and len(positive)==8
    assert all(r['Draws']==[0,0] for r in plain)
    assert all(r['MaxRecords'][0]>0 and r['MaxRecords'][1]>0 for r in plain if r['Schedule']!='no-record')
    assert all(r['MaxRecords']==[0,0] for r in plain if r['Schedule']=='no-record')
    assert all(r['Draws'][0]>0 and r['Draws'][1]>0 for r in positive if r['Time'] in (3,-1) or r['TimeGap']==2),positive
    # Native old-family samples one entry closer. Time=2 is an intentional
    # boundary control, visible in the Mugen family but not in Ikemen.
    for r in positive:
        if r['Time']==2:assert (r['Draws'][0]>0 and r['Draws'][1]>0) if r['ReferenceFamily']=='mugen' else r['Draws']==[0,0],r
    return {'reference':REFERENCE,'blobs':BLOBS,'functions':list(SYMBOLS),'evidenceGrade':'native-function-measured',
            'staticControllerAnchors':source_anchors,'fixedDefaultCommonSourceTokens':common_reads,'configuredCustomCommonHostVerified':False,
            'defaultTimeOneZeroDrawGroups':len(plain),
            'durationAndTimeGapControlGroups':len(positive),'positiveDrawGroups':sum(r['Draws'][0]>0 and r['Draws'][1]>0 for r in positive),'rows':rows,'fullReferenceEngineRun':False,'pixelCapture':False}

def main():
    p=argparse.ArgumentParser();p.add_argument('--reference',type=Path,required=True);p.add_argument('--output',type=Path,required=True);a=p.parse_args()
    receipt=run(a.reference);a.output.write_text(json.dumps(receipt,indent=2)+'\n');print('Native AfterImage queue groups:',len(receipt['rows']))
if __name__=='__main__':main()
