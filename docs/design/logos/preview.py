"""
A page to try the logo in the app before the app changes. The pictures in it are the app's real windows, drawn from a copy of its code that has
the new lettering. The letters move with the same clocks as in lag.py; in the
low top bar they start a little sooner and lower, so that none hangs outside the window. Writes preview.html.
usage: python preview.py <folder with off, starting and on.png in today's colours> <the same in the logo's colours>
"""
import base64, io, json, os, sys
from PIL import Image
import lag
from draw import HERE, NIGHT, TEAL
from word import GAP, LEAN, LIGHT, SHAPES
PAGE = """<!DOCTYPE html>
<html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Skippr preview</title>
<style>
*{box-sizing:border-box} body{margin:0;background:#DDE3E4;color:#0E1F26;font:15px/1.45 "Segoe UI",system-ui,sans-serif}
main{max-width:1098px;margin:0 auto;padding:24px}
.app{position:relative;container-type:inline-size;border-radius:8px;overflow:hidden;background:#090B10;box-shadow:0 12px 32px rgba(14,31,38,.28)}
.app img{display:block;width:100%} .app img[hidden]{display:none} .app svg{position:absolute;inset:0;width:100%;height:100%;pointer-events:none}
.power{position:absolute;left:82.38%;top:22.2%;width:12.57%;aspect-ratio:1;border:0;border-radius:50%;background:none;cursor:pointer}
.power:focus-visible{outline:3px solid #E8ECF5;outline-offset:4px} .power:disabled{cursor:default}
.row{display:flex;flex-wrap:wrap;gap:12px 32px;align-items:center;margin-top:20px} .icons{display:flex;gap:16px;align-items:center;margin-left:auto}
fieldset{border:0;margin:0;padding:0;display:flex;gap:16px;align-items:center} legend{float:left;margin-right:16px;padding:0;font-weight:600} label{display:flex;gap:6px;align-items:center;cursor:pointer}
input{accent-color:#0E1F26;margin:0;width:16px;height:16px}
.again{font:inherit;font-weight:600;color:#fff;background:#0E1F26;border:0;border-radius:6px;padding:9px 16px;cursor:pointer} .again:active{transform:scale(.97)} .again:focus-visible,input:focus-visible{outline:2px solid #0E1F26;outline-offset:2px}
p{margin:16px 0 0;max-width:72ch}
</style>
<main>
<div class="app"><div id="pictures"></div><svg viewBox="0 0 1050 680" aria-hidden="true"><g id="name"></g><g id="wait"></g></svg><button class="power" id="power" aria-label="Turn on"></button></div>
<div class="row"><button class="again" id="again">Play the opening</button>
<fieldset><legend>Colours</legend><label><input type="radio" name="look" value="0" checked>Today's blue</label><label><input type="radio" name="look" value="1">The logo's teal</label></fieldset>
<div class="icons" id="icons" aria-label="The icon in four sizes"></div></div>
<p>Play the opening and watch the name at the top left. Then press the round power button to see it connect. The numbers are examples.</p>
</main>
<script>
const D=/*DATA*/, $=i=>document.getElementById(i), NS="http://www.w3.org/2000/svg", still=matchMedia("(prefers-reduced-motion: reduce)").matches;
// With animations off in Windows, nothing moves by itself, only after a press.
let state="off", look=0, opened=0, pressed=0, want=!still;
D.looks.forEach((l,i)=>Object.entries(l).forEach(([s,src])=>{const p=new Image();p.src=src;p.alt="Skippr, "+({off:"off",starting:"connecting",on:"connected"})[s];p.dataset.s=s;p.dataset.l=i;$("pictures").append(p)}));
function word(into,text){let at=0;return [...text].map(c=>{const [w,d]=D.shapes[c],p=document.createElementNS(NS,"path");p.setAttribute("d",d);p.setAttribute("fill",D.light);p.setAttribute("fill-rule","evenodd");into.append(p);const l={p,w,at};at+=w+D.gap;return l})}
const name=word($("name"),"SKIPPR"), wait=word($("wait"),"S");
function put(l,left,ground,size,s){if(!s){l.p.style.display="none";return}l.p.style.display="";const [high,k]=s,wide=1+(1-k)*.7;
 l.p.setAttribute("transform",`matrix(${size*wide} 0 ${-D.lean*k*size} ${size*k} ${left+size*(l.at+l.w/2*(1-wide)+D.lean*(100*k+high))} ${ground-size*(100*k+high)})`)}
function clock(steps,t){let s=steps[0];for(const x of steps)if(x[0]<=t+1e-9)s=x;return [s[1]+(t-s[0])*s[2],s[2]]}
function landing(t,f){if(t<0)return[0,1];if(t<.07)return[0,1-.13*f*Math.sin(t/.07*Math.PI)];const u=(t-.07)/.15;return u<1?[7*f*4*u*(1-u),1]:[0,1]}
function falling(i,t){const s=t-.02-D.next*i;if(s<0)return null;return s<D.fall?[D.height*(1-(s/D.fall)**2),1]:landing(s-D.fall,1.3)}
function skipping(t){const s=t%D.round;if(s<.09)return[0,1-.12*Math.sin(s/.09*Math.PI)];const u=(s-.09)/.38;return u<1?[58*4*u*(1-u),1]:landing(s-.47,.6)}
function held(s,speed){return s&&speed===0?[s[0],1]:s}
function draw(now){now/=1000;
 const [a,va]=want?clock(D.logo,now-opened):[9,1];name.forEach((l,i)=>put(l,20,32,.16,held(falling(i,a),va)));
 if(state==="starting"){const t=now-pressed;if(t>=D.length*2){state="on";show()}else{const [b,vb]=clock(D.load,t%D.length);put(wait[0],909,241,.46,held(skipping(b),vb))}}
 if(state!=="starting")put(wait[0],0,0,1,null);requestAnimationFrame(draw)}
function show(){document.querySelectorAll("#pictures img").forEach(p=>p.hidden=p.dataset.s!==state||+p.dataset.l!==look);$("power").disabled=state==="starting";$("power").setAttribute("aria-label",state==="on"?"Turn off":"Turn on")}
$("power").onclick=()=>{state=state==="on"?"off":"starting";pressed=performance.now()/1000;show()};
$("again").onclick=()=>{state="off";want=true;opened=performance.now()/1000+.25;show()};
document.getElementsByName("look").forEach(r=>r.onchange=()=>{look=+r.value;show()});
[48,32,24,16].forEach(n=>{$("icons").insertAdjacentHTML("beforeend",`<svg width="${n}" height="${n}" viewBox="0 0 32 32"><rect width="32" height="32" rx="7" fill="${D.teal}"/><path transform="matrix(.23 0 -.046 .23 9.56 4.5)" fill="${D.night}" fill-rule="evenodd" d="${D.shapes.S[1]}"/></svg>`)});
show();Promise.all([...document.querySelectorAll("#pictures img")].map(p=>p.decode().catch(()=>0))).then(()=>{opened=performance.now()/1000+.35;requestAnimationFrame(draw)});
</script></html>
"""
def picture(folder, state):
    small = io.BytesIO(); Image.open(os.path.join(folder, state + ".png")).convert("RGB").save(small, "WEBP", quality=90, method=4)
    return "data:image/webp;base64," + base64.b64encode(small.getvalue()).decode()
data = {"looks": [{s: picture(f, s) for s in ("off", "starting", "on")} for f in sys.argv[1:3]],
        "shapes": {c: [w, "".join("M" + "L".join("%g %g" % p for p in part) + "Z" for part in parts)] for c, (w, parts) in SHAPES.items()},
        "gap": GAP, "lean": LEAN, "light": LIGHT, "teal": TEAL, "night": NIGHT, "height": 205, "fall": lag.FALL, "next": lag.NEXT,
        "round": lag.ROUND, "length": lag.LOAD_LENGTH, "logo": lag.LOGO_CLOCK, "load": lag.LOAD_CLOCK}
open(os.path.join(HERE, "preview.html"), "w", encoding="utf-8", newline="\n").write(PAGE.replace("/*DATA*/", json.dumps(data)))
