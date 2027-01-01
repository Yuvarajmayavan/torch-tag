# Real recorded steps for our people: walking, running and creeping forwards, backwards and sideways, one round of each, without a seam.
#   python3 steps.py <folder with the .bvh files of 100STYLE> <Fighters folder of the game>     -> sd_steps.bytes
# Recordings: 100STYLE by Ian Mason, Sebastian Starke and Taku Komura (CC BY 4.0), https://zenodo.org/records/8127870, and for the fast runs
# the CMU Graphics Lab Motion Capture Database (free for every use), http://mocap.cs.cmu.edu, BVH files by Bruce Hahne
import sys,os,re,struct,math
import numpy as np
SRC,OUT=sys.argv[1:3]; N=32       # pictures of one round
# our name, files to choose from, which way he goes (degrees to the right of where he looks), how fast it should be (m/s)
WANT=[('wF','Neutral_FW Proud_FW',0,1.2),('wB','Neutral_BW Rushed_BW',180,1.1),('wR','Neutral_SW Rushed_SW',90,1.0),('wL','Neutral_SW Rushed_SW',-90,1.0),
      ('rF','127_06 128_02 16_46',0,4.6),('rB','Rushed_BR BigSteps_BR',180,2),('rR','Rushed_SR BigSteps_SR Elated_SR',90,2),('rL','Rushed_SR BigSteps_SR Elated_SR',-90,2),
      ('cF','Crouched_FR',0,1.5),('cB','Crouched_BR',180,1.2),('cR','Crouched_SR',90,1.4),('cL','Crouched_SR',-90,1.4)]
MAP=[('Pelvis','Hips'),('Spine','Chest'),('Spine1','Chest2'),('Spine2','Chest4'),('Neck','Neck'),('Head','Head')]+[(S+a,L+b) for S,L in(('L','Left'),('R','Right')) for a,b in(('Clavicle','Collar'),('UpperArm','Shoulder'),('Forearm','Elbow'),('Hand','Wrist'),('Thigh','Hip'),('Calf','Knee'),('Foot','Ankle'),('Toe0','Toe'))]
CHILD={'LThigh':'LCalf','LCalf':'LFoot','RThigh':'RCalf','RCalf':'RFoot','LUpperArm':'LForearm','LForearm':'LHand','RUpperArm':'RForearm','RForearm':'RHand'}
C=np.diag([-1.,1,1])
def qm(q): x,y,z,w=np.array(q)/np.linalg.norm(q); return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
def mq(m):      # many at once
    m=np.asarray(m); K=np.zeros(m.shape[:-2]+(4,4)); a=lambda i,j:m[...,i,j]
    K[...,0,0]=a(0,0)-a(1,1)-a(2,2); K[...,1,1]=a(1,1)-a(0,0)-a(2,2); K[...,2,2]=a(2,2)-a(0,0)-a(1,1); K[...,3,3]=a(0,0)+a(1,1)+a(2,2)
    K[...,0,1]=K[...,1,0]=a(1,0)+a(0,1); K[...,0,2]=K[...,2,0]=a(2,0)+a(0,2); K[...,1,2]=K[...,2,1]=a(2,1)+a(1,2)
    K[...,0,3]=K[...,3,0]=a(2,1)-a(1,2); K[...,1,3]=K[...,3,1]=a(0,2)-a(2,0); K[...,2,3]=K[...,3,2]=a(1,0)-a(0,1)
    w,v=np.linalg.eigh(K); return v[...,:,-1]
def between(a,b):
    a=a/np.linalg.norm(a); b=b/np.linalg.norm(b); v=np.cross(a,b); c=np.dot(a,b); K=np.array([[0,-v[2],v[1]],[v[2],0,-v[0]],[-v[1],v[0],0]]); return np.eye(3)+K+K@K/(1+c)
def ax(a,i):
    a=np.radians(a); c,s=np.cos(a),np.sin(a); o=np.zeros(a.shape+(3,3)); j,k=(i+1)%3,(i+2)%3; o[...,i,i]=1; o[...,j,j]=c; o[...,k,k]=c; o[...,j,k]=-s; o[...,k,j]=s; return o
def slerp(a,b,t):
    d=(a*b).sum(-1,keepdims=True); b=np.where(d<0,-b,b); d=np.clip(np.abs(d),0,1); th=np.arccos(d); s=np.sin(th); near=s<1e-4; s=np.where(near,1,s); wa=np.where(near,1-t,np.sin((1-t)*th)/s); wb=np.where(near,t,np.sin(t*th)/s); q=a*wa+b*wb; return q/np.linalg.norm(q,axis=-1,keepdims=True)
def bvh(path):
    L=open(path).read().split('\n'); name=[];par=[];off=[];ch=[];st=[];i=0
    while not L[i].startswith('MOTION'):
        w=L[i].split(); i+=1
        if not w: continue
        if w[0] in('ROOT','JOINT'): name.append(w[1]); par.append(st[-1] if st else -1); off.append(None); ch.append([]); cur=len(name)-1
        elif w[0]=='End': cur=-9
        elif w[0]=='{': st.append(cur)
        elif w[0]=='}': st.pop()
        elif w[0]=='OFFSET' and st[-1]>=0: off[st[-1]]=np.array([float(x) for x in w[1:4]])
        elif w[0]=='CHANNELS': ch[st[-1]]=w[2:]
    n=int(L[i+1].split()[1]); dt=float(L[i+2].split()[2]); M=np.array([np.fromstring(x,sep=' ') for x in L[i+3:i+3+n]]); return name,par,np.array(off),ch,M,dt
def fk(path):
    name,par,off,ch,M,dt=bvh(path); R=[];P=[];c=0
    for j in range(len(name)):
        p=np.tile(off[j],(len(M),1)); r=np.tile(np.eye(3),(len(M),1,1))
        for k in ch[j]:
            v=M[:,c]; c+=1
            if k.endswith('position'): p=p.copy(); p[:,'XYZ'.index(k[0])]=v
            else: r=r@ax(v,'XYZ'.index(k[0]))
        if par[j]>=0: P.append(P[par[j]]+np.einsum('nij,nj->ni',R[par[j]],p)); R.append(R[par[j]]@r)
        else: P.append(p); R.append(r)
    T=[]
    for j in range(len(name)): T.append(off[j]*(0 if par[j]<0 else 1)+(T[par[j]] if par[j]>=0 else 0))
    jn={n:i for i,n in enumerate(name)}; k=.01
    if 'LHipJoint' in jn:        # the other library (CMU): its own names and measure
        k=.056444; q={'Chest':'LowerBack','Chest2':'Spine','Chest4':'Spine1','Neck':'Neck1'}
        for S in('Left','Right'): q.update({S+'Collar':S+'Shoulder',S+'Shoulder':S+'Arm',S+'Elbow':S+'ForeArm',S+'Wrist':S+'Hand',S+'Hip':S+'UpLeg',S+'Knee':S+'Leg',S+'Ankle':S+'Foot',S+'Toe':S+'ToeBase'})
        jn={**jn,**{a:jn[b] for a,b in q.items()}}; R=[r[1:] for r in R]; P=[p[1:] for p in P]      # its first picture is only the T pose
    return jn,np.array(R),np.array(P)*k,np.array(T)*k,dt
# our skeleton
b=open(OUT+'/ft_arjun.bytes','rb').read(); o=0
def st():
    global o
    n=b[o]; s=b[o+1:o+1+n].decode(); o+=1+n; return s
assert st()=='RWF1'; nb=b[o]; o+=1; NM=[];PA=[];PO=[];RO=[]
for i in range(nb): NM.append(st()); PA.append(b[o]); o+=1; v=struct.unpack_from('<7f',b,o); o+=28; PO.append(np.array(v[:3])); RO.append(qm(v[3:]))
W=[];T=[]
for i in range(nb): R=RO[i] if PA[i]==255 else W[PA[i]]@RO[i]; t=PO[i] if PA[i]==255 else W[PA[i]]@PO[i]+T[PA[i]]; W.append(R); T.append(t)
ix={n:i for i,n in enumerate(NM)}; LEG=T[ix['Pelvis']][1]-T[ix['LFoot']][1]
# the old moves measure hips in their own unit (the game multiplies by it)
m=open(OUT+'/ft_moves.bytes','rb').read(); p=1+m[0]; cnt=m[p]; p+=1; IDLE=None
for k in range(cnt):
    n=m[p]; name=m[p+1:p+1+n].decode(); p+=1+n; fr,fps,nbk=struct.unpack_from('<HfB',m,p); p+=7
    for i in range(nbk): p+=1+m[p]
    if name=='idle': IDLE=struct.unpack_from('<3f',m,p)[1]
    p+=fr*(12+nbk*8)
UNIT=T[ix['Pelvis']][1]/IDLE
def smooth(x,s):
    k=np.exp(-.5*(np.arange(-3*s,3*s+1)/s)**2); k/=k.sum(); p=np.concatenate([np.repeat(x[:1],3*s,0),x,np.repeat(x[-1:],3*s,0)]); return np.stack([np.convolve(p[:,i],k,'valid') for i in range(x.shape[1])],1)
if __name__=='__main__':
    clips=[]; keep={}
    for dst,srcs,way,aim in WANT:
      best=None; mir=way<0; way=abs(way)        # to the left: the steps to the right in a mirror, so both sides are equally good
      for src in srcs.split():
        if src not in keep: keep[src]=fk(f'{SRC}/{src}.bvh')
        jn,R,P,T0,dt=keep[src]; fps=int(round(1/dt)); hip=P[jn['Hips']]; n=len(hip); size=LEG/(T0[jn['Hips']][1]-T0[jn['LeftAnkle']][1]) if 1 else 1
        # where the body looks (slowly changing), and how he moves in that frame
        side=P[jn['LeftHip']]-P[jn['RightHip']]; sh=P[jn['LeftShoulder']]-P[jn['RightShoulder']]; s=(side/np.linalg.norm(side,axis=1)[:,None]+sh/np.linalg.norm(sh,axis=1)[:,None]); fw=np.cross(s,[0,1,0]); fw=smooth(fw[:,[0,2]],fps//3); yaw=np.unwrap(np.arctan2(fw[:,0],fw[:,1]))
        v=np.gradient(smooth(hip[:,[0,2]],fps//4),axis=0)*fps; c,s_=np.cos(yaw),np.sin(yaw); vf=v[:,0]*s_+v[:,1]*c; vl=v[:,0]*c-v[:,1]*s_; goes=np.degrees(np.arctan2(-vl,vf)); sp=np.hypot(vf,vl)       # + is to his right
        # rounds: from one landing of the left foot to the next
        f=P[jn['RightAnkle' if mir else 'LeftAnkle']]; tv=np.linalg.norm(np.gradient(f,axis=0)*fps,axis=1); down=(tv<max(.35,.22*np.median(sp)))&(f[:,1]<np.percentile(f[:,1],35)+.03); land=[i for i in range(2,n) if down[i] and not down[i-1] and not down[max(0,i-5):i].any()]
        feat=np.concatenate([(P[k]-hip) for k in range(len(P))],1); d=np.abs((goes-way+180)%360-180); ty=np.median([y-x for x,y in zip(land,land[1:])]) if len(land)>3 else 40
        for x,y in zip(land,land[1:]):
            edge=.05*fps if n<4*fps else fps
            if x<edge or y>n-edge or y-x<.5*fps or y-x>1.8*fps: continue
            if d[x:y].max()>28 or d[x:y].mean()>11 or abs(yaw[y]-yaw[x])>math.radians(5) or sp[x:y].std()>.3*sp[x:y].mean(): continue
            cost=np.linalg.norm(feat[y]-feat[x])+3*abs(yaw[y]-yaw[x])+.5*sp[x:y].std()+.02*d[x:y].mean()+.4*abs(y-x-ty)/fps+.9*max(0,aim-sp[x:y].mean())
            if best is None or cost<best[0]: best=(cost,x,y,src,yaw,down)
      if 1:
        if best is None: print(dst,'nothing found; directions',np.percentile(goes,[5,25,50,75,95]).round(),'speed',np.median(sp).round(2),'landings',len(land)); continue
        cost,x,y,src,yaw,down=best; jn,R,P,T0,dt=keep[src]; hip=P[jn['Hips']]; n=len(hip); m=y-x; t=np.arange(m+1)/m; speed=np.linalg.norm(hip[y,[0,2]]-hip[x,[0,2]])/(m/fps); yw=yaw[x]+(yaw[y]-yaw[x])*t; go=hip[x]+(hip[y]-hip[x])*t[:,None]
        H=np.stack([ax(np.degrees(-a),1) for a in yw]); world={}; ht=np.einsum('nij,nj->ni',H,(hip[x:y+1]-go)*[1,0,1]); ht[:,1]=hip[x:y+1,1]
        # the whole round once more: what is different at its end goes away little by little
        rot=[]; cur=[None]*nb; A={}
        for ours,theirs in MAP:
            A[ours]=np.eye(3)
            if ours in CHILD: j=MAP[[a for a,_ in MAP].index(CHILD[ours])][1]; A[ours]=between(T[ix[CHILD[ours]]]-T[ix[ours]],C@(T0[jn[j]]-T0[jn[theirs]]))
        for ours,theirs in MAP:
            if mir: theirs=theirs.replace('Left','?').replace('Right','Left').replace('?','Right'); D=H@R[jn[theirs]][x:y+1]
            else: D=C@(H@R[jn[theirs]][x:y+1])@C
            world[ix[ours]]=D@A[ours]@W[ix[ours]]
        for i in range(nb): pr=np.tile(np.eye(3),(m+1,1,1)) if PA[i]==255 else cur[PA[i]]; cur[i]=world[i] if i in world else pr@RO[i]
        for ours,_ in MAP: i=ix[ours]; q=mq((np.tile(np.eye(3),(m+1,1,1)) if PA[i]==255 else cur[PA[i]]).transpose(0,2,1)@cur[i]); rot.append(q)
        rot=np.array(rot)                     # bones, pictures, 4
        for k in range(1,m+1): s=np.sign((rot[:,k]*rot[:,k-1]).sum(-1)); s[s==0]=1; rot[:,k]*=s[:,None]
        mid=slerp(rot[:,0],rot[:,-1],.5)      # both ends meet in the middle
        def qmul(a,b): ax_,ay,az,aw=[a[...,i] for i in range(4)]; bx,by,bz,bw=[b[...,i] for i in range(4)]; return np.stack([aw*bx+ax_*bw+ay*bz-az*by,aw*by+ay*bw+az*bx-ax_*bz,aw*bz+az*bw+ax_*by-ay*bx,aw*bw-ax_*bx-ay*by-az*bz],-1)
        inv=lambda q:q*np.array([-1,-1,-1,1]); one=np.array([0,0,0,1.]); e0=qmul(inv(rot[:,0]),mid); e1=qmul(inv(rot[:,-1]),mid); out=np.zeros((len(MAP),N+1,4)); hh=np.zeros((N+1,3)); hm=(ht[0]+ht[-1])/2
        for k in range(N+1):
            u=k/N; z=u*m; i=min(int(z),m-1); q=slerp(rot[:,i],rot[:,i+1],z-i); w=max(0,1-u/.5); w=w*w*(3-2*w); w1=max(0,(u-.5)/.5); w1=w1*w1*(3-2*w1); q=qmul(q,slerp(np.tile(one,(len(MAP),1)),e0,w)); q=qmul(q,slerp(np.tile(one,(len(MAP),1)),e1,w1)); out[:,k]=q/np.linalg.norm(q,axis=-1,keepdims=True); h=ht[i]+(ht[i+1]-ht[i])*(z-i); hh[k]=h+(hm-ht[0])*w+(hm-ht[-1])*w1
        for k in range(1,N+1): s=np.sign((out[:,k]*out[:,k-1]).sum(-1)); s[s==0]=1; out[:,k]*=s[:,None]
        hh=(hh if mir else hh@C)*size/UNIT; hh[:,0]-=hh[:-1,0].mean(); hh[:,2]-=hh[:-1,2].mean()
        clips.append((dst,m/fps,speed*size/UNIT,-way if mir else way,hh,out.transpose(1,0,2))); print('%-3s %-12s round %.2f s, %.2f m/s, seam %.3f, hips %.2f..%.2f, pictures %d-%d of %d'%(dst,src,m/fps,speed*size,cost,hh[:,1].min(),hh[:,1].max(),x,y,n))
        if dst=='rF':      # the same run the other way round in time: running backwards fast. Its round begins where the left foot left the ground
            c=next(i for i in range(x+2,y) if not down[i]); k=int(round((c-x)/m*N)); o_=[(k-i)%N for i in range(N)]; o_.append(o_[0]); a=clips[-1]; clips.append(('rJ',a[1],a[2],180,a[4][o_],a[5][o_])); r=clips[-1][5]
            for i in range(1,N+1): s=np.sign((r[i]*r[i-1]).sum(-1)); s[s==0]=1; r[i]*=s[:,None]
    w=lambda s:f.write(bytes([len(s)])+s.encode())
    with open(OUT+'/sd_steps.bytes','wb') as f:
        w('RWS1'); f.write(bytes([len(clips),N+1,len(MAP)])); [w(a) for a,_ in MAP]
        for name,T1,sp,way,h,r in clips:
            w(name); f.write(struct.pack('<3f',T1,sp,way))
            for k in range(N+1): f.write(struct.pack('<3f',*h[k])); f.write((np.clip(r[k],-1,1)*32767).round().astype('<i2').tobytes())
    print('wrote',os.path.getsize(OUT+'/sd_steps.bytes'))
