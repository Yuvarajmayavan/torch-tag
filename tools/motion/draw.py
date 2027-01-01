# Draws what show.dll has written: the real body with its clothes, from the side, from behind, or as a strip of pictures / a small film.
#   python3 draw.py <Fighters folder> <fighter> <motion.bin> <card> <out.jpg|out.mp4> [view=yaw,pitch,dist] [every=6] [from=0] [n=10] [w=240] [h=420] [cols=10] [follow=1]
import sys,struct,json,os
HERE=os.path.dirname(os.path.abspath(__file__))
import numpy as np, moderngl
from PIL import Image
F,ID,BIN,CARD,OUT=sys.argv[1:6]; A=dict(x.split('=') for x in sys.argv[6:]); W,H=int(A.get('w',240)),int(A.get('h',420))
b=open(f'{F}/ft_{ID}.bytes','rb').read(); o=0
def st():
    global o
    n=b[o]; s=b[o+1:o+1+n].decode(); o+=1+n; return s
def qm(q): x,y,z,w=q[...,0],q[...,1],q[...,2],q[...,3]; return np.stack([1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w),2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w),2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)],-1).reshape(q.shape[:-1]+(3,3))
st(); nb=b[o]; o+=1; PA=[];PO=[];RO=[]
for i in range(nb): st(); PA.append(b[o]); o+=1; v=np.frombuffer(b,'<f4',7,o); o+=28; PO.append(v[:3]); q=v[3:]/np.linalg.norm(v[3:]); RO.append(qm(q))
G=[];T=[]
for i in range(nb): R=RO[i] if PA[i]==255 else G[PA[i]]@RO[i]; t=PO[i] if PA[i]==255 else G[PA[i]]@PO[i]+T[PA[i]]; G.append(R); T.append(t)
G=np.array(G);T=np.array(T); n=struct.unpack_from('<i',b,o)[0]; o+=4; V=np.frombuffer(b,'<f4',n*3,o).reshape(-1,3); o+=n*12; N=(np.frombuffer(b,np.uint8,n*3,o).reshape(-1,3).astype('f4')-128)/127; o+=n*3; UV=np.frombuffer(b,'<f4',n*2,o).reshape(-1,2); o+=n*8; bw=np.frombuffer(b,np.uint8,n*8,o).reshape(-1,8); o+=n*8; BI=bw[:,0::2].astype(int); BW=bw[:,1::2].astype('f4'); BW/=np.maximum(1,BW.sum(1,keepdims=True))
ns=b[o]; o+=1; parts=[]
for k in range(ns): nm=st(); c=struct.unpack_from('<i',b,o)[0]; o+=4; parts.append((nm,np.frombuffer(b,'<u2',c,o).astype('i4'))); o+=c*2
loc=np.einsum('nkji,nkj->nki',G[BI],V[:,None]-T[BI]); ln=np.einsum('nkji,nj->nki',G[BI],N)
m=open(BIN,'rb').read(); mb,fr=struct.unpack_from('<2i',m); D=np.frombuffer(m,'<f4',-1,8).reshape(fr,-1); card=dict((k,float(v)) for k,v in(x.split('=') for x in CARD.split(';')))
def box(x0,y0,z0,x1,y1,z1,c):
    p=np.array([[x,y,z] for x in(x0,x1) for y in(y0,y1) for z in(z0,z1)],'f4'); f=[(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)]; v=[]
    for q in f:
        nn=np.cross(p[q[1]]-p[q[0]],p[q[2]]-p[q[0]]); nn/=np.linalg.norm(nn)
        for i in(0,1,2,0,2,3): v.append(np.concatenate([p[q[i]],nn,c]))
    return np.array(v,'f4')
pis=card.get('pistol',0); gy=(-.045 if pis else -.06 if card.get('pump') else -.118); top=card['handley']+.012; dk=[.16,.17,.19]; md=[.30,.31,.34]; lt=[.45,.40,.30]
gun=[box(-.012,gy-.05,-.018,.012,gy+.035,.022,dk),box(-.014,card['muzzley']-.012,-.03 if pis else -.02,.014,top+.01,card['muzzlez']-(.0 if pis else .25),md),box(-.008,card['muzzley']-.008,.1,.008,card['muzzley']+.008,card['muzzlez'],dk)]
if not pis: gun+=[box(-.013,card['muzzley']-.07,-.24,.013,card['muzzley']+.02,-.02,dk),box(-.018,card['muzzley']-.022,.20,.018,card['muzzley']+.022,card['muzzlez']-.14,md)]
if card.get('pumpz',0)>.1: gun+=[box(-.02,card['pumpy']-.02,card['pumpz']-.07,.02,card['pumpy']+.02,card['pumpz']+.07,lt)]
gun=np.concatenate(gun); mag=box(-.011,card['magLow'],card['magBack'],.011,card['magLow']+(.10 if pis else .15),card['magFront'],[.75,.45,.15])
ctx=moderngl.create_standalone_context(backend='egl'); fb=ctx.framebuffer([ctx.texture((W*2,H*2),4)],ctx.depth_texture((W*2,H*2))); ctx.enable(moderngl.DEPTH_TEST)
P=ctx.program(vertex_shader='#version 330\nuniform mat4 M;in vec3 p;in vec3 n;in vec2 u;out vec3 N;out vec2 U;void main(){gl_Position=M*vec4(p,1);N=n;U=u;}',fragment_shader='#version 330\nuniform sampler2D T;uniform vec3 C;uniform float K;in vec3 N;in vec2 U;out vec4 o;void main(){vec4 t=K>0.?texture(T,U):vec4(C,1);if(t.a<.4)discard;vec3 n=normalize(N);float d=max(0.,dot(n,normalize(vec3(.4,.8,-.5))))*.75+.35+.15*max(0.,dot(n,normalize(vec3(-.7,.1,-.3))));o=vec4(pow(t.rgb,vec3(1.))*d*1.25,1);}')
Q=ctx.program(vertex_shader='#version 330\nuniform mat4 M;in vec3 p;in vec3 n;in vec3 c;out vec3 N;out vec3 K;void main(){gl_Position=M*vec4(p,1);N=n;K=c;}',fragment_shader='#version 330\nin vec3 N;in vec3 K;out vec4 o;void main(){float d=max(0.,dot(normalize(N),normalize(vec3(.4,.8,-.5))))*.7+.45;o=vec4(K*d*1.3,1);}')
import os
tex={}
for nm,_ in parts:
    p=next((f'{F}/{ID}_{nm}_c{e}' for e in('.jpg','.png') if os.path.exists(f'{F}/{ID}_{nm}_c{e}')),None) or next((f'{HERE}/../../unity/Assets/Resources/Fighters/{ID}_{nm}_c{e}' for e in('.jpg','.png') if os.path.exists(f'/home/claude/rw/unity/Assets/Resources/Fighters/{ID}_{nm}_c{e}')),None); im=Image.open(p).convert('RGBA').transpose(Image.FLIP_TOP_BOTTOM).resize((1024,1024)); tex[nm]=ctx.texture(im.size,4,im.tobytes())
grid=[]
for i in range(-60,61): grid+= [[i*.5,0.002,-30],[i*.5,0.002,30],[-30,0.002,i*.5],[30,0.002,i*.5]]
grid=np.array(grid,'f4'); grid=np.concatenate([grid,np.tile([0,1,0],(len(grid),1)),np.tile([.30,.34,.38],(len(grid),1))],1).astype('f4'); flo=np.array([[-30,0,-30],[30,0,-30],[30,0,30],[-30,0,-30],[30,0,30],[-30,0,30]],'f4'); flo=np.concatenate([flo,np.tile([0,1,0],(6,1)),np.tile([.50,.53,.56],(6,1))],1).astype('f4')
def cam(eye,at,fov):
    z=at-eye; z/=np.linalg.norm(z); x=np.cross([0,1,0],z); x/=np.linalg.norm(x); y=np.cross(z,x); R=np.stack([x,y,-z]); M=np.eye(4); M[:3,:3]=R; M[:3,3]=-R@eye; f=1/np.tan(np.radians(fov)/2); n_,fa=.05,60; Pm=np.array([[f*H/W,0,0,0],[0,f,0,0],[0,0,-(fa+n_)/(fa-n_),-2*fa*n_/(fa-n_)],[0,0,-1,0]]); return Pm@M
def draw(k,view,ground=True):
    d=D[k]; e=d[:nb*7].reshape(nb,7); g=d[nb*7:nb*7+7]; mg=d[nb*7+7:nb*7+14]; ms=d[nb*7+14]; at=d[nb*7+15:nb*7+18]; yaw=d[nb*7+18]; R=qm(e[:,3:]); p=(np.einsum('nkij,nkj->nki',R[BI],loc)+e[BI,:3]); p=(p*BW[...,None]).sum(1); nn=(np.einsum('nkij,nkj->nki',R[BI],ln)*BW[...,None]).sum(1)
    a,pi,dist=view; a=np.radians(a+(yaw if A.get('turnwith','1')=='1' else 0)); pi=np.radians(pi); c=at+np.array([0,float(A.get('cy',.92)),0]); eye=c-dist*np.array([np.sin(a)*np.cos(pi),-np.sin(pi),np.cos(a)*np.cos(pi)]); M=cam(eye,c,float(A.get('fov',32))).T.astype('f4').tobytes()
    fb.use(); ctx.clear(*((1,1,1) if A.get('white') else (.62,.66,.70))); P['M'].write(M); Q['M'].write(M)
    def put(x,mode=moderngl.TRIANGLES): vb=ctx.buffer(x.astype('f4').tobytes()); va=ctx.vertex_array(Q,[(vb,'3f 3f 3f','p','n','c')]); va.render(mode); va.release(); vb.release()
    if not A.get('white'): put(flo); put(grid,moderngl.LINES)
    vb=ctx.buffer(np.concatenate([p,nn,UV],1).astype('f4').tobytes())
    for nm,t in parts: ib=ctx.buffer(t.tobytes()); tex[nm].use(0); P['K'].value=1; va=ctx.vertex_array(P,[(vb,'3f 3f 2f','p','n','u')],ib); va.render(); va.release(); ib.release()
    vb.release()
    def at_(x,q): r=qm(q[3:]); return np.concatenate([x[:,:3]@r.T+q[:3],x[:,3:6]@r.T,x[:,6:]],1)
    put(at_(gun,g)); 
    if ms==0: put(at_(mag,g))
    elif ms==1: put(at_(mag,mg))
    elif ms==3: put(at_(mag,g)); put(at_(box(-.032,-.045,-.032,.032,.045,.032,[.20,.33,.16]),mg))
    return Image.frombytes('RGBA',(W*2,H*2),fb.read(components=4)).transpose(Image.FLIP_TOP_BOTTOM).convert('RGB').resize((W,H),Image.LANCZOS)
views=[tuple(float(x) for x in v.split(',')) for v in A.get('view','90,8,3.6').split('/')]; ev=int(A.get('every',6)); f0=int(A.get('from',0)); cnt=int(A.get('n',10))
if OUT.endswith('.mp4'):
    import subprocess; pr=subprocess.Popen(['ffmpeg','-v','error','-y','-f','rawvideo','-pix_fmt','rgb24','-s',f'{W*len(views)}x{H}','-r','30','-i','-','-pix_fmt','yuv420p','-crf','20',OUT],stdin=subprocess.PIPE)
    for k in range(f0,fr,2): s=Image.new('RGB',(W*len(views),H)); [s.paste(draw(k,v),(i*W,0)) for i,v in enumerate(views)]; pr.stdin.write(s.tobytes())
    pr.stdin.close(); pr.wait()
else:
    c=int(A.get('cols',cnt)); rows=(cnt+c-1)//c; s=Image.new('RGB',(W*c,H*rows*len(views)))
    for i in range(cnt):
        for j,v in enumerate(views): s.paste(draw(min(fr-1,f0+i*ev),v),(W*(i%c),H*((i//c)*len(views)+j)))
    s.save(OUT,quality=90)
