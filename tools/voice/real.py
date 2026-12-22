# Puts real recordings in the place of computer voices:  python3 real.py <folder>
# The folder holds one sound file per line, named with its number: 1.m4a, 02.wav, "7 arjun.mp3" ... Each file may hold several
# tries of the same line with silence between them; the clearest one is taken. The recordings themselves are never added to
# the project, only the finished line, with the same radio or room sound as all the others. make.py leaves these lines alone.
import sys,os,re,subprocess,numpy as np,soundfile as sf
from make import SR,OUT,key,lines,radio,person,whisper,trim,flt,wer,norm
LIST=["This is Yuvaraj. Friends call me Yuva. Enemies never get the time.","Because it is home. The one place where somebody asks: have you eaten?","I will not be late for you.","You opened seven doors, Vedha. The seventh one hits back.","I said ten minutes. I never said which ten.","Then tell us about her. We have ten minutes.","Boss, your ten minutes always means morning.","Every day I look at him and think: why you? Why not him?","...Not funny, Leo.","So do I.","Anna. Don't go in.","On this radio.","That is not why he died, anna. He died because nobody came in after him.","Her name was Kanmani. She was nine. I told her: wait for me, ten minutes.","It is heavy. Keep sending. I have stood at the wrong gate long enough."]
def read(p): subprocess.run(['ffmpeg','-y','-loglevel','error','-i',p,'-ac','1','-ar',str(SR),'/tmp/real.wav'],check=True); x,_=sf.read('/tmp/real.wav'); return x
def clean(x):                      # the room's own noise is learned from the quietest parts and taken out
    n,h=1024,256; w=np.hanning(n); X=np.pad(flt(x,'high',80),(n,n)); fr=np.stack([X[i:i+n]*w for i in range(0,len(X)-n,h)]); F=np.fft.rfft(fr,axis=1); A=np.abs(F); e=A.sum(1); q=A[e<=np.percentile(e,12)].mean(0); g=np.clip(1-(1.7*q/np.maximum(A,1e-9))**2,.06,1)**.5; g=(g+np.roll(g,1,0)+np.roll(g,-1,0))/3; y=np.zeros(len(X)); s=np.zeros(len(X)); r=np.fft.irfft(F*g,axis=1)*w
    for i in range(len(r)): y[i*h:i*h+n]+=r[i]; s[i*h:i*h+n]+=w*w
    return (y/np.maximum(s,1e-3))[n:n+len(x)]
def takes(x):                      # pieces with at least 0.9 s of silence between them
    k=int(.03*SR); r=np.sqrt(np.convolve(x**2,np.ones(k)/k,'same')); on=r>max(r.max()*.05,1e-4); i=np.where(on)[0]; cut=np.where(np.diff(i)>.9*SR)[0]; a=np.r_[i[0],i[cut+1]]; b=np.r_[i[cut],i[-1]]; return [x[max(0,p-int(.08*SR)):q+int(.15*SR)] for p,q in zip(a,b) if q-p>.25*SR]
if __name__=='__main__':
    here=os.path.dirname(os.path.abspath(__file__)); book=here+'/real.txt'; done=set(open(book).read().split()) if os.path.exists(book) else set(); L={t:(w,p) for w,t,p in lines()}
    try:
        import sherpa_onnx as so,glob; from make import ASR; from scipy.signal import resample_poly; m=glob.glob(ASR+'*encoder.int8.onnx')[0]; rec=so.OfflineRecognizer.from_whisper(encoder=m,decoder=m.replace('encoder','decoder'),tokens=glob.glob(ASR+'*tokens.txt')[0],num_threads=2)
        def hear(y): s=rec.create_stream(); s.accept_waveform(16000,resample_poly(y,2,3).astype(np.float32)); rec.decode_stream(s); return s.result.text.strip()
    except Exception as e: hear=None; print('no recogniser:',e)
    for f in sorted(os.listdir(sys.argv[1])):
        q=re.match(r'\D*(\d+)',f)
        if not q or not 1<=int(q[1])<=15: print('skipped',f); continue
        t=LIST[int(q[1])-1]; w,p=L[t]; tr=takes(clean(read(os.path.join(sys.argv[1],f)))); best=min(tr,key=lambda y:wer(t,hear(y)) if hear else -len(y)); x=trim(best/np.abs(best).max()); x=whisper(x,.25) if t.startswith('Anna.') else x
        y=radio(x) if p in('radio','mild') else person(x,p); k=key(w,t); sf.write(OUT+f'v_{k}.ogg',y.astype(np.float32),SR,format='OGG',subtype='VORBIS'); done.add(k); print(q[1],len(tr),'tries',round(len(y)/SR,1),'s',t[:50],'| heard:',hear(best) if hear else '')
    open(book,'w').write('\n'.join(sorted(done))+'\n')
