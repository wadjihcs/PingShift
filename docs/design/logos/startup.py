"""
What Skippr shows while it starts, as a page that plays it again and again. The window is one flat colour with the name as large as it goes. The
letters fall, the clock lags, everything lands at once, and that hit opens the window: the colour leaves along the letters' own slant and the
name goes to its place in the top bar. The app behind it is a picture of its real window, drawn from a copy of its code. Writes startup.html.
usage: python startup.py <folder with off.png, the app's window without its name>
"""
import base64, io, json, os, sys
from PIL import Image
from draw import HERE, NIGHT, TEAL
from word import GAP, LEAN, LIGHT, SHAPES
# From when on (s), what the clock shows then, and how fast it runs. 0 is frozen. The same lag as in lag.py, a little shorter.
CLOCK = [(0, .05, 1), (.40, .45, 0), (.76, .49, 0), (.83, .432, 0), (1.13, .45, 0), (1.18, .45, 2.5), (1.24, .60, 1)]
OPENS = 1.44        # when the window opens, right after the letters have landed
PAGE = """<!DOCTYPE html>
<html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Skippr starts</title>
<style>
body{margin:0;background:#DDE3E4;color:#0E1F26;font:600 15px/1.4 "Segoe UI",system-ui,sans-serif}
main{max-width:1098px;margin:0 auto;padding:24px;box-sizing:border-box}
svg{display:block;width:100%;border-radius:8px;box-shadow:0 12px 32px rgba(14,31,38,.28)}
button{font:inherit;color:#fff;background:#0E1F26;border:0;border-radius:6px;padding:10px 16px;margin-top:20px;cursor:pointer}
button:active{transform:scale(.97)} button:focus-visible{outline:2px solid #0E1F26;outline-offset:2px}
</style>
<main><svg viewBox="0 0 1050 680" role="img" aria-label="Skippr starting up">
<defs><clipPath id="inside"><polygon id="edge"/></clipPath></defs>
<image width="1050" height="680" href="/*APP*/"/><g id="light"></g>
<g clip-path="url(#inside)"><rect width="1050" height="680" fill="/*TEAL*/"/><g id="dark"></g></g></svg>
<button id="again">Play again</button></main>
<script>
const D=/*DATA*/,$=i=>document.getElementById(i),NS="http://www.w3.org/2000/svg",BIG=[86.5,430,1.8],BAR=[19.4,32,.16];
let began=performance.now()/1000;
function word(into,fill){let at=0;return [..."SKIPPR"].map(c=>{const [w,d]=D.shapes[c],p=document.createElementNS(NS,"path");p.setAttribute("d",d);p.setAttribute("fill",fill);p.setAttribute("fill-rule","evenodd");into.append(p);const l={p,w,at};at+=w+D.gap;return l})}
const light=word($("light"),D.light),dark=word($("dark"),D.night);
function put(l,[left,ground,size],s){if(!s){l.p.style.display="none";return}l.p.style.display="";const [high,k]=s,wide=1+(1-k)*.7;
 l.p.setAttribute("transform",`matrix(${size*wide} 0 ${-D.lean*k*size} ${size*k} ${left+size*(l.at+l.w/2*(1-wide)+D.lean*(100*k+high))} ${ground-size*(100*k+high)})`)}
function clock(t){let s=D.clock[0];for(const x of D.clock)if(x[0]<=t+1e-9)s=x;return [s[1]+(t-s[0])*s[2],s[2]]}
function landing(t){if(t<0)return[0,1];if(t<.07)return[0,1-.15*Math.sin(t/.07*Math.PI)];const u=(t-.07)/.15;return u<1?[32*u*(1-u),1]:[0,1]}
function falling(i,t){const s=t-.05-.02*i;return s<0?null:s<.4?[245*(1-(s/.4)**2),1]:landing(s-.4)}
// cubic-bezier(.77,0,.175,1): slow, fast, slow
function ease(x){x=Math.min(1,Math.max(0,x));let a=0,b=1;for(let i=0;i<24;i++){const m=(a+b)/2,X=3*m*(1-m)**2*.77+3*m*m*(1-m)*.175+m**3;if(X<x)a=m;else b=m}const m=(a+b)/2;return 3*m*m*(1-m)+m**3}
function at(t){const [shown,speed]=clock(t),go=ease((t-D.opens)/.55),out=ease((t-D.opens-.05)/.55);
 const size=BIG[2]*(BAR[2]/BIG[2])**go,f=(size-BIG[2])/(BAR[2]-BIG[2]),place=[BIG[0]+(BAR[0]-BIG[0])*f,BIG[1]+(BAR[1]-BIG[1])*f,size];
 light.concat(dark).forEach((l,n)=>{const s=falling(n%6,shown);put(l,place,s&&speed===0?[s[0],1]:s)});
 const x=1052-1192*out;$("edge").setAttribute("points",`-200,0 ${x+136},0 ${x},680 -200,680`)}
function play(){const t=performance.now()/1000-began;if(t>D.opens+4)began=performance.now()/1000;at(Math.max(0,t));requestAnimationFrame(play)}
$("again").onclick=()=>began=performance.now()/1000;
play();
</script></html>
"""
small = io.BytesIO(); Image.open(os.path.join(sys.argv[1], "off.png")).convert("RGB").save(small, "WEBP", quality=92, method=4)
data = {"shapes": {c: [w, "".join("M" + "L".join("%g %g" % p for p in part) + "Z" for part in parts)] for c, (w, parts) in SHAPES.items()},
        "gap": GAP, "lean": LEAN, "light": LIGHT, "night": NIGHT, "clock": CLOCK, "opens": OPENS}
page = PAGE.replace("/*APP*/", "data:image/webp;base64," + base64.b64encode(small.getvalue()).decode()).replace("/*TEAL*/", TEAL).replace("/*DATA*/", json.dumps(data))
open(os.path.join(HERE, "startup.html"), "w", encoding="utf-8", newline="\n").write(page)
