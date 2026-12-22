import sys,numpy as np
from ai_edge_litert.interpreter import Interpreter
M=[]
for l in sys.stdin:
    c,a=l.split()
    if c=='L': i=Interpreter(a,num_threads=2); i.allocate_tensors(); M.append(i); d=i.get_input_details()[0]; o=i.get_output_details(); s=lambda q:int(np.prod(q['shape']))*np.dtype(q['dtype']).itemsize; print(s(d),len(o),*[s(q) for q in o],flush=True)
    else:
        i=M[int(a)]; d=i.get_input_details()[0]; i.set_tensor(d['index'],np.fromfile('./in.bin',d['dtype']).reshape(d['shape'])); i.invoke()
        with open('./out.bin','wb') as f: [f.write(i.get_tensor(q['index']).tobytes()) for q in i.get_output_details()]
        print('ok',flush=True)
