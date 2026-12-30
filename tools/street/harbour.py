# THE HARBOUR: a fishing harbour of Chennai one hour after sunrise. The sea lies in the north. Middle: the ice factory with a flat roof that
# two stairs lead to. West: the fish auction hall. East: containers and the net store. North: the quay with three boats that can be boarded.
# South: the harbour road, the office and the cold store. Seven doors, the same rules as in the street.
from street import *
import street
from vehicles import *
from map import tank,dish,sack,heap,barricade
kit_=__import__('kit')
kit_.SRC['deck']='old_planks_02'; kit_.METRES.update(deck=1.7,cont=1.75,hull=1.5,net=1.5)
street.DIM=.45
AREA=dict(x0=-35,x1=35,z0=-20,z1=19)       # where people can be; boats fill the rest up to z 19
SEA=-1.75; TOP=3.6; DECK=.95
SPOTS={}                                   # places the game asks for by name: x,y,z,yaw
WASH=(.96,.94,.88); TEAL=(.42,.60,.60); OCH=(.86,.74,.54); BRK=(.86,.76,.70); STEELB=(.46,.52,.54); ROPE=(.66,.56,.40)
BLUE=(.42,.56,.66); RED=(.66,.40,.34); YEL2=(.80,.70,.44); GRN=(.42,.58,.50); CREAM=(.90,.86,.76); GREY=(.62,.64,.64)
def ground():
    c=(.80,.79,.75)
    for i in range(14):
        x=-35+i*5
        for z0,z1,l,t in((5.6,9.3,'foot',(.96,.93,.88)),(9.3,13,'foot',(.90,.88,.85)),(-7,-10.5,'asphalt',(1.05,1.04,1.02)),(-10.5,-14,'asphalt',(1.05,1.04,1.02)),(-14,-20,'mud',(1.0,.95,.88)),(-7,-.7,'floor2',c),(-.7,5.6,'floor2',c)): box(x,-.3,min(z0,z1),x+5,0,max(z0,z1),l,t,skip='wesnd')
    K.sol(-40,-1,-25,40,0,13,'stone')
    # kerb between the yard and the harbour road
    for i in range(58):
        x=-29+i*1.0; 
        if abs(abs(x+.5)-13.5)<1.6: continue
        box(x+.01,0,-7.12,x+.98,.12,-6.88,'conc',(.74,.72,.67) if i%2 else (.36,.36,.36),skip='d')
    # the edge of the quay: a thick beam, bollards, tyres, posts with a chain so that nobody walks into the sea
    for i in range(14): x=-35+i*5; box(x,0,12.55,x+5,.16,13.02,'conc',(.80,.78,.73),skip='wed'); box(x,-3.2,12.9,x+5,0,13.02,'conc',(.40,.42,.40),skip='wesdu')
    K.sol(-35,0,12.55,35,.16,13.02,'stone')
    for x in(-32.5,-25,-19.4,-11.6,-3,3,11.6,19.4,25,32.5): bollard(x,12.2)
    for x in np.arange(-34,35,2.4):
        if any(abs(x-q)<1.5 for q in(-22,22,-5.2,5.2)): continue
        tyre(x,-.55,13.12)
    gaps=((-22.64,-21.36),(-5.84,-4.56),(4.56,5.84),(21.36,22.64)); a=-35.
    for g0,g1 in(*gaps,(35.,35.)):
        n=max(1,round((g0-a)/2.0)); K.sol(a,0,12.72,g0,6,12.9,'metal',1)
        for i in range(n+1):
            x=a+(g0-a)*i/n; K.cyl((x,.14,12.8),(x,1.02,12.8),.035,6,'plain',(.74,.66,.46) if i%2 else (.40,.42,.43),cap='u')
            if i<n:
                x1=a+(g0-a)*(i+1)/n
                for h in(.96,.58): cable((x,h,12.8),(x1,h,12.8),.10,.014,5,(.32,.32,.33))
        a=g1
    for i,(x,z,s,k) in enumerate(((-12,7.4,1.7,'oil'),(9,8.6,1.5,'oil'),(-6,-10,1.8,'oil'),(17,-9.4,1.7,'oil'),(-20,-11.6,1.6,'crack'),(4,10.4,1.8,'crack'),(-27,8.8,1.6,'crack'),(26,-12,1.8,'crack'),(2.4,-8.4,1.6,'crack'),(-14.5,-3,1.4,'oil'),(15,3.4,1.5,'crack'))): K.decal.append(dict(k=k,p=[x,.006,z],w=s,yaw=41*i))
def bollard(x,z):
    with K.at(x,0,z): K.lathe([(.20,0),(.20,.05),(.13,.09),(.12,.34),(.17,.40),(.19,.46),(.15,.53),(.03,.56)],12,'plain',(.30,.31,.32)); K.sol(-.17,0,-.17,.17,.55,.17,'metal')
def tyre(x,y,z,yaw=0,pitch=90,r=.36,w=.13):
    with K.at(x,y,z,yaw,1,pitch):
        a=[]; 
        for i in range(12): t=i*math.pi/6; a.append([((r+w*math.cos(q))*math.cos(t),w*.9*math.sin(q),(r+w*math.cos(q))*math.sin(t)) for q in np.arange(6)*math.pi/3])
        a.append(a[0]); g=K.group; K.ring(a,'plain',(.075,.075,.078),closed=True)
# ------------------------------------------------------------ boats
def rope(a,b,sag=.4,r=.018): cable(a,b,sag,r,9,ROPE)
def spans(a,b,cuts):       # a..b without the pieces in cuts
    o=[]; x=a
    for p,q in sorted(cuts):
        if p>x: o.append((x,p))
        x=max(x,q)
    if x<b: o.append((x,b))
    return o
def hull(L,B,deck,bul,paint,stripe,bottom=SEA-.5,flare=.9,bow=1.0,inner=(.70,.72,.70),n=16,wood=True,deckt=(1.0,.94,.86),gates=()):
    # bow towards +x; the origin stands at the height of the quay, in the middle. gates: where the side towards -z is open (for a gangway)
    U=np.linspace(0,1,n+1); hb=lambda u:B/2*(.80+.20*min(1,u/.18))*(1 if u<.58 else max(.02,1-((u-.58)/.42)**2.3)); sheer=lambda u:deck+bul+bow*max(0,(u-.45)/.55)**2+.16*max(0,(.2-u)/.2); X=lambda u,h:-L/2+L*u*(1-.0)+(.55*flare*max(0,(u-.55)/.45)**1.5)*(h-SEA)*.55
    prof=((1,1.0),(.62,.975),(.30,.90),(0,.70)); gt=[((g-GATE+L/2)/L,(g+GATE+L/2)/L) for g in gates]; D0=deck-.03
    def at(s,u,h): v=(sheer(u)-h)/(sheer(u)-bottom); q=np.interp(1-v,[p[0] for p in prof][::-1],[p[1] for p in prof][::-1]); return (X(u,h),h,s*hb(u)*q)
    H=bul+.03; low=lambda s,v0,v1:(lambda u,v:at(s,u,D0*(1-(v0+(v1-v0)*v))+bottom*(v0+(v1-v0)*v)))
    for s in(-1,1):
        for (v0,v1),(l,t,m) in zip(((0,.035),(.035,.075),(.075,.5),(.5,1)),(('hull',paint,1),('plain',CREAM,1),('hull',paint,2),('hull',paint,1))): K.sheet(low(s,v0,v1),n,m,l,t,two=False,n=(0,0,s),uvo=H+v0*(D0-bottom))
        for a,b in spans(0,1,gt if s<0 else []):      # the part above the deck
            k=max(1,round((b-a)*n)); up=lambda v0,v1,a=a,b=b:(lambda u,v:(lambda w,q:at(s,w,sheer(w)*(1-q)+D0*q))(a+(b-a)*u,v0+(v1-v0)*v))
            for (v0,v1),(l,t) in zip(((0,.44),(.44,.80),(.80,1)),(('hull',paint),('plain',stripe),('hull',paint))): K.sheet(up(v0,v1),k,1,l,t,two=False,n=(0,0,s),uvo=v0*H)
            K.sheet(lambda u,v,s=s,a=a,b=b:(lambda w:(X(w,sheer(w)*(1-v)+(deck-.02)*v)-.03,sheer(w)*(1-v)+(deck-.02)*v,s*max(.0,hb(w)-.09)))(a+(b-a)*u),k,1,'hull',inner,two=False,n=(0,0,-s))
            P=[(X(w,sheer(w)),sheer(w)+.045,s*max(.03,hb(w)-.045)) for w in np.linspace(a,b,k+1)]; K.tube(P,.055,6,'plain',tuple(.8*c for c in stripe),cap=True)
            for w in(a,b):      # posts at both sides of an opening
                if s<0 and .02<w<.98: x=X(w,deck); K.box(x-.05,deck,-hb(w)-.02,x+.05,sheer(w)+.04,-hb(w)+.12,'deck',(.86,.80,.72),skip='d')
        for u in U[1:-2:2]:
            h=sheer(u)
            if s<0 and any(a-.03<u<b+.03 for a,b in gt): continue
            K.box(X(u,h)-.035,deck,s*(hb(u)-.16) if s>0 else s*(hb(u)-.09),X(u,h)+.035,h-.03,s*(hb(u)-.09) if s>0 else s*(hb(u)-.16),'plain',tuple(.85*c for c in inner),skip='d')
    # stern
    q=[(-L/2,sheer(0),hb(0)),(-L/2,sheer(0),-hb(0)),(-L/2,bottom,-hb(0)*.7),(-L/2,bottom,hb(0)*.7)]; K.face(q,'hull',paint,n=(-1,0,0)); K.box(-L/2,deck-.02,-hb(0)+.05,-L/2+.09,sheer(0),hb(0)-.05,'hull',inner,skip='wd'); K.tube([q[0],q[1]],.062,6,'plain',tuple(.8*c for c in stripe))
    for a,b in zip(U,U[1:]): K.face([(X(a,deck),deck,-hb(a)+.03),(X(b,deck),deck,-hb(b)+.03),(X(b,deck),deck,hb(b)-.03),(X(a,deck),deck,hb(a)-.03)],'deck',deckt,n=(0,1,0))
    return U,hb,sheer,X
GATE=.68
def boat(x,z,yaw,L,B,paint,stripe,cabin,name,gates=(),door=False,mast=6.2,col2=CREAM):
    # a trawler. gates: places (along the boat) where the side towards -z is open for a gangway
    with K.at(x,0,z,yaw):
        U,hb,sh,X=hull(L,B,DECK,.62,paint,stripe,gates=gates); gt=[((g-GATE+L/2)/L,(g+GATE+L/2)/L) for g in gates]
        for a,b in zip(U,U[1:]):      # what carries people
            K.sol(X(a,DECK),-.6,-max(hb(a),hb(b))+.03,X(b,DECK),DECK,max(hb(a),hb(b))-.03,'wood')
        for s in(-1,1):               # what holds them: the side, and above it nobody jumps into the sea
            E=sorted({*U.tolist(),*[q for g in gt for q in g]})
            for a,b in zip(E,E[1:]):
                if s<0 and any(a>=p-1e-6 and b<=q+1e-6 for p,q in gt): continue
                xa,xb=X(a,DECK),X(b,DECK); w0,w1=min(hb(a),hb(b)),max(hb(a),hb(b)); za,zb=sorted((s*(w0-.10),s*(w1+.02))); K.sol(xa,0,za,xb,max(sh(a),sh(b)),zb,'wood'); K.sol(xa,DECK,za,xb,DECK+2.8,zb,'wood',1)
        K.sol(-L/2-.03,0,-hb(0),-L/2+.10,sh(0),hb(0),'wood'); K.sol(-L/2-.03,DECK,-hb(0),-L/2+.10,DECK+2.8,hb(0),'wood',1)
        for g in gates: gangway(g,-z+10.7,-hb((g+L/2)/L)+.07)
        cabin()
        # mast with a boom, ropes, lamps, a row of small flags
        mx=-L*.10; K.sol(mx-.08,DECK,.82,mx+.08,4,.98,'wood'); K.cyl((mx,DECK,.9),(mx,mast,.9),.07,8,'plain',(.72,.70,.64),r2=.045); K.tube([(mx,mast-.9,.9),(mx-3.4,mast-1.7,.6)],.04,6,'plain',(.72,.70,.64)); rope((mx,mast,.9),(X(.985,sh(.98)),sh(.98)+.05,0),.18,.014); rope((mx,mast,.9),(-L/2+.1,sh(0)+1.6,-hb(0)+.3),.12,.014); rope((mx,mast,.9),(-L/2+.1,sh(0)+1.6,hb(0)-.3),.12,.014)
        a=V((mx,mast-.05,.9)); b=V((X(.985,sh(.98)),sh(.98)+.05,0)); fl=[(.70,.42,.36),(.80,.72,.48),(.44,.58,.66),(.84,.82,.74),(.46,.60,.50)]
        for i in range(13): t=(i+.7)/14; p=a+(b-a)*t-V((0,.18*4*t*(1-t),0)); q=a+(b-a)*(t+.026)-V((0,.18*4*t*(1-t),0)); m=(p+q)/2-V((0,.30,0)); [K.face([p,q,m],'plain',fl[i%5],n=(0,0,s)) for s in(-1,1)]; K.thin.append((len(K.f)-2,len(K.f)))
        for s in(-1,1): K.sign(3,name,X(.80,1.2)-(0),1.05,s*0+0,1.0,face='s') if 0 else None
        for s,f in((-1,'s'),(1,'n')):  # her name at the bow, on a small board that follows the side
            K.face([(X(.585,1),.92,s*(hb(.585)+.02)),(X(.705,1),1.0,s*(hb(.705)+.05)),(X(.705,1),1.36,s*(hb(.705)+.05)),(X(.585,1),1.28,s*(hb(.585)+.02))] if s<0 else [(X(.705,1),1.0,s*(hb(.705)+.05)),(X(.585,1),.92,s*(hb(.585)+.02)),(X(.585,1),1.28,s*(hb(.585)+.02)),(X(.705,1),1.36,s*(hb(.705)+.05))],'sign3',(1,1,1),0,[((name[0]+1)/1024,1-(name[1]+name[3]-1)/1024),((name[0]+name[2]-1)/1024,1-(name[1]+name[3]-1)/1024),((name[0]+name[2]-1)/1024,1-(name[1]+1)/1024),((name[0]+1)/1024,1-(name[1]+1)/1024)],n=(0,0,s))
        # stern: frame for the net, winch, tyres outside
        for s in(-1,1): K.tube([(-L/2+.35,DECK,s*(B/2-.75)),(-L/2+.35,DECK+2.7,s*(B/2-.95)),(-L/2+.35,DECK+2.95,0)],.055,7,'plain',(.72,.62,.42)); K.sol(-L/2+.28,DECK,s*(B/2-.75)-.07,-L/2+.42,DECK+2.6,s*(B/2-.75)+.07,'metal')
        for u in(.10,.34,.44,.62):
            if not any(p-.05<u<q+.05 for p,q in gt): tyre(X(u,.5),.42,-hb(u)-.09)
def gangway(x,z0,z1,w=1.15):       # planks from the quay (z0) up to the deck (z1), with ropes at both sides
    n=5; o=K.W((0,0,0)); K.ramp(o[0]+x-w/2,o[2]+z0,o[0]+x+w/2,o[2]+z1,.0,DECK,'+z','wood')
    for s in(-1,1): K.sol(x+s*w/2-.03,0,z1-1.15,x+s*w/2+.03,3.4,z1+.05,'metal',1); xa,xb=sorted((x+s*w/2,x+s*(GATE+.12))); K.sol(xa,0,z1-.12,xb,3.4,z1+.03,'metal',1)       # no way past the planks into the water
    for i in range(n): u0,u1=x-w/2+w*i/n+.012,x-w/2+w*(i+1)/n-.012; K.face([(u0,.03,z0),(u1,.03,z0),(u1,DECK+.03,z1),(u0,DECK+.03,z1)],'deck',(1.12,1.04,.94),n=(0,1,-.3)); K.face([(u0,-.02,z0),(u1,-.02,z0),(u1,DECK-.03,z1),(u0,DECK-.03,z1)],'deck',(.6,.55,.5),n=(0,-1,.3))
    for i in range(6): t=(i+.7)/6.4; y=.035+DECK*t; zz=z0+(z1-z0)*t; K.box(x-w/2,y,zz-.022,x+w/2,y+.03,zz+.022,'plain',(.42,.36,.28))
    for s in(-1,1):
        q=lambda t,h:(x+s*w/2,DECK*t+h,z0+(z1-z0)*t); K.face([q(0,-.02),q(0,.06),q(1,.06),q(1,-.05)],'deck',(.8,.74,.66),n=(s,0,0)); [K.tube([q(t,0),q(t,.92)],.024,5,'plain',(.40,.42,.43)) for t in(.04,.5,.97)]; [rope(q(a_,h),q(b_,h),.05,.014) for h in(.90,.50) for a_,b_ in((.04,.5),(.5,.97))]
        for i in range(7): t0,t1=i/7,(i+1)/7; K.sol(x+s*w/2-.03,DECK*t0-.05,z0+(z1-z0)*t0,x+s*w/2+.03,DECK*t1+.90,z0+(z1-z0)*t1,'metal',1)
def smallboat(x,y,z,yaw,paint,stripe,L=6.4,B=1.75,roll=0,motor=True,sit=True):
    with K.at(x,y,z,yaw,1,0,roll):
        n=12; U=np.linspace(0,1,n+1); hb=lambda u:B/2*(.72+.28*min(1,u/.3))*(1 if u<.5 else max(.02,1-((u-.5)/.5)**2.2)); sh=lambda u:.92+.42*max(0,(u-.4)/.6)**2; X=lambda u,h:-L/2+L*u+.35*max(0,(u-.6)/.4)**1.4*h; bt=lambda u:.16+.34*max(0,(u-.72)/.28)**2
        for s in(-1,1):
            sf=lambda v0,v1,s=s:(lambda u,v:(X(u,sh(u)*(1-(v0+(v1-v0)*v))+bt(u)*(v0+(v1-v0)*v)),sh(u)*(1-(v0+(v1-v0)*v))+bt(u)*(v0+(v1-v0)*v),s*hb(u)*(1-.42*(v0+(v1-v0)*v)**1.5))); [K.sheet(sf(v0,v1),n,m,l,t,two=False,n=(0,0,s)) for v0,v1,m,l,t in((0,.13,1,'hull',paint),(.13,.26,1,'plain',stripe),(.26,1,2,'hull',paint))]; K.sheet(lambda u,v,s=s:(X(u,sh(u)*(1-v)+(bt(u)+.14)*v)-.02,sh(u)*(1-v)+(bt(u)+.14)*v,s*max(0,hb(u)*(1-.30*v)-.05)),n,1,'hull',(.72,.74,.72),two=False,n=(0,.2,-s)); K.tube([(X(u,sh(u)),sh(u),s*(hb(u)-.02)) for u in U],.034,5,'plain',tuple(.8*c for c in stripe))
        K.sheet(lambda u,v:(X(u,.2),bt(u),(v-.5)*2*hb(u)*.58),n,1,'hull',tuple(.7*c for c in paint),two=False,n=(0,-1,0)); K.sheet(lambda u,v:(X(u,.3),bt(u)+.15,(v-.5)*2*max(0,hb(u)*.71-.03)),n,1,'hull',(.60,.62,.60),two=False,n=(0,1,0)); K.face([(-L/2,sh(0),hb(0)),(-L/2,sh(0),-hb(0)),(-L/2,bt(0),-hb(0)*.58),(-L/2,bt(0),hb(0)*.58)],'hull',paint,n=(-1,0,0)); K.face([(-L/2+.05,sh(0),hb(0)-.04),(-L/2+.05,sh(0),-hb(0)+.04),(-L/2+.05,bt(0)+.14,-hb(0)*.68),(-L/2+.05,bt(0)+.14,hb(0)*.68)],'hull',(.7,.72,.7),n=(1,0,0))
        for u in(.18,.42,.66): K.box(X(u,.7)-.11,.66,-hb(u)+.06,X(u,.7)+.11,.71,hb(u)-.06,'deck',(1.05,.98,.9))
        if motor: K.bbox(-L/2-.34,.72,-.16,-L/2+.02,1.22,.16,.05,'plain',(.30,.33,.36),bottom=True); K.box(-L/2-.22,.05,-.05,-L/2-.10,.75,.05,'plain',(.34,.36,.38)); K.tube([(-L/2,1.02,0),(-L/2+.5,1.10,.1)],.02,5,'plain',(.2,.2,.2))
        netpile(X(.30,.4),bt(.3)+.14,0,.52,.42,(.55,.70,.62),12); K.sol(-L/2+.05,0,-B/2+.08,L/2-1.5,1.0,B/2-.08,'wood'); K.sol(L/2-1.55,0,-B/2+.35,L/2-.35,1.15,B/2-.35,'wood')
    if sit:
        with K.at(x,y,z,yaw):
            for a in(-L*.28,L*.18): K.box(a-.12,0,-.75,a+.12,.20,.75,'deck',(.8,.74,.66))
def netpile(x,y,z,r,h,c,n=16,sq=1.0):       # a heap of net with a few floats
    f1,f2=R.uniform(0,6),R.uniform(0,6); rad=lambda t,q:r*q*(1+.12*math.sin(3*t+f1+q*3)+.08*math.sin(5*t+f2))
    K.ring([[(x+math.cos(t)*rad(t,q),y+(h*(1-q**1.9)*(1+.12*math.sin(4*t+f2+q*5)) if q<1 else 0),z+math.sin(t)*rad(t,q)*sq) for t in np.arange(n)*2*math.pi/n] for q in(1,.93,.80,.62,.42,.22,.02)],'net',c)
    for i in range(int(4+r*4)): t=R.uniform(0,6.28); q=R.uniform(.3,.85); p=(x+math.cos(t)*rad(t,q),y+h*(1-q**1.9)+.02,z+math.sin(t)*rad(t,q)*sq); K.at(*p); K.lathe([(0,-.05),(.05,-.02),(.05,.03),(0,.06)],6,'plain',[(.80,.52,.30),(.82,.78,.66),(.40,.56,.64)][i%3]); K.stack.pop()
def crate(x,y,z,yaw=0,c=BLUE,fish=None,k=1.0,w=.62,d=.42,h=.27):       # a plastic fish box, open above; fish: 'ice','fish'
    with K.at(x,y,z,yaw,k):
        t=.022; cc=tuple(.86*q for q in c)
        for a,b,c0,d0 in((-w/2,-d/2,w/2,-d/2+t),(-w/2,d/2-t,w/2,d/2),(-w/2,-d/2+t,-w/2+t,d/2-t),(w/2-t,-d/2+t,w/2,d/2-t)): K.box(a,0,b,c0,h,d0,'plain',c,skip='d')
        for s in(-1,1): K.box(-w/2-.015,h-.05,s*d/2-.012,w/2+.015,h-.01,s*d/2+.012,'plain',cc,skip='d'); K.box(-w/2-.01,h*.30,s*d/2-.008,w/2+.01,h*.38,s*d/2+.008,'plain',cc,skip='d')
        if fish: K.face([(-w/2+t,h*.74,-d/2+t),(w/2-t,h*.74,-d/2+t),(w/2-t,h*.78,d/2-t),(-w/2+t,h*.78,d/2-t)],'plain',(.84,.88,.90) if fish=='ice' else (.60,.66,.70),n=(0,1,0)); [fishy(R.uniform(-w*.30,w*.30),h*.78+.02,R.uniform(-d*.30,d*.30),R.uniform(-30,30),R.uniform(.7,1.0)) for _ in range(4 if fish=='fish' else 1)]
        else: K.face([(-w/2+t,.03,-d/2+t),(w/2-t,.03,-d/2+t),(w/2-t,.03,d/2-t),(-w/2+t,.03,d/2-t)],'plain',tuple(.5*q for q in c),n=(0,1,0))
def crates(x,z,yaw,nx,ny,cs=(BLUE,RED,GRN,YEL2),y=0,fish=True,solid=True,w=.66,d=.46,h=.275):       # a stack: ny = heights of the columns along x
    with K.at(x,y,z,yaw):
        for i in range(nx):
            for j in range(ny[i]): crate((i-(nx-1)/2)*w,j*h,R.uniform(-.015,.015),R.uniform(-2.5,2.5),cs[(i*3+j)%len(cs)],(['fish','ice','fish'][(i+j)%3] if fish and j==ny[i]-1 else None))
            if solid: K.sol((i-(nx-1)/2)*w-w/2,0,-d/2,(i-(nx-1)/2)*w+w/2,ny[i]*h,d/2,'wood')
def fishy(x,y,z,yaw,k=1.0):       # one shining fish on its side
    with K.at(x,y,z,yaw,k):
        c=[(.44,.53,.60),(.66,.50,.44),(.36,.45,.52),(.52,.56,.56)][R.randrange(4)]; P=[(-.17,0,0),(-.06,.0,.045),(.08,.0,.040),(.15,0,.0),(.08,0,-.040),(-.06,0,-.045)]; t=[(p[0]*.7,.030,p[2]*.45) for p in P]
        for i in range(6): j=(i+1)%6; K.face([P[i],P[j],t[j],t[i]],'plain',c,n=(P[i][0]+P[j][0],.6,(P[i][2]+P[j][2])*4))
        K.face(t,'plain',tuple(1.1*q for q in c),n=(0,1,0)); K.face([(-.15,.012,0),(-.24,.012,.055),(-.21,.012,0),(-.24,.012,-.055)],'plain',tuple(.8*q for q in c),n=(0,1,0))
def iceblock(x,y,z,yaw=0,l=1.1,w=.42,h=.36):
    with K.at(x,y,z,yaw): K.bbox(-l/2,0,-w/2,l/2,h,w/2,.03,'plain',(.80+R.uniform(-.04,.04),.90,.95)); K.face([(-l/2+.10,h+.002,-.05),(l/2-.10,h+.002,-.04),(l/2-.10,h+.002,.04),(-l/2+.10,h+.002,.05)],'plain',(.93,.97,.98),n=(0,1,0))
def container(x,z,yaw,c,y=0,L=6.06,sign=None,opened=False):
    W,H=2.44,2.59; f=tuple(.80*q for q in c)
    with K.at(x,y,z,yaw):
        for s in(-1,1): K.face([(-L/2+.08,.14,s*(W/2-.03)),(L/2-.08,.14,s*(W/2-.03)),(L/2-.08,H-.10,s*(W/2-.03)),(-L/2+.08,H-.10,s*(W/2-.03))],'cont',c,n=(0,0,s)); [K.box(-L/2,a,s*W/2-(.09 if s>0 else 0),L/2,b,s*W/2+(.09 if s<0 else 0),'plain',f) for a,b in((0,.15),(H-.11,H))]
        for sx in(-1,1):
            for s in(-1,1): K.box(sx*L/2-(.12 if sx>0 else 0),0,s*W/2-(.12 if s>0 else 0),sx*L/2+(.12 if sx<0 else 0),H,s*W/2+(.12 if s<0 else 0),'plain',f)
            K.box(sx*L/2-(.09 if sx>0 else 0),H-.11,-W/2,sx*L/2+(.09 if sx<0 else 0),H,W/2,'plain',f); K.box(sx*L/2-(.09 if sx>0 else 0),0,-W/2,sx*L/2+(.09 if sx<0 else 0),.15,W/2,'plain',f)
        K.face([(-L/2,H-.02,-W/2),(L/2,H-.02,-W/2),(L/2,H-.02,W/2),(-L/2,H-.02,W/2)],'cont',tuple(.9*q for q in c),n=(0,1,0))
        if not opened:
            K.face([(-L/2+.03,.14,-W/2+.1),(-L/2+.03,.14,W/2-.1),(-L/2+.03,H-.1,W/2-.1),(-L/2+.03,H-.1,-W/2+.1)],'cont',c,n=(-1,0,0)); K.sol(-L/2,0,-W/2,L/2,H,W/2,'metal')
            for s in(0,1):       # two leaves with bars and handles
                a=(-W/2+.12+s*(W/2-.12)); b=a+W/2-.14; K.box(L/2-.06,.16,a+.02,L/2-.02,H-.13,b-.0,'plain',c); [K.cyl((L/2+.01,.12,q),(L/2+.01,H-.08,q),.017,6,'plain',(.56,.58,.58)) for q in(a+.28,b-.24)]; [K.box(L/2-.02,1.02,q-.02,L/2+.03,1.06,q+.26,'plain',(.56,.58,.58)) for q in(a+.28,)]
        else:
            K.face([(-L/2+.03,.14,-W/2+.1),(-L/2+.03,.14,W/2-.1),(-L/2+.03,H-.1,W/2-.1),(-L/2+.03,H-.1,-W/2+.1)],'cont',c,n=(1,0,0)) if opened==1 else None
            if opened==1: K.face([(-L/2+.03,.14,-W/2+.1),(-L/2+.03,.14,W/2-.1),(-L/2+.03,H-.1,W/2-.1),(-L/2+.03,H-.1,-W/2+.1)],'cont',c,n=(-1,0,0)); K.sol(-L/2,0,-W/2,-L/2+.08,H,W/2,'metal')
            for s in(-1,1): K.face([(-L/2+.08,.10,s*(W/2-.06)),(L/2-.08,.10,s*(W/2-.06)),(L/2-.08,H-.10,s*(W/2-.06)),(-L/2+.08,H-.10,s*(W/2-.06))],'cont',tuple(.92*q for q in c),n=(0,0,-s)); K.sol(-L/2,0,s*(W/2-.05)-.05,L/2,H,s*(W/2-.05)+.05,'metal')
            K.face([(-L/2,.10,-W/2),(L/2,.10,-W/2),(L/2,.10,W/2),(-L/2,.10,W/2)],'deck',(.9,.84,.78),n=(0,1,0)); K.face([(-L/2,H-.10,-W/2),(L/2,H-.10,-W/2),(L/2,H-.10,W/2),(-L/2,H-.10,W/2)],'plain',tuple(.7*q for q in c),n=(0,-1,0)); K.sol(-L/2,0,-W/2,L/2,.10,W/2,'wood'); K.sol(-L/2,H-.12,-W/2,L/2,H,W/2,'metal')
            for e in((1,-1) if opened==2 else (1,)):       # doors folded back along the sides
                for s in(-1,1): z0,z1=sorted((s*(W/2+.02),s*(W/2+.07))); K.box(e*L/2-e*1.14,.16,z0,e*L/2,H-.13,z1,'plain',c)
        if sign: K.sign(3,sign,-.4,1.65,-W/2+.02,2.6,face='s'); K.sign(3,sign,.4,1.65,W/2-.02,2.6,face='n')
# ------------------------------------------------------------ the three boats
def cabin(w0,w1,z0,z1,h,paint,trim,door=None,two=True):
    y=DECK; K.wall('x',w0,w1,z0+.05,.10,y,y+h,'hull',paint,band=(y+.55,'plain',trim)); K.wall('x',w0,w1,z1-.05,.10,y,y+h,'hull',paint,band=(y+.55,'plain',trim)); K.wall('z',z0+.1,z1-.1,w0+.05,.10,y,y+h,'hull',paint,band=(y+.55,'plain',trim)); K.wall('z',z0+.1,z1-.1,w1-.05,.10,y,y+h,'hull',paint,band=(y+.55,'plain',trim))
    K.sol(w0,y,z0,w1,y+h,z1,'wood'); K.bbox(w0-.28,y+h,z0-.34,w1+.28,y+h+.12,z1+.25,.04,'plain',trim,bottom=True,c='wood')
    for f,wl,a0,a1 in(('w',w0,z0,z1),('e',w1,z0,z1),('n',z1,w0,w1)):
        n=max(1,int((a1-a0)/.95))
        for i in range(n): a=a0+(a1-a0)*(i+.5)/n; wquad(f,wl,a-.30,a+.30,y+1.25,y+1.85,.012,'plain',(.07,.10,.12)); [wbox(f,wl,*q,0,.03,'plain',CREAM) for q in((a-.35,a-.30,y+1.20,y+1.90),(a+.30,a+.35,y+1.20,y+1.90),(a-.30,a+.30,y+1.20,y+1.25),(a-.30,a+.30,y+1.85,y+1.90))]
    if two:      # the wheelhouse on top
        a,b,c,d=w0+.5,w1-.5,z0+.7,z1-.35; q=y+h+.12; K.box(a,q,c,b,q+1.15,d,'hull',tuple(min(1.,1.05*v) for v in paint),skip='d'); K.bbox(a-.2,q+1.15,c-.24,b+.2,q+1.26,d+.2,.03,'plain',trim,bottom=True)
        for f,wl,u0,u1 in(('s',c,a,b),('n',d,a,b),('w',a,c,d),('e',b,c,d)): wquad(f,wl,u0+.14,u1-.14,q+.42,q+.98,.012,'plain',(.07,.10,.12)); [wbox(f,wl,m-.02,m+.02,q+.42,q+.98,.012,.03,'plain',CREAM) for m in np.linspace(u0+.14,u1-.14,4)]
        K.bbox(a+.2,q+1.26,(c+d)/2-.10,a+1.3,q+1.40,(c+d)/2+.10,.03,'plain',(.86,.86,.84),bottom=True); K.cyl((b-.3,q+1.26,d-.3),(b-.3,q+2.9,d-.3),.018,5,'plain',(.3,.3,.3)); prop('lifebuoy',(a+b)/2,q+.02,c-.10,0,k=.72,c=None,tint=(.8,.75,.72))
def boats():
    # the big boat in the middle: the sixth door is the door of her cabin
    def mid():
        cabin(-2.6,2.6,-.35,2.05,2.72,(.78,.84,.84),(.40,.54,.60)); seven(6,'s',-.35,0,DECK,(.45,.12,.20))
        # cover on both sides of the deck: winch, boxes, ice chest, net
        K.bbox(-5.3,DECK,.45,-3.9,DECK+1.0,1.25,.05,'plain',(.74,.76,.74),c='wood'); K.box(-5.34,DECK+.80,.41,-3.86,DECK+.86,1.29,'plain',(.42,.56,.62)); netpile(-6.6,DECK,.4,.75,.62,(.50,.64,.60)); K.sol(-7.1,DECK,-.1,-6.1,DECK+.45,.9,'cloth')
        winch(4.1,DECK,1.0); crates(6.75,.05,90,2,(3,2),y=DECK)
    boat(0,15.55,0,17.4,4.7,(.52,.64,.70),(.72,.44,.36),mid,(512,560,512,160),gates=(-5.2,5.2))
    def west():
        cabin(1.9,4.9,-.9,1.35,2.3,(.86,.80,.66),(.60,.40,.34)); K.bbox(-2.4,DECK,.2,-.9,DECK+1.0,1.1,.05,'plain',(.74,.76,.74),c='wood'); netpile(-5.0,DECK,.35,.8,.7,(.62,.58,.50)); K.sol(-5.5,DECK,-.2,-4.5,DECK+.5,.9,'cloth'); crates(-3.6,-.95,8,2,(3,2),y=DECK)
    boat(-22.4,15.35,0,15.0,4.3,(.68,.52,.44),(.46,.58,.62),west,(0,720,512,150),gates=(.4,),mast=5.8)
    def east():
        cabin(-4.9,-1.9,-.9,1.35,2.3,(.74,.80,.72),(.42,.56,.48)); K.bbox(.9,DECK,.2,2.4,DECK+1.0,1.1,.05,'plain',(.74,.76,.74),c='wood'); netpile(4.4,DECK,.2,.7,.6,(.52,.60,.66)); K.sol(3.9,DECK,-.3,4.9,DECK+.45,.7,'cloth'); crates(3.2,-1.0,-8,2,(2,3),y=DECK)
    boat(22.4,15.35,0,15.0,4.3,(.50,.62,.54),(.78,.68,.44),east,(0,720,512,150),gates=(-.4,),mast=5.8)
    # mooring ropes
    for a,b in(((-3,.4,12.2),(-7.4,1.6,13.6)),((3,.4,12.2),(7.6,1.9,14.6)),((-11.6,.4,12.2),(-8.7,1.6,13.8)),((-32.5,.4,12.2),(-29.9,1.6,13.6)),((-19.4,.4,12.2),(-16.2,1.9,14.4)),((19.4,.4,12.2),(15.0,1.6,13.8)),((32.5,.4,12.2),(29.0,1.9,14.2))): rope(a,b,.35)
    # neighbours further out, nobody can go there
    for x,z,yaw,p,s in((-9,24.5,4,(.62,.56,.46),(.46,.58,.62)),(10.5,25,-6,(.50,.60,.68),(.76,.50,.40)),(-31,25,8,(.54,.62,.56),(.80,.70,.46)),(31,25.5,-3,(.70,.54,.46),(.50,.60,.62))):
        with K.at(x,0,z,yaw):
            hull(15,4.4,DECK,.62,p,s); K.box(-1,DECK,-1.3,2.4,DECK+2.3,1.3,'hull',CREAM,skip='d'); K.box(-1.25,DECK+2.3,-1.55,2.65,DECK+2.42,1.55,'plain',s); K.box(-.4,DECK+2.42,-1,1.8,DECK+3.6,1,'hull',CREAM,skip='d'); [wquad(f,w,a,b,DECK+2.8,DECK+3.3,.02,'plain',(.07,.10,.12)) for f,w,a,b in(('s',-1,-.2,1.6),('n',1,-.2,1.6))]; K.cyl((-1.8,DECK,0),(-1.8,7,0),.07,6,'plain',(.7,.68,.62)); rope((-1.8,6.9,0),(7.4,2.6,0),.2,.014); rope((-1.8,6.9,0),(-7.4,1.8,0),.2,.014)
def winch(x,y,z):
    with K.at(x,y,z):
        for s in(-1,1): K.box(-.38,0,s*.42-.03,.38,.72,s*.42+.03,'green',(1.2,1.2,1.1)); K.cyl((0,.52,s*.40),(0,.52,s*.36),.34,12,'plain',(.42,.44,.44))
        K.cyl((0,.52,-.37),(0,.52,.37),.22,12,'net',(.80,.72,.58)); K.box(-.45,0,-.5,.45,.08,.5,'green',(1.1,1.1,1)); K.sol(-.42,0,-.47,.42,.86,.47,'metal')
# ------------------------------------------------------------ buildings
def icefactory():      # x -10..10, z -5..5
    H=TOP; t=(1.0,1.0,.97); lo=(.44,.62,.62); I=(.94,.96,.94); il=(.52,.68,.68)
    w=dict(band=(1.05,'white',lo))
    K.wall('x',-10,10,4.88,.24,0,H,'white',t,holes=[(-6.6,-4.2,0,2.7),(4.2,6.6,0,2.7)],**w); K.wall('x',-10,10,-4.88,.24,0,H,'white',t,holes=[(-6.6,-4.2,0,2.7),(4.2,6.6,0,2.7)],**w)
    for s in(-1,1): K.wall('z',-4.76,4.76,s*9.88,.24,0,H,'white',t,holes=[(-.2,2.4,0,2.7)],**w)
    # inside: a wet floor, white tiles half way up, the wall with the seventh door in the middle
    box(-9.8,-.1,-4.9,9.8,.03,4.9,'terrazzo',(.86,.92,.92),skip='wesnd'); K.sol(-10,-.2,-5,10,.03,5)
    K.wall('x',-3.4,3.4,1.25,.24,0,H,'white',I,band=(1.6,'white',il)); seven(7,'s',1.13,0,.03,(.55,.10,.08)); [K.wall('z',1.37,2.6,s*3.28,.24,0,H,'white',I,band=(1.6,'white',il)) for s in(-1,1)]
    for x in(-3.3,3.3): K.box(x-.17,0,-2.17,x+.17,H,-1.83,'white',I,c='stone')
    for x in(-6.8,6.8): K.box(x-.17,0,2.23,x+.17,H,2.57,'white',I,c='stone')
    box(-10,H-.22,-5,10,H-.02,5,'smooth',(.88,.90,.88),skip='wesnu'); K.sol(-10,H-.25,-5,10,H,5,'stone')
    # ice in rows, saw table, compressor, pipes
    for i,(x,z,n) in enumerate(((-7.9,-2.6,3),(-7.9,-3.05,2),(7.9,-2.6,2),(7.9,-3.05,3),(-1.6,3.2,3),(-1.6,3.65,2),(1.9,3.45,2))):
        for j in range(n): iceblock(x+R.uniform(-.04,.04),.03+j*.37,z,R.uniform(-3,3))
        K.sol(x-.56,0,z-.22,x+.56,.03+n*.37,z+.22,'glass')
    K.bbox(-5.6,.03,-.9,-4.0,.98,.0,.03,'plain',(.66,.70,.70),c='metal'); K.box(-5.66,.98,-.96,-3.94,1.03,.06,'plain',(.72,.74,.74)); iceblock(-4.9,1.03,-.45,4,1.0); K.bbox(4.0,.03,-.9,5.6,.98,.0,.03,'plain',(.66,.70,.70),c='metal'); K.box(3.94,.98,-.96,5.66,1.03,.06,'plain',(.72,.74,.74)); crate(4.5,1.03,-.45,4,BLUE,'ice'); crate(5.2,1.03,-.4,-6,GRN,'ice')
    for s in(-1,1):      # compressors
        with K.at(s*8.6,.03,-.0 if 0 else -4.2 if 0 else 4.0): K.cyl((-.75,.62,0),(.75,.62,0),.42,14,'green',(1.3,1.4,1.4)); K.box(-.6,0,-.3,-.45,.3,.3,'plain',GREY); K.box(.45,0,-.3,.6,.3,.3,'plain',GREY); K.cyl((0,1.02,0),(0,1.55,0),.09,8,'plain',(.62,.60,.54)); K.sol(-.8,0,-.44,.8,1.08,.44,'metal')
        K.tube([(s*8.6,1.55,4.0),(s*8.6,3.0,4.0),(s*8.6,3.0,-4.5)],.06,7,'plain',(.60,.66,.66)); K.tube([(s*8.3,1.55,4.1),(s*8.3,3.15,4.1),(s*8.3,3.15,-4.5)],.04,6,'plain',(.70,.60,.46))
    for x in(-6.4,0,6.4):
        for z in(-2.6,3.2):
            if x==0 and z>0: z=3.9
            K.box(x-.62,H-.34,z-.05,x+.62,H-.28,z+.05,'plain',(.75,.76,.76)); K.cyl((x-.58,H-.38,z),(x+.58,H-.38,z),.02,6,'plain',(.88,.97,1),em=1); K.light('AREA',(x,H-.42,z),44,(.86,.96,1),1.0,aim=(x,0,z)); K.glow.append(dict(p=[x,H-.40,z],c=[.8,.94,1],r=.7,k=.25,w=1.1))
    K.sign(1,(683,0,341,512),-9.76 if 0 else -3.2,1.75,-9.76,.92,face='e'); K.sign(1,(341,512,342,512),-3.2,1.75,9.76,.92,face='w')
    # outside: boards, shades over the ways in, windows, pipes, air machines
    for f,z,s in(('n',5.0,1),('s',-5.0,-1)): K.sign(3,(0,200,1024,200),0,3.02,z,4.6,face=f,depth=.10,btint=(.3,.4,.42))
    for sz in(-1,1):
        for x in(-5.4,5.4): z=sz*5.0; K.sheet(lambda u,v,x=x,sz=sz:(x-1.6+3.2*u,3.05-.36*v,sz*(5.0+1.25*v)),1,1,'iron',(1.1,1.2,1.2)); K.slab((x-1.6,3.06,z),(x+1.6,3.06,z),(x+1.6,2.70,z+sz*1.25),(x-1.6,2.70,z+sz*1.25),.05,'metal'); [K.tube([(x+q,2.72,z+sz*1.2),(x+q,2.3,z)],.02,5,'plain',(.4,.42,.42)) for q in(-1.5,1.5)]
    for x in(-8.4,8.4): window('n',5.0,x,1.5,1.0,1.0,frame=(.18,.34,.36)); window('s',-5.0,x,1.5,1.0,1.0,frame=(.18,.34,.36))
    for x in(-2.7,2.7): window('n',5.0,x,1.45,1.1,1.0,frame=(.18,.34,.36),shade=False); window('s',-5.0,x,1.45,1.1,1.0,frame=(.18,.34,.36),shade=False)
    pipe('n',5.0,-9.6,0,H); pipe('s',-5.0,9.6,0,H); pipe('n',5.0,3.75,0,H,.04); aircon('w',-10,3.6,2.5); aircon('e',10,3.6,2.5); meter('s',-5,-3.8,1.4); meter('n',5,-3.7,1.4); K.sign(1,(683,0,341,512),-1.15 if 0 else 0,1.62,-5.0,.86,face='s'); K.sign(1,(341,512,342,512),0,1.62,5.0,.86,face='n')
    # the roof
    y=H; box(-10,y-.02,-5,10,y,5,'floor2',(.92,.90,.86),skip='wesnd'); box(-10.12,y-.16,-5.12,10.12,y+.02,-5,'conc',CEM); box(-10.12,y-.16,5,10.12,y+.02,5.12,'conc',CEM)
    g=dict(lay='white',tint=WASH); parapet(-10,-4.9,10,-4.9,y,.92,**g); parapet(-10,4.9,10,4.9,y,.92,**g)
    for s in(-1,1): parapet(s*9.9,-3.1,s*9.9,4.8,y,.92,**g); parapet(s*9.9,-4.95,s*9.9,-4.55,y,.92,**g)
    # head house with the fourth door, tanks, ducts, a shade of tin
    z0,z1=.2,2.6; [K.wall('x',-1.9,1.9,z,.2,y,y+2.75,'blue',(1.0,1.02,1.0)) for z in(z0+.1,z1-.1)]; [K.wall('z',z0+.2,z1-.2,s*1.8,.2,y,y+2.75,'blue',(1.0,1.02,1.0)) for s in(-1,1)]; box(-2.15,y+2.75,z0-.4,2.15,y+2.9,z1+.25,'conc',CEM,c='stone'); K.sol(-1.9,y,z0,1.9,y+2.8,z1,'stone'); seven(4,'s',z0,0,y,(.08,.42,.30)); window('n',z1,0,y+.9,1.1,1.1,frame=(.18,.34,.36))
    tank(-7.2,y,2.9); tank(7.2,y,2.9); K.bbox(-5.2,y,-2.6,-3.8,y+1.05,-1.8,.03,'plain',(.66,.68,.66),c='metal'); K.bbox(3.8,y,-2.6,5.2,y+1.05,-1.8,.03,'plain',(.66,.68,.66),c='metal')
    for x in(-4.5,4.5): c=(x,y+1.05,-2.2); K.cyl(c,(x,y+1.14,-2.2),.33,14,'plain',(.12,.13,.13)); K.cyl((x,y+1.14,-2.2),(x,y+1.16,-2.2),.30,14,'plain',(.42,.44,.44),cap='u')
    for x in(-2.9,2.9): K.bbox(x-.55,y,-4.3,x+.55,y+.85,-3.7,.03,'brick',(.92,.84,.78),c='stone')
    crates(-5.6,3.6,0,3,(3,2,3),y=y,fish=False); crates(5.6,3.6,0,3,(2,3,3),y=y,fish=False); prop('plastic_monobloc_chair_01',-3.0,y,3.9,160,c='wood'); dish(8.9,y+.95,4.8)
    for x in(-9.2,9.2): K.tube([(x,y,-.4),(x,y+2.1,-.4)],.025,6,'plain',(.4,.42,.42))
    cloth(-9.2,-2.4,y+2.0,-.4,[(.7,.9,(.86,.80,.68)),(.9,1.1,(.40,.62,.66)),(.5,.7,(.88,.70,.44)),(.8,1.0,(.74,.44,.36)),(.6,.85,(.56,.72,.50)),(.6,.8,(.84,.78,.68))]); K.tube([(-2.4,y,-.4),(-2.4,y+2.1,-.4)],.025,6,'plain',(.4,.42,.42))
    # stairs at both ends
    for s in(-1,1):
        n=19; z=(-4.55,-3.15); 
        for i in range(n): xa=s*(15.7-5.7*i/n); xb=s*(15.7-5.7*(i+1)/n); h=TOP*(i+1)/n; box(xa,max(0,h-TOP/n-.02),z[0],xb,h,z[1],'conc',(.96,.93,.88),skip='nd'+('e' if s<0 else 'w'))
        K.ramp(min(s*15.7,s*10),z[0],max(s*15.7,s*10),z[1],0,TOP,'+x' if s<0 else '-x')
        for zz in z:
            a=V((s*15.7,0,zz)); b=V((s*10.0,TOP,zz)); K.face([a,(s*10.0,0,zz),b],'white',WASH,n=(0,0,-1 if zz<-4 else 1)); at=lambda t:a+(b-a)*t; q0=.13; K.tube([at(q0)+V((0,.86,0)),b+V((0,.86,0))],.024,6,'plain',(.36,.40,.42)); K.tube([at(q0)+V((0,.45,0)),b+V((0,.45,0))],.012,5,'plain',(.36,.40,.42)); [K.tube([at(t),at(t)+V((0,.86,0))],.016,5,'plain',(.36,.40,.42)) for t in np.linspace(q0,.985,8)]
            for i in range(16): u,w_=at(q0+(1-q0)*i/16),at(q0+(1-q0)*(i+1)/16); K.sol(min(u[0],w_[0]),max(0,u[1]-.05),zz-.03,max(u[0],w_[0]),(u[1]+w_[1])/2+.86,zz+.03,'metal',1)
        K.sol(min(s*12.4,s*10),0,z[0],max(s*12.4,s*10),2.0,z[1],'stone')
    # the ice chute from the roof down to the boxes on the quay
    cx=-8.6; A,B=V((cx,3.35,5.1)),V((cx,1.72,10.1)); K.sheet(lambda u,v:tuple(A+(B-A)*v+V((-.42+.84*u,.22*abs(2*u-1)**2.5,0))),4,1,'iron',(1.2,1.3,1.3)); [K.tube([(cx+s*.42,3.57,5.1),(cx+s*.42,1.94,10.1)],.03,5,'plain',(.44,.46,.46)) for s in(-1,1)]; K.slab((cx-.42,3.4,5.1),(cx+.42,3.4,5.1),(cx+.42,1.77,10.1),(cx-.42,1.77,10.1),.06,'metal')
    for z,h in((7.6,2.50),(9.8,1.78)):
        for s in(-1,1): K.tube([(cx+s*.70,0,z),(cx+s*.40,h,z)],.05,6,'plain',(.50,.52,.52)); K.sol(cx+s*.62-.07,0,z-.07,cx+s*.62+.07,h,z+.07,'metal')
        K.tube([(cx-.42,h*.9,z),(cx+.42,h*.9,z)],.035,5,'plain',(.50,.52,.52))
    K.at(cx,2.62,7.45,0,1,18); iceblock(0,0,0,90,.9); K.stack.pop()
def markethall():      # x -31..-17, z -5.2..5: open on all sides, a roof on pillars
    x0,x1,z0,z1=-31,-17,-5.2,5.0; F=.14; box(x0,0,z0,x1,F,z1,'terrazzo',(.90,.92,.88),skip='d',c='stone',top='terrazzo'); xs=(-30.6,-26.2,-21.8,-17.4); zs=(-4.8,0.,4.6); E=4.1; Rg=5.5
    for x in xs:
        for z in zs: 
            if x==-26.2 and z==0.: continue       # the way to the door stays open
            K.box(x-.17,F,z-.17,x+.17,E,z+.17,'white',WASH); K.box(x-.19,F,z-.19,x+.19,F+1.15,z+.19,'white',(.44,.60,.52),skip='d'); K.sol(x-.18,0,z-.18,x+.18,E,z+.18,'stone')
        ext=.9; a,b,m=(x,E,z0-ext+.2),(x,E,z1+ext-.2),(x,Rg-.08,-.1); K.tube([a,m,b],.045,6,'plain',STEELB); K.tube([a,b],.04,6,'plain',STEELB); K.tube([(x,E,-.1),m],.03,5,'plain',STEELB)
        for q in(-3.4,3.2): K.tube([(x,E,q),(x,E+(Rg-E)*(1-abs(q)/6.0)-.05,q)],.025,5,'plain',STEELB); K.tube([(x,E,-.1),(x,E+(Rg-E)*(1-abs(q)/6.0)-.05,q)],.022,5,'plain',STEELB)
    for z in np.linspace(z0-.6,z1+.6,8): y=E+(Rg-E)*(1-abs(z+.1)/6.0); K.tube([(x0-.6,y-.02,z),(x1+.6,y-.02,z)],.03,5,'plain',STEELB)
    for s in(-1,1):
        e=(z1+.9) if s>0 else (z0-.9); n=5
        for i in range(n): a,b=x0-.7+(x1-x0+1.4)*i/n,x0-.7+(x1-x0+1.4)*(i+1)/n; t=(1.05,1.14,1.16) if i!=3 else (1.25,1.1,1.0); K.face([(a,E-.16,e),(b,E-.16,e),(b,Rg,-.1),(a,Rg,-.1)],'iron',t,n=(0,1,0),uv=[(a/2.1,0),(b/2.1,0),(b/2.1,2.8),(a/2.1,2.8)]); K.face([(a,E-.18,e),(b,E-.18,e),(b,Rg-.02,-.1),(a,Rg-.02,-.1)],'iron',tuple(.86*q for q in t),n=(0,-1,0),uv=[(a/2.1,0),(b/2.1,0),(b/2.1,2.8),(a/2.1,2.8)])
        K.slab((x0-.7,E-.16,e),(x1+.7,E-.16,e),(x1+.7,Rg,-.1),(x0-.7,Rg,-.1),.05,'metal')
    # the wall with the third door, at the back
    K.wall('x',-28.4,-24.0 if 0 else -23.9,-4.55,.24,F,3.3,'white',WASH,band=(1.2,'white',(.44,.60,.52))); seven(3,'n',-4.43,-26.15,F,(.20,.44,.14)); K.box(-28.5,3.3,-4.75,-23.8,3.4,-4.35,'conc',CEM)
    for x in(-27.75,-24.5): K.sign(3,(682,870,342,154) if x<-26 else (0,870,341,154),x,1.9,-4.43,.98 if 0 else .92,face='n',depth=.03)
    K.sign(3,(0,400,512,160),-24.2,3.55,z1+.12,3.3,face='n',depth=.08,btint=(.2,.3,.26)); K.sign(3,(0,400,512,160),-24.2,3.55,z1+.11,3.2,face='s'); K.sign(3,(0,400,512,160),0,3.5,x1+.13,3.1,face='w'); K.sign(3,(0,400,512,160),x1+.12,3.55 if 0 else 3.55,x1+.12,3.0,face='e') if 0 else K.sign(3,(0,400,512,160),0,3.5,x1+.14,3.2,face='e',depth=.08,btint=(.2,.3,.26))
    # tables with fish on ice
    for i,(x,z,yaw,l) in enumerate(((-28.4,2.3,0,2.6),(-23.9,2.4,0,2.6),(-19.6,2.2,0,2.4),(-28.3,-1.9,0,2.4),(-19.7,-2.4,0,2.4),(-24.0,-1.5,90,2.2))): fishtable(x,F,z,yaw,l)
    crates(-21.6,-4.0,0,2,(4,3),y=F); crates(-30.2,-2.6,90,3,(3,4,2),y=F); crates(-18.0,4.3,0,2,(2,3),y=F); crates(-26.2,4.2,0,3,(2,1,3),y=F); chest(-22.7,F,.7,20); prop('industrial_storage_cart',-25.9,F,.9,100,k=.85,c='metal'); prop('wicker_basket_02',-30.0,F,3.6,0,k=1.6,c=None)
    for x in(-28.4,-24,-19.6): K.tube([(x,E,-.1),(x,3.2,-.1)],.008,4,'plain',BLACK); K.lathe if 0 else None; hanglamp(x,3.0,-.1)
    scale(-21.9,F,1.7)
def hanglamp(x,y,z,p=40,c=(1,.90,.72)):
    with K.at(x,y,z): K.lathe([(.24,0),(.20,.08),(.06,.16),(.04,.22)],12,'plain',(.42,.54,.50)); K.lathe([(.0,-.03),(.055,0),(.05,.05)],8,'plain',(1,.93,.78),em=1)
    K.light('POINT',(x,y-.08,z),p,c,.06); K.glow.append(dict(p=[x,y-.02,z],c=list(c),r=.6,k=.5))
def chest(x,y,z,yaw=0,c=(.44,.58,.64)):       # a big box for ice with a lid
    with K.at(x,y,z,yaw): K.bbox(-.62,.06,-.42,.62,.86,.42,.05,'plain',(.80,.82,.78),c='wood',bottom=True); K.bbox(-.66,.84,-.46,.66,.95,.46,.03,'plain',c,bottom=True); [K.box(a-.05,0,-.38,a+.05,.08,.38,'plain',(.3,.3,.3)) for a in(-.5,.5)]; K.box(-.12,.62,-.45,.12,.68,-.42,'plain',(.4,.42,.42))
def scale(x,y,z):
    with K.at(x,y,z): K.box(-.3,0,-.3,.3,.12,.3,'plain',(.44,.50,.52)); K.cyl((0,.12,-.24),(0,1.1,-.24),.03,6,'plain',(.5,.52,.52)); K.cyl((0,1.2,-.26),(0,1.2,-.18),.19,14,'plain',(.84,.82,.76)); K.box(-.28,.12,-.28,.28,.15,.28,'plain',(.66,.68,.68))
def fishtable(x,y,z,yaw,l=2.6,w=.95):
    with K.at(x,y,z,yaw):
        K.box(-l/2,.80,-w/2,l/2,.90,w/2,'terrazzo',(.98,.98,.95)); [K.box(q-.09,0,-w/2+.08,q+.09,.80,w/2-.08,'white',WASH,skip='ud') for q in(-l/2+.2,l/2-.2)]; K.box(-l/2+.28,.10,-w/2+.10,l/2-.28,.16,w/2-.10,'deck',(.9,.85,.8))
        P=lambda u,v:((u-.5)*(l-.16),.90+.055*math.sin(math.pi*u)**.5*math.sin(math.pi*v)**.5+.012*math.sin(u*23)*math.sin(v*17),(v-.5)*(w-.12)); K.sheet(P,10,4,'plain',(.84,.90,.92),two=False,n=(0,1,0))
        n=int(l*7)
        for i in range(n): fishy(-l/2+.2+(l-.4)*(i%(n//2))/(n//2-1),.955,(-.17 if i<n//2 else .17)+R.uniform(-.03,.03),R.uniform(70,110)*(1 if i<n//2 else -1),R.uniform(.95,1.25))
        K.sol(-l/2,0,-w/2,l/2,.95,w/2,'stone')
def containers():      # x 14..31, z -5.2..5.2
    container(21.0,3.35,0,(.44,.58,.64),sign=(512,720,512,150)); container(27.6,3.0,90,(.66,.44,.36)); container(20.0,-3.4,0,(.70,.62,.44),opened=2); container(21.0,3.35,0,(.52,.62,.54),y=2.6)
    container(27.9,3.0,86,(.50,.60,.66),y=2.6)
    # the net store with the fifth door
    x0,x1,z0,z1=25.4,30.6,-5.2,-2.2; K.wall('x',x0,x1,z1-.12,.24,0,3.2,'yellow',(1.0,.98,.92),band=(1.05,'white',(.60,.44,.36))); K.wall('x',x0,x1,z0+.12,.24,0,3.2,'yellow',(1.0,.98,.92),band=(1.05,'white',(.60,.44,.36))); [K.wall('z',z0+.24,z1-.24,x,.24,0,3.2,'yellow',(1.0,.98,.92),band=(1.05,'white',(.60,.44,.36))) for x in(x0+.12,x1-.12)]; K.sol(x0,0,z0,x1,3.2,z1,'stone'); box(x0-.35,3.2,z0-.3,x1+.35,3.34,z1+.55,'conc',CEM,c='stone'); seven(5,'n',z1,26.9,0,(.10,.30,.60)); window('n',z1,29.5,1.35,1.0,1.0,frame=(.34,.20,.14)); window('w',x0,-3.8,1.4,1.0,1.0,frame=(.34,.20,.14)); window('s',z0,28,1.4,1.1,1.0,frame=(.34,.20,.14))
    # planks up to the lower container: a high place with two sides open
    netpile(24.0,0,.2,.95,.85,(.50,.66,.58)); K.sol(23.35,0,-.35,24.65,.62,.75,'cloth'); netpile(17.0,0,.6,.8,.7,(.70,.52,.42)); K.sol(16.45,0,.1,17.55,.5,1.1,'cloth'); netpile(30.6,0,-.2,.9,.8,(.52,.60,.68)); K.sol(30.0,0,-.8,31.2,.6,.4,'cloth')
    crates(24.3,-3.9,90,2,(4,3)); crates(15.6,3.7,0,3,(3,4,2)); crates(15.4,-1.6,80,2,(2,3)); prop('barrel_03',24.1,0,2.4,0,c='metal',tint=(1.0,1.0,.98)); prop('barrel_03',24.05,0,3.1,50,c='metal',tint=(1.0,1.0,.98)); prop('barrel_03',23.7,0,-1.75 if 0 else 1.75,20,c='metal',tint=(1.0,1.0,.98)); prop('wooden_military_crate',18.6,0,-.9,14,c='wood'); prop('wooden_military_crate',18.7,.42,-.95,2,c='wood'); prop('wooden_military_crate',20.6,0,.6,85,c='wood'); chest(29.3,0,-1.3,8,(.72,.62,.46))
def quay():
    # boats pulled out for repair, boxes, net heaps: cover along the open quay
    smallboat(-13.6,0,8.2,12,(.62,.70,.72),(.76,.52,.42)); smallboat(13.8,0,8.4,170,(.80,.72,.56),(.46,.58,.62)); smallboat(-30.2,0,8.6,95,(.56,.66,.60),(.80,.70,.48))
    smallboat(30.6,0,8.0,80,(.70,.56,.48),(.50,.62,.62))
    for x,z,yaw,ny in((-8.6,10.9,2,(3,4,3)),(8.6,10.0,-6,(4,3,3)),(-2.6,7.6,90,(3,2)),(2.7,7.9,90,(2,3)),(-18.2,9.6,88,(3,4,2)),(18.3,9.8,92,(2,4,3)),(-25.4,7.6,0,(4,3,2)),(25.4,7.4,4,(2,3,4)),(-10.9,6.7,0,(2,3)),(9.4,6.8,0,(3,2))): crates(x,z,yaw,len(ny),ny)
    for x,z,r,h,c in((-21.2,8.4,1.05,.95,(.50,.66,.58)),(20.6,8.2,1.05,.95,(.72,.56,.44)),(-6.6,7.9,.7,.55,(.54,.62,.68)),(26.6,10.6,.9,.8,(.50,.64,.60)),(-27.6,11.0,.85,.75,(.66,.60,.50))): netpile(x,0,z,r,h,c); K.sol(x-r*.68,0,z-r*.68,x+r*.68,h*.62,z+r*.68,'cloth')
    prop('industrial_storage_cart',-16.8,0,6.4,40,k=.9,c='metal'); prop('industrial_storage_cart',11.4,0,6.6,-30,k=.9,c='metal'); prop('ocean_buoy',-33.0,0,11.2,0,k=.8,c='metal',tint=(.86,.8,.76)); prop('ocean_buoy',33.2,0,11.3,60,k=.8,c='metal',tint=(.86,.8,.76)); prop('barrel_03',-10.9,0,11.4,0,c='metal',tint=(1.0,1.0,.98)); prop('barrel_03',-10.25,0,11.5,30,c='metal',tint=(1.0,1.0,.98)); prop('barrel_03',10.6,0,11.5,0,c='metal',tint=(1.0,1.0,.98)); prop('propane_tank',16.7,0,11.4,0,c='metal',tint=(.8,.75,.72))
    for x,f in((-16.2,0),(16.2,1)): lamp_post(x,11.9,180)
    for x in(-12.6,28.6): K.tube([(x,0,12.3),(x,1.75,12.3)],.03,6,'plain',GREY); K.sign(3,(341,870,341,154),x,1.75,12.27,1.0,face='s',depth=.03)
    K.sign(3,(0,870,341,154),-19.9 if 0 else -19.5,1.75,12.27,1.0,face='s',depth=.03); K.tube([(-19.5,0,12.3),(-19.5,1.75,12.3)],.03,6,'plain',GREY)
def lamp_post(x,z,yaw,h=7.2):
    with K.at(x,0,z,yaw): K.cyl((0,0,0),(0,h,0),.10,8,'plain',(.56,.58,.58),r2=.06); K.box(-.16,0,-.16,.16,.35,.16,'conc',(.8,.78,.74)); K.tube([(0,h-.1,0),(0,h+.12,.8),(0,h+.10,1.5)],.04,6,'plain',(.56,.58,.58)); K.bbox(-.14,h+.02,1.2,.14,h+.16,1.85,.03,'plain',(.60,.62,.62),bottom=True); K.sol(-.12,0,-.12,.12,h,.12,'metal')
def southside():
    # harbour office in the west, cold store in the east
    x0,x1,z=-28,-16,-15.6; w=dict(band=(1.05,'white',(.42,.54,.64))); H=6.6
    K.wall('x',x0,x1,z-.12,.24,0,H,'white',(1,.99,.95),**w); [K.wall('z',-20.2,z-.24,x,.24,0,H,'white',(1,.99,.95),**w) for x in(x0+.12,x1-.12)]; K.sol(x0,0,-20.5,x1,H,z,'stone'); box(x0-.1,3.42,z-.02,x1+.1,3.6,z+.14,'conc',CEM); box(x0-.1,H-.08,z-.3,x1+.1,H+.08,z+.12,'conc',CEM); parapet(x0,z-.12,x1,z-.12,H,.7,lay='white',tint=(1,.99,.95),c=None); box(x0+.2,H-.2,-20,x1-.2,H,z-.2,'floor2',(.7,.7,.68),skip='wesnd')
    seven(1,'n',z,-22,.0,(.10,.36,.62)); 
    for x in(-26.3,-18.0): window('n',z,x,1.3,1.4,1.3,frame=(.20,.34,.40)); window('n',z,x,4.4,1.3,1.3,frame=(.20,.34,.40))
    window('n',z,-22,4.4,1.3,1.3,frame=(.20,.34,.40)); K.sign(3,(512,400,512,160),-22,3.95 if 0 else 3.98,z+.02,0.01) if 0 else K.sign(3,(512,400,512,160),-24.9 if 0 else -19.9,2.95 if 0 else 3.05,z,2.5,face='n',depth=.07); aircon('n',z,-24.4,5.2); pipe('n',z,-27.8,0,H); pipe('n',z,-16.3,0,H); aircon('e',x1,-17.6,3.2); window('e',x1,-18,4.4,1.2,1.2,frame=(.20,.34,.40)); window('e',x1,-17.3,1.4,1.2,1.2,frame=(.20,.34,.40)); window('w',x0,-17.6,4.4,1.2,1.2,frame=(.20,.34,.40)); prop('painted_wooden_bench',-25.0,0,z+.45,180,c='wood')
    x0,x1=16,28; w=dict(band=(1.05,'white',(.60,.44,.36))); t=(1.02,.96,.86); H=6.0
    K.wall('x',x0,x1,z-.12,.24,0,H,'yellow',t,**w); [K.wall('z',-20.2,z-.24,x,.24,0,H,'yellow',t,**w) for x in(x0+.12,x1-.12)]; K.sol(x0,0,-20.5,x1,H,z,'stone'); box(x0-.1,3.5,z-.02,x1+.1,3.66,z+.14,'conc',CEM); box(x0-.1,H-.08,z-.3,x1+.1,H+.08,z+.12,'conc',CEM); parapet(x0,z-.12,x1,z-.12,H,.6,lay='yellow',tint=t,c=None); box(x0+.2,H-.2,-20,x1-.2,H,z-.2,'floor2',(.7,.7,.68),skip='wesnd')
    seven(2,'n',z,22,.0,(.50,.22,.10)); shutter('n',z,16.6,19.4,0,2.7,(.50,.58,.62)); shutter('n',z,24.7,27.5,0,2.7,(.50,.58,.62)); K.sign(3,(0,560,512,160),26.1 if 0 else 18.0,4.6,z,3.0,face='n',depth=.08,btint=(.3,.2,.16)); aircon('n',z,24.8,4.3); aircon('n',z,26.4,4.3); window('n',z,22,4.2,1.2,1.1,frame=(.34,.20,.14)); pipe('n',z,16.3,0,H); aircon('w',x0,-17.6,3.2); window('w',x0,-17.6,1.4,1.2,1.2,frame=(.34,.20,.14)); window('e',x1,-17.6,4.2,1.2,1.2,frame=(.34,.20,.14))
    # the wall at the back with the gate
    for a,b in((-35,-28),(-16,-3.2),(3.2,16),(28,35)): K.wall('x',a,b,-20.12,.24,0,3.2,'brick',(.92,.85,.80)); box(a,3.2,-20.28,b,3.3,-19.94,'conc',CEM)
    g=(.40,.50,.50)
    for x in(-3.2,3.2): K.box(x-.2,0,-20.35,x+.2,3.7,-19.9,'white',WASH); K.box(x-.27,3.7,-20.42,x+.27,3.84,-19.83,'conc',CEM)
    K.sol(-3.4,0,-20.4,3.4,3.6,-19.95,'metal')
    for a,b in((-3.0,-.03),(.03,3.0)): K.box(a,.10,-20.14,b,2.55,-20.10,'iron',(.72,.86,.86)); [K.box(a,h,-20.10,b,h+.07,-20.05,'plain',g) for h in(.10,1.25,2.50)]; [K.box(q,.10,-20.10,q+.07,2.57,-20.05,'plain',g) for q in(a,b-.07)]; [K.tube([(a+.2+i*.32,2.55,-20.1),(a+.2+i*.32,2.95,-20.1)],.012,5,'plain',g) for i in range(9)]
    K.sign(3,(0,0,1024,200),0,4.35,-20.0,6.4,face='n',depth=.12,btint=(.3,.36,.42)); [K.box(x-.06,3.7,-20.2,x+.06,4.0,-20.06,'plain',GREY) for x in(-3,3)]
    K.sign(2,(0,0,1024,480),-9.6,5.35,-20.05,7.4,face='n',depth=.16); [K.tube([(x,0,-20.45),(x,6.9,-20.3)],.09,7,'plain',(.50,.52,.52)) for x in(-12.4,-6.8)]
    for x in(-14.2,14.4): K.sign(1,(683,0,341,512),x,1.75,-20.0,1.15,face='n')
    K.sign(1,(341,512,342,512),6.0,1.75,-20.0,1.15,face='n'); K.sign(0,(512,860,512,164),9.8,1.9,-20.0,2.6,face='n')
    # tea stall by the gate, trees
    teastall(9.2,-18.2); palm(-14.2,0,-18.6,8.4); palm(13.6,0,-18.9,9.2); palm(-32.0,0,-17.6,8.8); palm(31.6,0,-18.0,9.4); [K.sol(x-.2,0,z-.2,x+.2,6,z+.2,'wood') for x,z in((-14.2,-18.6),(13.6,-18.9),(-32,-17.6),(31.6,-18))]
def teastall(x,z):
    with K.at(x,0,z):
        for a in(-1.3,1.3):
            for b in(-.7,.8): K.cyl((a,0,b),(a,2.3-.12*b,b),.035,6,'plain',(.44,.46,.46)); K.sol(a-.05,0,b-.05,a+.05,2.2,b+.05,'metal')
        K.sheet(lambda u,v:(-1.6+3.2*u,2.44-.36*v,-1.0+2.2*v),1,1,'iron',(1.1,1.25,1.2)); K.slab((-1.6,2.45,-1),(1.6,2.45,-1),(1.6,2.09,1.2),(-1.6,2.09,1.2),.05,'metal'); K.bbox(-1.25,0,.25,1.25,.98,.85,.03,'white',(.46,.62,.62),c='wood'); K.box(-1.3,.98,.2,1.3,1.03,.9,'plain',(.66,.68,.68)); K.sign(0,(0,0,1024,232),0,1.88,1.12,2.3,face='n',depth=.05)
        with K.at(-.7,1.03,.5): K.lathe([(.18,0),(.19,.04),(.17,.08),(.18,.42),(.15,.50),(.07,.56),(.05,.64)],12,'plain',(.72,.54,.34),cap='u')
        for i in range(3):
            with K.at(.0+i*.3,1.03,.5): K.lathe([(.11,0),(.12,.02),(.12,.24),(.09,.28)],9,'plain',(.70,.76,.74)); K.lathe([(.10,.28),(.10,.32)],9,'plain',(.62,.34,.28),cap='u')
        prop('painted_wooden_bench',.2,0,1.9,0,c='wood')
def road():
    # an old boat on stands in the middle of the yard, lorries, autos, barricades
    with K.at(0,0,-10.4,4):
        with K.at(0,1.15,0): old=hull(10.4,3.1,.9,.42,(.64,.66,.62),(.62,.44,.36),bottom=-1.05,bow=.8,inner=(.60,.58,.54)); K.sheet(lambda u,v:(-3.8+5.6*u,2.50+.62*(1-abs(2*v-1)),-1.62+3.24*v),4,2,'smooth',(.62,.74,.76)); [K.tube([(a,2.05,0),(a,2.98,0)],.035,5,'deck',(.8,.75,.7)) for a in(-3.6,1.6)]
        K.box(-4.6,.0,-.10,4.2,.18,.10,'deck',(.7,.65,.6)); 
        for a in(-3.6,-1.2,1.2,3.2):
            K.box(a-.14,0,-1.0,a+.14,.16,1.0,'deck',(.8,.75,.7)); [K.tube([(a,.1,s*1.6),(a,1.45,s*1.28)],.06,6,'deck',(.9,.84,.78)) for s in(-1,1)]
        K.sol(-5.2,0,-1.35,3.6,2.9,1.35,'wood'); K.sol(3.5,0,-.7,5.0,3.0,.7,'wood')
    lorry(-9.6,0,-12.2,97); minitruck(9.6,0,-11.0,-84); auto(-15.4,0,-9.0,160); auto(16.6,0,-9.4,20); prop('covered_car',-27.4,0,-11.4,82,c='cloth',k=.98,shrink=.94,tint=(1.9,2.2,2.5)); minitruck(29.6,0,-9.8,176,(.70,.52,.44))
    for x,z,a in((-5.0,-17.0,20),(4.9,-15.4,-8),(-20.6,-11.6,85),(20.9,-12.2,95),(-12.4,-6.2,4),(12.6,-6.3,-5)): barricade(x,z,a)
    prop('concrete_road_barrier',-4.9,0,-7.0,86,c='stone'); prop('concrete_road_barrier',5.1,0,-6.9,94,c='stone'); prop('concrete_road_barrier',-25.2,0,-12.4,4,c='stone'); prop('concrete_road_barrier',25.6,0,-12.6,-3,c='stone')
    crates(-7.4,-6.4,3,3,(3,4,2)); crates(7.5,-6.3,-4,3,(2,4,3)); crates(-16.4,-13.8,85,2,(4,3)); crates(14.8,-14.2,95,2,(3,4)); prop('old_military_crate',-1.6,0,-15.8,10,c='wood',k=1.2); prop('wooden_military_crate',2.4,0,-15.0,30,c='wood'); prop('barrel_03',-20.2,0,-13.9,0,c='metal',tint=(1.0,1.0,.98)); prop('barrel_03',19.4,0,-14.0,0,c='metal',tint=(1.0,1.0,.98)); prop('portable_generator',14.0,0,-7.4,10,c='metal'); sack(-11.0,0,-7.6,20,(.72,.66,.54)); sack(-10.5,0,-7.9,70,(.70,.66,.56)); sack(11.3,0,-7.8,40,(.72,.66,.54))
    for x in(-10.8,10.8): lamp_post(x,-14.6,0)
def minitruck(x,y,z,yaw,c=(.60,.68,.70)):       # a small carrier with an insulated box for fish
    with K.at(x,y,z,yaw):
        DG=(.13,.13,.14); K.box(-.62,.36,-2.0,.62,.50,1.5,'plain',DG)
        for zz in(1.25,-1.25):
            for s in(-1,1): K.at(s*.62,0,zz,90*s); wheelx(.29,.18,14,(.62,.63,.64)); K.stack.pop()
        K.ring([rrect(w,a,b,zz,r,4,w0) for zz,w,w0,a,b,r in((.62,.74,.76,.40,1.80,.08),(1.35,.74,.77,.40,1.82,.12),(1.72,.72,.77,.40,1.36,.12),(1.96,.68,.75,.42,1.06,.12))],'plain',c,flip=True); K.disc(rrect(.68,.42,1.06,1.96,.12,4,.75),'plain',c,0,(0,0,1)); K.disc(rrect(.74,.40,1.80,.62,.08,4,.76),'plain',c,0,(0,0,-1))
        K.face([(-.62,1.12,1.915),(.62,1.12,1.915),(.60,1.70,1.505),(-.60,1.70,1.505)],'plain',(.06,.08,.10),n=(0,.5,1)); [K.face([(s*.765,1.10,.72),(s*.765,1.10,1.62),(s*.748,1.66,1.36),(s*.748,1.66,.72)],'plain',(.06,.08,.10),n=(s,0,0)) for s in(-1,1)]
        for s in(-1,1): K.box(s*.52-.11,.70,1.95,s*.52+.11,.84,1.985,'plain',(.90,.88,.80)); K.box(s*.60-.07,.60,-2.04,s*.60+.07,.74,-2.0,'plain',(.62,.16,.13)); K.bbox(s*.90-.06,1.18,1.40,s*.90+.06,1.42,1.44,.015,'plain',DG,bottom=True); K.tube([(s*.74,1.2,1.46),(s*.88,1.26,1.43)],.012,5,'plain',DG)
        K.box(-.70,.42,1.94,.70,.56,2.03,'plain',DG); K.sign(2,(512,712,256,156),0,.50,2.03,.34,face='n')
        K.bbox(-.82,.56,-2.02,.82,2.05,.56,.04,'plain',(.84,.84,.80),bottom=True); [K.box(-.84,q,-2.03,.84,q+.05,.57,'plain',(.50,.60,.62)) for q in(.60,1.95)]; [K.sign(3,(512,720,512,150),-.73 if s<0 else -.73,1.35,s*.825,1.9,face='e' if s>0 else 'w') for s in(-1,1)]; K.box(-.02,.66,-2.05,.02,1.94,-2.02,'plain',(.5,.5,.5)); [K.cyl((q,.70,-2.05),(q,1.92,-2.05),.014,5,'plain',(.5,.52,.52)) for q in(-.3,.3)]
        K.sol(-.84,0,-2.05,.84,2.05,.60,'metal'); K.sol(-.76,0,.55,.76,1.75,1.98,'metal')
def ends():
    # west: a long godown, east: another one with containers behind
    for s,lay,t,lo,H in((-1,'blue',(1.0,1.02,1.0),(.42,.54,.60),5.4),(1,'white',(1.0,.96,.88),(.60,.46,.38),5.8)):
        x=s*35.12; K.wall('z',-20.2,13.0,x,.24,0,H,lay,t,band=(1.05,'white',lo)); K.sol(s*35.0,0,-21,s*36,H,20,'stone'); box(s*34.94,H,-20.2,s*35.3,H+.12,13.0,'conc',CEM); f='e' if s<0 else 'w'
        for z in(-13.0,-4.4,4.4): shutter(f,s*35,z-1.6,z+1.6,0,3.0,(.50,.58,.60) if s<0 else (.60,.54,.48))
        for z in(-8.8,0.,9.4): window(f,s*35,z,1.6,1.2,1.1,frame=(.20,.34,.40) if s<0 else (.34,.22,.16)); pipe(f,s*35,z+1.8,0,H)
        for z in(-17,-13,-8.8,-4.4,0,4.4,9.4): window(f,s*35,z,3.9,1.1,.8,frame=(.2,.3,.34),shade=False,bars=False)
        K.sign(1,(683,0,341,512) if s<0 else (341,512,342,512),7.2,1.8,s*35,1.15,face=f); K.sign(1,(683,512,341,512),-10.9,1.7,s*35,.9,face=f); aircon(f,s*35,-16.4,2.8)
        K.box(min(s*35,s*47),5.4,-20,max(s*35,s*47),5.5,13,'iron',(.9,1,1),skip='d'); K.box(min(s*35.2,s*47),0,12.9,max(s*35.2,s*47),H,13.1,lay,t,skip='dw'if 0 else 'd')
        box(s*35.0,0,13.0,s*35.3,2.6,19.6,'conc',(.7,.7,.68)) if 0 else None
    # the ends of the water part: tall ships' sides? here simply the bows of two neighbours
    for x,yaw,p,q in((-37.6,90,(.52,.60,.66),(.74,.52,.42)),(37.6,90,(.66,.52,.44),(.50,.62,.62))):
        with K.at(x,0,19.0,yaw): hull(13.6,4.4,DECK,.70,p,q); K.box(-1,DECK,-1.3,2.4,DECK+2.3,1.3,'hull',CREAM,skip='d'); K.box(-1.25,DECK+2.3,-1.55,2.65,DECK+2.42,1.55,'plain',q); K.cyl((-1.8,DECK,0),(-1.8,7,0),.07,6,'plain',(.7,.68,.62)); rope((-1.8,6.9,0),(6.6,2.6,0),.2,.014)
    K.sol(-35.6,0,13,-35.0,4,20,'wood'); K.sol(35.0,0,13,35.6,4,20,'wood')
    # what stands beyond: roofs and trees of the town, a water tower, cranes, the breakwater with its lighthouse, ships far out
    for x0,x1,z0,z1,h,l,t in((-34,-20,-34,-24,9.2,'white',(.86,.82,.74)),(-18,-8,-36,-25,11.4,'yellow',(.84,.80,.72)),(-5,8,-38,-26,8.6,'white',(.80,.84,.84)),(10,20,-35,-24,12.2,'pink',(.86,.82,.78)),(22,36,-36,-25,9.8,'blue',(.86,.88,.86)),(-60,-49,-20,-4,10.5,'white',(.84,.80,.72)),(-62,-50,0,14,8.2,'yellow',(.84,.80,.74)),(50,62,-22,-6,11.0,'white',(.82,.84,.84)),(50,60,-2,10,8.0,'pink',(.84,.80,.76))):
        box(x0,0,z0,x1,h,z1,l,t,skip='d'); box(x0-.1,h,z0-.1,x1+.1,h+.7,z1+.1,l,tuple(.9*c for c in t),skip='d')
        for f,wl,a0,a1 in(('n',z1,x0,x1),('e',x1,z0,z1),('w',x0,z0,z1)):
            if (f=='n' and z1>-20) or (f=='e' and x1>-30) or (f=='w' and x0<30): continue
            a=a0+1.3
            while a<a1-1:
                for y in np.arange(4.4,h-1.4,2.9): wquad(f,wl,a-.5,a+.5,y,y+1.1,.01,'plain',(.16,.20,.24)); wbox(f,wl,a-.7,a+.7,y+1.2,y+1.28,0,.4,'conc',CEM)
                a+=2.5
    for x,z,h in((-40,-14,10),(-44,4,11),(-24,-23,10),(-6.4,-23.4,10.6),(8.6,-22.6,9.6),(19,-22.8,11),(41,-12,10.4),(44,3,11.5),(-46,10,9.6),(47,9.6,10)): palm(x,0,z,h)
    with K.at(-15,0,-30): [K.cyl((a,0,b),(a*.8,14,b*.8),.22,8,'conc',(.9,.9,.88)) for a in(-2,2) for b in(-2,2)]; K.lathe([(2.6,14),(3.4,15),(3.4,17.2),(2.9,18.2),(.4,18.8)],18,'conc',(.94,.93,.9),cap='u')
    for x,z in((58,30),(70,24)): crane(x,z)
    n=46      # breakwater: big stones in a line, a lighthouse at its end
    for i in range(n): t=i/n; x=-70+t*105; z=52+6*math.sin(t*5); r=R.uniform(1.3,2.2); a=[[(x+math.cos(q)*r*k*(1+.18*math.sin(3*q+i)),SEA-.6+r*.95*h,z+math.sin(q)*r*k*(1+.18*math.cos(2*q+i))) for q in np.arange(7)*2*math.pi/7] for k,h in((1.1,0),(1.0,.7),(.62,1.25),(.03,1.42))]; K.ring(a,'conc',(.46,.46,.45),smooth=False)
    with K.at(35,-.6,55): K.lathe([(3.0,-2),(2.6,.8),(1.55,1.0),(1.15,11.5),(1.5,11.7),(1.5,12.1),(.9,12.15)],16,'white',(1.0,.98,.94)); [K.lathe([(1.55-.4*(y/10.5)+.02,y+1),(1.55-.4*((y+1.7)/10.5)+.02,y+2.7)],16,'plain',(.68,.36,.30)) for y in(1.6,5.4)]; K.lathe([(.8,12.1),(.8,13.6)],10,'plain',(.18,.24,.28)); K.lathe([(1.0,13.6),(.15,14.5)],12,'plain',(.68,.36,.30))
    for x,z,yaw,l,c in((-46,96,8,34,(.46,.50,.56)),(18,120,-4,46,(.56,.46,.42))):       # ships
        with K.at(x,0,z,yaw): K.box(-l/2,SEA-.5,-3,l/2,3.4,3,'plain',c,skip='d'); K.box(-l/2+1.5,3.4,-2.6,-l/2+6,9,2.6,'plain',(.84,.84,.80),skip='d'); [K.box(-l/2+8+i*5.4,3.4,-2.6,-l/2+13+i*5.4,5.8+(i%3)*1.2,2.6,'plain',[(.62,.44,.38),(.44,.56,.60),(.70,.62,.46)][i%3],skip='d') for i in range(int((l-11)/5.4))]
def crane(x,z):
    with K.at(x,0,z,30):
        c=(.58,.62,.64)
        for a in(-4,4):
            for b in(-5,5): K.box(a-.4,0,b-.4,a+.4,19,b+.4,'plain',c,skip='d')
            K.box(a-.4,18,-5,a+.4,19,5,'plain',c)
        K.box(-6,19,-1,28,20.4,1,'plain',c); K.box(-4,10,-5.3,4,10.8,-4.7,'plain',c); K.box(-4,10,4.7,4,10.8,5.3,'plain',c); K.tube([(0,20,0),(0,28,0)],.3,5,'plain',c); K.tube([(0,28,0),(26,20.4,0)],.12,4,'plain',c); K.tube([(0,28,0),(-6,20.4,0)],.12,4,'plain',c)
def everything():
    parts=[('ground',ground),('boats',boats),('ice',icefactory),('hall',markethall),('cont',containers),('quay',quay),('south',southside),('road',road),('ends',ends)]
    for n,f in parts: K.tag=n; k=len(K.f); f(); print(n,sum(len(q[0])-2 for q in K.f[k:]),'triangles',flush=True)
    K.lamps.append(dict(kind='SUN',p=[0,0,0],w=1.,c=[4.4,3.15,1.95],size=.055,aim=None,cone=None,name='sun',az=58,el=19))
    for s in(-1,1):
        for i,(x,z) in enumerate(((32.8,-9.6),(33.2,-2.6),(33.2,2.0),(33.2,5.0))): K.spawns.append(dict(team=0 if s<0 else 1,p=[s*x,0,z],yaw=90 if s<0 else -90))
    SPOTS.update(gold=(0,TOP,-1.7,0),tea0=(9.2,.0,-16.75,0),tea1=(-20.4,.14,-.1,0),tea2=(22.6,0,-.9,0),school=(24.5,0,-7.4,-132),foe=(20.5,0,-10.8,0),lesson=(2,0,0,0),speed=(-24,0,9.6,90),west=(-24,0,9,90),mid=(0,0,6.6,0),east=(24,0,-8,-90))
    P=K.places.append
    for n,b in (('the roof of the ice factory',(-10.2,-5.2,10.2,5.2,3.4,9)),('the stairs to the roof',(-16,-4.8,-10,-2.9,.4,9)),('the stairs to the roof',(10,-4.8,16,-2.9,.4,9)),('the ice factory',(-10.1,-5.1,10.1,5.1,0,3.3)),('the big boat',(-9.4,13.1,9.6,19,0,9)),('the west boat',(-31,13.1,-13.5,19,0,9)),('the east boat',(13.5,13.1,31,19,0,9)),('the fish market',(-31.8,-6,-16.4,5.8,0,9)),('the containers',(14,-5.6,31.6,5.6,0,9)),('the dock',(-35,5.2,35,13.1,0,9)),('the harbour office',(-29,-16.0,-15,-13,0,9)),('the cold store',(15,-16.0,29,-13,0,9)),('the west end',(-35,-20,-31,13,0,9)),('the east end',(31,-20,35,13,0,9)),('the harbour gate',(-16,-20,16,-14.2,0,9)),('the harbour road',(-35,-14.2,35,-5,0,9))): P(dict(name=n,b=list(b)))
# what the tools need to know about the walkable part
FLOORS=[(0.,lambda X,Z:Z<12.6,[(-33,-3),(33,-3),(-7,0),(-24,0)]),(TOP,lambda X,Z:(np.abs(X)<9.8)&(np.abs(Z)<4.8),[(-6,-3.5),(6,-3.5)]),(DECK,lambda X,Z:(Z>13.5)&(Z<17.8),[(-4,14.2),(4,14.2),(-22,14.2),(22,14.2)])]
def stairs(): return [(s*(15.7-5.7*t),3.6*t+1.6,-3.85) for s in(-1,1) for t in np.linspace(0,1,12)]+[(x,DECK*t+1.6,10.7+2.7*t) for x in(-22,-5.2,5.2,22) for t in np.linspace(0,1,5)]
def high(): return [(x,h,z) for x in range(-33,34,3) for z,h in((9,3.4),(-10.5,3.4),(9,5.5),(-10.5,5.5),(0,8.5))]
if __name__=='__main__':
    street.library('/tmp/st'); street.library2("/tmp/hb"); everything(); print(sum(len(q[0])-2 for q in K.f),'triangles',len(K.solid),'solids',len(K.lamps),'lamps',len(K.glow),'glows')
