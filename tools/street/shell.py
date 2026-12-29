# bullets.bytes: every surface that stops a bullet, exactly where the picture shows it.   python3 shell.py <out>     (after bake.py: it takes the faces that can be seen)
import sys,os,io,contextlib,subprocess,numpy as np
OUT=sys.argv[1]; ST=os.environ.get('ST','/tmp/st/')
with contextlib.redirect_stdout(io.StringIO()):
    import place,street; from place import M; ST=place.ST; place.library(); M.everything()
from kit import TILE
K=street.K; sel=np.load(ST+'baked.npz')['sel']; thin=np.zeros(len(K.f),bool)
for a,b in K.thin: thin[a:b]=True
MAT=['stone','metal','wood','cloth','dirt','glass']; BY=dict(iron=1,green=1,rust=1,wood=2,wood2=2,mud=4,sign0=1,sign1=1,sign2=1,sign3=1,cont=1,hull=2,deck=2,net=3,atlas5=1,atlas0=1,atlas1=1,atlas2=1,atlas3=1,atlas4=1)
S=[s for s in K.solid if s['f']&2 and s['k']=='box']; C=np.array([s['c'] for s in S]); H=np.array([s['h'] for s in S]); Q=np.array([s['r'] for s in S]).reshape(-1,3,3); SM=np.array([MAT.index(s['m']) if s['m'] in MAT else 0 for s in S])
tri=[]; mat=[]
for i in sel:
    if thin[i]: continue
    P,N,U,l,t,e,g,tag=K.f[i]; P=np.array(P,float); m=P.mean(0); q=np.abs(np.einsum('nij,nj->ni',Q,m-C))-H; d=np.linalg.norm(np.maximum(q,0),axis=1)+np.minimum(0,q.max(1))*.05; k=int(np.argmin(d)); a=SM[k] if d[k]<.12 else BY.get(TILE[l],0); a=BY[TILE[l]] if TILE[l] in('mud','wood','wood2','iron') else a
    for j in range(1,len(P)-1): tri.append(np.concatenate([P[0],P[j],P[j+1]])); mat.append(a)
tri=np.array(tri,np.float32); open(ST+'tris.raw','wb').write(np.int32(len(tri)).tobytes()+tri.tobytes()+np.array(mat,np.uint8).tobytes()); print(subprocess.run([ST+'shell',ST+'tris.raw',OUT],capture_output=True,text=True).stdout,end=''); print(os.path.getsize(OUT)//1024,'KB;',len(K.thin),'thin things;','materials',np.bincount(mat,minlength=6).tolist())
