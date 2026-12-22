# The home screen's room: "Door Seven", a garage hideout with its shutter open to the sunset. Rendered once with Cycles; the
# game stands the player's fighter in it with the same lens. Props, textures and sky: Poly Haven (CC0). Guns: tools/arsenal.
#   python3 lobby.py out.exr width samples [view]
# NIGHT=a|b: the same place on Deepavali night, for the film and the evenings: a = lamps, light strings, city; b = only what the
# fireworks light up (white here, the game gives it the colour of every rocket)
import bpy, math, sys, os, random
from mathutils import Vector
PH=os.environ.get('PH','/tmp/rb/ph/'); HD=os.environ.get('HD','/tmp/rb/hd/fire_4k.hdr'); ARS=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../unity/Assets/Models/Arsenal/')
OUT,W,SPP=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]); VIEW=sys.argv[4] if len(sys.argv)>4 else 'lobby'
NIGHT=os.environ.get('NIGHT',''); LIT=NIGHT!='b'; random.seed(7); bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene; D=bpy.data
def link(o): sc.collection.objects.link(o); return o
def nodes(m): m.use_nodes=True; return m.node_tree.nodes,m.node_tree.links
def principled(name,col=(.5,.5,.5),rough=.6,metal=0,emit=None,es=0):
    m=D.materials.new(name); n,l=nodes(m); b=n.get('Principled BSDF'); b.inputs['Base Color'].default_value=(*col,1); b.inputs['Roughness'].default_value=rough; b.inputs['Metallic'].default_value=metal
    if emit: b.inputs['Emission Color'].default_value=(*emit,1); b.inputs['Emission Strength'].default_value=es if LIT else 0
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
def lamp(kind,loc,power,col,size=.5,rot=None,look=None,spot=None,hide=True,force=False):
    d=D.lights.new('l',kind); d.energy=power if LIT or force else 0; d.color=col; o=link(D.objects.new('l',d)); o.location=loc
    if kind=='AREA': d.size=size
    if kind in('POINT','SPOT'): d.shadow_soft_size=size
    if spot: d.spot_size=math.radians(spot); d.spot_blend=.6
    if look: o.rotation_euler=(Vector(look)-Vector(loc)).to_track_quat('-Z','Y').to_euler()
    if hide: o.visible_camera=False
    return o
def tube(a,b,col,es,r=.018): a,b=Vector(a),Vector(b); bpy.ops.mesh.primitive_cylinder_add(radius=r,depth=(b-a).length,location=(a+b)/2,vertices=16); o=bpy.context.object; o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler(); o.data.materials.append(principled('neon',(0,0,0),.4,0,col,es)); return o
def text(s,loc,size,mat,rot,extr=.012,bev=0,align='CENTER'):
    c=D.curves.new('t','FONT'); c.body=s; c.size=size; c.extrude=extr; c.align_x=align; c.align_y='CENTER'; c.bevel_depth=bev; f='/usr/share/fonts/truetype/dejavu/DejaVuSansCondensed-Bold.ttf'; g=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../unity/Assets/Fonts/'); q=[x for x in os.listdir(g) if x.lower().endswith(('.ttf','.otf'))] if os.path.isdir(g) else []; c.font=D.fonts.load(os.path.join(g,sorted(q)[0]) if q else f); o=link(D.objects.new('t',c)); o.location=loc; o.rotation_euler=[math.radians(a) for a in rot]; c.materials.append(mat); return o
ORANGE,ROSE,TEAL,WARM=(1,.36,.08),(1,.08,.22),(.05,.55,1),(1,.62,.32)

# ---- the room ----
floor=tex('concrete_floor_worn_001',.32,(1,.97,.95),(.1,.5),bump=.55,dark=.62); wall=tex('brick_wall_001',.42,(1,.9,.86),(.5,1),dark=.5); conc=tex('concrete_wall_008',.35,(1,.98,.96),(.45,1),dark=.55); iron=tex('corrugated_iron_02',.5,(.75,.78,.85),(.25,.6),metal=.7,dark=.6); steel=principled('steel',(.045,.047,.055),.42,.85); dark=principled('dark',(.02,.02,.024),.55,.3); paint=principled('paint',(.62,.09,.05),.45,.1)
X0,X1,Y1,H=-5.6,5.6,6.4,4.35; OX0,OX1,OZ=-3.0,3.6,3.42
box((14,14.6,.2),(0,-.7,-.1),floor); box((.3,16,H),(X0-.15,0,H/2),wall); box((.3,16,H),(X1+.15,0,H/2),wall); box((14,16,.2),(0,0,H+.1),conc)
box((OX0-X0,.3,H),((X0+OX0)/2,Y1+.15,H/2),conc); box((X1-OX1,.3,H),((X1+OX1)/2,Y1+.15,H/2),conc); box((OX1-OX0,.3,H-OZ),(0,Y1+.15,(H+OZ)/2),conc)
for x in (OX0,OX1): box((.16,.5,OZ+.05),(x,Y1+.05,OZ/2),steel,bevel=.01)
box((OX1-OX0+.3,.55,.2),(0,Y1+.05,OZ),steel,bevel=.01)
# the shutter, rolled up and hanging a little
bpy.ops.mesh.primitive_cylinder_add(radius=.3,depth=OX1-OX0,location=(0,Y1-.28,OZ+.42),rotation=(0,math.pi/2,0),vertices=48); bpy.context.object.data.materials.append(iron)
for k in range(5): box((OX1-OX0-.1,.05,.105),(0,Y1-.08,OZ+.02-k*.112),steel,bevel=.02)
box((OX1-OX0-.1,.09,.09),(0,Y1-.08,OZ-.55),paint,bevel=.01)
for x in (-3.9,0,3.9): box((.22,14,.34),(x,-.6,H-.17),steel,bevel=.01)
for y in (-1.2,2.4,5.6): box((12,.12,.18),(0,y,H-.42),steel,bevel=.01)
# painted lines on the floor, the spot where the squad stands
yl=principled('line',(.75,.42,.05),.55); 
for x in (-2.75,2.75): box((.07,5.2,.003),(x,2.6,.0015),yl)
wh=principled('wl',(.6,.58,.55),.6); text('7',(0,3.3,.002),3.2,principled('wl2',(.8,.42,.12),.6),(0,0,0),.0005)

# ---- outside: a deck, the bay and the city ----
box((40,7,.2),(0,Y1+3.8,-.1),tex('concrete_floor_02',.3,(1,.95,.9),(.2,.7),dark=.7)); prop('covered_car',(-2.75,Y1+3.1,0),58); 
for i,x in enumerate((-6.6,-4.4,-2.2,0,2.2,4.4,6.6)): prop('concrete_road_barrier',(x,Y1+6.6,0),90 if False else 0)
sea=principled('sea',(.012,.02,.035),.12); n,l=nodes(sea); bp=n.new('ShaderNodeBump'); ns=n.new('ShaderNodeTexNoise'); tc=n.new('ShaderNodeTexCoord'); mp=n.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value=(.05,.16,.1); l.new(tc.outputs['Object'],mp.inputs[0]); l.new(mp.outputs[0],ns.inputs['Vector']); ns.inputs['Detail'].default_value=6; ns.inputs['Scale'].default_value=3; l.new(ns.outputs[0],bp.inputs['Height']); bp.inputs['Strength'].default_value=.55; bp.inputs['Distance'].default_value=2; l.new(bp.outputs[0],n['Principled BSDF'].inputs['Normal'])
box((6000,3000,1),(0,1500+30,-24),sea)
def tower():
    m=D.materials.new('tower'); n,l=nodes(m); b=n['Principled BSDF']; b.inputs['Base Color'].default_value=(.02,.018,.03,1); b.inputs['Roughness'].default_value=.35; tc=n.new('ShaderNodeTexCoord'); oi=n.new('ShaderNodeObjectInfo'); mp=n.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value=(.72,.72,.42); l.new(tc.outputs['Object'],mp.inputs[0]); fl=n.new('ShaderNodeVectorMath'); fl.operation='FLOOR'; fr=n.new('ShaderNodeVectorMath'); fr.operation='FRACTION'; l.new(mp.outputs[0],fl.inputs[0]); l.new(mp.outputs[0],fr.inputs[0]); wn=n.new('ShaderNodeTexWhiteNoise'); wn.noise_dimensions='4D'; l.new(fl.outputs[0],wn.inputs['Vector']); l.new(oi.outputs['Random'],wn.inputs['W']); gt=n.new('ShaderNodeMath'); gt.operation='GREATER_THAN'; gt.inputs[1].default_value=.86 if not NIGHT else .935; l.new(wn.outputs['Value'],gt.inputs[0]); sp=n.new('ShaderNodeSeparateXYZ'); l.new(fr.outputs[0],sp.inputs[0]); z=n.new('ShaderNodeMath'); z.operation='GREATER_THAN'; z.inputs[1].default_value=.38; l.new(sp.outputs['Z'],z.inputs[0]); mu=n.new('ShaderNodeMath'); mu.operation='MULTIPLY'; l.new(gt.outputs[0],mu.inputs[0]); l.new(z.outputs[0],mu.inputs[1]); m2=n.new('ShaderNodeMath'); m2.operation='MULTIPLY'; m2.inputs[1].default_value=.62 if not NIGHT else .60 if LIT else 0; l.new(mu.outputs[0],m2.inputs[0]); cr=n.new('ShaderNodeMix'); cr.data_type='RGBA'; l.new(wn.outputs['Color'],cr.inputs[0]); cr.inputs[6].default_value=(1,.5,.18,1); cr.inputs[7].default_value=(1,.75,.5,1); l.new(cr.outputs[2],b.inputs['Emission Color']); l.new(m2.outputs[0],b.inputs['Emission Strength']); return m
tw=tower()
def city(x0,x1,y0,y1,n,h0,h1):
    for i in range(n):
        x=random.uniform(x0,x1); y=random.uniform(y0,y1); h=h0+(h1-h0)*random.random()**2.2; w,d=random.uniform(9,24),random.uniform(9,24); box((w,d,h),(x,y,h/2-24),tw,(0,0,random.uniform(-14,14)))
        if h>70: box((w*.55,d*.55,9),(x,y,h-24+4.5),tw); box((.6,.6,16),(x,y,h-24+16),dark)
city(-460,-70,320,640,74,28,150); city(110,480,300,620,70,28,165); city(-80,130,620,760,28,14,60)
# palms along the bay
bark=principled('bark',(.03,.022,.018),.9); leaf=principled('leaf',(.012,.02,.012),.7)
def palm(x,y,h,lean):
    pts=[(x+lean*(t/10)**2*h*.25,y,-.1+h*t/10) for t in range(11)]; c=D.curves.new('p','CURVE'); c.dimensions='3D'; c.bevel_depth=.13; s=c.splines.new('POLY'); s.points.add(10)
    for p,q in zip(s.points,pts): p.co=(*q,1)
    o=link(D.objects.new('p',c)); c.materials.append(bark); top=Vector(pts[-1])
    for k in range(19):
        a=k/19*2*math.pi+random.uniform(-.15,.15); el=random.uniform(-.25,.75); L=random.uniform(1.9,2.7); v=[];f=[]
        for s in range(13):
            t=s/12; r=L*t; z=math.sin(el)*r-1.05*t*t*L*.62; ctr=top+Vector((math.cos(a)*r*math.cos(el*.6),math.sin(a)*r*math.cos(el*.6),z)); side=Vector((-math.sin(a),math.cos(a),0))
            for u in (-1,1): v.append(ctr); v.append(ctr+side*u*.42*math.sin(math.pi*min(1,t*.93+.07))**.7+Vector((math.cos(a)*.16,math.sin(a)*.16,-.2*t-.06)))
            if s: b=len(v)-8; f+= [(b,b+1,b+5),(b+2,b+3,b+7)]
        me=D.meshes.new('l'); me.from_pydata(v,[],f); me.materials.append(leaf); link(D.objects.new('l',me))
for x,y,h,le in ((3.9,15.5,4.0,.5),(6.1,18,4.9,-.4),(-5.0,16.5,4.3,.6),(-8.0,19,5.2,.3),(-.9,24,5.0,.35),(8.6,16,4.4,.4)): palm(x,y,h,le)

# ---- left: the gun wall ----
peg=principled('peg',(.028,.03,.036),.5,.4); box((2.3,.06,2.25),(-4.28,Y1-.05,1.95),peg,bevel=.01)
G=['sniper','rifle','lmg','shotgun','burst','dmr','goliath','riot','smg','spectre']
for i,g in enumerate(G):
    if not os.path.exists(ARS+f'RW_{g}.glb'): continue
    r,c=i%5,i//5; o=gltf(ARS+f'RW_{g}.glb'); place(o,(-4.82+c*1.16,Y1-.16,2.8-r*.43),90,None,floor=False)
tube((-5.35,Y1-.2,3.16),(-3.2,Y1-.2,3.16),WARM,18,.014); lamp('AREA',(-4.28,Y1-1.1,3.2),60,WARM,1.6,look=(-4.28,Y1,1.7)); tube((X0+.1,-.6,3.3),(X0+.1,3.9,3.3),ROSE,14,.016); lamp('AREA',(X0+.6,1.6,3.1),64,ROSE,1.8,look=(X0+1.8,1.6,.3))
nm=principled('nm',(0,0,0),.4,0,ROSE,9); text('DOOR',(X0+.06,4.55,2.62),.66,nm,(90,0,90),.02); text('SEVEN',(X0+.06,4.55,1.96),.66,principled('nm2',(0,0,0),.4,0,ORANGE,9),(90,0,90),.02)
prop('sofa_02',(-4.35,1.35,0),90+180,None); crate=prop('old_military_crate',(-3.55,3.55,0),12); prop('wooden_military_crate',(-4.55,3.75,0),-8); prop('boombox',(-3.55,3.5,.0),-28,None).location.z=topof(crate); prop('Barrel_01',(-5.1,4.9,0),20); prop('old_tyre',(-3.3,5.2,0),0); prop('medical_box',(-4.5,3.7,.62),30)
# ---- right: the ops desk ----
prop('metal_office_desk',(4.55,2.1,0),-90); prop('vintage_radio_transceiver',(4.75,2.75,.76),-100); prop('classic_laptop',(4.45,2.0,.76),-75); prop('desk_lamp_arm_01',(4.8,1.35,.76),-120); prop('metal_stool_01',(3.65,2.0,0),20); prop('steel_frame_shelves_03',(5.15,4.6,0),-90); prop('metal_tool_chest',(4.75,3.55,0),-90); prop('ammo_box',(4.4,4.35,0),-60); prop('ammo_box',(4.35,4.38,.2),-38); prop('cardboard_box_01',(5.1,4.4,1.15),-80); prop('plastic_jerrycan',(4.15,5.2,0),-130); prop('portable_generator',(4.35,5.75,0),-100); prop('spray_paint_bottles',(4.72,3.4,1.0),0)
scr=principled('scr',(0,0,0),.2,0,TEAL,3.2); box((.03,1.5,.86),(X1-.12,2.1,2.0),dark,bevel=.01); box((.01,1.42,.78),(X1-.14,2.1,2.0),scr); box((.03,.8,.5),(X1-.12,3.35,2.15),dark,bevel=.01); box((.01,.74,.44),(X1-.14,3.35,2.15),principled('scr2',(0,0,0),.2,0,ORANGE,1.8))
g=principled('grid',(0,0,0),.3,0,(.6,.95,1),7)
for k in range(9): box((.004,.008,.70),(X1-.148,1.46+k*.16,2.0),principled('gl',(0,0,0),.3,0,(.2,.75,1),1.5) if k%2 else g)
for k,(y,z,s) in enumerate(((1.8,2.1,.07),(2.45,1.86,.05),(2.2,2.25,.05))): box((.006,s,s),(X1-.15,y,z),principled('dot',(0,0,0),.3,0,ORANGE,14))
tube((X1-.1,.2,3.05),(X1-.1,5.6,3.05),TEAL,16,.016); lamp('AREA',(X1-.7,2.4,3.0),30,TEAL,1.8,look=(X1-1.6,2.4,.4)); prop('utility_box_02',(X1-.12,.2,1.2),-90,floor=False)
for y in (-.2,2.2): 
    for x in (-1.95,1.95): prop('hanging_industrial_lamp',(x,y+1.0,2.95),0); lamp('SPOT',(x,y+1.0,2.9),110,WARM,.09,look=(x,y+1.0,0),spot=95)
prop('flood_lights',(3.75,5.3,0),-155); prop('concrete_road_barrier',(3.35,Y1+.9,0),8)
# ---- light ----
if NIGHT:
    # a night sky: the glow of the city low down, dark blue above; in b the smoke of the rockets, lit
    w=D.worlds.new('w'); sc.world=w; w.use_nodes=True; n,l=w.node_tree.nodes,w.node_tree.links; tc=n.new('ShaderNodeTexCoord'); sp=n.new('ShaderNodeSeparateXYZ'); l.new(tc.outputs['Generated'],sp.inputs[0]); cr=n.new('ShaderNodeValToRGB'); l.new(sp.outputs['Z'],cr.inputs[0]); e=cr.color_ramp.elements
    if LIT: e[0].position=0; e[0].color=(.115,.060,.075,1); e[1].position=.42; e[1].color=(.006,.009,.028,1); q=e.new(.10); q.color=(.050,.032,.070,1)
    else:
        e[0].position=0; e[0].color=(.10,.10,.10,1); e[1].position=.55; e[1].color=(.02,.02,.02,1); q=e.new(.16); q.color=(.62,.62,.62,1); q=e.new(.30); q.color=(.20,.20,.20,1)
    out=cr.outputs[0]; ns=n.new('ShaderNodeTexNoise'); ns.inputs['Scale'].default_value=5.5; ns.inputs['Detail'].default_value=7; l.new(tc.outputs['Generated'],ns.inputs['Vector']); mr=n.new('ShaderNodeMapRange'); mr.inputs['From Min'].default_value=.36; mr.inputs['From Max'].default_value=.66; mr.inputs['To Min'].default_value=.55 if LIT else .12; mr.inputs['To Max'].default_value=1.25; l.new(ns.outputs[0],mr.inputs['Value']); mx=n.new('ShaderNodeMix'); mx.data_type='RGBA'; mx.blend_type='MULTIPLY'; mx.inputs[0].default_value=1; l.new(out,mx.inputs[6]); l.new(mr.outputs[0],mx.inputs[7]); bg=n['Background']; l.new(mx.outputs[2],bg.inputs[0]); bg.inputs[1].default_value=1
    if LIT:
        lamp('AREA',(-1.8,-2.9,3.7),70,(1,.80,.62),2.2,look=(0,.4,.7)); lamp('AREA',(3.4,-2.6,2.6),46,(.40,.62,1),2,look=(1,1.4,.6)); lamp('AREA',(-3.2,-2.2,2.2),34,ROSE,1.6,look=(-3.4,2,.8))
        # light strings across the open door and up in the palms, oil lamps along the threshold
        bulbs=[principled('bulb%d'%i,(0,0,0),.4,0,c,26) for i,c in enumerate(((1,.60,.18),(1,.12,.08),(.15,1,.30),(.20,.45,1),(1,.25,.70),(1,.80,.35)))]; rb=random.Random(11)
        def string(p,q,sag,n,r=.019,k=None):
            for i in range(n+1):
                t=i/n; v=Vector(p).lerp(Vector(q),t); v.z-=sag*4*t*(1-t); bpy.ops.mesh.primitive_uv_sphere_add(radius=r,location=v,segments=10,ring_count=6); bpy.context.object.data.materials.append(bulbs[(i if k is None else k)%len(bulbs)])
        for a_,b_,sg in ((OX0+.05,-1.35,.20),(-1.35,.35,.24),(.35,2.0,.22),(2.0,OX1-.05,.20)): string((a_,Y1-.22,OZ-.62),(b_,Y1-.22,OZ-.62),sg,17,.016)
        for x,y,h,le in ((3.9,15.5,4.0,.5),(6.1,18,4.9,-.4),(-5.0,16.5,4.3,.6),(-.9,24,5.0,.35)):
            for t in range(26): z=.2+(h-.5)*t/25; a_=t*.9; v=(x+le*((z/h))**2*h*.25+math.cos(a_)*.17,y+math.sin(a_)*.17-.02,z); bpy.ops.mesh.primitive_uv_sphere_add(radius=.030,location=v,segments=8,ring_count=5); bpy.context.object.data.materials.append(bulbs[0 if x>0 else 5])
        clay=principled('clay',(.32,.10,.04),.7); fl=principled('fl',(0,0,0),.4,0,(1,.52,.14),70)
        for i in range(15):
            x=OX0+.35+i*(OX1-OX0-.7)/14; bpy.ops.mesh.primitive_cone_add(radius1=.030,radius2=.052,depth=.026,location=(x,Y1-.42,.013),vertices=18); bpy.context.object.data.materials.append(clay); bpy.ops.mesh.primitive_uv_sphere_add(radius=.0095,location=(x,Y1-.42,.048),segments=10,ring_count=8); o=bpy.context.object; o.scale=(1,1,2.1); o.data.materials.append(fl)
            if i%2==0: lamp('POINT',(x,Y1-.42,.075),1.5,(1,.50,.16),.02)
        lamp('AREA',(.3,Y1+9,7),260,(1,.55,.30),9,look=(.3,Y1+2,0))
    else:
        s_=lamp('SUN',(0,20,14),1.9,(1,1,1),force=True); s_.data.angle=math.radians(14); s_.data.specular_factor=.16; s_.rotation_euler=Vector((-.10,-1,-.36)).to_track_quat('-Z','Y').to_euler(); g_=lamp('AREA',(.3,Y1+5,8),900,(1,1,1),8,look=(.3,2.5,0),force=True); g_.data.specular_factor=.35
else:
    w=D.worlds.new('w'); sc.world=w; w.use_nodes=True; n,l=w.node_tree.nodes,w.node_tree.links; e=n.new('ShaderNodeTexEnvironment'); e.image=D.images.load(HD); tc=n.new('ShaderNodeTexCoord'); mp=n.new('ShaderNodeMapping'); mp.inputs['Rotation'].default_value=(0,0,math.radians(float(os.environ.get('SKY','-132')))); l.new(tc.outputs['Generated'],mp.inputs[0]); l.new(mp.outputs[0],e.inputs[0]); hs=n.new('ShaderNodeHueSaturation'); hs.inputs['Saturation'].default_value=1.22; hs.inputs['Hue'].default_value=.485; l.new(e.outputs[0],hs.inputs['Color']); bg=n['Background']; l.new(hs.outputs[0],bg.inputs[0]); bg.inputs[1].default_value=.56
    s=lamp('SUN',(0,20,5),3.4,(1,.47,.2)); s.data.angle=math.radians(1.2); s.data.specular_factor=.22; s.rotation_euler=Vector((-.2,-1,-.155)).to_track_quat('-Z','Y').to_euler()
    sm=principled('sund',(0,0,0),.5,0,(1,.5,.2),42); bpy.ops.mesh.primitive_uv_sphere_add(radius=62,location=Vector((.2,1,.150))*3000); so=bpy.context.object; so.data.materials.append(sm); so.visible_diffuse=False; so.visible_glossy=False
    lamp('AREA',(-1.8,-2.9,3.7),190,(1,.86,.74),2.2,look=(0,.4,.7)); lamp('AREA',(3.4,-2.6,2.6),70,(.45,.65,1),2,look=(1,1.4,.6)); lamp('AREA',(-3.2,-2.2,2.2),40,ROSE,1.6,look=(-3.4,2,.8))
# ---- camera, same as the game's ----
c=D.cameras.new('c'); co=link(D.objects.new('c',c)); sc.camera=co; c.sensor_fit='VERTICAL'; c.sensor_height=24; c.lens=12/math.tan(math.radians(37/2)); c.clip_end=9000
co.location=(0,-4.2,1.22); tgt=Vector((0,0,1.02)); co.rotation_euler=(tgt-co.location).to_track_quat('-Z','Y').to_euler()
sc.render.resolution_x=W; sc.render.resolution_y=round(W/2.4); cy=sc.cycles if hasattr(sc,'cycles') else None; sc.render.engine='CYCLES'; cy=sc.cycles; cy.device='CPU'; cy.samples=SPP; cy.use_adaptive_sampling=True; cy.adaptive_threshold=.02; cy.use_denoising=True; cy.denoiser='OPENIMAGEDENOISE'; cy.max_bounces=7; cy.diffuse_bounces=3; cy.glossy_bounces=3; cy.transmission_bounces=3; cy.sample_clamp_indirect=6; cy.caustics_reflective=False; cy.caustics_refractive=False; sc.render.threads_mode='AUTO'
rg=os.environ.get('REGION')
if rg: x0,y0,x1,y1=map(float,rg.split(',')); q=sc.render; q.use_border=True; q.use_crop_to_border=False; q.border_min_x,q.border_max_x,q.border_min_y,q.border_max_y=x0,x1,1-y1,1-y0
sc.view_layers[0].use_pass_z=True; sc.render.image_settings.media_type='MULTI_LAYER_IMAGE' if 'media_type' in sc.render.image_settings.bl_rna.properties else None; sc.render.image_settings.file_format='OPEN_EXR_MULTILAYER'; sc.render.image_settings.color_depth='16'; sc.render.filepath=OUT; bpy.ops.render.render(write_still=True)
