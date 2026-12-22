# last step: brown eyes, then everything the game needs goes into Resources/Fighters
import os,shutil,glob,sys; from PIL import Image
T='/tmp/rb/tex/'; O='/tmp/rb/out/'; R=os.path.dirname(os.path.abspath(__file__))+'/../../unity/Assets/Resources/Fighters/'; os.makedirs(R,exist_ok=True)
eye=Image.open(T+'major_head_c.jpg').convert('RGB').crop((424,1792,656,2026))
eye=Image.blend(eye,Image.eval(eye,lambda v:int(v*.62)),.55) if False else eye
for id,at in (('seven',(424,1792)),('kabir',(423,1792)),('ghost',(909,6))):
    p=T+id+'_head_c.jpg'; i=Image.open(p).convert('RGB'); i.paste(eye,at); i.save(p,quality=95,subsampling=0)
# eyes sit in the shade of the lids: whites a little darker and warmer (more so towards the edge), the iris a deeper brown
EYE=dict(seven=(.207,.011,.320,.125),meera=(.207,.011,.320,.125),major=(.207,.011,.320,.125),kabir=(.206,.011,.320,.125),vix=(.132,.227,.246,.341),arjun=(.132,.227,.246,.341),ghost=(.444,.884,.557,.996))
def tone(im,id):
    import numpy as np
    a=np.asarray(im).astype(np.float32)/255; h,w=a.shape[:2]; u0,v0,u1,v1=EYE[id]; x0,x1,y0,y1=int(u0*w),int(u1*w),int((1-v1)*h),int((1-v0)*h); q=a[y0:y1,x0:x1]; yy,xx=np.mgrid[0:q.shape[0],0:q.shape[1]]; r=np.hypot((xx+.5)/q.shape[1]-.5,(yy+.5)/q.shape[0]-.5)*2
    st=lambda e0,e1,t:(lambda k:k*k*(3-2*k))(np.clip((t-e0)/(e1-e0),0,1)); iris=1-st(.27,.33,r); l=(q@np.array([.3,.59,.11],np.float32))[...,None]; deep=np.clip(l+(q-l)*1.10,0,1)*np.array([.58,.49,.44],np.float32); white=q*np.array([.84,.79,.755],np.float32)*(1-.40*st(.33,.80,r))[...,None]
    k=1-st(.86,1.0,r); a[y0:y1,x0:x1]=q*(1-k[...,None])+(white*(1-iris[...,None])+deep*iris[...,None])*k[...,None]; return Image.fromarray((np.clip(a,0,1)*255+.5).astype(np.uint8))
big={'seven','kabir','arjun','vix','meera','ghost','major'}
for f in glob.glob(T+'*'):
    n=os.path.basename(f); id,part,k=n.rsplit('.',1)[0].split('_'); im=Image.open(f)
    if part=='opacity': im=im.convert('RGBA').resize((512,512),Image.LANCZOS); im.save(R+n); continue
    if k=='c': im=im.convert('RGB'); im=im if part in('head','body') else im.resize((1024,1024),Image.LANCZOS); im=tone(im,id) if part=='head' else im; im.save(R+n,quality=90,subsampling=0)
    elif k=='n': im=im.convert('RGB'); im=im if part in('head','body') else im.resize((512,512),Image.LANCZOS); im.save(R+n,quality=92,subsampling=0)
    else: im.convert('RGB').resize((512,512) if part in('head','body') else (256,256),Image.LANCZOS).save(R+n.replace('.png','.jpg'),quality=92,subsampling=0)
for f in glob.glob(O+'ft_*.bytes'): shutil.copy(f,R)
