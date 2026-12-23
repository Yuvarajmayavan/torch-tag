# Turns the two rendered lights of a film set into the game's files:  python3 pack.py <set> <folder with set_a.exr, set_b.exr> [exposure a] [exposure b]
#   <set>_a.jpg _a1 _a2   light a: sharp, soft, very soft (as a lens would blur it)      <set>_b...  light b
#   <set>_d.bytes         the set's depth and where its camera stood
import sys,os,struct,math,numpy as np,cv2
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); from grade import load
CAM={'garage':((0,1.22,-4.2),(0,1.02,0),37),'six':((0,1.22,-4.2),(0,1.02,0),37),'sixb':((.42,1.42,2.35),(.02,1.12,-1.6),44),'van':((0,1.30,-3.35),(0,1.10,0),37),'speaker':((0,.235,-.80),(-.035,.088,0),24),'speakerb':((-.080,.170,-.405),(-.060,.106,0),24),'dawn':((0,1.22,-4.2),(0,1.44,0),37)}
R=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../unity/Assets/Resources/Stage/')
def enc(x): x=np.maximum(0,x); return (x/(x+.5))**(1/2.2)          # keeps the dark and the very bright; the shader turns it back
def lens(im,r):
    H,W=im.shape[:2]; R_=r*W; n=int(R_)+2; yy,xx=np.mgrid[-n:n+1,-n:n+1]; d=np.hypot(xx,yy); k=np.clip(R_+.5-d,0,1)*(.80+.20*np.clip(d/R_,0,1)**3); k=(k/k.sum()).astype(np.float32); b=cv2.filter2D(np.minimum(im,24),-1,k,borderType=cv2.BORDER_REPLICATE); return cv2.GaussianBlur(b,(0,0),max(.6,R_*.10))
def bloom(x,k=.05): h,w=x.shape[:2]; hi=np.minimum(np.maximum(0,x-1.0),10); q=cv2.resize(hi,(w//4,h//4),interpolation=cv2.INTER_AREA); g=sum(cv2.resize(cv2.GaussianBlur(q,(0,0),s),(w,h))*f for s,f in ((h/360,.5),(h/120,.3),(h/40,.2))); return x+g*k*6
def rays(b,cx,cy,k):            # light that hangs in the air in front of the open door
    h,w=b.shape[:2]; q=cv2.resize(np.minimum(np.maximum(0,b-.6),4),(w//4,h//4),interpolation=cv2.INTER_AREA); acc=np.zeros_like(q); n=36
    for i in range(n): s=1+i*.030; M=np.array([[s,0,(1-s)*cx*w/4],[0,s,(1-s)*cy*h/4]],np.float32); acc+=cv2.warpAffine(q,M,(w//4,h//4))*(1-i/n)**1.6
    return b+cv2.resize(cv2.GaussianBlur(acc/n,(0,0),3),(w,h))*k
def main(n,d,ea=1,eb=1):
    C='ViewLayer.Combined'; Z='ViewLayer.Depth.Z'; fa=load(f'{d}/{n}_a.exr'); fb=load(f'{d}/{n}_b.exr'); a=fa[C][...,:3].astype(np.float32)*ea; b=fb[C][...,:3].astype(np.float32)*eb; z=fa[Z].astype(np.float32); H,W=z.shape
    if n=='six': b=rays(b,.533,.46,.55); z=pane(z)
    a=bloom(a); b=bloom(b); J=[cv2.IMWRITE_JPEG_QUALITY,93,cv2.IMWRITE_JPEG_CHROMA_QUALITY,95]
    def save(im,name,w): h=round(w*H/W); q=cv2.resize(im,(w,h),interpolation=cv2.INTER_AREA) if w!=W else im; cv2.imwrite(R+name,(enc(q)*255+.5).astype(np.uint8)[...,::-1],J)
    for k,im in (('a',a),('b',b)):
        half=cv2.resize(im,(W//2,H//2),interpolation=cv2.INTER_AREA); save(im,f'{n}_{k}.jpg',W); save(lens(half,.0060),f'{n}_{k}1.jpg',800); save(lens(half,.0200),f'{n}_{k}2.jpg',400)
    gw,gh=336,144; q=depth(z,gw,gh)
    e,l,f=CAM[n]; open(R+n+'_d.bytes','wb').write(struct.pack('<HHHff6f',0xFFFF,gw,gh,math.tan(math.radians(f/2)),W/H,*e,*l)+q.tobytes()); print(n,W,H,'depth',q.min()/1000,q.max()/1000,'mean',a.mean(),b.mean(),{f:os.path.getsize(R+f)//1024 for f in sorted(os.listdir(R)) if f.startswith(n+'_')}); return a,b
def pane(z):                    # the barred window of the old house: what is outside lies on the wall's own plane, so the bars stay straight
    H,W=z.shape; k=W/1600; yy,xx=np.mgrid[0:H,0:W].astype(np.float32); on=((xx<300*k)&(yy>400*k)&(yy<600*k))|((xx>262*k)&(xx<300*k)&(yy<200*k)); c,*_=np.linalg.lstsq(np.stack([np.ones(on.sum()),xx[on],yy[on]],1),1/z[on],rcond=None); f=c[0]+c[1]*xx+c[2]*yy; print('wall fits to',np.abs(1/f[on]-z[on]).max())
    m=np.zeros((H,W),np.uint8); cv2.fillPoly(m,[(np.array([[0,0],[36,0],[236,72],[242,346],[0,374]])*k).astype(np.int32)],1); return np.where(m>0,1/f,z).astype(np.float32)
def depth(z,gw,gh):              # a picture cannot tear: where the near ends in front of the far, the far bends towards it instead of ripping
    H,W=z.shape; zz=np.minimum(z,60); d=np.zeros((gh,gw),np.float32)
    for j in range(gh):
        for i in range(gw): x=min(W-1,round(i/(gw-1)*(W-1))); y=min(H-1,round(j/(gh-1)*(H-1))); d[j,i]=1/np.median(zz[max(0,y-2):y+3,max(0,x-2):x+3])
    k=np.ones((3,3),np.uint8); up=cv2.dilate(d,k); r=up/cv2.erode(d,k); m=np.clip((r-1.12)/.18,0,1); m=np.clip(cv2.GaussianBlur(cv2.dilate(m,k),(0,0),1.0)*1.3,0,1); s=cv2.GaussianBlur(up,(0,0),1.15); return np.round(1000/(d*(1-m)+s*m)).astype(np.uint16)
def look(a,b,ka,kb,ex=1):       # what the shader shows
    c=(a*np.array(ka,np.float32)+b*np.array(kb,np.float32))*ex; c=c@np.array([[.92,.04,.04],[.05,.90,.05],[.03,.06,.91]],np.float32); c=np.clip(c*(2.51*c+.03)/(c*(2.43*c+.59)+.14),0,1)**(1/2.2); l=(c@np.array([.3,.59,.11],np.float32))[...,None]; return (np.clip(l+(c-l)*1.1,0,1)*255).astype(np.uint8)[...,::-1]
if __name__=='__main__': main(sys.argv[1],sys.argv[2],*[float(x) for x in sys.argv[3:5]])
