# The seventh door: an old Chennai house door, carved frame, two leaves with brass studs and rings, a brass plate with the
# Tamil number seven. One model for everything: the film sets (Cycles) and the door that stands in the player's room.
#   python3 door.py /path/door7.bytes      writes the small file the game reads (door shut, both leaves with their hinge)
from kit import *
import bmesh
W,H=1.10,2.12                                   # the opening
MATS={}
def mats(scale=.9):
    if MATS: return MATS
    w=tex('rosewood_veneer1',scale,(1.0,.72,.52),(.22,.62),bump=.6,dark=.42); w2=tex('dark_wood',scale,(1.0,.70,.50),(.30,.75),bump=.8,dark=.55); w2.name='wood2'; w.name='wood'
    b=principled('brass',(.70,.42,.13),.24,1.0); n,l=nodes(b); ns=n.new('ShaderNodeTexNoise'); ns.inputs['Scale'].default_value=26; mr=n.new('ShaderNodeMapRange'); mr.inputs['To Min'].default_value=.16; mr.inputs['To Max'].default_value=.48; l.new(ns.outputs[0],mr.inputs['Value']); l.new(mr.outputs[0],n.get('Principled BSDF').inputs['Roughness'])
    MATS.update(wood=w,wood2=w2,brass=b,iron=principled('iron',(.035,.03,.028),.5,.8)); return MATS
class Part:
    def __init__(s,name): s.bm=bmesh.new(); s.name=name; s.ms=[]
    def m(s,n):
        if n not in s.ms: s.ms.append(n)
        return s.ms.index(n)
    def add(s,verts,faces,mat):
        k=s.m(mat); vs=[s.bm.verts.new(v) for v in verts]
        for f in faces:
            try: q=s.bm.faces.new([vs[i] for i in f]); q.material_index=k; q.smooth=False
            except ValueError: pass
        return vs
    # a block with cut edges: centre, size, cut
    def box(s,c,z,mat='wood',cut=.006,smooth=False):
        hx,hy,hz=[a/2 for a in z]; cut=min(cut,min(hx,hy,hz)*.9); P=[]
        for sx in(-1,1):
            for sy in(-1,1):
                for sz in(-1,1): P.append([(c[0]+sx*(hx-(0 if a==0 else cut)),c[1]+sy*(hy-(0 if a==1 else cut)),c[2]+sz*(hz-(0 if a==2 else cut))) for a in range(3)])
        V=[p for q in P for p in q]; ix=lambda i,a:i*3+a; F=[]
        for a,(i,j,k,l) in ((0,(0,1,3,2)),(0,(4,6,7,5)),(1,(0,4,5,1)),(1,(2,3,7,6)),(2,(0,2,6,4)),(2,(1,5,7,3))): F.append([ix(q,a) for q in (i,j,k,l)])
        for i in range(8):
            for b in (1,2,4):
                j=i^b
                if j>i: a1,a2=[a for a in range(3) if (1<<(2-a))!=b]; F.append([ix(i,a1),ix(j,a1),ix(j,a2),ix(i,a2)])
            F.append([ix(i,0),ix(i,1),ix(i,2)])
        s.add(V,F,mat)
    # a turned shape: profile (radius, out) around an axis that points to the viewer (-y)
    def knob(s,c,prof,mat='brass',n=12,sq=1):
        V=[];F=[]
        for r,o in prof:
            for i in range(n): a=2*math.pi*i/n; V.append((c[0]+math.cos(a)*r,c[1]-o,c[2]+math.sin(a)*r*sq))
        for k in range(len(prof)-1):
            for i in range(n): j=(i+1)%n; F.append([k*n+i,k*n+j,(k+1)*n+j,(k+1)*n+i])
        F.append([(len(prof)-1)*n+i for i in range(n)]); vs=s.add(V,F,mat)
        for f in s.bm.faces[-len(F):] if False else []: f.smooth=True
    # a lotus: petals around a middle
    def lotus(s,c,r,mat='wood2',petals=8,out=.02,mid='wood2'):
        for ring,(rr,pw,oo) in enumerate(((1,.44,.55),(.62,.40,1))):
            for i in range(petals):
                a=2*math.pi*(i+ring*.5)/petals; ca,sa=math.cos(a),math.sin(a); L=r*rr; w=r*pw*(1 if petals<=8 else .7); pts=[(.12,0,.25),(.45,-.5,.45),(.45,.5,.45),(.55,0,1),(.80,-.42,.35),(.80,.42,.35),(1.0,0,.12)]
                V=[(c[0]+ca*(L*t)-sa*w*u,c[1]-out*oo*h,c[2]+sa*(L*t)+ca*w*u) for t,u,h in pts]; s.add(V,[[0,3,1],[0,2,3],[1,3,4],[2,5,3],[4,3,6],[3,5,6]],mat)
        s.knob(c,[(r*.20,out*.4),(r*.20,out*1.0),(r*.12,out*1.35)],mid,10)
    def ring(s,c,R,r,mat='iron',n=18,k=7,tilt=.35):
        V=[];F=[]
        for i in range(n):
            a=2*math.pi*i/n
            for j in range(k): b=2*math.pi*j/k; q=R+r*math.cos(b); z=math.sin(a)*q; y=-r*math.sin(b); V.append((c[0]+math.cos(a)*q,c[1]+y-(R-z)*0-tilt*(R-z)*.12,c[2]+z))
        for i in range(n):
            for j in range(k): F.append([i*k+j,i*k+(j+1)%k,((i+1)%n)*k+(j+1)%k,((i+1)%n)*k+j])
        s.add(V,F,mat)
    def obj(s):
        bmesh.ops.recalc_face_normals(s.bm,faces=s.bm.faces) if False else None; me=D.meshes.new(s.name); s.bm.to_mesh(me); M=mats(); [me.materials.append(M[n]) for n in s.ms]; me.validate(); o=link(D.objects.new(s.name,me)); return o
def frame():
    p=Part('frame'); fw=.20; X=W/2; T=.17
    for sx in(-1,1):
        x=sx*(X+fw/2); p.box((x,0,H/2+.02),(fw,T,H+.04),'wood',.008); p.box((sx*(X+.016),-T/2-.014,H/2),(.032,.03,H),'wood2',.008); p.box((sx*(X+fw-.016),-T/2-.018,H/2+.02),(.034,.038,H+.04),'wood2',.010)
        n=13
        for i in range(n): z=.26+(H-.36)*i/(n-1); p.lotus((x,-T/2,z),.062,'wood2',8,.026); 
        for i in range(n-1): z=.26+(H-.36)*(i+.5)/(n-1); p.knob((x-.052,-T/2,z),[(.012,0),(.012,.008),(.006,.013)],'brass',8); p.knob((x+.052,-T/2,z),[(.012,0),(.012,.008),(.006,.013)],'brass',8)
        p.box((x,-.02,.10),(fw+.05,T+.07,.20),'wood',.012); p.lotus((x,-.02-(T+.07)/2,.10),.075,'wood2',8,.03,'brass')
    # the beam above: two steps, a row of petals, the plate with the seven
    L=W+2*fw; p.box((0,0,H+.13),(L+.06,T+.02,.22),'wood',.010); p.box((0,-.02,H+.275),(L+.18,T+.10,.07),'wood2',.014); p.box((0,-.03,H+.335),(L+.26,T+.14,.05),'wood',.012); p.box((0,-.02,H+.025),(L+.05,T+.05,.03),'wood2',.008)
    for i in range(17): x=(i-8)*(L+.10)/17; p.lotus((x,-.02-(T+.10)/2,H+.275),.036,'wood',6,.014)
    for i in (-3,-2,2,3): p.lotus((i*.205,-(T+.02)/2,H+.145),.082,'wood2',10,.030,'brass')
    p.box((0,-(T+.02)/2-.008,H+.145),(.36,.02,.175),'brass',.007); p.box((0,-(T+.02)/2-.018,H+.145),(.32,.012,.135),'iron',.005)
    p.box((0,-.02,.035),(W+.02,T+.16,.07),'wood',.012); return p.obj()
def leaf(s):                                    # s -1 left, 1 right; the hinge is at x=0
    p=Part('leaf'+('L' if s<0 else 'R')); w=W/2-.006; c=-s*w/2; T=.055; p.box((c,0,H/2+.045),(w,T,H-.08),'wood',.006); y=-T/2
    st=.062
    for x in (c-w/2+st/2,c+w/2-st/2): p.box((x,y-.006,H/2+.045),(st,.022,H-.08),'wood2',.007)
    rows=6; h=(H-.08-.05)/rows
    for r in range(rows+1): p.box((c,y-.008,.08+.02+r*h),(w-.01,.026,.050),'wood2',.008)
    for r in range(rows):
        z=.08+.02+(r+.5)*h
        for q in (-1,1):
            x=c+q*(w-2*st)/4*1.0; pw=(w-2*st)/2-.022; ph=h-.076; p.box((x,y-.005,z),(pw,.022,ph),'wood',.012); p.box((x,y-.014,z),(pw*.66,.022,ph*.66),'wood2',.011)
            if r in (0,5) or (r+q)%2==0: p.lotus((x,y-.024,z),min(pw,ph)*.27,'wood',8,.020)
            else: p.knob((x,y-.024,z),[(.034,0),(.034,.006),(.026,.020),(.012,.030)],'brass',14)
        for q in range(3): p.knob((c+(q-1)*(w-st)/2.0,y-.02,.08+.02+r*h),[(.017,0),(.017,.005),(.012,.014),(.005,.018)],'brass',10)
    for q in range(3): p.knob((c+(q-1)*(w-st)/2.0,y-.02,.08+.02+rows*h),[(.017,0),(.017,.005),(.012,.014),(.005,.018)],'brass',10)
    hx=-s*(w-.060); p.knob((hx,y-.016,1.06),[(.046,0),(.046,.006),(.036,.014),(.016,.026)],'brass',16); p.ring((hx,y-.050,1.06-.062),.058,.0095,'brass')
    for z in (.42,1.78): p.box((c+s*w*.16,y-.017,z),(w*.66,.010,.040),'iron',.004)
    return p.obj()
def number(o=None):                             # the Tamil seven on its plate
    c=D.curves.new('n','FONT'); c.body='௭'; c.size=.155; c.extrude=.006; c.bevel_depth=.0012; c.align_x='CENTER'; c.align_y='CENTER'; c.resolution_u=3; c.font=D.fonts.load(TAMIL); t=link(D.objects.new('n',c)); bpy.context.view_layer.update(); lo,hi=t.bound_box[0],t.bound_box[6]; t.location=(-(lo[0]+hi[0])/2,-.128,H+.145-(lo[1]+hi[1])/2); t.rotation_euler=(math.pi/2,0,0); c.materials.append(mats()['brass']); return t
# stands at loc; open: degrees of the left and the right leaf (they swing away from the viewer, to the other side)
def door(loc=(0,0,0),yaw=0,open=(0,0),scale=1):
    r=link(D.objects.new('door',None)); f=frame(); a=leaf(-1); b=leaf(1); a.location=(-W/2+.002,.02,0); b.location=(W/2-.002,.02,0); a.rotation_euler=(0,0,math.radians(open[0])); b.rotation_euler=(0,0,math.radians(-open[1])); n=number()
    for o in (f,a,b,n): o.parent=r
    r.location=loc; r.rotation_euler=(0,0,math.radians(yaw)); r.scale=(scale,)*3; return r
def pack(path):
    # shut door, three pieces (frame with its number, left leaf, right leaf): points, normals, material, how much sky each point sees
    import struct,random
    from mathutils.bvhtree import BVHTree
    r=door(); bpy.context.view_layer.update(); dg=bpy.context.evaluated_depsgraph_get(); names=['wood','wood2','brass','iron']; P=[]; allv=[]; allf=[]
    for o in D.objects:
        if o.type not in('MESH','CURVE'): continue
        me=bpy.data.meshes.new_from_object(o.evaluated_get(dg)); me.transform(o.matrix_world); me.polygons.foreach_set('use_smooth',[True]*len(me.polygons)); me.set_sharp_from_angle(angle=math.radians(33)); me.update(); base=len(allv); allv+=[v.co.copy() for v in me.vertices]; allf+=[[base+i for i in p.vertices] for p in me.polygons]
        k=0 if not o.name.startswith('leaf') else 1 if 'L' in o.name else 2; P.append((k,me,[names.index(m.name.split('.')[0]) for m in me.materials]))
    bvh=BVHTree.FromPolygons(allv,allf); rnd=random.Random(3); dirs=[]
    for i in range(36): u=(i+.5)/36; a=i*2.39996; rr=math.sqrt(u); dirs.append((rr*math.cos(a),rr*math.sin(a),math.sqrt(1-u)))
    out=[]; hinge=[(0,0,0),(-W/2+.002,.02,0),(W/2-.002,.02,0)]
    for part in range(3):
        idx={}; V=[]; T=[]
        for k,me,ms in P:
            if k!=part: continue
            me.calc_loop_triangles(); cn=me.corner_normals
            for t in me.loop_triangles:
                m=ms[t.material_index]; tri=[]
                for li in t.loops:
                    v=me.vertices[me.loops[li].vertex_index].co; n=cn[li].vector; key=(round(v.x*5000),round(v.y*5000),round(v.z*5000),round(n.x*60),round(n.y*60),round(n.z*60),m)
                    if key not in idx: idx[key]=len(V); V.append((v.copy(),n.copy(),m))
                    tri.append(idx[key])
                T.append((tri[0],tri[2],tri[1]))
        ao=[]
        for v,n,m in V:
            t=n.orthogonal().normalized(); b=n.cross(t); h=0
            for x,y,z in dirs:
                hit=bvh.ray_cast(v+n*.0015,(t*x+b*y+n*z).normalized(),.22)
                if hit[0]: h+=1-hit[3]/.22*.75
            ao.append(max(0,min(255,int(255*(1-h/len(dirs))**1.15))))
        hx,hy,hz=hinge[part]; q=lambda a: max(-32767,min(32767,int(round(a*10000)))); d=struct.pack('<fffII',hx,hz,hy,len(V),len(T)*3)
        for (v,n,m),a in zip(V,ao): d+=struct.pack('<hhhbbbBBx',q(v.x-hx),q(v.z-hz),q(v.y-hy),int(n.x*127),int(n.z*127),int(n.y*127),m,a)
        for t in T: d+=struct.pack('<HHH',*t)
        out.append(d); print('part',part,len(V),len(T))
    open(path,'wb').write(b'RWD1'+b''.join(out)); print('SAVED',path,os.path.getsize(path))
if __name__=='__main__':
    if sys.argv[1].endswith('.bytes'): pack(sys.argv[1])
    if sys.argv[1].endswith('.exr'):            # a look at it
        door(open=(float(sys.argv[2]),float(sys.argv[3]))); sky(.25,(.5,.6,.9)); box((8,8,.1),(0,0,-.05),principled('g',(.12,.11,.10),.7)); lamp('AREA',(-1.8,-2.6,2.9),160,(1,.85,.7),1.2,look=(0,0,1.2)); lamp('AREA',(2.4,-1.8,1.6),45,(.6,.75,1),1.5,look=(0,0,1)); lamp('AREA',(0,.9,1.2),30,(1,.45,.12),1.4,look=(0,-3,.9)); camera((.9,-3.9,1.45),(0,0,1.22),38); render(sys.argv[1],int(sys.argv[4]),int(sys.argv[5]),1.0)
