# The painted boards, posters and stickers of the street: drawn in the browser (Tamil letters need a real text engine), then
# worn down with dust, scratches and rain marks.   python3 signs.py <out folder>
import sys,os,numpy as np
from PIL import Image,ImageFilter
from playwright.sync_api import sync_playwright
H=os.path.dirname(os.path.abspath(__file__)); O=sys.argv[1]; PH=os.environ.get('PH','/tmp/rb/ph/')
with sync_playwright() as p:
    b=p.chromium.launch(executable_path='/usr/bin/google-chrome',args=['--no-sandbox','--allow-file-access-from-files']); g=b.new_page(viewport={'width':1024,'height':3072}); g.goto('file://'+H+'/signs.html'); g.wait_for_timeout(900)
    for i in range(3): g.locator('#s%d'%i).screenshot(path=f'{O}/sign{i}.png')
    b.close()
def T(n,s=1024): return np.asarray(Image.open(PH+n+'/diffuse.jpg').convert('L').resize((s,s)),np.float32)/255
dirt=T('blue_plaster_weathered'); rust=np.asarray(Image.open(PH+'rusty_metal_02/diffuse.jpg').convert('RGB').resize((1024,1024)),np.float32)/255; sc=T('concrete_floor_painted')
for i in range(3):
    a=np.asarray(Image.open(f'{O}/sign{i}.png').convert('RGB'),np.float32)/255; raw=a; g=a.mean(2,keepdims=True); d=np.roll(dirt,i*211,1)[...,None]; a=a*.93+g*.07; a*=.80+.34*(d/d.mean()-0.5).clip(0,1.1)
    k=((np.roll(sc,i*97,0)-.62)*4).clip(0,.32)[...,None]; a=a*(1-k)+np.array([.42,.39,.35])*k
    if i==0: r=((rust[...,0]-rust[...,2]-.52)*3).clip(0,.5)[...,None]; a=a*(1-r)+rust*np.array([.75,.55,.45])*r
    # the NammaVelai posters are new: only a breath of dust on them
    for (j,x,y,w,h) in((1,683,0,341,512),(1,341,512,342,512),(2,0,0,1024,480)):
        if i==j: q=(slice(y,y+h),slice(x,x+w)); a[q]=a[q]*.22+raw[q]*.78
    Image.fromarray((a.clip(0,1)*255).astype(np.uint8)).save(f'{O}/sign{i}.png')
