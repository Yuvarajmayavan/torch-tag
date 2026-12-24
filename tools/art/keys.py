# The pictures on the play buttons of SEVEN DOORS: things from keys3d.py, people from the game's own moves (pose_*.png of the engine check), cut out,
# in bright steel with a light from above, a dark edge and a soft shadow. python3 keys.py things-folder poses-folder
import cv2,numpy as np,sys,os
T,PO=sys.argv[1:3]; N=512; OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../unity/Assets/Resources/Street/sd_keys.png')
def load(n): a=cv2.imread(f'{T}/{n}.png',-1).astype(np.float32)/255; return a[...,:3],a[...,3]
def fit(c,a,size,dx=0,dy=0,turn=0):
    y,x=np.where(a>.05); c=c[y.min():y.max()+1,x.min():x.max()+1]; a=a[y.min():y.max()+1,x.min():x.max()+1]; h,w=a.shape; k=size/max(h,w); M=cv2.getRotationMatrix2D((w/2,h/2),turn,k); M[:,2]+=(N/2-w/2+dx,N/2-h/2+dy); f=cv2.INTER_AREA if k<1 else cv2.INTER_CUBIC
    return cv2.warpAffine(c*a[...,None],M,(N,N),flags=cv2.INTER_LINEAR),cv2.warpAffine(a,M,(N,N),flags=cv2.INTER_LINEAR)
def over(d,s): (dc,da),(sc,sa)=d,s; return sc+dc*(1-sa[...,None]),sa+da*(1-sa)
def none(): return np.zeros((N,N,3),np.float32),np.zeros((N,N),np.float32)
def flat(m,top,low):      # a shape in a colour that goes from top to low
    g=np.linspace(0,1,N,dtype=np.float32)[:,None,None]; c=(np.array(top[::-1],np.float32)*(1-g)+np.array(low[::-1],np.float32)*g)*np.ones((N,N,1),np.float32); return c*m[...,None],m
def edge(l,w=13,shadow=True):
    c,a=l; k=cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*w+1,)*2); e=cv2.GaussianBlur(cv2.dilate(a,k),(0,0),1.6)*.88; b=none()
    if shadow: s=np.roll(cv2.GaussianBlur(e,(0,0),15),12,0)*.6; b=over(b,(np.zeros((N,N,3),np.float32),s))
    return over(over(b,(np.ones((N,N,3),np.float32)*np.array([.10,.06,.05],np.float32)*e[...,None],e)),l)
def line(pts,w): m=np.zeros((N*2,N*2),np.uint8); cv2.polylines(m,[np.int32(np.array(pts)*2)],False,255,int(w*2),cv2.LINE_AA); return cv2.resize(m,(N,N),interpolation=cv2.INTER_AREA).astype(np.float32)/255
def poly(pts): m=np.zeros((N*2,N*2),np.uint8); cv2.fillPoly(m,[np.int32(np.array(pts)*2)],255,cv2.LINE_AA); return cv2.resize(m,(N,N),interpolation=cv2.INTER_AREA).astype(np.float32)/255
def arc(r,a0,a1,w): t=np.radians(np.linspace(a0,a1,80)); return line(np.stack([N/2+r*np.cos(t),N/2+r*np.sin(t)],1),w)
def person(name,size,dx=0,dy=0,turn=0,low=0):
    p=cv2.imread(f'{PO}/pose_{name}.png').astype(np.float32)/255; p[:int(low*len(p))]=1; a=np.clip((1-p.min(2))*4-.25,0,1); a=cv2.morphologyEx(a,cv2.MORPH_CLOSE,np.ones((3,3))); g=cv2.cvtColor(p,cv2.COLOR_BGR2GRAY); lo,hi=np.percentile(g[a>.9],[4,96]); g=np.clip((g-lo)/(hi-lo+1e-6),0,1)
    c=np.stack([.80+.20*g,.76+.24*g,.72+.28*g],2)*(.70+.30*g[...,None]**.7); c=np.clip(c*1.06,0,1); return fit(c.astype(np.float32),a.astype(np.float32),size,dx,dy,turn)
WHITE=((1,1,1),(.80,.86,.95)); GOLD=((1,.88,.45),(1,.56,.16)); FIRE=((1,.86,.36),(1,.34,.08))
def fire():
    m=np.zeros((N,N),np.float32)
    for d in range(0,360,30):
        r=np.radians(d+8); u=np.array([np.cos(r),np.sin(r)]); q=np.array([-u[1],u[0]]); o=np.array([N/2,N/2]); L=246 if d%60==0 else 212; m=np.maximum(m,poly([o+u*150+q*13,o+u*L,o+u*150-q*13]))
    return over(edge(flat(m,*FIRE),7,False),edge(fit(*load('bullet'),392)))
def aim():
    l=edge(fit(*load('ring'),452)); dot=np.zeros((N,N),np.float32); y,x=np.mgrid[0:N,0:N]; d=np.hypot(x-N/2,y-N/2); dot=np.clip(24-d,0,1).astype(np.float32); gl=np.exp(-(d/52)**2).astype(np.float32)*.55; l=over(l,flat(gl,(1,.2,.1),(1,.2,.1))); return over(l,flat(dot,(1,.42,.30),(1,.12,.06)))
def reload_():
    a=arc(222,-62,62,26); b=arc(222,118,242,26); h=poly([(N/2+222*np.cos(np.radians(62))+58*np.cos(np.radians(t)),N/2+222*np.sin(np.radians(62))+58*np.sin(np.radians(t))) for t in (152,272,32)]); h2=np.rot90(h,2).copy(); return over(edge(flat(np.maximum.reduce([a,b,h,h2]),*GOLD),10),edge(fit(*load('mag'),352)))
def up(x,y,s): return np.maximum(poly([(x,y-s),(x+s*.95,y),(x-s*.95,y)]),line([(x,y-4),(x,y+s*.95)],s*.62))
def jump(): return over(edge(flat(np.maximum(up(428,150,66),0),*GOLD),9),edge(person('jump_b',440,-34,0)))
def crouch(): d=np.flipud(up(430,N-150,60)).copy(); return over(edge(flat(d,*GOLD),9),edge(person('crouch_b',392,-30,30)))
def stand(): return over(edge(flat(up(420,150,64),*GOLD),9),edge(person('stand_b',462,-40,0)))
def slide(): m=np.maximum.reduce([line([(28,y),(28+w,y)],20) for y,w in ((176,120),(236,84),(296,120))]); return over(edge(flat(m,*GOLD),8),edge(person('slide_b',410,34,24)))
def lie(): m=np.maximum.reduce([line([(x,y),(x+s,y),(x,y+s),(x+s,y+s)],s*.26) for x,y,s in ((236,196,70),(330,96,100))]); return over(edge(flat(m,(.86,.74,1),(.62,.42,1)),8),edge(person('lie_b',452,0,70,low=.5)))
sheet=np.zeros((512,1024,4),np.uint8)
for i,f in enumerate((fire,aim,jump,crouch,stand,slide,reload_,lie)):
    c,a=f(); c=cv2.resize(c,(256,256),interpolation=cv2.INTER_AREA); a=cv2.resize(a,(256,256),interpolation=cv2.INTER_AREA); a=np.clip(a,0,1); o=np.clip(c/np.maximum(a,1e-3)[...,None],0,1); sheet[i//4*256:i//4*256+256,i%4*256:i%4*256+256]=np.dstack([o*255,a*255]).astype(np.uint8)
cv2.imwrite(OUT,sheet)
al=sheet[...,3:]/255.; prev=np.zeros((512,1024,3))+np.array([96,70,60]); yy,xx=np.mgrid[0:512,0:1024]; d=np.hypot(xx%256-128,yy%256-128); prev=np.where((d<124)[...,None],prev*.45,prev); prev=prev*(1-al)+sheet[...,:3]*al; small=cv2.resize(prev.astype(np.uint8),(320,160),interpolation=cv2.INTER_AREA); can=np.zeros((680,1024,3))+40; can[:512]=prev; can[516:676,:320]=small; cv2.imwrite('/tmp/keys/sheet.jpg',can,[1,93])
