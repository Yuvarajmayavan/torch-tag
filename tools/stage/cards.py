# Pictures the engine cannot write itself: Tamil words for the cards, and the photo in the Major's hand (a painted silhouette).
import os,math,random,numpy as np,cairocffi as C,cv2
from PIL import Image,ImageDraw,ImageFont,ImageFilter
H=os.path.dirname(os.path.abspath(__file__)); R=H+'/../../unity/Assets/Resources/'; F=os.environ.get('TAMIL','/tmp/ft3/x/usr/share/fonts/truetype/noto/NotoSerifTamil-Bold.ttf')
def words(t,name,size,top,low):
    f=ImageFont.truetype(F,size,layout_engine=ImageFont.Layout.RAQM); b=ImageDraw.Draw(Image.new('L',(8,8))).textbbox((0,0),t,font=f,language='ta'); w,h=b[2]-b[0]+60,b[3]-b[1]+60; m=Image.new('L',(w,h),0); ImageDraw.Draw(m).text((30-b[0],30-b[1]),t,font=f,fill=255,language='ta'); a=np.asarray(m).astype(np.float32)/255; g=np.linspace(0,1,h)[:,None,None]; col=np.array(top,np.float32)*(1-g)+np.array(low,np.float32)*g; im=np.zeros((h,w,4),np.float32); im[...,:3]=np.broadcast_to(col,(h,w,3)); im[...,3]=a*255; Image.fromarray(im.clip(0,255).astype(np.uint8)).save(R+'Cards/'+name+'.png',optimize=False); print(name,w,h)
os.makedirs(R+'Cards',exist_ok=True); words('இடைவேளை','card_interval',150,(255,214,140),(255,120,60)); words('வேதாளம் மீண்டும் முருங்கை மரம் ஏறியது','card_last',118,(255,236,200),(255,178,92))
# the photo: a small girl on Deepavali night, seen against the light of her own cracker
W,HH=560,800; s=C.ImageSurface(C.FORMAT_ARGB32,W,HH); c=C.Context(s); rnd=random.Random(3); m=34; pw,ph=W-2*m,HH-2*m-40
c.set_source_rgb(.90,.87,.80); c.paint(); c.rectangle(m,m,pw,ph); c.clip(); g=C.LinearGradient(0,m,0,m+ph); g.add_color_stop_rgb(0,.05,.05,.11); g.add_color_stop_rgb(.55,.17,.10,.11); g.add_color_stop_rgb(1,.24,.12,.06); c.set_source(g); c.paint()
def glow(x,y,r,col,a): q=C.RadialGradient(x,y,0,x,y,r); q.add_color_stop_rgba(0,*col,a); q.add_color_stop_rgba(.35,*col,a*.45); q.add_color_stop_rgba(1,*col,0); c.set_source(q); c.arc(x,y,r,0,7); c.fill()
for i in range(26): glow(m+rnd.random()*pw,m+ph*(.10+.45*rnd.random()),rnd.uniform(10,34),rnd.choice(((1,.6,.25),(1,.8,.5),(.6,.8,1),(1,.4,.25))),rnd.uniform(.10,.34))
for i in range(9): x=m+18+i*56; glow(x,m+ph*.80,46,(1,.55,.2),.8); glow(x,m+ph*.795,7,(1,.95,.7),1)
c.set_source_rgba(.10,.05,.03,1); c.rectangle(m,m+ph*.82,pw,ph*.2); c.fill(); sx,sy=m+pw*.70,m+ph*.30; glow(sx,sy,250,(1,.72,.32),.85); glow(sx,sy,90,(1,.92,.7),.95)
for i in range(90):
    a=rnd.random()*6.283; l=rnd.uniform(24,120)*(1 if rnd.random()<.8 else 1.35); c.set_line_width(rnd.uniform(.8,2.4)); c.set_source_rgba(1,rnd.uniform(.78,.97),rnd.uniform(.45,.8),rnd.uniform(.5,1)); c.move_to(sx+math.cos(a)*8,sy+math.sin(a)*8); c.line_to(sx+math.cos(a)*l,sy+math.sin(a)*l+l*l*.0006); c.stroke()
    if rnd.random()<.4:
        ex,ey=sx+math.cos(a)*l,sy+math.sin(a)*l
        for k in range(5): b=k*1.257+a; c.set_line_width(1); c.move_to(ex,ey); c.line_to(ex+math.cos(b)*7,ey+math.sin(b)*7); c.stroke()
c.set_source_rgb(1,.97,.85); c.set_line_width(2.4); c.move_to(sx,sy); c.line_to(m+pw*.565,m+ph*.475); c.stroke()
# her: long skirt, short blouse, two plaits with ribbons, one arm up, face towards the light
bx=m+pw*.40; by=m+ph*.86; u=ph*.0100
def P(x,y): return bx+x*u,by-y*u
def shape(pts,col):
    c.set_source_rgb(*col); c.move_to(*P(*pts[0]))
    for i in range(1,len(pts),3): c.curve_to(*P(*pts[i]),*P(*pts[i+1]),*P(*pts[i+2]))
    c.close_path(); c.fill()
D=(.060,.032,.040); shape([(-9.5,0),(-9,8),(-6,16),(-4.2,22),(-1,23),(2,23),(4,22),(6,15),(9,7),(10,0),(5,-1.4),(-5,-1.4),(-9.5,0)],D); shape([(-4.3,21),(-5.6,27),(-5.2,31.5),(-2.8,33),(-1,33.8),(1.4,33.8),(3.2,33),(5.2,31.5),(5.0,27),(4.2,21),(2,20.4),(-2,20.4),(-4.3,21)],D)
def limb(p,w):
    c.set_source_rgb(*D); c.set_line_cap(C.LINE_CAP_ROUND); c.set_line_join(C.LINE_JOIN_ROUND); c.set_line_width(w*u); c.move_to(*P(*p[0])); [c.line_to(*P(*q)) for q in p[1:]]; c.stroke()
limb([(3.6,31.4),(8.2,34.2),(12.4,38.2)],2.0); limb([(-4.2,31),(-7.0,25.6),(-5.6,20.8)],2.0); limb([(0,33),(0,36)],2.6); limb([(-3,1),(-3,-2.6)],1.9); limb([(3.2,1),(3.2,-2.6)],1.9)
c.save(); c.translate(*P(.4,40)); c.scale(1,1.12); c.arc(0,0,4.7*u,0,7); c.set_source_rgb(*D); c.fill(); c.restore()
for sg in(-1,1): limb([(sg*4.0,39),(sg*5.8,34.5),(sg*5.5,30.5)],1.7); q=P(sg*5.5,30.2); c.set_source_rgb(.52,.09,.08); c.arc(q[0]-5,q[1],5.5,0,7); c.arc(q[0]+5,q[1],5.5,0,7); c.fill()
# the light on her edge
c.set_line_cap(C.LINE_CAP_ROUND)
def rim(p,w,a): c.set_source_rgba(1,.76,.40,a); c.set_line_width(w); c.move_to(*P(*p[0])); [c.curve_to(*P(*p[i]),*P(*p[i+1]),*P(*p[i+2])) for i in range(1,len(p),3)]; c.stroke()
rim([(3.4,44.2),(5.0,42.6),(5.5,40.4),(5.0,38.0)],3.4,.95); rim([(5.2,38.6),(6.1,38.0),(5.6,37.4),(4.8,36.4)],2.6,.9); rim([(4.4,32.4),(7.6,34.4),(10,36.4),(12.2,39.0)],3,.9); rim([(5.2,31),(5.0,27),(4.4,24),(4.6,21)],2.6,.75); rim([(4.8,20),(6.8,14),(9.2,7),(10,1)],3,.8); q=P(12.6,38.4); glow(q[0],q[1],16,(1,.85,.6),.9)
a=np.ndarray((HH,W,4),np.uint8,np.frombuffer(s.get_data(),np.uint8).copy().data).copy()[...,:3].astype(np.float32); yy,xx=np.mgrid[0:HH,0:W]; inn=(xx>=m)&(xx<m+pw)&(yy>=m)&(yy<m+ph); b=cv2.GaussianBlur(a,(0,0),1.1); a=np.where(inn[...,None],b,a); a=a*.86+np.array([26,34,44],np.float32)*.9; gr=cv2.GaussianBlur(np.random.default_rng(1).normal(0,1,(HH,W)).astype(np.float32),(0,0),.8)*9; a+=gr[...,None]
for x0,y0,x1,y1,k in ((W*.02,HH*.62,W*.98,HH*.575,16),(W*.80,0,W,HH*.13,22)): d=np.abs((y1-y0)*xx-(x1-x0)*yy+x1*y0-y1*x0)/math.hypot(y1-y0,x1-x0); a+=(np.exp(-(d/1.3)**2)*k*1.6-np.exp(-((d-3)/2.2)**2)*k)[...,None]
cv2.imwrite(R+'Stage/photo.jpg',np.clip(a,0,255).astype(np.uint8),[cv2.IMWRITE_JPEG_QUALITY,92]); print('photo')
# the campaign map's background: Door Six, its light on the floor (needs the rendered set in $FIN)
FIN=os.environ.get('FIN','/tmp/rb/fin')
if os.path.exists(FIN+'/six_a.exr'):
    import sys; sys.path.insert(0,H); import pack; from grade import load
    C_='ViewLayer.Combined'; a=load(FIN+'/six_a.exr')[C_][...,:3].astype(np.float32)*2.2; b=pack.rays(load(FIN+'/six_b.exr')[C_][...,:3].astype(np.float32),.533,.46,.9); im=pack.look(pack.bloom(a),pack.bloom(b),(.9,.95,1.1),(1.1,.50,.20)); cv2.imwrite(R+'Cards/map.jpg',cv2.resize(im,(1440,600),interpolation=cv2.INTER_AREA),[cv2.IMWRITE_JPEG_QUALITY,90]); print('map')
