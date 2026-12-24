# The raw pictures of the opening become film: light in the air, glow, sparks, embers, dust, the shock of the burst, lens and colours.
#   python3 look.py raw-folder out-folder [width]      reads 0123.exr, writes 0123.jpg
import os,sys,glob,math,cv2,numpy as np,OpenEXR
from times import *

import scene as S
from mathutils import Vector
cv2.setNumThreads(4); G=lambda a,s,sy=None: cv2.GaussianBlur(a,(0,0),s,sigmaY=sy or s); kick=S.kick; ease=S.ease; cl=S.cl
def rd(p): c=OpenEXR.File(p).channels(); return c[list(c)[0]].pixels.astype(np.float32)[...,:3]            # red, green, blue; linear
def film(c): c=np.maximum(c,0); return np.clip(c*(2.51*c+.03)/(c*(2.43*c+.59)+.14),0,1)
def view(t):
    p,q,lens,roll=S.cam(t); d=(q-p).normalized(); r=d.cross(Vector((0,1,0))).normalized(); u=r.cross(d); a=math.radians(roll); r,u=r*math.cos(a)+u*math.sin(a),u*math.cos(a)-r*math.sin(a); return np.array([r,u,d],np.float32),np.array(p,np.float32),lens
def project(P,t,w,h):
    M,p,lens=view(t); q=(P-p)@M.T; z=np.maximum(q[:,2],.05); k=lens/36*w/z; return np.stack([w/2+q[:,0]*k,h/2-q[:,1]*k],1),q[:,2]
_n={}
def fbm(n,seed,o=6,f0=3):
    # smoke that repeats at the edges
    if (n,seed,o,f0) in _n: return _n[(n,seed,o,f0)]
    r=np.random.default_rng(seed); a=np.zeros((n,n),np.float32); g=1
    for i in range(o): k=f0*2**i; q=r.random((k,k),np.float32); q=np.pad(q,2,'wrap'); s=cv2.resize(q,None,fx=n/k,fy=n/k,interpolation=cv2.INTER_CUBIC); m=int(2*n/k); a+=g*s[m:m+n,m:m+n]; g*=.55
    a=(a-a.mean())/a.std(); _n[(n,seed,o,f0)]=a; return a
def drift(n,x,y,w,h,z,seed): a=fbm(512,seed); M=np.float32([[z*512/w,0,x%512],[0,z*512/w,y%512]]); return cv2.warpAffine(a,M,(w,h),flags=cv2.INTER_LINEAR|cv2.WARP_INVERSE_MAP,borderMode=cv2.BORDER_WRAP)
# ---------- things that fly: where each one is can be said for every moment, without the moments before
def burst(seed,n,at,t0,speed,spread,up,life,size,cone=None):
    r=np.random.default_rng(seed); d=r.normal(0,1,(n,3)); d/=np.linalg.norm(d,axis=1)[:,None]; d[:,2]=np.abs(d[:,2])*1.1+.15
    if cone is not None: d=d*.55+np.array(cone)
    d=d*np.array(spread); v=d*speed*(r.random((n,1))**1.6*.9+.12); v[:,1]+=up*r.random(n); return dict(p=np.array(at)+r.normal(0,.05,(n,3)),v=v,t0=t0+r.random(n)*.012,l=life*(.35+.9*r.random(n)),s=size*(.5+r.random(n)),h=r.random(n))
SP=[]
SP.append(burst(1,900,(0,1.6,.1),BURST,30,(1.0,.75,1.2),2,1.5,1.0,(0,.05,.9))); _r=np.random.default_rng(77); SP[0]["p"]=np.stack([_r.normal(0,.35,900),_r.uniform(0,4.2,900),_r.uniform(-.6,.3,900)],1)
for i,(h,a) in enumerate(zip(HIT,S.SPOT)): SP.append(burst(10+i,(170 if i<6 else 480),(a[0],a[1],.35),h,(13 if i<6 else 19),(1,1,.7),2.5,(.55 if i<6 else .95),(.8 if i<6 else 1.0)))
for i,(h,(x,y,_)) in enumerate(zip(SHOT,S.HOLES)): SP.append(burst(30+i,110,(x,y,.4),h,15,(.8,.8,1),1,.35,.8,(0,0,.6)))
SP.append(burst(40,260,(0,2.2,.3),CHORD,15,(1.3,1,.6),3,1.1,.9))
for i,k in enumerate(KNOCK):
    for g in ((-1,),(1,),(-1,1))[i]: SP.append(burst(50+i*2+(g>0),26,(g*.77,.36,.42),k,4.5,(1,.7,.6),.8,.40,.7))
def where(b,t):
    u=np.maximum(t-b['t0'],0)[:,None]; k=2.6; p=b['p']+b['v']*(1-np.exp(-k*u))/k; p[:,1]-=(4.9*u*u/(1+.55*u))[:,0]; y=p[:,1]; f=S.FL; m=y<f; p[m,1]=f+(f-y[m])*.30*np.exp(-(f-y[m])*.8); return p
def sparks(img,t,w,h):
    lay=np.zeros((h,w,3),np.uint8); any_=False
    for b in SP:
        if not b['t0'].min()-.01<=t<b['t0'].min()+b['l'].max(): continue
        a=(t-b['t0'])/b['l']; ok=(a>=0)&(a<1)
        if not ok.any(): continue
        p0,z0=project(where(b,t-.0065),t-.0065,w,h); p1,z1=project(where(b,t+.0065),t+.0065,w,h); e=(1-a)**1.3*(.72+.28*np.sin(t*90+b['h']*40)); any_=True
        for i in np.where(ok&(z0>.4)&(z1>.4))[0]:
            c=e[i]; heat=cl(c*1.25-.1*b['h'][i]); col=(255*c**.55,255*(.24+.58*heat)*c**.8,255*(.03+.46*heat**2)*c); th=max(1,int(round(b['s'][i]*15*w/1920/max(1.6,z1[i])))); q0,q1=p0[i],p1[i]
            if max(abs(q0[0]),abs(q0[1]),abs(q1[0]),abs(q1[1]))<6000: cv2.line(lay,(int(q0[0]*16),int(q0[1]*16)),(int(q1[0]*16),int(q1[1]*16)),col,th,cv2.LINE_AA,4)
    if any_: img+=(lay.astype(np.float32)/255)**1.6*7.5
R=np.random.default_rng(5); NE=300; EM=dict(p=np.stack([R.uniform(-7.5,7.5,NE),R.uniform(-.1,6.2,NE),R.uniform(-.1,13.5,NE)],1),f=R.uniform(.15,.55,(NE,3)),h=R.random((NE,3))*6.28,s=R.random(NE),b=R.random(NE))
def disc(img,x,y,r,col,a):
    # a soft round spot; out of focus it is a disc with a slightly brighter edge
    r=max(r,.8); R_=int(r+2); x0,y0=int(x)-R_,int(y)-R_; x1,y1=x0+2*R_+1,y0+2*R_+1; h,w=img.shape[:2]; X0,Y0,X1,Y1=max(0,x0),max(0,y0),min(w,x1),min(h,y1)
    if X1<=X0 or Y1<=Y0: return
    yy,xx=np.mgrid[Y0:Y1,X0:X1]; d=np.hypot(xx-x,yy-y); m=np.clip(r+.5-d,0,1)*(.75+.5*(d/r)**3 if r>3 else 1); img[Y0:Y1,X0:X1]+=(m*a)[...,None]*np.array(col,np.float32)
def embers(img,t,w,h):
    v=t-BURST
    if v<.02: return
    out=1-math.exp(-v/.35); u=v+.6; P=EM['p']+np.stack([.55*np.sin(EM['h'][:,0]+u*EM['f'][:,0]*5)+.20*u,.55*u*(.4+EM['s'])+.25*np.sin(EM['h'][:,1]+u*EM['f'][:,1]*6),.45*np.sin(EM['h'][:,2]+u*EM['f'][:,2]*5)+.35*u],1); P[:,1]=(P[:,1]+.1)%6.4-.1
    p,z=project(P,t,w,h); _,cp,_=view(t); foc=float(cp[2])-.2; fl=(1.15 if t<FLY else 1.15+2.5*cl((t-FLY)/.6))
    for i in range(NE):
        if z[i]<.7 or not(-40<p[i,0]<w+40 and -40<p[i,1]<h+40): continue
        c=abs(1/z[i]-1/max(1,foc))*foc*w/1920*5.5; r=max(1.0*w/1920*(1+EM['s'][i])*9/z[i],c); a=min(1.0,(1.9*w/1920)**2*7/(r*r+.6)); fk=.55+.45*math.sin(t*(7+9*EM['b'][i])+EM['h'][i,0]*3); disc(img,p[i,0],p[i,1],r,(1.0,.42+.2*EM['b'][i],.10+.12*EM['b'][i]),a*fk*out*fl*(2.2 if r<4 else 1.6))
PF=[]
def puffs(seed,n,at,t0,R0,vel,size,life,col,a):
    r=np.random.default_rng(seed)
    for i in range(n): d=r.normal(0,1,3); d/=np.linalg.norm(d); d[2]=abs(d[2])*.6; PF.append((np.array(at)+d*R0*np.array((1,1,.2)),d*vel*(.4+r.random()),t0,size*(.6+.8*r.random()),life*(.6+.7*r.random()),r.integers(0,360),r.integers(0,4),col,a*(.6+.6*r.random())))
for i,(h,a) in enumerate(zip(HIT,S.SPOT)):
    if i not in(4,5): puffs(100+i,(16 if i<6 else 30),(a[0],a[1],.0),h,1.0,np.array((3.4,2.6,2.2)),(.85 if i<6 else 1.15),(.95 if i<6 else 1.4),(.46,.43,.38),.30)
    else: puffs(100+i,6,(a[0],a[1]-.6,.3),h,.3,np.array((1.6,1.2,1.4)),.45,.6,(.5,.42,.32),.18)
puffs(120,34,(0,.35,.4),BURST,1.3,np.array((8.0,1.4,8.5)),1.7,1.25,(.80,.48,.24),.30); puffs(121,16,(0,3.0,.3),BURST,1.3,np.array((4.5,2.2,6.0)),1.4,.95,(.75,.46,.26),.20)
for i,k in enumerate(KNOCK): puffs(130+i,(5,5,10)[i],(((-.77,.77,0)[i]),4.3,.35),k,.9,np.array((.6,.25,.4)),.35,1.3,(.42,.33,.24),.22)
puffs(140,20,(0,2.0,.2),CHORD,3.6,np.array((3.0,2.0,2.0)),1.2,1.5,(.5,.44,.36),.22)
def smoke(img,t,w,h,I,Q):
    s=[]
    for p,v,t0,sz,life,rot,kind,col,a in PF:
        u=(t-t0)/life
        if not 0<=u<1: continue
        e=1-math.exp(-3.2*u); q=p+v*e*.55; q=q+np.array((0,(.25 if col[0]>.45 else -.9)*u*life,0)); r=sz*(.35+1.0*e); s.append((q,r,a*(1-u)**1.5*min(1,u*14),rot+u*30,kind,col,u))
    if not s: return
    P,z=project(np.array([x[0] for x in s],np.float32),t,w,h); _,_,lens=view(t); hw,hh=w//2,h//2; A=np.zeros((hh,hw),np.float32); C=np.zeros((hh,hw,3),np.float32)
    for (q,r,a,rot,kind,col,u),xy,d in sorted(zip(s,P,z),key=lambda e:-e[2]):
        if d<.8: continue
        k=r*lens/36*w/d/2; n=int(k*2.6)
        if n<4: continue
        n=min(n,900); f=fbm(256,200+kind,5,2); M=cv2.getRotationMatrix2D((128,128),rot,n/256); M[:,2]+=n/2-128; T=cv2.warpAffine(f,M,(n,n),borderMode=cv2.BORDER_WRAP); yy,xx=np.mgrid[0:n,0:n].astype(np.float32); rr=np.hypot(xx-n/2,yy-n/2)/(n/2); m=np.clip((1-rr)*1.55+T*.24-.22,0,1)**1.4*a; x0,y0=int(xy[0]/2-n/2),int(xy[1]/2-n/2); X0,Y0,X1,Y1=max(0,x0),max(0,y0),min(hw,x0+n),min(hh,y0+n)
        if X1<=X0 or Y1<=Y0: continue
        m=m[Y0-y0:Y1-y0,X0-x0:X1-x0]; warm=math.exp(-((q[0]/2.6)**2))*min(1.6,I*.42); l=np.array(col,np.float32)*(.10+.55*min(1.2,Q))+np.array((1.0,.50,.18),np.float32)*warm*.55; sh=(1+.35*T[Y0-y0:Y1-y0,X0-x0:X1-x0])[...,None]; C[Y0:Y1,X0:X1]=C[Y0:Y1,X0:X1]*(1-m[...,None])+l*sh*m[...,None]; A[Y0:Y1,X0:X1]=A[Y0:Y1,X0:X1]*(1-m)+m
    A=cv2.resize(A,(w,h),interpolation=cv2.INTER_LINEAR)[...,None]; C=cv2.resize(C,(w,h),interpolation=cv2.INTER_LINEAR); img*=1-A; img+=C
def rays(raw,t,w,h,I):
    # what is very bright in the doorway shines through the dust, away from the middle of the door
    q=4; W4,H4=w//q,h//q; c,_=project(np.array([[0,2.15,-2.0]],np.float32),t,W4,H4); cx,cy=c[0]; e=.04; o=np.array([[-1.56,S.FL,.1],[1.56,S.FL,.1],[1.56,S.TOP+.05,.1],[-1.56,S.TOP+.05,.1]],np.float32); d,z=project(o,t,W4,H4); m=np.zeros((H4,W4),np.float32)
    if z.min()>.3: cv2.fillConvexPoly(m,np.int32(np.clip(d,-4000,4000)*16),1.0,cv2.LINE_AA,4)
    else: m[:]=1
    a=cv2.resize(raw,(W4,H4),interpolation=cv2.INTER_AREA); b=np.minimum(np.maximum(a-.9,0),9)*G(m,.8)[...,None]; ang=np.arctan2(np.arange(H4)[:,None]-cy,np.arange(W4)[None]-cx); s=np.zeros_like(ang)
    for k,(n,sp,ph) in enumerate(((9,.5,0),(17,-.8,1.7),(31,1.3,4.0),(53,-1.9,2.2))): s+=np.sin(ang*n+t*sp*3+ph+1.3*np.sin(ang*3+k))/(1.2+k*.5)
    b*=(1+.34*s)[...,None].clip(.12,2.4); o=b.copy(); f=1.018
    for i in range(6): M=np.float32([[1/f,0,cx*(1-1/f)],[0,1/f,cy*(1-1/f)]]); o=o*.56+cv2.warpAffine(o,M,(W4,H4),flags=cv2.INTER_LINEAR|cv2.WARP_INVERSE_MAP)*.50; f=f*f if i<4 else f*1.35
    return cv2.resize(G(o,1.2),(w,h),interpolation=cv2.INTER_CUBIC)
def finish(raw,f):
    t=f/FPS; h,w=raw.shape[:2]; k=w/1920; I,Q=S.inner(t),S.lamps(t); x=raw.copy(); v=t-BURST
    smoke(x,t,w,h,I,Q); sparks(x,t,w,h); embers(x,t,w,h)
    c,_=project(np.array([[0,2.0,.5],[0,.1,.6]],np.float32),t,w,h); yy,xx=np.mgrid[0:h//4,0:w//4].astype(np.float32)*4; zf=5.6/max(1.5,float(S.cam(t)[0][2])); r2=((xx-c[0,0])/(w*.60*max(.45,zf)))**2+((yy-c[0,1])/(h*.95*max(.6,zf)))**2; n=drift(512,t*22,t*9,w//4,h//4,.55,3)*.6+drift(512,-t*31+200,t*5,w//4,h//4,1.2,4)*.4; fog=np.exp(-r2*2.0)*np.clip(.72+.50*n,.02,2)*min(3.0,I)*(.026 if t<BURST else .040); low=np.clip((yy-h*.62)/(h*.38),0,1)**1.4*np.clip(.7+.5*n,0,2)
    a=fog[...,None]*np.array((1.0,.40,.12),np.float32)+(low*(.008+.050*min(1.2,Q)))[...,None]*np.array((.42,.56,.66),np.float32)+(np.clip(1-xx/(w*.75),0,1)**2*np.clip(.7+.4*n,0,2)*.030*min(1.2,Q))[...,None]*np.array((.36,.62,.80),np.float32); x+=cv2.resize(G(a,2),(w,h),interpolation=cv2.INTER_LINEAR)
    ry=rays(raw,t,w,h,I); x+=ry*np.array((1.0,.37,.10),np.float32)*(.070 if t<BURST else .046 if t<FLY else .046+.05*cl((t-FLY)/.6))
    b=np.minimum(np.maximum(x-1.0,0),14); s=cv2.resize(b,(w//4,h//4),interpolation=cv2.INTER_AREA); u=lambda q: cv2.resize(q,(w,h),interpolation=cv2.INTER_LINEAR); x+=u(G(s,1.4*k))*.060+u(G(s,6*k))*.034+u(G(s,22*k))*.022*np.array((1.15,.85,.60),np.float32); x+=u(G(np.minimum(np.maximum(s-3.0,0),8),60*k,.9*k))*np.array((.95,.62,.36),np.float32)*(.13+.30*kick(t,BURST,.20)+.18*kick(t,CHORD,.2)+.12*sum(kick(t,q,.06) for q in HIT))
    if 0<=v<.55:                                              # the shock runs through the picture
        R0=(.06+2.35*(1-math.exp(-v/.21)))*w*.42; am=26*k*math.exp(-v/.17); Y,X=np.mgrid[0:h,0:w].astype(np.float32); dx,dy=X-c[0,0],(Y-c[0,1]); d=np.hypot(dx,dy)+1e-3; g=np.exp(-((d-R0)/(70*k))**2)*am; x=cv2.remap(x,X-dx/d*g,Y-dy/d*g,cv2.INTER_LINEAR,borderMode=cv2.BORDER_REFLECT)
    ca=.0009+.0045*kick(t,BURST,.15)+.0022*sum(kick(t,q,.05) for q in HIT)+.0030*kick(t,CHORD,.10)+.004*cl((t-FLY)/(WHITE-FLY))**2
    for ch,sg in((0,1),(2,-1)): z=1+sg*ca; x[...,ch]=cv2.warpAffine(x[...,ch],np.float32([[z,0,w/2*(1-z)],[0,z,h/2*(1-z)]]),(w,h),flags=cv2.INTER_LINEAR,borderMode=cv2.BORDER_REFLECT)
    X=(np.arange(w)/w-.5)[None,:]*1.0; Y=(np.arange(h)/h-.5)[:,None]; x*=np.clip(1.10-2.05*(X*X*1.05+Y*Y*.80)**1.05,.12,1)[...,None]; x*=.92*ease(t/.30)*(1+.55*kick(t,BURST,.05)+.18*kick(t,CHORD,.08))
    y=film(x); l=y.mean(2,keepdims=True); y=y*(1+.05)+(np.array((-.006,.002,.010),np.float32)*(1-l)**3+np.array((.014,.004,-.012),np.float32)*l*(1-l)*3); y=l+(y-l)*1.06; y=np.power(np.clip(y,0,1),1/2.2); y=y+.10*(y*y*(3-2*y)-y)*(1 if t>BURST else .4)
    q=ease((t-(FLY+.40))/(WHITE-FLY-.42))**1.25; y=y*(1-q)+np.array((1.0,.957,.862),np.float32)*q; r=np.random.default_rng(f*7+1); gr=G(r.normal(0,1,(h,w)).astype(np.float32),.65*max(1,k))*.020*(1-q); y+=gr[...,None]*(.35+.65*(1-y.mean(2,keepdims=True))); return np.clip(y,0,1)
if __name__=='__main__':
    src,out=sys.argv[1],sys.argv[2]; w=int(sys.argv[3]) if len(sys.argv)>3 else W; os.makedirs(out,exist_ok=True)
    for p in sorted(glob.glob(src+'/*.exr')):
        f=int(os.path.basename(p)[:4]); a=rd(p); hh=round(w*H/W)
        if a.shape[1]!=w: a=np.maximum(cv2.resize(a,(w,hh),interpolation=cv2.INTER_CUBIC if a.shape[1]<w else cv2.INTER_AREA),0)
        cv2.imwrite('%s/%04d.jpg'%(out,f),(finish(a,f)[...,::-1]*255+.5).astype(np.uint8),[cv2.IMWRITE_JPEG_QUALITY,98,cv2.IMWRITE_JPEG_SAMPLING_FACTOR,cv2.IMWRITE_JPEG_SAMPLING_FACTOR_444]); print('look',f,flush=True)
