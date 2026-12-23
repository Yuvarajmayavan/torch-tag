# The square on the host's phone that puts every phone into the same room: the crest of the Seventh Door. Friends' phones find it
# with ARCore, which sees only light and dark, so it is all sharp edges and no two corners are alike.
#   python3 square.py out.png        arcoreimg eval-img --input_image_path=out.png   (must stay at 100, 75 is the least)
import cairocffi as C,cv2,numpy as np,math,random,sys,os
H=os.path.dirname(os.path.abspath(__file__)); R=H+'/../../unity/Assets/'; S=1024; OUT=sys.argv[1] if len(sys.argv)>1 else R+'Resources/rw_square.png'
night=(.022,.030,.085); deep=(.055,.080,.200); cream=(1,.955,.83); gold=(1,.73,.27); fire=(1,.44,.13); ice=(.30,.87,1); red=(1,.22,.30)
sf=C.ImageSurface(C.FORMAT_ARGB32,S,S); c=C.Context(sf); rnd=random.Random(7)
def col(k,a=1): c.set_source_rgba(k[0],k[1],k[2],a)
def poly(p,k=None,w=0,a=1,close=True):
    c.move_to(*p[0]); [c.line_to(*q) for q in p[1:]]
    if close: c.close_path()
    if k: col(k,a)
    if w: c.set_line_width(w); c.stroke()
    else: c.fill()
def arc(x,y,r,a,b,w,k,al=1): col(k,al); c.set_line_width(w); c.new_sub_path(); c.arc(x,y,r,math.radians(a),math.radians(b)); c.stroke()
def disc(x,y,r,k,a=1): col(k,a); c.new_sub_path(); c.arc(x,y,r,0,7); c.fill()
def lin(x0,y0,x1,y1,*st): g=C.LinearGradient(x0,y0,x1,y1); [g.add_color_stop_rgba(p,*k,a) for p,k,a in st]; return g
def rad(x,y,r,*st): g=C.RadialGradient(x,y,0,x,y,r); [g.add_color_stop_rgba(p,*k,a) for p,k,a in st]; return g
def img(a):   # numpy bgra (straight alpha) -> surface
    a=a.astype(np.float32); al=a[...,3:]/255; b=np.dstack([a[...,:3]*al,a[...,3]]).clip(0,255).astype(np.uint8).copy(order='C'); s=C.ImageSurface(C.FORMAT_ARGB32,b.shape[1],b.shape[0]); s.get_data()[:]=b.tobytes(); s.mark_dirty(); return s
def font(path,size):
    from PIL import ImageFont; return ImageFont.truetype(path,size)
def text(t,path,size,k,x,y,mid=True,sx=1,edge=None,ew=0,tamil=False):
    from PIL import Image,ImageDraw,ImageFont; f=ImageFont.truetype(path,size*2,layout_engine=ImageFont.Layout.RAQM if tamil else ImageFont.Layout.BASIC); b=f.getbbox(t); w,h=b[2]-b[0],b[3]-b[1]; p=ew*2+8; m=Image.new('L',(w+2*p,h+2*p)); ImageDraw.Draw(m).text((p-b[0],p-b[1]),t,font=f,fill=255); m=np.array(m); lay=[]
    if edge: q=cv2.dilate(m,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(ew*4+1,)*2)); lay.append((q,edge))
    lay.append((m,k))
    for q,kk in lay: a=np.zeros((*q.shape,4),np.float32); a[...,:3]=np.array(kk[::-1])*255; a[...,3]=q; c.save(); c.translate(x,y); c.scale(sx*.5,.5); c.translate(-(q.shape[1]/2 if mid else p),-q.shape[0]/2); c.set_source_surface(img(a)); c.get_source().set_filter(C.FILTER_BEST); c.paint(); c.restore()
# the ground: midnight, a little light in the middle, fine lines like a circuit
col(night); c.paint(); c.set_source(rad(512,470,560,(0,(.12,.17,.42),1),(.6,(.05,.075,.20),1),(1,night,1))); c.paint()
for i in range(0,1100,34): col((.32,.45,.95),.10); c.set_line_width(2); c.move_to(i-512,0); c.line_to(i+300,1024); c.stroke()
X,Y=512,474
EDGE=[(74,14),(690,14),(712,34),(S-60,34),(S-34,60),(S-34,470),(S-14,492),(S-14,S-74),(S-74,S-14),(330,S-14),(308,S-34),(60,S-34),(34,S-60),(34,560),(14,538),(14,74)]
c.save(); c.move_to(*EDGE[0]); [c.line_to(*q) for q in EDGE[1:]]; c.close_path(); c.clip()
# rays behind everything, of different widths
c.save(); c.translate(X,Y)
for a,w,k,al in((8,7,gold,.9),(23,3,cream,.9),(38,10,fire,.9),(61,4,gold,.8),(78,6,cream,.9),(97,3,fire,.9),(112,11,gold,.9),(131,5,cream,.9),(149,4,fire,.9),(166,9,gold,.9),(187,4,cream,.9),(203,8,fire,.9),(219,3,gold,.9),(236,6,cream,.9),(252,10,gold,.85),(268,4,fire,.9),(283,8,cream,.85),(301,3,gold,.9),(318,9,fire,.9),(337,4,cream,.9),(350,6,gold,.9)):
    c.save(); c.rotate(math.radians(a)); r0=404+(a*37)%26; r1=470+(a*53)%190; p=[(r0,-math.radians(w)*r0*.5),(r1,-math.radians(w)*r1*.42),(r1+14,0),(r1,math.radians(w)*r1*.42),(r0,math.radians(w)*r0*.5)]; poly(p,k,0,1 if k!=gold else .95); c.restore()
c.restore()
# two rifles crossed, as light steel with a dark edge
G=cv2.imread(R+'Resources/rw_guns.png',-1)
def gun(cx,cy,ix,iy,w,ang,flip,tint):
    a=G[iy*192:(iy+1)*192,ix*512:(ix+1)*512]; al=a[...,3]; ys,xs=np.where(al>40); a=a[ys.min():ys.max()+1,xs.min():xs.max()+1]; k=4; b=cv2.resize(a,None,fx=k,fy=k,interpolation=cv2.INTER_CUBIC).astype(np.float32); m=cv2.GaussianBlur(cv2.resize(a[...,3],None,fx=k,fy=k,interpolation=cv2.INTER_CUBIC),(0,0),2.2); m=np.clip((m.astype(np.float32)-118)*12,0,255)
    v=b[...,:3].mean(2); v=cv2.GaussianBlur(v,(0,0),1.6); lap=v-cv2.GaussianBlur(v,(0,0),9); v=np.clip((v-90)/140,0,1)*.45+.62+lap/42; v=np.clip(v,.10,1.12); q=np.zeros((*m.shape,4),np.float32); q[...,:3]=np.clip(v[...,None]*np.array(tint[::-1])*255,0,255); q[...,3]=m
    e=80; q=cv2.copyMakeBorder(q,e,e,e,e,cv2.BORDER_CONSTANT); o=np.zeros_like(q); o[...,3]=cv2.dilate(q[...,3],cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(61,61))); o[...,:3]=np.array(night[::-1])*255*.7
    if flip: q,o=q[:,::-1],o[:,::-1]
    z=w/(q.shape[1]-2*e)
    for s in(o,q): c.save(); c.translate(cx,cy); c.rotate(math.radians(ang)); c.scale(z,z); c.translate(-s.shape[1]/2,-s.shape[0]/2); c.set_source_surface(img(s)); c.get_source().set_filter(C.FILTER_BEST); c.paint(); c.restore()
gun(X-6,Y+22,0,2,1090,-37,False,(1,.95,.84)); gun(X+4,Y+30,1,1,1010,38,True,(1,.80,.42))
# the ring: broken, its pieces are of different length and colour
disc(X,Y,338,night); arc(X,Y,330,0,360,9,cream)
for a,b,w,k in((4,41,30,gold),(46,52,30,cream),(57,83,30,fire),(88,93,30,cream),(99,139,30,cream),(144,167,30,ice),(172,176,30,cream),(181,223,30,gold),(228,240,30,fire),(246,262,30,cream),(268,272,30,ice),(279,312,30,fire),(317,329,30,cream),(334,355,30,ice)): arc(X,Y,301,a,b,40,k)
for i in range(72):
    if i%9 in(4,) or 30<i<35: continue
    a=math.radians(i*5); r0,r1=274,265 if i%3 else 258; c.move_to(X+math.cos(a)*r0,Y+math.sin(a)*r0); c.line_to(X+math.cos(a)*r1,Y+math.sin(a)*r1); col(cream,.95); c.set_line_width(4 if i%3 else 7); c.stroke()
# inside: dusk, and the door
c.save(); c.new_sub_path(); c.arc(X,Y,250,0,7); c.clip(); c.set_source(lin(0,Y-250,0,Y+250,(0,(.05,.06,.20),1),(.45,(.33,.10,.24),1),(.66,(.95,.36,.13),1),(.67,(.20,.07,.10),1),(1,(.05,.03,.08),1))); c.paint()
for x,y,r in((-190,-90,4),(-150,-150,5),(-205,-20,3),(-120,-200,4),(150,-170,5),(196,-104,4),(210,-30,3),(110,-205,3),(-168,-52,3),(172,-60,3),(-232,-68,3),(228,-70,4)): disc(X+x,Y+y,r,cream)
# roofs of the city, left and right
for x,w,h,k in((-250,46,64,1),(-204,34,104,2),(-170,40,48,1),(-262,30,40,0),(128,40,58,1),(168,30,118,2),(198,60,72,1)):
    y0=Y+84; col((.035,.025,.075)); c.rectangle(X+x,y0-h,w,h+4); c.fill()
    for j in range(int(h//17)):
        for i in range(int(w//13)):
            if (i*7+j*5+int(x))%3: col(gold if (i+j)%2 else cream,.95); c.rectangle(X+x+5+i*13,y0-h+7+j*17,6,8); c.fill()
# light on the ground
poly([(X-86,Y+192),(X+86,Y+192),(X+168,Y+262),(X-150,Y+262)],gold); poly([(X-50,Y+192),(X+58,Y+192),(X+92,Y+262),(X-70,Y+262)],cream)
# the opening, and the tree in it
dx,dt,db=88,Y-166,Y+192; c.save(); c.rectangle(X-dx,dt,2*dx,db-dt); c.clip(); c.set_source(lin(0,dt,0,db,(0,(1,.62,.24),1),(.45,(1,.90,.62),1),(.72,(1,.97,.86),1),(1,(1,.70,.30),1))); c.paint(); disc(X+16,Y+54,58,(1,1,.96))
t=cv2.imread(R+'Resources/Door/tree.png',-1)[...,3]; t=cv2.resize(t,None,fx=2,fy=2,interpolation=cv2.INTER_CUBIC); q=np.zeros((*t.shape,4),np.float32); q[...,:3]=np.array([22,8,16]); q[...,3]=np.clip((cv2.GaussianBlur(cv2.dilate(t,np.ones((5,5),np.uint8)),(0,0),1.6).astype(np.float32)-70)*4,0,255); z=.232; c.save(); c.translate(X-4,db-6); c.scale(z*1.06,z); c.translate(-t.shape[1]/2,-t.shape[0]*.975); c.set_source_surface(img(q)); c.get_source().set_filter(C.FILTER_BEST); c.paint(); c.restore(); c.restore()
# its frame and the two open leaves
wood=(.27,.095,.045); dark=(.075,.025,.030)
for s in(-1,1):
    p=[(X+s*dx,dt),(X+s*(dx+72),dt-22),(X+s*(dx+72),db+30),(X+s*dx,db)]; poly(p,wood); poly(p,cream,6)
    for k in range(4):
        y0=dt+16+k*88; y1=y0+70; f=lambda x,y:(X+s*(dx+x),y+(y-(dt+db)/2)*x/72*.137); poly([f(12,y0),f(60,y0),f(60,y1),f(12,y1)],dark); poly([f(12,y0),f(60,y0),f(60,y1),f(12,y1)],gold if (k+s)%3 else fire,4)
        if (k+(s>0))%2: disc(*f(36,(y0+y1)/2),9,cream)
        else: poly([f(36,y0+17),f(50,(y0+y1)/2),f(36,y1-17),f(22,(y0+y1)/2)],cream)
poly([(X-dx-22,dt-52),(X+dx+22,dt-52),(X+dx+12,dt),(X-dx-12,dt)],wood); poly([(X-dx-22,dt-52),(X+dx+22,dt-52),(X+dx+12,dt),(X-dx-12,dt)],cream,6); poly([(X-34,dt-46),(X+34,dt-46),(X+34,dt-6),(X-34,dt-6)],gold)
TA=os.environ.get('TAMIL','/tmp/ft3/x/usr/share/fonts/truetype/noto/NotoSansTamil-Bold.ttf'); text('௭',TA,34,dark,X,dt-26)
for x in(-78,-56,56,78): disc(X+x,dt-26,7,cream)
c.restore(); arc(X,Y,252,0,360,6,cream)
# the name across the bottom, on a torn band
F=R+'Fonts/ChakraPetch-Bold.ttf'; band=[(66,798),(958,772),(986,842),(944,905),(84,928),(38,862)]; poly(band,night); c.save(); c.translate(0,0); poly(band,red); c.restore(); poly([(80,811),(948,786),(970,842),(934,892),(94,914),(56,862)],(.10,.02,.06)); poly(band,cream,7); c.save(); c.translate(512,850); c.rotate(math.radians(-1.6)); text('ROOM WARS',F,112,cream,0,1,sx=1.02); c.restore()
# four corners, none like another
for p in([(0,0),(214,0),(214,86),(196,150),(150,196),(86,214),(0,214)],[(804,0),(S,0),(S,270),(912,270),(912,196),(804,196)],[(800,906),(S,906),(S,S),(800,S)],[(0,936),(340,936),(340,S),(0,S)]): poly(p,night)
def tick(x,y,w,h,k): col(k); c.rectangle(x,y,w,h); c.fill()
x,y=104,104; disc(x,y,62,night); arc(x,y,54,20,292,13,cream); arc(x,y,31,150,420,9,fire); disc(x,y,12,cream); tick(x-4,y-74,8,30,gold); tick(x-74,y-4,30,8,gold); tick(x+42,y-4,34,8,cream)                    # a sight
for k in range(3): o=k*30; poly([(826+o,52),(850+o,52),(884+o,92),(850+o,132),(826+o,132),(860+o,92)],(gold,fire,cream)[k])                                                                                         # arrows
tick(832,150,132,11,cream); tick(832,170,74,11,ice); tick(914,170,20,11,red); tick(942,170,22,11,cream); tick(950,196,14,52,gold); tick(928,196,10,30,cream)
for i,(a,b) in enumerate(((0,0),(1,0),(.5,.87),(1.5,.87),(2,0),(2.5,.87))):                                                                                                                                      # cells, bottom right
    hx,hy=836+a*56,946+b*0+(-1 if b else 0)+b*52-6; r=26 if i!=3 else 26; p=[(hx+math.cos(math.radians(60*j+30))*r,hy+math.sin(math.radians(60*j+30))*r) for j in range(6)]
    if i in(0,3,5): poly(p,(cream,gold,ice)[i%3])
    else: poly(p,cream,6)
w=0; x=62
for v in(9,4,14,5,5,9,4,20,6,4,10,5,16,4,7,9,4,13):                                                                                                                                                              # a strip of data, bottom left
    if w%2==0: tick(x,952,v,40 if (w//2)%3 else 26,(cream,gold,cream,ice)[(w//2)%4])
    x+=v+2; w+=1
text('07',F,44,gold,x+44,970)
c.restore()
# the edge
poly(EDGE,cream,12); poly([(40,330),(56,346),(56,470),(40,486)],fire); poly([(S-40,610),(S-56,626),(S-56,700),(S-40,716)],ice); poly([(430,38),(446,54),(560,54),(576,38)],gold)
a=np.frombuffer(bytes(sf.get_data()),np.uint8).reshape(S,S,4)[...,:3].copy(); cv2.imwrite(OUT,a); print('saved',OUT)
