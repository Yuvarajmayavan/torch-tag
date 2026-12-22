# The film sets of "The Seventh Door", built and lit here, rendered once:  python3 sets.py <set> out.exr width samples <a|b>
#   speaker, speakerb  the home assistant on its table, and close         six, sixb   the empty flat of Door Six, towards the door and back
#   van      the Major's van                         dawn        the old house in Chennai, Deepavali morning
#   within   the place behind the doors, the tree
# Every set has two lights that the game mixes itself: a = what is always there, b = what changes (the door, the lamp, the sun)
from kit import *
import door, tree
NAME,OUT,WI,SPP,PASS=sys.argv[1],sys.argv[2],int(sys.argv[3]),int(sys.argv[4]),sys.argv[5]
A=PASS=='a'; B=not A; rnd=random.Random(5)
def on(k,*a,**kw):                      # a light that belongs to one of the two pictures
    if (k=='a')==A: return lamp(*a,**kw)
def glowmat(name,col,es,k): return principled(name,(0,0,0),.5,0,col,es if (k=='a')==A else 0)
def quad(loc,size,mat,rot=(90,0,0)):
    bpy.ops.mesh.primitive_plane_add(size=1,location=loc,rotation=[math.radians(a) for a in rot]); o=bpy.context.object; o.scale=(size[0],size[1],1); o.data.materials.append(mat); return o
def lathe(prof,loc,mat,n=40,smooth=True):
    import bmesh; bm=bmesh.new(); rs=[[bm.verts.new((r*math.cos(2*math.pi*i/n),r*math.sin(2*math.pi*i/n),z)) for i in range(n)] for r,z in prof]
    for a,b in zip(rs,rs[1:]):
        for i in range(n): bm.faces.new((a[i],a[(i+1)%n],b[(i+1)%n],b[i]))
    if prof[0][0]>1e-4: bm.faces.new(rs[0][::-1])
    if prof[-1][0]>1e-4: bm.faces.new(rs[-1])
    me=D.meshes.new('l'); bm.to_mesh(me); [setattr(p,'use_smooth',smooth) for p in me.polygons]; me.materials.append(mat); o=link(D.objects.new('l',me)); o.location=loc; return o
def kudam(loc,col,s=1): m=principled('kudam',col,.28); return lathe([(r*s,z*s) for r,z in ((.02,0),(.09,.0),(.145,.05),(.165,.12),(.155,.19),(.10,.25),(.062,.28),(.058,.31),(.085,.335),(.09,.345),(.078,.34),(.05,.31))],loc,m)
def tumbler(loc,s=1): return lathe([(r*s,z*s) for r,z in ((.0,0),(.030,0),(.036,.09),(.042,.095),(.038,.092),(.034,.088),(.028,.01),(.0,.01))],loc,principled('steel',(.62,.62,.64),.18,1))
def grill(x,y0,y1,z0,z1,mat,axis='y'):     # window bars
    n=int(abs(y1-y0)/.11)
    for i in range(n+1): t=y0+(y1-y0)*i/n; box((.012,.012,z1-z0) ,((x,t,(z0+z1)/2) if axis=='y' else (t,x,(z0+z1)/2)),mat)
    for z in (z0,(z0*2+z1)/3,(z0+z1*2)/3,z1): box((.014,abs(y1-y0),.02) if axis=='y' else (abs(y1-y0),.014,.02),((x,(y0+y1)/2,z) if axis=='y' else ((y0+y1)/2,x,z)),mat)
def city(cx,cy,dirx,k='a',n=130,near=30):  # far windows and lamps, only as points of light
    for i in range(n):
        d=near+rnd.random()**1.5*80; s=(rnd.random()-.5)*d*1.3; h=rnd.random()**1.7*16-2; col=rnd.choice(((1,.62,.25),(1,.75,.45),(.7,.85,1),(1,.35,.2),(.4,1,.6))); m=glowmat('c',col,rnd.uniform(3,12),k); p=(cx+dirx*d,cy+s,h) if dirx else (cx+s,cy+d,h); box((.35,.35,.35),p,m)

if NAME in('speaker','speakerb'):
    # night, a wooden table by the window. The ring of light belongs to picture b
    w=tex('dark_wood',1.3,(1,.72,.5),(.25,.6),dark=.6); box((3,1.0,.05),(0,.1,-.025),w,bevel=.008); wall=tex('blue_plaster_weathered',.7,(.8,1,.95),(.7,1),dark=.5)
    x0,x1,z0,z1=-.50,1.25,.18,1.5; Y=1.25
    for s,l in (((3.2,.12,2.6),(x0-1.6,Y,.5)),((3,.12,2.6),(x1+1.5,Y,.5)),((x1-x0,.12,.98),((x0+x1)/2,Y,z0-.49)),((x1-x0,.12,1),((x0+x1)/2,Y,z1+.5))): box(s,l,wall)
    fr=tex('wood_peeling_paint_weathered',1.2,(.35,.62,.6),(.4,.8),dark=.8) if os.path.isdir(PH+'wood_peeling_paint_weathered') else principled('fr',(.10,.22,.22),.5); grill(Y-.01,x0,x1,z0,z1,principled('bar',(.02,.02,.02),.5,.6),'x'); box((x1-x0+.1,.10,.05),((x0+x1)/2,Y-.03,z0-.02),fr); box((x1-x0+.1,.10,.05),((x0+x1)/2,Y-.03,z1+.02),fr); box((.05,.10,z1-z0),(x0-.02,Y-.03,(z0+z1)/2),fr); box((.05,.10,z1-z0),(x1+.02,Y-.03,(z0+z1)/2),fr)
    # the assistant: a drum of dark cloth, glossy top, a ring of light
    cl=principled('cloth',(.016,.017,.02),.92); n,l=nodes(cl); wv=n.new('ShaderNodeTexNoise'); wv.inputs['Scale'].default_value=420; bp=n.new('ShaderNodeBump'); bp.inputs['Strength'].default_value=.35; bp.inputs['Distance'].default_value=.002; l.new(wv.outputs[0],bp.inputs['Height']); l.new(bp.outputs[0],n['Principled BSDF'].inputs['Normal'])
    X,YY=-.17,-.02; lathe([(0,0),(.052,0),(.058,.006),(.062,.03),(.062,.095),(.058,.108)],(X,YY,0),cl,64); lathe([(.058,.108),(.0575,.1105),(.0555,.1115),(0,.1115)],(X,YY,0),principled('top',(.01,.01,.012),.12),64)
    bpy.ops.mesh.primitive_torus_add(major_radius=.0545,minor_radius=.0022,major_segments=96,minor_segments=12,location=(X,YY,.1118)); bpy.context.object.data.materials.append(glowmat('ring',(1,1,1),9,'b')); [on('b','POINT',(X+.075*math.cos(a),YY+.075*math.sin(a),.127),.085,(1,1,1),.012) for a in [i*math.pi/4 for i in range(8)]]
    prop('standing_picture_frame_02',(.21,.22,0),62,.17); tumbler((.03,-.10,0)); prop('brass_diya_lantern',(-.47,.24,0),20,.20); prop('alarm_clock_01',(.40,-.02,0),-30,.10)
    on('a','AREA',(.6,3.2,2.4),26,(.30,.45,1),1.6,look=(0,.0,.1)); on('a','AREA',(-1.4,-1.2,1.3),2.2,(1,.62,.35),.8,look=(0,0,.1)); on('a','POINT',(-.47,.24,.09),.22,(1,.45,.12),.015)
    city(.4,3,0,'a',170,14); sky(.02,(.05,.08,.2)); 
    near=NAME=='speakerb'; c=camera((-.080,-.405,.170),(-.060,0,.106),24) if near else camera((.0,-.80,.235),(-.035,0,.088),24); c.data.dof.use_dof=True; c.data.dof.focus_distance=.41 if near else .80; c.data.dof.aperture_fstop=1.8 if near else 1.0; render(OUT,WI,SPP,2.4,7)

if NAME in('six','sixb'):
    DX,DY,H=.35,2.6,2.95; wall=tex('blue_plaster_weathered',.55,(.78,1.0,.93),(.65,1),dark=.62); lower=tex('painted_plaster_wall',.6,(.30,.52,.50),(.5,.9),dark=.6) if os.path.isdir(PH+'painted_plaster_wall') else tex('green_metal_rust',.4,(.6,.9,.85),(.4,.8),bump=.3,dark=.35)
    f=principled('redoxide',(.17,.026,.016),.2); n,l=nodes(f); ns=n.new('ShaderNodeTexNoise'); ns.inputs['Scale'].default_value=3.2; ns.inputs['Detail'].default_value=9; tc=n.new('ShaderNodeTexCoord'); l.new(tc.outputs['Object'],ns.inputs['Vector']); mr=n.new('ShaderNodeMapRange'); mr.inputs['To Min'].default_value=.10; mr.inputs['To Max'].default_value=.46; l.new(ns.outputs[0],mr.inputs['Value']); l.new(mr.outputs[0],n['Principled BSDF'].inputs['Roughness'])
    box((8,9,.1),(.3,-1.2,-.05),f); box((8,9,.1),(.3,-1.2,H+.05),tex('worn_plaster_wall',.4,(1,.98,.92),(.8,1),dark=.7))
    ow,oh=1.52,2.30          # the hole in the wall, a little smaller than the frame
    for s,lc in (((4.2,.16,H),(DX-ow/2-2.1,DY+.10,H/2)),((4.2,.16,H),(DX+ow/2+2.1,DY+.10,H/2)),((ow,.16,H-oh),(DX,DY+.10,(H+oh)/2))): box(s,lc,wall)
    for s,lc in (((4.2,.02,.95),(DX-ow/2-2.1,DY+.012,.475)),((4.2,.02,.95),(DX+ow/2+2.1,DY+.012,.475))): box(s,lc,lower)
    box((.14,3.6,H),(3.35,.8,H/2),wall); box((.02,3.6,.95),(3.27,.8,.475),lower); box((.14,2.2,H),(3.35,-3.6,H/2),wall); box((.14,1.5,.6),(3.35,-1.75,H-.3),wall)       # right wall with an opening to a dark kitchen
    box((.1,4,H),(4.7,-1.7,H/2),wall); on('a','AREA',(4.2,-1.8,2.2),1.2,(.4,.65,1),.5,look=(3.2,-1.8,0))
    yw0,yw1,zw0,zw1=-1.1,.75,.95,2.25                                                                                   # left wall with the window
    for s,lc in (((.14,DY-yw1+.2,H),(-2.75,(DY+yw1)/2+.1,H/2)),((.14,4.2,H),(-2.75,yw0-2.1,H/2)),((.14,yw1-yw0,zw0),(-2.75,(yw0+yw1)/2,zw0/2)),((.14,yw1-yw0,H-zw1),(-2.75,(yw0+yw1)/2,(H+zw1)/2))): box(s,lc,wall)
    grill(-2.74,yw0,yw1,zw0,zw1,principled('bar',(.02,.02,.02),.5,.6)); box((.18,yw1-yw0+.1,.05),(-2.72,(yw0+yw1)/2,zw0-.02),principled('sill',(.25,.3,.3),.6))
    box((8,.14,H),(.3,-5.2,H/2),wall); d=door.door((DX,DY-.02,0),0,(74,80)); 
    # what the three tenants left
    prop('old_bed_frame',(-1.85,-3.3,0),90,.75); prop('plastic_monobloc_chair_01',(1.75,1.35,.28),35,.86,2,floor=False,tilt=(92,0)); prop('Television_01',(2.75,1.5,.62),-62,.5); prop('painted_wooden_nightstand',(2.75,1.5,0),-90,.62); prop('hanging_picture_frame_01',(-1.55,DY-.03,1.75),0,.42,2,floor=False,tilt=(0,7)); prop('wall_clock',(2.0,DY-.03,2.0),0,.34,2,floor=False); prop('ceiling_fan',(.3,-.6,H-.62),25,.60); prop('wooden_table_02',(2.35,-3.9,0),90,.76); prop('vintage_cabinet_01',(-2.35,1.75,0),90,1.55)
    prop('vintage_cabinet_01',(1.9,-4.75,0),180,1.9); prop('hanging_picture_frame_01',(-.55,-5.10,1.72),180,.5,2,floor=False,tilt=(0,-5)); prop('steel_frame_shelves_01',(-.9,-4.85,0),180,1.5); prop('vintage_suitcase',(.55,-4.6,0),160,.42); prop('cardboard_box_01',(-.05,-4.75,0),12,.36)
    for i,(c,w) in enumerate((((.30,.32,.36),.42),((.35,.05,.05),.40),((.06,.12,.28),.44),((.42,.38,.30),.36))): q=box((w,.02,.62),(-2.0+i*.52,-4.42-.02*i,1.62),principled('sh',c,.95),(3,0,rnd.uniform(-9,9)),.008)
    tube((-2.7,-4.45,1.95),(3.3,-4.40,1.98),(0,0,0),0,.004)
    kudam((-1.62,2.22,0),(.02,.22,.06)); kudam((-1.27,2.30,0),(.50,.09,.012)); prop('potted_plant_01',(-2.4,.2,.95),0,.42)
    for i,(x,y,a,c) in enumerate(((-.62,2.10,12,(.05,.02,.01)),(-.50,2.12,4,(.05,.02,.01)),(-.86,1.92,-20,(.02,.05,.16)),(-.72,1.98,-35,(.02,.05,.16)),(1.35,2.05,8,(.35,.05,.08)),(1.47,2.10,-6,(.35,.05,.08)))):      # three pairs of slippers
        m=principled('sl',c,.6); s=.8 if i>3 else 1; q=lathe([(0,0),(.048*s,0),(.052*s,.012),(.05*s,.02),(0,.02)],(x,y,0),m,20); q.scale=(1,2.55,1); q.rotation_euler=(0,0,math.radians(a)); tube((x-.035*s,y,.018),(x,y+.05,.045),(0,0,0),0,.006); tube((x+.035*s,y,.018),(x,y+.05,.045),(0,0,0),0,.006)
    box((.30,.004,.42),(1.15,DY-.004,1.62),principled('cal',(.55,.50,.42),.9)); box((.26,.004,.16),(1.15,DY-.008,1.72),principled('cal2',(.45,.03,.02),.8)); text('6',(1.15,DY-.012,1.53),.13,principled('ink',(.02,.02,.02),.7),(90,0,0))
    on('a','SPOT',(-7.4,-2.3,4.6),5200,(.34,.50,1),.10,look=(.1,.3,.1),spot=34); on('a','AREA',(-3.2,-.2,1.7),34,(.35,.5,1),1.2,look=(0,-.3,1)); on('a','AREA',(-.8,-4.6,2.6),5,(.45,.6,1),1.6,look=(.4,2.5,1.3)); city(-6,0,-1,'a',120,20); sky(.012,(.3,.45,1))
    # the light of the door: white here, the game gives it its colour
    on('b','SPOT',(DX+.5,DY+9,3.5),26000,(1,.96,.90),.16,look=(DX-.05,DY,1.0),spot=20); on('b','AREA',(DX,DY+.62,1.1),60,(1,.96,.9),1.0,look=(DX,0,1.0)); on('b','AREA',(DX-.3,-1.4,1.0),9,(1,.9,.8),1.4,look=(DX,DY,1.2)); quad((DX,DY+3.4,1.6),(7,5),glowmat('beyond',(1,.94,.84),1.1,'b'))
    if NAME=='six': camera(); 
    else: camera((.42,2.35,1.42),(.02,-1.6,1.12),44)
    render(OUT,WI,SPP,2.4,7)

if NAME=='van':
    # we stand at the open back doors and look in. The lamp belongs to picture b
    metal=tex('green_metal_rust',.8,(.55,.62,.66),(.35,.75),.3,.6,.55) if 1 else None; dark=principled('dk',(.02,.022,.026),.55,.4); W2,L,HT=1.02,1.75,1.92
    box((2.2,5.4,.08),(0,-.9,-.04),tex('rusty_metal_grid',1.0,(.7,.75,.8),(.4,.8),.5) if os.path.isdir(PH+'rusty_metal_grid') else dark); box((2.3,5.4,.08),(0,-.9,HT+.04),dark)
    for s in(-1,1):
        box((.08,5.4,HT),(s*(W2+.04),-.9,HT/2),metal)
        for y in (-2.6,-1.7,-.8,.1,1.0): box((.05,.07,HT),(s*(W2-.02),y,HT/2),dark,bevel=.01)
        for z in (.05,1.05,1.75): box((.04,5.3,.05),(s*(W2-.01),-.9,z),dark,bevel=.01)
    box((2.2,.08,HT),(0,L,HT/2),metal)
    # the desk at the front end, radios to the roof, seven rings on the big screen
    wd=tex('wooden_garage_door',1.0,(1,.8,.6),(.4,.8),dark=.5) if os.path.isdir(PH+'wooden_garage_door') else tex('dark_wood',1.1,(1,.8,.6),(.4,.8),dark=.7); box((2.0,.62,.045),(0,1.40,.76),wd,bevel=.006); box((2.0,.40,.03),(0,1.52,1.60),dark); [box((.04,.5,.76),(x,1.42,.38),dark) for x in(-.95,.95)]
    prop('vintage_radio_transceiver',(-.66,1.42,.785),14,.30); prop('ClassicConsole_01',(-.62,1.52,1.215),4,.26) if 0 else None; prop('portable_cassette_player',(.34,1.28,.785),-24,.05); prop('vintage_radio_transceiver',(.66,1.55,1.615),-8,.27); prop('cassette_player',(-.62,1.50,1.615),6,.20); prop('metal_toolbox',(.80,-.5,0),86,.28); prop('cardboard_box_01',(-.76,-.3,0),4,.34); prop('cardboard_box_01',(-.74,-.75,0),-12,.30); prop('desk_lamp_arm_01',(.70,1.36,.785),160,.46); tumbler((.10,1.22,.785)); prop('metal_stool_01',(0,.60,0),0,.44)
    scr=glowmat('scr',(.02,.05,.07),1,'a'); box((.92,.05,.66),(0,1.66,1.24),dark,bevel=.012); quad((0,1.632,1.24),(.87,.60),scr)
    for i in range(7): 
        bpy.ops.mesh.primitive_torus_add(major_radius=.044+.037*i,minor_radius=.0017,major_segments=60,minor_segments=6,location=(0,1.628,1.24),rotation=(math.pi/2,0,0)); bpy.context.object.data.materials.append(glowmat('rg',(1,.18,.06) if i%2 else (1,.42,.12),1.5,'a')); a=1.3+i*2.4; box((.013,.004,.013),((.044+.037*i)*math.cos(a),1.626,1.24+(.044+.037*i)*math.sin(a)),glowmat('dt',(1,.9,.6),5,'a'),(0,45,0))
    box((.010,.004,.010),(0,1.626,1.24),glowmat('me',(.4,1,.8),8,'a'))
    for x,z,c in ((-.70,1.10,(.2,1,.4)),(-.64,1.10,(1,.3,.1)),(.52,1.02,(.2,1,.4)),(.57,1.02,(.2,1,.4)),(-.8,.98,(1,.25,.1))): box((.010,.01,.010),(x,1.38,z),glowmat('led',c,6,'a'))
    for i,(x,z,a) in enumerate(((-.93,1.45,0),(-.93,1.22,0))): pass
    for i in range(9): x=rnd.uniform(-.40,.40); box((.10,.003,.14),(-1.0+.0,-1.6+i*.32,1.40+rnd.uniform(-.08,.08)),principled('pp',(.42,.40,.34),.9),(0,0,90+rnd.uniform(-4,4)))
    for i in range(5): a=rnd.uniform(0,6); tube((rnd.uniform(-.9,.9),1.60,1.86),(rnd.uniform(-.9,.9),1.55,rnd.uniform(1.0,1.6)),(0,0,0),0,.007)
    on('a','AREA',(0,1.58,1.24),5.0,(1,.34,.15),.55,look=(0,.2,1.15)); on('a','AREA',(-.9,-4.2,2.2),44,(.28,.42,.95),1.2,look=(0,0,.6)); on('a','AREA',(1.6,-4.6,1.0),5,(1,.55,.25),.6,look=(0,0,1)); sky(.006,(.4,.55,1))
    on('b','SPOT',(.50,1.30,1.155),95,(1,.70,.38),.03,look=(.26,1.18,.78),spot=120); on('b','POINT',(.52,1.28,1.13),9,(1,.66,.34),.03); box((.05,.05,.02),(.505,1.30,1.165),glowmat('bulb',(1,.75,.45),40,'b'))
    camera((0,-3.35,1.30),(0,0,1.10),37); render(OUT,WI,SPP,2.4,7)

if NAME=='within':
    # nothing but dust, light and the tree. Its people sleep under it (picture b)
    g=tex('brown_mud_dry',.35,(1.0,.86,.70),(.8,1),bump=1.2,dark=.55); box((60,60,.1),(0,20,-.05),g); T=(0,6.2,0); tree.tree(T,18,23,1.02); 
    for i in range(18):
        a=i*2.39996; r=1.15+.42*math.sqrt(i)*.95; x,y=T[0]+math.cos(a)*r*1.25,T[1]+math.sin(a)*r*.8-.3; q=lathe([(0,-.05),(.035,-.036),(.05,0),(.035,.036),(0,.05)],(x,y,.10),glowmat('soul',(1,.72,.30),22,'b'),16); on('b','POINT',(x,y,.16),2.2,(1,.66,.28),.05)
    on('a','AREA',(0,24,7),9000,(1,.86,.66),9,look=(0,4,1.5)); on('a','AREA',(-6,-2,6),60,(.5,.6,1),4,look=(0,6,2)); sky(.10,(1,.80,.55)) if A else sky(0); camera((0,-4.2,1.22),(0,6,2.32),37); render(OUT,WI,SPP,2.4,5)

if NAME=='dawn':
    import bmesh
    HY=6.5; SX=.75                                       # the house front, the middle of the steps
    road=tex('asphalt_04',.35,(1,.92,.85),(.6,1),dark=.8); mud=tex('brown_mud_dry',.4,(1,.86,.72),(.8,1),dark=.75); box((40,40,.1),(0,8,-.052),mud); box((40,3.6,.1),(0,-2.6,-.046),road)
    wl=tex('yellow_plaster',.5,(1,.90,.72),(.7,1),dark=.95); lo=tex('red_plaster_weathered',.5,(1,.62,.5),(.6,1),dark=.55); tl=tex('clay_roof_tiles_02',.42,(1,.72,.56),(.6,1),dark=.85); wd=tex('dark_wood',1.0,(1,.72,.5),(.4,.8),dark=.7); pl=principled('white',(.62,.58,.50),.8); teal=tex('painted_plaster_wall',.6,(.10,.36,.36),(.4,.8),dark=.7)
    dw,dh=1.16,2.25
    for a,b in ((-3.6,SX-dw/2),(SX+dw/2,5.6)): box((b-a,.2,3.6),((a+b)/2,HY+.1,1.8),wl); box((b-a,.03,.5),((a+b)/2,HY-.012,.77),lo)
    box((dw,.2,3.6-dh-.52),(SX,HY+.1,(3.6+dh+.52)/2),wl); box((.2,4,3.6),(-3.6,HY+2,1.8),wl); box((.2,4,3.6),(5.6,HY+2,1.8),wl)
    # the raised porch, its steps, pillars, roof
    ox=tex('concrete_floor_painted',.6,(1,.30,.20),(.25,.7),dark=.55)
    for a,b in ((-3.7,SX-.78),(SX+.78,5.7)): box((b-a,1.7,.52),((a+b)/2,HY-.85,.26),ox,bevel=.015); box((b-a,.02,.10),((a+b)/2,HY-1.712,.46),pl)
    box((1.56,1.7,.36),(SX,HY-.85,.18),ox); [box((1.9-.0*i,.34,.18*(2-i)),(SX,HY-1.7-.17-.34*i,.09*(2-i)),ox,bevel=.01) for i in range(2)]
    for x in (-3.35,-1.35,SX-.98,SX+.98,3.55,5.4):
        lathe([(.10,0),(.10,.10),(.075,.14),(.07,.30),(.095,.36),(.075,.42),(.062,1.1),(.07,1.72),(.095,1.78),(.075,1.84),(.10,1.94),(.10,2.02)],(x,HY-1.5,.52),wd,24); box((.26,.26,.09),(x,HY-1.5,.555),pl,bevel=.01); box((.44,.16,.10),(x,HY-1.5,2.55),wd,bevel=.02)
    box((9.5,.14,.16),(1,HY-1.5,2.66),wd); ry=(HY+.9,HY-2.05); rz=(4.05,2.62); import math as m_; ln=m_.hypot(ry[0]-ry[1],rz[0]-rz[1]); an=m_.degrees(m_.atan2(rz[0]-rz[1],ry[0]-ry[1])); box((9.8,ln,.07),(1,(ry[0]+ry[1])/2,(rz[0]+rz[1])/2),tl,(an,0,0)); box((9.8,.06,.12),(1,ry[1]-.02,rz[1]-.02),wd,(an,0,0)); [box((.07,ln,.09),(-3.6+i*.62,(ry[0]+ry[1])/2,(rz[0]+rz[1])/2-.09),wd,(an,0,0)) for i in range(16)]
    rows=30; tm=principled('tile',(.20,.066,.030),.75)            # rows of tiles that stand out
    for r in range(rows):
        f=(r+.5)/rows; y=ry[1]+(ry[0]-ry[1])*f; z=rz[1]+(rz[0]-rz[1])*f+.055
        for c in range(-1,1): pass
    bm=bmesh.new()
    for r in range(26):
        f=(r+.5)/26; y=ry[1]+(ry[0]-ry[1])*f; z=rz[1]+(rz[0]-rz[1])*f+.045
        for c in range(62):
            x=-3.85+c*.158+rnd.uniform(-.006,.006); w=.082; L=.155; sl=(rz[0]-rz[1])/(ry[0]-ry[1]); lift=rnd.uniform(0,.008); V=[]
            for e,yy in ((1.05,-L*.62),(.88,L*.62)):
                for k in range(5): a_=math.pi*k/4; V.append(bm.verts.new((x+math.cos(a_)*w*e,y+yy,z+math.sin(a_)*.042*e+yy*sl+(.016 if yy<0 else 0)+lift)))
            for k in range(4): bm.faces.new((V[k],V[k+1],V[k+6],V[k+5]))
    me=D.meshes.new('tiles'); bm.to_mesh(me); [setattr(p,'use_smooth',True) for p in me.polygons]; me.materials.append(tl); q=link(D.objects.new('tiles',me)); sm=q.modifiers.new('s','SOLIDIFY'); sm.thickness=.012
    # the front door stands open, a warm room behind it
    [box((.10,.26,dh+.1),(SX+s*(dw/2+.01),HY,.36+dh/2+.05),wd,bevel=.012) for s in(-1,1)]; box((dw+.22,.26,.13),(SX,HY,.36+dh+.10),wd,bevel=.012); [box((.05,dw/2-.05,dh),(SX+s*(dw/2-.08),HY+.34,.36+dh/2),teal,(0,0,s*-9),.01) for s in(-1,1)]; box((4,.1,3.4),(SX,HY+3.6,2.0),wl); box((.1,3.6,3.4),(SX-1.6,HY+1.8,2.0),wl); box((.1,3.6,3.4),(SX+1.6,HY+1.8,2.0),wl); box((4,3.6,.05),(SX,HY+1.8,.34),ox); box((4,3.6,.05),(SX,HY+1.8,3.2),wl); prop('painted_wooden_cabinet_02',(SX-.5,HY+3.3,.36),0,1.3); prop('hanging_picture_frame_01',(SX+.35,HY+3.5,2.0),0,.5,2,floor=False); on('a','POINT',(SX,HY+1.9,2.55),70,(1,.64,.32),.08); on('a','AREA',(SX,HY+1.0,2.4),46,(1,.60,.28),1.0,look=(SX,HY-2,.3)); on('b','POINT',(SX,HY+1.9,2.55),30,(1,.64,.32),.08)
    box((.30,.03,.20),(SX+dw/2+.46,HY-.02,1.95),principled('np',(.02,.05,.16),.3)); text('7',(SX+dw/2+.46,HY-.04,1.95),.15,principled('nn',(.8,.8,.75),.5),(90,0,0))
    for wx in (-2.35,3.35,4.7): box((.95,.08,1.15),(wx,HY-.01,1.72),wd); [box((.40,.03,.98),(wx+s*.21,HY-.05,1.72),teal) for s in(-1,1)] if wx!=3.35 else (quad((wx,HY-.055,1.72),(.80,1.0),glowmat('wi',(1,.60,.26),1.6,'a')),grill(HY-.07,wx-.40,wx+.40,1.22,2.22,principled('bar',(.03,.03,.03),.5),'x'))
    # marigolds along the beam and over the door
    mg=[principled('mg%d'%i,c,.7) for i,c in enumerate(((.86,.24,.008),(.90,.46,.01),(.80,.14,.01)))]; bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2,radius=.030,location=(0,0,-9)); ball=bpy.context.object; dm=ball.modifiers.new('d','DISPLACE'); tx=D.textures.new('n','VORONOI'); tx.noise_scale=.012; dm.texture=tx; dm.strength=.014; bpy.ops.object.modifier_apply(modifier='d'); bl=[]
    for k in mg: me=ball.data.copy(); me.materials.clear(); me.materials.append(k); bl.append(me)
    def garland(a,b,sag,n,k): 
        for i in range(n+1): f=i/n; o=link(D.objects.new('m',bl[(i//5+k)%3])); o.location=(a[0]+(b[0]-a[0])*f,a[1]+(b[1]-a[1])*f+rnd.uniform(-.004,.004),a[2]+(b[2]-a[2])*f-4*sag*f*(1-f)); o.rotation_euler=(rnd.random()*6,rnd.random()*6,0)
    ps=(-3.35,-1.35,SX-.98,SX+.98,3.55,5.4)
    for i,(a,b) in enumerate(zip(ps,ps[1:])): garland((a,HY-1.60,2.60),(b,HY-1.60,2.60),.30,int((b-a)/.043),i); garland(((a+b)/2,HY-1.60,2.30),((a+b)/2+.001,HY-1.60,1.98),0,8,i+1)
    for x in ps: garland((x,HY-1.61,2.60),(x+.001,HY-1.61,1.95),0,16,1)
    garland((SX-dw/2-.02,HY-.15,.36+dh+.02),(SX+dw/2+.02,HY-.15,.36+dh+.02),.16,28,0)
    # clay lamps
    clay=principled('clay',(.24,.075,.03),.8); fl=glowmat('flame',(1,.50,.13),42,'a')
    def diya(x,y,z): lathe([(0,0),(.022,0),(.045,.018),(.050,.030),(.043,.030),(.020,.012),(0,.010)],(x,y,z),clay,18); lathe([(0,0),(.0045,.004),(.0062,.012),(.0035,.024),(0,.036)],(x+.030,y-.012,z+.028),fl,10); on('a','POINT',(x+.030,y-.05,z+.075),1.15,(1,.48,.14),.014)
    for x in (-3.3,-2.85,-2.4,-1.95,-1.5,-1.05,-.6,1.95,2.4,2.85,3.3,3.75,4.2,4.65,5.1): diya(x+rnd.uniform(-.03,.03),HY-1.60,.52)
    for i in range(2): [diya(SX+s*(.80),HY-1.70-.17-.34*i,.18*(2-i)) for s in(-1,1)]
    # the kolam at the foot of the steps
    ch=principled('chalk',(.80,.78,.74),.95); C=(SX,HY-3.15); ks=[]
    def loop(f,n=160): ks.append([(Vector((C[0]+f(i/n)[0],C[1]+f(i/n)[1],.0045)),.0062) for i in range(n+1)])
    for k in range(8): a=k*math.pi/4; loop(lambda t,a=a:(lambda u,v:(u*math.cos(a)-v*math.sin(a),u*math.sin(a)+v*math.cos(a)))(.10+.52*math.sin(math.pi*t),.17*math.sin(2*math.pi*t)*(.45+.55*math.sin(math.pi*t))),60); loop(lambda t,a=a+math.pi/8:(lambda u,v:(u*math.cos(a)-v*math.sin(a),u*math.sin(a)+v*math.cos(a)))(.42+.33*math.sin(math.pi*t),.11*math.sin(2*math.pi*t)),50)
    loop(lambda t:(.80*math.cos(t*2*math.pi)*(1+.035*math.cos(t*2*math.pi*16)),.80*math.sin(t*2*math.pi)*(1+.035*math.cos(t*2*math.pi*16))),320); loop(lambda t:(.90*math.cos(t*2*math.pi),.90*math.sin(t*2*math.pi)),120); loop(lambda t:(.09*math.cos(t*2*math.pi),.09*math.sin(t*2*math.pi)),40)
    for k in range(16): a=k*math.pi/8+.196; ks.append([(Vector((C[0]+.97*math.cos(a)+.018*math.cos(u*1.05),C[1]+.97*math.sin(a)+.018*math.sin(u*1.05),.0045)),.007) for u in range(7)])
    q=tree.curve('kolam',ks,ch,1); q.scale=(1,1,.35)
    [diya(C[0]+.90*math.cos(a),C[1]+.90*math.sin(a),0) for a in [i*math.pi/4+.39 for i in range(8)]]
    # what is left of the crackers: red paper everywhere
    pm=[principled('p%d'%i,c,.9) for i,c in enumerate(((.42,.02,.02),(.48,.10,.03),(.40,.34,.28)))]; bm=[bmesh.new() for _ in pm]
    for i in range(2600):
        k=0 if rnd.random()<.7 else rnd.choice((1,2)); x,y=rnd.gauss(-.8,3.0),rnd.gauss(.8,1.7)
        if y>HY-2.4 or (x-C[0])**2+(y-C[1])**2<1.0: continue
        a=rnd.random()*6.28; s=rnd.uniform(.006,.018); t=rnd.uniform(.3,1); ca,sa=math.cos(a),math.sin(a); z=.006+(.002 if y<-.8 else 0); bm[k].faces.new([bm[k].verts.new((x+ca*u*s-sa*v*s*t,y+sa*u*s+ca*v*s*t,z+rnd.uniform(0,.010))) for u,v in ((-1,-1),(1,-1),(1,1),(-1,1))])
    for b_,k in zip(bm,pm): me=D.meshes.new('pp'); b_.to_mesh(me); me.materials.append(k); link(D.objects.new('pp',me))
    # the auto: yellow, black roof, three wheels
    def auto(loc,yaw):
        r=link(D.objects.new('auto',None)); Y=principled('ay',(.86,.44,.012),.32); Y.node_tree.nodes['Principled BSDF'].inputs['Coat Weight'].default_value=.5; K=principled('ak',(.018,.018,.02),.75); S=principled('as',(.5,.5,.5),.25,1); G=principled('ag',(.55,.6,.62),.05); G.node_tree.nodes['Principled BSDF'].inputs['Transmission Weight'].default_value=.92; R=principled('ar',(.02,.02,.02),.85); T=principled('at',(.5,.02,.01),.25); W=principled('aw',(.75,.72,.65),.4); obs=[]
        def slab(P,x0,x1,mat,bev=.03):
            bm=bmesh.new(); a=[bm.verts.new((x0,y,z)) for y,z in P]; b=[bm.verts.new((x1,y,z)) for y,z in P]; bm.faces.new(a); bm.faces.new(b[::-1]); n=len(P); [bm.faces.new((a[i],b[i],b[(i+1)%n],a[(i+1)%n])) for i in range(n)]; bmesh.ops.recalc_face_normals(bm,faces=bm.faces); me=D.meshes.new('s'); bm.to_mesh(me); [setattr(p,'use_smooth',True) for p in me.polygons]; me.materials.append(mat); o=link(D.objects.new('s',me)); m=o.modifiers.new('b','BEVEL'); m.width=bev; m.segments=3; m.limit_method='ANGLE'; w_=o.modifiers.new('w','WEIGHTED_NORMAL'); obs.append(o); return o
        # side view: y forward is -; lengths in metres
        slab([(-1.36,.52),(-1.30,.36),(-1.02,.34),(-.98,.30),(-.55,.28),(-.55,.40),(-.92,.44),(-1.00,1.02),(-1.10,1.04),(-1.28,.84)],-.44,.44,Y,.05)          # nose
        slab([(-.62,.26),(.42,.26),(.42,.34),(-.62,.34)],-.60,.60,K,.01)                                                                                  # floor
        slab([(.34,.26),(1.16,.36),(1.24,.52),(1.24,1.02),(.42,1.02),(.36,.70)],-.66,.66,Y,.06)                                                           # back
        [slab([(.40,1.0),(1.24,1.0),(1.18,1.52),(1.06,1.66),(.98,1.52),(.52,1.52),(.44,1.66)],x-.015,x+.015,K,.008) for x in(-.645,.645)]
        slab([(-.98,1.60),(-.86,1.70),(.0,1.745),(.80,1.72),(1.12,1.62),(1.22,1.44),(1.24,1.02),(1.20,1.02),(1.17,1.42),(1.09,1.57),(.80,1.67),(.0,1.70),(-.84,1.65),(-.96,1.56)],-.665,.665,K,.012)       # canvas roof
        [slab([(-1.05,1.02),(-1.01,1.02),(-.90,1.64),(-.94,1.64)],x-.025,x+.025,Y,.01) for x in(-.55,.55)]; slab([(-1.035,1.05),(-1.028,1.05),(-.925,1.60),(-.932,1.60)],-.53,.53,G,.001); slab([(-1.06,1.00),(-1.00,1.00),(-1.00,1.06),(-1.06,1.06)],-.57,.57,Y,.01)
        [slab([(.36,.28),(.41,.28),(.44,1.66),(.39,1.66)],x-.02,x+.02,K,.006) for x in(-.64,.64)]
        slab([(.46,.62),(1.05,.62),(1.05,.74),(.46,.74)],-.58,.58,T,.03); slab([(.98,.72),(1.10,.72),(1.16,1.24),(1.06,1.24)],-.58,.58,T,.03); slab([(-.42,.50),(-.08,.50),(-.08,.66),(-.42,.66)],-.24,.24,T,.03); slab([(-.40,.28),(-.10,.28),(-.10,.50),(-.40,.50)],-.20,.20,K,.02)
        def cyl(c,r_,h,mat,ax='x',n=28): bpy.ops.mesh.primitive_cylinder_add(radius=r_,depth=h,location=c,vertices=n,rotation=(0,math.pi/2,0) if ax=='x' else (math.pi/2,0,0)); o=bpy.context.object; o.data.materials.append(mat); m=o.modifiers.new('b','BEVEL'); m.width=min(.012,h*.3); m.segments=2; obs.append(o); return o
        for c in ((0,-1.05,.21),(-.58,.86,.21),(.58,.86,.21)):
            bpy.ops.mesh.primitive_torus_add(major_radius=.155,minor_radius=.055,major_segments=36,minor_segments=14,location=c,rotation=(0,math.pi/2,0)); o=bpy.context.object; o.data.materials.append(R); [setattr(p,'use_smooth',True) for p in o.data.polygons]; obs.append(o); cyl(c,.115,.07,S); cyl(c,.04,.10,K)
        slab([(-1.30,.40),(-1.18,.47),(-1.05,.48),(-.90,.46),(-.80,.38),(-.83,.36),(-.92,.42),(-1.05,.44),(-1.17,.43),(-1.27,.37)],-.10,.10,Y,.01)
        cyl((0,-1.30,.74),.085,.09,S,'y'); cyl((0,-1.345,.74),.072,.02,glowmat('hl',(1,.86,.6),7,'a'),'y'); [cyl((s*.34,-1.17,.92),.035,.05,principled('ind',(.8,.25,.02),.3),'y',16) for s in(-1,1)]; slab([(-1.345,.52),(-1.335,.52),(-1.315,.62),(-1.325,.62)],-.19,.19,W,.004)
        tube_=lambda a,b,r_,mat:(bpy.ops.mesh.primitive_cylinder_add(radius=r_,depth=(Vector(b)-Vector(a)).length,location=(Vector(a)+Vector(b))/2,vertices=12),setattr(bpy.context.object,'rotation_euler',(Vector(b)-Vector(a)).to_track_quat('Z','Y').to_euler()),bpy.context.object.data.materials.append(mat),obs.append(bpy.context.object)); tube_((0,-.98,.6),(0,-.72,1.06),.018,K); tube_((-.27,-.70,1.05),(.27,-.70,1.05),.014,K); [tube_((s*.60,-1.02,1.10),(s*.72,-1.06,1.24),.007,K) for s in(-1,1)]; [slab([(-1.09,1.22),(-1.05,1.22),(-1.05,1.36),(-1.09,1.36)],s*.72-.05,s*.72+.05,K,.01) for s in(-1,1)]
        for o in obs: o.parent=r
        r.location=loc; r.rotation_euler=(0,0,math.radians(yaw)); return r
    auto((4.15,2.75,0),-66)
    # the street: neighbours, pole, trees, pots
    n1=tex('plastered_wall_04',.35,(.62,.84,.92),(.7,1),dark=.8); n2=tex('yellow_plaster',.35,(1,.66,.62),(.7,1),dark=.8)
    def flat(x,y,w,h,mat,seed):
        q=random.Random(seed); box((w,6,h),(x,y+3,h/2),mat); [box((w+.12,.10,.10),(x,y-.02,z),pl) for z in (3.1,6.2) if z<h]; box((w+.2,6.2,.14),(x,y+3,h),pl)
        for z in (1.7,4.7,7.6):
            if z>h-1: continue
            for i in range(int(w/1.7)): wx=x-w/2+1.0+i*1.7; lit=q.random()<.45; box((.92,.06,1.12),(wx,y-.02,z),wd); quad((wx,y-.06,z),(.78,.98),glowmat('w',q.choice(((1,.62,.28),(.75,.88,1),(1,.72,.40))),1.5,'a') if lit else principled('gl',(.02,.03,.04),.1)); box((1.15,.42,.05),(wx,y-.2,z+.70),pl)
    flat(-8.6,HY+.2,7.6,6.6,n1,3); flat(11.0,HY+1.2,8.6,7.4,n2,8); flat(-15.5,HY-2.2,6,9,n2,4); flat(18.5,HY-1.4,6,9.4,n1,6)
    lathe([(0,0),(.62,0),(.65,.05),(.65,1.0),(.60,1.12),(.30,1.28),(.22,1.32),(.22,1.42),(0,1.42)],(-7.6,HY+2.4,6.75),principled('tank',(.015,.015,.017),.4)); lathe([(0,0),(.62,0),(.65,.05),(.65,1.0),(.60,1.12),(.30,1.28),(.22,1.32),(.22,1.42),(0,1.42)],(9.4,HY+3.4,7.5),principled('tank',(.015,.015,.017),.4))
    prop('island_tree_02',(-5.0,HY+2.6,0),40,7.4); prop('jacaranda_tree',(7.0,HY+7,0),10,8.6)
    cp=principled('cp',(.23,.22,.20),.9); lathe([(.13,0),(.085,7.2),(0,7.2)],(-5.6,4.1,0),cp,14); [box((1.5,.08,.08),(-5.6,4.1,z),cp) for z in (6.5,6.9)]
    wires=[[(Vector((-5.6+dx+(t/16)*26*sx,4.1+(t/16)*2.2*sx,z+.05-3.2*(t/16)*(1-t/16)*1.6)),.012) for t in range(17)] for dx,z in ((-.6,6.5),(0,6.9),(.6,6.5),(.3,6.9)) for sx in(-1,1)]; tree.curve('wires',wires,principled('wire',(.01,.01,.01),.6),1)
    prop('plastic_monobloc_chair_01',(-2.35,HY-.95,.52),24,.84); prop('potted_plant_01',(-1.05,HY-.35,.52),0,.62); prop('potted_plant_04',(2.05,HY-.35,.52),40,.55); kudam((2.55,HY-.40,.52),(.02,.20,.42)); kudam((2.93,HY-.35,.52),(.62,.05,.10)); prop('wooden_stool_02',(4.4,HY-.9,.52),10,.42); prop('planter_pot_clay',(-3.0,HY-2.2,0),0,.36); prop('shrub_04',(-3.0,HY-2.2,.30),0,.62); prop('weed_plant_02',(-3.6,HY-1.95,0),0,.3); prop('plastic_broom',(5.0,HY-.25,.52),0,1.15,tilt=(8,0))
    # sky and sun: a = the blue hour with all the lamps, b = the sun is up
    HD='/tmp/rb/hd/kloppenheim_06_puresky.hdr'
    if A: sky(.085,hdr=HD,turn=200,sat=.8); sc.world.node_tree.nodes['Background'].inputs[1].default_value=.10; n,l=sc.world.node_tree.nodes,sc.world.node_tree.links; mx=n.new('ShaderNodeMix'); mx.data_type='RGBA'; mx.blend_type='MULTIPLY'; mx.inputs[0].default_value=1; mx.inputs[7].default_value=(.50,.62,1,1); hs=[q for q in n if q.type=='HUE_SAT'][0]; l.new(hs.outputs[0],mx.inputs[6]); l.new(mx.outputs[2],n['Background'].inputs[0])
    else: sky(.55,hdr=HD,turn=200,sat=1.15); n,l=sc.world.node_tree.nodes,sc.world.node_tree.links; mx=n.new('ShaderNodeMix'); mx.data_type='RGBA'; mx.blend_type='MULTIPLY'; mx.inputs[0].default_value=1; mx.inputs[7].default_value=(1.12,.86,.74,1); hs=[q for q in n if q.type=='HUE_SAT'][0]; l.new(hs.outputs[0],mx.inputs[6]); l.new(mx.outputs[2],n['Background'].inputs[0]); su=lamp('SUN',(0,0,5),6.2,(1,.60,.31)); su.data.angle=math.radians(1.2); su.rotation_euler=Vector((.74,.64,-.215)).to_track_quat('-Z','Y').to_euler()
    camera((0,-4.2,1.22),(0,0,1.44)); render(OUT,WI,SPP,2.4,6)
