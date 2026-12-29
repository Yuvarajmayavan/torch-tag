# From shapes to what the phone loads.   python3 bake.py <size of the light map> <rays> [full]
#   1 build the street  2 leave out what nobody can see  3 give every face its place in the light map  4 work out the light (lamp.cpp)
#   5 write street.bytes (picture), world.bytes (what stops people and bullets, doors, places) and the light pictures
import sys,os,struct,subprocess,math,time
import numpy as np, cv2
import kit,street
from place import M,N as PL,library,MAP
from kit import TILE,SRC
K=street.K; ST=os.environ.get('ST','/tmp/st/'); PH=os.environ.get('PH','/tmp/rb/ph/'); HERE=os.path.dirname(os.path.abspath(__file__))
SIZE=int(sys.argv[1]) if len(sys.argv)>1 else 1024; RAYS=int(sys.argv[2]) if len(sys.argv)>2 else 16
LAMPS=3.5; SKYL=1.25; EMB=.5; BULB=2.6
t0=time.time(); os.environ['LAMPGRID']='%g,%g,%g,%g'%(PL.x0-6,PL.z0-13.5,PL.x1+16.5,PL.z1+16)
def say(*a): print('%5.0f s'%(time.time()-t0),*a,flush=True)
library(); M.everything(); F=K.f; say(len(F),'faces')
import scene; scene.made()
lin=lambda c:np.maximum(0,np.asarray(c,float))**2.2
# ---- mean colours of the pictures, for the bounced light
tiny=[]
for n in TILE:
    a=cv2.imread(scene.image(n)); a=cv2.resize(a,(64,64),interpolation=cv2.INTER_AREA)[...,::-1]/255.; tiny.append((a**2.2)[::-1])       # row 0 = v 0
def shade(f):
    P,N,U,l,t,e,g,tag=f; u=np.array(U); c=u.mean(0); q=np.vstack([u*.8+c*.2,u*.45+c*.55,c[None]]) if TILE[l][:4] in('sign','atla') else u[:1]*0+np.array([[.5,.5]]); T=tiny[l]
    if TILE[l][:4] not in('sign','atla'): a=T.mean((0,1))
    else: q=np.mod(q,1); a=T[np.minimum(63,(q[:,1]*64).astype(int)),np.minimum(63,(q[:,0]*64).astype(int))].mean(0)
    return np.minimum(.86,a*lin(t))
# ---- every face as a flat piece with its own two directions
rec=np.zeros(len(F),dtype=[('m','<f4',18),('i','<i4',5),('q','<f4',16)]); dim=np.zeros((len(F),2)); area=np.zeros(len(F)); ctr=np.zeros((len(F),3)); poly=[]; flip=[]
for i,(P,N,U,l,t,e,g,tag) in enumerate(F):
    p=np.array(P); n=sum(np.cross(p[k]-p[0],p[k+1]-p[0]) for k in range(1,len(p)-1)); L=np.linalg.norm(n); area[i]=L/2; n=n/max(L,1e-12); ctr[i]=p.mean(0); best=None
    for k in range(len(p)):
        u=p[(k+1)%len(p)]-p[k]; u=u-n*np.dot(u,n); q=np.linalg.norm(u)
        if q<1e-7: continue
        u/=q; v=np.cross(n,u); a=p@u; b=p@v; s=(np.ptp(a)+1e-4)*(np.ptp(b)+1e-4)
        if best is None or s<best[0]*.999: best=(s,u,v,a.min(),b.min(),np.ptp(a),np.ptp(b))
    s,u,v,a0,b0,A,B=best
    if B>A: u,v,a0,b0,A,B=v,u,b0,a0,B,A
    dim[i]=(A,B); poly.append((u,v,a0,b0,p,n))
say('flat pieces, together %.0f square metres'%area.sum())
inside=(ctr[:,0]>PL.x0-.3)&(ctr[:,0]<PL.x1+.3)&(ctr[:,2]>PL.z0-.3)&(ctr[:,2]<PL.z1+.4)
def fill(d,dens):       # O,A,B,N for the calculator, with w x h dots (dens 0: one big square)
    A,B=dim[d]; u,v,a0,b0,p,n=poly[d]; w=min(1000,int(round(A*dens))); h=min(1000,int(round(B*dens))); 
    w=max(1,w) if A*dens>.3 or not dens else 0; h=max(1,h) if B*dens>.3 or not dens else 0
    ku=A/w if w else 0; kv=B/h if h else 0; O=u*(a0+(0 if w else A/2))+v*(b0+(0 if h else B/2))+n*np.dot(p[0],n); q=np.stack([((p@u)-a0)/ku if w else np.zeros(len(p)),((p@v)-b0)/kv if h else np.zeros(len(p))],1)
    return O,u*ku,v*kv,w,h,q
def record(d,dens,x,y):
    O,A,B,w,h,q=fill(d,dens); N=np.array(F[d][1]); X=np.column_stack([np.ones(len(q)),q]); 
    if len(q)>=3 and np.ptp(N,0).max()>1e-3: s=np.linalg.lstsq(X,N,rcond=None)[0]
    else: s=np.vstack([N.mean(0),np.zeros((2,3))])
    r=rec[d]; r['m'][:]=np.concatenate([O,A,B,s[0],s[1],s[2]]); m=min(8,len(q)); r['i'][:]=(x,y,w,h,m); r['q'][:]=0; r['q'][:2*m]=q[:m].ravel(); return q
alb=np.array([shade(f) for f in F]); say('colours')
def triangles():
    o=[]
    for i,f in enumerate(F):
        p=f[0]; e=f[5]; em=alb[i]*(EMB if e else 0)*e; so=0 if e and area[i]<.02 else 1
        for k in range(1,len(p)-1): o.append(np.concatenate([p[0],p[k],p[k+1],alb[i],em,[so]]))
    if PL.sea is not None: s=np.array([.10,.17,.20]); q=[np.array(p,float) for p in((-160,PL.sea,13.05),(-160,PL.sea,160),(160,PL.sea,160),(160,PL.sea,13.05))]; o+=[np.concatenate([q[0],q[k],q[k+1],s,s*0,[1]]) for k in(1,2)]
    return np.array(o,'<f4')
tri=triangles(); say(len(tri),'triangles')
lamps=[]
for l in K.lamps:
    if l['kind']=='SUN': az,el=math.radians(l['az']),math.radians(l['el']); lamps.append([3,0,0,0,*l['c'],-math.sin(az)*math.cos(el),-math.sin(el),-math.cos(az)*math.cos(el),l['size'],0,0]); continue
    k={'POINT':0,'SPOT':1,'AREA':2}[l['kind']]; pw=l['w']*LAMPS*(BULB if l['w']<1.0 else 1); c=np.array(l['c'])*pw/(4*math.pi) if k<2 else np.array(l['c'])*pw/(4*math.pi); a=np.array(l['aim'])-np.array(l['p']) if l['aim'] else np.array((0,-1,0.)); a=a/np.linalg.norm(a); co=math.cos(math.radians((l['cone'] or 360)/2)); lamps.append([k,*l['p'],*c,*a,l['size'],co,co+(1-co)*.85*.9])
lamps=np.array(lamps,'<f4')
sky=cv2.imread(ST+'sky.jpg')[...,::-1]; sky=cv2.resize(sky,(1024,256),interpolation=cv2.INTER_AREA).astype(np.float32)/255; sky=(sky**2.2*SKYL).astype('<f4')
def write(sel,points):
    r=rec[sel]; h=np.array([len(tri),len(lamps),len(r),len(points),1024,256],'<i4'); pt=np.asarray(points,'<f4').reshape(-1,6)
    with open(ST+'scene.bin','wb') as f: f.write(h.tobytes()); f.write(tri.tobytes()); f.write(lamps.tobytes()); f.write(r.tobytes()); f.write(pt.tobytes()); f.write(sky.tobytes())
# ---- where a player's eyes can be: a flood over the floors
sol=K.solid; B=[s for s in sol if s['k']=='box' and s['f']&1]; C=np.array([s['c'] for s in B]); H=np.array([s['h'] for s in B]); Q=np.array([s['r'] for s in B]).reshape(-1,3,3)
def blocked(p,m=.22):       # p: n x 3
    out=np.zeros(len(p),bool)
    for c,h,r in zip(C,H,Q): d=(p-c)@r.T; out|=(np.abs(d)<h+m).all(1)
    return out
gx=np.arange(PL.x0+.2,PL.x1-.1,.3); gz=np.arange(PL.z0+.2,PL.z1-.05,.3); X,Z=np.meshgrid(gx,gz,indexing='ij'); sh=X.shape
def floor(y): return ~(blocked(np.column_stack([X.ravel(),np.full(X.size,y+.62),Z.ravel()]))|blocked(np.column_stack([X.ravel(),np.full(X.size,y+1.35),Z.ravel()]))).reshape(sh)
def flood(free,seeds):
    m=np.zeros((sh[0]+2,sh[1]+2),np.uint8); m[1:-1,1:-1]=(~free).astype(np.uint8); v=np.zeros(sh,np.uint8)
    for x,z in seeds:
        i,j=int(round((x-gx[0])/.3)),int(round((z-gz[0])/.3))
        if free[i,j]: n,lab=cv2.connectedComponents(free.astype(np.uint8),connectivity=4); v|=(lab==lab[i,j]).astype(np.uint8)
    return v>0
FL=[(y,flood(floor(y)&f(X,Z),s)) for y,f,s in PL.floors]; low=FL[0][1]; say('floor cells',[int(q.sum()) for _,q in FL])
if __name__=='__main__':
    rg=np.random.default_rng(5); W=[]
    for k,(y0,q) in enumerate(FL):
        a=np.column_stack([X[q],Z[q]])
        for i in range([1500 if MAP=='harbour' else 760,240,160][k]): p=a[rg.integers(len(a))]; W.append((p[0]+rg.uniform(-.14,.14),y0+rg.choice([.35,.9,1.35,1.75,2.1,2.5]),p[1]+rg.uniform(-.14,.14)))
    W+=PL.stairs+PL.high
    W=np.array(W,'<f4'); 
    for d in range(len(F)): record(d,0,0,0)
    write(np.arange(len(F)),np.zeros((0,6))); 
    with open(ST+'views.bin','wb') as f: f.write(np.int32(len(W)).tobytes()); f.write(W.tobytes())
    print(subprocess.run([ST+'lamp','cull',ST+'scene.bin',ST+'views.bin',ST+'see.bin'],capture_output=True,text=True).stdout); sb=np.fromfile(ST+'see.bin',np.uint8); see=(sb&1)>0; back=sb==2; tg=np.array([f[7] for f in F]); print('only seen from behind:',int(back.sum()),{t:(int((back&(tg==t)).sum()),round(float(area[back&(tg==t)].sum()),1)) for t in sorted(set(tg.tolist())) if (back&(tg==t)).sum()>20}); np.save(ST+'back.npy',back); leaf=np.array([f[7][:4]=='leaf' for f in F]); see|=leaf; sel=np.nonzero(see)[0]; say('kept',len(sel),'faces,',sum(len(F[i][0])-2 for i in sel),'triangles, %.0f square metres'%area[sel].sum())
    # ---- places in the light map: as many dots a metre as fit
    dn=np.where(inside,np.where(ctr[:,1]<PL.top,1.0,.62),.26); dn[(ctr[:,1]>7.4)&inside]=.4
    def pack(k,put=False):
        w=np.zeros(len(sel),int); h=np.zeros(len(sel),int)
        for i,d in enumerate(sel):
            A,B_=dim[d]*k*dn[d]; w[i]=(max(1,min(1000,int(round(A)))) if A>.3 else 0)+1; h[i]=(max(1,min(1000,int(round(B_)))) if B_>.3 else 0)+1
        cell=((ctr[sel,0]+40)//4).astype(int)*100+((ctr[sel,2]+30)//4).astype(int); o=np.lexsort((ctr[sel,1],cell,-w,-h)); x=y=sh_=0; pos=np.zeros((len(sel),2),int)
        for i in o:
            if x+w[i]>SIZE: y+=sh_; x=0; sh_=0
            if sh_==0: sh_=h[i]
            pos[i]=(x,y); x+=w[i]
        return y+sh_,pos
    lo,hi=4.,120.
    for _ in range(12):
        m=(lo+hi)/2; y,_p=pack(m); lo,hi=(m,hi) if y<=SIZE else (lo,m)
    y,pos=pack(lo); say('%.1f dots a metre, %d of %d rows'%(lo,y,SIZE)); LMUV={}
    for i,d in enumerate(sel): LMUV[d]=record(d,lo*dn[d],*pos[i])+pos[i]
    # ---- single points: light for fighters and guns (a grid), and for the pictures painted on the ground
    GX=np.arange(PL.x0,PL.x1+.1,1.0); GY=np.array([.45,1.45,2.6,3.95,5.0]); GZ=np.arange(PL.z0,PL.z1+.1,1.0); D6=[(1,0,0),(-1,0,0),(0,1,0),(0,-1,0),(0,0,1),(0,0,-1)]; pts=[(x,yy,z,*n) for yy in GY for z in GZ for x in GX for n in D6]; nd=0
    dec=[]
    for c in K.decal:
        a=math.radians(c['yaw']); u=np.array((math.cos(a),0,-math.sin(a))); v=np.array((math.sin(a),0,math.cos(a)))
        for j in range(4):
            for i in range(4): q=np.array(c['p'])+(u*(i/3-.5)+v*(j/3-.5))*c['w']; dec.append((*q,0,1,0))
    if RAYS<1: sys.exit()
    write(sel,pts+dec); say('light starts'); r=subprocess.run([ST+'lamp','bake',ST+'scene.bin',str(SIZE),str(RAYS),ST[:-1]],stdout=subprocess.PIPE,text=True); print('\n'.join(q for q in r.stdout.splitlines() if 'face ' not in q)); say('light done')
    np.savez(ST+'baked.npz',sel=sel,uv=np.concatenate([LMUV[d] for d in sel]).astype(np.float32),n=np.array([len(LMUV[d]) for d in sel]),dens=lo,size=SIZE,npts=len(pts),shape=(len(GY),len(GZ),len(GX)))
