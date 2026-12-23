# Fight moves for our people from the Universal Animation Library by Quaternius (CC0): running, crouching, jumping, falling.
#   python3 ual.py <UAL1_Standard.glb> <UAL2_Standard.glb> <Fighters folder of the game>    -> sd_moves.bytes (same shape as ft_moves.bytes)
import bpy,sys,struct,math
import numpy as np
G1,G2,OUT=sys.argv[1:4]; FPS=30
WANT=[(1,'Idle_Loop','sIdle'),(1,'Walk_Loop','sWalk'),(1,'Jog_Fwd_Loop','sJog'),(1,'Sprint_Loop','sSprint'),(1,'Crouch_Idle_Loop','sLow'),(1,'Crouch_Fwd_Loop','sLowWalk'),(1,'Jump_Start','sJump'),(1,'Jump_Loop','sAir'),(1,'Jump_Land','sLand'),(1,'Death01','sDie'),(1,'Hit_Chest','sHit'),(1,'Hit_Head','sHitHead'),(1,'Roll','sRoll'),(2,'LayToIdle','sRise'),(2,'Hit_Knockback','sDie2'),(2,'Slide_Start','sSlideIn'),(2,'Slide_Loop','sSlide'),(2,'Slide_Exit','sSlideOut')]
MAP=[('Pelvis','pelvis'),('Spine','spine_01'),('Spine1','spine_02'),('Spine2','spine_03'),('Neck','neck_01'),('Head','Head')]+[(S+a,b+s) for S,s in(('L','_l'),('R','_r')) for a,b in(('Clavicle','clavicle'),('UpperArm','upperarm'),('Forearm','lowerarm'),('Hand','hand'),('Thigh','thigh'),('Calf','calf'),('Foot','foot'),('Toe0','ball'))]
CHILD={'LClavicle':'LUpperArm','LUpperArm':'LForearm','LForearm':'LHand','LHand':'LFinger2','RClavicle':'RUpperArm','RUpperArm':'RForearm','RForearm':'RHand','RHand':'RFinger2'}; SCH={'clavicle':'upperarm','upperarm':'lowerarm','lowerarm':'hand','hand':'middle_01'}
C=np.array([[-1.,0,0],[0,0,1],[0,-1,0]])
def qm(q): x,y,z,w=np.array(q)/np.linalg.norm(q); return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
def mq(m):
    t=np.trace(m)
    if t>0: s=math.sqrt(t+1)*2; q=((m[2,1]-m[1,2])/s,(m[0,2]-m[2,0])/s,(m[1,0]-m[0,1])/s,s/4)
    else:
        i=int(np.argmax(np.diag(m))); j,k=(i+1)%3,(i+2)%3; s=math.sqrt(max(1e-12,1+m[i,i]-m[j,j]-m[k,k]))*2; q=[0,0,0,0]; q[i]=s/4; q[j]=(m[j,i]+m[i,j])/s; q[k]=(m[k,i]+m[i,k])/s; q[3]=(m[k,j]-m[j,k])/s
    q=np.array(q); return q/np.linalg.norm(q)
def between(a,b):
    a=a/np.linalg.norm(a); b=b/np.linalg.norm(b); v=np.cross(a,b); c=np.dot(a,b); K=np.array([[0,-v[2],v[1]],[v[2],0,-v[0]],[-v[1],v[0],0]]); return np.eye(3)+K+K@K/(1+c)
# our skeleton
sys.path.insert(0,'/tmp'); b=open(OUT+'/ft_arjun.bytes','rb').read(); o=0
def st():
    global o
    n=b[o]; s=b[o+1:o+1+n].decode(); o+=1+n; return s
assert st()=='RWF1'; nb=b[o]; o+=1; NM=[];PA=[];PO=[];RO=[]
for i in range(nb): NM.append(st()); PA.append(b[o]); o+=1; v=struct.unpack_from('<7f',b,o); o+=28; PO.append(np.array(v[:3])); RO.append(qm(v[3:]))
W=[];T=[]
for i in range(nb): R=RO[i] if PA[i]==255 else W[PA[i]]@RO[i]; t=PO[i] if PA[i]==255 else W[PA[i]]@PO[i]+T[PA[i]]; W.append(R); T.append(t)
ix={n:i for i,n in enumerate(NM)}
# idle height of the old moves (the game scales by it)
m=open(OUT+'/ft_moves.bytes','rb').read(); p=1+m[0]; cnt=m[p]; p+=1; IDLE=None
for k in range(cnt):
    n=m[p]; name=m[p+1:p+1+n].decode(); p+=1+n; fr,fps,nbk=struct.unpack_from('<HfB',m,p); p+=7
    for i in range(nbk): p+=1+m[p]
    if name=='idle': IDLE=struct.unpack_from('<3f',m,p)[1]
    p+=fr*(12+nbk*8)
print('idle height',IDLE)
clips=[]; info={}
for lib,path in((1,G1),(2,G2)):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=path); arm=[x for x in bpy.data.objects if x.type=='ARMATURE'][0]; sc=bpy.context.scene; fps=sc.render.fps/sc.render.fps_base
    rest={q.name:np.array(arm.matrix_world.to_3x3()@q.matrix_local.to_3x3()) for q in arm.data.bones}; head={q.name:np.array(arm.matrix_world@q.head_local) for q in arm.data.bones}
    for t in arm.animation_data.nla_tracks: t.mute=True
    A={}
    for ours,theirs in MAP:      # our person put into their T pose
        A[ours]=np.eye(3)
        if ours in CHILD: d0=T[ix[CHILD[ours]]]-T[ix[ours]]; s=theirs[-2:]; d1=C@(head[SCH[theirs[:-2]]+s]-head[theirs]); A[ours]=between(d0,d1)
    for l,src,dst in WANT:
        if l!=lib: continue
        act=bpy.data.actions.get(src)
        if not act: print('missing',src); continue
        arm.animation_data.action=act
        try: arm.animation_data.action_slot=act.slots[0]
        except Exception as e: print(e)
        f0,f1=act.frame_range; n=max(2,int(round((f1-f0)/fps*FPS))+1); hips=[];rots=[];feet=[]
        for k in range(n):
            f=f0+(f1-f0)*k/(n-1); sc.frame_set(int(f),subframe=f-int(f)); pb=arm.pose.bones; M=arm.matrix_world; WW=list(W); done={}
            hp=C@np.array(M@pb['pelvis'].head); hips.append(hp*IDLE/.917); feet.append([C@np.array(M@pb[q].head) for q in('ball_l','ball_r')]); world={}
            for ours,theirs in MAP: R=np.array((M@pb[theirs].matrix).to_3x3()); R=R/np.linalg.norm(R,axis=0); D=C@(R@rest[theirs].T)@C.T; world[ix[ours]]=D@A[ours]@W[ix[ours]]
            cur=[None]*nb; row=[]
            for i in range(nb): pr=np.eye(3) if PA[i]==255 else cur[PA[i]]; cur[i]=world[i] if i in world else pr@RO[i]
            for ours,_ in MAP: i=ix[ours]; row.append(mq((np.eye(3) if PA[i]==255 else cur[PA[i]]).T@cur[i]))
            rots.append(row)
        rots=np.array(rots); 
        for k in range(1,n): s=np.sign((rots[k]*rots[k-1]).sum(1)); s[s==0]=1; rots[k]*=s[:,None]
        feet=np.array(feet); v=np.diff(feet[:,:,2],axis=0)*FPS; low=feet[:-1,:,1]<feet[:,:,1].min()+.035; sp=-np.median(v[low]) if low.any() else 0; length=(n-1)/FPS
        clips.append((dst,n,FPS,np.array(hips),rots)); print('%-10s %3d pictures %.2f s, ground speed %.2f m/s, hip %.2f..%.2f'%(dst,n,length,sp,np.array(hips)[:,1].min(),np.array(hips)[:,1].max()))
with open(OUT+'/sd_moves.bytes','wb') as f:
    w=lambda s:f.write(bytes([len(s)])+s.encode()); w('RWM1'); f.write(bytes([len(clips)]))
    for name,n,fps,h,r in clips:
        w(name); f.write(struct.pack('<HfB',n,fps,len(MAP))); [w(a) for a,_ in MAP]
        for k in range(n): f.write(struct.pack('<3f',*h[k])); f.write((np.clip(r[k],-1,1)*32767).round().astype('<i2').tobytes())
print('wrote',OUT+'/sd_moves.bytes')
