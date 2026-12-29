# world.bytes: what stops people and bullets, the doors, the names of the places, where people start.   python3 world.py <out>
import sys,struct,os,io,contextlib
import numpy as np
def pack(K,out):
    MAT=['stone','metal','wood','cloth','dirt','glass']; b=io.BytesIO(); w=lambda f,*a:b.write(struct.pack('<'+f,*a)); st=lambda s:(w('B',len(s.encode())),b.write(s.encode())); from place import N
    st('SDW1'); w('H',len(K.solid))
    for s in K.solid:
        w('BBB',0 if s['k']=='box' else 1,MAT.index(s['m']) if s['m'] in MAT else 0,s['f']); w('3f',*s['c']); w('3f',*s['h'])
        r=list(s['r']); w('9f',*(r if s['k']=='box' else r+[0]*(9-len(r))))
    w('B',len(K.places)); [ (st(p['name']),w('6f',p['b'][0],p['b'][4],p['b'][1],p['b'][2],p['b'][5],p['b'][3])) for p in K.places]
    D=sorted(K.doors,key=lambda d:d['n']); w('B',len(D))
    for d in D: w('B',d['n']); w('3f',*d['p']); w('3f',*d['out']); w('2f',d['w'],d['h']); [w('3f',*h) for h in d['hinge']]; [w('3f',*p) for side in d['lamps'] for p in side]
    w('B',len(K.spawns)); [w('B4f',s['team'],*s['p'],s['yaw']) for s in K.spawns]; b.write(b'MAP1'); w('4f',N.x0,N.x1,N.z0,N.z1); w('B',len(N.spots)); [(st(k),w('4f',*v)) for k,v in N.spots.items()]; open(out,'wb').write(b.getvalue()); print('world',len(b.getvalue()),'bytes',len(K.solid),'solids',len(K.places),'places',len(D),'doors')
if __name__=='__main__':
    import place,street; from place import M
    place.library()
    with contextlib.redirect_stdout(io.StringIO()): M.everything()
    pack(street.K,sys.argv[1])
