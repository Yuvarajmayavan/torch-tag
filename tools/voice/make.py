# Speaks every line of the game and saves it as unity/Assets/Resources/Voice/v_<key>.ogg. Text to speech: Kokoro-82M (Apache
# 2.0) through kokoro-onnx (MIT). Each person has their own mix of voices; everything sounds like a clear radio, ORACLE like
# something that lives in the walls. A small speech recogniser listens to each result, and unclear ones are spoken again.
#   python3 make.py [--all]      needs kokoro.onnx and voices.bin in $TTS, a sherpa-onnx whisper model in $ASR
import re,os,sys,glob,numpy as np,soundfile as sf
from scipy.signal import butter,sosfilt,resample_poly,fftconvolve
from scipy.ndimage import maximum_filter1d,uniform_filter1d
H=os.path.dirname(os.path.abspath(__file__)); R=H+'/../../unity/Assets/'; OUT=R+'Resources/Voice/'; TTS=os.environ.get('TTS','/tmp/tts/'); ASR=os.environ.get('ASR','/tmp/asr/sherpa-onnx-whisper-base.en/')
SR=24000
def lines():
    L=[]; s=''.join(open(R+f'Scripts/Runtime/{f}.cs',encoding='utf8').read() for f in ('Story','Intro'))
    for m in re.finditer(r'(?<![A-Za-z])([KMAVO])\("((?:[^"\\]|\\.)*)"\)',s): L.append(('KMAVO'.index(m[1]),m[2]))
    v=open(R+'Scripts/Runtime/Voice.cs',encoding='utf8').read()
    for m in re.finditer(r'(?<![A-Za-z])L\((\d), ((?:"(?:[^"\\]|\\.)*"(?:, )?)+)\)',v):
        for t in re.findall(r'"((?:[^"\\]|\\.)*)"',m[2]): L.append((int(m[1]),t))
    for f in glob.glob(R+'Scripts/Runtime/*.cs'):
        for m in re.finditer(r'new Line\((\d), "((?:[^"\\]|\\.)*)"\)',open(f,encoding='utf8').read()): L.append((int(m[1]),m[2]))
    out=[]; [out.append(x) for x in L if x not in out]; return out
def key(w,t):
    h=2166136261
    for b in f'{w}|{t}'.encode(): h=((h^b)*16777619)&0xffffffff
    return f'{h:08x}'
CAST={0:([('am_michael',.55),('hm_omega',.45)],1.04),1:([('af_heart',.6),('hf_alpha',.4)],1.03),2:([('am_puck',.55),('hm_psi',.45)],1.10),3:([('am_fenrir',.6),('am_puck',.4)],1.12),4:([('bf_emma',.7),('af_nicole',.3)],.90)}
def flt(x,kind,f,o=2): return sosfilt(butter(o,np.array(f)/(SR/2),kind,output='sos'),x)
def peak(x,f,g,q=.9):
    w=2*np.pi*f/SR; A=10**(g/40); a=np.sin(w)/(2*q); b0,b1,b2,a0,a1,a2=1+a*A,-2*np.cos(w),1-a*A,1+a/A,-2*np.cos(w),1-a/A; return sosfilt(np.array([[b0/a0,b1/a0,b2/a0,1,a1/a0,a2/a0]]),x)
def comp(x,th=.16,ratio=3.2,at=.004,re=.09):
    e=np.abs(x); env=np.empty_like(e); v=0; ka,kr=np.exp(-1/(at*SR)),np.exp(-1/(re*SR))
    for i,a in enumerate(e): v=ka*v+(1-ka)*a if a>v else kr*v+(1-kr)*a; env[i]=v
    g=np.where(env>th,(th+(env-th)/ratio)/np.maximum(env,1e-6),1); return x*g
# dense and loud like a broadcast (a voice has to stand next to gunfire): brought up to one level, held by a limiter that looks ahead
def level(x,rms=.30):
    for _ in range(3):
        fr=x[:len(x)//480*480].reshape(-1,480); r=np.sqrt((fr**2).mean(1)); a=r[r>r.max()*.12]; x=x*rms/max(1e-6,np.sqrt((a**2).mean())); pk=maximum_filter1d(np.abs(x),int(.006*SR)); x=x*uniform_filter1d(np.minimum(1,.93/np.maximum(pk,1e-6)),int(.004*SR))
    return np.clip(x,-.97,.97)
def trim(x,th=.012):
    i=np.where(np.abs(x)>th)[0]; return x if len(i)==0 else x[max(0,i[0]-int(.03*SR)):min(len(x),i[-1]+int(.10*SR))]
rng=np.random.default_rng(5)
def radio(x):
    x=trim(x/max(1e-6,abs(x).max())); x=flt(x,'high',170); x=peak(x,2700,5.0); x=peak(x,420,-2.0); x=flt(x,'low',7600,3); x=comp(x*.9); x=np.tanh(x*2.2)/1.35; x=comp(x,.22,2.4); n=flt(rng.normal(0,1,len(x)+int(.10*SR)),'band',[500,4200])*.0035; y=np.zeros(len(n)); y[int(.05*SR):int(.05*SR)+len(x)]=x; y=level(y); f=int(.012*SR); y+=n; y[:f]*=np.linspace(0,1,f); y[-f:]*=np.linspace(1,0,f); return y
def shift(x,k): y=resample_poly(x,1000,int(1000*k)); return y     # pitch and speed together
def oracle(x):
    x=trim(x/max(1e-6,abs(x).max())); n=len(x); t=np.arange(n)/SR; low=np.interp(np.arange(n)*.985,np.arange(n),x); a=x+.55*np.roll(low,int(.011*SR))+.40*np.roll(x,int(.019*SR))*np.sin(2*np.pi*31*t); a=flt(a,'high',110); a=peak(a,2900,4.5); a=peak(a,180,4)
    ir=np.exp(-np.arange(int(.7*SR))/(.16*SR))*rng.normal(0,1,int(.7*SR)); ir=flt(ir,'band',[300,5200]); ir/=np.sqrt((ir**2).sum()); w=fftconvolve(np.concatenate([a,np.zeros(int(.45*SR))]),ir)[:n+int(.45*SR)]; a=np.concatenate([a,np.zeros(int(.45*SR))])/max(1e-6,abs(a).max())+.10*w/max(1e-6,abs(w).max())*2; a=comp(a,.2,2.6); a=level(a,.27); f=int(.02*SR); a[-f:]*=np.linspace(1,0,f); return a
norm=lambda s: re.sub(r'[^a-z0-9 ]','',s.lower().replace('-',' ').replace("'",'')).split()
NUM={'90':'ninety','112':'one hundred and twelve','6':'six','5':'five','3':'three','30':'thirty','10':'ten','2':'two','40':'forty','20':'twenty','1':'one','8':'eight','7':'seven','70':'seventy'}
def wer(a,b):
    a=norm(a); b=[w for q in norm(b) for w in NUM.get(q,q).split()]; b=[w for w in b]; d=np.zeros((len(a)+1,len(b)+1),int); d[:,0]=range(len(a)+1); d[0]=range(len(b)+1)
    for i in range(len(a)):
        for j in range(len(b)): d[i+1,j+1]=min(d[i,j+1]+1,d[i+1,j]+1,d[i,j]+(a[i]!=b[j]))
    return d[-1,-1]/max(1,len(a))
if __name__=='__main__':
    os.makedirs(OUT,exist_ok=True); L=lines(); want={f'v_{key(w,t)}.ogg' for w,t in L}; print(len(L),'lines',sum(len(t) for _,t in L),'letters')
    for f in os.listdir(OUT):
        if f.endswith('.ogg') and f not in want: os.remove(OUT+f)
    todo=[(w,t) for w,t in L if '--all' in sys.argv or not os.path.exists(OUT+f'v_{key(w,t)}.ogg')]
    from kokoro_onnx import Kokoro; import sherpa_onnx as so; k=Kokoro(TTS+'kokoro.onnx',TTS+'voices.bin'); mix={w:sum(k.get_voice_style(n)*a for n,a in v) for w,(v,_) in CAST.items()}
    m=glob.glob(ASR+'*encoder.int8.onnx')[0]; rec=so.OfflineRecognizer.from_whisper(encoder=m,decoder=m.replace('encoder','decoder'),tokens=glob.glob(ASR+'*tokens.txt')[0],num_threads=2)
    def hear(y): s=rec.create_stream(); s.accept_waveform(16000,resample_poly(np.concatenate([np.zeros(6000),y,np.zeros(9000)]),2,3).astype(np.float32)); rec.decode_stream(s); return s.result.text.strip()
    tot=0; bad=[]
    for i,(w,t) in enumerate(todo):
        best=None; say=t.replace('ORACLE','Oracle').replace('Stay. In. The circle.','Stay. In. The. Circle!')
        for sp in (1,.93,1.07,.86):
            x,_=k.create(say,voice=mix[w],speed=CAST[w][1]*sp,lang='en-us' if w!=4 else 'en-gb'); y=(oracle if w==4 else radio)(x.astype(np.float64)); h=hear(y); e=wer(t,h)
            if best is None or e<best[0]: best=(e,y,h)
            if e<=.12: break
        e,y,h=best; tot+=len(y)/SR; sf.write(OUT+f'v_{key(w,t)}.ogg',y.astype(np.float32),SR,format='OGG',subtype='VORBIS')
        if e>.12: bad.append((round(e,2),w,t,h))
        if i%20==0: print(i,flush=True)
    print('seconds',round(tot)); [print(b) for b in sorted(bad,reverse=True)]
