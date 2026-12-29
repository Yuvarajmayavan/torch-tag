# Writes what the phone loads: street.bytes (shapes, glows, light for people), street_t.bytes / street_r.bytes (pictures and relief, ASTC),
# street_l.bytes / street_d.bytes (light map and the way the light comes from), world.bytes, sky.   python3 export.py <Resources/Street>  (after bake.py)
import sys,os,struct,io,contextlib,time,math,json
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
from place import MAP,N as PL
# one stack of pictures for both maps: first those of the street (layers.json), then what only the harbour has
used=sorted({F[i][3] for i in sel}); NAMES=[TILE[l] for l in used]; HERE=os.path.dirname(os.path.abspath(__file__)); LJ=HERE+'/layers.json'
if MAP=='street': json.dump(NAMES,open(LJ,'w'))
else: OLD=json.load(open(LJ)); NEW=['foot','cont','hull','net','deck','sign3','atlas5']; assert set(NAMES)<=set(OLD+NEW),set(NAMES)-set(OLD+NEW); NAMES=OLD+NEW
RE={l:NAMES.index(TILE[l]) for l in used}; say(len(NAMES),'layers',NAMES)
GLOSS={'asphalt':.35,'oxide':.95,'terrazzo':.75,'plain':.55,'wood':.6,'wood2':.45,'iron':.5,'green':.5,'floor2':.25,'mud':.12,'brick':.2,'tiles':.4,'sign0':.45,'sign1':.35,'sign2':.45}
# calm: how much of its colour a surface keeps (1: all). The street is the background of a fight, the two teams are what must be seen.
# The NammaVelai posters keep everything.
CALM={'plain':.62,'pink':.45,'yellow':.60,'blue':.62,'brick':.60,'tiles':.55,'mud':.72,'sign0':.66,'sign1':.62,'sign2':.70,'sign3':.78,'cont':.8,'hull':.8,'net':.8,'deck':.72,'atlas5':.55,'green':.6,'iron':.7,'wood':.72,'wood2':.72}; EASY=.74; LAMP=.66 if MAP=='street' else .80; SKYC=.62 if MAP=='street' else .80
POSTER={1:[(683,0,341,512),(341,512,342,512)],2:[(0,0,1024,480)]}
def grey(a,k,w): g=(np.asarray(a,float)*np.array(w)).sum(-1,keepdims=True); return g+(a-g)*k
def calm(n,a):
    q=np.clip(np.round(grey(a.astype(np.float32),CALM.get(n,EASY),(.11,.59,.30))),0,255).astype(np.uint8)
    if n[:4]=='sign':
        for x,y,w,h in POSTER.get(int(n[4]),[]): q[y:y+h,x:x+w]=a[y:y+h,x:x+w]
    return q
def pictures():
    C=io.BytesIO(); R=io.BytesIO(); nm=0; SH=os.environ.get('SHARED',OUT)
    if MAP=='harbour':       # the street's part of the stack stays as it is
        for f,b in(('street_t',C),('street_r',R)): q=open(SH+'/'+f+'.bytes','rb').read(); n0=struct.unpack_from('<4i',q)[1]; one_=(len(q)-16)//n0; b.write(q[16:16+one_*len(OLD)])
    for n in (NAMES if MAP=='street' else NEW):
        a=cv2.imread(scene.image(n)); a=cv2.resize(a,(1024,1024),interpolation=cv2.INTER_AREA) if a.shape[0]!=1024 else a
        a=calm(n,a)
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
        with open(SH+'/'+f+'.bytes','wb') as o: o.write(struct.pack('<4i',s,len(NAMES),6,int(math.log2(s))+1)); o.write(b.getvalue())
        say(f,os.path.getsize(SH+'/'+f+'.bytes')//1024,'KB')
# Round things (tanks, pots, pillars, cars) are made of small flat faces, each with its own few dots of light: where faces meet in one
# rounded corner they get the same light there, so no steps can be seen between them
def round_things(L,D):
    Q=np.dstack([L.astype(np.float32),D.astype(np.float32)]); fs=[k for k in range(len(sel)) if np.ptp(np.array(F[sel[k]][1],float),0).max()>.02]; cp=[];cn=[];cu=[];own=[]
    for k in fs: f=F[sel[k]]; cp+=[tuple(q) for q in f[0]]; N=np.array(f[1],float); N/=np.maximum(1e-9,np.linalg.norm(N,axis=1))[:,None]; cn.append(N); cu.append(UV[st[k]:st[k+1]]); own+=[k]*len(f[0])
    cp=np.array(cp,float); cn=np.concatenate(cn); cu=np.concatenate(cu).astype(float); x0=np.floor(cu).astype(int); fr=cu-x0; x1=np.minimum(x0+1,SIZE-1); near=np.abs(fr)<1e-3; x1=np.where(near,x0,x1)
    def at(ix,iy): return Q[iy,ix]
    V=at(x0[:,0],x0[:,1])*((1-fr[:,:1])*(1-fr[:,1:]))+at(x1[:,0],x0[:,1])*(fr[:,:1]*(1-fr[:,1:]))+at(x0[:,0],x1[:,1])*((1-fr[:,:1])*fr[:,1:])+at(x1[:,0],x1[:,1])*(fr[:,:1]*fr[:,1:])
    key=np.column_stack([np.round(cp*500),np.round(cn*8)]).astype(np.int64); _,inv=np.unique(key,axis=0,return_inverse=True); inv=inv.ravel(); c=np.bincount(inv); M=np.stack([np.bincount(inv,V[:,j])/c for j in range(7)],1)[inv]; dV=M-V; o=0; n0=0
    for k in fs:
        u=UV[st[k]:st[k+1]].astype(float); n=len(u); d=dV[o:o+n]; o+=n
        if np.abs(d).max()<1: continue
        lo=np.floor(u.min(0)+1e-3).astype(int); hi=np.ceil(u.max(0)-1e-3).astype(int); X,Y=np.meshgrid(np.arange(lo[0],hi[0]+1),np.arange(lo[1],hi[1]+1)); p=np.column_stack([X.ravel(),Y.ravel()]).astype(float)
        if n==4 and np.ptp(u,0).min()>.5:
            a=np.full(len(p),.5); b=np.full(len(p),.5)
            for _ in range(5):
                W=np.stack([(1-a)*(1-b),a*(1-b),a*b,(1-a)*b],1); r=W@u-p; da=(u[1]-u[0])*(1-b)[:,None]+(u[2]-u[3])*b[:,None]; db=(u[3]-u[0])*(1-a)[:,None]+(u[2]-u[1])*a[:,None]; det=da[:,0]*db[:,1]-da[:,1]*db[:,0]; det=np.where(np.abs(det)<1e-6,1e-6,det); a=np.clip(a-(r[:,0]*db[:,1]-r[:,1]*db[:,0])/det,0,1); b=np.clip(b-(da[:,0]*r[:,1]-da[:,1]*r[:,0])/det,0,1)
            W=np.stack([(1-a)*(1-b),a*(1-b),a*b,(1-a)*b],1)
        elif n==3 and np.ptp(u,0).min()>.5: T=np.column_stack([u,np.ones(3)]); W=np.clip(np.column_stack([p,np.ones(len(p))])@np.linalg.pinv(T),0,1); W/=W.sum(1)[:,None]
        else: W=1/(((p[:,None]-u[None])**2).sum(-1)+1e-3); W/=W.sum(1)[:,None]
        Q[Y.ravel(),X.ravel()]+=W@d; n0+=1
    say('round faces',len(fs),'changed',n0); Q=np.clip(np.round(Q),0,255).astype(np.uint8); return Q[...,:3],Q[...,3:]
# right beside a lamp the light keeps its colour and does not burn out to white
def soft(L,knee=.80,k=.42):
    l=(L.astype(np.float32)/255)**2*6; m=l.max(2); g=np.where(m>knee,knee*(np.maximum(m,1e-6)/knee)**k/np.maximum(m,1e-6),1); return np.clip(np.round(np.sqrt(l*g[...,None]/6)*255),0,255).astype(np.uint8)
def light():
    if MAP=='street': k=cv2.imread(ST+'decals.png',-1); k[...,:3]=np.clip(np.round(grey(k[...,:3].astype(np.float32),.5,(.11,.59,.30))),0,255).astype(np.uint8); d,m=astc(flip(rgba(k)),6); open(OUT+'/street_k.bytes','wb').write(struct.pack('<4i',1024,1,6,m)+d)
    L=np.fromfile(ST+'lm.raw',np.uint8).reshape(SIZE,SIZE,3); D=np.fromfile(ST+'ld.raw',np.uint8).reshape(SIZE,SIZE,4)
    own=np.full((SIZE,SIZE),-1,np.int32)
    for k in range(len(sel)): cv2.fillConvexPoly(own,np.round(UV[st[k]:st[k+1]]*256).astype(np.int32),k,cv2.LINE_8,8)
    own.tofile(ST+'own.raw'); import subprocess; say(subprocess.run([ST+'dots',str(SIZE),ST+'lm.raw',ST+'own.raw',ST+'lm2.raw'],capture_output=True,text=True).stdout.strip()); say(subprocess.run([ST+'calm',str(SIZE),ST+'lm2.raw',ST+'ld.raw',ST+'own.raw',ST+'lm3.raw',ST+'ld3.raw'],capture_output=True,text=True).stdout.strip()); L=np.fromfile(ST+'lm3.raw',np.uint8).reshape(SIZE,SIZE,3); L=np.clip(np.round(grey(L.astype(np.float32),LAMP,(.30,.59,.11))),0,255).astype(np.uint8); D=np.fromfile(ST+'ld3.raw',np.uint8).reshape(SIZE,SIZE,4); L,D=round_things(L,D); L=soft(L)
    d,_=astc(np.dstack([L,np.full(L.shape[:2],255,np.uint8)]),5,mips=False); open(OUT+'/street_l.bytes','wb').write(struct.pack('<4i',SIZE,1,5,1)+d); say('light map',len(d)//1024,'KB')
    d,_=astc(D,6,mips=False); open(OUT+'/street_d.bytes','wb').write(struct.pack('<4i',SIZE,1,6,1)+d); say('directions',len(d)//1024,'KB')
    s=cv2.imread(ST+'sky.jpg'); s=np.clip(np.round(grey(s.astype(np.float32),SKYC,(.11,.59,.30))),0,255).astype(np.uint8); d,m=astc(flip(rgba(s)),6,mips=False); open(OUT+'/street_s.bytes','wb').write(struct.pack('<4i',s.shape[1],s.shape[0],6,1)+d); say('sky',len(d)//1024,'KB')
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
# lit windows are not white boards: curtains with folds in the near ones, a cross of dark wood in the far ones, each with its own light.
# gives the places along and up the pane and, for each of them, a colour and how much it glows (0..1)
def pane(i,ti):
    x,y,z=ctr[i]; t=np.array(ti,float); R=np.random.default_rng(int(abs(x)*977+abs(y)*131+abs(z)*53)); far=F[i][7]=='ends'; big=area[i]>4; w=math.sqrt(area[i])
    if big:         # the wall behind the shelves of the tailor's shop
        s=np.linspace(0,1,9); v=np.array([0,.12,.30,.46,.50,.62,.80,.93,1.]); S,V=np.meshgrid(s,v); g=.085+.10*np.exp(-((V-.93)/.16)**2)+.07*np.exp(-((V-.44)/.14)**2); g*=.80+.20*np.cos((S-.5)*2.4); return s,v,np.broadcast_to(np.array((1.,.90,.72)),S.shape+(3,)).copy(),g
    if far:
        s=np.array([0,.465,.475,.525,.535,1.]); v=np.array([0,.30,.62,.63,.67,.68,1.]); S,V=np.meshgrid(s,v); k=R.uniform(.35,1.); g=(.07+.16*np.exp(-((V-.80)/.42)**2))*k; g*=1-.35*np.abs(S-R.uniform(.2,.8)); dark=((S>.47)&(S<.53))|((V>.625)&(V<.675)); g=np.where(dark,.004,g); t=t*np.array([1,R.uniform(.88,1.04),R.uniform(.75,1.05)]); c=np.broadcast_to(np.clip(t,0,1),S.shape+(3,)).copy(); c[dark]=(.12,.08,.06); return s,v,c,g
    low=1. if t.max()>.5 else .42; t=t if low==1. else t/t.max(); n=max(4,round(w/.21)); s=np.linspace(0,1,n*6+1); v=np.array([0,.25,.55,.80,1.]); S,V=np.meshgrid(s,v); a,b=R.uniform(0,6.28,2); f=.5+.5*np.cos(6.283*n*S+a+.9*np.sin(6.283*2.3*S+b)); g=(.026+.076*f**1.3)*(.50+.62*np.exp(-((V-.74)/.36)**2)); g*=(1-.35*np.abs(S-.5)*2)*low
    c=t*np.array([1,.98,.90]); c=c[None,None]*(.80+.20*f[...,None]**.7); return s,v,np.clip(c,0,1),g
THIN=np.zeros(len(F),bool)
for a_,b_ in K.thin: THIN[a_:b_]=True
def shapes():
    VT=np.dtype([('p','<f4',3),('n','i1',4),('t','i1',4),('c','u1',4),('u','<u2',4),('l','<u2',2)]); groups={}
    for k,i in enumerate(sel):
        t=F[i][7]; x,y,z=ctr[i]
        if t[:4]=='leaf': g=t
        else: g=PL.group(x,y,z)
        groups.setdefault(g,[]).append(k)
    hinge={}; 
    for d in K.doors: hinge[d['leaf'][0]]=d['hinge'][0]; hinge[d['leaf'][1]]=d['hinge'][1]
    b=io.BytesIO(); w=lambda f,*a:b.write(struct.pack('<'+f,*a)); s_=lambda s:(w('B',len(s)),b.write(s.encode())); s_('SDS1'); parts=[]; tv=tt=0; wide=0
    for g in sorted(groups):
        ks=groups[g]; ks.sort(key=lambda k:-area[sel[k]]); piv=np.array(hinge.get(g,(0,0,0)),float); cur=[]; 
        chunks=[]; vs=[]; ix=[]; nv=0
        for k in ks:
            P,N,U,l,ti,e,_,_=F[sel[k]]
            if e and len(P)==4 and area[sel[k]]>.9 and abs(np.array(N,float)[0][1])<.1:
                s1,v1,C,G=pane(sel[k],ti); q4=np.column_stack([np.array(P,float),np.array(N,float),np.array(U,float),(UV[st[k]:st[k+1]]+.5)/SIZE]); nx,ny=len(s1),len(v1); S1,V1=np.meshgrid(s1,v1); W4=np.stack([(1-S1)*(1-V1),S1*(1-V1),S1*V1,(1-S1)*V1],-1).reshape(-1,4)
                if abs(q4[1,1]-q4[0,1])>.05: W4=np.stack([(1-S1)*(1-V1),(1-S1)*V1,S1*V1,S1*(1-V1)],-1).reshape(-1,4)          # this one begins upwards
                if q4[0,1]>q4[2,1]: C=C[::-1]; G=G[::-1]
                A=W4@q4; n=len(A); u=A[:,6:8]; u=u-np.floor(u.min(0)); nn=A[0,3:6]/np.linalg.norm(A[0,3:6]); T=q4[1,:3]-q4[0,:3]; T/=np.linalg.norm(T); nq=[]
                if nv+n>64000: chunks.append((np.concatenate(vs),np.array(ix,np.uint16))); vs=[];ix=[];nv=0
                v=np.zeros(n,VT); v['p']=A[:,:3]-piv; v['n']=[*np.round(nn*127),0]; v['t']=[*np.round(T*127),127]; v['c'][:,:3]=np.round(C.reshape(-1,3)*127.5); v['c'][:,3]=np.round(np.clip(G.reshape(-1),0,1)*255); v['u']=np.column_stack([np.round(u*4096),np.full(n,RE[l]*257),np.full(n,int(.2*65535))]); v['l']=np.round(A[:,8:10]*65535); vs.append(v)
                up=np.cross(q4[1,:3]-q4[0,:3],q4[2,:3]-q4[0,:3]); flat=[]
                for yy in range(ny-1):
                    for xx in range(nx-1): c0=yy*nx+xx; flat+=[(c0,c0+1,c0+nx+1),(c0,c0+nx+1,c0+nx)]
                p3=A[:,:3]
                for tr in flat:
                    if np.dot(np.cross(p3[tr[1]]-p3[tr[0]],p3[tr[2]]-p3[tr[0]]),up)<0: tr=tr[::-1]
                    ix+=[nv+q for q in tr]
                nv+=n; continue
            for A in pieces(np.column_stack([np.array(P,float),np.array(N,float),np.array(U,float),(UV[st[k]:st[k+1]]+.5)/SIZE])):
                n=len(A); u=A[:,6:8]; u=u-np.floor(u.min(0)); wide=max(wide,u.max()); p=A[:,:3]; nn=A[:,3:6]; e1=p[1]-p[0]; e2=p[2]-p[0]; d1=u[1]-u[0]; d2=u[2]-u[0]; r=d1[0]*d2[1]-d2[0]*d1[1]
                if abs(r)>1e-12: T=(e1*d2[1]-e2*d1[1])/r; B=(e2*d1[0]-e1*d2[0])/r
                else: T=e1; B=e2
                T=T/max(1e-12,np.linalg.norm(T))
                if nv+n>64000: chunks.append((np.concatenate(vs),np.array(ix,np.uint16))); vs=[];ix=[];nv=0
                v=np.zeros(n,VT); v['p']=p-piv
                for q in range(n): m=nn[q]/max(1e-9,np.linalg.norm(nn[q])); t=T-m*np.dot(T,m); t/=max(1e-9,np.linalg.norm(t)); sg=1 if np.dot(np.cross(m,t),B)>0 else -1; v['n'][q]=[*np.round(m*127),0]; v['t'][q]=[*np.round(t*127),127*sg]
                name=TILE[l]; tc=np.clip(grey(np.array(ti,float),CALM.get(name,EASY)**.5 if name!='plain' else CALM[name],(.30,.59,.11)),0,2)/2 if name[:4]!='sign' else np.clip(np.array(ti),0,2)/2; v['c']=[*np.round(tc*255),255 if e else 0]; gl=GLOSS.get(name,.3)*(.12 if MAP=='harbour' and THIN[sel[k]] else 1); v['u']=np.column_stack([np.minimum(65535,np.round(u*4096)),np.full(n,RE[l]*257),np.full(n,int(gl*65535))]); v['l']=np.round(A[:,8:10]*65535)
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
    w('3H',nx,ny,nz); e=np.zeros((ny,nz,nx,6,4),np.uint8); e[...,:3]=np.clip(grey(np.sqrt(val[...,:3]/6)*255,LAMP,(.30,.59,.11)),0,255); e[...,3]=np.clip(val[...,3]*255,0,255); b.write(e.tobytes()); KN=0; print('  light for people: from %.3f to %.3f, middle %.3f'%(val[...,:3].min(),val[...,:3].max(),np.median(val[...,:3])))
    D=q[n:].reshape(-1,16,5); w('H',len(K.decal)); KN=['kolam0','kolam1','paper','oil','crack']
    for c,l in zip(K.decal,D): w('B',KN.index(c['k'])); w('5f',*c['p'],c['w'],c['yaw']); b.write(np.clip(np.sqrt(l[:,:3]/6)*255,0,255).astype(np.uint8).tobytes())
    open(OUT+'/street.bytes','wb').write(b.getvalue()); say('street.bytes',len(b.getvalue())//1024,'KB,',tv,'corners,',tt,'triangles, widest picture',round(float(wide),1),'times'); world.pack(K,OUT+'/world.bytes')
os.makedirs(OUT,exist_ok=True)
if WHAT in('all','shapes'): shapes()
if WHAT in('all','light'): light()
if WHAT in('all','pictures'): pictures()
