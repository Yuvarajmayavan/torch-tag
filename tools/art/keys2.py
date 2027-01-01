# Three more pictures for the play buttons of SEVEN DOORS, a third row on the sheet of keys.py: the bomb (3D), leaning out to the left and to the right (our own
# fighter in the pose of the game, tools/motion).   python3 keys2.py bomb <out folder>   |   python3 keys2.py sheet <folder with bomb.png, leanl.png, leanr.png>
import sys,os
HERE=os.path.dirname(os.path.abspath(__file__))
if sys.argv[1]=='bomb':
    sys.argv=[sys.argv[0],sys.argv[2]]; src=open(HERE+'/keys3d.py').read(); exec(src[:src.index("fresh(); br=mat('brass'")])
    fresh(); gr=mat('green',(.16,.24,.10),.35,.42); st=mat('steel',(.60,.64,.70),1,.25); go=mat('gold',(.95,.62,.20),1,.22); e=bpy.data.objects.new('e',None); bpy.context.scene.collection.objects.link(e); parts=[]
    import numpy as np
    prof=[(0,-.86),(.30,-.85)]+[((.64*math.cos(t))*(1-.05*(k%4==0)),-.16+.72*math.sin(t)) for k,t in enumerate(np.linspace(-1.1,1.15,25))]+[(.26,.52),(0,.52)]
    b=turned(prof,gr,72); parts.append(b)
    for i in range(8):      # the grooves
        a=math.radians(45*i); parts.append(box((.025,.03,1.0),(math.cos(a)*.615,math.sin(a)*.615,-.16),mat('dark'+str(i),(.05,.07,.04),.2,.6),.01,(0,0,a)))
    parts.append(turned([(.0,.50),(.24,.50),(.24,.66),(.19,.70),(.19,.82),(0,.82)],st,48)); parts.append(box((.22,.16,.10),(.10,0,.86),st,.03)); parts.append(box((.10,.17,.80),(.66,0,.44),st,.03,(0,math.radians(14),0))); parts.append(box((.52,.17,.09),(.36,0,.86),st,.03,(0,math.radians(6),0)))
    bpy.ops.mesh.primitive_torus_add(major_radius=.20,minor_radius=.035,location=(-.36,-.04,.74),rotation=(math.radians(90),0,0)); o=bpy.context.object; o.data.materials.append(go); parts.append(o)
    for o in parts: o.parent=e
    e.rotation_euler=(math.radians(8),math.radians(-14),math.radians(-22)); e.scale=(1.02,)*3; shoot('bomb')
else:
    import cv2,numpy as np; P=sys.argv[2]; T=P; sys.argv=[sys.argv[0],P,P]; src=open(HERE+'/keys.py').read(); exec(src[:src.index("sheet=np.zeros")])
    def bomb(): return edge(fit(*load('bomb'),430))
    def lean(name,s):
        y=250; a=np.maximum(poly([(N/2+s*236,y),(N/2+s*166,y-62),(N/2+s*166,y+62)]),line([(N/2+s*172,y),(N/2+s*128,y)],44)); return over(edge(flat(a,*GOLD),9),edge(person(name,430,-s*44,4)))
    old=cv2.imread(OUT,-1)[:512]; sheet=np.zeros((768,1024,4),np.uint8); sheet[:512]=old
    for i,f in enumerate((bomb,lambda:lean('leanl',-1),lambda:lean('leanr',1))):
        c,a=f(); c=cv2.resize(c,(256,256),interpolation=cv2.INTER_AREA); a=np.clip(cv2.resize(a,(256,256),interpolation=cv2.INTER_AREA),0,1); o=np.clip(c/np.maximum(a,1e-3)[...,None],0,1); sheet[512:,i*256:i*256+256]=np.dstack([o*255,a*255]).astype(np.uint8)
    cv2.imwrite(OUT,sheet); al=sheet[...,3:]/255.; pv=np.zeros((768,1024,3))+np.array([96,70,60]); cv2.imwrite(P+'/prev.jpg',(pv*(1-al)+sheet[...,:3]*al).astype(np.uint8)[256:])
