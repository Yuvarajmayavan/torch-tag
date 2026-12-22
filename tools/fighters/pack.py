# last step: brown eyes, then everything the game needs goes into Resources/Fighters
import os,shutil,glob,sys; from PIL import Image
T='/tmp/rb/tex/'; O='/tmp/rb/out/'; R=os.path.dirname(os.path.abspath(__file__))+'/../../unity/Assets/Resources/Fighters/'; os.makedirs(R,exist_ok=True)
eye=Image.open(T+'major_head_c.jpg').convert('RGB').crop((424,1792,656,2026))
eye=Image.blend(eye,Image.eval(eye,lambda v:int(v*.62)),.55) if False else eye
for id,at in (('seven',(424,1792)),('kabir',(423,1792)),('ghost',(909,6))):
    p=T+id+'_head_c.jpg'; i=Image.open(p).convert('RGB'); i.paste(eye,at); i.save(p,quality=95,subsampling=0)
big={'seven','kabir','arjun','vix','meera','ghost','major'}
for f in glob.glob(T+'*'):
    n=os.path.basename(f); id,part,k=n.rsplit('.',1)[0].split('_'); im=Image.open(f)
    if part=='opacity': im=im.convert('RGBA').resize((512,512),Image.LANCZOS); im.save(R+n); continue
    if k=='c': im=im.convert('RGB'); im=im if part in('head','body') else im.resize((1024,1024),Image.LANCZOS); im.save(R+n,quality=90,subsampling=0)
    elif k=='n': im=im.convert('RGB'); im=im if part in('head','body') else im.resize((512,512),Image.LANCZOS); im.save(R+n,quality=92,subsampling=0)
    else: im.convert('RGB').resize((512,512) if part in('head','body') else (256,256),Image.LANCZOS).save(R+n.replace('.png','.jpg'),quality=92,subsampling=0)
for f in glob.glob(O+'ft_*.bytes'): shutil.copy(f,R)
