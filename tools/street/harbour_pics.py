# The harbour's own surfaces: container steel, painted boat planks, fishing net (all in a neutral grey that takes any paint), its signs,
# its sky.   python3 harbour_pics.py <out folder>      (needs what sky.py, props.py and signs.py need)
import sys,os,shutil,numpy as np,cv2
O=sys.argv[1]; PH=os.environ.get('PH','/tmp/rb/ph/'); H=os.path.dirname(os.path.abspath(__file__)); W=sys.argv[2:] or['surfaces','signs','sky']
rd=lambda n,k,s:cv2.resize(cv2.imread(PH+n+'/'+k+'.jpg'),(s,s),interpolation=cv2.INTER_AREA)
def out(n,c,src,rot=0): cv2.imwrite(O+'/'+n+'.png',np.clip(c,0,255).astype(np.uint8)); cv2.imwrite(O+'/'+n+'_n.png',rd(src,'nor_gl',512)); cv2.imwrite(O+'/'+n+'_r.png',rd(src,'rough',512))
if 'surfaces' in W:
    a=rd('container_side','diffuse',1024).astype(np.float32); g=a.mean(2); g=g/g.mean(); r=rd('rusty_painted_metal','diffuse',1024).astype(np.float32); d=r.mean(2); d=cv2.GaussianBlur(np.clip((62-d)/40,0,1),(0,0),1.2); d*=.55; d=np.minimum(d,.5)       # ribs, a little rust running down
    n=cv2.imread(PH+'container_side/nor_gl.jpg'); n=cv2.resize(n,(1024,1024)).astype(np.float32); rib=(n[...,2]-128)/128; c=(212*g*(1+.10*rib))[...,None]*np.ones(3); c=c*(1-d[...,None])+np.float32([52,74,110])*d[...,None]; out('cont',c,'container_side')
    a=rd('blue_painted_planks','diffuse',1024).astype(np.float32); g=a.mean(2); lo=cv2.GaussianBlur(g,(0,0),60); q=g/lo; seam=np.clip((.62-q)*3,0,1); q=1+(q-1)*.42; q=q*(1-.62*seam); out('hull',(205*q)[...,None]*np.ones(3),'blue_painted_planks')
    # net: many loose layers of threads
    R=np.random.default_rng(4); S=1024; m=np.full((S,S),58,np.float32); X,Y=np.meshgrid(np.arange(S),np.arange(S))
    for k in range(5):
        px=6.2831853/S; w=lambda f,p:np.sin(px*(f*X)+p)*np.cos(px*(f*Y)+p*1.7); u=X+26*w(2,k)+12*w(5,k*2+1); v=Y+26*w(3,k*1.3+2)+12*w(4,k+3); p=S/32
        a1=np.abs(((u+v)/p)%1-.5); a2=np.abs(((u-v)/p)%1-.5); t=np.maximum(np.clip((.115-a1)*18,0,1),np.clip((.115-a2)*18,0,1)); br=90+30*k; m=m*(1-t*.9)+br*t*.9; m*=.94
    m=m.astype(np.float32); h=cv2.GaussianBlur(m,(0,0),1.); out('net',(m*1.12)[...,None]*np.ones(3),'fine_grained_wood'); gx=cv2.Sobel(h,cv2.CV_32F,1,0,ksize=3)/8; gy=cv2.Sobel(h,cv2.CV_32F,0,1,ksize=3)/8; z=np.full_like(gx,24.); l=np.sqrt(gx*gx+gy*gy+z*z); nn=np.dstack([z/l,gy/l,-gx/l]); cv2.imwrite(O+'/net_n.png',cv2.resize(((nn*.5+.5)*255).astype(np.uint8),(512,512),interpolation=cv2.INTER_AREA)); cv2.imwrite(O+'/net_r.png',np.full((512,512),225,np.uint8))
if 'signs' in W:
    from playwright.sync_api import sync_playwright
    with sync_playwright() as p:
        b=p.chromium.launch(executable_path='/usr/bin/google-chrome',args=['--no-sandbox','--allow-file-access-from-files']); g=b.new_page(viewport={'width':1024,'height':1024}); g.goto('file://'+H+'/harbour_signs.html'); g.wait_for_timeout(700); g.locator('#s0').screenshot(path=O+'/sign3.png'); b.close()
    a=cv2.imread(O+'/sign3.png').astype(np.float32)/255; d=cv2.cvtColor(rd('blue_plaster_weathered','diffuse',1024),cv2.COLOR_BGR2GRAY).astype(np.float32)/255; k=np.clip((cv2.cvtColor(rd('concrete_floor_painted','diffuse',1024),cv2.COLOR_BGR2GRAY)/255.-.62)*4,0,.34)[...,None]; a*=.80+.34*np.clip(d/d.mean()-.5,0,1.1)[...,None]; a=a*(1-k)+np.float32([.36,.40,.43])*k; cv2.imwrite(O+'/sign3.png',np.clip(a*255,0,255).astype(np.uint8))
if 'sky' in W:       # an hour after sunrise. The sun of this map stands at SUN degrees (0 north, 90 east)
    SUN=58; a=cv2.imread(os.environ.get('SKY','/tmp/rb/sky/kloppenheim_06_puresky.jpg')); a=cv2.resize(a,(4096,2048),interpolation=cv2.INTER_AREA)[:1024]; g=(a.astype(np.float32)/255)[...,::-1]**2.2; col=cv2.GaussianBlur(g.mean(2),(0,0),20)[930:1010].mean(0); g=np.roll(g,int(SUN/360*4096)-int(np.argmax(col)),1); HH,WW=g.shape[:2]
    el=(HH-.5-np.arange(HH,dtype=np.float32))/HH*90; ya=(np.arange(WW,dtype=np.float32)+.5)/WW*360; da=np.abs((ya-SUN+180)%360-180); L=g@np.float32([.25,.6,.15]); L/=np.percentile(L,55); L=L[...,None]; c=g/np.maximum(1e-4,g.mean(2,keepdims=True)); c=1+(c-1)*.80
    # the morning: pale blue above, a warm band over the sea, soft clouds
    base=np.stack([np.interp(el,[0,6,18,45,90],v) for v in((.98,.86,.62,.42,.34),(.80,.78,.68,.54,.46),(.66,.76,.82,.78,.72))],1)[:,None,:]; cl=np.clip(L,0,3)**.62; q=base*cl*(.45+.55*c)
    fire=np.exp(-(da/38)**2)[None,:]*np.exp(-el/10)[:,None]; wide=np.exp(-(da/95)**2)[None,:]*np.exp(-el/16)[:,None]; q=q+fire[...,None]*np.float32([1.10,.66,.30])*.95+wide[...,None]*np.float32([.42,.24,.11])*.62; disc=np.exp(-((da[None,:]/1.5)**2+((el[:,None]-7.5)/1.5)**2)); q=q+disc[...,None]*np.float32([3.,2.4,1.5])
    q=q.astype(np.float32); m=q.max(2,keepdims=True); s=q*np.where(m>.62,.62+.38*(1-np.exp(-(m-.62)/.75)),m)/np.maximum(1e-4,m); s=np.clip(s,0,1)**(1/2.2); cv2.imwrite(O+'/sky.jpg',(s[...,::-1]*255).astype(np.uint8),[cv2.IMWRITE_JPEG_QUALITY,94])
    e=cv2.resize(q,(1024,256),interpolation=cv2.INTER_AREA); e=np.roll(e,256,1); G=np.zeros((256,1024,3),np.float32); G[:]=e[-6:].mean((0,1))*np.linspace(.35,.06,256)[:,None,None]; cv2.imwrite(O+'/sky_env.hdr',np.concatenate([e,G])[...,::-1]); print('mean light of the sky',q.mean((0,1)))
