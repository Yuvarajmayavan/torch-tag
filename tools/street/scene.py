# The street in Blender: the same faces, pictures and lamps the game gets.  python3 scene.py view <out.jpg> <w> <h> <samples> x,y,z yaw pitch fov [more views]
import bpy,sys,os,math,random
import numpy as np
from mathutils import Vector
import kit,street,map as M
from kit import TILE,SRC,METRES
K=street.K; PH=os.environ.get('PH','/tmp/rb/ph/'); ST=os.environ.get('ST','/tmp/st/'); D=bpy.data
def image(n):
    if n in SRC: return PH+SRC[n]+'/diffuse.jpg'
    return ST+n+'.png'
def made():       # surfaces made here: polished cement floor, plain paint with a little dirt
    from PIL import Image
    if not os.path.exists(ST+'oxide.png'):
        a=np.asarray(Image.open(PH+'concrete_floor_worn_001/diffuse.jpg').convert('L').resize((1024,1024)),np.float32)/255; b=np.asarray(Image.open(PH+'plastered_wall_04/diffuse.jpg').convert('L').resize((1024,1024)),np.float32)/255; g=(a/a.mean())*.6+(b/b.mean())*.4; c=np.stack([g*.45,g*.415,g*.37],2); Image.fromarray((c.clip(0,1)*255).astype(np.uint8)).save(ST+'oxide.png')
        d=np.asarray(Image.open(PH+'plastered_wall_04/diffuse.jpg').convert('L').resize((1024,1024)),np.float32)/255; e=np.asarray(Image.open(PH+'concrete_floor_painted/diffuse.jpg').convert('L').resize((1024,1024)),np.float32)/255; h=(d/d.mean())**1.4*.97; h=h*(1-.16*((e-.45)*2.4).clip(0,1)); Image.fromarray((np.stack([h,h,h*.99],2).clip(0,1)*255).astype(np.uint8)).save(ST+'plain.png')
def materials(lm=None):
    ms=[]
    for i,n in enumerate(TILE):
        m=D.materials.new(n); m.use_nodes=True; nt=m.node_tree; N,Lk=nt.nodes,nt.links; b=N['Principled BSDF']; t=N.new('ShaderNodeTexImage'); t.image=D.images.load(image(n)); u=N.new('ShaderNodeUVMap'); u.uv_map='uv0'; Lk.new(u.outputs[0],t.inputs[0]); a=N.new('ShaderNodeVertexColor'); a.layer_name='tint'; mx=N.new('ShaderNodeMix'); mx.data_type='RGBA'; mx.blend_type='MULTIPLY'; mx.inputs[0].default_value=1; Lk.new(t.outputs[0],mx.inputs[6]); Lk.new(a.outputs[0],mx.inputs[7]); Lk.new(mx.outputs[2],b.inputs['Base Color']); e=N.new('ShaderNodeAttribute'); e.attribute_name='em'; Lk.new(mx.outputs[2],b.inputs['Emission Color']); q=N.new('ShaderNodeMath'); q.operation='MULTIPLY'; q.inputs[1].default_value=EMK; Lk.new(e.outputs['Fac'],q.inputs[0]); Lk.new(q.outputs[0],b.inputs['Emission Strength'])
        b.inputs['Roughness'].default_value={'oxide':.28,'terrazzo':.35,'plain':.5,'wood':.5,'asphalt':.75,'floor2':.8}.get(n,.85); b.inputs['Specular IOR Level'].default_value=.4; ms.append(m)
        if lm: k=N.new('ShaderNodeTexImage'); k.image=lm; k.name='bake'; v=N.new('ShaderNodeUVMap'); v.uv_map='lm'; Lk.new(v.outputs[0],k.inputs[0]); N.active=k
    return ms
EMK=3.0
def lin(c): return tuple(max(0,v)**2.2 for v in c)
def meshes(ms,faces,name='street',lm=None):
    n=sum(len(f[0]) for f in faces); co=np.empty((n,3),np.float32); no=np.empty((n,3),np.float32); uv=np.empty((n,2),np.float32); ti=np.ones((n,4),np.float32); em=np.empty(n,np.float32); st=np.empty(len(faces),np.int32); ct=np.empty(len(faces),np.int32); mi=np.empty(len(faces),np.int32); i=0
    for j,(P,N,U,l,t,e,g,tag) in enumerate(faces):
        k=len(P); co[i:i+k]=P[::-1]; no[i:i+k]=N[::-1]; uv[i:i+k]=U[::-1];          # (the other space, so the other way round)
        ti[i:i+k,:3]=lin(t); em[i:i+k]=e; st[j]=i; ct[j]=k; mi[j]=l; i+=k
    co=co[:,[0,2,1]]; no=no[:,[0,2,1]]; me=D.meshes.new(name); me.vertices.add(n); me.vertices.foreach_set('co',co.ravel()); me.loops.add(n); me.loops.foreach_set('vertex_index',np.arange(n)); me.polygons.add(len(faces)); me.polygons.foreach_set('loop_start',st); me.polygons.foreach_set('loop_total',ct); me.polygons.foreach_set('material_index',mi); 
    for m in ms: me.materials.append(m)
    me.uv_layers.new(name='uv0').data.foreach_set('uv',uv.ravel()); 
    if lm is not None: q=lm.copy(); q[:,1]=1-q[:,1]; me.uv_layers.new(name='lm').data.foreach_set('uv',q.astype(np.float32).ravel())
    me.color_attributes.new('tint','FLOAT_COLOR','CORNER').data.foreach_set('color',ti.ravel()); me.attributes.new('em','FLOAT','CORNER').data.foreach_set('value',em); me.update(calc_edges=True); me.validate(); me.polygons.foreach_set('use_smooth',np.ones(len(faces),bool)); me.normals_split_custom_set([tuple(v) for v in no]); o=D.objects.new(name,me); bpy.context.scene.collection.objects.link(o); return o
def lights(k=1.0):
    for l in K.lamps:
        d=D.lights.new('l',l['kind']); d.energy=l['w']*k*LAMPS; d.color=l['c']; o=D.objects.new('l',d); bpy.context.scene.collection.objects.link(o); p=l['p']; o.location=(p[0],p[2],p[1])
        if l['kind']=='AREA': d.size=l['size']
        else: d.shadow_soft_size=l['size']
        if l['cone']: d.spot_size=math.radians(l['cone']); d.spot_blend=.85
        if l['aim']: a=l['aim']; o.rotation_euler=(Vector((a[0],a[2],a[1]))-o.location).to_track_quat('-Z','Y').to_euler()
        o.visible_camera=False
LAMPS=3.5; SKYL=.95       # how strong the lamps and the evening sky are
def world(k=1.0):
    w=D.worlds.new('w'); bpy.context.scene.world=w; w.use_nodes=True; nt=w.node_tree; N,L=nt.nodes,nt.links; t=N.new('ShaderNodeTexEnvironment'); t.image=D.images.load(ST+'sky_env.hdr'); t.interpolation='Linear'; b=N['Background']; L.new(t.outputs[0],b.inputs[0]); b.inputs[1].default_value=k*SKYL; return b
def setup(spp):
    bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene; sc.render.engine='CYCLES'; c=sc.cycles; c.samples=spp; c.use_denoising=True; c.denoiser='OPENIMAGEDENOISE'; c.max_bounces=5; c.diffuse_bounces=4; c.glossy_bounces=2; c.use_adaptive_sampling=True; c.adaptive_threshold=.04; c.sample_clamp_indirect=4; c.caustics_reflective=False; c.caustics_refractive=False; sc.render.threads_mode='AUTO'; return sc
def view(p,yaw,pitch,fov):
    c=D.cameras.new('c'); o=D.objects.new('c',c); bpy.context.scene.collection.objects.link(o); c.sensor_fit='VERTICAL'; c.sensor_height=24; c.lens=12/math.tan(math.radians(fov/2)); c.clip_start=.03; c.clip_end=300; o.location=(p[0],p[2],p[1]); o.rotation_euler=(math.radians(90+pitch),0,math.radians(-yaw)); return o
if __name__=='__main__' and sys.argv[1]=='view':
    a=sys.argv[2:]; out,w,h,spp=a[0],int(a[1]),int(a[2]),int(a[3]); sc=setup(spp); street.library(ST); M.everything(); made(); ms=materials(); meshes(ms,K.f); lights(float(os.environ.get('LK','1'))); world(float(os.environ.get('SK','1'))); sc.render.resolution_x=w; sc.render.resolution_y=h; sc.view_settings.view_transform='AgX'; sc.view_settings.look='AgX - Medium High Contrast'; sc.view_settings.exposure=float(os.environ.get('EXP','0.6')); v=a[4:]
    for i in range(0,len(v),4):
        o=view([float(q) for q in v[i].split(',')],float(v[i+1]),float(v[i+2]),float(v[i+3])); sc.camera=o; sc.render.image_settings.file_format='JPEG'; sc.render.image_settings.quality=92; sc.render.filepath=out.replace('.jpg','_%d.jpg'%(i//4)); bpy.ops.render.render(write_still=True); print('view',i//4,flush=True)

# the street as the game will show it: pictures x light map, nothing calculated.  python3 scene.py baked <out.jpg> <w> <h> <samples> views...
if __name__=='__main__' and sys.argv[1]=='baked':
    a=sys.argv[2:]; out,w,h,spp=a[0],int(a[1]),int(a[2]),int(a[3]); sc=setup(spp); sc.cycles.use_denoising=False; sc.cycles.max_bounces=0; street.library(ST); M.everything(); made(); Z=np.load(ST+'baked.npz'); N=int(Z['size']); L=np.fromfile(ST+'lm.raw',np.uint8).reshape(N,N,3)[::-1]; im=D.images.new('lm',N,N,float_buffer=False); im.colorspace_settings.name='Non-Color'; q=np.ones((N,N,4),np.float32); q[...,:3]=L/255.; im.pixels.foreach_set(q.ravel()); uv=(Z['uv']+.5)/N; sel=Z['sel']; ms=[]; st=np.concatenate([[0],np.cumsum(Z['n'])]); uv=np.concatenate([uv[st[i]:st[i+1]][::-1] for i in range(len(sel))])
    for i,n in enumerate(TILE):
        m=D.materials.new(n); m.use_nodes=True; nt=m.node_tree; X,Lk=nt.nodes,nt.links; X.clear(); o=X.new('ShaderNodeOutputMaterial'); e=X.new('ShaderNodeEmission'); Lk.new(e.outputs[0],o.inputs[0]); t=X.new('ShaderNodeTexImage'); t.image=D.images.load(image(n)); u=X.new('ShaderNodeUVMap'); u.uv_map='uv0'; Lk.new(u.outputs[0],t.inputs[0]); v=X.new('ShaderNodeVertexColor'); v.layer_name='tint'; k=X.new('ShaderNodeTexImage'); k.image=im; r=X.new('ShaderNodeUVMap'); r.uv_map='lm'; Lk.new(r.outputs[0],k.inputs[0])
        def mul(p,q): z=X.new('ShaderNodeVectorMath'); z.operation='MULTIPLY'; Lk.new(p,z.inputs[0]); (Lk.new(q,z.inputs[1]) if not isinstance(q,tuple) else setattr(z.inputs[1],'default_value',q)); return z.outputs[0]
        al=mul(t.outputs[0],v.outputs[0]); li=mul(mul(k.outputs[0],k.outputs[0]),(6,6,6)); g=X.new('ShaderNodeAttribute'); g.attribute_name='em'; q=X.new('ShaderNodeVectorMath'); q.operation='SCALE'; Lk.new(al,q.inputs[0]); Lk.new(g.outputs['Fac'],q.inputs['Scale']); z=X.new('ShaderNodeVectorMath'); z.operation='ADD'; Lk.new(mul(al,li),z.inputs[0]); Lk.new(mul(q.outputs[0],(3,3,3)),z.inputs[1]); Lk.new(z.outputs[0],e.inputs[0]); ms.append(m)
    meshes(ms,[K.f[i] for i in sel],lm=uv); world(); sc.render.resolution_x=w; sc.render.resolution_y=h; sc.view_settings.view_transform='AgX'; sc.view_settings.look='AgX - Medium High Contrast'; sc.view_settings.exposure=float(os.environ.get('EXP','0.15')); v=a[4:]
    for i in range(0,len(v),4): o=view([float(q) for q in v[i].split(',')],float(v[i+1]),float(v[i+2]),float(v[i+3])); sc.camera=o; sc.render.image_settings.file_format='JPEG'; sc.render.image_settings.quality=92; sc.render.filepath=out.replace('.jpg','_%d.jpg'%(i//4)); bpy.ops.render.render(write_still=True)
