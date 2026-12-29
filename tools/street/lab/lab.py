# The street drawn on this computer with the phone's own shaders and files (Mesa, no Unity).
#   python3 lab.py <out.jpg> <w> <h> x,y,z yaw pitch fov [more views]          environment: PLAIN=1 (weak phones), LOOK, ...
import sys,os,re,struct,subprocess,json,math,time,tempfile
import numpy as np, cv2, moderngl, astc_encoder as ae
HERE=os.path.dirname(os.path.abspath(__file__)); RES=os.environ.get('RES','/home/claude/rw/unity/Assets/Resources/Street/'); SH=os.environ.get('SHARED','/home/claude/rw/unity/Assets/Resources/Street/')       # the harbour has its own files and shares the pictures
def shader(name,defs=()):
    s=open(SH+name+'.shader').read(); src=re.search(r'CGPROGRAM(.*?)ENDCG',s,re.S).group(1); src=re.sub(r'#pragma (vertex|fragment|target|multi_compile\S*|shader_feature\S*|skip_variants|only_renderers).*','',src); vs=re.search(r'#pragma vertex (\w+)',s).group(1); fs=re.search(r'#pragma fragment (\w+)',s).group(1); src=''.join('#define %s 1\n'%d for d in defs)+src; out={}
    with tempfile.TemporaryDirectory() as t:
        for st,e in(('vert',vs),('frag',fs)):
            f=f'{t}/s.{st}.hlsl'; open(f,'w').write(src); r=subprocess.run(['glslangValidator','-D','-V','-I'+HERE,'-I'+SH,'-S',st,'-e',e,'--auto-map-bindings','--auto-map-locations','--hlsl-iomap','-o',f'{t}/{st}.spv',f],capture_output=True,text=True)
            if r.returncode: print(name,st,r.stdout[-3000:]); sys.exit(1)
            r=subprocess.run(['spirv-cross',f'{t}/{st}.spv','--version','450','--no-420pack-extension','--combined-samplers-inherit-bindings']+(['--flatten-ubo'] if 0 else []),capture_output=True,text=True); g=r.stdout
            if r.returncode: print(r.stderr); sys.exit(1)
            j=json.loads(subprocess.run(['spirv-cross',f'{t}/{st}.spv','--reflect'],capture_output=True,text=True).stdout); out[st]=(g,j)
    return out
class Prog:
    def __init__(s,ctx,name,defs=()):
        s.ctx=ctx; o=shader(name,defs); g={}
        for st in('vert','frag'):
            t=o[st][0]
            for u in re.findall(r'uniform (\w+)\n\{',t): t=t.replace('uniform '+u+'\n','uniform '+u+('_v' if st=='vert' else '_f')+'\n') if 1 else t
            t=re.sub(r'\} (_\d+);',lambda m:'} '+m.group(1)+('v' if st=='vert' else 'f')+';',t); 
            for b in set(re.findall(r'\} (_\d+)[vf];',t)): t=re.sub(r'\b'+b+r'\.',b+('v' if st=='vert' else 'f')+'.',t)
            if st=='vert': t=re.sub(r'out (\w+) (\w+);',r'out \1 \2;',t); s.vout=re.findall(r'layout\(location = (\d+)\) out',t)
            g[st]=t
        s.p=ctx.program(vertex_shader=g['vert'],fragment_shader=g['frag']); s.bufs=[]; s.val={}; s.tex=[]
        bind=0
        for st in('vert','frag'):
            j=o[st][1]
            for u in j.get('ubos',[]):
                ty=j['types'][u['type']]; n=(u['block_size']+15)//16*16; nm=u['name']+('_v' if st=='vert' else '_f'); key=[u['name'].replace('$','_')+'_'+st[0]]; b=ctx.buffer(reserve=n); s.bufs.append((b,ty['members'],bind,n)); 
                for k in key: s.p[k].binding=bind
                b.bind_to_uniform_block(bind); bind+=1
        s.sam=[k for k in s.p if isinstance(s.p[k],moderngl.Uniform)]
        s.attr=[k for k in s.p if isinstance(s.p[k],moderngl.Attribute)]; s.attr.sort(key=lambda k:s.p[k].location)
    def set(s,**k): s.val.update(k)
    def use(s,tex):
        for i,n in enumerate(s.sam):
            m=[t for t in tex if t in n]; m.sort(key=len)
            if not m: raise Exception('no picture for '+n+' in '+str(list(tex)))
            tex[m[-1]].use(i); s.p[n].value=i
        for b,mem,bi,n in s.bufs:
            d=bytearray(n)
            for m in mem:
                v=s.val.get(m['name'])
                if v is None: continue
                a=np.asarray(v,'f4'); a=a.T if a.ndim==2 else a; q=a.tobytes(); d[m['offset']:m['offset']+len(q)]=q
            b.write(bytes(d)); b.bind_to_uniform_block(bi)
def pic(f,ctx,arr=False,rep=False):
    r=open((RES if os.path.exists(RES+f+'.bytes') else SH)+f+'.bytes','rb').read(); a,b,bl,m=struct.unpack_from('<4i',r); o=16; w=h=a; n=1
    if arr: n=b
    elif b>1: h=b
    q=ae.ASTCContext(ae.ASTCConfig(ae.ASTCProfile.LDR,bl,bl,1,60),2); sw=ae.ASTCSwizzle.from_str('RGBA'); L=[]
    for k in range(n):
        ww,hh=w,h
        for i in range(m):
            sz=((ww+bl-1)//bl)*((hh+bl-1)//bl)*16
            if i==0: im=ae.ASTCImage(ae.ASTCType.U8,ww,hh,1); q.decompress(r[o:o+sz],im,sw); L.append(np.frombuffer(im.data,np.uint8).reshape(hh,ww,4))
            o+=sz; ww=max(1,ww//2); hh=max(1,hh//2)
    t=ctx.texture_array((w,h,n),4,np.stack(L).tobytes()) if arr else ctx.texture((w,h),4,L[0].tobytes()); t.repeat_x=t.repeat_y=rep
    if arr or rep: t.build_mipmaps(); t.filter=(moderngl.LINEAR_MIPMAP_LINEAR,moderngl.LINEAR); t.anisotropy=4
    else: t.filter=(moderngl.LINEAR,moderngl.LINEAR)
    return t
def persp(fov,asp,n,f): t=1/math.tan(math.radians(fov)/2); return np.array([[t/asp,0,0,0],[0,t,0,0],[0,0,-(f+n)/(f-n),-2*f*n/(f-n)],[0,0,-1,0]],'f4')
def look(p,yaw,pit):     # Unity's camera: z forward, left-handed; its view matrix turns z round
    y,q=math.radians(yaw),math.radians(pit); F=np.array([math.sin(y)*math.cos(q),math.sin(q),math.cos(y)*math.cos(q)]); R=np.array([math.cos(y),0,-math.sin(y)]); U=np.cross(F,R); V=np.eye(4); V[0,:3]=R; V[1,:3]=U; V[2,:3]=-F; V[:3,3]=-V[:3,:3]@np.array(p); return V
class Street:
    def __init__(s,ctx):
        r=open(RES+'street.bytes','rb').read(); o=5; n,=struct.unpack_from('<H',r,o); o+=2; s.parts=[]; s.ctx=ctx; s.o=0
        for i in range(n):
            q=r[o]; nm=r[o+1:o+1+q].decode(); o+=1+q; piv=struct.unpack_from('<3f',r,o); o+=12; bb=struct.unpack_from('<6f',r,o); o+=24; nv,ni=struct.unpack_from('<2i',r,o); o+=8; o+=-o%4; vb=ctx.buffer(r[o:o+nv*36]); o+=nv*36; ib=ctx.buffer(np.frombuffer(r,'<u2',ni,o).astype('<u4').tobytes()); o+=ni*2; s.parts.append((nm,piv,vb,ib,ni))
        n,=struct.unpack_from('<H',r,o); o+=2; s.glow=np.frombuffer(r,'<f4',n*11,o).reshape(n,11); o+=n*44; nx,ny,nz=struct.unpack_from('<3H',r,o); o+=6; s.grid=np.frombuffer(r,'u1',nx*ny*nz*24,o).reshape(ny,nz,nx,6,4); o+=nx*ny*nz*24; n,=struct.unpack_from('<H',r,o); o+=2; s.dec=[]
        for i in range(n): k=r[o]; v=struct.unpack_from('<5f',r,o+1); l=np.frombuffer(r,'u1',48,o+21).reshape(16,3); o+=69; s.dec.append((k,v,l))
if __name__=='__main__':
    out,W,H=sys.argv[1],int(sys.argv[2]),int(sys.argv[3]); v=sys.argv[4:]; ctx=moderngl.create_standalone_context(backend='egl'); t0=time.time(); st=Street(ctx); tex={'_Tiles':pic('street_t',ctx,True,True),'_Relief':pic('street_r',ctx,True,True),'_Lit':pic('street_l',ctx),'_Ways':pic('street_d',ctx)}; sky=pic('street_s',ctx); sky.repeat_x=True; print('loaded %.0f s'%(time.time()-t0)); d=cv2.imread(os.environ.get('ST','/tmp/st/')+'decals.png',-1)[::-1,:,[2,1,0,3]]; dt=ctx.texture((1024,1024),4,np.ascontiguousarray(d).tobytes()); dt.build_mipmaps(); dt.filter=(moderngl.LINEAR_MIPMAP_LINEAR,moderngl.LINEAR); dt.anisotropy=8
    G=dict(_SdRocket=[float(q) for q in os.environ.get('ROCKET','0,0,0,0').split(',')],_SdFlash=(0,-99,0,.02),_SdFlashC=(0,0,0,0),_SdHazeA=[float(q) for q in os.environ.get('HA','.040,.038,.092,.34').split(',')],_SdHazeB=[float(q) for q in os.environ.get('HB','.30,.11,.08,1').split(',')],_SdHazeK=(math.sin(math.radians(float(os.environ.get('SUN','78')))),math.cos(math.radians(float(os.environ.get('SUN','78')))),1/float(os.environ.get('FAR','34')),0),_Deep=(.045,.115,.125,1),_SeaLow=(.62,.56,.50,1),_SeaHigh=(.26,.38,.54,1),_SeaSun=(math.sin(math.radians(58))*math.cos(math.radians(14)),math.sin(math.radians(14)),math.cos(math.radians(58))*math.cos(math.radians(14)),0),_SeaSunC=(1.9,1.25,.70,0),_SdLift=[float(q) for q in os.environ.get('LIFT','.040,.041,.047,0').split(',')],_SdLook=float(os.environ.get('LOOK','2.0')),_Time=(0,3.3,0,0),_Bright=float(os.environ.get('BRIGHT','.17')),_Own=(0,0,0,0),_SdKolam=(0,0,0,0),_SdKolamAt=(0,0,0,0))
    P=Prog(ctx,'SdStreet',('SD_PLAIN',) if os.environ.get('PLAIN') else ()); Q=Prog(ctx,'SdSky'); L=Prog(ctx,'SdGlow'); D=Prog(ctx,'SdDecal'); SEA=Prog(ctx,'SdSea') if os.environ.get('SEA') else None; [q.set(**G) for q in(P,Q,L,D,SEA) if q]
    va=[(nm,piv,ctx.vertex_array(P.p,[(vb,'3f4 4i1/v 4i1/v 4f1/v 4f2/v 2f2/v'.replace('4i1/v','4ni1').replace('4f1/v','4f1').replace('4f2/v','4nu2').replace('2f2/v','2nu2'),*P.attr)],ib,index_element_size=4)) for nm,piv,vb,ib,ni in st.parts] if 0 else None
    # moderngl knows no normalised 8/16 bit corners everywhere: turned into floats here
    VT=np.dtype([('p','<f4',3),('n','i1',4),('t','i1',4),('c','u1',4),('u','<u2',4),('l','<u2',2)]); va=[]
    for nm,piv,vb,ib,ni in st.parts:
        a=np.frombuffer(vb.read(),VT); f=np.concatenate([a['p'],np.ones((len(a),1)),a['n']/127.,a['t']/127.,a['c']/255.,a['u']/65535.,a['l']/65535.],1).astype('f4'); b=ctx.buffer(f.tobytes()); va.append((nm,piv,ctx.vertex_array(P.p,[(b,'4f 4f 4f 4f 4f 2f',*P.attr)],ib,index_element_size=4)))
    # sky dome
    vs=[];ix=[]
    for j in range(13):
        for i in range(49): e=math.radians(-10+100*j/12); y=2*math.pi*i/48; vs.append((math.sin(y)*math.cos(e)*90,math.sin(e)*90,math.cos(y)*math.cos(e)*90,1,i/48,max(0,(-10+100*j/12)/90)))
    for j in range(12):
        for i in range(48): a=j*49+i; ix+=[a,a+1,a+50,a,a+50,a+49]
    sv=ctx.vertex_array(Q.p,[(ctx.buffer(np.array(vs,'f4').tobytes()),'4f 2f',*Q.attr)],ctx.buffer(np.array(ix,'u4').tobytes()),index_element_size=4); g=[];ix=[]
    for i,q in enumerate(st.glow):
        for cx,cy in((-1,-1),(1,-1),(1,1),(-1,1)): g.append((q[0],q[1],q[2],1,q[3],q[4],q[5],1,cx,cy,q[6],q[10],q[7],q[8],q[9],i*.37%7))
        ix+=[i*4,i*4+1,i*4+2,i*4,i*4+2,i*4+3]
    gv=ctx.vertex_array(L.p,[(ctx.buffer(np.array(g,'f4').tobytes()),'4f 4f 4f 4f',*L.attr)],ctx.buffer(np.array(ix,'u4').tobytes()),index_element_size=4); g=[];ix=[]; CE=[(0,0,.5,.5),(.5,0,.5,.5),(0,.5,.333,.333),(.333,.5,.333,.333),(.666,.5,.333,.333)]
    for i,(k,q,l) in enumerate(st.dec):
        a=math.radians(q[4]); u=np.array((math.cos(a),0,-math.sin(a))); w=np.array((math.sin(a),0,math.cos(a))); c=CE[k]
        for j in range(4):
            for m in range(4): p=np.array(q[:3])+(u*(m/3-.5)+w*(j/3-.5))*q[3]; g.append((*p,1,*(l[j*4+m]/255.),1 if k<2 else 0,c[0]+m/3*c[2],1-(c[1]+c[3]-j/3*c[3])))
        for j in range(3):
            for m in range(3): b=i*16+j*4+m; ix+=[b,b+4,b+5,b,b+5,b+1]
    dv=ctx.vertex_array(D.p,[(ctx.buffer(np.array(g,'f4').tobytes()),'4f 4f 2f',*D.attr)],ctx.buffer(np.array(ix,'u4').tobytes()),index_element_size=4)
    if SEA: ya=float(os.environ['SEA']); se=ctx.vertex_array(SEA.p,[(ctx.buffer(np.array([(-200,ya,13.03,1),(-200,ya,260,1),(200,ya,260,1),(200,ya,13.03,1)],'f4').tobytes()),'4f',*SEA.attr)],ctx.buffer(np.array([0,1,2,0,2,3],'u4').tobytes()),index_element_size=4)
    S=2; fb=ctx.framebuffer([ctx.texture((W*S,H*S),4)],ctx.depth_renderbuffer((W*S,H*S)))
    for n in range(0,len(v),4):
        p=[float(q) for q in v[n].split(',')]; VP=persp(float(v[n+3]),W/H,.05,160)@look(p,float(v[n+1]),float(v[n+2])); fb.use(); ctx.clear(0,0,0,1,depth=1); I=np.eye(4)
        def frame(q,t,M=I): q.set(UNITY_MATRIX_VP=VP,unity_ObjectToWorld=M,unity_WorldToObject=np.linalg.inv(M),_WorldSpaceCameraPos=p); q.use(t)
        ctx.disable(moderngl.DEPTH_TEST|moderngl.CULL_FACE|moderngl.BLEND); frame(Q,{'_MainTex':sky}); sv.render(); ctx.enable(moderngl.DEPTH_TEST|moderngl.CULL_FACE); ctx.front_face='cw'
        for nm,piv,a in va: M=np.eye(4); M[:3,3]=piv; frame(P,tex,M); a.render()
        ctx.disable(moderngl.CULL_FACE)
        if SEA: frame(SEA,{}); se.render()
        ctx.enable(moderngl.BLEND); fb.depth_mask=False; ctx.blend_func=(moderngl.SRC_ALPHA,moderngl.ONE_MINUS_SRC_ALPHA); ctx.polygon_offset=(-1,-1); frame(D,{'_MainTex':dt}); dv.render(); ctx.polygon_offset=(0,0); ctx.blend_func=(moderngl.ONE,moderngl.ONE); frame(L,{}); gv.render(); fb.depth_mask=True
        a=np.frombuffer(fb.read(components=3),np.uint8).reshape(H*S,W*S,3)[::-1,:,::-1]; a=cv2.resize(a,(W,H),interpolation=cv2.INTER_AREA); cv2.imwrite(out.replace('.jpg','_%d.jpg'%(n//4)),a,[cv2.IMWRITE_JPEG_QUALITY,93])
    print('drawn %.0f s'%(time.time()-t0))
