# Finds a face in a picture (478 points, MediaPipe face landmarker, Apache 2.0) and works out where those points sit on each
# fighter's head. The game does the same on the phone (FaceScan.cs, Fighter.cs); this file made and checked the numbers.
#   python3 facefit.py            writes unity/Assets/Resources/Fighters/fc_<id>.bytes and faces.bytes
import struct, numpy as np, cv2, os, sys
from scipy.ndimage import gaussian_filter as G
from PIL import Image
from ai_edge_litert.interpreter import Interpreter
D=os.environ.get('MP','/tmp/rb/mp/f/')
class Rd:
    def __init__(s,b): s.b=b; s.n=0
    def u8(s): v=s.b[s.n]; s.n+=1; return v
    def a(s,dt,c): v=np.frombuffer(s.b,dt,c,s.n); s.n+=v.nbytes; return v
    def s_(s): l=s.u8(); v=s.b[s.n:s.n+l].decode(); s.n+=l; return v
def fighter(path):
    r=Rd(open(path,'rb').read()); assert r.s_()=='RWF1'; nb=r.u8(); bones=[]
    for i in range(nb): n=r.s_(); p=r.u8(); v=r.a('<f4',7); bones.append((n,p,v[:3].copy(),v[3:].copy()))
    n=int(r.a('<i4',1)[0]); P=r.a('<f4',n*3).reshape(-1,3).copy(); N=(r.a('u1',n*3).reshape(-1,3).astype(np.float32)-128)/127; U=r.a('<f4',n*2).reshape(-1,2).copy(); W=r.a('u1',n*8).reshape(-1,4,2).copy(); sub={}
    for k in range(r.u8()): m=r.s_(); c=int(r.a('<i4',1)[0]); sub[m]=r.a('<u2',c).reshape(-1,3).astype(int).copy()
    sh={}
    for k in range(r.u8()): m=r.s_(); c=int(r.a('<i4',1)[0]); q=np.frombuffer(r.b,np.dtype([('i','<u2'),('d','<i2',3)]),c,r.n); r.n+=c*8; sh[m]=(q['i'].astype(int),q['d'].astype(np.float32)/2e5)
    return dict(bones=bones,P=P,N=N,U=U,W=W,sub=sub,shapes=sh)
_det=_lm=None
def _it(f): i=Interpreter(D+f,num_threads=2); i.allocate_tensors(); return i
def anchors():
    a=[]
    for s,k in ((8,2),(16,6)):
        g=128//s
        for y in range(g):
            for x in range(g): a+=[((x+.5)/g,(y+.5)/g)]*k
    return np.array(a,np.float32)
def detect(img):                       # RGB uint8 -> best face: box centre, size, roll (in pixels)
    global _det
    if _det is None: _det=_it('face_detector.tflite')
    h,w=img.shape[:2]; s=max(h,w); sq=np.zeros((s,s,3),np.uint8); oy,ox=(s-h)//2,(s-w)//2; sq[oy:oy+h,ox:ox+w]=img; x=cv2.resize(sq,(128,128),interpolation=cv2.INTER_AREA).astype(np.float32)/127.5-1
    _det.set_tensor(_det.get_input_details()[0]['index'],x[None]); _det.invoke(); o=_det.get_output_details(); r=[_det.get_tensor(q['index'])[0] for q in o]; reg=r[0] if r[0].shape[1]==16 else r[1]; cl=r[1] if r[0].shape[1]==16 else r[0]; sc=1/(1+np.exp(-np.clip(cl[:,0],-50,50))); k=int(sc.argmax()); A=anchors()[k]
    c=reg[k]/128; cx,cy=c[0]+A[0],c[1]+A[1]; bw,bh=c[2],c[3]; kp=(c[4:].reshape(6,2)+A)*s-np.array([ox,oy]); return sc[k],np.array([cx*s-ox,cy*s-oy]),np.array([bw,bh])*s,kp
def landmarks(img,c=None,size=None,roll=0,again=True):      # -> (478,3) pixels, score
    global _lm
    if _lm is None: _lm=_it('face_landmarks_detector.tflite')
    if c is None:
        sc,c,b,kp=detect(img)
        if sc<.4: return None,sc
        d=kp[1]-kp[0]; roll=np.arctan2(d[1],d[0]); size=max(b)*1.5
    ca,sa=np.cos(roll),np.sin(roll); k=size/256; M=np.array([[ca*k,-sa*k,c[0]-(ca*k-sa*k)*128],[sa*k,ca*k,c[1]-(sa*k+ca*k)*128]],np.float32); crop=cv2.warpAffine(img,M,(256,256),flags=cv2.INTER_LINEAR|cv2.WARP_INVERSE_MAP,borderMode=cv2.BORDER_REPLICATE)
    _lm.set_tensor(_lm.get_input_details()[0]['index'],crop[None].astype(np.float32)/255); _lm.invoke(); o={q['shape'][-1]:_lm.get_tensor(q['index']).ravel() for q in _lm.get_output_details() if q['shape'][-1]>1}; P=o[1434].reshape(478,3); sc=max(float(_lm.get_tensor(q['index']).ravel()[0]) for q in _lm.get_output_details() if q['shape'][-1]==1)
    L=np.empty_like(P); L[:,0]=M[0,0]*P[:,0]+M[0,1]*P[:,1]+M[0,2]; L[:,1]=M[1,0]*P[:,0]+M[1,1]*P[:,1]+M[1,2]; L[:,2]=P[:,2]*k
    if again:                          # once more, centred on what was found
        e=L[263,:2]-L[33,:2]; r2=np.arctan2(e[1],e[0]); lo,hi=L[:468,:2].min(0),L[:468,:2].max(0); return landmarks(img,(lo+hi)/2,max(hi-lo)*1.5,r2,False)
    return L,sc
def canon():
    v=[];f=[]
    for l in open('/tmp/rb/mp/canon.obj'):
        t=l.split()
        if t and t[0]=='v': v.append([float(q) for q in t[1:4]])
        if t and t[0]=='f': f.append([int(q.split('/')[0])-1 for q in t[1:4]])
    return np.array(v,np.float32),np.array(f)
def raster(pts,z,tri,attr,size):       # pts px (x,y), nearest (largest z) wins; returns attr picture, mask, triangle ids
    H,W=size; out=np.zeros((H,W,attr.shape[1]),np.float32); zb=np.full((H,W),-1e9,np.float32); ids=np.full((H,W),-1,int)
    for t,(a,b,c) in enumerate(tri):
        A,B,C=pts[a],pts[b],pts[c]; x0,y0=np.floor(np.minimum(np.minimum(A,B),C)).astype(int); x1,y1=np.ceil(np.maximum(np.maximum(A,B),C)).astype(int); x0,y0=max(x0,0),max(y0,0); x1,y1=min(x1,W-1),min(y1,H-1)
        if x1<x0 or y1<y0: continue
        d=(B[0]-A[0])*(C[1]-A[1])-(B[1]-A[1])*(C[0]-A[0])
        if abs(d)<1e-9: continue
        y,x=np.mgrid[y0:y1+1,x0:x1+1]; x=x+.5; y=y+.5; w1=((x-A[0])*(C[1]-A[1])-(y-A[1])*(C[0]-A[0]))/d; w2=((B[0]-A[0])*(y-A[1])-(B[1]-A[1])*(x-A[0]))/d; w0=1-w1-w2; m=(w0>=-1e-4)&(w1>=-1e-4)&(w2>=-1e-4); Z=w0*z[a]+w1*z[b]+w2*z[c]; s=zb[y0:y1+1,x0:x1+1]; m&=Z>s
        if not m.any(): continue
        s[m]=Z[m]; ids[y0:y1+1,x0:x1+1][m]=t; o=out[y0:y1+1,x0:x1+1]; o[m]=(w0[...,None]*attr[a]+w1[...,None]*attr[b]+w2[...,None]*attr[c])[m]
    return out,ids>=0,ids
def head(F,tex,S=768,half=.155,light=True,yaw=0):    # straight picture of a fighter's head (no perspective)
    T=F['sub']['head']; hb=[i for i,b in enumerate(F['bones']) if b[0]=='Head'][0]; P=F['P'].copy(); v=np.unique(T); eye=P[v][:,1].max(); cy=eye-.135; ca,sa=np.cos(yaw),np.sin(yaw); X=P[:,0]*ca+P[:,2]*sa; Z=-P[:,0]*sa+P[:,2]*ca
    px=np.stack([(-X/half*.5+.5)*S,(.5-(P[:,1]-cy)/half*.5)*S],1); n=F['N']; at=np.concatenate([F['U'],n],1); o,m,ids=raster(px,Z,T,at,(S,S)); h,w=tex.shape[:2]; uv=o[...,:2]; c=cv2.remap(tex,(uv[...,0]*w-.5).astype(np.float32),((1-uv[...,1])*h-.5).astype(np.float32),cv2.INTER_LINEAR).astype(np.float32)
    if light: nn=o[...,2:]/np.maximum(1e-6,np.linalg.norm(o[...,2:],axis=2,keepdims=True)); l=np.array([.25,.45,.86]); c*=(.55+.5*np.clip(nn@l,0,1))[...,None]
    im=np.where(m[...,None],c,(150,152,156)); return np.clip(im,0,255).astype(np.uint8),dict(S=S,half=half,cy=cy,px=px,Z=Z,ids=ids,T=T)
CV,CF=canon()
def rings():
    from collections import defaultdict
    e=defaultdict(int)
    for a,b,c in CF:
        for p,q in ((a,b),(b,c),(c,a)): e[(min(p,q),max(p,q))]+=1
    bd={v for k,n in e.items() if n==1 for v in k}; nb=defaultdict(set)
    for (a,b) in e: nb[a].add(b); nb[b].add(a)
    r=np.full(468,9); cur=set(bd); k=0
    while cur:
        for v in cur: r[v]=min(r[v],k)
        cur={w for v in cur for w in nb[v] if r[w]>k+1}; k+=1
    return r
RING=rings()
MIR=np.array([int((((CV-np.array([-v[0],v[1],v[2]]))**2).sum(1)).argmin()) for v in CV])      # the same place on the other half of the face
FACE_UV=(200,60,824,640)
def prep(F,tex):                       # where every face point sits on this fighter: texture place and 3D place
    im,I=head(F,tex); L,sc=landmarks(im); px,Z,T=I['px'],I['Z'],I['T']; U=F['U']; uvp=np.stack([U[:,0]*1024,(1-U[:,1])*1024],1); c=uvp[T].mean(1); ok=(c[:,0]>FACE_UV[0])&(c[:,1]>FACE_UV[1])&(c[:,0]<FACE_UV[2])&(c[:,1]<FACE_UV[3]); TT=T[ok]; A,B,C=px[TT[:,0]],px[TT[:,1]],px[TT[:,2]]; d=(B[:,0]-A[:,0])*(C[:,1]-A[:,1])-(B[:,1]-A[:,1])*(C[:,0]-A[:,0]); nz=((F['N'][TT]).mean(1))[:,2]
    uv=np.zeros((468,2)); X=np.zeros((468,3)); miss=0
    for i in range(468):
        x,y=L[i,:2]; w1=((x-A[:,0])*(C[:,1]-A[:,1])-(y-A[:,1])*(C[:,0]-A[:,0]))/np.where(abs(d)<1e-9,1e-9,d); w2=((B[:,0]-A[:,0])*(y-A[:,1])-(B[:,1]-A[:,1])*(x-A[:,0]))/np.where(abs(d)<1e-9,1e-9,d); w0=1-w1-w2; m=(w0>=-.02)&(w1>=-.02)&(w2>=-.02)&(nz>.05); z=w0*Z[TT[:,0]]+w1*Z[TT[:,1]]+w2*Z[TT[:,2]]
        if m.any(): k=np.where(m)[0][z[m].argmax()]; W=np.array([w0[k],w1[k],w2[k]]); uv[i]=W@U[TT[k]]; X[i]=W@F['P'][TT[k]]
        else: miss+=1; vs=np.unique(TT); vs=vs[F['N'][vs][:,2]>.05]; k=vs[((px[vs]-L[i,:2])**2).sum(1).argmin()]; uv[i]=U[k]; X[i]=F['P'][k]
    return dict(L=L,uv=uv,X=X,miss=miss,info=I)
STABLE=[33,133,362,263,168,6,1,61,291,152,234,454,10,199,205,425]
def warp(photo,L,uv,S=1024):           # the photo laid out as the head's texture
    pts=np.stack([uv[:,0]*S,(1-uv[:,1])*S],1); al=np.array([0,.45,.85,1])[np.minimum(RING,3)]; at=np.concatenate([L[:468,:2],al[:,None]],1).astype(np.float32); o,m,_=raster(pts,np.zeros(468),CF,at,(S,S)); W=cv2.remap(photo,o[...,0]-.5,o[...,1]-.5,cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE).astype(np.float32); return W,np.where(m,o[...,2],0)
def nblur(i,m,s): d=G(m,s)+1e-4; return np.stack([G(i[...,k]*m,s) for k in range(i.shape[2])],2)/d[...,None]
CHEEK=[50,101,118,205,280,330,347,425,4,5,195,151,9,108,337]
def bake(tex,skin,photo,L,uv,k=.8):
    S=tex.shape[0]; W,M=warp(photo,L,uv,S); A=tex.astype(np.float32); p=np.stack([uv[CHEEK,0]*S,(1-uv[CHEEK,1])*S],1).astype(int).clip(0,S-1); g=lambda I:np.median(np.stack([G(I[...,c],3)[p[:,1],p[:,0]] for c in range(3)],1),0); cp,ca=g(W),g(A); ratio=np.clip(cp/ca,.35,1.9)
    A2=A*(1+(ratio-1)*skin[...,None]); m=(M>.2).astype(np.float32); s=S*.055; bw=nblur(W,m,s); ba=nblur(A2,m,s); lw,la=bw@[.299,.587,.114],ba@[.299,.587,.114]; q=(np.clip(la/np.maximum(8,lw),.5,2.2)**k)[...,None]; hue=np.clip((ba/np.maximum(8,bw))/np.maximum(.01,(la/np.maximum(8,lw))[...,None]),.75,1.33)**.5; W2=W*q*hue
    a=M*M*(3-2*M); return np.clip(A2*(1-a[...,None])+W2*a[...,None],0,255).astype(np.uint8),ratio,W
def morph(F,R,Lp,k=.9,kz=.6):          # the head bent to this person's proportions
    I=R['info']; S,half=I['S'],I['half']; a,b=R['L'][:468],Lp[:468]; ia,ib=a[STABLE][:,:2],b[STABLE][:,:2]; ma,mb=ia.mean(0),ib.mean(0); u,v=ib-mb,ia-ma; den=(u**2).sum(); c=(u*v).sum()/den; s=(u[:,0]*v[:,1]-u[:,1]*v[:,0]).sum()/den; b2=np.stack([c*(b[:,0]-mb[0])-s*(b[:,1]-mb[1])+ma[0],s*(b[:,0]-mb[0])+c*(b[:,1]-mb[1])+ma[1]],1); zs=np.hypot(c,s); dz=-((b[:,2]-b[STABLE,2].mean())*zs-(a[:,2]-a[STABLE,2].mean())); u2=2*half/S; D=np.stack([-(b2[:,0]-a[:,0])*u2*k,-(b2[:,1]-a[:,1])*u2*k,dz*u2*kz],1); D=np.clip(D,-.022,.022)
    P=F['P'].copy(); vs=np.unique(F['sub']['head']); names=[q[0] for q in F['bones']]; dom=np.array([names[j] for j in F['W'][vs][:,0,0]]); d2=((P[vs][:,None]-R['X'][None])**2).sum(2); w=np.exp(-d2/(2*.010**2)); far=np.exp(-np.maximum(0,np.sqrt(d2.min(1))-.006)**2/(2*.018**2)); dv=(w@D)/(w.sum(1)[:,None]+1e-9); near=d2.argmin(1); dv=np.where((w.sum(1)>1e-6)[:,None],dv,D[near]); dv*=far[:,None]
    for nm,ring in (('REye',[33,133,159,145]),('LEye',[362,263,386,374])): m=dom==nm; dv[m]=D[ring].mean(0)
    for nm in ('MJaw','MTongue'): m=(dom==nm)&(P[vs][:,2]<R['X'][13][2]-.004); dv[m]=D[[13,14]].mean(0)
    P[vs]+=dv; return P,D

def write(out,tex,res):
    s=lambda t: bytes([len(t)])+t.encode(); open(res+'faces.bytes','wb').write(s('RWC1')+struct.pack('<i',CF.size)+CF.astype('<u2').tobytes()+np.minimum(RING,3).astype('u1').tobytes()+MIR.astype('<u2').tobytes())
    for id in ['seven','kabir','arjun','vix','meera','ghost','major']:
        F=fighter(f'{out}ft_{id}.bytes'); t=np.asarray(Image.open(f'{tex}{id}_head_c.jpg').resize((1024,1024),Image.LANCZOS))
        try: R=prep(F,t)
        except Exception as e: print(id,'no face',e); continue
        if R['L'] is None: print(id,'no face'); continue
        # soft colour of the fighter's own skin around every point (the game matches the photo's light to it)
        A=t.astype(np.float32); m=np.zeros((1024,1024),np.float32); pts=np.stack([R['uv'][:,0]*1024,(1-R['uv'][:,1])*1024],1); _,mk,_=raster(pts,np.zeros(468),CF,np.zeros((468,1),np.float32),(1024,1024)); ba=nblur(A,mk.astype(np.float32),56); q=pts.astype(int).clip(0,1023); col=ba[q[:,1],q[:,0]]
        I=R['info']; S,half=I['S'],I['half']; L=R['L'][:468]; X=np.stack([-(L[:,0]/S-.5)*2*half,(.5-L[:,1]/S)*2*half+I['cy'],-L[:,2]/S*2*half],1)      # the front view in metres, Unity axes
        open(res+f'fc_{id}.bytes','wb').write(s('RWC1')+R['uv'].astype('<f4').tobytes()+R['X'].astype('<f4').tobytes()+X.astype('<f4').tobytes()+np.clip(col+.5,0,255).astype('u1').tobytes()); print(id,'missed',R['miss'],'colour',col.mean(0).round())
if __name__=='__main__':
    h=os.path.dirname(os.path.abspath(__file__)); write('/tmp/rb/out/','/tmp/rb/tex/',h+'/../../unity/Assets/Resources/Fighters/')
