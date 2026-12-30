# SEVENTH DOOR STREET: one small street in Chennai on Deepavali night. Three ways from end to end (road, back lane with the old
# house, passage with the terrace above it) and seven doors. Only shapes here; light and baking are in scene.py.
import numpy as np, math, random
from kit import *
K=Kit(); R=random.Random(7); box=K.box
WHITE=(1,1,1); DK=(.10,.10,.11); STEEL=(.42,.43,.45); BLACK=(.035,.035,.04); CEM=(.78,.76,.72); TEAK=(.75,.52,.38); DTEAK=(.42,.27,.2)
LIB=None; CELLS=None
def library(path):
    global LIB,CELLS; LIB=np.load(path+'/props.npz'); CELLS=LIB['cells']
def library2(path):       # more things, on a sheet of their own (atlas5): the harbour's
    global LIB,CELLS; q=np.load(path+'/props.npz'); n=len(CELLS); c=q['cells'].copy(); c[:,0]+=5; L={k:LIB[k] for k in LIB if k!='cells'}
    for k in q:
        if k!='cells': L[k]=q[k]+n if k.endswith('_c') else q[k]
    LIB=L; CELLS=np.concatenate([CELLS,c])
SIZE={}
def prop(name,x,y,z,yaw=0,k=1,c='metal',tint=(1,1,1),flags=3,only=None,roll=0,pitch=0,shrink=1.0,h=None):
    P,N,U,C=LIB[name+'_p'],LIB[name+'_n'],LIB[name+'_u'],LIB[name+'_c']
    if only is not None: t=np.isin(C,[sorted(set(C.tolist()))[i] for i in only]); q=np.repeat(t,3); P,N,U,C=P[q],N[q],U[q],C[t]
    lo,hi=P.min(0),P.max(0); mid=V(((lo[0]+hi[0])/2,lo[1],(lo[2]+hi[2])/2)); P=P-mid
    if h: k=h/(hi[1]-lo[1])
    with K.at(x,y,z,yaw,k,pitch,roll):
        for i in range(len(C)):
            s,cx,cy,cz=CELLS[C[i]]; p=P[i*3:i*3+3]; e=1/1024
            uv=[((cx+2+min(1,max(0,u))*(cz-4))*e,1-(cy+2+(1-min(1,max(0,v)))*(cz-4))*e) for u,v in U[i*3:i*3+3]]; K.face(p,'atlas%d'%s,tint,0,uv,n=N[i*3:i*3+3].sum(0),nn=list(N[i*3:i*3+3]))
        if c: w=(hi-lo)/2*shrink; K.sol(-w[0],0,-w[2],w[0],(hi-lo)[1],w[2],c,flags)
# a point on a wall: a = along it, y, d = out of it. face: the side it looks to
def on(face,wall,a,y,d):
    return {'s':(a,y,wall-d),'n':(a,y,wall+d),'e':(wall+d,y,a),'w':(wall-d,y,a)}[face]
def wbox(face,wall,a0,a1,y0,y1,d0,d1,lay,tint=WHITE,skip='',c=None,em=0):
    p=on(face,wall,a0,y0,d0); q=on(face,wall,a1,y1,d1); inner={'s':'n','n':'s','e':'w','w':'e'}[face]; box(*p,*q,lay,tint,skip=skip+(inner if d0<=.001 else ''),c=c,em=em)
def wquad(face,wall,a0,a1,y0,y1,d,lay,tint=WHITE,em=0,uv=None):
    n={'s':(0,0,-1),'n':(0,0,1),'e':(1,0,0),'w':(-1,0,0)}[face]; K.face([on(face,wall,a0,y0,d),on(face,wall,a1,y0,d),on(face,wall,a1,y1,d),on(face,wall,a0,y1,d)],lay,tint,em,uv,n=n)
def window(face,wall,a,y,w=1.2,h=1.3,lit=None,frame=(.18,.34,.33),shade=True,bars=True,leaf=None,sill=True):
    a0,a1=a-w/2,a+w/2; wquad(face,wall,a0,a1,y,y+h,.012,'plain',lit or (.035,.045,.06),1 if lit else 0); f=.07
    for q in((a0-f,a0,y-f,y+h+f),(a1,a1+f,y-f,y+h+f)): wbox(face,wall,*q,0,.07,'wood2',tuple(2.2*c for c in frame))
    for q in((a0,a1,y-f,y),(a0,a1,y+h,y+h+f),(a0,a1,y+h*.68,y+h*.68+.045)): wbox(face,wall,*q,0,.06,'wood2',tuple(2.2*c for c in frame))
    wbox(face,wall,a-.02,a+.02,y,y+h,0,.05,'wood2',tuple(2.2*c for c in frame))
    if bars:
        n=max(3,int(w/.14))
        for i in range(1,n): b=a0+w*i/n; wbox(face,wall,b-.007,b+.007,y,y+h,.05,.064,'plain',(.05,.05,.05),skip='du')
    if leaf:       # shutters, open against the wall
        for s in(-1,1): e=a0-f if s<0 else a1+f; wbox(face,wall,min(e,e+s*w*.5),max(e,e+s*w*.5),y-.02,y+h+.02,.0,.045,'wood2',tuple(2.4*c for c in leaf)); [wbox(face,wall,min(e+s*.05,e+s*(w*.5-.05)),max(e+s*.05,e+s*(w*.5-.05)),y+h*(.06+.32*i),y+h*(.06+.32*i)+h*.24,.045,.06,'wood2',tuple(1.7*c for c in leaf)) for i in range(3)]
    if sill: wbox(face,wall,a0-.14,a1+.14,y-.15,y-.07,0,.14,'conc',CEM)
    if shade: wbox(face,wall,a0-.22,a1+.22,y+h+.16,y+h+.24,0,.52,'conc',CEM)
def plaindoor(face,wall,a,y,w=.95,h=2.05,paint=(.13,.28,.42),double=False):
    f=.09; wbox(face,wall,a-w/2-f,a-w/2,y,y+h+f,0,.09,'wood2',(1.3,1.1,1)); wbox(face,wall,a+w/2,a+w/2+f,y,y+h+f,0,.09,'wood2',(1.3,1.1,1)); wbox(face,wall,a-w/2,a+w/2,y+h,y+h+f,0,.09,'wood2',(1.3,1.1,1)); n=2 if double else 1; t=tuple(2.3*c for c in paint)
    for i in range(n):
        u0=a-w/2+w*i/n; u1=u0+w/n; wquad(face,wall,u0,u1,y,y+h,.02,'wood2',t)
        for v0,v1 in((.07,.44),(.50,.93)): wbox(face,wall,u0+.09,u1-.09,y+h*v0,y+h*v1,.02,.045,'wood2',tuple(.8*c for c in t))
    wbox(face,wall,a+(.04 if double else w/2-.13),a+(.07 if double else w/2-.10),y+1.0,y+1.14,.02,.075,'plain',(.75,.6,.25)); wbox(face,wall,a-w/2-.2,a+w/2+.2,y-.12,y,0,.34,'conc',CEM)
def shutter(face,wall,a0,a1,y0,y1,tint=(.55,.6,.66)):      # a rolled-down shop shutter
    n=int((y1-y0)/.11)
    for i in range(n):
        v=y0+(y1-y0)*i/n; w=(y1-y0)/n; A,B,C,D=[on(face,wall,*q) for q in((a0,v,.03),(a1,v,.03),(a1,v+w*.8,.075),(a0,v+w*.8,.075))]; nn={'s':(0,.3,-1),'n':(0,.3,1),'e':(1,.3,0),'w':(-1,.3,0)}[face]; K.face([A,B,C,D],'smooth',tint,n=(nn[0],-.4,nn[2])); E,F=on(face,wall,a1,v+w,.03),on(face,wall,a0,v+w,.03); K.face([D,C,E,F],'smooth',tint,n=(0,1,0))
    for q in((a0-.09,a0,y0,y1+.1),(a1,a1+.09,y0,y1+.1)): wbox(face,wall,*q,0,.12,'smooth',(.4,.43,.47))
    wbox(face,wall,a0-.09,a1+.09,y1,y1+.34,0,.26,'smooth',(.42,.45,.5))
def pipe(face,wall,a,y0,y1,r=.05,tint=(.55,.55,.56)):
    K.cyl(on(face,wall,a,y0,r+.03),on(face,wall,a,y1,r+.03),r,7,'plain',tint,cap='u'); [K.cyl(on(face,wall,a,y,r+.03),on(face,wall,a,y+.09,r+.03),r*1.25,7,'plain',tint) for y in np.arange(y0+.7,y1-.3,1.6)]
def meter(face,wall,a,y): wbox(face,wall,a-.17,a+.17,y,y+.42,0,.14,'plain',(.5,.52,.5)); wbox(face,wall,a-.09,a+.09,y+.2,y+.34,.14,.15,'plain',(.08,.09,.1)); K.tube([on(face,wall,a,y,.06),on(face,wall,a+.02,y-.5,.04),on(face,wall,a-.05,y-1.1,.03)],.012,5,'plain',BLACK)
def cable(a,b,sag=.35,r=.011,n=9,tint=BLACK): a,b=V(a,float),V(b,float); K.tube([a+(b-a)*t-V((0,sag*4*t*(1-t),0)) for t in np.linspace(0,1,n)],r,3,'plain',tint)
def bulbs(a,b,n,sag=.5,cols=((1,.35,.08),(1,.75,.2),(.2,.9,.35),(.25,.5,1),(1,.18,.35)),power=0,r=.034,halo=.24):
    a,b=V(a,float),V(b,float); cable(a,b,sag,.009,max(7,n//2)); 
    for i in range(n):
        t=(i+.5)/n; p=a+(b-a)*t-V((0,sag*4*t*(1-t)+.055,0)); c=cols[i%len(cols)]
        with K.at(*p): K.lathe([(0.0,-r*1.35),(r,-r*.15),(r*.35,r*1.2)],5,'plain',c,em=1,smooth=False)
        K.glow.append(dict(p=p.tolist(),c=list(c),r=halo,k=.55)); 
        if power: K.light('POINT',p,power,c,.03)
def tubelight(face,wall,a,y,w=1.2,c=(.82,.95,1),power=26,d=.09):
    wbox(face,wall,a-w/2-.04,a+w/2+.04,y-.03,y+.05,0,.05,'plain',(.7,.7,.7)); K.cyl(on(face,wall,a-w/2,y,d),on(face,wall,a+w/2,y,d),.016,6,'plain',c,em=1)
    for i in range(3): K.light('POINT',on(face,wall,a+(i-1)*w*.33,y,d+.06),power/3,c,.05)
    K.glow.append(dict(p=list(on(face,wall,a,y,d+.02)),c=list(c),r=.95,k=.5,w=w))
def diya(x,y,z,power=.35):        # a small clay lamp
    with K.at(x,y,z): K.lathe([(.018,0),(.034,.004),(.046,.02),(.049,.026),(.036,.02),(.0,.014)],8,'plain',(.55,.25,.13)); K.lathe([(.004,.022),(.010,.034),(.006,.052),(.001,.066)],5,'plain',(1,.62,.2),em=1)
    K.light('POINT',(x,y+.09,z),power,(1,.45,.13),.02); K.glow.append(dict(p=list(K.W((x,y+.05,z))),c=[1,.5,.16],r=.20,k=.8,f=1))
def garland(a,b,sag=.12,r=.032,n=11,c1=(1,.42,.03),c2=(1,.75,.08)):
    a,b=V(a,float),V(b,float)
    for i in range(n):
        t0,t1=i/n,(i+1)/n; p,q=[a+(b-a)*t-V((0,sag*4*t*(1-t),0)) for t in(t0,t1)]; m=(p+q)/2; K.tube([p,m,q],[r*.72,r*1.12,r*.72],6,'plain',c1 if i%2 else c2)
def leaves(face,wall,a0,a1,y,d=.05,n=None,l=.17):      # mango leaves on a string over a door
    n=n or int((a1-a0)/.09)
    for i in range(n): a=a0+(a1-a0)*(i+.5)/n; w=.032; j=R.uniform(-.02,.02); K.face([on(face,wall,a-w*.4,y,d),on(face,wall,a+w*.4,y,d),on(face,wall,a+w+j,y-l*.55,d+.02),on(face,wall,a+j,y-l,d+.015),on(face,wall,a-w+j,y-l*.55,d+.01)][:5:1][:4],'plain',(.12,.34,.08) if i%3 else (.2,.42,.1),n=on(face,0,0,0,1) if face in'sn' else on(face,0,0,0,1))
def parapet(x0,z0,x1,z1,y,h=.95,t=.16,lay='white',tint=WHITE,c='stone'):
    ax='x' if abs(x1-x0)>abs(z1-z0) else 'z'
    if ax=='x': K.wall('x',min(x0,x1),max(x0,x1),z0,t,y,y+h,lay,tint,c=c); box(min(x0,x1)-.02,y+h,z0-t/2-.05,max(x0,x1)+.02,y+h+.07,z0+t/2+.05,'conc',CEM)
    else: K.wall('z',min(z0,z1),max(z0,z1),x0,t,y,y+h,lay,tint,c=c); box(x0-t/2-.05,y+h,min(z0,z1)-.02,x0+t/2+.05,y+h+.07,max(z0,z1)+.02,'conc',CEM)
def jali(x0,x1,y,z,h=.8,t=.09,tint=(.9,.88,.84),ax='x'):   # a balcony wall of cement blocks with holes
    n=max(1,round((x1-x0)/.34)); m=max(1,round(h/.34)); w=(x1-x0)/n; g=h/m
    P=(lambda a,b,c,d,e,f:box(a,b,c,d,e,f,'conc',tint)) if ax=='x' else (lambda a,b,c,d,e,f:box(c,b,a,f,e,d,'conc',tint))
    for i in range(n+1): P(x0+i*w-.025,y,z-t/2,x0+i*w+.025,y+h,z+t/2)
    for j in range(m+1): P(x0,y+j*g-.025,z-t/2,x1,y+j*g+.025,z+t/2)
    for i in range(n):
        for j in range(m): c=(x0+(i+.5)*w,y+(j+.5)*g); P(c[0]-.02,c[1]-g*.32,z-t*.35,c[0]+.02,c[1]+g*.32,z+t*.35); P(c[0]-w*.32,c[1]-.02,z-t*.35,c[0]+w*.32,c[1]+.02,z+t*.35)
    P(x0-.04,y+h,z-t/2-.03,x1+.04,y+h+.08,z+t/2+.03)
    K.sol(*((x0,y,z-t/2,x1,y+h+.08,z+t/2) if ax=='x' else (z-t/2,y,x0,z+t/2,y+h+.08,x1)),'stone')
def aircon(face,wall,a,y):
    wbox(face,wall,a-.42,a+.42,y,y+.58,.06,.38,'plain',(.62,.62,.58)); wbox(face,wall,a-.40,a+.40,y+.03,y+.55,.38,.392,'plain',(.5,.5,.47)); c=on(face,wall,a-.1,y+.29,.395); d=V(on(face,wall,a-.1,y+.29,1.395))-V(c); K.cyl(c,V(c)+d*.012,.225,16,'plain',(.05,.05,.055)); [K.cyl(V(c)+d*(.013),V(c)+d*.02,r,16,'plain',(.35,.35,.34),r2=r*.985,cap='') for r in(.21,.14,.07)]
    for s in(-1,1): wbox(face,wall,a+s*.3-.02,a+s*.3+.02,y-.05,y,0,.42,'rust',(.7,.6,.55))
    K.tube([on(face,wall,a+.38,y+.1,.2),on(face,wall,a+.52,y-.1,.05),on(face,wall,a+.52,y-1.2,.04)],.018,5,'plain',(.8,.8,.78))
def cloth(x0,x1,y,z,items,ax='x'):             # washing on a line
    f=(lambda a,b,c:(a,b,c)) if ax=='x' else (lambda a,b,c:(c,b,a)); cable(f(x0,y,z),f(x1,y,z),.10,.006)
    x=x0+.25
    for w,h,c in items:
        ph=R.uniform(0,6); g=.3*c[0]+.59*c[1]+.11*c[2]; c=tuple(.62*g+.38*q+.06 for q in c)       # washed out: nothing on the line shines more than a fighter
        if x+w>x1-.1: break
        K.sheet(lambda u,v,x=x,w=w,h=h,ph=ph:f(x+u*w,y-.09-v*h,z+.05*math.sin(u*9+ph)*v+.03*math.sin(v*5+ph)),6,4,'plain',c,uvk=2); x+=w+R.uniform(.05,.2)
# ---------------------------------------------------------------- one of the seven doors
DIM=1.0       # by day the lanterns are weaker
def lantern(x,y,z,power,c=(1,.62,.26)):
    power*=DIM
    with K.at(x,y,z): K.lathe([(.02,.26),(.10,.20),(.105,.19)][::-1],8,'plain',(.55,.40,.15)); K.lathe([(.075,0),(.095,.02),(.095,.17),(.08,.19)],8,'plain',(1,.72,.36),em=1); K.lathe([(.03,-.05),(.085,-.01),(.085,.0)],8,'plain',(.55,.40,.15))
    K.light('POINT',(x,y-.06,z),power,c,.08); K.glow.append(dict(p=K.W((x,y+.09,z)).tolist(),c=list(c),r=.75,k=.7))
def seven(n,face,wall,a,y,paint):
    w,h=1.5,2.35; f=.17; w_=lambda q:K.W(q).tolist(); d=dict(n=n,face=face,wall=wall,a=a,y=y,p=w_(on(face,wall,a,y,.0)),out=(K.W(on(face,wall,a,y,1))-K.W(on(face,wall,a,y,0))).tolist()); K.doors.append(d)       # (a door can stand on something that is placed: a boat)
    t=(1.02,.90,.76)
    for s in(-1,1):      # posts with rings and a foot
        e=a+s*(w/2+f/2); wbox(face,wall,e-f/2,e+f/2,y,y+h,0,.17,'wood',t); wbox(face,wall,e-f/2-.03,e+f/2+.03,y,y+.32,0,.2,'wood',tuple(.8*c for c in t))
        for q in(.55,1.15,1.75): wbox(face,wall,e-f/2-.012,e+f/2+.012,y+q,y+q+.05,0,.185,'plain',(.72,.5,.16))
        wbox(face,wall,e-s*f/2-.012,e-s*f/2+.012,y+.32,y+h,.12,.165,'plain',(1,1,1),em=0)
    wbox(face,wall,a-w/2-f-.1,a+w/2+f+.1,y+h,y+h+.26,0,.22,'wood',t); wbox(face,wall,a-w/2-f-.17,a+w/2+f+.17,y+h+.26,y+h+.34,0,.27,'wood',tuple(.8*c for c in t))
    for i in(3,4,5): q=a-w/2-f+.05+(w+2*f-.1)*i/8; wbox(face,wall,q-.04,q+.04,y+h+.07,y+h+.19,.22,.245,'plain',(.72,.5,.16))
    pts=[on(face,wall,a+(w/2+f)*math.cos(q),y+h+.34+.42*math.sin(q),.12) for q in np.linspace(0,math.pi,11)]; K.tube(pts,.055,6,'wood',t); c=on(face,wall,a,y+h+.34,.05); ring=[on(face,wall,a+(w/2+f)*math.cos(q),y+h+.34+.42*math.sin(q),.05) for q in np.linspace(0,math.pi,11)]
    for p,q in zip(ring,ring[1:]): K.face([c,p,q],'wood',tuple(.62*v for v in t),n=V(on(face,wall,a,0,1))-V(on(face,wall,a,0,0)))
    wbox(face,wall,a-w/2-.3,a+w/2+.3,y-.02,y+.045,0,.5,'conc',(.62,.54,.47)); garland(on(face,wall,a-w/2-f,y+h+.02,.26),on(face,wall,a+w/2+f,y+h+.02,.26),.2,n=17); leaves(face,wall,a-w/2,a+w/2,y+h-.0,.2,l=.15)
    for s in(-1,1): garland(on(face,wall,a+s*(w/2+f),y+h+.02,.26),on(face,wall,a+s*(w/2+f+.02),y+h-.75,.24),0,n=7); diya(*on(face,wall,a+s*(w/2+.36),y+.0,.36),.5)
    if n not in(4,7):
        for s in(-1,1): e=a+s*(w/2+f+.36); q=on(face,wall,e,y+2.12,.30); K.tube([on(face,wall,e,y+2.62,0),on(face,wall,e,y+2.66,.2),on(face,wall,e,y+2.60,.30),on(face,wall,e,y+2.40,.30)],.014,5,'plain',(.10,.09,.08)); lantern(*q,17,(1,.58,.24))
    for s in(-1,1): K.sol(*on(face,wall,a+s*(w/2+f/2)-f/2,y,0),*on(face,wall,a+s*(w/2+f/2)+f/2,y+h,.17),'wood')
    # the two leaves (the game turns them, so each has its own name and its own hinge)
    pt=tuple(2.6*c for c in paint); dk=tuple(1.7*c for c in paint); br=(.78,.56,.20); g=K.tag; d['hinge']=[]; d['w']=w; d['h']=h; d['leaf']=[]
    for s in(-1,1):
        K.tag='leaf%d%s'%(n,'a' if s<0 else 'b'); d['leaf'].append(K.tag); d['hinge'].append(w_(on(face,wall,a+s*(w/2-.004),y,.105))); e0,e1=sorted((a+s*.006,a+s*(w/2-.004))); y0,y1=y+.05,y+h-.004; wbox(face,wall,e0,e1,y0,y1,.045,.085,'wood2',pt)
        for q0,q1 in((e0,e0+.075),(e1-.075,e1)): wbox(face,wall,q0,q1,y0,y1,.085,.103,'wood2',dk)
        for v0,v1 in((y0,y0+.13),(y+.70,y+.80),(y+1.42,y+1.52),(y1-.10,y1)): wbox(face,wall,e0+.075,e1-.075,v0,v1,.085,.103,'wood2',dk)
        for v0,v1 in((y0+.19,y+.64),(y+.86,y+1.36),(y+1.58,y1-.16)):
            m0,m1=e0+.135,e1-.135; A=[on(face,wall,*q) for q in((m0,v0,.086),(m1,v0,.086),(m1,v1,.086),(m0,v1,.086))]; B=[on(face,wall,*q) for q in((m0+.06,v0+.06,.112),(m1-.06,v0+.06,.112),(m1-.06,v1-.06,.112),(m0+.06,v1-.06,.112))]; o=V(d['out'])
            K.face(B,'wood2',pt,n=o); c=sum(A)/4 if 0 else (V(A[0])+V(A[2]))/2
            for i in range(4): K.face([A[i],A[(i+1)%4],B[(i+1)%4],B[i]],'wood2',tuple(1.15*q for q in pt),n=(V(A[i])+V(A[(i+1)%4]))/2-c+o*.35)
            for u,v in((m0-.03,v0-.03),(m1+.03,v0-.03),(m1+.03,v1+.03),(m0-.03,v1+.03)): p=V(on(face,wall,u,v,.103)); K.cyl(p,p+o*.018,.021,7,'plain',br,r2=.006,cap='')
        hx=a+s*.115; p=V(on(face,wall,hx,y+1.10,.103)); K.cyl(p,p+o*.03,.036,9,'plain',br,r2=.02,cap='u'); side=V(on(face,wall,1,0,0))-V(on(face,wall,0,0,0)); K.tube([p+o*.034+side*math.sin(t)*.062-V((0,.062-math.cos(t)*.062,0)) for t in np.linspace(0,2*math.pi,13)],.009,5,'plain',br)
        K.tag=g
    d['lamps']=[[w_(on(face,wall,a-w/2-f+.05+(w+2*f-.1)*i/8,y+h+.13,.262)) for i in q] for q in((0,1,2),(8,7,6))]
    K.decal.append(dict(k='kolam%d'%(n%2),p=w_(on(face,wall,a,y+.004 if n==4 or n==7 else y+.012,1.35)),w=1.9,yaw=0)); return d
def plant(x,y,z,h=2.4,n=8,lean=(0,0)):        # a banana plant, tied to a gate for the festival
    K.tube([(x,y,z),(x+lean[0]*.5,y+h*.5,z+lean[1]*.5),(x+lean[0],y+h*.72,z+lean[1])],[.085,.075,.055],8,'plain',(.36,.46,.22)); top=V((x+lean[0],y+h*.70,z+lean[1]))
    for i in range(n):
        an=i*2.4+R.uniform(-.3,.3); l=h*R.uniform(.42,.6); up=R.uniform(.5,1.15) if i%3 else 1.5; w=.17*h/2.4*R.uniform(.85,1.2); dr=R.uniform(.5,1.0); d=V((math.cos(an),0,math.sin(an))); sd=V((-d[2],0,d[0])); c=(.16+.05*R.random(),.38+.08*R.random(),.09)
        def leaf(u,v,d=d,sd=sd,l=l,up=up,w=w,dr=dr): s=v; q=w*math.sin(min(1,s*1.08+.06)*math.pi)**.6; b=top+d*l*(s*.95)+V((0,l*(up*s-dr*1.35*s*s),0)); return b+sd*(u-.5)*2*q+V((0,-abs(u-.5)*q*.7,0))
        K.sheet(leaf,2,6,'plain',c)
def palm(x,y,z,h=9,n=13,k=1):
    lx,lz=R.uniform(-.9,.9),R.uniform(-.7,.7); K.tube([(x+lx*t*t,y+h*t,z+lz*t*t) for t in np.linspace(0,1,7)],[.2,.17,.15,.14,.13,.12,.13],7,'wood2',(1.5,1.4,1.25)); top=V((x+lx,y+h,z+lz))
    for i in range(n):
        an=i*2.399; l=2.9*k*R.uniform(.85,1.1); up=R.uniform(-.1,1.0); d=V((math.cos(an),0,math.sin(an))); sd=V((-d[2],0,d[0])); c=(.10,.2+.06*R.random(),.07)
        for s in(-1,1):
            def fr(u,v,s=s,d=d,sd=sd,l=l,up=up): b=top+d*l*v+V((0,l*(up*v-1.05*v*v),0)); q=.42*k*math.sin(min(1,v*.95+.08)*math.pi)**.7; return b+(sd*s*u-V((0,u*.55,0)))*q
            K.sheet(fr,1,6,'plain',c)
# what a bullet flies through: strings, bulbs, flowers, leaves, washing (the numbers of their faces are kept in K.thin)
K.thin=[]
def _thin(fn,sheets=False):
    def g(*a,**k):
        if not sheets: i=len(K.f); r=fn(*a,**k); K.thin.append((i,len(K.f))); return r
        old=K.sheet
        def sh(*q,**w): i=len(K.f); old(*q,**w); K.thin.append((i,len(K.f)))
        K.sheet=sh
        try: return fn(*a,**k)
        finally: del K.sheet
    return g
for _n in('cable','bulbs','garland','leaves','cloth','diya'): globals()[_n]=_thin(globals()[_n])
for _n in('plant','palm'): globals()[_n]=_thin(globals()[_n],True)
