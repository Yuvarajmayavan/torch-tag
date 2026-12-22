import OpenEXR,numpy as np,sys,cv2
def load(p):
    f=OpenEXR.File(p); ch=f.parts[0].channels if hasattr(f,'parts') else f.channels(); out={}
    for q in f.parts:
        for n,c in q.channels.items(): out[n]=np.asarray(c.pixels)
    return out
def film(x):                            # filmic curve per channel with a little cross-talk, like a photo
    x=np.maximum(0,x@np.array([[.92,.04,.04],[.05,.90,.05],[.03,.06,.91]],np.float32).T); a,b,c,d,e=2.51,.03,2.43,.59,.14; return np.clip(x*(a*x+b)/(x*(c*x+d)+e),0,1)
def grade(rgb,ex=1.0,bloom=.09,warm=1):
    x=rgb.astype(np.float32)*ex; h,w=x.shape[:2]; hi=np.maximum(0,x-.9); hi=np.minimum(hi,6); g=np.zeros_like(x)
    for s,k in ((h/90,.5),(h/30,.3),(h/10,.2)):
        q=cv2.resize(hi,(w//4,h//4),interpolation=cv2.INTER_AREA); q=cv2.GaussianBlur(q,(0,0),max(.6,s/4)); g+=cv2.resize(q,(w,h),interpolation=cv2.INTER_LINEAR)*k
    x=x+g*bloom*6; y=film(x)**(1/2.2); l=(y@np.array([.3,.59,.11],np.float32))[...,None]; y=l+(y-l)*1.1; sh=np.clip(1-l*2.4,0,1); y=y*(1-.0*sh)+sh*np.array([.006,.0,.016],np.float32); return np.clip(y,0,1)
if __name__=='__main__':
    c=load(sys.argv[1]); print({k:v.shape for k,v in c.items()}); k=[n for n in c if 'ombined' in n or n in('RGBA','RGB')][0] if any('ombined' in n for n in c) else None
    im=c[k][...,:3] if k else np.stack([c[n] for n in c if n.endswith('.R')][:1]+[c[n] for n in c if n.endswith('.G')][:1]+[c[n] for n in c if n.endswith('.B')][:1],2); y=grade(im,float(sys.argv[3]) if len(sys.argv)>3 else 1); cv2.imwrite(sys.argv[2],(y[...,::-1]*255+.5).astype(np.uint8),[cv2.IMWRITE_JPEG_QUALITY,93]); print(im.mean((0,1)))
