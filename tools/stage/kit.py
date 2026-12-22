# Shared helpers for the film sets (rendered once with Cycles, see sets.py): surfaces and props from Poly Haven (CC0), lamps,
# text, and the same camera the game uses, so the game's people stand on the rendered floor.
import bpy, math, sys, os, random
from mathutils import Vector
HERE=os.path.dirname(os.path.abspath(__file__)); PH=os.environ.get('PH','/tmp/rb/ph/'); TAMIL=os.environ.get('TAMIL','/tmp/ft3/x/usr/share/fonts/truetype/noto/NotoSerifTamil-Bold.ttf')
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene; D=bpy.data
def link(o): sc.collection.objects.link(o); return o
def nodes(m): m.use_nodes=True; return m.node_tree.nodes,m.node_tree.links
def principled(name,col=(.5,.5,.5),rough=.6,metal=0,emit=None,es=0):
    m=D.materials.new(name); n,l=nodes(m); b=n.get('Principled BSDF'); b.inputs['Base Color'].default_value=(*col,1); b.inputs['Roughness'].default_value=rough; b.inputs['Metallic'].default_value=metal
    if emit: b.inputs['Emission Color'].default_value=(*emit,1); b.inputs['Emission Strength'].default_value=es
    return m
def tex(i,scale=.5,tint=(1,1,1),rough=(0,1),metal=0,bump=1,dark=1):      # a Poly Haven surface, laid on by position
    m=D.materials.new(i); n,l=nodes(m); b=n.get('Principled BSDF'); tc=n.new('ShaderNodeTexCoord'); mp=n.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value=(scale,)*3; l.new(tc.outputs['Object'],mp.inputs['Vector']); d=PH+i+'/'
    def im(f,cs):
        t=n.new('ShaderNodeTexImage'); t.image=D.images.load(d+f); t.image.colorspace_settings.name=cs; t.projection='BOX'; t.projection_blend=.15; l.new(mp.outputs['Vector'],t.inputs['Vector']); return t
    fs=os.listdir(d); c=im(next(f for f in fs if f.startswith('diff')),'sRGB'); mx=n.new('ShaderNodeMix'); mx.data_type='RGBA'; mx.blend_type='MULTIPLY'; mx.inputs[0].default_value=1; l.new(c.outputs['Color'],mx.inputs[6]); mx.inputs[7].default_value=(*[t*dark for t in tint],1); l.new(mx.outputs[2],b.inputs['Base Color'])
    r=[f for f in fs if f.startswith('rough')]
    if r: q=im(r[0],'Non-Color'); mr=n.new('ShaderNodeMapRange'); mr.inputs['To Min'].default_value=rough[0]; mr.inputs['To Max'].default_value=rough[1]; l.new(q.outputs['Color'],mr.inputs['Value']); l.new(mr.outputs[0],b.inputs['Roughness'])
    k=[f for f in fs if f.startswith('nor')]
    if k: q=im(k[0],'Non-Color'); nm=n.new('ShaderNodeNormalMap'); nm.inputs['Strength'].default_value=bump; l.new(q.outputs['Color'],nm.inputs['Color']); l.new(nm.outputs[0],b.inputs['Normal'])
    b.inputs['Metallic'].default_value=metal; return m
def box(size,loc,mat,rot=(0,0,0),bevel=0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc,rotation=[math.radians(a) for a in rot]); o=bpy.context.object; o.scale=size; bpy.ops.object.transform_apply(location=False,rotation=False,scale=True); o.data.materials.append(mat)
    if bevel: b=o.modifiers.new('b','BEVEL'); b.width=bevel; b.segments=2
    return o
def place(objs,loc,yaw=0,size=None,axis=2,floor=True,tilt=(0,0)):
    root=link(D.objects.new('r',None)); bpy.context.view_layer.update(); lo=Vector((1e9,)*3); hi=-lo; top=[o for o in objs if o.parent not in objs]
    for o in objs:
        if o.type=='MESH':
            for c in o.bound_box: p=o.matrix_world@Vector(c); lo=Vector(map(min,lo,p)); hi=Vector(map(max,hi,p))
    c=(lo+hi)/2; s=1 if not size else size/max(1e-6,(hi-lo)[axis]); inner=link(D.objects.new('i',None)); inner.parent=root; inner.location=-Vector((c.x,c.y,lo.z if floor else c.z))
    for o in top: m=o.matrix_world.copy(); o.parent=inner; o.matrix_local=m
    root.location=loc; root.scale=(s,)*3; root.rotation_euler=(math.radians(tilt[0]),math.radians(tilt[1]),math.radians(yaw)); return root
def topof(root):
    bpy.context.view_layer.update(); z=0; st=[root]
    while st:
        o=st.pop(); st+=list(o.children)
        if o.type=='MESH': z=max(z,max((o.matrix_world@Vector(c)).z for c in o.bound_box))
    return z
def gltf(path): b=set(D.objects); bpy.ops.import_scene.gltf(filepath=path); return [o for o in D.objects if o not in b]
def prop(i,loc,yaw=0,size=None,axis=2,**k): return place(gltf(f'{PH}{i}/{i}.gltf'),loc,yaw,size,axis,**k)
def lamp(kind,loc,power,col,size=.5,rot=None,look=None,spot=None,hide=True):
    d=D.lights.new('l',kind); d.energy=power; d.color=col; o=link(D.objects.new('l',d)); o.location=loc
    if kind=='AREA': d.size=size
    if kind in('POINT','SPOT'): d.shadow_soft_size=size
    if spot: d.spot_size=math.radians(spot); d.spot_blend=.6
    if look: o.rotation_euler=(Vector(look)-Vector(loc)).to_track_quat('-Z','Y').to_euler()
    if hide: o.visible_camera=False
    return o
def tube(a,b,col,es,r=.018): a,b=Vector(a),Vector(b); bpy.ops.mesh.primitive_cylinder_add(radius=r,depth=(b-a).length,location=(a+b)/2,vertices=16); o=bpy.context.object; o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler(); o.data.materials.append(principled('neon',(0,0,0),.4,0,col,es)); return o
def text(s,loc,size,mat,rot,extr=.012,bev=0,align='CENTER'):
    c=D.curves.new('t','FONT'); c.body=s; c.size=size; c.extrude=extr; c.align_x=align; c.align_y='CENTER'; c.bevel_depth=bev; f='/usr/share/fonts/truetype/dejavu/DejaVuSansCondensed-Bold.ttf'; g=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../unity/Assets/Fonts/'); q=[x for x in os.listdir(g) if x.lower().endswith(('.ttf','.otf'))] if os.path.isdir(g) else []; c.font=D.fonts.load(os.path.join(g,sorted(q)[0]) if q else f); o=link(D.objects.new('t',c)); o.location=loc; o.rotation_euler=[math.radians(a) for a in rot]; c.materials.append(mat); return o

def sky(strength=0,col=(0,0,0),hdr=None,turn=0,sat=1):
    w=D.worlds.new('w'); sc.world=w; w.use_nodes=True; n,l=w.node_tree.nodes,w.node_tree.links; bg=n['Background']; bg.inputs[1].default_value=strength
    if not hdr: bg.inputs[0].default_value=(*col,1); return
    e=n.new('ShaderNodeTexEnvironment'); e.image=D.images.load(hdr); tc=n.new('ShaderNodeTexCoord'); mp=n.new('ShaderNodeMapping'); mp.inputs['Rotation'].default_value=(0,0,math.radians(turn)); l.new(tc.outputs['Generated'],mp.inputs[0]); l.new(mp.outputs[0],e.inputs[0]); hs=n.new('ShaderNodeHueSaturation'); hs.inputs['Saturation'].default_value=sat; l.new(e.outputs[0],hs.inputs['Color']); l.new(hs.outputs[0],bg.inputs[0])
def camera(loc=(0,-4.2,1.22),look=(0,0,1.02),fov=37):
    c=D.cameras.new('c'); co=link(D.objects.new('c',c)); sc.camera=co; c.sensor_fit='VERTICAL'; c.sensor_height=24; c.lens=12/math.tan(math.radians(fov/2)); c.clip_start=.02; c.clip_end=9000; co.location=loc; co.rotation_euler=(Vector(look)-Vector(loc)).to_track_quat('-Z','Y').to_euler(); return co
def render(out,w,spp,asp=2.4,bounces=6,clamp=6):
    r=sc.render; r.resolution_x=w; r.resolution_y=round(w/asp); r.engine='CYCLES'; cy=sc.cycles; cy.device='CPU'; cy.samples=spp; cy.use_adaptive_sampling=True; cy.adaptive_threshold=.02; cy.max_bounces=bounces; cy.diffuse_bounces=4; cy.glossy_bounces=3; cy.transmission_bounces=4; cy.sample_clamp_indirect=clamp; cy.caustics_reflective=cy.caustics_refractive=False; cy.use_denoising=True; cy.denoiser='OPENIMAGEDENOISE'
    sc.view_layers[0].use_pass_z=True; s=r.image_settings
    if 'media_type' in s.bl_rna.properties: s.media_type='MULTI_LAYER_IMAGE'
    s.file_format='OPEN_EXR_MULTILAYER'; s.color_depth='16'; r.filepath=out; r.use_file_extension=False; bpy.ops.render.render(write_still=True); print('SAVED',out,flush=True)
