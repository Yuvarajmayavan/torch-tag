# Things from Poly Haven (CC0) made light enough for a phone: fewer triangles, their pictures packed four to a sheet.
#   python3 props.py <out folder>      -> props.npz, atlasN.png (colour), atlasN_n.png (normals), atlasN_r.png (roughness)
import bpy,sys,os,json,math
import numpy as np
from PIL import Image
PH=os.environ.get('PH','/tmp/rb/ph/'); O=sys.argv[1]
WANT={'covered_car':2600,'plastic_monobloc_chair_01':760,'Barrel_01':420,'old_tyre':420,'plastic_jerrycan':420,'wooden_military_crate':620,'old_military_crate':460,'cardboard_box_01':300,'power_box_01':300,'utility_box_02':460,'painted_wooden_bench':630,'metal_stool_01':460,'wooden_stool_01':460,'wooden_table_02':196,'potted_plant_04':1100,'planter_pot_clay':300,'wicker_basket_01':620,'portable_generator':1000,'brass_pot_01':380,'metal_jug':380,'industrial_wall_lamp':420,'ceiling_fan':620,'old_bed_frame':760,'television_02':420,'worn_metal_rack':760,'painted_wooden_cabinet_02':966,'wooden_bucket_01':420,'concrete_road_barrier':520,'boombox':520,'tool_cart':900,'exterior_aircon_unit':900,'round_wooden_table_01':520,'metal_toolbox':420,'vintage_suitcase':520,'brass_diya_lantern':620,'old_bed':0}
if os.environ.get('MAP')=='harbour': WANT={'plastic_crate_01':300,'plastic_crate_02':300,'lifebuoy':260,'life_jacket':300,'ocean_buoy':420,'industrial_pastic_container':420,'industrial_storage_cart':620,'wooden_crate_01':260,'barrel_03':300,'wicker_basket_02':420,'propane_tank':420,'plastic_crate_03':300}
BIG={'industrial_pastic_container','covered_car','Barrel_01','wooden_military_crate','old_military_crate','painted_wooden_bench','concrete_road_barrier','plastic_monobloc_chair_01','painted_wooden_cabinet_02','round_wooden_table_01','tool_cart','utility_box_02'}      # these get 512 dots, small things 256
USED=['Barrel_01', 'boombox', 'brass_pot_01', 'cardboard_box_01', 'ceiling_fan', 'concrete_road_barrier', 'covered_car', 'exterior_aircon_unit', 'metal_jug', 'metal_stool_01', 'metal_toolbox', 'old_bed_frame', 'old_military_crate', 'old_tyre', 'painted_wooden_bench', 'painted_wooden_cabinet_02', 'planter_pot_clay', 'plastic_jerrycan', 'plastic_monobloc_chair_01', 'portable_generator', 'potted_plant_04', 'power_box_01', 'round_wooden_table_01', 'television_02', 'tool_cart', 'utility_box_02', 'wicker_basket_01', 'wooden_bucket_01', 'wooden_military_crate', 'wooden_stool_01', 'wooden_table_02', 'worn_metal_rack']; cells=[]; lib={}
def pic(im,cs):
    if im is None: return None
    f=bpy.path.abspath(im.filepath); return f if os.path.exists(f) else None
for name,want in WANT.items():
    if not os.path.isdir(PH+name) or not want or (name not in USED and os.environ.get('MAP')!='harbour'): continue
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=f'{PH}{name}/{name}.gltf'); bpy.context.view_layer.update()
    obs=[o for o in bpy.data.objects if o.type=='MESH' and not o.hide_render]
    for o in bpy.data.objects: o.select_set(o in obs)
    bpy.context.view_layer.objects.active=obs[0]; bpy.ops.object.make_single_user(object=True,obdata=True); bpy.ops.object.transform_apply(location=True,rotation=True,scale=True) if len(obs)==1 and not obs[0].parent else None
    if len(obs)>1: bpy.ops.object.join()
    o=bpy.context.view_layer.objects.active; me=o.data; M=o.matrix_world.copy(); me.transform(M); o.parent=None; o.matrix_world.identity(); n=sum(len(p.vertices)-2 for p in me.polygons)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=.0004); bpy.ops.object.mode_set(mode='OBJECT')
    if n>want*1.1: m=o.modifiers.new('d','DECIMATE'); m.ratio=want/n; m.use_collapse_triangulate=True; bpy.ops.object.modifier_apply(modifier='d')
    t=o.modifiers.new('t','TRIANGULATE'); bpy.ops.object.modifier_apply(modifier='t'); me=o.data
    for p in me.polygons: p.use_smooth=True
    try: me.set_sharp_from_angle(angle=math.radians(38))
    except Exception as e: print(e)
    uvl=me.uv_layers.active.data; P=[];N=[];U=[];MI=[]
    cn=me.corner_normals
    for p in me.polygons:
        for li in p.loop_indices: v=me.vertices[me.loops[li].vertex_index].co; w=cn[li].vector; P.append((v.x,v.z,v.y)); N.append((w.x,w.z,w.y)); U.append(tuple(uvl[li].uv))
        MI.append(p.material_index)
    P,N,U,MI=np.array(P,np.float32),np.array(N,np.float32),np.array(U,np.float32),np.array(MI)
    # the winding turns with the change of space
    P=P.reshape(-1,3,3)[:,::-1].reshape(-1,3); N=N.reshape(-1,3,3)[:,::-1].reshape(-1,3); U=U.reshape(-1,3,2)[:,::-1].reshape(-1,2)
    cm=[]
    for k,sl in enumerate(o.material_slots):
        mt=sl.material; d=nr=rf=None; tint=(1,1,1,1)
        if mt and mt.node_tree:
            for nd in mt.node_tree.nodes:
                if nd.type=='TEX_IMAGE' and nd.image:
                    f=(nd.image.name+nd.image.filepath).lower()
                    if 'nor' in f: nr=nd.image
                    elif 'diff' in f or 'col' in f or 'albedo' in f: d=nd.image
                    elif 'arm' in f or 'rough' in f: rf=nd.image
                if nd.type=='BSDF_PRINCIPLED': tint=tuple(nd.inputs['Base Color'].default_value)
        cells.append((name,k,pic(d,0),pic(nr,0),pic(rf,0),tint)); cm.append(len(cells)-1)
    lib[name+'_p']=P; lib[name+'_n']=N; lib[name+'_u']=U; lib[name+'_c']=np.array([cm[i] if i<len(cm) else cm[0] for i in MI]) if cm else np.zeros(len(MI),int)-1
    lo,hi=P.min(0),P.max(0); print(name,n,'->',len(P)//3,'mats',len(cm),'size',(hi-lo).round(2),'uv',U.min(0).round(2),U.max(0).round(2),flush=True)
# four big or sixteen small pictures to a sheet
def load(f,mode,fill,S):
    if not f: return Image.new(mode,(S,S),fill)
    return Image.open(f).convert(mode).resize((S,S),Image.LANCZOS)
at={}; sheets=[]; x=y=0; order=sorted(range(len(cells)),key=lambda i:cells[i][0] not in BIG); slot=[]
for i in order:
    S=512 if cells[i][0] in BIG else 256
    if S==512: j=order.index(i); at[i]=(j//4,j%4%2*512,j%4//2*512,512); last=j
nb=sum(cells[i][0] in BIG for i in order); free=[(s,x+a*256,y+b*256) for q in range(nb,(nb+3)//4*4) for s,x,y in((q//4,q%4%2*512,q%4//2*512),) for b in range(2) for a in range(2)]; ns=(nb+3)//4
for i in order:
    if cells[i][0] in BIG: continue
    if not free: free=[(ns,a*256,b*256) for b in range(4) for a in range(4)]; ns+=1
    s_,x,y=free.pop(0); at[i]=(s_,x,y,256)
C=[Image.new('RGB',(1024,1024)) for _ in range(ns)]; N=[Image.new('RGB',(1024,1024),(128,128,255)) for _ in range(ns)]; R=[Image.new('L',(1024,1024),160) for _ in range(ns)]
for i,c in enumerate(cells):
    s_,x,y,S=at[i]; t=tuple(int(255*min(1,v**(1/2.2))) for v in c[5][:3]); C[s_].paste(load(c[2],'RGB',t,S),(x,y)); N[s_].paste(load(c[3],'RGB',(128,128,255),S),(x,y))
    if c[4]: a=Image.open(c[4]).convert('RGB').resize((S,S)); R[s_].paste(a.split()[1],(x,y))
for s_ in range(ns): C[s_].save(f'{O}/atlas{s_}.png'); N[s_].save(f'{O}/atlas{s_}_n.png'); R[s_].save(f'{O}/atlas{s_}_r.png')
lib['cells']=np.array([at[i] for i in range(len(cells))]); np.savez_compressed(O+'/props.npz',**lib); print('sheets',ns,'cells',len(cells))
