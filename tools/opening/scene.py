# The opening of WARDOOR in 3D (Blender as a Python module): in the dark two brass rings knock three times, the doors burst open, the seven
# letters slam into place one after the other, four shots, and the camera flies through the door. Writes linear pictures (EXR); the light
# in the air, sparks and dust come afterwards (look.py).   python3 scene.py out-folder first last step [width samples]
import bpy,math,os,sys,json,random
from mathutils import Vector,Matrix,Euler
from times import *
HERE=os.path.dirname(os.path.abspath(__file__)); hx=1.52; TOP=4.36; dy=2.12; FL=-.16; TH=math.radians(17)

# ---------- how things move: everything is a function of the time
def cl(x,a=0,b=1): return max(a,min(b,x))
def ease(u): u=cl(u); return u*u*(3-2*u)
def kick(t,t0,tau): return math.exp(-(t-t0)/tau) if t>=t0 else 0
def swing(t,t0,tau,f): return math.exp(-(t-t0)/tau)*math.cos(2*math.pi*f*(t-t0)) if t>=t0 else 0
def wob(t,k): return math.sin(t*k)+.6*math.sin(t*k*1.73+1.3)+.35*math.sin(t*k*2.91+4.1)
def leaf_angle(t,g):
    # how far a leaf is open, inwards, in degrees
    if t<BURST:
        a=.25; i=0 if g<0 else 1
        for k,who in zip(KNOCK,((-1,),(1,),(-1,1))):
            if g in who: a+=1.9*kick(t,k,.055)*(1 if t>=k else 0)
            elif t>=k: a+=.5*kick(t,k,.05)
        r=cl((t-RUMBLE)/(BURST-RUMBLE)); a+=r*r*1.1+r*.42*wob(t+g*.7,71); return a
    v=t-BURST
    if v<.42: a=1.2+94*(1-math.exp(-v/.052))-9*math.sin(cl(v/.42)*math.pi)*.6
    else: a=94*(1-ease((v-.42)/.50))+17*ease((v-.42)/.50) if v<.92 else 17-7.5*swing(v,.92,.17,2.1)+7.5*kick(v,.92,.02)
    if v<.92: pass
    for i,h in enumerate(HIT):
        if h<=t: a+=(1.6 if i in(1,4,5) else .5)*swing(t,h,.10,8)
    if t>FLY: a+=(104-17)*ease((t-FLY)/.62)**1.15
    return a
def ring_angle(t,g):
    # the ring lifts by itself and strikes the wood
    a=0
    def strike(at,up,lift):
        if at-lift<=t<at-.075: return up*ease((t-at+lift)/(lift-.075))
        if at-.075<=t<at: u=(t-at+.075)/.075; return up*(1-u*u)
        if t>=at: return up*.20*abs(math.sin((t-at)*24))*math.exp(-(t-at)/.09)
        return 0
    for k,who in zip(KNOCK,((-1,),(1,),(-1,1))):
        if g in who: a=max(a,strike(k,34 if len(who)<2 else 46,.36 if k>.5 else .33))
    r=cl((t-RUMBLE)/(BURST-RUMBLE)); a+=abs(wob(t*1.0+g,57))*r*r*3.2 if t<BURST else 0
    if t>=BURST: a+=26*abs(math.sin((t-BURST)*7.5+.2))*math.exp(-(t-BURST)/.42)
    a=max(a*(0 if HIT[4 if g<0 else 5]-.24<t<HIT[4 if g<0 else 5] else 1),strike(HIT[4 if g<0 else 5],72,.24)); 
    if t>HIT[6]: a+=5*abs(math.sin((t-HIT[6])*15))*math.exp(-(t-HIT[6])/.16)
    return a
def inner(t):
    # the light behind the door
    if t<BURST:
        a=.006+.050*ease((t-.05)/.5)+.004*wob(t,9)
        for i,k in enumerate(KNOCK): a+=(1.5,1.9,3.4)[i]*kick(t,k,.075)+(.02,.03,.06)[i]*(t>=k)
        r=cl((t-RUMBLE)/(BURST-RUMBLE)); return a+r**2.4*2.6*(1+.25*wob(t,43))
    v=t-BURST; a=1.05+13*kick(t,BURST,.12)+3.0*kick(t,BURST,.42)
    for i,h in enumerate(HIT): a+=(.55 if i<6 else 2.4)*kick(t,h,.10)
    a+=1.6*kick(t,CHORD,.22); a+=.05*wob(t,7)
    if t>FLY: a+=9*cl((t-FLY)/(WHITE-FLY))**2
    return a
def lamps(t):
    if t<BURST: return .020+.030*ease(t/1.2)+sum(.30*kick(t,k,.07) for k in KNOCK)
    a=.16+.12*kick(t,BURST,.3)
    for i,h in enumerate(HIT):
        if t>=h: a+=.10*ease((t-h)/.05)+(.40 if i<6 else 1.1)*kick(t,h,.075)
    return a*.86+(.10*ease((t-CHORD)/.1)+.8*kick(t,CHORD,.16) if t>=CHORD else 0)
def cam(t):
    if t<BURST: u=t/BURST; p=Vector((.46-.40*ease(u),.52+.26*u,7.35-1.75*ease(u))); q=Vector((.02,1.17,0)); lens=42; roll=1.6*(1-u)
    else:
        v=t-BURST; k=1-math.exp(-v/.17); d=v-.0; p=Vector((.06-1.05*k+.42*d*.6,.78+1.12*k,5.6+11.7*k-.27*d)); q=Vector((0,1.17+1.02*k,0)); lens=42; roll=-3.4*kick(v,0,.22)*(1-math.exp(-v/.03))
    s=0; sh=Vector((0,0,0))
    for k,a in zip(KNOCK,(.055,.06,.10)): s+=a*kick(t,k,.09)
    if t<BURST: s+=.020*cl((t-RUMBLE)/(BURST-RUMBLE))**2
    s+=.42*kick(t,BURST,.20)
    for i,h in enumerate(HIT): s+=(.085 if i<6 else .22)*kick(t,h,.075 if i<6 else .13)
    for h in SHOT: s+=.05*kick(t,h,.05)
    s+=.12*kick(t,CHORD,.16); sh=Vector((wob(t+3,83),wob(t+11,91),wob(t+23,61)*.6))*s*.55; roll+=wob(t+7,77)*s*1.6
    if t>FLY:
        u=cl((t-FLY)/(WHITE-FLY)); w=u**2.5; q=q.lerp(Vector((0,1.95,-7)),ease(u*1.6)); p=p.lerp(Vector((0,1.95,-.85)),w); lens=42-15*w
    return p+sh,q+sh*.6,lens,roll
# where a letter is on its way: 0 far, 1 in its place
def fly(t,at,d=.20): u=cl((t-at+d)/d); return u*u*(1.6-.6*u) if u<1 else 1
def knockback(t,at): return -.13*kick(t,at,.035)+.05*swing(t,at,.09,9)*(t>at)

# ---------- the things
def setup(w,samples):
    bpy.ops.wm.read_factory_settings(use_empty=True); s=bpy.context.scene; s.render.engine='CYCLES'; c=s.cycles; c.device='CPU'; c.samples=samples; c.use_adaptive_sampling=True; c.adaptive_threshold=.03; c.adaptive_min_samples=max(8,samples//4); c.use_denoising=True; c.denoiser='OPENIMAGEDENOISE'; c.denoising_input_passes='RGB_ALBEDO_NORMAL'; c.denoising_prefilter='FAST'; c.max_bounces=5; c.diffuse_bounces=2; c.glossy_bounces=4; c.transmission_bounces=0; c.volume_bounces=0; c.caustics_reflective=False; c.caustics_refractive=False; c.sample_clamp_indirect=6; c.sample_clamp_direct=0; c.blur_glossy=.6
    s.render.resolution_x=w; s.render.resolution_y=round(w*H/W); s.render.resolution_percentage=100; s.render.film_transparent=False; s.render.fps=FPS; s.render.use_motion_blur=True; s.render.motion_blur_shutter=.55; s.render.use_persistent_data=True; i=s.render.image_settings; i.file_format='OPEN_EXR'; i.color_depth='16'; i.exr_codec='DWAA'; i.color_mode='RGB'; s.view_settings.view_transform='Standard'
    w_=bpy.data.worlds.new('w'); s.world=w_; w_.use_nodes=True; bpy.context.preferences.edit.keyframe_new_interpolation_type='LINEAR'; return s
def mat(name,col,metal=0,rough=.4,bump=0,scale=40,emit=None,estr=0,rvar=0,coat=0,stretch=(1,1,1)):
    m=bpy.data.materials.new(name); m.use_nodes=True; t=m.node_tree; p=[x for x in t.nodes if x.type=='BSDF_PRINCIPLED'][0]; I=p.inputs; I['Base Color'].default_value=(*col,1); I['Metallic'].default_value=metal; I['Roughness'].default_value=rough
    if coat: I['Coat Weight'].default_value=coat; I['Coat Roughness'].default_value=.08
    if emit: I['Emission Color'].default_value=(*emit,1); I['Emission Strength'].default_value=estr
    if bump or rvar:
        tc=t.nodes.new('ShaderNodeTexCoord'); mp=t.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value=stretch; t.links.new(tc.outputs['Object'],mp.inputs[0]); nz=t.nodes.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value=scale; nz.inputs['Detail'].default_value=6; nz.inputs['Roughness'].default_value=.62; t.links.new(mp.outputs[0],nz.inputs['Vector'])
        if bump: b=t.nodes.new('ShaderNodeBump'); b.inputs['Strength'].default_value=bump; b.inputs['Distance'].default_value=.02; t.links.new(nz.outputs[0],b.inputs['Height']); t.links.new(b.outputs[0],I['Normal'])
        if rvar: r=t.nodes.new('ShaderNodeMapRange'); r.inputs[1].default_value=.35; r.inputs[2].default_value=.68; r.inputs[3].default_value=max(.03,rough-rvar); r.inputs[4].default_value=min(1,rough+rvar); t.links.new(nz.outputs[0],r.inputs[0]); t.links.new(r.outputs[0],I['Roughness'])
    return m
def wood(name,scale,tint,rot=0,gain=1,img='wood',nk=1.3,rough=.42,coat=.25):
    m=bpy.data.materials.new(name); m.use_nodes=True; t=m.node_tree; p=[x for x in t.nodes if x.type=='BSDF_PRINCIPLED'][0]; tc=t.nodes.new('ShaderNodeTexCoord'); mp=t.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value=(*scale,1); mp.inputs['Rotation'].default_value=(0,0,rot); t.links.new(tc.outputs['Object'],mp.inputs[0])
    def im(f,data): n=t.nodes.new('ShaderNodeTexImage'); n.image=bpy.data.images.load(os.path.join(HERE,f)); n.projection='BOX'; n.projection_blend=.2; n.image.colorspace_settings.name='Non-Color' if data else 'sRGB'; t.links.new(mp.outputs[0],n.inputs[0]); return n
    a=im(img+'.jpg',False); mx=t.nodes.new('ShaderNodeMix'); mx.data_type='RGBA'; mx.blend_type='MULTIPLY'; mx.inputs[0].default_value=1; mx.inputs[7].default_value=(tint[0]*gain,tint[1]*gain,tint[2]*gain,1); t.links.new(a.outputs[0],mx.inputs[6]); t.links.new(mx.outputs[2],p.inputs['Base Color']); p.inputs['Roughness'].default_value=rough; p.inputs['Coat Weight'].default_value=coat; p.inputs['Coat Roughness'].default_value=.22
    n=im(img+'_nor.jpg',True); nm=t.nodes.new('ShaderNodeNormalMap'); nm.inputs[0].default_value=nk; t.links.new(n.outputs[0],nm.inputs[1]); t.links.new(nm.outputs[0],p.inputs['Normal']); return m
def glare(P):
    # the light behind the door: nearly white in the middle, orange at the edges, like fire in fog
    m=bpy.data.materials.new('glare'); m.use_nodes=True; t=m.node_tree; [t.nodes.remove(x) for x in list(t.nodes) if x.type!='OUTPUT_MATERIAL']; o=t.nodes[0]; N=t.nodes.new; L=t.links.new; tc=N('ShaderNodeTexCoord'); g=N('ShaderNodeTexGradient'); g.gradient_type='SPHERICAL'; L(tc.outputs['Object'],g.inputs[0]); nz=N('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value=2.1; nz.inputs['Detail'].default_value=5; L(tc.outputs['Object'],nz.inputs['Vector']); f=N('ShaderNodeMath'); f.operation='MULTIPLY_ADD'; f.inputs[1].default_value=.55; L(nz.outputs[0],f.inputs[0]); s=N('ShaderNodeMath'); s.operation='ADD'; s.inputs[1].default_value=-.28; L(g.outputs[1],s.inputs[0]); L(s.outputs[0],f.inputs[2])
    c=N('ShaderNodeValToRGB'); r=c.color_ramp; r.elements[0].position=0; r.elements[0].color=(.60,.10,.012,1); r.elements[1].position=1; r.elements[1].color=(1,.80,.50,1); e=r.elements.new(.35); e.color=(1,.33,.06,1); e=r.elements.new(.68); e.color=(1,.58,.22,1); L(f.outputs[0],c.inputs[0]); q=N('ShaderNodeMapRange'); q.inputs[3].default_value=.9; q.inputs[4].default_value=13; L(f.outputs[0],q.inputs[0]); v=N('ShaderNodeValue'); P['glare']=v.outputs[0]; k=N('ShaderNodeMath'); k.operation='MULTIPLY'; L(q.outputs[0],k.inputs[0]); L(v.outputs[0],k.inputs[1]); em=N('ShaderNodeEmission'); L(c.outputs[0],em.inputs[0]); L(k.outputs[0],em.inputs[1]); L(em.outputs[0],o.inputs[0]); return m
def shadow():
    # somebody stands in the light, only his outline can be seen
    m=bpy.data.materials.new('man'); m.use_nodes=True; t=m.node_tree; [t.nodes.remove(x) for x in list(t.nodes) if x.type!='OUTPUT_MATERIAL']; N=t.nodes.new; L=t.links.new; i=N('ShaderNodeTexImage'); i.image=bpy.data.images.load(os.path.join(HERE,'figure.png')); i.image.colorspace_settings.name='Non-Color'; a=N('ShaderNodeBsdfTransparent'); d=N('ShaderNodeBsdfDiffuse'); d.inputs[0].default_value=(.004,.003,.003,1); x=N('ShaderNodeMixShader'); L(i.outputs[0],x.inputs[0]); L(a.outputs[0],x.inputs[1]); L(d.outputs[0],x.inputs[2]); L(x.outputs[0],t.nodes[0].inputs[0]); return m
def grime(m,a,b):
    # paint that has seen a lot: darker spots and scratches
    t=m.node_tree; p=[x for x in t.nodes if x.type=='BSDF_PRINCIPLED'][0]; tc=t.nodes.new('ShaderNodeTexCoord'); r=[]
    for sc,st,lo,hi in((1.7,(1,1,1),.47,.74),(5,(1,.12,1),.58,.69)): mp=t.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value=st; mp.inputs['Rotation'].default_value=(0,0,.6); t.links.new(tc.outputs['Object'],mp.inputs[0]); n=t.nodes.new('ShaderNodeTexNoise'); n.inputs['Scale'].default_value=sc; n.inputs['Detail'].default_value=9; n.inputs['Roughness'].default_value=.68; t.links.new(mp.outputs[0],n.inputs['Vector']); q=t.nodes.new('ShaderNodeMapRange'); q.inputs[1].default_value=lo; q.inputs[2].default_value=hi; t.links.new(n.outputs[0],q.inputs[0]); r.append(q)
    mx=t.nodes.new('ShaderNodeMath'); mx.operation='MAXIMUM'; t.links.new(r[0].outputs[0],mx.inputs[0]); t.links.new(r[1].outputs[0],mx.inputs[1]); c=t.nodes.new('ShaderNodeMix'); c.data_type='RGBA'; c.inputs[6].default_value=(*a,1); c.inputs[7].default_value=(*b,1); t.links.new(mx.outputs[0],c.inputs[0]); t.links.new(c.outputs[2],p.inputs['Base Color']); return m
def link(o,parent=None): bpy.context.scene.collection.objects.link(o); o.parent=parent; return o
def empty(at=(0,0,0),parent=None): o=bpy.data.objects.new('e',None); o.location=at; return link(o,parent)
def shape(con,depth,bevel,m,at=(0,0,0),rot=(0,0,0),parent=None,seg=3):
    c=bpy.data.curves.new('s','CURVE'); c.dimensions='2D'; c.fill_mode='BOTH'; c.extrude=max(.0001,depth/2-bevel); c.bevel_depth=bevel; c.bevel_resolution=seg; c.offset=-bevel
    for q in con:
        s=c.splines.new('POLY'); s.points.add(len(q)-1); s.use_cyclic_u=True
        for i,(x,y) in enumerate(q): s.points[i].co=(x,y,0,1)
    o=bpy.data.objects.new('s',c); o.location=at; o.rotation_euler=rot; c.materials.append(m); return link(o,parent)
def box(a,b,m,bev=.02,parent=None): return shape([[(a[0],a[1]),(b[0],a[1]),(b[0],b[1]),(a[0],b[1])]],b[2]-a[2],min(bev,(b[2]-a[2])*.49),m,(0,0,(a[2]+b[2])/2),parent=parent)
def mesh(kind,m,at,scale=(1,1,1),rot=(0,0,0),parent=None,**k):
    getattr(bpy.ops.mesh,'primitive_'+kind+'_add')(**k); o=bpy.context.object; o.location=at; o.scale=scale; o.rotation_euler=rot; o.data.materials.append(m); [setattr(f,'use_smooth',True) for f in o.data.polygons]; o.parent=parent; return o
def lamp(at,to,size,power,col,sy=None):
    l=bpy.data.lights.new('a','AREA'); l.shape='RECTANGLE'; l.size=size; l.size_y=sy or size; l.energy=power; l.color=col; o=bpy.data.objects.new('a',l); o.location=at; o.rotation_euler=(Vector(to)-Vector(at)).to_track_quat('-Z','Y').to_euler(); o.visible_camera=False; o.visible_glossy=True; link(o); return l,power
def inset(con,k):
    out=[]
    for ci,q in enumerate(con):
        n=len(q); A=sum(q[i][0]*q[(i+1)%n][1]-q[(i+1)%n][0]*q[i][1] for i in range(n)); s=(1 if A>0 else -1)*(1 if ci==0 else -1); r=[]
        for i in range(n):
            p0,p1,p2=q[i-1],q[i],q[(i+1)%n]; a=(p1[0]-p0[0],p1[1]-p0[1]); b=(p2[0]-p1[0],p2[1]-p1[1]); la,lb=math.hypot(*a),math.hypot(*b); na=(-a[1]/la*s,a[0]/la*s); nb=(-b[1]/lb*s,b[0]/lb*s); m=(na[0]+nb[0],na[1]+nb[1]); l=m[0]*na[0]+m[1]*na[1]; r.append((p1[0]+m[0]/max(l,.35)*k,p1[1]+m[1]/max(l,.35)*k))
        out.append(r)
    return out
Wc=[[(0,1.9),(0,.42),(.30,0),(.84,0),(1.075,.27),(1.31,0),(1.85,0),(2.15,.42),(2.15,1.9),(1.63,1.9),(1.63,.62),(1.53,.50),(1.42,.50),(1.335,.60),(1.335,1.42),(.815,1.42),(.815,.60),(.73,.50),(.62,.50),(.52,.62),(.52,1.9)]]
Dc=[[(0,0),(1.62,0),(2.15,.50),(2.15,1.40),(1.62,1.9),(0,1.9)],[(.52,.48),(.52,1.42),(1.40,1.42),(1.63,1.20),(1.63,.70),(1.40,.48)]]
Rc=[[(0,0),(.52,0),(.52,.58),(1.00,.58),(1.56,0),(2.15,0),(2.15,.12),(1.70,.62),(2.15,1.02),(2.15,1.50),(1.72,1.9),(0,1.9)],[(.52,1.02),(.52,1.46),(1.47,1.46),(1.63,1.32),(1.63,1.16),(1.47,1.02)]]
E0=1.94; PLACE=[(Wc,-E0-2.15,dy),(Rc,E0,dy),(Dc,-E0-2.15,0),(Rc,E0,0)]; LAND=[0,2,3,6]
FROM=[((-10.5,3.4,9.5),(1.6,-1.9,.9)),((10.8,4.6,9),(-1.5,1.8,-1.1)),((-10.2,-1.2,10.5),(-1.2,-2.0,-.8)),((6.4,10.5,8.5),(2.4,1.2,1.6))]
HOLES=[(3.62,3.28,1),(3.28,2.62,.8),(-2.32,.62,.95),(-3.70,3.50,.72)]
def build():
    P={}; ivory=grime(mat('ivory',(.55,.485,.385),.0,.34,bump=.09,scale=7,rvar=.12,coat=.45),(.55,.485,.385),(.17,.125,.080)); brass=mat('brass',(.98,.62,.22),1,.22,bump=.018,scale=60,rvar=.05,stretch=(1,.12,1)); old=mat('old brass',(.62,.35,.105),1,.30,bump=.05,scale=22,rvar=.10); iron=mat('iron',(.035,.030,.030),.6,.5); black=mat('black',(.004,.003,.003),0,.8)
    teak=wood('teak',(.42,.42),(1.0,.74,.60),gain=1.45); frame=wood('frame',(.55,.55),(1.0,.62,.45),gain=1.05,rot=1.57); P['leaf']={}; P['ring']={}; P['half']={}
    for g in(1,-1):
        e=empty((g*hx,0,0)); P['leaf'][g]=e; X=lambda a,b:(min(-g*a,-g*b),max(-g*a,-g*b))
        def bx(a,b,y0,y1,z0,z1,m,bev=.02): x=X(a,b); return box((x[0],y0,z0),(x[1],y1,z1),m,bev,e)
        w=hx-.011; bx(.0,w,-.12,TOP,-.16,0,teak,.012)
        for a,b in((0,.17),(hx-.17,w)): bx(a,b,-.12,TOP,0,.075,teak,.02)
        for y0,y1 in((-.12,.03),(1.96,2.12),(TOP-.16,TOP)): bx(.17,hx-.17,y0,y1,0,.075,teak,.02)
        for y0,y1 in((.10,1.89),(2.19,TOP-.23)): bx(.24,hx-.24,y0,y1,0,.045,teak,.03); bx(.31,hx-.31,y0+.07,y1-.07,.045,.066,frame,.015)
        for i in range(9): y=-.02+(TOP+.02)*i/8-.02; [mesh('uv_sphere',old,(-g*a,max(-.05,min(TOP-.07,y)),.085),(.043,.043,.028),parent=e,segments=20,ring_count=10) for a in(.085,hx-.085)]
        for a in(.42,.76,1.10): mesh('uv_sphere',old,(-g*a,2.04,.085),(.043,.043,.028),parent=e,segments=20,ring_count=10)
        cx=-g*(hx/2+.01); pv=empty((cx,1.64,.22),e); P['ring'][g]=pv; mesh('torus',brass,(0,-.71,.08),(1,1.27,1),parent=pv,major_segments=112,minor_segments=32,major_radius=.525,minor_radius=.150)
        for k in range(8): a=k*math.pi/4; mesh('uv_sphere',old,(cx+math.cos(a)*.115,1.69+math.sin(a)*.115,.11),(.075,.05,.035),(0,0,a),e,segments=16,ring_count=8)
        mesh('uv_sphere',brass,(cx,1.69,.16),(.085,.085,.075),parent=e,segments=24,ring_count=12); mesh('torus',brass,(cx,1.64,.24),(.115,.115,.115),(0,math.pi/2,0),e,major_segments=30,minor_segments=12,major_radius=1,minor_radius=.28)
        a=[(-1.42,0),(-.60,1.96),(-.028,1.96),(-.028,1.50),(-.17,1.50),(-.41,.92),(-.028,.92),(-.028,.47),(-.60,.47),(-.80,0)]; a=[(-g*(hx+x),y) for x,y in a]; a=a if g>0 else a[::-1]; h=empty((0,0,0),e); P['half'][g]=h; P.setdefault('late',[]).append((shape([a],.24,.045,brass,(0,dy+.04,.20),parent=h),1))
    for s in(-1,1): x=sorted((s*1.56,s*1.80)); box((x[0],-.16,-.22),(x[1],TOP+.06,.16),frame,.03); x=sorted((s*1.545,s*1.575)); box((x[0],-.14,-.05),(x[1],TOP+.02,.185),old,.01); x=sorted((s*1.58,s*1.86)); box((x[0],-.16,-3.0),(x[1],TOP+.2,-.2),black,.01)
    box((-1.92,TOP+.04,-.22),(1.92,TOP+.34,.20),frame,.04); box((-2.0,TOP+.34,-.22),(2.0,TOP+.45,.27),frame,.03); box((-1.80,TOP+.025,-.05),(1.80,TOP+.055,.215),old,.01); box((-1.86,TOP+.05,-3.0),(1.86,TOP+.3,-.2),black,.01); box((-.30,TOP-.02,.20),(.30,TOP+.44,.275),old,.03)
    t=json.load(open(os.path.join(HERE,'seven.json'))); xs=[x for c in t for x,_ in c]; ys=[y for c in t for _,y in c]; P['seven']=sv=mat('seven',(.035,.030,.030),.6,.5,emit=(1,.55,.2),estr=0); shape(t,.05,.012,sv,(-(min(xs)+max(xs))/2,TOP+.21-(min(ys)+max(ys))/2,.285))
    mesh('plane',glare(P),(0,2.0,-2.6),(2.3,3.1,1),size=2); P['man']=mesh('plane',shadow(),(0,0,0),(1.371/2,3.15/2,1),size=2); P['in']=[lamp((0,2.1,-1.7),(0,2.0,3),.9,260,(1,.50,.18),4.2),lamp((0,1.3,-1.2),(0,0,3),1.6,60,(1,.56,.22),2.4)]
    P['letter']=[]
    for (con,x,y),n in zip(PLACE,LAND): e=empty((x+1.075,y+.95,0)); P['late']+=[(shape(con,.46,.055,old,(-1.075,-.95,.03),parent=e),n),(shape(inset(con,.075),.10,.025,ivory,(-1.075,-.95,.275),parent=e),n)]; P['letter'].append(e)
    hole=mat('hole',(.012,.010,.012),.2,.7); lead=mat('lead',(.50,.48,.46),1,.38,bump=.4,scale=30); P['hole']=[]
    for i,(x,y,k) in enumerate(HOLES):
        o=[mesh('uv_sphere',hole,(x,y,.322),(.082*k,.082*k,.022),segments=20,ring_count=8),mesh('torus',lead,(x,y,.328),(k,k,k),major_segments=22,minor_segments=8,major_radius=.092,minor_radius=.020)]
        for j in range(7): a=j*.9+x*3; r=.125+.05*((j*37)%5)/5; o.append(shape([[(0,-.010),(r*k,0),(0,.010)]],.006,.0012,hole,(x+math.cos(a)*.10*k,y+math.sin(a)*.10*k,.3275),(0,0,a)))
        P['hole'].append(o)
    wall=wood('wall',(.185,.185),(.34,.58,.64),gain=.46,img='wall',nk=1.7,rough=.62,coat=.12)
    for a,b in(((-40,FL,-1.2),(-1.70,16,-.215)),((1.70,FL,-1.2),(40,16,-.215)),((-1.75,TOP+.25,-1.2),(1.75,16,-.216))): box(a,b,wall,.004)
    f=mat('floor',(.014,.014,.018),0,.22,bump=.10,scale=2.2,rvar=.17); mesh('plane',f,(0,FL,0),(60,60,1),(-math.pi/2,0,0),size=2)
    P['lamps']=[lamp((-6,7,8),(-1,2,0),2.6,1080,(.66,.80,1)),lamp((7,3,6),(1,1.6,0),2.2,460,(1,.70,.42),5),lamp((0,9,3.5),(0,2,0),7,520,(.90,.95,1),1.2),lamp((0,-3.2,5),(0,1.4,0),6,90,(1,.55,.25),1),lamp((-11,5.2,1.5),(-2,2,-.2),1.2,520,(.45,.72,1),5),lamp((11,4.2,1.4),(2,2,-.2),1.2,430,(1,.62,.34),5)]
    l=bpy.data.lights.new('hit','POINT'); l.shadow_soft_size=.25; l.color=(1,.78,.50); P['hit']=link(bpy.data.objects.new('hit',l)); c=bpy.data.cameras.new('c'); c.sensor_width=36; P['cam']=link(bpy.data.objects.new('c',c)); bpy.context.scene.camera=P['cam']; c.dof.use_dof=True; c.dof.aperture_fstop=2.2; return P
def look(o,p,q,roll):
    d=(q-p).normalized(); r=d.cross(Vector((0,1,0))).normalized(); u=r.cross(d); a=math.radians(roll); r,u=r*math.cos(a)+u*math.sin(a),u*math.cos(a)-r*math.sin(a); o.matrix_world=Matrix(((r.x,u.x,-d.x,p[0]),(r.y,u.y,-d.y,p[1]),(r.z,u.z,-d.z,p[2]),(0,0,0,1)))
SPOT=[(-3.0,3.0,1.0),(0,3.1,1.0),(3.0,3.0,1.0),(-3.0,.9,1.0),(-.77,.8,1.1),(.77,.8,1.1),(3.0,.9,1.0)]
def pose(P,f):
    t=f/FPS; K=lambda o,*n:[o.keyframe_insert(x,frame=f) for x in n]
    for g in(1,-1):
        P['leaf'][g].rotation_euler=(0,-g*math.radians(leaf_angle(t,g)),0); K(P['leaf'][g],'rotation_euler'); P['ring'][g].rotation_euler=(-math.radians(ring_angle(t,g)),0,0); K(P['ring'][g],'rotation_euler')
        u=1-fly(t,HIT[1]); P['half'][g].location=(g*8.5*u,2.0*u,9.0*u+knockback(t,HIT[1])*.5); P['half'][g].rotation_euler=(1.5*u,g*-2.2*u,g*1.1*u); K(P['half'][g],'location','rotation_euler')
    for (con,x,y),e,n,(a,r) in zip(PLACE,P['letter'],LAND,FROM): u=1-fly(t,HIT[n],.20 if n<6 else .26); e.location=(x+1.075+(a[0]-x-1.075)*u,y+.95+(a[1]-y-.95)*u,a[2]*u+knockback(t,HIT[n])); e.rotation_euler=tuple(q*u for q in r); K(e,'location','rotation_euler')
    for o,s in zip(P['hole'],SHOT):
        for x in o: x.hide_render=t<s; K(x,'hide_render')
    I,Q=inner(t),lamps(t)
    n=P['glare']; n.default_value=max(.02,I); n.keyframe_insert('default_value',frame=f); v=t-BURST; o=P['man']; o.location=(.04,FL+3.15/2-.01,-.80-1.0*ease((v-.40)/.30)); o.hide_render=not 0<=v<.68; K(o,'location','hide_render')
    for o,n in P['late']: o.hide_render=t<HIT[n]-.30; K(o,'hide_render')
    n=[x for x in P['seven'].node_tree.nodes if x.type=='BSDF_PRINCIPLED'][0].inputs['Emission Strength']; n.default_value=0 if t<CHORD else 7*ease((t-CHORD)/.12)*(1+.8*kick(t,CHORD,.2)); n.keyframe_insert('default_value',frame=f)
    for l,p in P['in']: l.energy=p*max(.02,I); l.keyframe_insert('energy',frame=f)
    for i,(l,p) in enumerate(P['lamps']): l.energy=p*(Q if i<4 else (.10+.5*Q)); l.keyframe_insert('energy',frame=f)
    b=bpy.context.scene.world.node_tree.nodes; b=[x for x in b if x.type=='BACKGROUND'][0]; b.inputs[0].default_value=(.10,.13,.22,1); b.inputs[1].default_value=.012+.17*min(1,Q); b.inputs[1].keyframe_insert('default_value',frame=f)
    h=P['hit']; e=0; at=(0,2,2)
    for q,s in zip(HIT,SPOT):
        if t>=q-.0001: e=380*kick(t,q,.045)*(1.9 if q==HIT[6] else 1); at=s
    for q,(x,y,_) in zip(SHOT,HOLES):
        if t>=q-.0001: e=420*kick(t,q,.022); at=(x,y,.9)
    h.location=at; h.data.energy=e; K(h,'location'); h.data.keyframe_insert('energy',frame=f)
    p,q,lens,roll=cam(t); c=P['cam']; look(c,p,q,roll); c.rotation_mode='QUATERNION'; m=c.matrix_world.copy(); c.location=m.to_translation(); r=m.to_quaternion(); 
    if P.get('lq') is not None and P['lq'].dot(r)<0: r.negate()
    P['lq']=r.copy(); c.rotation_quaternion=r; K(c,'location','rotation_quaternion'); c.data.lens=lens; c.data.dof.focus_distance=max(.5,(p-Vector((0,q.y if q.z>-1 else 1.9,.2))).length); c.data.dof.aperture_fstop=(2.4 if t<BURST else 5.6); K(c.data,'lens'); c.data.dof.keyframe_insert('focus_distance',frame=f); c.data.dof.keyframe_insert('aperture_fstop',frame=f)
def main():
    out,a,b,st=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]),int(sys.argv[4]); w=int(sys.argv[5]) if len(sys.argv)>5 else W; sm=int(sys.argv[6]) if len(sys.argv)>6 else 32; os.makedirs(out,exist_ok=True); s=setup(w or 1600,sm); P=build(); fs=[f for f in range(a,b+1,st) if f<=N]; os.makedirs(out,exist_ok=True)
    for f in sorted({f+d for f in fs for d in(-1,0,1)}): pose(P,f)
    for f in fs: q=w or (1920 if 318<=f<=402 else 1600); s.render.resolution_x=q; s.render.resolution_y=round(q*H/W); s.frame_set(f); s.render.filepath=os.path.join(out,'%04d.exr'%f); bpy.ops.render.render(write_still=True); print('frame',f,flush=True)
if __name__=='__main__': main()
