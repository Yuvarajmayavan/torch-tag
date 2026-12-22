# The small dead tree that grows out of the last boss's iron back (and gets leaves when it is allowed to go home).
#   python3 branch.py ../../unity/Assets/Resources/Door/branch.bytes      parts: wood, leaves; same small format as the door
from kit import *
import tree,struct
t=tree.tree((0,0,0),0,int(os.environ.get('SEED','41')),1,leaves=0,pods=False,roots=True,top=4); bpy.context.view_layer.update()
rnd=random.Random(2); K=.235; dg=bpy.context.evaluated_depsgraph_get(); parts=[]
for o in list(D.objects):
    if o.type!='CURVE': continue
    o.data.bevel_resolution=0
    for s in o.data.splines:                    # thinner branches would only shimmer on a phone
        for p in s.points: p.radius=max(p.radius*1.15,.016)
bpy.context.view_layer.update(); dg=bpy.context.evaluated_depsgraph_get(); V=[];N=[];T=[]; tips=[]
for o in D.objects:
    if o.type!='CURVE': continue
    ids=[i for i,s in enumerate(o.data.splines)]; keep=[]
    me=bpy.data.meshes.new_from_object(o.evaluated_get(dg)); b=len(V); V+=[v.co.copy() for v in me.vertices]; N+=[v.normal.copy() for v in me.vertices]; me.calc_loop_triangles(); T+=[(b+q.vertices[0],b+q.vertices[2],b+q.vertices[1]) for q in me.loop_triangles]
    for s in o.data.splines:
        q=s.points[-1].co
        if q.z>2.0: tips.append((Vector(q[:3]),(Vector(q[:3])-Vector(s.points[-2].co[:3])).normalized()))
top=max(v.z for v in V); print('tree',len(V),len(T),'height',top,'tips',len(tips))
def block(V,N,T,mats): d=struct.pack('<fffII',0,0,0,len(V),len(T)*3); q=lambda a:max(-32767,min(32767,int(round(a*10000)))); return d+b''.join(struct.pack('<hhhbbbBBx',q(v.x*K),q(v.z*K),q(v.y*K),int(n.x*127),int(n.z*127),int(n.y*127),m,a) for v,n,(m,a) in zip(V,N,mats))+b''.join(struct.pack('<HHH',*t) for t in T)
A=block(V,N,T,[(0,min(255,int(110+145*min(1,v.z/2.5)))) for v in V])
LV=[];LN=[];LT=[]; rnd.shuffle(tips)
for p,d in tips[:150]:
    for k in range(3):
        a=rnd.random()*6.28; r=rnd.uniform(.10,.30); c=p+Vector((math.cos(a)*r,math.sin(a)*r,rnd.uniform(-.25,.12))); u=Vector((math.cos(a),math.sin(a),rnd.uniform(-.7,.2))).normalized(); w=u.cross(Vector((0,0,1))).normalized(); n=u.cross(w); s=rnd.uniform(.12,.20); b=len(LV); LV+=[c,c+u*s*.5+w*s*.24,c+u*s,c+u*s*.5-w*s*.24]; LN+=[n]*4; LT+=[(b,b+2,b+1),(b,b+3,b+2)]
B=block(LV,LN,LT,[(1,rnd.randint(150,255)//4*4) for _ in LV]); open(sys.argv[1],'wb').write(b'RWD1'+A+B); print('leaves',len(LV),len(LT),os.path.getsize(sys.argv[1]))
