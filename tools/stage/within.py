# the place behind the door, worked out here the way the phone will (RWWithin.shader)
import cv2, numpy as np, sys
f32=np.float32; import os; R=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../unity/Assets/Resources/Door/'); OUT=sys.argv[1] if len(sys.argv)>1 else '.'
def rd(n): a=cv2.imread(R+n,-1).astype(f32)/255; return a[...,[2,1,0]+([3] if a.shape[2]==4 else [])]
TREE=cv2.resize(rd('tree.png'),(1024,1024),interpolation=cv2.INTER_AREA); DUST=cv2.imread(R+'dust.jpg').astype(f32)[...,::-1]/255
def tile(N=128):
    def rnd(x,y,f,o):
        h=((x%f)*374761393+(y%f)*668265263+o*974711)&0xffffffff; h=((h^(h>>13))*1274126177)&0xffffffff; return ((h^(h>>16))&0xffff)/65535.
    a=np.zeros((N,N),f32); yy,xx=np.mgrid[0:N,0:N]; w=.5
    for o in range(4):
        f=4<<o; X=xx/N*f; Y=yy/N*f; i=np.floor(X).astype(np.int64); j=np.floor(Y).astype(np.int64); u=X-i; v=Y-j; u=u*u*(3-2*u); v=v*v*(3-2*v); L=lambda a,b,t:a+(b-a)*t
        a+=w*L(L(rnd(i,j,f,o),rnd(i+1,j,f,o),u),L(rnd(i,j+1,f,o),rnd(i+1,j+1,f,o),u),v); w*=.5
    return np.clip(a/.94,0,1)
MIST=tile()
def tex(T,u,v,wrap=True,flip=True):
    h,w=T.shape[:2]; x=(u*w-.5); y=((1-v if flip else v)*h-.5)
    if wrap: x=x%w; y=y%h
    return cv2.remap(T,x.astype(f32),y.astype(f32),cv2.INTER_LINEAR,borderMode=cv2.BORDER_WRAP if wrap else cv2.BORDER_REPLICATE)
sat=lambda a:np.clip(a,0,1)
def ss(a,b,x): t=sat((x-a)/(b-a)); return t*t*(3-2*t)
fr=lambda a:a-np.floor(a)
def h2(px,py): px=fr(px*123.34); py=fr(py*456.21); d=px*(px+45.32)+py*(py+45.32); return fr((px+d)*(py+d))
L3=lambda a,b,t:np.asarray(a,f32)+(np.asarray(b,f32)-np.asarray(a,f32))*t
# the colours the game picks from the door's tint
def cols(t):
    g=float(sat((t[1]-.07)/.36)); d=float(sat((t[1]-.43)/.31))
    top=L3(L3((.010,.0025,.005),(.0055,.009,.024),g),(.030,.045,.092),d); mid=L3(L3((.060,.006,.008),(.040,.020,.036),g),(.112,.086,.115),d); hor=L3(L3((.135,.010,.009),(.150,.057,.028),g),(.235,.138,.084),d); return top,mid,hor,d
def frag(p,o,tint,level,souls=1,leaf=0,white=0,T=3.,edge=None):
    top,mid,hor,day=cols(tint); glow=np.array(tint,f32); d=p-o; n=d/np.linalg.norm(d,axis=-1,keepdims=True); W=lambda a:a[...,None]
    up=sat(n[...,1]*3.0+.02); c=L3(hor,mid,W(ss(0,.50,up))); c=c+(top-c)*W(ss(.20,1.05,up))
    h=(n[...,1]-.035)*8.5; x=n[...,0]*2.7; g=np.exp(-(h*h+x*x)); c=c+W(g)*glow*.21
    # stars
    q=n[...,:2]/n[...,2:]*30; i=np.floor(q); f=q-i-.5; r=h2(i[...,0],i[...,1]); r2=h2(i[...,0]+7,i[...,1]+3); dd=np.hypot(f[...,0]-(r2-.5)*.7,f[...,1]-(fr(r2*17)-.5)*.7); st=ss(.085,0,dd)*(r>.80)*(r-.6)*2*(.75+.25*np.sin(T*(1+r2*2)+r2*40)); c=c+W(st*ss(.35,.9,up)*(1-day))*np.array([.50,.52,.62])
    # ground
    down=d[...,1]<-.0005; t=np.where(down,-o[1]/np.where(down,d[...,1],-1),0); q=o+d*W(t); far=np.maximum(0,q[...,2]); e=tex(DUST,q[...,0]*.42,q[...,2]*.42)*np.array([.80,.92,1.12]); rx=q[...,0]; rz=q[...,2]-6.4
    shadow=1-.62*np.exp(-((rx*(1.5-.12*rz))**2+(rz*.24)**2)*1.3)*(rz<.15); way=np.exp(-(rx*rx)*.30); lit=W(shadow)*(hor*.42+top*1.2+W((.05+.40*sat(far/8)**1.5)*way)*glow*.50); gc=e*lit; a=W(np.exp(-far*.105)*down); c=c*(1-a)+gc*a
    A=o+d*W((2.6-o[2])/d[...,2]); B=o+d*W((5.2-o[2])/d[...,2]); m1=tex(MIST,A[...,0]*.13+T*.012,A[...,1]*.22+T*.004); m2=tex(MIST,B[...,0]*.09-T*.009,B[...,1]*.17+.3); haze=(hor*.6+glow*.12); c=c+W((m2-.38)*np.exp(-np.maximum(0,B[...,1])*.8)*.42)*haze
    K=o+d*W((6.4-o[2])/d[...,2]); u=K[...,0]/6.6+.5; v=(K[...,1]+.30)/5.6; s=tex(TREE,u,v,False); ins=(u>0)&(u<1)&(v>0)&(v<1); al=s[...,3]*ins; lf=s[...,2]*ins*leaf*ss(1.4,2.4,K[...,1]); bark=top*.45+W(s[...,0]*.10+.010+.05*np.exp(-(K[...,1]/1.1)**2))*glow+hor*.05
    c=c*(1-W(al*.97))+bark*W(al*.97); green=np.array([.105,.215,.045])*W(.30+s[...,0])*(.35+glow*.55); c=c*(1-W(lf*.92))+green*W(lf*.92); sl=s[...,1]*ss(0,.05,u)*ss(1,.95,u)*(v>0)*(v<1)*souls*(.80+.16*np.sin(T*1.3+u*37)); c=c+W(sl)*np.array([1,.62,.24]); c=c+W((m1-.42)*np.exp(-np.maximum(0,A[...,1])*.9)*.26)*haze
    # motes in the air
    for z,s_,k in((1.1,5.0,1.0),(2.7,3.2,.8)):
        P=o+d*W((z-o[2])/d[...,2]); gx=P[...,0]*s_+np.sin(T*.21+z)*.5; gy=P[...,1]*s_-T*.10; i=np.stack([np.floor(gx),np.floor(gy)],-1); f=np.stack([gx-i[...,0]-.5,gy-i[...,1]-.5],-1); r=h2(i[...,0]+z*9,i[...,1]); r2=h2(i[...,0]+3,i[...,1]+z); px=.28*np.sin(T*(.5+r2)+r*30); py=.28*np.sin(T*(.4+r)+r2*30); dd=np.hypot(f[...,0]-px,f[...,1]-py); mo=ss(.05+.11*r2,0,dd)**2*(1.25-r2)*(r>.80)*(.5+.5*np.sin(T*(1.1+r2)+r*60)); c=c+W(mo*k*np.exp(-np.maximum(0,P[...,1]-.2)*.5))*(glow*.55+.03)
    c=c*level+white*np.array([1,.86,.66])*W(.03+g*.26)
    if edge: ex=np.minimum(np.minimum(p[...,0]+edge[0],edge[0]-p[...,0]),np.minimum(p[...,1]-.02,edge[1]-p[...,1])); c=c*W(.30+.70*ss(0,.17,ex))
    c=c*(2.51*c+.03)/(c*(2.43*c+.59)+.14); return np.sqrt(sat(c))
def door(tint,level,eye=(0,1.5,-2.7),w=330,**k):
    hw,H=.58,2.15; h=int(w*(H-.02)/(2*hw)); X=(np.arange(w)+.5)/w*2*hw-hw; Y=H-(np.arange(h)+.5)/h*(H-.02); p=np.dstack([X[None].repeat(h,0),Y[:,None].repeat(w,1),np.zeros((h,w))]).astype(f32); return frag(p,np.array(eye,f32)-np.array([0,0,.075],f32),tint,level,edge=(hw,H),**k)
def wide(tint,level,eye,look,fov=37,w=760,h=342,**k):
    e=np.array(eye,f32); f=np.array(look,f32)-e; f/=np.linalg.norm(f); r=np.cross([0,1,0],f); r/=np.linalg.norm(r); u=np.cross(f,r); t=np.tan(np.radians(fov)/2); x=((np.arange(w)+.5)/w*2-1)*t*w/h; y=(1-(np.arange(h)+.5)/h*2)*t; d=f+x[None,:,None]*r+y[:,None,None]*u; s=(0-e[2])/d[...,2:]; return frag((e+d*s).astype(f32),e,tint,level,**k)
if __name__=='__main__':
    E=(1,.43,.14); Rd=(1,.07,.03); G=(1,.74,.30); a=[door(E,1.),door(E,1.15,eye=(.9,1.5,-1.6)),door(Rd,1.5),door(G,1.35,souls=0),door(G,1.5,souls=0,leaf=1,white=.35)]
    pad=np.full((a[0].shape[0],14,3),.62,f32); row=[pad]
    for x in a: row+=[x.astype(f32),pad]
    cv2.imwrite(OUT+'/within.jpg',(np.hstack(row)[...,::-1]*255).astype(np.uint8),[1,93])
    b=np.vstack([np.hstack([wide(E,1,(0,1.35,-3.6),(0,2.35,6)),wide((1,.6,.24),1.05,(0,1.45,-2.2),(0,2.45,6),souls=0,leaf=1)])]); cv2.imwrite(OUT+'/withinw.jpg',(b[...,::-1]*255).astype(np.uint8),[1,93])
