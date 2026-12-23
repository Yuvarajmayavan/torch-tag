# Writes what the phone loads: street.bytes (shapes, glows, light for people), street_t.bytes / street_r.bytes (pictures and relief, ASTC),
# street_l.bytes / street_d.bytes (light map and the way the light comes from), world.bytes, sky.   python3 export.py <Resources/Street>  (after bake.py)
import sys,os,struct,io,contextlib,time,math
import numpy as np, cv2
OUT=sys.argv[1]; WHAT=sys.argv[2] if len(sys.argv)>2 else 'all'; sys.argv=['bake.py','64','0']
import kit
with contextlib.redirect_stdout(io.StringIO()):
    import bake
from bake import F,K,ST,PH,TILE,SRC,ctr,area
import scene,world,astc_encoder as ae
t0=time.time(); say=lambda *a:print('%5.0f s'%(time.time()-t0),*a,flush=True)
Z=np.load(ST+'baked.npz'); sel=Z['sel']; UV=Z['uv']; cnt=Z['n']; SIZE=int(Z['size']); st=np.concatenate([[0],np.cumsum(cnt)])
def astc(img,b,q=ae.ASTCQualityPreset.MEDIUM if hasattr(ae.ASTCQualityPreset,'MEDIUM') else 60,mips=True,normal=False):       # img h,w,4 uint8 -> the bytes of every size, biggest first
    out=[]; sizes=[]
    cfg=ae.ASTCConfig(ae.ASTCProfile.LDR,b,b,1,q); ctx=ae.ASTCContext(cfg,2); sw=ae.ASTCSwizzle.from_str('RGBA') if hasattr(ae.ASTCSwizzle,'from_str') else ae.ASTCSwizzle()
    while True:
        h,w=img.shape[:2]; im=ae.ASTCImage(ae.ASTCType.U8,w,h,1,np.ascontiguousarray(img).tobytes()); d=ctx.compress(im,sw); assert len(d)==((w+b-1)//b)*((h+b-1)//b)*16,(len(d),w,h); out.append(d)
        if not mips or (w==1 and h==1): break
        img=cv2.resize(img,(max(1,w//2),max(1,h//2)),interpolation=cv2.INTER_AREA)
        if img.ndim==2: img=img[...,None]
    return b''.join(out),len(out)
def rgba(a,al=255): return np.dstack([a[...,::-1],np.full(a.shape[:2],al,np.uint8)]) if a.shape[2]==3 else a[...,[2,1,0,3]]
flip=lambda a:a[::-1]          # row 0 is the lowest one for OpenGL
used=sorted({F[i][3] for i in sel}); RE={l:i for i,l in enumerate(used)}; NAMES=[TILE[l] for l in used]; say(len(used),'layers',NAMES)
GLOSS={'asphalt':.35,'oxide':.95,'terrazzo':.75,'plain':.55,'wood':.6,'wood2':.45,'iron':.5,'green':.5,'floor2':.25,'mud':.12,'brick':.2,'tiles':.4,'sign0':.45,'sign1':.35,'sign2':.45}
def pictures():
    C=io.BytesIO(); R=io.BytesIO(); nm=0
    for n in NAMES:
        a=cv2.imread(scene.image(n)); a=cv2.resize(a,(1024,1024),interpolation=cv2.INTER_AREA) if a.shape[0]!=1024 else a
        if n not in SRC and n[:4] not in('sign','atla'): pass
        d,nm=astc(flip(rgba(a)),6); C.write(d)
        def one(*f):
            for q in f:
                if q and os.path.exists(q): return cv2.imread(q)
        if n in SRC: p=PH+SRC[n]+'/'; nr=one(p+'nor_gl.jpg',p+'nor_gl.png'); rf=one(p+'rough.jpg',p+'rough.png',p+'arm.jpg'); arm=not os.path.exists(p+'rough.jpg') and not os.path.exists(p+'rough.png')
        else: nr=one(ST+n+'_n.png'); rf=one(ST+n+'_r.png'); arm=False
        nr=cv2.resize(nr,(512,512),interpolation=cv2.INTER_AREA) if nr is not None else np.full((512,512,3),(255,128,128),np.uint8); g=cv2.resize(rf,(512,512),interpolation=cv2.INTER_AREA)[...,1] if rf is not None else np.full((512,512),150,np.uint8)
        q=np.dstack([nr[...,2],nr[...,1],g,np.full((512,512),255,np.uint8)]); d,_=astc(flip(q),6); R.write(d); say(n,'relief' if nr is not None else '')
    for f,b,s in(('street_t',C,1024),('street_r',R,512)):
        with open(OUT+'/'+f+'.bytes','wb') as o: o.write(struct.pack('<4i',s,len(NAMES),6,int(math.log2(s))+1)); o.write(b.getvalue())
        say(f,os.path.getsize(OUT+'/'+f+'.bytes')//1024,'KB')
def light():
    k=cv2.imread(ST+'decals.png',-1); d,m=astc(flip(rgba(k)),6); open(OUT+'/street_k.bytes','wb').write(struct.pack('<4i',1024,1,6,m)+d)
    L=np.fromfile(ST+'lm.raw',np.uint8).reshape(SIZE,SIZE,3); D=np.fromfile(ST+'ld.raw',np.uint8).reshape(SIZE,SIZE,4)
    own=np.full((SIZE,SIZE),-1,np.int32)
    for k in range(len(sel)): cv2.fillConvexPoly(own,np.round(UV[st[k]:st[k+1]]*256).astype(np.int32),k,cv2.LINE_8,8)
    own.tofile(ST+'own.raw'); import subprocess; say(subprocess.run([ST+'dots',str(SIZE),ST+'lm.raw',ST+'own.raw',ST+'lm2.raw'],capture_output=True,text=True).stdout.strip()); L=np.fromfile(ST+'lm2.raw',np.uint8).reshape(SIZE,SIZE,3)
    d,_=astc(np.dstack([L,np.full(L.shape[:2],255,np.uint8)]),5,mips=False); open(OUT+'/street_l.bytes','wb').write(struct.pack('<4i',SIZE,1,5,1)+d); say('light map',len(d)//1024,'KB')
    d,_=astc(D,6,mips=False); open(OUT+'/street_d.bytes','wb').write(struct.pack('<4i',SIZE,1,6,1)+d); say('directions',len(d)//1024,'KB')
    s=cv2.imread(ST+'sky.jpg'); d,m=astc(flip(rgba(s)),6,mips=False); open(OUT+'/street_s.bytes','wb').write(struct.pack('<4i',s.shape[1],s.shape[0],6,1)+d); say('sky',len(d)//1024,'KB')
# a picture can repeat sixteen times on one face: longer faces are cut (corner = place, normal, picture place, light place)
def pieces(A):
    for ax in(6,7):
        if A[:,ax].max()-math.floor(A[:,ax].min())>15.9:
            c=math.floor(A[:,ax].min())+15.; out=[]
            for sg in(1,-1):
                q=[]; d=(A[:,ax]-c)*sg
                for i in range(len(A)):
                    j=(i+1)%len(A)
                    if d[i]<=0: q.append(A[i])
                    if (d[i]<0)!=(d[j]<0) and abs(d[i]-d[j])>1e-9 and d[i]!=0 and d[j]!=0: t=d[i]/(d[i]-d[j]); q.append(A[i]+(A[j]-A[i])*t)
                if len(q)>2: out+=pieces(np.array(q))
            return out
    return [A]
def shapes():
    VT=np.dtype([('p','<f4',3),('n','i1',4),('t','i1',4),('c','u1',4),('u','<u2',4),('l','<u2',2)]); groups={}
    for k,i in enumerate(sel):
        t=F[i][7]; x,y,z=ctr[i]
        if t[:4]=='leaf': g=t
        elif x<-25.4 or x>25.4 or z<-12.9 or z>15.4: g='far%d%d'%(x>0,z>1)
        else: g='near%d%d'%(min(4,int((x+25.4)/10.16)),0 if z<-4.9 else 1 if z<4.9 else 2)
        groups.setdefault(g,[]).append(k)
    hinge={}; 
    for d in K.doors: hinge[d['leaf'][0]]=d['hinge'][0]; hinge[d['leaf'][1]]=d['hinge'][1]
    b=io.BytesIO(); w=lambda f,*a:b.write(struct.pack('<'+f,*a)); s_=lambda s:(w('B',len(s)),b.write(s.encode())); s_('SDS1'); parts=[]; tv=tt=0; wide=0
    for g in sorted(groups):
        ks=groups[g]; ks.sort(key=lambda k:-area[sel[k]]); piv=np.array(hinge.get(g,(0,0,0)),float); cur=[]; 
        chunks=[]; vs=[]; ix=[]; nv=0
        for k in ks:
            P,N,U,l,ti,e,_,_=F[sel[k]]
            for A in pieces(np.column_stack([np.array(P,float),np.array(N,float),np.array(U,float),(UV[st[k]:st[k+1]]+.5)/SIZE])):
                n=len(A); u=A[:,6:8]; u=u-np.floor(u.min(0)); wide=max(wide,u.max()); p=A[:,:3]; nn=A[:,3:6]; e1=p[1]-p[0]; e2=p[2]-p[0]; d1=u[1]-u[0]; d2=u[2]-u[0]; r=d1[0]*d2[1]-d2[0]*d1[1]
                if abs(r)>1e-12: T=(e1*d2[1]-e2*d1[1])/r; B=(e2*d1[0]-e1*d2[0])/r
                else: T=e1; B=e2
                T=T/max(1e-12,np.linalg.norm(T))
                if nv+n>64000: chunks.append((np.concatenate(vs),np.array(ix,np.uint16))); vs=[];ix=[];nv=0
                v=np.zeros(n,VT); v['p']=p-piv
                for q in range(n): m=nn[q]/max(1e-9,np.linalg.norm(nn[q])); t=T-m*np.dot(T,m); t/=max(1e-9,np.linalg.norm(t)); sg=1 if np.dot(np.cross(m,t),B)>0 else -1; v['n'][q]=[*np.round(m*127),0]; v['t'][q]=[*np.round(t*127),127*sg]
                name=TILE[l]; tc=np.clip(np.array(ti),0,2)/2; v['c']=[*np.round(tc*255),255 if e else 0]; gl=GLOSS.get(name,.3); v['u']=np.column_stack([np.minimum(65535,np.round(u*4096)),np.full(n,RE[l]*257),np.full(n,int(gl*65535))]); v['l']=np.round(A[:,8:10]*65535)
                vs.append(v); ix+= [a for j in range(1,n-1) for a in(nv,nv+j,nv+j+1)]; nv+=n
        chunks.append((np.concatenate(vs),np.array(ix,np.uint16)))
        for j,(v,i) in enumerate(chunks): parts.append((g+('' if j==0 else '_%d'%j),piv,v,i)); tv+=len(v); tt+=len(i)//3
    w('H',len(parts))
    for g,piv,v,i in parts: lo,hi=v['p'].min(0),v['p'].max(0); s_(g); w('3f',*piv); w('6f',*lo,*hi); w('2i',len(v),len(i)); b.write(b'\0'*(-b.tell()%4)); b.write(v.tobytes()); b.write(i.tobytes()); print('  %-10s %6d corners %6d triangles'%(g,len(v),len(i)//3))
    # glows
    w('H',len(K.glow))
    for g in K.glow: w('3f',*g['p']); w('3f',*g['c']); w('5f',g['r'],g.get('k',.6),g.get('f',0),g.get('b',0),g.get('w',0))
    # light at single points: people and guns (grid), pictures painted on the ground
    q=np.fromfile(ST+'points.raw','<f4').reshape(-1,5); n=int(Z['npts']); ny,nz,nx=[int(a) for a in Z['shape']]; g=q[:n].reshape(ny,nz,nx,6,5); bad=(g[...,4]>.3).sum(-1)>=2; val=np.dstack([g[...,:4].reshape(ny*nz*nx,6,4)]).reshape(ny,nz,nx,6,4); ok=~bad
    for _ in range(12):       # places inside walls take the light of their neighbours
        if ok.all(): break
        acc=np.zeros_like(val); c=np.zeros(ok.shape)
        for ax,d in((2,1),(2,-1),(1,1),(1,-1),(0,1),(0,-1)): a=np.roll(ok,d,ax); v=np.roll(val,d,ax); m=a.copy(); sl=[slice(None)]*3; sl[ax]=0 if d>0 else -1; m[tuple(sl)]=False; acc+=v*m[...,None,None]; c+=m
        f=(~ok)&(c>0); val[f]=acc[f]/c[f][:,None,None]; ok|=f
    w('3H',nx,ny,nz); e=np.zeros((ny,nz,nx,6,4),np.uint8); e[...,:3]=np.clip(np.sqrt(val[...,:3]/6)*255,0,255); e[...,3]=np.clip(val[...,3]*255,0,255); b.write(e.tobytes()); KN=0; print('  light for people: from %.3f to %.3f, middle %.3f'%(val[...,:3].min(),val[...,:3].max(),np.median(val[...,:3])))
    D=q[n:].reshape(-1,16,5); w('H',len(K.decal)); KN=['kolam0','kolam1','paper','oil','crack']
    for c,l in zip(K.decal,D): w('B',KN.index(c['k'])); w('5f',*c['p'],c['w'],c['yaw']); b.write(np.clip(np.sqrt(l[:,:3]/6)*255,0,255).astype(np.uint8).tobytes())
    open(OUT+'/street.bytes','wb').write(b.getvalue()); say('street.bytes',len(b.getvalue())//1024,'KB,',tv,'corners,',tt,'triangles, widest picture',round(float(wide),1),'times'); world.pack(K,OUT+'/world.bytes')
os.makedirs(OUT,exist_ok=True)
if WHAT in('all','shapes'): shapes()
if WHAT in('all','light'): light()
if WHAT in('all','pictures'): pictures()
