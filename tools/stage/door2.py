# The seventh door, close up (0.9.35): the same door as door.py, but carved. Every part is a height picture in metres: panels,
# mouldings, lotuses, studs, cracks, worn edges. From that come the bumps, the shade in the corners, the wear, the light of two
# clay lamps with the shadows the carving throws, and a light mesh with real depth. Wood: photographs from Poly Haven (CC0).
#   python3 door2.py look            pictures to judge it, in /tmp/dw/out
#   python3 door2.py build <Door>    door8.bytes, door8_c.png (colour, shade), door8_n.png (bumps, gloss, lamp light)
import numpy as np, cv2, ctypes, sys, os, math
DW='/tmp/dw'; P=1860; f32=np.float32; rng=np.random.default_rng(7)
L=ctypes.CDLL(DW+'/relief.so'); fp=np.ctypeslib.ndpointer(f32,flags='C'); L.ao.argtypes=[fp,ctypes.c_int,ctypes.c_int,ctypes.c_float,ctypes.c_float,ctypes.c_int,fp]; L.lamp.argtypes=[fp,fp,ctypes.c_int,ctypes.c_int]+[ctypes.c_float]*5+[fp]
W,H=1.10,2.12
def RM(t,u,v): return cv2.remap(t,np.asarray(u,f32),np.asarray(v,f32),cv2.INTER_LINEAR)
def G(a,s): return cv2.GaussianBlur(a,(0,0),s) if s>.3 else a
def ss(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def noise(h,w,cell,oct=4,seed=1,sx=1,sy=1):
    r=np.random.default_rng(seed); o=np.zeros((h,w),f32); a=1;t=0
    for i in range(oct):
        c=cell/2**i; g=r.standard_normal((max(2,int(h/(c*sy))+3),max(2,int(w/(c*sx))+3))).astype(f32); o+=a*cv2.resize(g,(w,h),interpolation=cv2.INTER_CUBIC); t+=a*a; a*=.5
    return o/np.sqrt(t)
WOOD,DARK,BRASS,IRON=0,1,2,3
class Relief:
    def __init__(s,x0,x1,z0,z1,seed=1):
        s.x0,s.x1,s.z0,s.z1=x0,x1,z0,z1; s.w=int(round((x1-x0)*P)); s.h=int(round((z1-z0)*P)); n=(s.h,s.w); s.H=np.zeros(n,f32); s.mat=np.zeros(n,np.uint8); s.plank=np.zeros(n,np.int16); s.grain=np.zeros(n,np.uint8); s.carve=np.zeros(n,f32); s.S=np.zeros(n,f32); s.n=0; s.seed=seed; s.hand=noise(s.h,s.w,.05*P,3,seed+90)
        s.lines=[set(),set()]; s.patches=[]
    def win(s,x0,x1,z0,z1):
        i0,i1=max(0,int((x0-s.x0)*P)),min(s.w,int(math.ceil((x1-s.x0)*P))); j0,j1=max(0,int((s.z1-z1)*P)),min(s.h,int(math.ceil((s.z1-z0)*P)));
        if i1<=i0 or j1<=j0: return None
        sl=(slice(j0,j1),slice(i0,i1)); X=(np.arange(i0,i1,dtype=f32)+.5)/P+s.x0; Z=s.z1-(np.arange(j0,j1,dtype=f32)+.5)/P; return sl,X[None,:].repeat(j1-j0,0),Z[:,None].repeat(i1-i0,1)
    def edges(s,x0,x1,z0,z1): s.lines[0]|={x0,x1}; s.lines[1]|={z0,z1}
    # a block: raised to 'top', the edge follows prof(d) = how far below the top it is at distance d from the edge
    def block(s,x0,x1,z0,z1,top,prof=None,mat=WOOD,grain=0,cut=.004,own=True,crisp=True):
        q=s.win(x0,x1,z0,z1)
        if q is None: return
        sl,X,Z=q; h=s.hand[sl]*.00035; d=np.minimum(np.minimum(X-x0,x1-X),np.minimum(Z-z0,z1-Z))+h; 
        d0=np.clip(d-h,0,None)
        if prof is None: c=cut*(1+.25*s.hand[sl]); low=np.where(d<c,c-np.sqrt(np.maximum(0,c*c-(c-np.clip(d,0,None))**2)),0); low0=np.where(d0<cut,cut-np.sqrt(np.maximum(0,cut*cut-(cut-d0)**2)),0)
        else: low=prof(np.clip(d,0,None)); low0=prof(d0)
        k=d>0; s.H[sl]=np.where(k,top-low,s.H[sl]); s.S[sl]=np.where(d-h>0,top-np.where(low0<.0017,0,low0),s.S[sl]); s.mat[sl]=np.where(k,mat,s.mat[sl]); s.grain[sl]=np.where(k,grain,s.grain[sl])
        if own: s.n+=1; s.plank[sl]=np.where(k,s.n,s.plank[sl])
        if crisp: s.edges(x0,x1,z0,z1)
    def put(s,sl,h,mask,mat=None,carve=0,add=False):
        s.H[sl]=np.where(mask,s.H[sl]+h if add else h,s.H[sl])
        if mat is not None: s.mat[sl]=np.where(mask,mat,s.mat[sl])
        if carve: s.carve[sl]=np.maximum(s.carve[sl],mask*carve)
    # a carved lotus on the surface below it: two rings of pointed petals with a ridge, and a middle
    def lotus(s,cx,cz,R,petals=8,h=.012,mid=WOOD,rot=0,sink=.0035):
        sl,X,Z=s.win(cx-R*1.12,cx+R*1.12,cz-R*1.12,cz+R*1.12); x,z=X-cx,Z-cz; r=np.hypot(x,z); a=np.arctan2(z,x)-rot; base=float(np.median(s.H[sl])); out=np.full_like(r,-1.)
        # the ground around it is cut away a little, in a soft circle
        dish=1-ss(R*.92,R*1.08,r); g=base-(sink+h*.18)*dish; s.H[sl]=np.where(r<R*1.08,np.minimum(s.H[sl],g),s.H[sl])
        for ring,(rr,ri,hh,wd,off) in enumerate(((1.0,.20,.55,1.02,.5),(.70,.10,.95,.98,0))):
            n=petals; st=2*math.pi/n; ph=(a/st-off); k=np.round(ph); b=(ph-k)*st; t=np.clip((r/R-ri)/(rr-ri),0,1); sx=r*np.sin(b); wmax=rr*R*math.sin(math.pi/n)*wd*1.18; wf=wmax*np.power(np.clip(np.sin(math.pi*np.power(np.clip(t,0,1),.92)),0,1),.62)*np.where(t>.55,1-.55*((t-.55)/.45)**2,1); v=np.clip(np.abs(sx)/np.maximum(wf,1e-5),0,2); ins=(v<1)&(r<rr*R)&(r>ri*R)
            body=np.power(np.clip(1-v*v,0,1),.60)*(.30+.70*np.sin(math.pi*np.power(t,.70))); lip=.34*ss(.62,.97,t); rim=.035*np.exp(-((v-.78)/.10)**2); vein=.09*np.exp(-(v/.07)**2)*ss(.15,.4,t)*(1-ss(.50,.74,t)); q=base-sink-h*.10+h*hh*1.12*(body+lip*(1-v*v)+rim-vein); out=np.where(ins,np.maximum(out,q),out)
        m=r<R*.23; dome=base-sink+h*(.75+.45*np.sqrt(np.clip(1-(r/(R*.23))**2,0,1))); seeds=.05*h*np.cos(r/(R*.23)*math.pi*3)*m; out=np.where(m,np.maximum(out,dome+seeds),out); k=out>0; s.put(sl,out,k,None,1)
        if mid!=WOOD: s.mat[sl]=np.where(m,mid,s.mat[sl])
        s.patches.append((cx-R*1.05,cx+R*1.05,cz-R*1.05,cz+R*1.05,max(.0060,min(.0092,R*.16))))
    # a brass stud with a flat rim; hammered a little
    def stud(s,cx,cz,R,h,rim=1.22,mat=BRASS,rings=0):
        e=R*rim*1.35; sl,X,Z=s.win(cx-e,cx+e,cz-e,cz+e); cx+=.0005*rng.standard_normal(); r=np.hypot(X-cx,Z-cz); base=float(np.median(s.H[sl])); fl=base+min(.0035,h*.22); lim=r<R*rim; q=np.where(lim,fl-.0012*ss(R*rim*.93,R*rim,r),0); dome=fl+(h-(fl-base))*np.power(np.clip(1-(r/R)**2,0,1),.56); dome-=.0016*np.exp(-((r/R-.98)/.05)**2)
        if rings: dome+=.0009*np.cos((r/R)*rings*math.pi*2)*(r>R*.25)*(r<R*.9)
        q=np.where(r<R,dome,q); s.put(sl,q,lim,mat,.6); s.patches.append((cx-R*1.02,cx+R*1.02,cz-R*1.02,cz+R*1.02,max(.0042,R*.34)))
    # a leaf cut in low relief: from (x,z), direction, length, width, bend
    def leaf(s,x,z,ang,ln,wd,h=.004,bend=.6):
        q=s.win(x-ln*1.2,x+ln*1.2,z-ln*1.2,z+ln*1.2); 
        if q is None: return
        sl,X,Z=q; ca,sa=math.cos(ang),math.sin(ang); u=((X-x)*ca+(Z-z)*sa)/ln; v=(-(X-x)*sa+(Z-z)*ca)/ln-bend*u*u*.5; wf=wd/ln*np.power(np.clip(np.sin(math.pi*np.clip(u,0,1)**.8),0,1),.8); k=(u>0)&(u<1)&(np.abs(v)<wf); a=np.clip(np.abs(v)/np.maximum(wf,1e-5),0,1); base=s.H[sl]; b0=float(np.median(base)); hh=b0+h*(np.sqrt(1-a*a)*.8+.2)*(.6+.4*np.sin(math.pi*np.clip(u,0,1)))-h*.35*np.exp(-(a/.12)**2); s.put(sl,np.maximum(hh,base),k,None,1)
    # a creeper: a stem that swings to and fro, with leaves and buds
    def creeper(s,x0,x1,z,amp,waves,r=.0032,h=.0048,leaf=.040,skip=()):
        q=s.win(x0-.01,x1+.01,z-amp-.02,z+amp+.02); sl,X,Z=q; f=lambda x:z+amp*np.sin((x-x0)/(x1-x0)*waves*2*math.pi); df=lambda x:amp*np.cos((x-x0)/(x1-x0)*waves*2*math.pi)*waves*2*math.pi/(x1-x0); d=np.abs(Z-f(X))/np.sqrt(1+df(X)**2); k=(d<r)&(X>x0)&(X<x1); base=s.H[sl]; s.put(sl,base+h*np.sqrt(np.clip(1-(d/r)**2,0,1)),k,None,1); n=int(round(waves*4))
        for i in range(n*2):
            x=x0+(i+.5)*(x1-x0)/(n*2); side=1 if i%2==0 else -1; a=math.atan(float(df(x)))+side*(.95 if i%4<2 else .75)
            if any(abs(x-c)<w for c,w in skip): continue
            s.leaf(x,float(f(x)),a,leaf*(1 if i%4<2 else .8),leaf*.235,h*1.15,side*.9)
    # a carved rope along z
    def rope(s,cx,z0,z1,r,top,pitch=.030):
        sl,X,Z=s.win(cx-r,cx+r,z0,z1); u=np.clip((X-cx)/r,-1,1); ph=Z/pitch+u*.62; tw=np.abs(np.sin(math.pi*ph)); q=top-r*.9+r*.9*np.sqrt(np.clip(1-u*u,0,1))*(.70+.30*np.power(tw,.5)); s.H[sl]=q; s.S[sl]=top-r*.9+r*.9*np.sqrt(np.clip(1-u*u,0,1))*.88; s.carve[sl]=1; s.grain[sl]=0; s.n+=1; s.plank[sl]=s.n; s.edges(cx-r,cx+r,z0,z1); s.lines[0]|={cx-r*.6,cx,cx+r*.6}
    def pearls(s,cx,z0,z1,r,top):
        n=int(round((z1-z0)/(2.15*r))); st=(z1-z0)/n
        for i in range(n):
            z=z0+(i+.5)*st; q=s.win(cx-r,cx+r,z-r,z+r); sl,X,Z=q; d=np.hypot(X-cx,Z-z)/r; s.put(sl,top-r+r*np.sqrt(np.clip(1-d*d,0,1)),d<1,None,1)
    # age: grain, cracks along the grain, dents
    def age(s,k=1):
        n=s.H.shape; hw=(s.mat<=DARK); c=np.zeros(n,f32); r=np.random.default_rng(s.seed+5)
        for i in range(int(26*s.w*s.h/(1000*3800)*k)):
            j,i0=int(r.uniform(0,s.h)),int(r.uniform(0,s.w)); g=s.grain[j,i0]; ln=r.uniform(.04,.30)*P; p=np.array([i0,j],float); m=max(6,int(ln/9)); pts=[p.copy()]
            for q in range(m): st=ln/m; p+=np.array([r.normal(0,.9),st] if g==0 else [st,r.normal(0,.9)]); pts.append(p.copy())
            for q in range(m): t=q/m; cv2.line(c,tuple(int(v*8) for v in pts[q]),tuple(int(v*8) for v in pts[q+1]),float(r.uniform(.6,1)*math.sin(math.pi*(t*.94+.03))**.5),1+int(r.random()<.35),cv2.LINE_AA,3)
        lab=s.plank; c*=hw*(1-.8*s.carve); s.crack=G(c,.8); s.H-=s.crack*.0016
        d=np.clip(noise(*n,.022*P,3,s.seed+6)-1.9,0,None); s.H-=hw*np.minimum(d*.0011,.0014); m=s.mat==BRASS; s.H+=m*noise(*n,.010*P,2,s.seed+8)*.00022; m=s.mat==IRON; s.H+=m*noise(*n,.006*P,3,s.seed+9)*.00035
_tex={}
def photo(n):
    if n not in _tex:
        a=cv2.imread(f'{DW}/{n}_diffuse.jpg').astype(f32)/255; r=cv2.imread(f'{DW}/{n}_rough.jpg',0).astype(f32)/255; d=cv2.imread(f'{DW}/{n}_displacement.jpg',0).astype(f32)/255; d=d-G(d,60); _tex[n]=(a[...,::-1]**2.2,r,d/ (d.std()+1e-6))
    return _tex[n]
# the wood of every plank: its own piece of the photograph, the grain along its length
def wood(s):
    n=s.H.shape; alb=np.zeros(n+(3,),f32); rou=np.zeros(n,f32); dis=np.zeros(n,f32); r=np.random.default_rng(s.seed+20); Y,X=np.mgrid[0:n[0],0:n[1]].astype(f32)
    A=photo('wood_table_worn'); B=photo('wood_table_001'); C=photo('rough_pine_door')
    for k in range(0,s.n+1):
        m=s.plank==k
        if not m.any(): continue
        ys,xs=np.where(m); sl=(slice(ys.min(),ys.max()+1),slice(xs.min(),xs.max()+1)); mm=m[sl]; g=int(np.bincount(s.grain[sl][mm]).argmax()); x,y=X[sl],Y[sl]; o=r.uniform(0,2048,2); fl=1 if r.random()<.5 else -1
        # A: grain runs along x in the photograph (1.1 m wide); B and C along y
        q=2048/(1.05*P); u,v=(y,x) if g==0 else (x,y); am=[RM(t,(u*q*fl+o[0])%2047,(v*q+o[1])%2047) for t in A]; q=2048/(.80*P); bm=[RM(t,(v*q+o[1]*.7)%2047,(u*q*fl+o[0]*.7)%2047) for t in B]
        q=2048/(1.3*P); ox=r.choice([40,330,1160,1480,1750]); cm=[RM(t,np.mod(v*q+o[1]*.05,250)+ox,np.mod(u*q*fl+o[0],880)+20) for t in C]
        t=r.uniform(.86,1.16); hue=np.array([1,1+r.normal(0,.03),1+r.normal(0,.05)],f32); wide=(ys.max()-ys.min())*(xs.max()-xs.min())>(.12*P)**2; mix=.45 if wide else .15; a=am[0]*(.55+.45*bm[0]/(bm[0].mean()+1e-4)); a=a*(1-mix)+cm[0]*mix*1.15; alb[sl]=np.where(mm[...,None],a*t*hue,alb[sl]); rou[sl]=np.where(mm,am[1]*.6+.25*(bm[1]/(bm[1].mean()+1e-4))*.6+.12,rou[sl]); dis[sl]=np.where(mm,am[2]*.55+bm[2]*.45,dis[sl])
    return alb,rou,dis
def normals(Hh): gx=cv2.Sobel(Hh,cv2.CV_32F,1,0,ksize=3)/8*P; gy=cv2.Sobel(Hh,cv2.CV_32F,0,1,ksize=3)/8*P; n=np.dstack([-gx,-gy,np.ones_like(gx)]); return (n/np.sqrt((n**2).sum(2,keepdims=True))).astype(f32)     # x right, y down the picture, z out
def finish(s,lamps=()):
    s.age(); alb,rou,dis=wood(s); w=s.mat<=DARK; b=s.mat==BRASS; ir=s.mat==IRON; Hd=s.H+w*dis*.00016*(1-.45*s.carve); Hd=Hd.astype(f32); n=s.H.shape
    ao=np.zeros(n,f32); L.ao(np.ascontiguousarray(G(Hd,1.0)),n[1],n[0],P,.075,14,ao); ao=G(ao,1.2); s.ao=ao; cur=G(s.H,2.2)-G(s.H,9); cur2=G(s.H,1.2)-G(s.H,4); edge=np.clip(cur/.0011,-1,1)*.6+np.clip(cur2/.0005,-1,1)*.4
    f=noise(*n,.03*P,4,s.seed+30); f2=noise(*n,.12*P,3,s.seed+31); fine=noise(*n,5,2,s.seed+32)
    # old varnish: dark and greasy in the corners, rubbed through to paler wood on the edges
    dirt=np.clip((1-ao)*1.55-.10+.12*f,0,1)**1.15; wear=ss(.42,1.05,edge+.34*f+.12*fine)*np.clip(1.1-dirt*1.6,0,1); a=alb*np.array([.97,1.33,1.27],f32); g_=a.mean(2,keepdims=True); a=g_+(a-g_)*.90; lum=a.mean(2,keepdims=True); a=a*(1+.10*f2[...,None]); pale=np.array([.33,.168,.063],f32)*(.72+.5*(alb.mean(2,keepdims=True)/(alb.mean()+1e-4)-.4)); a=a*(1-wear[...,None]*.50)+pale*wear[...,None]*.50; a=a*(1-dirt[...,None]*.80)+np.array([.018,.010,.006],f32)*dirt[...,None]*.80; a*=1-s.crack[...,None]*.85
    ro=np.clip(rou*.72+.10*f*.5+.22*dirt+.10*wear-.02,.26,.92)
    if hasattr(s,'polish'): sl,k=s.polish; k=(k*w[sl])[...,None]; a[sl]=a[sl]*(1-.42*k); ro[sl]=ro[sl]*(1-.42*k[...,0])
    # brass: warm, polished where hands and cloth reach it, brown and a little green where they don't
    tar=np.clip((1-ao)*1.9-.04+.22*f+.10*fine,0,1); br=np.array([.80,.495,.175],f32)*(1+.05*fine[...,None]); br=br*(1-tar[...,None]*.86)+np.array([.085,.060,.026],f32)*tar[...,None]*.86; grn=ss(.55,.95,tar+.25*f2)*.35; br=br*(1-grn[...,None])+np.array([.10,.16,.105],f32)*grn[...,None]; rb=np.clip(.24+.34*tar+.05*f+.04*fine,.17,.85)
    fe=np.array([.115,.100,.090],f32)*(1+.25*f[...,None])*(1+wear[...,None]*1.1); rust=ss(.3,1.4,f2+f*.6); fe=fe*(1-rust[...,None]*.5)+np.array([.105,.040,.016],f32)*rust[...,None]*.5; ri=np.clip(.46+.12*f+.2*rust,.3,.9)
    a=np.where(b[...,None],br,np.where(ir[...,None],fe,a)); ro=np.where(b,rb,np.where(ir,ri,ro)); s.alb=np.clip(a,0,1).astype(f32); s.rough=ro.astype(f32); s.metal=(b|ir).astype(f32); s.N=normals(Hd); s.Hd=Hd
    s.lit=np.zeros(n,f32)
    for (lx,lz,ly,soft) in lamps: o=np.zeros(n,f32); L.lamp(np.ascontiguousarray(G(Hd,.7)),np.ascontiguousarray(s.N),n[1],n[0],P,(lx-s.x0)*P,(s.z1-lz)*P,ly,soft,o); s.lit+=G(o,.8)
    return s

# ---- the parts, with the sizes of door.py ----
Hs=2.04; LW=W/2-.006
def make_leaf():
    # x: 0 at the hinge .. LW at the meeting edge; z from .085
    s=Relief(0,LW,.085,.085+Hs,11); s.block(0,LW,.085,.085+Hs,0,grain=0,cut=.004); st=.062; h=(Hs-.05)/6; F=.0
    def fielded(d):     # panel: a groove, a slope up to the raised field, a small step
        return np.select([d<.004,d<.010,d<.032],[.013-.0*d,.013-(d-.004)/.006*.0035,.0095-.0068*ss(.010,.032,d)],.0) +np.where(d>=.032,0,0)
    for r in range(6):
        z=.10+(r+.5)*h
        for q in(-1,1):
            x=LW/2+q*(LW-2*st)/4; pw=(LW-2*st)/2-.022; ph=h-.076; s.block(x-pw/2-.008,x+pw/2+.008,z-ph/2-.010,z+ph/2+.010,.013,fielded,grain=0); s.block(x-pw*.30,x+pw*.30,z-ph*.32,z+ph*.32,.0185,lambda d:np.where(d<.007,.0055*(1-np.sqrt(np.clip(1-(1-d/.007)**2,0,1))),.0014*np.exp(-((d-.0125)/.0016)**2)),grain=0)
            if r in(0,5) or (r+q)%2==0: s.lotus(x,z,min(pw,ph)*.29,8,.0125)
            else: s.lotus(x,z,min(pw,ph)*.29,12,.0075,sink=.002); s.stud(x,z,.026,.024,1.16)
            for sx in(-1,1):
                for sz in(-1,1): s.leaf(x+sx*pw*.40,z+sz*ph*.41,math.atan2(-sz*.55,-sx),.034,.0075,.0032,sx*sz*.5)
    for x0 in(0,LW-st): s.block(x0,x0+st,.085,.085+Hs,.017,grain=0,cut=.006); xm=x0+st/2; sl,X,Z=s.win(x0+.012,x0+st-.012,.10,.085+Hs-.015); s.H[sl]-=.0016*(np.exp(-((X-xm+.017)/.0013)**2)+np.exp(-((X-xm-.017)/.0013)**2))
    for r in range(7):
        z=.10+r*h; s.block(.005,LW-.005,z-.025,z+.025,.021,grain=1,cut=.0065); sl,X,Z=s.win(.02,LW-.02,z-.02,z+.02); s.H[sl]-=.0014*(np.exp(-((Z-z+.0145)/.0012)**2)+np.exp(-((Z-z-.0145)/.0012)**2))
        for q in range(3): s.stud(LW/2+(q-1)*(LW-st)/2,z,.0135,.0135,1.32)
        for q in(-.5,.5): s.lotus(LW/2+q*(LW-st)/2,z,.0185,8,.0055,sink=.0012)
    # iron straps that carry the leaf, with pointed ends and nails
    for z in(.42,1.78):
        e=LW*.68; sl,X,Z=s.win(0,e+.05,z-.026,z+.026); hw=.0195*np.where(X<e-.05,1,np.where(X<e,1+.32*np.sin((X-e+.05)/.05*math.pi),np.clip(1-(X-e)/.032,0,1))); d=hw-np.abs(Z-z); top=np.maximum(.0235,s.H[sl]*0+.0235); s.put(sl,top-.0025*np.clip(1-d/.0035,0,1)**2,(d>0)&(X>.002),IRON,.3); s.lines[1]|={z-.0195,z+.0195}
        for i in range(5): s.stud(.04+i*(e-.06)/4,z,.0072,.006,1.05,IRON)
    # the plate behind the ring
    s.stud(LW-.054,1.06,.040,.018,1.18,BRASS,3); 
    # hands have opened it for a hundred years
    sl,X,Z=s.win(LW-.2,LW,.80,1.35); s.polish=(sl,np.exp(-(((X-LW+.05)/.07)**2+((Z-1.03)/.16)**2))); return s
def make_jamb():
    # x .525 (the opening, with the overhang of the base) .. .785; front planes: body 0, base .055
    s=Relief(.525,.785,0,2.165,23); fw=.20; X0=W/2; s.block(X0,X0+fw,0,2.165,0,grain=0,cut=.005); xm=X0+fw/2
    # a sunk field with the lotuses on it
    s.block(X0+.036,X0+fw-.038,.215,2.155,.0,lambda d:.006*ss(0,.006,d),grain=0)
    n=13; zs=[.26+(H-.36)*i/(n-1) for i in range(n)]
    for z in zs: s.lotus(xm,z,.0600,8,.0155,sink=.001)
    for a,b in zip(zs[:-1],zs[1:]):
        z=(a+b)/2
        for sx in(-1,1):
            s.stud(xm+sx*.0415-.001,z,.0092,.0090,1.28)
            for sz in(-1,1): s.leaf(xm+sx*.030,z+sz*.006,math.atan2(sz*.030,-sx*.026),.036,.0082,.0046,-sx*sz*.7)
    s.rope(X0+.0165,0,2.165,.0155,.0275,.034); s.block(X0+.0335,X0+.0385,.2,2.165,.006,grain=0,cut=.002)
    s.block(X0+fw-.034,X0+fw,0,2.165,.034,lambda d:np.where(d<.010,.010-np.sqrt(np.clip(.0001-(.010-d)**2,0,1)),.0028*np.exp(-((d-.0165)/.0032)**2)),grain=0); s.pearls(X0+fw-.0405,.21,2.16,.0052,.0068)
    # the foot
    s.block(.525,.775,0,.20,.055,lambda d:np.where(d<.012,.012-np.sqrt(np.clip(.000144-(.012-d)**2,0,1)),.004*ss(.020,.024,d)),grain=1); s.lotus(xm-.0,.10,.070,8,.017,BRASS,sink=.001)
    for sx in(-1,1):
        for sz in(-1,1): s.leaf(xm+sx*.098,.10+sz*.066,math.atan2(-sz*.35,-sx),.045,.010,.004,sx*sz*.55)
    return s
def make_lintel():
    # right half, x 0 (middle) .. .89; z 2.13 .. 2.485. Planes: beam 0, strip .035, cornice .060, top .090
    s=Relief(0,.89,2.125,2.485,37); Lh=W/2+.20; s.block(-.1,Lh+.03,2.14,2.36,0,grain=1,cut=.006); s.block(.196,Lh+.012,2.176,2.352,0,lambda d:.0055*ss(0,.006,d),grain=1)
    s.creeper(.212,.752,H+.145,.030,3.0,skip=((.41,.074),(.615,.074)))
    for x in(.41,.615): s.lotus(x,H+.145,.070,10,.0175,BRASS,sink=.001)
    s.block(-.1,Lh+.025,2.128,2.160,.035,grain=1,cut=.010); 
    # the plate with the seven
    s.block(-.18,.18,H+.0575,H+.2325,.0165,lambda d:np.where(d<.004,.004-np.sqrt(np.clip(.000016-(.004-d)**2,0,1)),np.where(d<.016,-.0012*np.sin((d-.004)/.012*math.pi),.0035)),BRASS,1)
    for x in(.166,): 
        for z in(H+.0715,H+.2185): s.stud(x,z,.0055,.004,1.1)
    s.block(-.1,Lh+.09,2.36,2.43,.060,grain=1,cut=.012)
    n=8
    for i in range(-0,n+1): 
        x=i*(2*Lh+.10)/17
        if x<.86: s.lotus(x,H+.275,.0335,8,.0095,sink=.001)
    for i in range(0,n+1):
        x=(i+.5)*(2*Lh+.10)/17
        if x<.83: s.stud(x,H+.275,.0066,.0065,1.25)
    s.block(-.1,Lh+.13,2.43,2.485,.090,lambda d:np.where(d<.014,.014-np.sqrt(np.clip(.000196-(.014-d)**2,0,1)),.003*np.exp(-((d-.022)/.003)**2)),grain=1); return s
# the plate itself, whole (the beam is mirrored, a number must not be)
def make_plate():
    s=Relief(-.18,.18,H+.0575,H+.2325,53); s.block(-.18,.18,H+.0575,H+.2325,.0165,lambda d:np.where(d<.004,.004-np.sqrt(np.clip(.000016-(.004-d)**2,0,1)),np.where(d<.016,-.0014*np.sin((d-.004)/.012*math.pi),.0038)),BRASS,1)
    for x in(-.166,.166):
        for z in(H+.0715,H+.2185): s.stud(x,z,.0055,.004,1.1)
    a=seven(s); hh,ww=a.shape; j,i=(s.h-hh)//2,(s.w-ww)//2; d=cv2.distanceTransform((a>.5).astype(np.uint8),cv2.DIST_L2,5)/P; up=.0068*np.sqrt(np.clip(1-(1-np.clip(d/.0045,0,1))**2,0,1)); q=s.H[j:j+hh,i:i+ww]; q[a>.5]=(.0127+up)[a>.5]
    # a ring of dots around it
    for k in range(26): t=k/26*2*math.pi; s.stud(.128*math.cos(t),H+.145+.066*math.sin(t),.0026,.0016,1.05)
    s.stains=1; return s
def seven(s):
    # the number, cast in brass, raised on its plate
    from PIL import Image,ImageDraw,ImageFont
    f=[p for p in (os.environ.get('TAMIL',''),'/tmp/ft3/x/usr/share/fonts/truetype/noto/NotoSerifTamil-Bold.ttf','/usr/share/fonts/truetype/freefont/FreeSans.ttf') if os.path.exists(p)]; im=Image.new('L',(1400,900),0); d=ImageDraw.Draw(im); ft=ImageFont.truetype(f[0],620); b=d.textbbox((0,0),'\u0bed',font=ft); d.text((700-(b[0]+b[2])/2,450-(b[1]+b[3])/2),'\u0bed',font=ft,fill=255); a=np.array(im); ys,xs=np.where(a>128); a=a[ys.min()-20:ys.max()+20,xs.min()-20:xs.max()+20]; k=.112*P/a.shape[0]; a=cv2.resize(a,None,fx=k,fy=k,interpolation=cv2.INTER_AREA).astype(f32)/255; return a

# ---- everything else: the sill, plain wood for the sides, flowers and leaves of the garland, clay ----
def make_sill():                                # z 0 .. .07 its front, .07 .. .40 its top, seen as one sheet
    s=Relief(0,.565,0,.40,61); s.block(-.1,.56,0,.07,0,grain=1,cut=.008); s.block(-.1,.56,.07,.40,0,grain=1,cut=.008); sl,X,Z=s.win(0,.5,.07,.40); s.H[sl]-=.004*np.exp(-(X/.30)**2)*np.sin(np.clip((Z-.07)/.33,0,1)*math.pi)
    for i in range(4): s.stud(.09+i*.145,.035,.008,.006,1.2)
    s.block(-.1,.56,.150,.166,.0025,None,BRASS,1,.001); return s
def make_side():                                # a plain board, 17 cm x 2.18 m
    s=Relief(0,.17,0,2.18,71); s.block(0,.17,0,2.18,0,grain=0,cut=.004); return s
def marigold(n=176):
    y,x=np.mgrid[0:n,0:n].astype(f32); x=(x+.5)/n*2-1; y=(y+.5)/n*2-1; r=np.hypot(x,y); h=np.sqrt(np.clip(1-r*r*.96,0,1))*.62; id_=np.zeros((n,n),f32); q=np.random.default_rng(4); N=120
    for i in range(N-1,-1,-1):                  # from the rim to the middle, every petal over the ones before
        t=(i+.5)/N; rr=math.sqrt(t)*.93; a=i*2.39996+q.normal(0,.12); cx,cy=rr*math.cos(a),rr*math.sin(a); ca,sa=math.cos(a),math.sin(a); u=((x-cx)*ca+(y-cy)*sa)/.15; v=(-(x-cx)*sa+(y-cy)*ca)/(.125*(1+.25*q.random())); fr=.12*np.sin(v*9+i)*np.clip(u,0,1); d=u*u+v*v+fr; top=.66*math.sqrt(max(0,1-rr*rr*.9))+.05+.07*np.clip(u,-1,1)-.05*v*v; k=(d<1)&(top>h-.05); h=np.where(k,np.maximum(top,h),h); id_=np.where(k,q.uniform(-1,1)+.5*np.clip(u,-1,1),id_)
    H_=G(h.astype(f32),.6)*n/2; gx=cv2.Sobel(H_,cv2.CV_32F,1,0,ksize=3)/8; gy=cv2.Sobel(H_,cv2.CV_32F,0,1,ksize=3)/8; N_=np.dstack([-gx,-gy,np.ones_like(gx)*1.2]); N_/=np.sqrt((N_**2).sum(2,keepdims=True)); ao=np.zeros((n,n),f32); L.ao(np.ascontiguousarray(H_.astype(f32)),n,n,1.0,18,12,ao); t=np.clip(.5+.28*id_,0,1)[...,None]; c=np.array([.74,.17,.004],f32)*(1-t)+np.array([.95,.40,.015],f32)*t; c=c*(.35+.65*ao[...,None])
    return dict(alb=np.clip(c,0,1).astype(f32),N=N_.astype(f32),ao=ao,rough=np.full((n,n),.82,f32),metal=np.zeros((n,n),f32),lit=np.full((n,n),.0,f32))
def mango(w=96,h=360):                          # one leaf, stalk on top; the mesh follows its outline
    y,x=np.mgrid[0:h,0:w].astype(f32); v=(y+.5)/h; u=(x+.5)/w*2-1; f=noise(h,w,40,4,81); vein=np.exp(-(u/.055)**2); side=np.abs(np.sin((v*17-np.abs(u)*1.7)*math.pi))**14; H_=(-.9*vein+.55*side*(1-vein)+2.4*np.cos(u*1.2))*1.0+.25*noise(h,w,8,2,82); H_=G(H_.astype(f32),.8); gx=cv2.Sobel(H_,cv2.CV_32F,1,0,ksize=3)/8; gy=cv2.Sobel(H_,cv2.CV_32F,0,1,ksize=3)/8; N_=np.dstack([-gx,-gy,np.ones_like(gx)]); N_/=np.sqrt((N_**2).sum(2,keepdims=True)); g=np.array([.040,.115,.018],f32)*(1+.35*f[...,None]); yel=np.clip(vein*.8+.35*side+.5*ss(.86,1.,np.abs(u))+.25*ss(.9,1,v),0,1)[...,None]; c=g*(1-yel)+np.array([.20,.26,.045],f32)*yel
    return dict(alb=np.clip(c,0,1).astype(f32),N=N_.astype(f32),ao=np.full((h,w),.95,f32),rough=np.full((h,w),.42,f32),metal=np.zeros((h,w),f32),lit=np.zeros((h,w),f32))
def swatch(col,rough,metal,n=96,var=.12,seed=1):
    f=noise(n,n,30,4,seed); return dict(alb=np.clip(np.array(col,f32)*(1+var*f[...,None]),0,1).astype(f32),N=np.dstack([np.zeros((n,n),f32)]*2+[np.ones((n,n),f32)]),ao=np.ones((n,n),f32),rough=np.clip(rough+.06*f,.17,.9).astype(f32),metal=np.full((n,n),float(metal),f32),lit=np.zeros((n,n),f32))

A=2048; D=P/2
class Atlas:
    def __init__(s): s.used=np.zeros((A,A),bool); s.alb=np.zeros((A,A,3),f32); s.ao=np.ones((A,A),f32); s.N=np.zeros((A,A,3),f32); s.N[...,2]=1; s.r=np.full((A,A),.8,f32); s.m=np.zeros((A,A),f32); s.lit=np.zeros((A,A),f32); s.at={}
    def put(s,name,q,x,y):
        h,w=q['ao'].shape; p=4; s.at[name]=(x,y,w,h); assert x>=p and y>=p and x+w+p<=A and y+h+p<=A,(name,x,y,w,h); b=lambda a: cv2.copyMakeBorder(a,p,p,p,p,cv2.BORDER_REPLICATE); sl=(slice(y-p,y+h+p),slice(x-p,x+w+p)); assert not s.used[sl].any(),name; s.used[sl]=True; s.alb[sl]=b(q['alb']); s.ao[sl]=b(q['ao']); s.N[sl]=b(q['N']); s.r[sl]=b(q['rough']); s.m[sl]=b(q['metal']); s.lit[sl]=b(q['lit'])
    # metres on a sheet (x from its left, z from its top) -> texture
    def uv(s,name,x,t): X,Y,w,h=s.at[name]; return ((X+x)/A,1-(Y+t)/A)
def half(s):                                    # a part at the size of the final picture
    w,h=int(round((s.x1-s.x0)*D)),int(round((s.z1-s.z0)*D)); r=lambda a: cv2.resize(a,(w,h),interpolation=cv2.INTER_AREA); N=r(s.N); N/=np.sqrt((N**2).sum(2,keepdims=True)); return dict(alb=r(s.alb),ao=r(s.ao),N=N.astype(f32),rough=r(s.rough),metal=(r(s.metal)>.5).astype(f32),lit=np.zeros((h,w),f32),H=r(s.Hd),S=r(s.S))
LAMP=(.93,.105,.32)                             # the clay lamps: beside the door, flame 10 cm high, 32 cm in front of the leaves' middle plane
def light(parts):
    # the right half of the shut door as one height picture: how the frame shades the leaves, and where the lamps reach
    w,h=int(round(.89*D)),int(round(2.485*D)); Hc=np.full((h,w),-.30,f32); Sc=Hc.copy(); Nc=np.zeros((h,w,3),f32); Nc[...,2]=1; where={}
    def lay(nm,x0,z1,off,flip=False):
        q=parts[nm]; a,b,n=q['H']+off,q['S']+off,q['N']; 
        if flip: a,b,n=a[:,::-1],b[:,::-1],n[:,::-1]*np.array([-1,1,1],f32)
        i,j=int(round(x0*D)),int(round((2.485-z1)*D)); hh,ww=a.shape; i0,j0=max(0,-i),max(0,-j); i1,j1=min(ww,w-i),min(hh,h-j); d=(slice(j+j0,j+j1),slice(i+i0,i+i1)); o=(slice(j0,j1),slice(i0,i1)); k=a[o]>Hc[d]; Hc[d]=np.where(k,a[o],Hc[d]); Sc[d]=np.where(k,b[o],Sc[d]); Nc[d]=np.where(k[...,None],n[o],Nc[d]); where[nm]=(d,o,flip,k)
    lay('leaf',.004,.085+Hs,-.0775,True); q=parts['jamb']; m=np.ones_like(q['H'],bool); xs=(np.arange(m.shape[1])+.5)/D+.525; zs=2.165-(np.arange(m.shape[0])+.5)/D; out=((xs[None,:]<.5365)|(xs[None,:]>.7525))&(zs[:,None]>.201); keepH,keepS=q['H'].copy(),q['S'].copy(); q['H'][out]=-9; q['S'][out]=-9; lay('jamb',.525,2.165,0); q['H'],q['S']=keepH,keepS; lay('lintel',0,2.485,.010); q=parts['sill']; f=dict(q); n0=int(round(.07*D)); f['H'],f['S'],f['N'],f['lit'],f['ao']=q['H'][-n0:],q['S'][-n0:],q['N'][-n0:],q['lit'][-n0:].copy(),q['ao'][-n0:].copy(); parts['_s']=f; lay('_s',0,.07,.10); 
    lit=np.zeros((h,w),f32)
    for lx in(LAMP[0],-LAMP[0]): o=np.zeros((h,w),f32); L.lamp(np.ascontiguousarray(G(Hc,.6)),np.ascontiguousarray(Nc),w,h,D,lx*D,(2.485-LAMP[1])*D,LAMP[2]-.085,.014,o); lit+=o
    ao=np.zeros((h,w),f32); L.ao(np.ascontiguousarray(G(np.maximum(Sc,-.12),2)),w,h,D,.20,12,ao); ao=G(ao,2.5)
    for nm,(d,o,flip,k) in where.items():
        q=parts[nm]; a=np.zeros_like(q['lit']); b=np.ones_like(q['ao']); a[o]=np.where(k,lit[d],0); b[o]=np.where(k,ao[d],1)
        if flip: a,b=a[:,::-1],b[:,::-1]
        q['lit']=a; q['ao']=q['ao']*np.clip(b,0,1)**.75
    parts['sill']['lit'][-n0:]=parts['_s']['lit']; parts['sill']['ao'][-n0:]=parts['_s']['ao']; t=parts['sill']['lit'][:-n0]; X=(np.arange(t.shape[1])+.5)/D; Z=.40-(np.arange(t.shape[0])+.5)/D; yy=-.185+(Z-.07)
    for lx in(LAMP[0],-LAMP[0]): dx=lx-X[None,:]; dy=-LAMP[2]-yy[:,None]; dz=LAMP[1]-.07; r2=dx*dx+dy*dy+dz*dz; t+=dz/np.sqrt(r2)/(r2+.02)*.55*(yy[:,None]<.02)
    return parts

class Mesh:
    def __init__(s): s.v=[];s.n=[];s.t=[];s.uv=[];s.i=[]
    def add(s,v,n,t,uv,tri):
        b=len(s.v); s.v+=[tuple(map(float,a)) for a in v]; s.n+=[tuple(map(float,a)) for a in n]; s.t+=[tuple(map(float,a)) for a in t]; s.uv+=[tuple(map(float,a)) for a in uv]; s.i+=[tuple(b+int(k) for k in f) for f in tri]
    # four corners a b c d around; the triangle order is made to face n
    def quad(s,p,n,t,w,uv):
        e1,e2=np.subtract(p[1],p[0]),np.subtract(p[2],p[0]); c=np.cross(e1,e2); f=[(0,1,2),(0,2,3)] if np.dot(c,n)>0 else [(0,2,1),(0,3,2)]; s.add(p,[n]*4,[tuple(t)+(w,)]*4,uv,f)
# front of a carved part. place(x,z,h) -> point in the game (x right, y up, z into the door); mir: the mirrored half
def front(m,at,name,rel,place,mir,xs=None,zs=None,only=None):
    import bpy,bmesh
    S=rel.S; sm=lambda a,x,z: a[np.clip(((rel.z1-z)*P).astype(int),0,rel.h-1),np.clip(((x-rel.x0)*P).astype(int),0,rel.w-1)]
    def lines(q,a,b):
        o={a,b}
        for e in q:
            for d in(-.0045,-.0007,.0007,.0045):
                if a<e+d<b: o.add(e+d)
        o=sorted(o); r=[o[0]]
        for v in o[1:]:
            if v-r[-1]>.0005: r.append(v)
        return np.array(r)
    X0,X1,Z0,Z1=only or (rel.x0,rel.x1,rel.z0,rel.z1); X=lines(rel.lines[0],X0,X1); Z=lines(rel.lines[1],Z0,Z1); gx,gz=np.meshgrid(X,Z); eps=1e-5; hh=sm(S,np.clip(gx,rel.x0+.0004,rel.x1-.0004),np.clip(gz,rel.z0+.0004,rel.z1-.0004)); bm=bmesh.new(); vs=[[bm.verts.new((gx[j,i],gz[j,i],hh[j,i])) for i in range(len(X))] for j in range(len(Z))]
    for j in range(len(Z)-1):
        for i in range(len(X)-1): bm.faces.new((vs[j][i],vs[j][i+1],vs[j+1][i+1],vs[j+1][i]))
    bm.normal_update(); bmesh.ops.dissolve_limit(bm,angle_limit=math.radians(2.5),use_dissolve_boundaries=False,verts=bm.verts[:],edges=bm.edges[:],delimit=set()); bmesh.ops.triangulate(bm,faces=bm.faces[:],quad_method='BEAUTY',ngon_method='BEAUTY'); bm.verts.index_update(); V=[tuple(v.co) for v in bm.verts]; F=[tuple(v.index for v in f.verts) for f in bm.faces]; bm.free(); emit(m,at,name,rel,V,F,place,mir); print('   ',name,'flat',len(V),end=' ')
    # what is carved stands out for real
    Hs_=G(rel.H,1.6)
    for (x0,x1,z0,z1,st) in rel.patches:
        if x0<X0-.02 or x1>X1+.05 or z0<Z0-.02 or z1>Z1+.02: continue
        x0,x1=max(x0,X0),min(x1,X1); nx,nz=max(3,int(round((x1-x0)/st))+1),max(3,int(round((z1-z0)/st))+1); gx,gz=np.meshgrid(np.linspace(x0,x1,nx),np.linspace(z0,z1,nz)); a=sm(Hs_,gx,gz); b=sm(S,gx,gz); up=a-b; V=[(gx[j,i],gz[j,i],a[j,i]) for j in range(nz) for i in range(nx)]; F=[]
        for j in range(nz-1):
            for i in range(nx-1):
                q=(j*nx+i,j*nx+i+1,(j+1)*nx+i+1,(j+1)*nx+i); u=up[j:j+2,i:i+2]
                if u.max()<.0011: continue
                F+=[(q[0],q[1],q[2]),(q[0],q[2],q[3])] if abs(u[0,0]-u[1,1])<abs(u[0,1]-u[1,0]) else [(q[0],q[1],q[3]),(q[1],q[2],q[3])]
        use=sorted({k for f in F for k in f}); ix={k:i for i,k in enumerate(use)}; emit(m,at,name,rel,[V[k] for k in use],[tuple(ix[k] for k in f) for f in F],place,mir)
def emit(m,at,name,rel,V,F,place,mir):
    if not F: return
    v=[place(*q) for q in V]; uv=[at.uv(name,(q[0]-rel.x0)*D,(rel.z1-q[1])*D) for q in V]; a,b,c=[np.array(v[k]) for k in F[0]]; n=(0,0,-1); 
    # which way round: seen from the front. Count over all, single walls stand upright
    s_=sum(np.cross(np.subtract(v[f[1]],v[f[0]]),np.subtract(v[f[2]],v[f[0]]))[2] for f in F); F=[(f[0],f[2],f[1]) for f in F] if s_>0 else F; t=(-1,0,0,1) if mir else (1,0,0,-1); m.add(v,[n]*len(v),[t]*len(v),uv,F)
# a plain wooden face: a along the board (metres of its own), b across
def board(m,at,o,along,across,n,L_,W_,s0=0,t0=0,name='side'):
    o,al,ac=np.array(o,float),np.array(along,float),np.array(across,float); p=[o,o+ac*W_,o+ac*W_+al*L_,o+al*L_]; X,Y,w,h=at.at[name]; f=lambda b,a: at.uv(name,min(w-1,1+(t0+b)*D),min(h-1,1+(s0+a)*D)); uv=[f(0,0),f(W_,0),f(W_,L_),f(0,L_)]; t=ac; B=-al; w_=1 if np.dot(np.cross(n,t),B)>0 else -1; m.quad([tuple(q) for q in p],n,tuple(t),w_,uv)
# a turned thing around the upright axis: profile (radius, height)
def turned(m,at,c,prof,name,n=16,sx=1,flip=False):
    V=[];N=[];T=[];U=[];F=[]; X,Y,w,h=at.at[name]
    for k,(r,y) in enumerate(prof):
        a_=prof[max(0,k-1)]; b_=prof[min(len(prof)-1,k+1)]; dr,dy=b_[0]-a_[0],b_[1]-a_[1]; q=math.hypot(dr,dy)+1e-9
        for i in range(n+1): a=2*math.pi*i/n; ca,sa=math.cos(a),math.sin(a); nr,ny=dy/q,-dr/q; nr,ny=(-nr,-ny) if flip else (nr,ny); V.append((c[0]+ca*r,c[1]+y,c[2]+sa*r)); N.append((ca*nr,ny,sa*nr)); T.append((-sa,0,ca,1)); U.append(at.uv(name,2+(w-4)*i/n,2+(h-4)*k/max(1,len(prof)-1)))
    for k in range(len(prof)-1):
        for i in range(n):
            q=[k*(n+1)+i,k*(n+1)+i+1,(k+1)*(n+1)+i+1,(k+1)*(n+1)+i]; e=np.cross(np.subtract(V[q[1]],V[q[0]]),np.subtract(V[q[2]],V[q[0]])); g=np.add(N[q[0]],N[q[2]]); F+=[(q[0],q[1],q[2]),(q[0],q[2],q[3])] if np.dot(e,g)>0 else [(q[0],q[2],q[1]),(q[0],q[3],q[2])]
    m.add(V,N,T,U,F)
def torus(m,at,c,R,r,name,n=26,k=9):
    V=[];N=[];T=[];U=[];F=[]; X,Y,w,h=at.at[name]
    for i in range(n+1):
        a=2*math.pi*i/n; ca,sa=math.cos(a),math.sin(a)
        for j in range(k+1): b=2*math.pi*j/k; q=R+r*math.cos(b); lean=.10*(R-sa*R); V.append((c[0]+ca*q,c[1]+sa*q,c[2]-r*math.sin(b)-lean)); N.append((ca*math.cos(b),sa*math.cos(b),-math.sin(b))); T.append((-sa,ca,0,1)); U.append(at.uv(name,2+(w-4)*i/n,2+(h-4)*j/k))
    for i in range(n):
        for j in range(k):
            q=[i*(k+1)+j,i*(k+1)+j+1,(i+1)*(k+1)+j+1,(i+1)*(k+1)+j]; e=np.cross(np.subtract(V[q[1]],V[q[0]]),np.subtract(V[q[2]],V[q[0]])); F+=[(q[0],q[1],q[2]),(q[0],q[2],q[3])] if np.dot(e,np.add(N[q[0]],N[q[2]]))>0 else [(q[0],q[2],q[1]),(q[0],q[3],q[2])]
    m.add(V,N,T,U,F)
def flower(m,at,c,r,turn):                      # a marigold: a flattened ball, its picture from the front, again at the back
    V=[];N=[];T=[];U=[];F=[]; n,k=12,4; X,Y,w,h=at.at['gold']
    for sgn in(-1,1):
        b0=len(V)
        for j in range(k+1):
            f=j/k; rr=math.sin(f*math.pi/2); d=math.cos(f*math.pi/2)
            for i in range(n+1 if j else 1): a=2*math.pi*i/n+turn; x,y=rr*math.cos(a),rr*math.sin(a); V.append((c[0]+x*r,c[1]+y*r,c[2]+sgn*d*r*.72)); q=np.array([x*.72,y*.72,sgn*d]); q/=np.linalg.norm(q); N.append(tuple(q)); T.append((1 if sgn<0 else -1,0,0,-1 if sgn<0 else -1)); U.append(at.uv('gold',w*(.5+.47*rr*math.cos(a+turn)),h*(.5-.47*rr*math.sin(a+turn))))
        row=lambda j,i: b0+(0 if j==0 else 1+(j-1)*(n+1)+i)
        for j in range(k):
            for i in range(n):
                for t in ([(row(0,0),row(1,i),row(1,i+1))] if j==0 else [(row(j,i),row(j+1,i),row(j+1,i+1)),(row(j,i),row(j+1,i+1),row(j,i+1))]): e=np.cross(np.subtract(V[t[1]],V[t[0]]),np.subtract(V[t[2]],V[t[0]])); F.append(t if np.dot(e,N[t[1]])>0 else (t[0],t[2],t[1]))
    m.add(V,N,T,U,F)
def leafmesh(m,at,c,ln,wd,yaw,out,sway):        # hangs from c; bends a little away from the door at its tip
    V=[];N=[];T=[];U=[];F=[]; X,Y,w,h=at.at['mango']; n=8; cy,sy=math.cos(yaw),math.sin(yaw)
    for j in range(n+1):
        t=j/n; hw=wd*.5*max(.10,math.sin(math.pi*min(1,t*.96+.03)**.72)**.8)*(1 if t<.98 else .3); y=-ln*t*math.cos(out*t*.5); z=-ln*math.sin(out*t*.6)*t*.6; xo=sway*ln*t*t
        for i in(-1,0,1): x=i*hw; dz=abs(i)*hw*.32; V.append((c[0]+x*cy+xo+dz*sy,c[1]+y,c[2]+z+x*sy-dz*cy)); q=np.array([sy*1.0-i*.30*cy,.15,-cy-i*.30*sy]); q/=np.linalg.norm(q); N.append(tuple(q)); T.append((cy,0,sy,-1)); U.append(at.uv('mango',w*(.5+i*.46*hw/(wd*.5)),h*(.01+.98*t)))
    for j in range(n):
        for i in range(2): q=[j*3+i,j*3+i+1,(j+1)*3+i+1,(j+1)*3+i]; e=np.cross(np.subtract(V[q[1]],V[q[0]]),np.subtract(V[q[2]],V[q[0]])); F+=[(q[0],q[1],q[2]),(q[0],q[2],q[3])] if np.dot(e,N[q[0]])>0 else [(q[0],q[2],q[1]),(q[0],q[3],q[2])]
    m.add(V,N,T,U,F)
def build(out):
    import struct,time; t0=time.time(); R_=dict(leaf=make_leaf(),jamb=make_jamb(),lintel=make_lintel(),plate=make_plate(),sill=make_sill(),side=make_side()); parts={}
    import pickle; pk=DW+'/parts.pkl'
    if os.environ.get('AGAIN') and os.path.exists(pk): R_,parts=pickle.load(open(pk,'rb'))
    else:
        for k,s in R_.items(): finish(s); parts[k]=half(s); print(k,s.H.shape,round(time.time()-t0,1))
        for s in R_.values(): s.alb=s.N=s.lit=s.ao=s.rough=s.metal=s.Hd=s.carve=s.hand=s.crack=None
        pickle.dump((R_,parts),open(pk,'wb'))
    parts['side']['ao']*=.92; light(parts); print('light',round(time.time()-t0,1)); at=Atlas()
    at.put('leaf',parts['leaf'],8,8); at.put('jamb',parts['jamb'],528,8); at.put('lintel',parts['lintel'],784,8); at.put('sill',parts['sill'],784,360); at.put('plate',parts['plate'],784,1130); at.put('side',parts['side'],1624,8); at.put('mango',mango(),784,750); at.put('gold',marigold(),892,750); at.put('brass',swatch((.80,.495,.175),.27,1,96,.10,3),1080,750); at.put('clay',swatch((.36,.125,.050),.80,0,96,.20,5),1188,750); at.put('oil',swatch((.020,.012,.004),.18,0,64,.1,6),1296,750); at.put('cord',swatch((.16,.12,.05),.8,0,32,.2,7),1372,750)
    pl=at.at['plate']; at.lit[pl[1]-4:pl[1]+pl[3]+4,pl[0]-4:pl[0]+pl[2]+4]=.16; sd=at.at['side']; at.lit[sd[1]-4:sd[1]+sd[3]+4,sd[0]-4:sd[0]+sd[2]+4]=np.linspace(.02,.9,sd[3]+8,dtype=f32)[:,None]**2; 
    for nm,v in(('mango',.18),('gold',.20),('brass',.55),('clay',1.8),('oil',2.2),('cord',.16)): X,Y,w,h=at.at[nm]; at.lit[Y-4:Y+h+4,X-4:X+w+4]=v
    col=np.dstack([np.sqrt(np.clip(at.alb,0,1)),at.ao]); g=np.where(at.m>.5,at.r*.5,.5+at.r*.5); nm=np.dstack([at.N[...,0]*.5+.5,-at.N[...,1]*.5+.5,g,np.sqrt(np.clip(at.lit/8,0,1))]); os.makedirs(out,exist_ok=True)
    for n,a in(('door8_c',col),('door8_n',nm)): cv2.imwrite(f'{out}/{n}.png',(np.clip(a,0,1)*255+.5).astype(np.uint8)[...,[2,1,0,3]],[cv2.IMWRITE_PNG_COMPRESSION,9])
    # the mesh: 0 frame, 1 left leaf, 2 right leaf; hinges as in door.py
    M=[Mesh(),Mesh(),Mesh()]; f=M[0]
    for g in(1,-1):
        mir=g<0; j=R_['jamb']; front(f,at,'jamb',j,lambda x,z,h: (g*x,z,-.085-h),mir,only=(.5365,.75,.2003,2.165)); front(f,at,'jamb',j,lambda x,z,h: (g*x,z,-.085-h),mir,only=(.525,.775,0,.1997)); front(f,at,'lintel',R_['lintel'],lambda x,z,h: (g*x,z,-.095-h),mir,only=(0,.7795,2.1285,2.3595)); front(f,at,'lintel',R_['lintel'],lambda x,z,h: (g*x,z,-.095-h),mir,only=(0,.8395,2.3605,2.4295)); front(f,at,'lintel',R_['lintel'],lambda x,z,h: (g*x,z,-.095-h),mir,only=(0,.8795,2.4305,2.485))
        sl=R_['sill']; front(f,at,'sill',sl,lambda x,z,h: (g*x,z,-.185-h),mir,only=(0,.56,0,.0695)); X,Y,w,h=at.at['sill']; uv=[at.uv('sill',x*D,(.40-z)*D) for x,z in((0,.0705),(.56,.0705),(.56,.40),(0,.40))]; f.quad([(0,.07,-.185),(g*.56,.07,-.185),(g*.56,.07,.145),(0,.07,.145)],(0,1,0),(g,0,0),-g,uv)
        b=lambda *a,**k: board(f,at,*a,**k); U=(0,1,0); D_=(0,-1,0); I=(0,0,1)
        b((g*.55,2.13,-.095),D_,I,(-g,0,0),2.10,.17); b((g*.75,2.16,-.118),D_,I,(g,0,0),2.15,.17,.01); b((g*.525,.20,-.14),D_,I,(-g,0,0),.20,.17,1.5); b((g*.775,.20,-.14),D_,I,(g,0,0),.20,.17,1.2); b((g*.525,.20,-.14),(g,0,0),I,(0,1,0),.25,.17,.9)
        b((0,2.128,-.13),(g,0,0),I,(0,-1,0),.7775,.17,.3); b((0,2.36,-.155),(g,0,0),I,(0,-1,0),.84,.065,.1); b((0,2.43,-.185),(g,0,0),I,(0,-1,0),.88,.035,.6,.05); b((g*.7795,2.36,-.13),D_,I,(g,0,0),.232,.17,.4); b((g*.84,2.43,-.155),D_,I,(g,0,0),.07,.17,.8); b((g*.88,2.485,-.185),D_,I,(g,0,0),.055,.17,1.1); b((0,2.485,-.185),(g,0,0),I,(0,1,0),.88,.17,.2); b((g*.56,.07,-.185),D_,I,(g,0,0),.07,.17,1.9)
        lf=R_['leaf']; m=M[1] if g>0 else M[2]; front(m,at,'leaf',lf,lambda x,z,h: (g*x,z,-.0275-h),mir); 
        q=lambda *a,**k: board(m,at,*a,**k); q((0,2.125,-.0275),D_,I,(-g,0,0),2.04,.055,.02,.06); q((g*LW,2.125,-.0275),D_,I,(g,0,0),2.04,.055,.05,.02); q((0,2.125,-.0275),(g,0,0),I,(0,1,0),LW,.055,.7,.1); q((0,.085,-.0275),(g,0,0),I,(0,-1,0),LW,.055,.2,.1); q((0,2.125,.0275),D_,(g,0,0),(0,0,1),2.04,.17,.0); 
        r0=len(m.v); torus(m,at,(g*(LW-.054),1.06-.055,-.0275-.040),.054,.0085,'brass'); m.sway={k:-min(1,max(0,(1.06-.004-m.v[k][1])/.118)) for k in range(r0,len(m.v))}; turned(m,at,(g*(LW-.054),1.06-.012,-.0275-.036),[(.013,-.012),(.014,0),(.013,.012)],'brass',10)
        # the lamp: a clay bowl with a lip, oil in it
        c=(g*LAMP[0],0,-LAMP[2]); turned(f,at,c,[(.026,0),(.034,.004),(.050,.018),(.058,.034),(.056,.040),(.050,.039)],'clay',18); turned(f,at,c,[(.050,.039),(.046,.030),(.020,.026),(.001,.026)],'oil',18,flip=True); turned(f,at,(c[0],.026,c[2]-.040),[(.0045,0),(.0040,.030),(.0025,.040)],'cord',6)
    front(f,at,'plate',R_['plate'],lambda x,z,h: (x,z,-.0965-h),False)
    # the garland for the feast: a cord from pillar to pillar, mango leaves and marigolds
    r=np.random.default_rng(12); pts=[]; nA=5; y0,z0=2.150,-.146; g0=len(f.v)
    for i in range(nA-1):
        a,b=-.70+1.40*i/(nA-1),-.70+1.40*(i+1)/(nA-1)
        for k in range(9): t=k/8; pts.append((a+(b-a)*t,y0-.052*4*t*(1-t),z0-.006*math.sin(t*math.pi)))
    for p,q in zip(pts[:-1],pts[1:]):
        if abs(p[0]-q[0])<1e-6: continue
        d=np.subtract(q,p); board(f,at,(p[0],p[1]+.002,p[2]),tuple(d/np.linalg.norm(d)),(0,-1,0),(0,0,-1),float(np.linalg.norm(d)),.004,.0,.0,'cord')
    n=15
    for i in range(n): x=-.655+1.31*i/(n-1); y=float(np.interp(x,[p[0] for p in pts],[p[1] for p in pts])); leafmesh(f,at,(x,y,z0-.004),.128*r.uniform(.88,1.12),.034*r.uniform(.9,1.1),r.normal(0,.28),r.uniform(.25,.75),r.normal(0,.05))
    for i in range(n-1): x=-.655+1.31*(i+.5)/(n-1); y=float(np.interp(x,[p[0] for p in pts],[p[1] for p in pts])); flower(f,at,(x,y-.008,z0-.014),.0205*r.uniform(.92,1.08),r.uniform(0,6))
    for g in(1,-1):
        for k in range(7): flower(f,at,(g*.70+r.normal(0,.002),y0-.018-k*.036,z0-.014+.001*k),.0225*r.uniform(.93,1.07),r.uniform(0,6))
    # how freely each point moves: the flowers sway, the rings on the leaves rattle when somebody knocks (-)
    f.sway={k:min(1,max(0,(y0+.004-f.v[k][1])/.25)) for k in range(g0,len(f.v))}
    hinge=[(0,0,0),(-W/2+.002,0,.02),(W/2-.002,0,.02)]; o=b'RWD8'; q=lambda a: max(-32767,min(32767,int(round(a*10000)))); e=lambda a: max(-127,min(127,int(round(a*127))))
    for m,hg in zip(M,hinge):
        assert len(m.v)<65535,len(m.v); o+=struct.pack('<fffII',*hg,len(m.v),len(m.i)*3); 
        for k,(v,nn,t,u) in enumerate(zip(m.v,m.n,m.t,m.uv)): o+=struct.pack('<hhhbbbbbbbbHH',q(v[0]),q(v[1]),q(v[2]),*map(e,nn),*map(e,t[:3]),e(t[3]),e(getattr(m,'sway',{}).get(k,0)),int(np.clip(u[0],0,1)*65535),int(np.clip(u[1],0,1)*65535))
        for t in m.i: o+=struct.pack('<HHH',*t)
        print('piece',len(m.v),'points',len(m.i),'triangles')
    open(f'{out}/door8.bytes','wb').write(o); print('SAVED',len(o),round(time.time()-t0,1),'s'); return M
# the floor in front of the door: a kolam of rice flour (one line that walks around the dots), the shade under the door and the
# lamps, the light of the lamps. x -1.5 .. 1.5 m, from 0.2 m behind the door's middle to 2.05 m in front of it
def floor(out):
    w,h=1024,768; k=w/3.0; S=4; im=np.zeros((h*S,w*S),np.uint8); st=.132; cx,cz=0,-1.04; X=lambda x,z:(int((x+1.5)*k*S*16),int((.2-z)*k*S*16)); dots={(i,j) for i in range(-3,4) for j in range(-3,4) if abs(i)+abs(j)<=3}; DR=[(1,0),(0,1),(-1,0),(0,-1)]; r=np.random.default_rng(5)
    for (i,j) in dots:
        c=np.array([i,j],float)
        for q in range(4):
            a,b=np.array(DR[q],float),np.array(DR[(q+1)%4],float); na=(i+DR[q][0],j+DR[q][1]) in dots; nb=(i+DR[(q+1)%4][0],j+DR[(q+1)%4][1]) in dots; ra=.5 if na else .47; rb=.5 if nb else .47; p0,p3=c+a*ra,c+b*rb; ta=(b-a)/math.sqrt(2) if na else b; tb=(b-a)/math.sqrt(2) if nb else -a; g=.30; p1,p2=p0+ta*g,p3-tb*g; t=np.linspace(0,1,26)[:,None]; B=(1-t)**3*p0+3*(1-t)**2*t*p1+3*(1-t)*t*t*p2+t**3*p3
            for u,v in zip(B[:-1],B[1:]): cv2.line(im,X(cx+u[0]*st,cz+u[1]*st),X(cx+v[0]*st,cz+v[1]*st),255,max(1,int(.0092*k*S)),cv2.LINE_AA,4)
        cv2.circle(im,X(cx+i*st,cz+j*st),int(.0078*k*S*16),255,-1,cv2.LINE_AA,4)
    # a small flower at each corner and a double line towards the door
    for sx in(-1,1):
        for (px,pz) in((sx*.40,-.74),(sx*.40,-1.34)):
            for q in range(6): a=q*math.pi/3; p=[(px+math.cos(a+d)*rr,pz+math.sin(a+d)*rr) for d,rr in((0,.010),(-.36,.040),(0,.068),(.36,.040),(0,.010))]; [cv2.line(im,X(*p[z]),X(*p[z+1]),255,max(1,int(.0062*k*S)),cv2.LINE_AA,4) for z in range(4)]
            cv2.circle(im,X(px,pz),int(.007*k*S*16),255,-1,cv2.LINE_AA,4)
    for z in(-.455,-.480): cv2.line(im,X(-.62,z),X(.62,z),255,max(1,int(.0066*k*S)),cv2.LINE_AA,4)
    kol=cv2.resize(im,(w,h),interpolation=cv2.INTER_AREA).astype(f32)/255; f=noise(h,w,9,3,7); f2=noise(h,w,60,3,8); kol=np.clip(kol*(1.02+.20*f+.10*f2),0,1); powder=G(kol,2.2)*np.clip(.22+.22*f,0,1); kol=np.maximum(kol,powder*.7)
    x=(np.arange(w)+.5)/k-1.5; z=.2-(np.arange(h)+.5)/k; xx,zz=np.meshgrid(x,z); dx=np.maximum(np.abs(xx)-.60,0); dz=np.maximum(np.maximum(-.185-zz,zz-.145),0); sh=np.exp(-np.hypot(dx,dz)/.055)*.95; bx=np.maximum(np.maximum(.525-np.abs(xx),np.abs(xx)-.775),0); bz=np.maximum(np.maximum(-.14-zz,zz-.10),0); sh=np.maximum(sh,np.exp(-np.hypot(bx,bz)/.06)); pool=np.zeros((h,w),f32)
    for sx in(-1,1): d=np.hypot(xx-sx*LAMP[0],zz+LAMP[2]); sh=np.maximum(sh,np.clip(1.15-(d/.062)**3,0,1)*.9); hh=LAMP[1]; pool+=(hh+.05)/(d*d+hh*hh)**1.5*.0125*ss(.03,.075,d); 
    e=np.minimum(1,np.minimum(np.minimum(xx+1.5,1.5-xx),np.minimum(zz+2.05,.2-zz))/.18); pool=pool*ss(0,1,e);
    cv2.imwrite(f'{out}/floor8.png',(np.clip(np.dstack([np.sqrt(np.clip(pool/4,0,1)),sh,kol]),0,1)*255+.5).astype(np.uint8),[cv2.IMWRITE_PNG_COMPRESSION,9]); print('floor pool',pool.max())
    # a flame, 1 : 2
    w,h=128,256; x=((np.arange(w)+.5)/w*2-1)[None,:]; y=(1-(np.arange(h)+.5)/h)[:,None]; wd=.60*np.power(np.clip(y/.30,0,1),.55)*np.where(y<.30,1,np.power(np.clip(1-(y-.30)/.66,0,1),.85)); d=np.abs(x)/np.maximum(wd,1e-3); body=np.clip(1-d,0,1)**.8*(y<.97); core=np.clip(1-d*1.55,0,1)**1.0*ss(.06,.22,y)*(1-ss(.45,.80,y)); blue=np.clip(1-d*1.0,0,1)*(1-ss(.05,.20,y)); wick=np.exp(-(x/.05)**2)*(1-ss(.08,.16,y)); c=np.dstack([body*1.0*ss(.02,.16,y)+core*.5+blue*.10,body*.46*ss(.04,.22,y)+core*.62+blue*.22,body*.07+core*.42+blue*.60]); c*=(1-wick*.75)[...,None]; a=c.max(2); cv2.imwrite(f'{out}/flame8.png',(np.clip(np.dstack([c[...,2],c[...,1],c[...,0],a]),0,1)*255+.5).astype(np.uint8))
if __name__=='__main__' and sys.argv[1]=='build': floor(sys.argv[2]); build(sys.argv[2])
if __name__=='__main__' and sys.argv[1]=='floor': floor(sys.argv[2])

if __name__=='__main__' and sys.argv[1]=='look':
    import time; t=time.time(); lm=((-.40,.17,.30,.016),(1.5,.17,.30,.016))
    for nm,mk,lp in (('plate',make_plate,((-.93,.15,.30,.02),(.93,.15,.30,.02))),('leaf',make_leaf,((-.36,.16,.34,.02),(1.45,.16,.34,.02))),('jamb',make_jamb,((.98,.15,.30,.02),(-.95,.15,.34,.02))),('lintel',make_lintel,((.98,.15,.30,.02),(-.95,.15,.34,.02)))):
        s=finish(mk(),lp); print(nm,s.H.shape,round(time.time()-t,1),'s; albedo',(s.alb.reshape(-1,3).mean(0)**(1/2.2)*255).astype(int),'ao',s.ao.mean())
        key=np.array([-.45,-.62,.64],f32); key/=np.linalg.norm(key); nl=np.clip(s.N@key,0,1); v=np.array([0,0,1],f32); hv=(key+v)/np.linalg.norm(key+v); sp=np.clip(s.N@hv,0,1)**(2/np.clip(s.rough,.2,1)**4)*(.04+.6*s.metal)/np.clip(s.rough,.2,1)**2*.35
        amb=np.array([.30,.33,.40],f32); c=s.alb*(1-.6*s.metal[...,None])*(amb*s.ao[...,None]*1.0+nl[...,None]*np.array([.95,.90,.84],f32)*.9*np.minimum(1,s.ao[...,None]*1.6))+ (sp*nl*s.ao)[...,None]*np.where(s.metal[...,None]>0,s.alb*2.2,.8)+s.metal[...,None]*s.alb*s.ao[...,None]*.35
        cv2.imwrite(f'{DW}/out/{nm}_day.jpg',(np.clip(c*1.5,0,1)**(1/2.2)*255)[...,::-1],[1,92]); c2=s.alb*(amb*.10*s.ao[...,None]+s.lit[...,None]*np.array([1,.50,.18],f32)*.42)+(s.metal*s.lit)[...,None]*s.alb*.5; cv2.imwrite(f'{DW}/out/{nm}_lamp.jpg',(np.clip(c2*1.6,0,1)**(1/2.2)*255)[...,::-1],[1,92])
