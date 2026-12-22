# The tree as the game's doorway shows it: one picture with bark (r), the sleepers' lights (g), leaves (b) and shape (a).
#   python3 sprite.py ../../unity/Assets/Resources/Door/tree.png
from kit import *
import tree, numpy as np, cv2
W,H=1320,1120          # 6.6 x 5.6 metres, the ground line .30 above the lower edge
def shot(leaves,path):
    for o in list(D.objects): D.objects.remove(o,do_unlink=True)
    t=tree.tree((0,0,0),18,23,1.0,leaves=leaves); sky(.22,(1,1,1)); lamp('AREA',(-3.5,5,4.5),900,(1,1,1),3,look=(0,0,2.6)); lamp('AREA',(3.8,4.5,3.5),620,(1,1,1),2.4,look=(0,0,2.4)); lamp('AREA',(1.5,-5,3),60,(1,1,1),3,look=(0,0,2)); c=camera((0,-20,2.5),(0,0,2.5)); c.data.type='ORTHO'; c.data.sensor_fit='AUTO'; c.data.ortho_scale=6.6
    r=sc.render; r.film_transparent=True; r.resolution_x=W; r.resolution_y=H; r.engine='CYCLES'; cy=sc.cycles; cy.device='CPU'; cy.samples=36; cy.use_denoising=True; cy.max_bounces=3; s=r.image_settings; s.file_format='PNG'; s.color_mode='RGBA'; s.color_depth='8'; sc.view_settings.view_transform='Standard'; r.filepath=path; bpy.ops.render.render(write_still=True); return cv2.imread(path,-1)
a=shot(0,'/tmp/rb/sp_a.png'); b=shot(900,'/tmp/rb/sp_b.png'); print(a.shape,b.shape)
lum=lambda q:(q[...,:3].astype(np.float32)@np.array([.11,.59,.3],np.float32)); al=a[...,3].astype(np.float32); bl=np.clip(b[...,3].astype(np.float32)-al*.65,0,255); g=np.zeros((H,W),np.float32); yy,xx=np.mgrid[0:H,0:W]
for i in range(18):
    an=i*2.39996; r=1.15+.42*math.sqrt(i)*.95; x,y=math.cos(an)*r*1.25,math.sin(an)*r*.8; k=1-(y+2)*.07; px=(x/6.6+.5)*W; py=H-((.30+.10+(y+2)*.045)/5.6)*H; d=np.hypot(xx-px,(yy-py)*1.05); g=np.maximum(g,np.exp(-(d/(9*k))**2)*1.0+np.exp(-(d/(30*k))**1.2)*.42+np.exp(-((xx-px)/(70*k))**2-((yy-py-10)/(12*k))**2)*.22)
r_=np.where(bl>al,lum(b),lum(a)); out=np.stack([np.clip(bl,0,255),np.clip(g,0,1)*255,np.clip(r_,0,255),al],2).astype(np.uint8); out=cv2.resize(out,(1024,870),interpolation=cv2.INTER_AREA); cv2.imwrite(sys.argv[1],out); q=out[...,:3].copy(); cv2.imwrite('/tmp/rb/sprite_look.jpg',np.hstack([cv2.resize(out[...,3],(512,435)),cv2.resize(out[...,0],(512,435)),cv2.resize(out[...,1],(512,435)),cv2.resize(out[...,2],(512,435))]))
