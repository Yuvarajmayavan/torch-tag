# The building kit of the street: faces with a texture layer, a tint and a glow, plus the simple solid shapes that stop people
# and bullets. Everything is in the game's own space: x east, y up, z north, metres. No Blender in here (see scene.py).
import math, random, json
import numpy as np
V=np.array
TILE=['asphalt','foot','blue','yellow','pink','white','worn','smooth','brick','tiles','iron','conc','floor2','wood','wood2','green','rust','mud','terrazzo','oxide','plain','sign0','sign1','sign2']
SRC={'asphalt':'asphalt_04','foot':'concrete_floor_worn_001','blue':'blue_plaster_weathered','yellow':'yellow_plaster','pink':'red_plaster_weathered','white':'painted_plaster_wall','worn':'worn_plaster_wall','smooth':'plastered_wall_04','brick':'brick_wall_001','tiles':'clay_roof_tiles_02','iron':'corrugated_iron_02','conc':'concrete_wall_008','floor2':'concrete_floor_02','wood':'dark_wood','wood2':'fine_grained_wood','green':'green_metal_rust','rust':'rusty_metal_02','mud':'brown_mud_dry','terrazzo':'terrazzo_tiles'}
METRES={'asphalt':3.2,'foot':2.6,'blue':2.8,'yellow':2.6,'pink':2.6,'white':2.6,'worn':3.0,'smooth':2.4,'brick':1.15,'tiles':2.3,'iron':2.1,'conc':3.0,'floor2':2.6,'wood':1.0,'wood2':1.1,'green':1.6,'rust':1.3,'mud':2.2,'terrazzo':1.7,'oxide':2.6,'plain':1.0}
L={n:i for i,n in enumerate(TILE)}
def layer(n):
    if isinstance(n,int): return n
    if n not in L: L[n]=len(TILE); TILE.append(n)
    return L[n]
def col(h):       # '#rrggbb' as the painter sees it
    h=h.lstrip('#'); return tuple(int(h[i:i+2],16)/255 for i in (0,2,4))
class Kit:
    def __init__(s): s.f=[]; s.solid=[]; s.stack=[(np.eye(3),np.zeros(3))]; s.group=0; s.glow=[]; s.lamps=[]; s.decal=[]; s.doors=[]; s.places=[]; s.spawns=[]; s.tag=''
    # ---- where things go ----
    def at(s,x=0,y=0,z=0,yaw=0,k=1,pitch=0,roll=0):
        k=V((k,)*3 if np.isscalar(k) else k,float); a,b,c=[math.radians(q) for q in (yaw,pitch,roll)]
        Y=V([[math.cos(a),0,math.sin(a)],[0,1,0],[-math.sin(a),0,math.cos(a)]]); X=V([[1,0,0],[0,math.cos(b),-math.sin(b)],[0,math.sin(b),math.cos(b)]]); Z=V([[math.cos(c),-math.sin(c),0],[math.sin(c),math.cos(c),0],[0,0,1]])
        R,T=s.stack[-1]; s.stack.append((R@Y@X@Z@np.diag(k),R@V((x,y,z),float)+T)); return s
    def __enter__(s): return s
    def __exit__(s,*a): s.stack.pop()
    def W(s,p): R,T=s.stack[-1]; return R@V(p,float)+T
    def yaw(s): R,_=s.stack[-1]; d=R@V((0,0,1.)); return math.degrees(math.atan2(d[0],d[2]))
    # ---- faces: points in any order round the edge; n = the side you see them from ----
    def face(s,p,lay,tint=(1,1,1),em=0,uv=None,n=None,nn=None,m=None):
        p=[V(q,float) for q in p]; c=np.cross(p[1]-p[0],p[2]-p[0])
        if len(p)==4: c=c+np.cross(p[2]-p[0],p[3]-p[0])
        l=np.linalg.norm(c)
        if l<1e-9: return
        c=c/l
        # Unity turns clockwise: the face looks towards +c when its points run the way np.cross expects in a left-handed space
        if n is not None and np.dot(c,V(n,float))<0: p=p[::-1]; c=-c; uv=uv[::-1] if uv is not None else None; nn=nn[::-1] if nn is not None else None
        if uv is None:
            k=1/(m or METRES.get(TILE[layer(lay)],1)); a=np.abs(c)
            if a[1]>=a[0] and a[1]>=a[2]: uv=[(q[0]*k,q[2]*k) for q in p]
            elif a[0]>=a[2]: uv=[(q[2]*k*(1 if c[0]<0 else -1),q[1]*k) for q in p]
            else: uv=[(q[0]*k*(1 if c[2]<0 else -1),q[1]*k) for q in p]
        R,T=s.stack[-1]; P=[R@q+T for q in p]; Ni=np.linalg.inv(R).T; NN=[Ni@(c if nn is None else V(nn[i],float)) for i in range(len(p))]; NN=[q/max(1e-9,np.linalg.norm(q)) for q in NN]
        if np.linalg.det(R)<0: P=P[::-1]; NN=NN[::-1]; uv=uv[::-1]
        s.f.append((P,NN,[tuple(q) for q in uv],layer(lay),tuple(tint),em,s.group,s.tag))
    def box(s,x0,y0,z0,x1,y1,z1,lay,tint=(1,1,1),skip='',c=None,em=0,top=None,m=None):
        x0,x1=min(x0,x1),max(x0,x1); y0,y1=min(y0,y1),max(y0,y1); z0,z1=min(z0,z1),max(z0,z1); q=lambda *a: s.face(a[:4],a[5] if len(a)>5 and a[5] is not None else lay,tint,em,n=a[4],m=m)
        if 'w' not in skip: q((x0,y0,z0),(x0,y0,z1),(x0,y1,z1),(x0,y1,z0),(-1,0,0))
        if 'e' not in skip: q((x1,y0,z0),(x1,y0,z1),(x1,y1,z1),(x1,y1,z0),(1,0,0))
        if 's' not in skip: q((x0,y0,z0),(x1,y0,z0),(x1,y1,z0),(x0,y1,z0),(0,0,-1))
        if 'n' not in skip: q((x0,y0,z1),(x1,y0,z1),(x1,y1,z1),(x0,y1,z1),(0,0,1))
        if 'd' not in skip: q((x0,y0,z0),(x1,y0,z0),(x1,y0,z1),(x0,y0,z1),(0,-1,0))
        if 'u' not in skip: q((x0,y1,z0),(x1,y1,z0),(x1,y1,z1),(x0,y1,z1),(0,1,0),top)
        if c: s.sol(x0,y0,z0,x1,y1,z1,c)
    # a box with its edges cut off: catches the light like a real thing
    def bbox(s,x0,y0,z0,x1,y1,z1,b,lay,tint=(1,1,1),c=None,em=0,m=None,bottom=False):
        lo=V((x0,y0,z0),float); hi=V((x1,y1,z1),float); mid=(lo+hi)/2; h=(hi-lo)/2; b=min(b,*(h*.9)); I=[(i,j,k) for i in(-1,1) for j in(-1,1) for k in(-1,1)]
        def P(sg,ax): q=V(sg,float)*h; d=V(sg,float)*b; d[ax]=0; return mid+q-d
        for ax in range(3):
            o=[a for a in range(3) if a!=ax]
            for sd in(-1,1):
                if ax==1 and sd<0 and not bottom: continue
                g=[]
                for u,v in((-1,-1),(1,-1),(1,1),(-1,1)): q=[0,0,0]; q[ax]=sd; q[o[0]]=u; q[o[1]]=v; g.append(P(q,ax))
                n=[0,0,0]; n[ax]=sd; s.face(g,lay,tint,em,n=n,m=m)
        for a in range(3):
            o=[q for q in range(3) if q!=a]
            for u in(-1,1):
                for v in(-1,1):
                    if not bottom and ((o[0]==1 and u<0) or (o[1]==1 and v<0)): continue
                    A=[0,0,0]; A[a]=-1; A[o[0]]=u; A[o[1]]=v; B=list(A); B[a]=1; n=[0,0,0]; n[o[0]]=u; n[o[1]]=v; s.face([P(A,o[0]),P(B,o[0]),P(B,o[1]),P(A,o[1])],lay,tint,em,n=n,m=m)
        for c3 in I:
            if not bottom and c3[1]<0: continue
            s.face([P(c3,0),P(c3,1),P(c3,2)],lay,tint,em,n=c3,m=m)
        if c: s.sol(x0,y0,z0,x1,y1,z1,c)
    # a wall along x ('x') or z ('z'), from a to b, its middle at p, t thick, with holes (from,to,low,high)
    def wall(s,ax,a,b,p,t,y0,y1,lay,tint=(1,1,1),holes=(),c='stone',skip='d',band=None,back=None,m=None):
        cuts=sorted({a,b,*[h[0] for h in holes],*[h[1] for h in holes]}); 
        def put(u0,u1,v0,v1):
            if u1-u0<1e-4 or v1-v0<1e-4: return
            for w0,w1,la,ti in (((v0,v1,lay,tint),) if not band or v0>=band[0] else ((v0,min(v1,band[0]),band[1],band[2]),(band[0],v1,lay,tint))):
                if w1-w0<1e-4: continue
                k=skip+('d' if w0>v0 else '')+('u' if w1<v1 else '')
                if ax=='x': s.box(u0,w0,p-t/2,u1,w1,p+t/2,la,ti,skip=k,m=m)
                else: s.box(p-t/2,w0,u0,p+t/2,w1,u1,la,ti,skip=k,m=m)
            if c: s.sol(*((u0,v0,p-t/2,u1,v1,p+t/2) if ax=='x' else (p-t/2,v0,u0,p+t/2,v1,u1)),c)
        for u0,u1 in zip(cuts,cuts[1:]):
            hs=sorted([h for h in holes if h[0]<=u0+1e-6 and h[1]>=u1-1e-6],key=lambda h:h[2]); y=y0
            for h in hs: put(u0,u1,y,h[2]); y=h[3]
            put(u0,u1,y,y1)
    # ---- round things ----
    def ring(s,rows,lay,tint=(1,1,1),em=0,closed=True,uvk=1,smooth=True,flip=False,two=False):
        rows=[[V(q,float) for q in r] for r in rows]; nr=len(rows); nc=len(rows[0]); N=np.zeros((nr,nc,3)); wrap=nc if closed else nc-1
        if closed:      # the outside is the side away from the middle, whichever way the points run
            q=0.
            for i in range(nr-1):
                m=(sum(rows[i])+sum(rows[i+1]))/(2*nc)
                for j in range(nc): a,b,c,d=rows[i][j],rows[i][(j+1)%nc],rows[i+1][(j+1)%nc],rows[i+1][j]; q+=np.dot(np.cross(c-a,d-b),(a+b+c+d)/4-m)
            flip=q<0
        for i in range(nr-1):
            for j in range(wrap):
                a,b,c,d=rows[i][j],rows[i][(j+1)%nc],rows[i+1][(j+1)%nc],rows[i+1][j]; g=np.cross(c-a,d-b)
                if flip: g=-g
                for u,v in((i,j),(i,(j+1)%nc),(i+1,(j+1)%nc),(i+1,j)): N[u,v]+=g
        N/=np.maximum(1e-9,np.linalg.norm(N,axis=2,keepdims=True)); ul=[0]
        for j in range(nc): ul.append(ul[-1]+np.linalg.norm(rows[0][(j+1)%nc]-rows[0][j])+1e-6)
        vl=[0]
        for i in range(nr-1): vl.append(vl[-1]+np.mean([np.linalg.norm(rows[i+1][j]-rows[i][j]) for j in range(nc)]))
        k=uvk/METRES.get(TILE[layer(lay)],1); s.group+=1
        for i in range(nr-1):
            for j in range(wrap):
                J=(j+1)%nc; p=[rows[i][j],rows[i][J],rows[i+1][J],rows[i+1][j]]; uv=[(ul[j]*k,vl[i]*k),(ul[j+1]*k,vl[i]*k),(ul[j+1]*k,vl[i+1]*k),(ul[j]*k,vl[i+1]*k)]; nn=[N[i,j],N[i,J],N[i+1,J],N[i+1,j]] if smooth else None; g=nn and sum(nn)
                q=[0]+[w for w in range(1,4) if np.linalg.norm(p[w]-p[w-1])>1e-6]
                if np.linalg.norm(p[q[-1]]-p[0])<1e-6: q=q[:-1]
                if len(q)<3: continue
                G=np.cross(p[2]-p[0],p[3]-p[1]); G=-G if flip else G
                s.face([p[w] for w in q],lay,tint,em,[uv[w] for w in q],n=G,nn=[nn[w] for w in q] if nn else None)
                if two: s.face([p[w] for w in q],lay,tint,em,[uv[w] for w in q],n=-G,nn=[-nn[w] for w in q] if nn else None)
        s.group+=1
    def lathe(s,prof,n,lay,tint=(1,1,1),em=0,cap='',uvk=1,smooth=True):       # (radius, height) from below to above
        rows=[[(r*math.cos(2*math.pi*j/n),y,r*math.sin(2*math.pi*j/n)) for j in range(n)] for r,y in prof]; s.ring(rows,lay,tint,em,uvk=uvk,smooth=smooth)
        if 'u' in cap: s.disc(rows[-1],lay,tint,em,(0,1,0))
        if 'd' in cap: s.disc(rows[0],lay,tint,em,(0,-1,0))
    def disc(s,pts,lay,tint,em,n):
        c=sum(V(p,float) for p in pts)/len(pts); k=1/METRES.get(TILE[layer(lay)],1)
        for a,b in zip(pts,pts[1:]+pts[:1]): s.face([c,a,b],lay,tint,em,n=n)
    def cyl(s,a,b,r,n=10,lay='plain',tint=(1,1,1),r2=None,cap='ud',em=0,uvk=1,smooth=True):
        a,b=V(a,float),V(b,float); d=(b-a)/np.linalg.norm(b-a); u=np.cross(d,(0,1,0) if abs(d[1])<.9 else (1,0,0)); u/=np.linalg.norm(u); w=np.cross(d,u); r2=r if r2 is None else r2
        A=[a+(u*math.cos(t)+w*math.sin(t))*r for t in np.arange(n)*2*math.pi/n]; B=[b+(u*math.cos(t)+w*math.sin(t))*r2 for t in np.arange(n)*2*math.pi/n]; s.ring([A,B],lay,tint,em,uvk=uvk,smooth=smooth,flip=np.dot(np.cross(A[1]-A[0],B[0]-A[0]),A[0]-a)>0)
        if 'u' in cap: s.disc(B,lay,tint,em,d)
        if 'd' in cap: s.disc(A,lay,tint,em,-d)
    def tube(s,pts,r,n=6,lay='plain',tint=(1,1,1),em=0,uvk=1,cap=False):
        pts=[V(p,float) for p in pts]; rows=[]; u=None
        for i,p in enumerate(pts):
            d=pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]; d/=max(1e-9,np.linalg.norm(d))
            if u is None: u=np.cross(d,(0,1,0) if abs(d[1])<.9 else (1,0,0))
            u=u-d*np.dot(u,d); u/=max(1e-9,np.linalg.norm(u)); w=np.cross(d,u); q=r[i] if hasattr(r,'__len__') else r; rows.append([p+(u*math.cos(t)+w*math.sin(t))*q for t in np.arange(n)*2*math.pi/n])
        o=np.dot(np.cross(rows[0][1]-rows[0][0],rows[1][0]-rows[0][0]),rows[0][0]-pts[0])>0; s.ring(rows,lay,tint,em,uvk=uvk,flip=o)
        if cap: s.disc(rows[0],lay,tint,em,pts[0]-pts[1]); s.disc(rows[-1],lay,tint,em,pts[-1]-pts[-2])
    def sheet(s,fn,nu,nv,lay,tint=(1,1,1),two=True,uvk=1,uvbox=None,n=None,uvo=0):    # cloth, leaves, curved panels: fn(u,v) -> point
        P=[[V(fn(i/nu,j/nv),float) for i in range(nu+1)] for j in range(nv+1)]; N=np.zeros((nv+1,nu+1,3))
        for j in range(nv):
            for i in range(nu):
                g=np.cross(P[j+1][i+1]-P[j][i],P[j+1][i]-P[j][i+1])
                for a,b in((j,i),(j,i+1),(j+1,i+1),(j+1,i)): N[a,b]+=g
        N/=np.maximum(1e-9,np.linalg.norm(N,axis=2,keepdims=True)); lu=np.linalg.norm(P[0][-1]-P[0][0]); lv=np.linalg.norm(P[-1][0]-P[0][0]); k=uvk/METRES.get(TILE[layer(lay)],1)
        if n is not None and np.dot(N.sum((0,1)),V(n,float))<0: N=-N
        s.group+=1
        for j in range(nv):
            for i in range(nu):
                q=((j,i),(j,i+1),(j+1,i+1),(j+1,i)); p=[P[a][b] for a,b in q]; nn=[N[a,b] for a,b in q]
                uv=[(uvbox[0]+(uvbox[2]-uvbox[0])*b/nu,uvbox[1]+(uvbox[3]-uvbox[1])*a/nv) if uvbox else (b/nu*lu*k,(a/nv*lv+uvo)*k) for a,b in q]; g=sum(nn); s.face(p,lay,tint,0,uv,n=g,nn=nn)
                if two: s.face(p,lay,tint,0,uv,n=-g,nn=[-w for w in nn])
        s.group+=1
    # a picture from a sign sheet on a flat board: (x,y,w,h) in the 1024 sheet
    def sign(s,sheet,px,cx,cy,z,w,h=None,face='s',em=0,tint=(1,1,1),depth=0,back='plain',btint=(.12,.12,.13)):
        x,y,pw,ph=px; h=h or w*ph/pw; e=1.5; u0,u1,v1,v0=(x+e)/1024,(x+pw-e)/1024,1-(y+e)/1024,1-(y+ph-e)/1024; n={'s':(0,0,-1),'n':(0,0,1),'e':(1,0,0),'w':(-1,0,0)}[face]
        r={'s':(1,0,0),'n':(-1,0,0),'e':(0,0,1),'w':(0,0,-1)}[face]; r=V(r,float); c=V({'s':(cx,cy,z),'n':(cx,cy,z),'e':(z,cy,cx),'w':(z,cy,cx)}[face],float); up=V((0,1.,0)); a=c-r*w/2-up*h/2; b=c+r*w/2-up*h/2; f=V(n,float)*(depth+.004)
        s.face([a+f,b+f,b+up*h+f,a+up*h+f],'sign%d'%sheet,tint,em,[(u0,v0),(u1,v0),(u1,v1),(u0,v1)],n=n)
        if depth:
            lo=np.minimum(a-V(n)*0,b+up*h)-np.abs(r)*.03-up*.03; hi=np.maximum(a,b+up*h)+np.abs(r)*.03+up*.03; lo2=np.minimum(lo,lo+V(n)*depth); hi2=np.maximum(hi,hi+V(n)*depth); s.box(*lo2,*hi2,back,btint)
    # ---- what stops people and bullets ----  flags 1: people, 2: bullets
    def sol(s,x0,y0,z0,x1,y1,z1,mat='stone',flags=3):
        R,T=s.stack[-1]; k=np.linalg.norm(R,axis=0); c=R@V(((x0+x1)/2,(y0+y1)/2,(z0+z1)/2))+T; h=V((abs(x1-x0)/2,abs(y1-y0)/2,abs(z1-z0)/2))*k; Q=R/k; s.solid.append(dict(c=c.tolist(),h=h.tolist(),r=Q.T.reshape(-1).tolist(),m=mat,f=flags,k='box'))
    def slab(s,a,b,c,d,t,mat='stone',flags=2):       # a leaning plate given by its four top corners (bullets only)
        a,b,c,d=[s.W(p) for p in (a,b,c,d)]; u=(b-a+c-d)/2; v=(d-a+c-b)/2; n=np.cross(u,v); n/=np.linalg.norm(n); n=n if n[1]>0 else -n; U=u/np.linalg.norm(u); W=np.cross(U,n); m=(a+b+c+d)/4-n*t/2; hu=max(abs(np.dot(p-m,U)) for p in(a,b,c,d)); hw=max(abs(np.dot(p-m,W)) for p in(a,b,c,d))
        s.solid.append(dict(c=m.tolist(),h=[hu,t/2,hw],r=np.array([U,n,W]).reshape(-1).tolist(),m=mat,f=flags,k='box'))
    def ramp(s,x0,z0,x1,z1,y0,y1,ax,mat='stone'):     # the way up a flight of stairs: height goes from y0 to y1 along ax ('+x','-x','+z','-z')
        s.solid.append(dict(c=[(x0+x1)/2,0,(z0+z1)/2],h=[abs(x1-x0)/2,0,abs(z1-z0)/2],r=[y0,y1,'+x -x +z -z'.split().index(ax)],m=mat,f=3,k='ramp'))
    def light(s,kind,p,power,c,size=.1,aim=None,cone=None,halo=0,name=''):
        s.lamps.append(dict(kind=kind,p=s.W(p).tolist(),w=power,c=list(c),size=size,aim=None if aim is None else s.W(aim).tolist(),cone=cone,name=name))
        if halo: s.glow.append(dict(p=s.W(p).tolist(),c=list(c),r=halo))
