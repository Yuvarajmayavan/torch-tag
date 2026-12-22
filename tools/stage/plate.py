import sys; sys.path.insert(0,'/tmp/rb'); from grade import *; import struct,os
f=load('/tmp/rb/lobby_f.exr'); C='ViewLayer.Combined'; Z='ViewLayer.Depth.Z'; im=f[C][...,:3].astype(np.float32).copy(); z=f[Z].astype(np.float32).copy(); H,W=z.shape
def patch(p,x0,y0,x1,y1,fe=10):
    r=load(p); a=r[C][...,:3].astype(np.float32); X0,Y0,X1,Y1=int(x0*W)+3,int(y0*H)+3,int(x1*W)-3,int(y1*H)-3; m=np.zeros((H,W),np.float32); m[Y0+fe:Y1-fe,X0+fe:X1-fe]=1; m=cv2.GaussianBlur(m,(0,0),fe/2.5); m[:Y0]=0;m[Y1:]=0;m[:,:X0]=0;m[:,X1:]=0
    global im,z; im=im*(1-m[...,None])+a*m[...,None]; k=m>.5; z[k]=r[Z][k]
patch('/tmp/rb/lobby_r1.exr',.115,.44,.33,.70); patch('/tmp/rb/lobby_r2.exr',.54,.38,.72,.60)
# the sun's path on the water: bright, but not a white block
l=im@np.array([.3,.59,.11],np.float32); yy,xx=np.mgrid[0:H,0:W]; sea=(z>38)&(z<20000)&(yy>.40*H)&(l>.9); t=.9+.30*np.log(np.maximum(l,.9)/.9); warm=np.array([1.42,.80,.34],np.float32); im=np.where(sea[...,None],warm*t[...,None],im)
# a little warm haze far away
far=np.clip((z-40)/700,0,1)**.7; im=im*(1-far[...,None]*.35)+np.array([1.0,.42,.20],np.float32)*far[...,None]*.35*(z<5000)[...,None]
y=grade(im,1.05); o=(y*255+.5).astype(np.uint8); os.makedirs('/home/claude/rw/unity/Assets/Resources/Stage',exist_ok=True); R='/home/claude/rw/unity/Assets/Resources/Stage/'
cv2.imwrite('/tmp/lob.png',o[...,::-1]); cv2.imwrite(R+'home_c.jpg',cv2.resize(o,(2048,1024),interpolation=cv2.INTER_AREA)[...,::-1],[cv2.IMWRITE_JPEG_QUALITY,94,cv2.IMWRITE_JPEG_CHROMA_QUALITY,95])
# the same picture out of focus, as a lens would do it (round spots of light): home_m a little, home_b a lot
def lens(r,w,h,name):
    k=2; a=cv2.resize(np.minimum(im,14),(W//k,H//k),interpolation=cv2.INTER_AREA); R=r*W/k; n=int(R)+2; yy,xx=np.mgrid[-n:n+1,-n:n+1]; d=np.hypot(xx,yy); disc=np.clip(R+.5-d,0,1)*(.82+.18*np.clip(d/R,0,1)**3); disc=(disc/disc.sum()).astype(np.float32)
    b=cv2.filter2D(a,-1,disc,borderType=cv2.BORDER_REPLICATE); b=cv2.GaussianBlur(b,(0,0),max(.6,R*.10)); g=(grade(b,1.05)*255+.5).astype(np.uint8); cv2.imwrite(R_+name,cv2.resize(g,(w,h),interpolation=cv2.INTER_AREA)[...,::-1],[cv2.IMWRITE_JPEG_QUALITY,95,cv2.IMWRITE_JPEG_CHROMA_QUALITY,95])
R_=R; lens(.0052,1024,512,'home_m.jpg'); lens(.0165,512,256,'home_b.jpg')
gw,gh=224,96; zz=np.minimum(z,60); q=np.zeros((gh,gw),np.uint16)
for j in range(gh):
    for i in range(gw):
        x=min(W-1,round(i/(gw-1)*(W-1))); yy=min(H-1,round(j/(gh-1)*(H-1))); w=zz[max(0,yy-3):yy+4,max(0,x-3):x+4]; q[j,i]=int(np.median(w)*1000)
# what moves in the picture: palms in the wind (more at the tips, nothing near the door frame), and the neon signs with their glow
out=(z>12)&(np.arange(H)[:,None]<.60*H); palm=((z>12)&(z<34)&(np.arange(H)[:,None]<.41*H)&out).astype(np.uint8); palm=cv2.dilate(palm,np.ones((15,15),np.uint8)); hgt=np.clip((.47*H-np.arange(H))/(.27*H),0,1)[:,None]**1.3
ed=cv2.distanceTransform(out.astype(np.uint8),cv2.DIST_L2,5); sway=cv2.GaussianBlur(palm.astype(np.float32),(0,0),14)*hgt*np.clip(ed/26-.15,0,1)
hsv=cv2.cvtColor(o[...,::-1].copy(),cv2.COLOR_BGR2HSV); X=np.arange(W)[None,:]/W; Yy=np.arange(H)[:,None]/H; neon=((X<.13)&(Yy>.08)&(Yy<.36)&(o.max(2)>215)).astype(np.float32); core=cv2.GaussianBlur(neon,(0,0),7); glow=cv2.GaussianBlur(neon,(0,0),70); neon=np.clip(np.maximum(core*1.6,glow/max(1e-6,glow.max())*.75),0,1)
gs=lambda a: (np.clip(cv2.resize(a,(gw,gh),interpolation=cv2.INTER_AREA),0,1)*255+.5).astype(np.uint8)
cv2.imwrite('/tmp/moves.png',np.hstack([(cv2.resize(sway,(1000,417))*255).astype(np.uint8),(cv2.resize(neon.astype(np.float32),(1000,417))*255).astype(np.uint8)]))
import math; open(R+'home_d.bytes','wb').write(struct.pack('<HHff',gw,gh,math.tan(math.radians(37/2)),2.4)+q.tobytes()+gs(sway).tobytes()+gs(neon).tobytes()); print(q.min(),q.max(),os.listdir(R))
