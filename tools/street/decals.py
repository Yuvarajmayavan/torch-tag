# Pictures painted on the ground: two kolams, red cracker paper, an oil stain, cracks.   python3 decals.py <out.png>
import numpy as np,cv2,math,sys
R=np.random.default_rng(3); S=2048; out=np.zeros((S,S,4),np.float32)
def noise(n,k): return cv2.resize(R.random((k,k)).astype(np.float32),(n,n),interpolation=cv2.INTER_CUBIC)
def line(m,P,w,c=1.0,closed=True): cv2.polylines(m,[np.round(np.array(P)*16).astype(np.int32)],closed,c,w,cv2.LINE_AA,4)
def kolam(kind,n=1024):
    c=n/2; rgb=np.ones((n,n,3),np.float32)*np.float32([.96,.94,.90]); a=np.zeros((n,n),np.float32); fill=np.zeros((n,n,3),np.float32); fa=np.zeros((n,n),np.float32); T=np.linspace(0,2*math.pi,720,endpoint=False)
    def cur(f): return [(c+r*math.cos(t)*c*.94,c+r*math.sin(t)*c*.94) for t in T for r in(f(t),)]
    def petal(k,r0,r1,wd,col,al):      # coloured powder
        for i in range(k):
            t=2*math.pi*i/k; P=[]
            for s in np.linspace(0,1,40): r=r0+(r1-r0)*s; o=math.sin(math.pi*s)**.8*wd; P.append((t+o,r))
            for s in np.linspace(1,0,40): r=r0+(r1-r0)*s; o=math.sin(math.pi*s)**.8*wd; P.append((t-o,r))
            Q=np.round(np.array([(c+r*math.cos(t)*c*.94,c+r*math.sin(t)*c*.94) for t,r in P])*16).astype(np.int32); m=np.zeros((n,n),np.float32); cv2.fillPoly(m,[Q],1.0,cv2.LINE_AA,4); fill[m>.5]=col; np.maximum(fa,m*al,out=fa); line(a,Q/16.,7)
    if kind==0:      # a flower of eight in colours
        petal(16,.62,.93,.115,(.92,.25,.10),.80); petal(8,.30,.66,.24,(.98,.68,.08),.85); petal(8,.10,.36,.26,(.80,.12,.38),.85)
        for r in(.60,.965): line(a,cur(lambda t,r=r:r),7)
        line(a,cur(lambda t:.79+.045*math.cos(16*t)),5)
        for i in range(32): t=2*math.pi*(i+.5)/32; cv2.circle(a,(int(c+.985*c*.94*math.cos(t)),int(c+.985*c*.94*math.sin(t))),8,1.0,-1,cv2.LINE_AA)
        cv2.circle(a,(int(c),int(c)),int(.075*c),1.0,-1,cv2.LINE_AA)
    else:            # white lines that never cross a dot
        for k,ph in((8,0),(8,math.pi/8)): line(a,cur(lambda t,k=k,ph=ph:.46+.17*math.cos(k*t+ph*k)),9)
        for ph in(0,math.pi/16): line(a,cur(lambda t,ph=ph:.75+.12*math.cos(16*(t+ph))),8)
        line(a,cur(lambda t:.22+.09*math.cos(4*t)),9); line(a,cur(lambda t:.22+.09*math.cos(4*t+math.pi)),9); line(a,cur(lambda t:.94),8)
        for r,k,o in((0,1,0),(.46,8,0),(.46,8,.5),(.75,16,0),(.75,16,.5),(.22,4,0),(.22,4,.5)):
            for i in range(k): t=2*math.pi*(i+o)/k; cv2.circle(a,(int(c+r*c*.94*math.cos(t)),int(c+r*c*.94*math.sin(t))),9,1.0,-1,cv2.LINE_AA)
    # powder: grain, and a few places where somebody stepped
    g=.62+.55*noise(n,340)*.6+.35*noise(n,90)-.1; wear=np.clip(1.5-1.35*noise(n,9),.25,1); a=np.clip(a*g*1.15,0,1)*wear; fa=np.clip(fa*(g*.9+.1),0,1)*wear; A=np.maximum(a,fa); k=(a/np.maximum(1e-3,A))[...,None]; rgb=fill*(1-k)*(.8+.35*noise(n,200))[...,None]+rgb*k; return np.dstack([rgb,A*.92])
out[:1024,:1024]=kolam(0); out[:1024,1024:]=kolam(1)
W=682
# paper of last night's crackers
p=np.zeros((W,W,4),np.float32); 
for i in range(900):
    r=abs(R.normal(0,.33)); t=R.uniform(0,6.28); x,y=W/2+r*W/2*math.cos(t),W/2+r*W/2*math.sin(t); s=R.uniform(3,11); an=R.uniform(0,180)
    if not(12<x<W-12 and 12<y<W-12): continue
    b=cv2.boxPoints(((x,y),(s,s*R.uniform(.35,.9)),an)); col=[(.72,.07,.05),(.85,.16,.08),(.60,.05,.06),(.86,.80,.72),(.90,.62,.12)][int(R.choice(5,p=[.42,.25,.18,.1,.05]))]; k=R.uniform(.6,1.1); cv2.fillConvexPoly(p,np.round(b*16).astype(np.int32),(col[0]*k,col[1]*k,col[2]*k,1.0),cv2.LINE_AA,4)
yy,xx=np.mgrid[0:W,0:W]; q=np.hypot(xx-W/2,yy-W/2)/(W/2); soot=np.clip(1-q*1.25,0,1)**1.4*.55*(.5+noise(W,40)); p[...,3]=np.maximum(p[...,3],soot); out[1024:1024+W,:W]=p
# oil
f=np.clip((1-q)*1.9-(noise(W,7)*.9+noise(W,24)*.35)+.25,0,1); o=np.zeros((W,W,4),np.float32); o[...,:3]=np.float32([.035,.032,.03]); o[...,3]=np.clip(f*1.6,0,1)*.72*np.clip((1-q)*6,0,1); out[1024:1024+W,W:2*W]=o
# cracks
c=np.zeros((W,W),np.float32)
def crack(x,y,a,l,w):
    P=[(x,y)]
    while l>0: a+=R.normal(0,.26); s=R.uniform(8,22); x+=math.cos(a)*s; y+=math.sin(a)*s; P.append((x,y)); l-=s; (R.random()<.10 and w>1) and crack(x,y,a+R.choice([-1,1])*R.uniform(.5,1.2),l*.55,w-1)
    cv2.polylines(c,[np.round(np.array(P)*16).astype(np.int32)],False,1.0,w,cv2.LINE_AA,4)
for i in range(6): crack(W/2,W/2,i*1.05+R.uniform(-.3,.3),W*.46,3)
c=np.maximum(c,cv2.GaussianBlur(c,(0,0),5)*.9)*np.clip((1-q)*3,0,1); o=np.zeros((W,W,4),np.float32); o[...,:3]=np.float32([.05,.045,.04]); o[...,3]=np.clip(c,0,1)*.55; out[1024:1024+W,2*W:3*W]=o
out=cv2.resize(out,(1024,1024),interpolation=cv2.INTER_AREA); rgb=out[...,:3].copy(); al=out[...,3]; m=(al>.02).astype(np.float32); b=cv2.GaussianBlur(rgb*m[...,None],(0,0),4); k=cv2.GaussianBlur(m,(0,0),4); rgb=np.where(m[...,None]>0,rgb,b/np.maximum(.01,k)[...,None]); out=np.dstack([np.clip(rgb,0,1)[...,::-1],al]); cv2.imwrite(sys.argv[1],(out*255).round().astype(np.uint8))
