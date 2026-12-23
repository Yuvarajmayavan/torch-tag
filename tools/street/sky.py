# The evening sky (Poly Haven "belfast_sunset_puresky", CC0) made darker and more colourful: python3 sky.py <puresky.jpg> <out folder>
#   sky.jpg      for the game: across = compass (0 north, 90 east), up = 0..90 degrees
#   sky_env.hdr  for the lamps' computer: all round, with a dark ground
import sys,numpy as np,cv2
src,out=sys.argv[1:3]; GLOW=float(sys.argv[3]) if len(sys.argv)>3 else 78      # where the last red of the sun stands
a=cv2.imread(src); a=cv2.resize(a,(4096,2048),interpolation=cv2.INTER_AREA)[:1024]; g=a.astype(np.float32)/255; g=g[...,::-1]**2.2
col=cv2.GaussianBlur(g.mean(2),(0,0),20)[930:1010].mean(0); sun=int(np.argmax(col)); g=np.roll(g,int(GLOW/360*4096)-sun,1); H,W=g.shape[:2]
el=(H-.5-np.arange(H,dtype=np.float32))/H*90; ya=(np.arange(W,dtype=np.float32)+.5)/W*360; da=np.abs((ya-GLOW+180)%360-180)
l=g@np.float32([.25,.6,.15]); l/=np.percentile(l,60); l=l[...,None]; c=g/np.maximum(1e-4,g.mean(2,keepdims=True)); c=np.maximum(0,1+(c-1)*1.9)          # colours stronger
up=np.interp(el,[0,8,25,60,90],[1.25,.95,.62,.40,.32])[:,None,None]; q=c*l**1.45*up
tint=np.stack([np.interp(el,[0,10,35,90],v) for v in((1.20,.98,.62,.42),(.74,.66,.62,.56),(.72,.92,1.12,1.20))],1)[:,None,:]; q=q*tint
fire=np.exp(-(da/46)**2)[None,:]*np.exp(-el/9)[:,None]+.42*np.exp(-(da/115)**2)[None,:]*np.exp(-el/14)[:,None]; q=q+fire[...,None]*np.float32([1.05,.36,.14])*.62*(.45+.55*np.minimum(1.6,l))
q*=.30; q=q.astype(np.float32)
y=np.clip((np.minimum(q[...,0],q[...,1])-q[...,2])/np.maximum(1e-4,q.max(2)),0,1); w=q.copy(); w[...,1]*=1-.66*y**.7; w[...,2]+=.10*y*w[...,0]; m=w.max(2,keepdims=True); w*=np.where(m>.5,.5+.5*(1-np.exp(-(m-.5)/.5)),m)/np.maximum(1e-4,m); s=np.clip(w,0,1)**(1/2.2)      # what we see: yellow turns to orange
cv2.imwrite(out+'/sky.jpg',(s[...,::-1]*255).astype(np.uint8),[cv2.IMWRITE_JPEG_QUALITY,93])
e=cv2.resize(q,(1024,256),interpolation=cv2.INTER_AREA); e=np.roll(e,256,1); G=np.zeros((256,1024,3),np.float32); G[:]=e[-6:].mean((0,1))*np.linspace(.35,.06,256)[:,None,None]; cv2.imwrite(out+'/sky_env.hdr',np.concatenate([e,G])[...,::-1])
print('mean light of the sky',q.mean((0,1)))
