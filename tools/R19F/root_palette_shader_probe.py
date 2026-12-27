"""Pixel-level test of the root sprite shader's literal operations in real WebGL2.

This is a fragment-math probe, not a project Godot/Vulkan or C# binding test.
It uses the actual production fragment body, changing only Godot wrapper syntax.
No external sites, assets, persistent browser profile or game package.
"""
import argparse,json,re,shutil
from pathlib import Path
from playwright.sync_api import sync_playwright

ROOT=Path(__file__).resolve().parents[2]
BROWSER_CODE=r'''
({shader,cases})=>{
 const gl=document.querySelector('canvas').getContext('webgl2',{alpha:true,antialias:false,premultipliedAlpha:false,preserveDrawingBuffer:true});
 if(!gl)throw new Error('WebGL2 unavailable');
 const compile=(kind,source)=>{
  const s=gl.createShader(kind);gl.shaderSource(s,source);gl.compileShader(s);
  if(!gl.getShaderParameter(s,gl.COMPILE_STATUS))throw new Error(gl.getShaderInfoLog(s));
  return s;
 };
 const v=compile(gl.VERTEX_SHADER,`#version 300 es
 void main(){vec2 p=gl_VertexID==0?vec2(-1,-1):gl_VertexID==1?vec2(3,-1):vec2(-1,3);gl_Position=vec4(p,0,1);}`);
 const f=compile(gl.FRAGMENT_SHADER,shader),p=gl.createProgram();gl.attachShader(p,v);gl.attachShader(p,f);gl.linkProgram(p);
 if(!gl.getProgramParameter(p,gl.LINK_STATUS))throw new Error(gl.getProgramInfoLog(p));
 gl.useProgram(p);gl.bindVertexArray(gl.createVertexArray());
 const image=gl.createTexture();gl.bindTexture(gl.TEXTURE_2D,image);gl.texStorage2D(gl.TEXTURE_2D,1,gl.RGBA8,1,1);
 const frame=gl.createFramebuffer();gl.bindFramebuffer(gl.FRAMEBUFFER,frame);gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT0,gl.TEXTURE_2D,image,0);
 if(gl.checkFramebufferStatus(gl.FRAMEBUFFER)!=gl.FRAMEBUFFER_COMPLETE)throw new Error('Framebuffer unavailable');
 gl.viewport(0,0,1,1);gl.disable(gl.BLEND);gl.disable(gl.DITHER);
 const loc=n=>gl.getUniformLocation(p,n);
 const pixels=cases.map(c=>{
   gl.uniform4fv(loc('source_pixel'),c.rgba.map(x=>x/255));
   gl.uniform1i(loc('flash'),c.flash?1:0);gl.uniform1i(loc('max_blink'),c.max?1:0);
   gl.uniform4fv(loc('silhouette'),(c.sil||[0,0,0,0]).map(x=>x/255));
   gl.uniform1i(loc('source_palfx'),c.enabled?1:0);
   gl.uniform3fv(loc('source_palette_add'),c.add.map(x=>x/255));
   gl.uniform3fv(loc('source_palette_mul'),c.mul.map(x=>x/256));
   gl.drawArrays(gl.TRIANGLES,0,3);
   const read=new Uint8Array(4);gl.readPixels(0,0,1,1,gl.RGBA,gl.UNSIGNED_BYTE,read);
   if(gl.getError()!=gl.NO_ERROR)throw new Error('GL read error');
   return {name:c.name,actual:[...read],expected:c.expected};
 });
 const d=gl.getExtension('WEBGL_debug_renderer_info');
 return {renderer:d?gl.getParameter(d.UNMASKED_RENDERER_WEBGL):gl.getParameter(gl.RENDERER),pixels};
}
'''

def extract(path):
    text=path.read_text()
    match=re.search(r'static readonly Shader FlashShader.*?Code\s*=\s*"""(.*?)"""',text,re.S)
    if not match:raise ValueError('missing actual production root sprite shader')
    body=match.group(1)
    body=re.sub(r'(?m)^\s*shader_type canvas_item;\s*$', '',body)
    body=re.sub(r'(uniform\s+\w+\s+\w+)\s*(?::\s*source_color)?\s*=\s*[^;]+;',r'\1;',body)
    body=body.replace('void fragment() {','void main() { COLOR = source_pixel;').replace('COLOR','fragColor')
    return '#version 300 es\nprecision highp float;\nuniform vec4 source_pixel;\nout vec4 fragColor;\n'+body

def matrix():
    def c(name,expected,**opts):
        return dict(name=name,rgba=[80,100,120,255],enabled=True,add=[20,-30,40],mul=[128,256,64],expected=expected,**opts)
    cases=[c('add then multiply',[50,70,40,255]),
           c('last sample alpha unchanged',[50,70,40,128]),c('transparent alpha unchanged',[50,70,40,0]),
           c('disabled original output',[80,100,120,255]),c('native white flash priority',[255,255,255,255],flash=True),
           c('native silhouette priority',[50,60,70,255],sil=[50,60,70,255]),
           c('max overlay after source color',[106,126,96,255],max=True),
           c('saturating positive and negative',[255,0,255,255])]
    cases[1]['rgba'][-1]=128;cases[2]['rgba'][-1]=0;cases[3]['enabled']=False
    cases[-1].update(rgba=[250,10,230,255],add=[20,-30,50],mul=[256,256,256])
    oldmax=c('old MAX unchanged when palette disabled',[136,156,176,255],max=True);oldmax['enabled']=False;cases.append(oldmax)
    return cases

def run(browser=None):
    executable=browser or shutil.which('chromium') or shutil.which('google-chrome')
    if not executable:raise RuntimeError('standalone WebGL2 probe requires Chromium or Chrome')
    with sync_playwright() as p:
        with p.chromium.launch(executable_path=executable,headless=True,
                args=['--disable-dev-shm-usage','--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader']) as b:
            page=b.new_page();page.set_content('<canvas width="1" height="1"></canvas>')
            report=page.evaluate(BROWSER_CODE,dict(shader=extract(ROOT/'scripts/MugenSpriteVisual.cs'),cases=matrix()))
    for case in report['pixels']:
        case['pass']=all(abs(a-e)<=1 for a,e in zip(case['actual'],case['expected']))
    report['allPassed']=all(c['pass'] for c in report['pixels'])
    return report
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--browser');a=p.parse_args()
    r=run(a.browser);print(json.dumps(r,indent=2));raise SystemExit(0 if r['allPassed'] else 1)
