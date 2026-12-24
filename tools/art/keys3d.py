# The things on the play buttons of SEVEN DOORS in 3D: a cartridge, a magazine with cartridges, a round sight. python3 keys3d.py out-folder
import bpy,math,sys
from mathutils import Vector
O=sys.argv[1]; S=512
def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True); s=bpy.context.scene; s.render.engine='CYCLES'; s.cycles.samples=96; s.cycles.use_denoising=True; s.render.film_transparent=True; s.render.resolution_x=s.render.resolution_y=S; s.view_settings.view_transform='Standard'
    w=bpy.data.worlds.new('w'); s.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.5,.55,.65,1); w.node_tree.nodes['Background'].inputs[1].default_value=.55
    c=bpy.data.cameras.new('c'); c.type='ORTHO'; c.ortho_scale=2.3; o=bpy.data.objects.new('c',c); s.collection.objects.link(o); o.location=(0,-8,0); o.rotation_euler=(math.pi/2,0,0); s.camera=o
    for at,e,z,col in (((-3,-4,4),420,1.6,(1,.96,.9)),((4,-2,1),260,1.2,(1,.72,.4)),((-4,1,-1),160,1,(.5,.7,1)),((0,-5,-3),40,3,(1,1,1))):
        l=bpy.data.lights.new('l','AREA'); l.energy=e; l.size=z; l.color=col; q=bpy.data.objects.new('l',l); s.collection.objects.link(q); q.location=at; q.rotation_euler=(-Vector(at)).to_track_quat('-Z','Y').to_euler()
def mat(n,c,m=1,r=.25):
    x=bpy.data.materials.new(n); x.use_nodes=True; b=x.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value=(*c,1); b.inputs['Metallic'].default_value=m; b.inputs['Roughness'].default_value=r; return x
def turned(prof,m,n=64):
    v=[];f=[]
    for r,z in prof:
        for i in range(n): a=2*math.pi*i/n; v.append((r*math.cos(a),r*math.sin(a),z))
    for j in range(len(prof)-1):
        for i in range(n): a=j*n+i; b=j*n+(i+1)%n; f.append((a,b,b+n,a+n))
    me=bpy.data.meshes.new('t'); me.from_pydata(v,[],f); me.materials.append(m); o=bpy.data.objects.new('t',me); bpy.context.scene.collection.objects.link(o)
    for p in me.polygons: p.use_smooth=True
    return o
def box(size,at,m,bev=.04,rot=(0,0,0)):
    bpy.ops.mesh.primitive_cube_add(size=1,location=at,rotation=rot); o=bpy.context.object; o.scale=size; bpy.ops.object.transform_apply(location=False,rotation=False,scale=True); o.data.materials.append(m); b=o.modifiers.new('b','BEVEL'); b.width=bev; b.segments=4; return o
def round_(k=1,brass=None,cop=None):
    case=[(0,-.92),(.26,-.92),(.28,-.90),(.28,-.86),(.23,-.82),(.23,-.78),(.27,-.74),(.265,.18),(.17,.34),(.165,.46),(.150,.46)]; tip=[(.150,.42),(.150,.52),(.140,.64),(.112,.78),(.070,.90),(.022,.975),(0,.98)]
    a=turned([(r*k,z*k) for r,z in case],brass); b=turned([(r*k,z*k) for r,z in tip],cop); return a,b
def shoot(n): bpy.context.scene.render.filepath=f'{O}/{n}.png'; bpy.ops.render.render(write_still=True)
fresh(); br=mat('brass',(.95,.62,.20),1,.20); co=mat('copper',(.93,.42,.20),1,.24); e=bpy.data.objects.new('e',None); bpy.context.scene.collection.objects.link(e)
for o in round_(1.02,br,co): o.parent=e
e.rotation_euler=(math.radians(-14),math.radians(28),0); shoot('bullet')
fresh(); st=mat('steel',(.42,.46,.52),1,.34); dk=mat('dark',(.10,.11,.13),.6,.42); br=mat('brass',(.95,.62,.20),1,.2); co=mat('copper',(.93,.42,.2),1,.24); e=bpy.data.objects.new('e',None); bpy.context.scene.collection.objects.link(e); parts=[]
for i in range(7): z=.52-i*.21; x=-.012*i*i; parts.append(box((.74,.36,.285),(x,0,z),st,.02,(0,math.radians(i*3.2),0)))
for i in range(4): z=.40-i*.30; x=-.012*(i*1.4)**2; parts.append(box((.50,.40,.05),(x,0,z),dk,.012,(0,math.radians(i*4.4),0)))
parts.append(box((.84,.44,.11),(-.46,0,-.93),dk,.03,(0,math.radians(22),0)))
for k,(x,z) in enumerate(((-.02,.70),(.0,.86))):
    for o in round_(.38,br,co): o.rotation_euler=(0,math.radians(90),0); o.location=(x-.02,-.05 if k else .05,z); parts.append(o)
for o in parts: o.parent=e
e.rotation_euler=(math.radians(6),math.radians(10),math.radians(-14)); e.location=(.16,0,.02); e.scale=(.98,)*3; shoot('mag')
fresh(); st=mat('steel',(.55,.60,.68),1,.22); dk=mat('dark',(.08,.09,.11),.7,.35); a=turned([(.80,-.18),(.98,-.16),(1.0,-.05),(1.0,.05),(.98,.16),(.86,.18),(.80,.10),(.80,-.18)],st,96); a.rotation_euler=(math.pi/2,0,0)
for i in range(4): r=math.radians(90*i); box((.30,.10,.075),(math.cos(r)*.70,-.02,math.sin(r)*.70),st,.02,(0,-r,0))
shoot('ring')
