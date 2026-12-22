# The murungai tree (moringa): thin trunk, branches that hang at the ends, long pods. Bare inside the door, green at the end.
#   python3 tree.py out.exr width samples [leaves]     a look at it
from kit import *
import random
def grow(rnd,p,d,r,L,lv,out,tips,pods,top=5):
    n=max(4,int(L/.13)); pts=[(p.copy(),r)]; seg=L/n; r1=r*(.62 if lv<top else .25); k=rnd.random()*9
    for i in range(n):
        f=(i+1)/n; w=.20+.07*lv; d=(d+Vector((rnd.gauss(0,w),rnd.gauss(0,w),rnd.gauss(0,w*.8)))*.55).normalized(); up=.10 if lv<2 else .05 if lv<3 else -.05-.09*max(0,lv-3); d=(d+Vector((0,0,up))).normalized(); p=p+d*seg; pts.append((p.copy(),r+(r1-r)*f))
        if lv>=2 and i>0 and rnd.random()<.30 and lv<top: a=d.cross(Vector((rnd.gauss(0,1),rnd.gauss(0,1),rnd.gauss(0,1)))).normalized(); grow(rnd,p,(d*.55+a*.9).normalized(),max(.004,(r+(r1-r)*f)*.45),L*rnd.uniform(.35,.6),lv+1+(1 if rnd.random()<.4 else 0),out,tips,pods,top)
        if lv>=3 and rnd.random()<.075 and p.z>2.0: pods.append((p.copy(),rnd.uniform(.28,.52)))
        if lv>=3 and rnd.random()<.55: tips.append((p.copy(),d.copy()))
    out.append(pts)
    if lv>=top: tips.append((p.copy(),d.copy())); return
    m=3 if lv<2 else 2 if rnd.random()<.75 else 3; base=rnd.random()*6.28
    for i in range(m):
        a=base+i*6.283/m+rnd.gauss(0,.35); q=d.orthogonal().normalized(); q2=d.cross(q); s=q*math.cos(a)+q2*math.sin(a); sp=rnd.uniform(.45,.85) if lv<2 else rnd.uniform(.35,.8); grow(rnd,p,(d+s*sp).normalized(),r1*rnd.uniform(.70,.88),L*rnd.uniform(.72,.92),lv+1,out,tips,pods,top)
def curve(name,lines,mat,sides=3):
    c=D.curves.new(name,'CURVE'); c.dimensions='3D'; c.bevel_depth=1; c.bevel_resolution=sides; c.use_fill_caps=True; c.resolution_u=2
    for pts in lines:
        s=c.splines.new('POLY'); s.points.add(len(pts)-1)
        for i,(q,r) in enumerate(pts): s.points[i].co=(*q,1); s.points[i].radius=r
        s.use_smooth=True
    c.materials.append(mat); return link(D.objects.new(name,c))
def frond(mat):                                     # one feathered leaf, about 30 cm
    import bmesh; bm=bmesh.new(); rnd=random.Random(4)
    def leaflet(c,d,s,w):
        q=d.cross(Vector((0,0,1))).normalized(); v=[c,c+d*s*.5+q*w,c+d*s,c+d*s*.5-q*w]; bm.faces.new([bm.verts.new(x+Vector((0,0,rnd.uniform(-.004,.004)))) for x in v])
    for i in range(7):
        y=.05+i*.036; L=.13*(1-i/9)
        for sx in(-1,1):
            for j in range(5):
                c=Vector((sx*(.012+j*L/5),y+j*.006,-.02*(j/5)**2-.05*(y/.3)**2))
                for sy in(-1,1): leaflet(c,Vector((sx*.5,sy,0)).normalized(),.026,.0075)
    me=D.meshes.new('frond'); bm.to_mesh(me); me.materials.append(mat); return me
def tree(loc=(0,0,0),yaw=0,seed=7,scale=1,leaves=0,pods=True,roots=True,bark=None,top=5):
    rnd=random.Random(seed); out=[];tips=[];pd=[]; root=link(D.objects.new('tree',None)); p=Vector((0,0,-.05)); pts=[(p.copy(),.27),(Vector((.02,0,.12)),.20)]; q=Vector((.02,0,.12)); d=Vector((.05,.02,1)).normalized()
    for i in range(12): d=(d+Vector((rnd.gauss(0,.12),rnd.gauss(0,.12),.12))).normalized(); q=q+d*.13; pts.append((q.copy(),.175-.0045*i+rnd.uniform(-.008,.008)))
    out.append(pts); base=rnd.random()*6
    for i in range(4): a=base+i*1.571+rnd.gauss(0,.3); grow(rnd,q.copy(),Vector((math.cos(a)*.85,math.sin(a)*.85,.95)).normalized(),.098*rnd.uniform(.8,1.1),1.15*rnd.uniform(.85,1.1),1,out,tips,pd,top)
    if roots:
        for i in range(9):
            a=i*.698+rnd.gauss(0,.2); q=Vector((math.cos(a)*.13,math.sin(a)*.13,.14)); r=.085*rnd.uniform(.7,1.2); l=[(q.copy(),r)]; dd=Vector((math.cos(a),math.sin(a),-.18)); n=rnd.randint(12,20)
            for k in range(n): dd=(dd+Vector((rnd.gauss(0,.22),rnd.gauss(0,.22),0))).normalized(); q=q+dd*.12; q.z=max(-.02,.10*(1-k/n)**2+.028*math.sin(k*1.1+i)); l.append((q.copy(),max(.008,r*(1-(k+1)/n)+.006)))
            out.append(l)
    b=bark or tex('bark_brown_02',.9,(1,.93,.85),(.6,1),bump=1.4,dark=.55); o=curve('wood',out,b); o.parent=root
    if pods:
        pm=principled('pod',(.10,.12,.04) if leaves else (.07,.05,.03),.6); ls=[]
        for q,L in pd: a=rnd.random()*6.28; ls.append([(q+Vector((math.cos(a)*.05*math.sin(t*3.1/6),math.sin(a)*.05*math.sin(t*3.1/6),-L*t/6)),.0085*(.35 if t in(0,6) else 1)) for t in range(7)])
        if ls: o=curve('pods',ls,pm,2); o.parent=root
    if leaves:
        lm=principled('leaf',(.10,.26,.035),.45); lm.node_tree.nodes['Principled BSDF'].inputs['Transmission Weight'].default_value=.25; me=frond(lm); rnd.shuffle(tips)
        for q,d in tips[:leaves]:
            for k in range(2): f=link(D.objects.new('f',me)); f.parent=root; f.location=q; f.rotation_euler=(rnd.uniform(-1.0,.1),rnd.uniform(-.5,.5),rnd.random()*6.28); s=rnd.uniform(.8,1.45); f.scale=(s,s,s)
    root.location=loc; root.rotation_euler=(0,0,math.radians(yaw)); root.scale=(scale,)*3; root['tips']=len(tips); return root
if __name__=='__main__':
    lv=int(sys.argv[4]) if len(sys.argv)>4 else 0; sd=int(sys.argv[5]) if len(sys.argv)>5 else 7; t=tree(seed=sd,leaves=lv); print('tips',t['tips']); sky(1,(1.0,.62,.30)); box((30,30,.1),(0,0,-.05),principled('g',(.25,.2,.15),.9)); camera((0,-8.5,1.5),(0,0,2.7),37); render(sys.argv[1],int(sys.argv[2]),int(sys.argv[3]),1.2)
