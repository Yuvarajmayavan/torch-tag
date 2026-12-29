# The small map in the corner: floor kinds (tools/doors/MapPic.cs) -> Resources/Street/map.png     python3 mappic.py map.raw out.png
import sys,numpy as np,cv2
HB=len(sys.argv)>3; NX,NZ=(888,516) if HB else (648,378); a=np.fromfile(sys.argv[1],np.uint8).reshape(NZ,NX,2)[::-1]; K=2 if not HB else 1.5; W,H=int(NX*K),int(NZ*K)       # a third word: the harbour
def m(q): b=cv2.resize(cv2.GaussianBlur(q.astype(np.float32),(0,0),.8),(W,H),interpolation=cv2.INTER_CUBIC); return np.clip((b-.5)*3.2+.5,0,1)[...,None]
low,up=a[...,0],a[...,1]; low=cv2.medianBlur(low,3); up=cv2.medianBlur(up,3); c=np.zeros((H,W,3),np.float32); c[:]=(17,20,31); c=c[...,::-1]
def lay(mask,rgb,k=1): global c; c=c*(1-mask*k)+np.float32(rgb[::-1])*mask*k
lay(m(low>0),(92,102,124)); lay(m(low==1),(74,83,104)); 
if HB:       # the sea, and the boats on it
    k=int((21-13.0)*12*K); s0=np.zeros((H,W,1),np.float32); s0[:k]=1; lay(s0,(34,70,92)); lay(m(low>0),(92,102,124)); lay(m(low==1),(74,83,104)); lay(m(low==6),(150,120,84))
lay(m(low==3),(126,96,74)); r=m(low>0)
edge=np.abs(cv2.Laplacian(cv2.GaussianBlur(r[...,0],(0,0),1.0),cv2.CV_32F))[...,None]; c+=np.clip(edge*9,0,1)*46
t=m(up==4); lay(t,(150,136,104),.80); te=np.abs(cv2.Laplacian(cv2.GaussianBlur(t,(0,0),1.1),cv2.CV_32F))[...,None]; c+=np.clip(te*9,0,1)*60
s=m(up==5)[...,0]; x=(np.arange(W)//4%2)[None,:]; c=c*(1-(s*.95)[...,None])+np.float32((190,176,140)[::-1])*(s*(.45+.5*x))[...,None]
# the middle line of the road
if HB: cv2.imwrite(sys.argv[2],np.clip(c,0,255).astype(np.uint8)); print(c.shape); sys.exit()
z=lambda v:int((1.25+15.75-v)*12*K); y=z(0)
for i in range(30): x0=int((27-19+i*1.35)*12*K); c[y-1:y+2,x0:x0+16]=c[y-1:y+2,x0:x0+16]*.55+np.float32((190,184,160))*.45 if x0<int((27+19)*12*K) else c[y-1:y+2,x0:x0+16]
cv2.imwrite(sys.argv[2],np.clip(c,0,255).astype(np.uint8)); print(c.shape)
