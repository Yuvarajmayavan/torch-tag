# The street put together. Middle: road from west (x=-25) to east (x=25). North: tailor, the old house, provision shop, back lane.
# South: auto stand, tea shop with the terrace on top and a passage behind, building site, pink house.
from street import *
import street
from vehicles import *
def ground():
    # road with patches, kerbs in black and white, foot paths
    for i in range(10): box(-25+i*5,-.3,-3.5,-20+i*5,0,3.5,'asphalt',(.80,.80,.84),skip='wesnd')
    K.sol(-26,-1,-16,26,0,17,'stone')
    for z0,z1 in((3.5,5.0),(-5.0,-3.5)):
        for i in range(10): box(-25+i*5,-.2,z0,-20+i*5,.14,z1,'floor2',(.95,.92,.88),skip='wesnd')
        K.sol(-25,0,z0,25,.14,z1,'stone'); zk=3.5 if z0>0 else -3.5
        for i in range(63):
            x=-25+i*.8; c=(.76,.74,.69) if i%2 else (.26,.26,.26); s=.06; box(x+.01,0,zk-s if zk>0 else zk-.0,x+.79,.155,zk+.0 if zk>0 else zk+s,'conc',c,skip='d'+('n' if zk>0 else 's'))
    for x0,x1 in((-11,-8.5),(8.5,11)): box(x0,-.2,5,x1,.1,12,'floor2',(.8,.78,.74),skip='wesnd'); K.sol(x0,0,5,x1,.1,12)
    for i in range(10): box(-25+i*5,-.2,12,-20+i*5,.1,15,'floor2',(.72,.70,.68),skip='wesnd')          # back lane
    K.sol(-25,0,12,25,.1,15)
    for i in range(40): x=-24.6+i*1.24; box(x,.1,14.42,x+1.18,.125,14.86,'conc',(.7,.68,.64) if i%7 else (.35,.33,.3),skip='d')      # covered drain
    for x0,x1 in((-25,-21),(21,25)): box(x0,-.2,5,x1,.1,12,'mud',(.9,.85,.8),skip='wesnd'); K.sol(x0,0,5,x1,.1,12)
    box(-25,-.2,-12.5,-9,.05,-5,'mud',(.95,.88,.82),skip='wesnd'); box(9,-.2,-12.5,25,.05,-5,'mud',(1,.92,.84),skip='wesnd'); K.sol(-25,0,-12.5,-9,.05,-5,'dirt'); K.sol(9,0,-12.5,25,.05,-5,'dirt')
    box(-9,-.2,-12.5,9,.12,-5,'terrazzo',(.9,.86,.82),skip='wesnd'); K.sol(-9,0,-12.5,9,.12,-5)
def tailor():        # x -21..-11, z 5..12
    x0,x1=-21,-11; t=(.98,1.02,1.0); lo=(.40,.56,.60)
    K.wall('x',x0,x1,5.12,.24,0,7.2,'blue',t,band=(1.0,'white',lo)); K.wall('z',5.24,12,x0+.12,.24,0,7.2,'blue',t,band=(1.0,'white',lo)); K.wall('z',5.24,12,x1-.12,.24,0,7.2,'blue',t,band=(1.0,'white',lo)); K.wall('x',x0+.24,x1-.24,11.88,.24,0,7.2,'worn',(1,1,1))
    box(x0+.2,7.0,5.2,x1-.2,7.2,11.8,'floor2',(.6,.6,.6),skip='wesnd'); parapet(x0,5.12,x1,5.12,7.2,.7,lay='blue',c=None); parapet(x1-.1,5.2,x1-.1,12,7.2,.7,lay='blue',c=None)
    box(x0-.05,3.42,4.86,x1+.05,3.62,5.0,'conc',CEM); box(x0-.08,7.12,4.9,x1+.08,7.28,5.0,'conc',CEM)
    seven(1,'s',5,-17.5,.14,(.10,.36,.62))
    # the tailor's lit window with rolls of cloth, and his shutter
    a0,a1=-15.4,-12.2; wquad('s',5,a0,a1,.75,2.55,.004,'white',(1,.96,.86),1); wbox('s',5,a0-.1,a1+.1,.55,.75,0,.42,'wood2',(1.5,1.2,1)); wbox('s',5,a0-.1,a0,.75,2.65,0,.36,'wood2',(1.5,1.2,1)); wbox('s',5,a1,a1+.1,.75,2.65,0,.36,'wood2',(1.5,1.2,1)); wbox('s',5,a0-.1,a1+.1,2.55,2.7,0,.4,'wood2',(1.5,1.2,1)); wbox('s',5,a0,a1,1.62,1.66,0,.3,'wood2',(1.5,1.2,1)); K.sol(a0-.1,0,4.6,a1+.1,2.7,5,'wood')
    cs=[(.58,.36,.34),(.70,.58,.38),(.34,.47,.41),(.36,.42,.54),(.56,.42,.50),(.80,.77,.68),(.40,.33,.42),(.36,.50,.51)]
    for r in range(2):
        x=a0+.12
        while x<a1-.15: w=R.uniform(.10,.17); h=R.uniform(.5,.78); c=cs[R.randrange(8)]; K.cyl((x+w/2,.76+r*.9,4.84),(x+w/2,.76+r*.9+h,4.84),w/2,7,'plain',c); x+=w+.015
    K.light('AREA',(-13.8,2.4,4.75),34,(1,.9,.72),2.2,aim=(-13.8,0,4.0)); K.sign(0,(0,232,1024,232),-14.6,3.05,4.98,4.6,face='s',depth=.10); K.light('AREA',(-14.6,3.72,4.3),9,(1,.93,.8),3.2,aim=(-14.6,3.0,5.0))
    for q in(-16.3,-12.9): K.tube([(q,3.62,5),(q,3.85,4.6),(q,3.75,4.35)],.014,5,'plain',BLACK); K.lathe([(0,0),(.0,0)],3,'plain') if 0 else None
    shutter('s',5,-20.7,-18.95,.14,2.5,(.42,.56,.60))
    # balcony with washing
    box(-19.4,3.42,3.75,-12.6,3.6,5.0,'conc',CEM,c='stone'); jali(-19.4,-12.6,3.6,3.8,.82); jali(3.85,5.0,3.6,-19.4,.82,ax='z'); jali(3.85,5.0,3.6,-12.6,.82,ax='z')
    for x in(-19.2,-16,-12.8): box(x-.09,3.1,3.85,x+.09,3.42,5,'conc',CEM,skip='un')
    window('s',5,-18.3,4.5,1.3,1.35,leaf=(.12,.30,.28)); plaindoor('s',5,-16.0,3.6,.95,2.1,(.12,.30,.28)); window('s',5,-13.7,4.5,1.3,1.35,lit=(1,.72,.36),leaf=(.12,.30,.28)); K.light('POINT',(-13.7,5.2,4.6),7,(1,.62,.28),.2)
    cloth(-19.2,-14.2,5.75,4.15,[(.55,.8,(.86,.2,.15)),(.5,.62,(.92,.9,.84)),(.9,1.0,(.12,.35,.62)),(.45,.7,(.95,.7,.12)),(.6,.85,(.2,.5,.3)),(.5,.6,(.8,.75,.7))])
    aircon('e',x1,7.0,3.2); pipe('e',x1,6.2,.1,7.2); window('e',x1,9.6,4.3,1.1,1.2,lit=(.65,.8,1)); window('e',x1,9.6,1.35,1.0,1.0); meter('e',x1,8.2,1.3)
    window('n',12,-13.5,1.4,1.0,1.0); window('n',12,-13.5,4.4,1.1,1.2,lit=(1,.66,.3)); window('n',12,-18.5,4.4,1.1,1.2); plaindoor('n',12,-16.2,.1,.95,2.0,(.35,.12,.10)); pipe('n',12,-11.8,.1,7.2); pipe('n',12,-15.0,.1,7.2,.04); aircon('n',12,-19.6,2.6); tubelight('n',12,-16.2,2.55,.9,(.75,.95,1),13)
    window('w',x0,8.5,4.4,1.1,1.2); K.sign(1,(0,0,341,512),7.0,1.9,x0,1.0,face='w'); K.sign(1,(341,0,342,512),8.15,1.9,x0,1.0,face='w'); K.sign(1,(0,0,341,512),9.3,1.9,x0,1.0,face='w')
def oldhouse():      # x -8.5..8.5, z 5..12: porch, hall with an open court in the middle, seventh door
    F=.45; red=(1,1,1); box(-8.52,0,6.62,8.52,F,12.02,'conc',(.62,.52,.46),skip='sud'); W0=(1.0,.80,.50); lo=(.42,.35,.30)
    box(-8.6,0,4.95,8.6,F,6.6,'oxide',red,skip='nd',c='stone'); box(-8.6,F-.06,4.89,8.6,F,4.95,'oxide',(.8,.8,.8),skip='n')
    for a in(-4.65,4.65): box(a-.95,.14,4.6,a+.95,.30,4.95,'oxide',red,skip='nd',c='stone')
    K.wall('x',-8.5,8.5,6.75,.3,F,4.6,'white',W0,holes=[(-5.35,-3.95,F,2.75),(3.95,5.35,F,2.75)],band=(1.35,'white',lo))
    # frames of the two ways in
    for a in(-4.65,4.65):
        for s in(-1,1): box(a+s*.7-.07,F,6.52,a+s*.7+.07,2.82,6.98,'wood',DTEAK)
        box(a-.77,2.68,6.52,a+.77,2.82,6.98,'wood',DTEAK); leaves('s',6.52,a-.6,a+.6,2.68,.02); garland((a-.75,2.75,6.48),(a+.75,2.75,6.48),.16,n=13)
        for s in(-1,1): box(a+s*.66-(.0 if s>0 else .62),F+.02,6.98+0,a+s*.66+(.62 if s>0 else 0),2.62,7.04,'wood',TEAK) # leaves stand open inside
    for a in(-1.9,1.9): window('s',6.6,a,1.55,1.15,1.25,frame=(.20,.42,.36),shade=False,leaf=(.10,.36,.33),lit=(.30,.16,.07))
    for a in(-7.3,7.3): window('s',6.6,a,1.65,.9,1.1,frame=(.20,.42,.36),shade=False,leaf=(.10,.36,.33))
    # niches with lamps in the middle of the front wall
    for a in(-.45,0,.45): wquad('s',6.6,a-.11,a+.11,1.55,1.85,.003,'plain',(.10,.05,.03)); wbox('s',6.6,a-.14,a+.14,1.50,1.55,0,.1,'conc',(.9,.75,.5)); diya(a,1.55,6.53,.55)
    # pillars of turned wood
    for x in(-8.0,-6.35,-2.95,-1.0,1.0,2.95,6.35,8.0):
        with K.at(x,F,5.25): K.box(-.16,0,-.16,.16,.16,.16,'conc',(.55,.5,.46),c=None); K.lathe([(.12,.16),(.135,.22),(.10,.30),(.115,.9),(.125,1.5),(.10,2.05),(.135,2.14),(.14,2.2),(.10,2.26)],10,'wood',DTEAK); K.box(-.30,2.26,-.10,.30,2.40,.10,'wood',DTEAK); K.sol(-.15,0,-.15,.15,2.4,.15,'wood')
        K.tube([(x+.13*math.cos(q),F+.4+q*.085,5.25+.13*math.sin(q)) for q in np.linspace(0,6*math.pi,40)],.024,5,'plain',(1,.55,.05)) if abs(x) in(2.95,6.35) else None
    box(-8.7,2.85,5.13,8.7,3.02,5.37,'wood',DTEAK)
    # roof: a ring of tiles round the open court. R ridge, E outer edge, I inner edge
    Rg=lambda i:[(-5.6,4.75,7.35),(5.6,4.75,7.35),(5.6,4.75,11.15),(-5.6,4.75,11.15)][i]; E=[(-9.05,2.92,4.25),(9.05,2.92,4.25),(9.05,3.15,12.55),(-9.05,3.15,12.55)]; I=[(-2.95,3.35,8.15),(2.95,3.35,8.15),(2.95,3.35,10.45),(-2.95,3.35,10.45)]
    for i in range(4):
        j=(i+1)%4
        for A,B,C,D in((E[i],E[j],Rg(j),Rg(i)),(I[i],I[j],Rg(j),Rg(i))):
            A,B,C,D=[V(q,float) for q in(A,B,C,D)]; e=(B-A)/np.linalg.norm(B-A); up=(D-A)-e*np.dot(D-A,e); L0=np.linalg.norm(up); g=up/L0; k=1/2.3; uv=[(np.dot(q-A,e)*k,np.dot(q-A,g)*k) for q in(A,B,C,D)]
            K.face([A,B,C,D],'tiles',(.62,.50,.46),0,uv,n=(0,1,0)); dn=V((0,-.13,0)); K.face([A+dn,B+dn,C+dn,D+dn],'wood2',(1.5,1.2,1.0),0,[(v*2.2,u*2.2) for u,v in uv],n=(0,-1,0)); K.face([A,B,B+dn,A+dn],'tiles',(.55,.36,.30),n=(A-D)*V((1,0,1)))
            m=max(3,int(np.linalg.norm(B-A)/.62)); K.slab(tuple(A),tuple(B),tuple(C),tuple(D),.2,'wood')
            for q in range(m+1):      # rafters
                t=q/m; a=A+(B-A)*t+dn; b=D+(C-D)*t+dn; b=a+(b-a)*.93; w=e*.035; K.face([a-w,a+w,b+w,b-w][:4],'wood',DTEAK,n=(0,-1,0)) if 0 else None; h=V((0,-.09,0)); K.face([a-w+h,a+w+h,b+w+h,b-w+h],'wood',DTEAK,n=(0,-1,0)); K.face([a-w,a-w+h,b-w+h,b-w],'wood',DTEAK,n=-e); K.face([a+w,a+w+h,b+w+h,b+w],'wood',DTEAK,n=e)
        rt=[V(Rg(i),float)+V((0,.05,0)),V(Rg(j),float)+V((0,.05,0))]; K.tube(rt,.10,6,'tiles',(.6,.4,.34)); K.tube([V(E[i],float)+V((0,.05,0)),V(Rg(i),float)+V((0,.06,0))],.09,6,'tiles',(.6,.4,.34))
    # inside
    box(-8.2,F-.1,6.9,8.2,F,11.7,'oxide',red,skip='wesnd'); K.sol(-8.5,0,6.6,8.5,F,12,'stone')
    # (the court lies a step deeper: drawn as a dark wet floor with a stone edge)
    box(-2.75,F,8.25,2.75,F+.012,10.35,'floor2',(.55,.55,.56),skip='d'); [box(*q,'conc',(.62,.55,.5),skip='d',c=None) for q in((-2.95,F,8.05,2.95,F+.05,8.25),(-2.95,F,10.35,2.95,F+.05,10.55),(-2.95,F,8.25,-2.75,F+.05,10.35),(2.75,F,8.25,2.95,F+.05,10.35))]
    inn=(1.0,.86,.62)
    K.wall('x',-8.5,8.5,11.85,.3,F,4.4,'white',inn,holes=[(-6.95,-5.55,F,2.7),(5.55,6.95,F,2.7)],band=(1.5,'white',(.36,.55,.50)))
    for x in(-8.35,8.35): K.wall('z',6.9,11.7,x,.3,F,4.6,'white',inn if 1 else inn,holes=[(9.1,10.4,F,2.7)],band=(1.5,'white',(.36,.55,.50)))
    for a in(-6.25,6.25): [box(a+s*.7-.06,F,11.62,a+s*.7+.06,2.76,12.06,'wood',DTEAK) for s in(-1,1)]; box(a-.76,2.64,11.62,a+.76,2.76,12.06,'wood',DTEAK)
    for x in(-8.35,8.35): [box(x-.2,F,9.75+s*.65-.05,x+.2,2.76,9.75+s*.65+.05,'wood',DTEAK) for s in(-1,1)]; box(x-.2,2.64,9.04,x+.2,2.76,10.46,'wood',DTEAK)
    for x,z in((-2.85,8.15),(2.85,8.15),(-2.85,10.45),(2.85,10.45)):
        with K.at(x,F,z): K.box(-.17,0,-.17,.17,.18,.17,'conc',(.55,.5,.46)); K.lathe([(.12,.18),(.14,.25),(.105,.34),(.12,1.2),(.105,2.2),(.15,2.3),(.15,2.4),(.11,2.46)],10,'wood',DTEAK); K.box(-.34,2.46,-.11,.34,2.62,.11,'wood',DTEAK); K.box(-.11,2.46,-.34,.11,2.62,.34,'wood',DTEAK); K.sol(-.15,0,-.15,.15,2.9,.15,'wood')
    for a,b in(((-2.95,3.07,8.07),(2.95,3.24,8.23)),((-2.95,3.07,10.37),(2.95,3.24,10.53))): box(*a,*b,'wood',DTEAK)
    for x in(-2.85,2.85): box(x-.08,3.07,8.1,x+.08,3.24,10.5,'wood',DTEAK)
    seven(7,'s',11.7,0,F,(.55,.10,.08)); 
    # a swing, a cot, a cupboard, pictures, brass pots, lamps
    for s in(-1,1): K.tube([(-5.6+s*.62,4.3,8.6),(-5.6+s*.62,F+.5,8.6)],.012,5,'plain',(.65,.5,.2))
    box(-6.4,F+.44,8.32,-4.8,F+.50,8.88,'wood',TEAK,c='wood'); prop('painted_wooden_cabinet_02',7.6,F,8.0,-90,c='wood',h=2.1); prop('old_bed_frame',6.4,F,11.0,90,c='wood',h=.9); prop('television_02',-7.7,F+.82,11.2,140,c=None); prop('wooden_table_02',-7.65,F,11.15,90,c='wood')
    for i,(x,z) in enumerate(((-3.4,11.3),(-3.0,11.42),(3.1,11.35),(3.5,11.4))): prop('brass_pot_01',x,F,z,40*i,k=1.25,c=None)
    for x,y in((-7,2.0),(3.4,1.95),(-3.2,2.0)): K.sign(1,(683,0,341,512),x,y,11.7,.42,face='s',depth=.03,back='wood',btint=DTEAK) if x>0 else wbox('s',11.7,x-.24,x+.24,y-.3,y+.3,0,.03,'wood',DTEAK)
    for x,z,p in((-5.6,9.4,52),(5.6,9.4,52),(0,7.5,30),(0,11.0,26)): K.tube([(x,4.5,z),(x,3.0,z)],.008,4,'plain',BLACK); K.lathe if 0 else None; lantern(x,2.78,z,p)
    for x in(-2.4,-1.2,1.2,2.4): diya(x,F+.05,8.15,.45); diya(x,F+.05,10.45,.45)
    tulsi=K.at(0,F+.012,9.3); K.box(-.3,0,-.3,.3,.12,.3,'conc',(.8,.45,.3)); K.bbox(-.22,.12,-.22,.22,.75,.22,.02,'white',(.95,.55,.30)); K.box(-.27,.75,-.27,.27,.83,.27,'conc',(.9,.5,.3)); K.sol(-.3,0,-.3,.3,.83,.3,'stone'); K.stack.pop()
    for i in range(16):
        an=i*2.4; r=.05+.11*R.random(); K.sheet(lambda u,v,an=an,r=r:(math.cos(an)*r*v*1.5+(u-.5)*.07*math.sin(an),F+.84+.42*v*(1-.3*v)+.03*math.sin(i),9.3+math.sin(an)*r*v*1.5-(u-.5)*.07*math.cos(an)),1,3,'plain',(.12,.30,.09))
    # porch: lamps along the edge, a bench, sacks, banana plants
    for i in range(18): x=-8.2+i*.965; (abs(abs(x)-4.65)>1.05) and diya(x,F,5.02,.35)
    plant(-5.95,.14,4.55,2.6); plant(-3.35,.14,4.55,2.5); plant(5.95,.14,4.55,2.6); plant(3.35,.14,4.55,2.4); prop('painted_wooden_bench',-7.2,F,6.2,180,c='wood'); prop('wicker_basket_01',7.4,F,6.2,20,k=1.3,c=None); prop('metal_jug',7.75,F,5.8,0,c=None)
    for x in(-6.9,0,6.9): lantern(x,2.38,5.95,26)
def provisions():    # x 11..21, z 5..12: open shop, way through to the back lane
    y=(1.04,1.0,.86); lo=(.55,.30,.12); H=7.0
    K.wall('x',11,21,5.12,.24,0,H,'yellow',y,holes=[(12.2,17.2,0,2.75)],band=(1.0,'white',lo)); K.wall('z',5.24,12,11.12,.24,0,H,'yellow',y,band=(1.0,'white',lo)); K.wall('z',5.24,12,20.88,.24,0,H,'yellow',y,band=(1.0,'white',lo)); K.wall('x',11.24,20.76,11.88,.24,0,H,'worn',WHITE,holes=[(12.4,13.8,0,2.4)])
    K.wall('z',5.24,11.76,17.7,.2,0,3.3,'white',(.80,1.0,.90)); K.wall('x',14.3,17.6,9.3,.2,0,3.3,'white',(.80,1.0,.90)); K.wall('z',9.4,11.76,14.4,.2,0,3.3,'white',(.80,1.0,.90)); K.wall('z',5.24,11.76,11.34,.2,0,3.3,'white',(.80,1.0,.90))
    box(11.24,-.1,5.0,17.8,.14,11.9,'terrazzo',(.95,.95,.92),skip='wesnd'); K.sol(11,0,5,17.8,.14,12); box(11.24,3.3,5.24,17.8,3.42,11.76,'smooth',(.95,.95,.92),skip='wesnu',c='stone')
    box(10.95,3.45,4.86,21.05,3.63,5.0,'conc',CEM); box(10.92,H-.08,4.9,21.08,H+.08,5.0,'conc',CEM); parapet(11,5.12,21,5.12,H,.6,lay='yellow',c=None)
    wbox('s',5,12.1,17.3,2.75,3.05,0,.3,'smooth',(.42,.45,.5)); K.sign(0,(0,464,1024,232),14.7,3.62,4.98,5.0,face='s',depth=.12,em=0); K.light('AREA',(14.7,4.4,4.1),16,(1,.95,.8),3.6,aim=(14.7,3.5,5))
    # striped awning
    for i in range(10): x0=12.0+i*.55; c=(.52,.56,.52) if i%2 else (.88,.85,.78); K.sheet(lambda u,v,x0=x0:(x0+u*.55,2.92-v*.52-.05*math.sin(v*3.14),4.95-v*1.35),1,4,'plain',c); K.face([(x0,2.40,3.60),(x0+.55,2.40,3.60),(x0+.55,2.22,3.60),(x0+.275,2.16,3.60)],'plain',c,n=(0,0,-1)); K.face([(x0,2.40,3.605),(x0+.55,2.40,3.605),(x0+.55,2.22,3.605),(x0+.275,2.16,3.605)],'plain',c,n=(0,0,1))
    for x in(12.05,17.45): K.tube([(x,2.4,3.62),(x,2.35,4.95)],.016,5,'plain',STEEL)
    # shelves full of goods, counter, sacks, jars
    cs=[(.86,.14,.12),(.95,.70,.10),(.12,.42,.24),(.10,.28,.62),(.92,.88,.80),(.75,.30,.55),(.15,.55,.60),(.55,.28,.12)]
    for wl,ax,a0,a1,fc in((9.2,'s',14.5,17.5,'s'),(17.6,'w',5.6,9.1,'w')):
        for r in range(5):
            y0=.75+r*.46; wbox(fc,wl,a0,a1,y0-.03,y0,0,.36,'wood2',(1.6,1.4,1.2)); a=a0+.05
            while a<a1-.15:
                w=R.uniform(.09,.24); h=R.uniform(.16,.38); d=R.uniform(.12,.28); c=cs[R.randrange(8)]; n=min(int((a1-.05-a)/w),R.randint(1,4))
                for q in range(n): wbox(fc,wl,a+q*w,a+(q+1)*w-.008,y0,y0+h,.04,.04+d,'plain',c); wbox(fc,wl,a+q*w+.01,a+(q+1)*w-.018,y0+h*.35,y0+h*.7,.04+d,.043+d,'plain',cs[(R.randrange(8))])
                a+=n*w+.03
        K.sol(*((a0,0,wl-.38,a1,3,wl) if ax=='s' else (wl-.38,0,a0,wl,3,a1)),'wood')
    K.bbox(14.3,.14,6.7,17.0,1.12,7.3,.03,'wood2',(1.8,1.2,.8),c='wood'); box(14.25,1.12,6.64,17.05,1.17,7.36,'plain',(.55,.57,.6)); 
    for i in range(6):
        with K.at(14.6+i*.27,1.17,6.86): K.lathe([(.085,0),(.095,.02),(.095,.2),(.07,.24)],8,'plain',cs[i]); K.lathe([(.078,.24),(.078,.29)],8,'plain',(.8,.1,.1),cap='u')
    for i,(x,z) in enumerate(((12.3,8.4),(12.35,7.7),(12.9,8.75),(17.2,4.62),(16.6,4.6))): sack(x,.14,z,R.uniform(0,90),(.80,.70,.50) if i%2 else (.9,.87,.8))
    prop('plastic_jerrycan',13.35,.14,9.0,30,c=None); prop('cardboard_box_01',11.75,.14,6.0,10,k=1.5,c='wood'); prop('cardboard_box_01',11.8,.65,6.02,-20,k=1.1,c=None); banana(12.7,2.2,4.55); banana(13.1,2.15,4.55)
    tubelight('w',17.6,7.6,2.95,1.2,(.80,.95,1),46); tubelight('s',9.2,15.6,2.95,1.2,(.85,.96,1),40); K.light('POINT',(13.1,2.6,10.8),16,(1,.65,.3),.1); K.cyl((13.1,2.75,10.8),(13.1,2.85,10.8),.05,8,'plain',(1,.8,.5),em=1); K.glow.append(dict(p=[13.1,2.78,10.8],c=[1,.65,.3],r=.6,k=.6))
    # upstairs
    window('s',5,12.9,4.75,1.3,1.3,leaf=(.36,.14,.10),lit=(1,.70,.36)); window('s',5,19.2,4.75,1.3,1.3,leaf=(.36,.14,.10)); K.light('POINT',(12.9,5.4,4.6),7,(1,.6,.28),.2); aircon('s',5,17.5,5.0); shutter('s',5,18.2,20.4,.14,2.6,(.60,.42,.34)); K.sign(1,(683,512,341,512),17.75,1.6,5,.62,face='s'); pipe('s',5,20.8,.14,H)
    window('e',21,7.0,4.6,1.1,1.2); window('e',21,9.8,1.4,1.1,1.1); K.sign(1,(683,0,341,512),8.4,1.9,21,1.0,face='e'); K.sign(1,(0,512,341,512),7.25,1.9,21,1.0,face='e'); aircon('e',21,10.8,3.0); pipe('w',11,6.0,.1,H); window('w',11,8.8,4.4,1.1,1.2,lit=(1,.7,.36)); aircon('w',11,10.6,2.8)
    window('n',12,16.5,1.5,1.0,1.0); window('n',12,16.5,4.5,1.1,1.2); window('n',12,19.4,4.5,1.1,1.2,lit=(.6,.8,1)); pipe('n',12,18.0,.1,H); plaindoor('n',12,19.3,.1,.95,2.0,(.12,.26,.4)); meter('n',12,14.4,1.3); aircon('n',12,15.0,2.7); box(11.2,H-.2,5.2,20.8,H,11.8,'floor2',(.6,.6,.6),skip='wesnd')
def sack(x,y,z,yaw,c):
    with K.at(x,y,z,yaw): K.ring([[(.27*w*math.copysign(abs(math.cos(t))**.7,math.cos(t)),h,.20*w*math.copysign(abs(math.sin(t))**.7,math.sin(t))) for t in np.arange(12)*math.pi/6] for h,w in((0,.86),(.10,1.06),(.32,1.08),(.50,.95),(.58,.62),(.62,.34),(.70,.42))],'plain',c); K.sol(-.24,0,-.18,.24,.6,.18,'cloth')
def banana(x,y,z):
    K.tube([(x,y+.35,z),(x,y,z),(x+.03,y-.5,z)],.018,5,'plain',(.25,.32,.10))
    for r in range(5):
        for i in range(7): a=i*.9+r; p=V((x,y-.08-r*.09,z)); d=V((math.cos(a),0,math.sin(a))); K.tube([p+d*.02,p+d*.09+V((0,.015,0)),p+d*.115+V((0,.07,0))],[.012,.017,.006],5,'plain',(.92,.74,.12))
def teashop():       # x -9..9, z -12.5..-5: tea shop, two closed rooms, passage behind, terrace on top
    T=3.5; g=(.78,.92,.84); lo=(.26,.36,.33); H=3.3
    K.wall('x',-9,9,-5.12,.24,0,H,'white',g,holes=[(-3.7,3.7,0,2.7)],band=(1.0,'white',lo),skip='d'); K.wall('z',-9.2,-5.24,-8.88,.24,0,H,'white',g,band=(1.0,'white',lo)); K.wall('z',-9.2,-5.24,8.88,.24,0,H,'white',g,band=(1.0,'white',lo)); K.wall('z',-9.1,-5.24,-4.2,.2,0,H,'white',(1,.93,.74)); K.wall('z',-9.1,-5.24,4.2,.2,0,H,'white',(1,.93,.74))
    K.wall('x',-9,9,-9.2,.24,0,H,'white',(.95,.9,.78),holes=[(1.7,3.1,0,2.5)],band=(1.0,'white',(.42,.35,.30)))
    # terrace floor and its edge
    box(-9,H,-12.5,9,T,-5,'floor2',(.95,.86,.78),skip='d',c='stone'); box(-9,H-.02,-12.5,9,H,-5,'smooth',(.85,.85,.82),skip='wesnu'); box(-9.1,H,-5.0,9.1,T+.02,-4.86,'conc',CEM)
    parapet(-9,-5.1,9,-5.1,T,.92,lay='worn',tint=(1.0,.95,.88)); parapet(-8.9,-7.2,-8.9,-5.2,T,.92,lay='worn',tint=(1.0,.95,.88)); parapet(8.9,-7.2,8.9,-5.2,T,.92,lay='worn',tint=(1.0,.95,.88)); parapet(-8.9,-12.4,-8.9,-8.6,T,.92,lay='worn',tint=(1.0,.95,.88)); parapet(8.9,-12.4,8.9,-8.6,T,.92,lay='worn',tint=(1.0,.95,.88)); parapet(-9,-12.42,9,-12.42,T,1.5,lay='worn',tint=WHITE)
    # stairs up from both yards
    for s in(-1,1):
        n=18; 
        for i in range(n): xa=s*(14.4-5.4*i/n); xb=s*9.0; h=.05+(T-.05)*(i+1)/n; box(xa,h-(T-.05)/n-.02,-8.6,s*(14.4-5.4*(i+1)/n),h,-7.2,'conc',(.95,.9,.84),skip='nd'+('e' if s<0 else 'w')); 
        K.ramp(min(s*14.4,s*9),-8.6,max(s*14.4,s*9),-7.2,.05,T,'+x' if s<0 else '-x')
        for z in(-8.6,-7.2): # side walls with a slope
            a=V((s*14.4,.05,z)); b=V((s*9.0,T,z)); K.face([a,(s*9.0,.05,z),b],'yellow',(1,.96,.88),n=(0,0,-1 if z<-8 else 1)); q0=.14; at=lambda t:a+(b-a)*t; K.tube([at(q0)+V((0,.86,0)),b+V((0,.86,0))],.024,6,'plain',(.36,.38,.38)); K.tube([at(q0)+V((0,.45,0)),b+V((0,.45,0))],.012,5,'plain',(.36,.38,.38)); [K.tube([at(t),at(t)+V((0,.86,0))],.016,5,'plain',(.36,.38,.38)) for t in np.linspace(q0,.985,8)]
            for i in range(16): u,w=at(q0+(1-q0)*i/16),at(q0+(1-q0)*(i+1)/16); K.sol(min(u[0],w[0]),max(0,u[1]-.05),z-.03,max(u[0],w[0]),(u[1]+w[1])/2+.86,z+.03,'metal',1)      # it holds people, bullets go through
        K.sol(min(s*11.2,s*9),0,-8.6,max(s*11.2,s*9),2.0,-7.2,'stone')
    # tea shop: counter with the boiler, glasses, buns, bench, poster wall
    K.bbox(-3.5,.12,-5.75,-.4,1.05,-5.05,.03,'white',(.44,.52,.49),c='wood'); box(-3.56,1.05,-5.82,-.34,1.10,-4.98,'plain',(.62,.63,.66)); K.sign(2,(0,712,512,312),-1.95,.58,-5.045,1.5,face='n')
    with K.at(-3.05,1.10,-5.42): K.lathe([(.20,0),(.21,.04),(.19,.08),(.20,.46),(.17,.56),(.08,.62),(.05,.70),(.09,.74),(.06,.78)],14,'plain',(.85,.55,.22),cap='u'); K.cyl((.0,.18,.18),(.0,.18,.30),.022,6,'plain',(.8,.6,.3)); K.cyl((0,.10,.28),(0,.18,.28),.014,6,'plain',(.8,.6,.3))
    for i in range(14):
        with K.at(-2.5+(i%7)*.115,1.10,-5.25-(i//7)*.12): K.lathe([(.026,0),(.036,.085)],7,'plain',(.75,.82,.8)); K.lathe([(.024,.004),(.033,.066),(.0,.067)],7,'plain',(.55,.26,.09))
    for i in range(3):
        with K.at(-1.35+i*.32,1.10,-5.42): K.lathe([(.12,0),(.13,.02),(.13,.26),(.10,.30)],10,'plain',(.75,.80,.78)); K.lathe([(.115,.02),(.115,.18),(.0,.19)],9,'plain',[(.80,.48,.15),(.62,.30,.10),(.88,.72,.45)][i]); K.lathe([(.105,.30),(.105,.34)],10,'plain',(.85,.12,.1),cap='u')
    prop('painted_wooden_bench',-2.2,.12,-8.55,0,c='wood'); prop('painted_wooden_bench',-.6,.12,-8.55,0,c='wood'); prop('round_wooden_table_01',-1.4,.12,-7.4,0,k=.62,c='wood'); prop('plastic_monobloc_chair_01',.7,.12,-7.8,-60,c='wood'); prop('boombox',-3.85,1.72,-6.9,90,k=.8,c=None); wbox('e',-4.1,-7.4,-6.4,1.66,1.72,0,.34,'wood2',(1.6,1.3,1.1)); prop('ceiling_fan',0,2.72,-7.1,20,k=.85,c=None)
    for i,p in enumerate(((0,0,341,512),(341,0,342,512),(341,512,342,512))): K.sign(1,p,-3.2+i*.98,2.0,-9.08,.80,face='n')
    K.sign(1,(683,512,341,512),-6.0,1.75,4.1,.7,face='w'); window('n',-5,-6.6,1.35,1.3,1.2,frame=(.5,.2,.12),lit=(1,.7,.35)); K.light('POINT',(-6.6,1.9,-4.6),6,(1,.6,.28),.2); window('n',-5,6.2,1.35,1.3,1.2,frame=(.5,.2,.12)); plaindoor('n',-5,-7.95+.0,.14,.95,2.1,(.36,.12,.1)) ; plaindoor('n',-5,7.9,.14,.95,2.1,(.36,.12,.1)); K.sign(0,(512,860,512,164),4.95,1.75,-4.998,1.1,face='n')
    K.sign(0,(0,0,1024,232),0,3.02,-4.84,5.2,face='n',depth=.12); 
    for q in(-1.7,1.7): K.light('AREA',(q,3.75,-4.2),13,(1,.9,.72),1.6,aim=(q,3.0,-5))
    tubelight('e',-4.1,-7.6,2.5,1.2,(.80,1,.92),44); tubelight('w',4.1,-6.6,2.5,1.2,(.80,1,.92),44); K.light('POINT',(-1.9,2.2,-5.6),26,(1,.62,.28),.06); K.tube([(-1.9,2.7,-5.6),(-1.9,2.3,-5.6)],.008,4,'plain',BLACK); K.cyl((-1.9,2.22,-5.6),(-1.9,2.3,-5.6),.04,8,'plain',(1,.8,.5),em=1); K.glow.append(dict(p=[-1.9,2.25,-5.6],c=[1,.62,.28],r=.7,k=.7)); banana(-3.2,2.4,-4.9); banana(-2.8,2.35,-4.9)
    for i in range(12): c=[(.95,.7,.1),(.85,.15,.12),(.15,.5,.25),(.2,.35,.7)][i%4]; x=-3.5+i*.1; K.box(x,1.9,-4.99,x+.085,2.35,-4.97,'plain',c)
    # passage: arches, lamps, sixth door
    for x in(-9,-4.5,4.5,9): box(x-.2,0,-12.5,x+.2,H,-12.2,'yellow',(1,.96,.88),c='stone',skip='sd'); box(x-.2,2.7,-12.3,x+.2,H,-9.3,'yellow',(1,.96,.88),skip='sn',c='stone')
    K.wall('x',-9,9,-12.62,.24,0,T,'yellow',(1.02,.98,.86),band=(1.1,'white',(.42,.34,.28))); seven(6,'n',-12.5,0,.12,(.45,.12,.42))
    for x in(-6.7,6.7): tubelight('n',-12.5,x,2.45,1.1,(.80,.95,1),40)
    for x in(-3.0,3.0): lantern(x,2.5,-10.6,16); K.tube([(x,3.3,-10.6),(x,2.72,-10.6)],.008,4,'plain',BLACK)
    K.sign(1,(0,512,341,512),-3.0,1.7,-12.5,.72,face='n'); K.sign(1,(683,0,341,512),3.1,1.7,-12.5,.72,face='n'); prop('power_box_01',5.6,1.2,-12.44,0,c=None,k=1.2) if 0 else meter('n',-12.5,5.4,1.35); meter('n',-12.5,5.85,1.35); window('s',-9.3,-6.6,1.5,1.1,1.0,shade=False); window('s',-9.3,6.6,1.5,1.1,1.0,shade=False,lit=(.9,.75,.45))
    prop('old_tyre',-8.3,.42,-9.75,20,c=None,pitch=78); prop('wooden_stool_01',7.6,.12,-9.9,10,c='wood')
    # terrace: stair head room with the fourth door, water tank, washing, a cot, plants, lights
    y=T; K.wall('x',-1.9,1.9,-9.86,.2,y,y+2.75,'blue',(1,1,1)); K.wall('z',-12.4,-9.96,-1.8,.2,y,y+2.75,'blue',(1,1,1)); K.wall('z',-12.4,-9.96,1.8,.2,y,y+2.75,'blue',(1,1,1)); box(-2.15,y+2.75,-12.5,2.15,y+2.9,-9.45,'conc',CEM,c='stone'); seven(4,'n',-9.76,0,y,(.08,.42,.30))
    tank(6.6,y,-11.0); prop('old_bed_frame',-5.6,y,-11.3,90,c='wood',h=.8,k=1); prop('plastic_monobloc_chair_01',4.2,y,-6.4,200,c='wood'); prop('potted_plant_04',-8.4,y,-9.4,0,k=2.6,c=None); prop('planter_pot_clay',-8.35,y,-10.1,0,k=1.5,c=None); prop('potted_plant_04',-8.3,y,-10.7,90,k=2.2,c=None); prop('potted_plant_04',8.35,y,-6.3,40,k=2.4,c=None)
    for x in(-7.6,-2.6): K.tube([(x,y,-8.9),(x,y+2.0,-8.9)],.025,6,'plain',(.35,.4,.42))
    cloth(-7.6,-2.6,y+1.95,-8.9,[(.6,.9,(.92,.88,.8)),(.95,1.15,(.75,.12,.35)),(.5,.7,(.1,.4,.6)),(.5,.8,(.95,.72,.1)),(.8,1.1,(.15,.45,.3)),(.45,.65,(.85,.3,.12))]); prop('wooden_military_crate',3.4,y,-8.3,15,c='wood'); prop('wooden_military_crate',3.5,y+.42,-8.35,-8,c='wood',k=.9); prop('exterior_aircon_unit',-3.4,y,-5.6,180,c='metal',only=[0,1]) if 0 else None
    K.bbox(-3.4,y,-7.1,-2.0,y+1.0,-6.4,.03,'conc',(.85,.82,.78),c='stone'); K.bbox(6.0,y,-8.0,7.4,y+1.0,-7.3,.03,'brick',(.9,.8,.75),c='stone'); dish(7.9,y+.95,-5.2)
    for x in range(-8,9,1): diya(x,y+.99,-5.1,.22) if x%2==0 else None
    lantern(-1.35,y+2.35,-9.4,30); lantern(1.35,y+2.35,-9.4,30); K.light("POINT",(6.0,y+2.2,-9.2),40,(1,.65,.32),.08); K.glow.append(dict(p=[6.0,y+2.25,-9.2],c=[1,.65,.32],r=.6,k=.6)); K.tube([(6.0,y,-9.2),(6.0,y+2.25,-9.2)],.025,6,'plain',(.35,.4,.42)); K.cyl((6,y+2.2,-9.2),(6,y+2.3,-9.2),.05,8,'plain',(1,.8,.5),em=1)
def tank(x,y,z):
    for a in(-.7,.7):
        for b in(-.7,.7): box(x+a-.12,y,z+b-.12,x+a+.12,y+.6,z+b+.12,'brick',(.9,.85,.8),skip='d')
    box(x-1,y+.6,z-1,x+1,y+.72,z+1,'conc',CEM); 
    with K.at(x,y+.72,z): K.lathe([(.86,0),(.88,.05)]+[(.88+(.03 if i%2 else 0),.12+i*.16) for i in range(8)]+[(.80,1.42),(.45,1.62),(.26,1.66),(.26,1.76)],18,'plain',(.055,.055,.06),cap='u')
    K.sol(x-.95,y,z-.95,x+.95,y+2.4,z+.95,'metal'); K.tube([(x+.9,y+.9,z),(x+1.15,y+.9,z),(x+1.15,y,z)],.025,6,'plain',(.75,.75,.72))
def dish(x,y,z):
    K.tube([(x,y,z),(x,y+.5,z)],.02,6,'plain',STEEL); n=V((.4,.5,.75)); n/=np.linalg.norm(n); u=np.cross(n,(0,1,0)); u/=np.linalg.norm(u); w=np.cross(n,u); c=V((x,y+.62,z)); K.ring([[c+(u*math.cos(t)+w*math.sin(t))*r+n*(r*r*.45) for t in np.arange(14)*math.pi/7] for r in(.02,.16,.30,.38)],'plain',(.75,.76,.78),two=True); K.tube([c,c+n*.42],.012,5,'plain',STEEL)
def yards():
    # west: auto stand under a tin roof, low wall to the road
    parapet(-20.9,-5.05,-16.4,-5.05,0,1.05,.2,lay='worn'); parapet(-14.9,-5.05,-13.0,-5.05,0,1.05,.2,lay='worn')
    K.wall('x',-25,-9,-12.62,.24,0,3.4,'brick',(.9,.82,.78)); box(-25,3.4,-12.78,-9,3.5,-12.44,'conc',CEM)
    for x in(-20.2,-15.2):
        for z in(-12.2,-8.4): K.cyl((x,0,z),(x,2.75,z),.05,7,'plain',(.30,.42,.40)); K.sol(x-.06,0,z-.06,x+.06,2.7,z+.06,'metal')
    K.sheet(lambda u,v:(-20.6+u*5.8,2.72+.42*v,-8.0-v*4.4),1,1,'iron',(1.25,1.3,1.3)); K.slab((-20.6,2.74,-8.0),(-14.8,2.74,-8.0),(-14.8,3.14,-12.4),(-20.6,3.14,-12.4),.06,'metal'); K.sign(0,(512,860,512,164),-23.0,1.7,-12.5,2.6,face='n'); K.sign(0,(512,696,512,164),-12.4,1.9,-12.5,3.0,face='n')
    tubelight('n',-12.4,-17.7,2.55,1.2,(1,.93,.78),64); prop('metal_toolbox',-15.0,.05,-11.9,30,c=None); 
    for i,(x,z,a) in enumerate(((-14.2,-12.0,0),(-14.25,-11.95,25),(-13.6,-12.05,60))): prop('old_tyre',x,.05+(.17 if i==1 else 0),z,a,c=None,pitch=90,k=1.05)
    K.sol(-14.6,0,-12.4,-13.3,.45,-11.6,'cloth'); prop('Barrel_01',-20.7,.05,-7.0,0,c='metal',tint=(.6,.75,1.1)); prop('Barrel_01',-20.1,.05,-6.6,60,c='metal',tint=(1.1,.7,.5)); prop('wooden_military_crate',-10.2,.05,-11.8,85,c='wood'); prop('wooden_military_crate',-10.25,.47,-11.75,95,c='wood'); prop('old_military_crate',-10.9,.05,-10.6,10,c='wood',k=1.2)
    K.sign(2,(512,868,512,156),-22.4,1.3,-9.6,1.4,face='n',depth=.04); [K.tube([(x,0,-9.62),(x,1.6,-9.62)],.03,6,'plain',STEEL) for x in(-23,-21.8)]
    # east: building site. Sand, bricks, drums, scaffold; pink house with the second door
    K.wall('x',9,15.2,-12.62,.24,0,3.4,'brick',(.9,.82,.78)); box(9,3.4,-12.78,15.2,3.5,-12.44,'conc',CEM); K.sign(0,(512,860,512,164),11.4,1.8,-12.5,2.6,face='n')
    heap(12.6,.05,-11.0,1.5,1.05,(1,.9,.72)); heap(10.4,.05,-5.9,1.0,.62,(.75,.7,.66)); K.sol(11.6,0,-12.0,13.6,.85,-10.1,'dirt'); K.sol(9.8,0,-6.4,11.0,.5,-5.5,'dirt')
    for i in range(3): K.box(13.95,.05+i*.36,-5.95,15.15,.05+(i+1)*.36-.02,-5.3,'brick',(1,.9,.85))
    K.sol(13.95,0,-5.95,15.15,1.13,-5.3,'stone'); prop('Barrel_01',14.6,.05,-9.6,0,c='metal',tint=(.55,.75,.9)); prop('Barrel_01',14.7,.05,-10.3,40,c='metal',tint=(1,.75,.45)); prop('wooden_bucket_01',12.2,.05,-9.4,0,c=None); prop('tool_cart',9.9,.05,-11.4,90,c='metal'); prop('portable_generator',11.6,.05,-6.0,0,c='metal',k=1.2) if 0 else None
    parapet(9.4,-5.05,11.9,-5.05,0,1.05,.2,lay='worn')
    # the lane beside the pink house: an old brick wall, a locked iron gate, a NammaVelai poster
    K.wall('x',21,25.1,-12.62,.24,0,3.4,'brick',(.9,.82,.78)); box(21,3.4,-12.78,25.1,3.5,-12.44,'conc',CEM); g=(.34,.39,.38)
    for x in(21.35,23.25): K.box(x-.11,.05,-12.5,x+.11,2.75,-12.30,'conc',(.80,.77,.72)); K.box(x-.15,2.75,-12.5,x+.15,2.85,-12.26,'conc',CEM)
    K.sol(21.2,0,-12.5,23.4,2.8,-12.28,'metal')
    for a,b in((21.47,22.29),(22.31,23.13)):
        K.box(a,.12,-12.44,b,2.45,-12.40,'iron',(.60,.64,.62)); [K.box(a,h,-12.40,b,h+.06,-12.36,'plain',g) for h in(.12,.86,1.62,2.39)]; [K.box(x,.12,-12.40,x+.06,2.45,-12.36,'plain',g) for x in(a,b-.06)]; [K.tube([(a+.14+i*.135,.9,-12.37),(a+.14+i*.135,2.45,-12.37),(a+.14+i*.135,2.62,-12.37)],.011,5,'plain',g) for i in range(5)]
    K.tube([(22.18,1.36,-12.34),(22.24,1.28,-12.31),(22.36,1.28,-12.31),(22.42,1.36,-12.34)],.013,5,'plain',(.5,.5,.5)); K.box(22.255,1.12,-12.335,22.345,1.25,-12.295,'plain',(.62,.52,.30)); K.sign(1,(341,512,342,512),24.15,1.75,-12.5,1.15,face='n'); tubelight('n',-12.5,22.3,3.05,1.0,(1,.90,.74),30)
def pink():          # x 15.2..21, z -12.5..-5
    p=(.92,.86,.80); lo=(.38,.32,.30); H=6.8
    K.wall('x',15.2,21,-5.12,.24,0,H,'white',p,band=(1.0,'white',lo)); K.wall('z',-12.5,-5.24,15.32,.24,0,H,'white',p,band=(1.0,'white',lo)); K.wall('z',-12.5,-5.24,20.88,.24,0,H,'white',p,band=(1.0,'white',lo)); K.wall('x',15.44,20.76,-12.38,.24,0,H,'worn',WHITE); box(15.1,3.4,-5.0,21.1,3.58,-4.86,'conc',CEM); box(15.1,H-.08,-5.0,21.1,H+.08,-4.88,'conc',CEM); parapet(15.2,-5.12,21,-5.12,H,.7,lay='white',tint=p,c=None); box(15.4,H-.2,-12.3,20.8,H,-5.2,'floor2',(.6,.6,.6),skip='wesnd')
    seven(2,'n',-5,17.5,.14,(.62,.34,.06)); window('n',-5,19.9,1.4,1.1,1.2,frame=(.2,.3,.5),leaf=(.14,.22,.42),lit=(1,.7,.35)); window('n',-5,16.7,4.6,1.2,1.3,frame=(.2,.3,.5),leaf=(.14,.22,.42),lit=(.7,.85,1)); window('n',-5,19.5,4.6,1.2,1.3,frame=(.2,.3,.5),leaf=(.14,.22,.42)); K.light('POINT',(19.9,2.0,-4.6),6,(1,.6,.28),.2)
    aircon('n',-5,18.1,4.4); pipe('n',-5,15.5,.14,H); window('w',15.2,-7.0,4.5,1.1,1.2,lit=(1,.7,.35)); window('w',15.2,-10.0,4.5,1.1,1.2); window('w',15.2,-10.8,1.4,1.0,1.0); K.sign(1,(341,0,342,512),-6.3,1.9,15.2,1.1,face='w'); K.sign(1,(341,512,342,512),-7.6,1.9,15.2,1.1,face='w'); window('e',21,-7.0,1.4,1.1,1.1); window('e',21,-9.6,4.5,1.1,1.2,lit=(1,.75,.4)); aircon('e',21,-10.6,2.7); pipe('e',21,-8.4,.1,H); shutter('e',21,-11.9,-10.2,.05,2.4,(.45,.5,.62)) if 0 else None
def heap(x,y,z,r,h,c,n=18):
    K.ring([[(x+math.cos(t)*r*q*(1+.10*math.sin(3*t+q*4)+.06*math.sin(7*t)),y+h*(1-q)**1.25*(1+.05*math.sin(5*t+q*9)) if q<1 else y,z+math.sin(t)*r*q*(1+.10*math.cos(2*t+1))) for t in np.arange(n)*2*math.pi/n] for q in(1,.8,.6,.42,.25,.1,.01)],'mud',c)
def northside():     # the houses behind the back lane
    walls=[(-25,-17,6.4,'white',(.92,.84,.76),(.40,.32,.28)),(-17,-6,7.6,'white',(.96,.88,.70),(.40,.31,.25)),(-6,3,5.6,'blue',(1,1,1),(.2,.38,.42)),(3,14,7.0,'yellow',(1,.98,.9),(.5,.3,.12)),(14,25,6.2,'white',(.74,.92,.98),(.18,.3,.5))]
    for x0,x1,h,l,t,lo in walls: K.wall('x',x0,x1,15.12,.24,0,h,l,t,band=(1.0,'white',lo)); box(x0-.04,h,14.92,x1+.04,h+.12,15.3,'conc',CEM); parapet(x0,15.14,x1,15.14,h+.12,.6,lay=l,tint=t,c=None)
    seven(3,'s',15,-10,.1,(.20,.44,.14)); seven(5,'s',15,10,.1,(.10,.30,.60))
    window('s',15,-22.6,1.4,1.1,1.1); window('s',15,-19.4,4.0,1.2,1.2,lit=(1,.72,.38)); window('s',15,-22.6,4.0,1.2,1.2); plaindoor('s',15,-19.4,.1,.95,2.05,(.14,.3,.24)); aircon('s',15,-21.0,3.4); pipe('s',15,-17.3,.1,6.4); pipe('s',15,-24.4,.1,6.4)
    window('s',15,-14.6,1.45,1.1,1.1,lit=(.95,.62,.3),leaf=(.3,.14,.08)); window('s',15,-14.6,4.6,1.2,1.3,leaf=(.3,.14,.08)); window('s',15,-8.0,4.6,1.2,1.3,leaf=(.3,.14,.08),lit=(.7,.85,1)); window('s',15,-11.4,4.6,1.2,1.3,leaf=(.3,.14,.08)); aircon('s',15,-7.0,2.7); meter('s',15,-12.5,1.3); meter('s',15,-12.95,1.3); pipe('s',15,-6.3,.1,7.6); K.light('POINT',(-14.6,2,14.6),6,(1,.55,.24),.2)
    window('s',15,-3.8,1.4,1.2,1.1); window('s',15,.8,1.4,1.2,1.1,lit=(1,.75,.4)); plaindoor('s',15,-1.5,.1,1.0,2.05,(.45,.16,.1)); window('s',15,-2.6,3.6,1.1,1.1,lit=(1,.6,.3)); window('s',15,.9,3.6,1.1,1.1); K.sign(1,(0,512,341,512),2.35,1.6,15,.6,face='s'); tubelight('s',15,-1.5,2.55,1.0,(.80,.96,1),24); aircon('s',15,-4.9,2.9)
    window('s',15,5.6,1.4,1.1,1.1,leaf=(.12,.26,.36)); window('s',15,5.6,4.3,1.2,1.3,leaf=(.12,.26,.36),lit=(1,.72,.38)); window('s',15,9.2,4.3,1.2,1.3,leaf=(.12,.26,.36)); window('s',15,12.6,4.3,1.2,1.3,leaf=(.12,.26,.36)); aircon('s',15,7.4,3.0); pipe('s',15,3.3,.1,7.0); meter('s',15,13.2,1.3)
    window('s',15,16.4,1.4,1.1,1.1,lit=(1,.7,.35)); window('s',15,16.4,4.0,1.2,1.2); window('s',15,20,4.0,1.2,1.2,lit=(.7,.88,1)); window('s',15,23.2,4.0,1.2,1.2); plaindoor('s',15,19.2,.1,.95,2.05,(.3,.12,.3)); K.sign(1,(341,0,342,512),21.8,1.65,15,.7,face='s'); aircon('s',15,18.0,3.3); pipe('s',15,24.5,.1,6.2); K.light('POINT',(16.4,2,14.6),6,(1,.55,.24),.2)
    # things in the lane
    prop('Barrel_01',-23.6,.1,14.2,0,c='metal',tint=(.6,.8,1)); prop('wooden_military_crate',-6.9,.1,14.35,5,c='wood'); prop('wooden_military_crate',-6.85,.52,14.32,-6,c='wood',k=.92); prop('old_military_crate',-3.9,.1,12.5,0,c='wood',k=1.25); prop('utility_box_02',4.0,.1,14.5,180,c='metal'); prop('Barrel_01',14.9,.1,12.5,0,c='metal'); prop('Barrel_01',15.5,.1,12.45,70,c='metal',tint=(1.1,.8,.6)); prop('worn_metal_rack',-14.6,.1,12.42,0,c='metal') if 0 else None; prop('plastic_jerrycan',-6.0,.1,14.5,70,c=None); prop('metal_stool_01',21.3,.1,14.4,0,c=None)
    K.bbox(-.8,.1,12.35,.9,1.15,12.95,.03,'conc',(.8,.78,.72),c='stone'); K.bbox(17.2,.1,13.0,18.4,1.1,13.7,.03,'brick',(.95,.85,.8),c='stone')
def halogen(x,y,z,aim,power=130):       # a work lamp on a pole
    K.tube([(x,0,z),(x,y,z)],.04,6,'plain',(.56,.50,.38)); d=V(aim,float)-V((x,y,z),float); yw=math.degrees(math.atan2(d[0],d[2]))
    with K.at(x,y,z,yw): K.bbox(-.2,-.13,-.08,.2,.13,.06,.02,'plain',(.10,.10,.11),bottom=True); box(-.17,-.10,.06,.17,.10,.068,'plain',(1,.95,.82),em=1); p=K.W((0,0,.16))
    K.light('SPOT',tuple(p),power,(1,.92,.76),.12,aim=aim,cone=138); K.glow.append(dict(p=p.tolist(),c=[1,.93,.78],r=1.5,k=.8))
def morelight():
    halogen(24.4,3.0,9.4,(20.5,0,6.0)); halogen(-24.4,3.0,9.0,(-21,0,5.5),110); halogen(9.7,3.1,-12.1,(13.4,0,-7.8),120); halogen(-9.6,3.1,-12.1,(-13.5,0,-8.0),90)
    tubelight('s',15,-21.0,2.95,1.2,(.80,.95,1),36); tubelight('s',15,17.6,2.75,1.2,(.80,.95,1),36)
    for x in(-3.2,3.4): K.tube([(x,3.0,15),(x,3.05,14.7),(x,2.9,14.6),(x,2.75,14.6)],.014,5,'plain',(.1,.09,.08)); lantern(x,2.48,14.6,20,(1,.58,.24))
    for a,b in(((-7.4,3.4,12.0),(-5.4,4.4,14.95)),((-1.0,3.4,12.0),(1.0,4.3,14.95)),((6.4,3.4,12.0),(4.6,4.4,14.95)),((-14.0,4.6,12.0),(-12.2,4.8,14.95)),((14.6,4.6,12.0),(12.8,4.8,14.95))): bulbs(a,b,8,.35,power=.9)
    K.tube([(-7.6,3.5,-8.9),(-7.6,5.8,-8.9)],.025,6,'plain',(.35,.4,.42)); lantern(-7.6,5.62,-8.75,26); lantern(-4.4,5.3,-5.45,12) if 0 else None
    for a,b,n in(((-7.6,5.5,-8.9),(-1.95,6.2,-9.8),14),((1.95,6.2,-9.8),(6.0,5.72,-9.2),10),((6.0,5.72,-9.2),(8.8,4.6,-5.2),12),((-7.6,5.5,-8.9),(-8.8,4.6,-5.2),10)): bulbs(a,b,n,.35,power=.9)
def ends():
    # west: a wall with the big picture, spawn yard gates
    for z0,z1,h,l,t in((-12.5,-4,5.6,'white',(1,.86,.6)),(-4,6,8.8,'worn',(1,1,1)),(6,15,6.4,'blue',(1,1,1))): K.wall('z',z0,z1,-25.12,.24,0,h,l,t); box(-25.3,h,z0,-24.94,h+.12,z1,'conc',CEM)
    K.sign(2,(0,0,1024,480),1,5.6,-25,8.0,face='e',depth=.18,back='plain'); [K.light('AREA',(-22.6,9.0,1+a),60,(1,.92,.85),1.0,aim=(-25,5.4,1+a)) for a in(-2.4,2.4)]; [K.tube([(-25,9.1,1+a),(-22.7,9.05,1+a)],.03,6,'plain',BLACK) for a in(-2.4,2.4)]
    window('e',-25,-8,1.5,1.2,1.2); window('e',-25,-8,3.6,1.2,1.2,lit=(1,.7,.36)); window('e',-25,11,4.0,1.2,1.2,lit=(1,.7,.36)); plaindoor('e',-25,11,.1,1.0,2.1,(.36,.14,.1)); shutter('e',-25,-3,3.2,0,2.7,(.45,.52,.60)); aircon('e',-25,8.8,3.0); K.sign(1,(683,0,341,512),4.6,1.8,-25,1.0,face='e'); pipe('e',-25,5.7,0,8.6)
    # east: barricades of the metro work, and behind them the pillar of the metro line
    n=11
    for i in range(n):
        z=-12.5+27.5*i/n; w=27.5/n; box(24.93,0,z+.02,25.05,2.45,z+w-.02,'plain',(.37,.43,.47),skip='e'); K.sign(2,(0,480,1024,232),z+w/2,1.45,24.93,w-.06,face='w') if i%2==0 else K.sign(0,(0,860,512,164),z+w/2,1.45,24.93,w-.2,face='w') if i==5 and 0 else [box(24.9,.35+q*.42,z+.06,24.93,.42+q*.42,z+w-.06,'plain',(.43,.49,.53)) for q in range(5)]
        box(24.86,0,z-.04,24.98,2.6,z+.04,'plain',(.56,.50,.38))
        if i%2: K.cyl((24.95,2.6,z),(24.95,2.72,z),.05,8,'plain',(1,.45,.05),em=1); K.glow.append(dict(p=[24.93,2.68,z],c=[1,.42,.04],r=.8,k=.9,b=1)); K.light('POINT',(24.7,2.75,z),3,(1,.42,.05),.05)
    K.sol(24.9,0,-13,25.3,3.4,16,'metal'); K.sol(-25.4,0,-13,-25,6,16,'stone')
    with K.at(34,0,2): K.lathe([(1.25,0),(1.25,8.6),(1.7,9.4),(3.6,10.6)],16,'conc',(.9,.9,.92)); K.box(-4.6,10.5,-1.6,4.6,11.5,1.6,'conc',(.9,.9,.92)); 
    for s in(0,): box(29.2,11.5,-60,38.8,12.3,60,'conc',(.85,.85,.88)); box(29.0,12.3,-60,29.3,13.3,60,'conc',(.95,.95,.98)); [K.glow.append(dict(p=[29.0,13.6,z],c=[1,.85,.6],r=1.2,k=.35)) for z in range(-30,34,8)]
    for z in(-34,38):
        with K.at(34,0,z): K.lathe([(1.25,0),(1.25,8.6),(1.7,9.4),(3.6,10.6)],12,'conc',(.9,.9,.92))
    for x,z,h in((-28.5,-6,10),(-29,9,11.5),(-14,19,10),(5.5,20,12),(18,19.5,10.5),(-6,-16.5,9.5),(13,-17,11),(-20,-17.5,10.5),(28,-9,10),(28.5,12,11)): palm(x,0,z,h)
    # roofs behind: what you see over the walls
    for x0,x1,z0,z1,h,l,t in((-25,-14,16,24,8.8,'yellow',(.9,.85,.8)),(-13,-2,18,26,11,'white',(.8,.75,.7)),(0,12,17,26,9.4,'pink',(.9,.85,.8)),(13,25,17,25,10.5,'white',(.7,.8,.9)),(-25,-12,-22,-14.5,9.2,'white',(.85,.75,.6)),(-10,4,-24,-14.2,8.4,'blue',(.8,.8,.8)),(6,20,-23,-14.5,10.6,'yellow',(.85,.8,.75)),(-38,-26,-14,-2,10,'pink',(.85,.8,.8)),(-38,-26,2,16,12.5,'white',(.8,.8,.7))):
        box(x0,0,z0,x1,h,z1,l,tuple(.8*c for c in t),skip='d'); box(x0-.1,h,z0-.1,x1+.1,h+.7,z1+.1,l,tuple(.7*c for c in t),skip='d')
        for f,wl,a0,a1 in(('s',z0,x0,x1),('n',z1,x0,x1),('e',x1,z0,z1),('w',x0,z0,z1)):
            if (f=='s' and z0<0) or (f=='n' and z0>0) or (f=='w' and x0<0): continue
            a=a0+1.3
            while a<a1-1:
                for y in np.arange(4.4 if z0>0 or z0<-12 else 5.4,h-1.4,2.9): lt=R.random(); wquad(f,wl,a-.5,a+.5,y,y+1.1,.01,'plain',(1,.68,.32) if lt<.28 else (.65,.82,1) if lt<.40 else (.03,.04,.05),1 if lt<.40 else 0)
                a+=2.5
def road():
    lorry(1.7,0,.55,83); auto(-10.0,0,-1.7,112); auto(10.6,0,1.9,-70); auto(-17.7,.05,-10.2,180); auto(-7.6,.1,13.45,88) if 0 else None; cart(-5.0,0,2.35,8); prop('covered_car',15.6,0,2.25,90,c='cloth',k=.98,shrink=.94,tint=(2.6,3.0,3.6))
    for x,z,a in((-14.6,1.35,12),(-15.9,1.1,-4),(14.4,-1.9,8),(20.4,.6,80),(-20.6,-.9,95),(6.8,-2.5,-15)): barricade(x,z,a)
    prop('concrete_road_barrier',-3.7,0,-2.75,4,c='stone'); prop('concrete_road_barrier',-2.1,0,-2.7,-3,c='stone'); prop('plastic_monobloc_chair_01',3.5,.14,-4.5,30,c=None); prop('plastic_monobloc_chair_01',4.35,.14,-4.35,-20,c=None); prop('wooden_stool_01',-3.9,.14,-4.45,0,c=None); prop('plastic_jerrycan',-4.4,.14,-4.75,20,c=None); prop('painted_wooden_bench',1.9,.14,-4.62,180,c='wood')
    # poles with a tangle of wires, lamps over the road
    for x in(-12.0,0.4,12.4): pole(x,3.85)
    for a,b in((-12.0,.4),(.4,12.4)):
        for q in(-.5,-.2,.2,.5): cable((a,7.3,3.85+q),(b,7.3,3.85+q),.42)
        cable((a,6.2,3.8),(b,6.4,3.8),.6,.02); cable((a,6.1,3.75),(b,6.2,3.9),.75,.014)
    for q in(-.5,.2,.5): cable((-12,7.3,3.85+q),(-25,7.6,3.4+q),.45); cable((12.4,7.3,3.85+q),(25.5,7.2,4+q),.45)
    for a,b in(((-12,6.6,3.85),(-13.4,6.9,5)),((-12,6.5,3.85),(-9,4.5,-5)),((.4,6.6,3.85),(4,4.5,-5.1)),((.4,6.5,3.85),(-3,4.6,7)),((12.4,6.6,3.85),(16.4,6.6,-5)),((12.4,6.5,3.85),(13,6.4,5)),((-12,6.4,3.85),(-19,5.6,5))): cable(a,b,.35)
    # the festival: strings of lights from house to house
    for i,(a,b,n) in enumerate((((-15.5,5.3,3.75),(-12.4,4.45,-5.0),15),((-8.9,3.1,4.3),(-8.6,4.5,-4.95),15),((-4.2,4.5,-4.95),(-7.8,3.05,4.3),15),((-1.5,3.05,4.3),(1.2,4.5,-4.95),15),((7.6,4.5,-4.95),(4.8,3.05,4.3),15),((8.9,3.1,4.3),(8.9,4.5,-4.95),15),((13.0,4.4,4.9),(16.2,4.4,-4.95),16),((18.6,5.2,4.9),(19.6,4.6,-4.95),16),((-20.6,5.2,4.9),(-20.4,5.2,-5.0),16))): bulbs(a,b,n,.55,power=.9 if i%2==0 else .8)
    for y,x0,x1 in((3.0,-8.9,8.9),): bulbs((x0,y,4.22),(x1,y,4.22),40,.0,cols=((1,.62,.22),(1,.72,.3)),power=.35,r=.026,halo=.17)
    bulbs((-9,4.5,-4.98),(9,4.5,-4.98),34,.0,cols=((.25,.55,1),(.3,1,.75),(1,.3,.7)),power=.35,r=.026,halo=.17)
    K.sign(0,(0,696,512,164),-10.1,2.55,3.75,1.9,face='s',depth=.05); K.tube([(-10.9,0,3.8),(-10.9,2.9,3.8)],.035,7,'plain',(.2,.35,.28)); K.tube([(-9.3,0,3.8),(-9.3,2.9,3.8)],.035,7,'plain',(.2,.35,.28)); K.sol(-10.95,0,3.75,-10.85,2.8,3.85,'metal'); K.sol(-9.35,0,3.75,-9.25,2.8,3.85,'metal')
    for i,(x,z,s,k) in enumerate(((-6.5,.8,1.5,'paper'),(3.9,-1.9,1.7,'paper'),(-12.5,-2.2,1.4,'paper'),(12.6,-.6,1.6,'paper'),(-1.2,2.6,1.3,'paper'),(8.0,2.9,1.2,'oil'),(-8.8,-.4,1.5,'oil'),(18.5,1.0,1.4,'oil'),(-19,2.0,1.6,'crack'),(5.6,1.4,1.7,'crack'),(-3.2,-.6,1.5,'crack'),(-16.9,-9.8,1.3,'oil'))): K.decal.append(dict(k=k,p=[x,.006,z],w=s,yaw=37*i)) 
    for x,z,w in((-4.65,4.15,1.5),(4.65,4.15,1.5),(0,4.2,1.7),(-14,4.1,1.3)): K.decal.append(dict(k='kolam0' if x else 'kolam1',p=[x,.148,z],w=w,yaw=0))
def pole(x,z):
    K.cyl((x,0,z),(x,8.0,z),.14,8,'conc',(.9,.88,.84),r2=.10); K.sol(x-.13,0,z-.13,x+.13,7.8,z+.13,'stone'); box(x-.05,7.15,z-.75,x+.05,7.27,z+.75,'rust',(.6,.55,.5))
    for q in(-.6,-.25,.25,.6): K.lathe([(0,0)],3,'plain') if 0 else K.cyl((x,7.27,z+q),(x,7.42,z+q),.035,6,'plain',(.75,.72,.68))
    K.tube([(x,6.0,z),(x,6.45,z-.9),(x,6.5,z-1.9)],.035,7,'plain',(.45,.47,.48)); K.bbox(x-.13,6.38,z-2.5,x+.13,6.54,z-1.85,.03,'plain',(.5,.52,.53),bottom=True); box(x-.10,6.365,z-2.44,x+.10,6.378,z-1.92,'plain',(1,.62,.25),em=1); K.light('SPOT',(x,6.3,z-2.2),520,(1,.55,.20),.12,aim=(x,0,z-2.9),cone=128); K.glow.append(dict(p=[x,6.32,z-2.2],c=[1,.55,.2],r=2.0,k=.8)); K.bbox(x-.22,1.35,z-.36,x+.22,1.95,z-.14,.02,'green',(1.2,1.2,1.1)); K.sign(0,(512,860,512,164),x,1.15,z-.145,.34,face='s') if 0 else None
def barricade(x,z,yaw):       # the yellow steel barricades of every Chennai road
    with K.at(x,0,z,yaw):
        y=(.74,.63,.34)
        for a in(-.75,.75): K.tube([(a,0,-.28),(a,1.12,0),(a,0,.28)],.022,6,'plain',y)
        for h in(.28,1.12): K.tube([(-.75,h,0),(.75,h,0)],.022,6,'plain',y)
        box(-.72,.42,-.015,.72,1.02,.015,'plain',y); 
        for i in range(4): u=-.62+i*.36; K.face([(u,.44,-.018),(u+.16,.44,-.018),(u+.30,1.0,-.018),(u+.14,1.0,-.018)],'plain',(.17,.17,.17),n=(0,0,-1)); K.face([(u,.44,.018),(u+.16,.44,.018),(u+.30,1.0,.018),(u+.14,1.0,.018)],'plain',(.17,.17,.17),n=(0,0,1))
        K.sol(-.78,0,-.06,.78,1.14,.06,'metal')
def cart(x,y,z,yaw):          # vegetable cart with a cloth roof and a gas lamp
    with K.at(x,y,z,yaw):
        box(-.95,.78,-.48,.95,.86,.48,'wood2',(1.8,1.4,1.1)); 
        for a in(-.93,.93): box(a-.02,.86,-.48,a+.02,.98,.48,'wood2',(1.8,1.4,1.1))
        for b in(-.47,.47): box(-.95,.86,b-.015,.95,.98,b+.015,'wood2',(1.8,1.4,1.1))
        for a in(-.62,.62):
            for b in(-.5,.5): wheel(a,.30,b,.30,.05,8)
            K.tube([(a,.30,-.5),(a,.30,.5)],.02,5,'plain',STEEL); box(a-.04,.3,-.4,a+.04,.78,-.32,'wood2',(1.4,1.1,.9)); box(a-.04,.3,.32,a+.04,.78,.4,'wood2',(1.4,1.1,.9))
        for a in(-.9,.9):
            for b in(-.44,.44): K.tube([(a,.86,b),(a,2.0,b)],.018,5,'wood2',(1.6,1.3,1))
        K.sheet(lambda u,v:(-1.1+2.2*u,2.0+.16*math.sin(math.pi*u)*math.sin(math.pi*v)-.04*math.cos(6*math.pi*u)*abs(v-.5)*2,-.62+1.24*v),8,4,'plain',(.10,.38,.62)); fr=[((.90,.38,.06),.05),((.75,.08,.06),.045),((.35,.55,.12),.05),((.93,.75,.12),.045),((.42,.12,.36),.055),((.95,.93,.86),.05)]
        for q,(c,r) in enumerate(fr):
            for i in range(18): a=-.86+q*.30+R.uniform(.02,.26); b=R.uniform(-.40,.40); h=.90+.09*(1-abs(b)/.45)+(.05 if i>10 else 0); K.at(a,h,b); K.lathe([(.0,-r),(r*.8,-r*.55),(r,0),(r*.75,r*.6),(0,r)],6,'plain',c); K.stack.pop()
        K.light('POINT',(.1,1.75,0),18,(1,.72,.38),.05); K.glow.append(dict(p=K.W((.1,1.72,0)).tolist(),c=[1,.72,.38],r=.7,k=.7)); K.cyl((.1,1.68,0),(.1,1.78,0),.04,7,'plain',(1,.85,.6),em=1); K.sol(-.95,0,-.48,.95,1.0,.48,'wood')
def wheel(x,y,z,r,w,n=14,hub=(.45,.46,.48),spokes=False):
    s=1 if z>0 else -1
    K.ring([[(x+math.cos(t)*q,y+math.sin(t)*q,z+d*s) for t in np.arange(n)*2*math.pi/n] for q,d in((r*.62,w/2),(r*.90,w/2),(r,w*.28),(r,-w*.28),(r*.90,-w/2),(r*.6,-w/2))],'plain',(.05,.05,.052),flip=s<0,two=False); 
    for d,o in((w/2-.012,s),): c=(x,y,z+d*s); P=[(x+math.cos(t)*r*.64,y+math.sin(t)*r*.64,z+d*s) for t in np.arange(n)*2*math.pi/n]; K.disc(P,'plain',hub,0,(0,0,s)); K.cyl((x,y,z+d*s),(x,y,z+(d+.03)*s),r*.18,7,'plain',(.3,.3,.32))
def everything():
    parts=[('ground',ground),('tailor',tailor),('oldhouse',oldhouse),('provisions',provisions),('teashop',teashop),('yards',yards),('pink',pink),('north',northside),('ends',ends),('road',road),('light',morelight)]
    for n,f in parts: K.tag=n; k=len(K.f); f(); print(n,sum(len(q[0])-2 for q in K.f[k:]),'triangles',flush=True)
    # where people start, and what the places are called (Vedha uses these names)
    for s in(-1,1):
        for i,(x,z) in enumerate(((23.2,-9.0),(23.4,-3.0),(23.4,3.0),(23.2,9.5))): K.spawns.append(dict(team=0 if s<0 else 1,p=[s*x,0,z if s<0 else -z+0*i],yaw=90 if s<0 else -90))
    P=K.places.append
    for n,b in (('the terrace',(-9,-12.5,9,-5,3.4,9)),('the tea shop',(-4.2,-9.2,4.2,-5,0,3.3)),('the passage behind the tea shop',(-9,-12.6,9,-9.2,0,3.3)),('the stairs to the terrace',(-14.6,-8.7,-9,-7.1,.5,9)),('the stairs to the terrace',(9,-8.7,14.6,-7.1,.5,9)),('the auto stand',(-21,-12.6,-9,-5,0,9)),('the building site',(9,-12.6,15.3,-5,0,9)),('the old house',(-8.6,6.6,8.6,12,0,9)),('the porch of the old house',(-8.7,4.4,8.7,6.6,0,9)),('the provision shop',(11,5,17.8,12,0,4)),('the back lane',(-21,12,21,15.2,0,9)),('the narrow lane',(-11.1,5,-8.5,12,0,9)),('the narrow lane',(8.5,5,11.1,12,0,9)),('the water lorry',(-3,-2.2,6,3.5,0,9)),('the west end',(-25,-13,-19,16,0,9)),('the east end',(19,-13,25,16,0,9)),('the road',(-19,-5,19,5,0,9))): P(dict(name=n,b=list(b)))
if __name__=='__main__':
    street.library('/tmp/st'); everything(); print(sum(len(q[0])-2 for q in K.f),'triangles',len(K.solid),'solids',len(K.lamps),'lamps',len(K.glow),'glows',K.f and len(TILE),'layers')
