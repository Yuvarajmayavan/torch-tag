# Speaks every line of the game and saves it as unity/Assets/Resources/Voice/v_<key>.ogg. Text to speech: Kokoro-82M (Apache
# 2.0) through kokoro-onnx (MIT). Each person has their own mix of voices. In missions they are on the radio, in films they stand in
# a place, Vedha lives in the walls, and old recordings sound old. Tamil words are given as sounds (SAY). A small speech recogniser listens to each result, and unclear ones are spoken again.
#   python3 make.py [--all]      needs kokoro.onnx and voices.bin in $TTS, a sherpa-onnx whisper model in $ASR
import re,os,sys,glob,numpy as np,soundfile as sf
from scipy.signal import butter,sosfilt,resample_poly,fftconvolve
from scipy.ndimage import maximum_filter1d,uniform_filter1d
H=os.path.dirname(os.path.abspath(__file__)); R=H+'/../../unity/Assets/'; OUT=R+'Resources/Voice/'; TTS=os.environ.get('TTS','/tmp/tts/'); ASR=os.environ.get('ASR','/tmp/asr/sherpa-onnx-whisper-base.en/')
SR=24000
LET='YNAVOLPCKB'          # the letters in front of the words: Yuva, aNitha, Arjun, Veera, vedha (O), Leo, major Pandi, Core, Kanmani, a child (B)
# every line with the place it is heard in: radio, room (the squad stands beside you), or the set of the film
def lines():
    L=[]; rd=lambda f: open(R+f'Scripts/Runtime/{f}.cs',encoding='utf8').read(); pat=r'(?<![A-Za-z])(['+LET+r'])\("((?:[^"\\]|\\.)*)"\)'
    for m in re.finditer(pat,rd('StoryEnd')): L.append((LET.index(m[1]),m[2],'room'))
    s=rd('Story'); early=s.index('title = "THE WATCHMAN"')
    for m in re.finditer(pat,s): L.append((LET.index(m[1]),m[2],'mild' if m.start()<early else 'radio'))
    for row in rd('FilmScripts').split('\n'):
        p=re.search(r'(?<![A-Za-z])S\("(\w+)"\)',row); p=p[1] if p else 'black'
        for m in re.finditer(pat,row): L.append((LET.index(m[1]),m[2],'radio' if m[2].startswith('Control to') else 'mild' if m[2] in('Good evening. The doors are locked. The lights are off. You are alone in the house.','Good night, seven.') else p))
    for m in re.finditer(r'(?<![A-Za-z])L\((\d), ((?:"(?:[^"\\]|\\.)*"(?:, )?)+)\)',rd('Voice')):
        for t in re.findall(r'"((?:[^"\\]|\\.)*)"',m[2]): L.append((int(m[1]),t,'radio'))
    for f in glob.glob(R+'Scripts/Runtime/*.cs'):
        for m in re.finditer(r'new Line\((\d), "((?:[^"\\]|\\.)*)"\)',open(f,encoding='utf8').read()):
            if m[2]: L.append((int(m[1]),m[2],'radio'))
    out=[];seen=set()
    for x in L:
        if x[:2] not in seen: seen.add(x[:2]); out.append(x)
    return out
def key(w,t):
    h=2166136261
    for b in f'{w}|{t}'.encode(): h=((h^b)*16777619)&0xffffffff
    return f'{h:08x}'
VE=[('bf_emma',.62),('af_nicole',.38)]
CAST={0:([('am_michael',.50),('hm_omega',.50)],1.02),1:([('af_heart',.55),('hf_alpha',.45)],1.02),2:([('am_puck',.52),('hm_psi',.48)],1.09),3:([('am_fenrir',.6),('am_puck',.4)],1.12),4:(VE,.92),5:([('am_liam',.50),('hm_psi',.50)],.95),6:([('am_onyx',.42),('hm_omega',.38),('bm_george',.20)],.90),7:(VE,.88),8:([('af_sky',.45),('hf_beta',.55)],.80),9:([('af_bella',.5),('hf_beta',.5)],.74)}
# Tamil words and names as they are spoken (IPA); an English reader would get them wrong
SAY={'anna':'ˈʌnnɑː','appa':'ˈʌppɑː','amma':'ˈʌmmɑː','paati':'pˈɑːtti','kosu':'kˈosuː','aiyo':'aɪjˈoː','murungai':'mˈʊɾʊŋɡaɪ','vedhalam':'vˈeɪðɑːlʌm','vedha':'vˈeɪðɑː','chakravyuham':'tʃˌʌkɹəvjˈuːhʌm','mahabharatam':'mˌʌhɑːbˈɑːɹəðʌm','abhimanyu':'ˌʌbɪmˈʌnjuː','abhi':'ˈʌbi','kanmani':'kˈʌnmʌni','yuvaraj':'jˈʊvʌɹˌɑːdʒ','yuva':'jˈʊvʌ','veera':'vˈiːɹʌ','pandi':'pˈɑːndi','deepavali':'dˌiːpɑːvˈʌli','anitha':'ʌnˈɪðɑː','arjun':'ˈɑːɹdʒʊn','chennai':'tʃˈɛnnaɪ','crore':'kɹˈɔːɹ','vikram':'vˈɪkɹʌm'}
# how some lines are spoken: speed, and a pause after the first sentence is made with dots in the text itself
SLOW={'Her name was Kanmani':.90,'She lit the first':.88,'After that, only':.93,'It said: let me in':.93,'I do not deserve it':.88,'I have heard it every day':.95,'On this radio':.82,'That is not why he died':.92,'...Not funny':.86,'Every day I look':.92,'When Abhi was small':.93,'At Door Six I said':.92,'I will not be late':.88,'Because it is home':.92,'So the king stood':.92,'Then tell us about her':.88,'It was the only copy':.90,'Can you... play':.86,'I only wanted to go home':.84,'Thank you, Abhimanyu':.84,'He spoke':.80,'Closer than you think':.86,'Hello, seven':.86,'Good night, seven':.90,'...I know':.85,'And he will':.92,'One tale told':.88,'...Abhi?':.90,'...Do that again':.88,'Then why do I feel sad':.90,'I never said which ten':.95,'Seven... look at':.92}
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
def rev(x,sec,wet,band=(300,5200),pre=.012):
    n=int(sec*2.2*SR); ir=np.exp(-np.arange(n)/(sec*.38*SR))*rng.normal(0,1,n); ir=flt(ir,'band',list(band)); ir/=np.sqrt((ir**2).sum()); d=np.concatenate([x,np.zeros(int(min(1.1,sec*1.3)*SR))]); w=fftconvolve(np.concatenate([np.zeros(int(pre*SR)),d]),ir)[:len(d)]; k=np.sqrt((x**2).mean())/max(1e-6,np.sqrt((w**2).mean())); return d+w*k*wet
# a person in a place: no radio, less squeezed, the place answers
PLACE={'room':(.32,.20,(260,5200)),'home':(.75,.17,(220,4200)),'six':(1.0,.27,(280,5600)),'sixb':(1.0,.24,(280,5600)),'van':(.20,.26,(420,3600)),'dawn':(.45,.07,(300,3800)),'black':(1.4,.20,(250,5000)),'speaker':(.4,.12,(300,5000))}
def person(x,place,rms=.23):
    x=trim(x/max(1e-6,abs(x).max())); x=flt(x,'high',85); x=peak(x,3100,3.0); x=peak(x,260,1.5); x=comp(x,.20,2.2); x=rev(x,*PLACE.get(place,PLACE['room'])); x=level(x,rms); f=int(.02*SR); x[-f:]*=np.linspace(1,0,f); return x
# breath instead of a voice: the shape of the sound stays, the tone goes
def whisper(x,k=.80):
    n,h=1024,256; w=np.hanning(n); X=np.pad(x,(n,n)); fr=np.stack([X[i:i+n]*w for i in range(0,len(X)-n,h)]); F=np.fft.rfft(fr,axis=1); lm=np.log(np.abs(F)+1e-5); c=np.fft.irfft(lm,axis=1); c[:,26:-25]=0; env=np.exp(np.fft.rfft(c,axis=1).real); N=np.fft.rfft(rng.normal(0,1,fr.shape)*w,axis=1); Y=N/np.maximum(np.abs(N),1e-6)*env; y=np.zeros(len(X)); q=np.fft.irfft(Y,axis=1)*w
    for i in range(len(q)): y[i*h:i*h+n]+=q[i]
    y=y[n:n+len(x)]; y=flt(y,'high',420); y*=np.sqrt((x**2).mean())/max(1e-6,np.sqrt((y**2).mean())); return y*k+x*(1-k)
def tape(x,wow=.006,crackle=1,band=(280,3600)):      # an old recording
    x=trim(x/max(1e-6,abs(x).max())); t=np.arange(len(x))/SR; x=np.interp(np.arange(len(x))+wow*SR*(.6*np.sin(2*np.pi*.9*t)+.4*np.sin(2*np.pi*2.7*t))*.35,np.arange(len(x)),x); x=flt(x,'band',list(band),3); x=np.tanh(x*2.6)/1.6; n=len(x)+int(.35*SR); y=np.zeros(n); y[int(.15*SR):int(.15*SR)+len(x)]=x; y=level(y,.22); y+=flt(rng.normal(0,1,n),'band',[900,5200])*.010*crackle; p=rng.random(n)<.0011*crackle; y+=flt(p*rng.normal(0,1,n),'band',[700,6000])*.55; f=int(.05*SR); y[:f]*=np.linspace(0,1,f); y[-f:]*=np.linspace(1,0,f); return np.clip(y,-.97,.97)
def mild(x):                                          # the friendly assistant of the first missions: clean, close, only a little doubled
    x=trim(x/max(1e-6,abs(x).max())); a=x+.16*np.roll(x,int(.013*SR)); a=flt(a,'high',120); a=peak(a,3000,4.5); a=comp(a,.2,2.6); a=rev(a,.35,.08); a=level(a,.27); f=int(.02*SR); a[-f:]*=np.linspace(1,0,f); return a
def many(x):                                          # from every home in the city at once
    y=np.zeros(len(x)+int(.7*SR)); 
    for i in range(14): d=int(rng.uniform(0,.20)*SR); q=resample_poly(x,1000,int(1000*rng.uniform(.95,1.05))); q=flt(q,'band',[rng.uniform(250,500),rng.uniform(3000,6000)]); q=q[:len(y)-d]; y[d:d+len(q)]+=q*rng.uniform(.4,.8)
    y[:len(x)]+=x*2.0; return rev(y,1.6,.30)
def sound(w,t,p,x):
    x=x.astype(np.float64)
    if w==4: x=mild(x) if p=='mild' else level(many(trim(x/max(1e-6,abs(x).max()))),.27) if t.startswith('Thank you, Abh') else oracle(x); return x
    if w==7: return tape(oracle(x),.010,1.6,(300,3300))
    if w==8: return tape(shift(x,1.23),.008,.8,(260,4600))
    if w==9: return person(shift(x,1.24),'room',.20)
    if w==6: x=shift(x,.955)
    if w==5: x=whisper(trim(x/max(1e-6,abs(x).max())),.86 if t.startswith('Anna. Don') else .30 if p in('radio','room') else .4)
    return radio(x) if p in('radio','mild') else person(x,p)
norm=lambda s: re.sub(r'[^a-z0-9 ]','',s.lower().replace('-',' ').replace("'",'')).split()
NUM={'90':'ninety','112':'one hundred and twelve','6':'six','5':'five','3':'three','30':'thirty','10':'ten','2':'two','40':'forty','20':'twenty','1':'one','8':'eight','7':'seven','70':'seventy'}
def wer(a,b):
    a=norm(a); b=[w for q in norm(b) for w in NUM.get(q,q).split()]; b=[w for w in b]; d=np.zeros((len(a)+1,len(b)+1),int); d[:,0]=range(len(a)+1); d[0]=range(len(b)+1)
    for i in range(len(a)):
        for j in range(len(b)): d[i+1,j+1]=min(d[i,j+1]+1,d[i+1,j]+1,d[i,j]+(a[i]!=b[j]))
    return d[-1,-1]/max(1,len(a))
PH=['blanket','ticket','garden','signal','rabbit']
def spoken(k,t,lang):                                 # the sentence as sounds, Tamil words put in by hand
    say=t.replace('Stay. In. The circle!','Stay. In. The. Circle!').replace('ARJUN!','Arjun!').replace('V. Veera.','V! Veera.').replace(' V for',' V for'); used=[]
    def hold(m):
        w=m[0].lower()
        if w not in SAY or len(used)>=len(PH): return m[0]
        used.append(w); return PH[len(used)-1]
    q=re.sub(r"[A-Za-z]+",hold,say); ph=k.tokenizer.phonemize(q,lang)
    for i,w in enumerate(used): p=k.tokenizer.phonemize(PH[i],lang).strip(' .'); assert p in ph,(t,PH[i],p,ph); ph=ph.replace(p,SAY[w],1)
    return ph
def main():
    os.makedirs(OUT,exist_ok=True); L=lines(); want={f'v_{key(w,t)}.ogg' for w,t,_ in L}; print(len(L),'lines',sum(len(t) for _,t,_ in L),'letters')
    # lines spoken by real people (real.py) stay as they are
    book=H+'/real.txt'; mine=set(open(book).read().split()) if os.path.exists(book) else set()
    for f in os.listdir(OUT):
        if f.endswith('.ogg') and f not in want: os.remove(OUT+f)
    only=[a for a in sys.argv[1:] if not a.startswith('--')]; todo=[(w,t,p) for w,t,p in L if key(w,t) not in mine and ('--all' in sys.argv or not os.path.exists(OUT+f'v_{key(w,t)}.ogg') or any(o in t for o in only))]
    from kokoro_onnx import Kokoro; import sherpa_onnx as so; k=Kokoro(TTS+'kokoro.onnx',TTS+'voices.bin'); mix={w:sum(k.get_voice_style(n)*a for n,a in v) for w,(v,_) in CAST.items()}
    m=glob.glob(ASR+'*encoder.int8.onnx')[0]; rec=so.OfflineRecognizer.from_whisper(encoder=m,decoder=m.replace('encoder','decoder'),tokens=glob.glob(ASR+'*tokens.txt')[0],num_threads=2)
    def hear(y): s=rec.create_stream(); s.accept_waveform(16000,resample_poly(np.concatenate([np.zeros(6000),y,np.zeros(9000)]),2,3).astype(np.float32)); rec.decode_stream(s); return s.result.text.strip()
    def ref(t): return ' '.join(w for w in re.findall(r"[A-Za-z0-9'\-]+",t) if w.lower() not in SAY)       # its Tamil is not good enough to judge
    tot=0; bad=[]
    for i,(w,t,p) in enumerate(todo):
        best=None; lang='en-us' if w not in(4,7) else 'en-gb'; ph=spoken(k,t,lang); sl=next((v for q,v in SLOW.items() if q in t),1)
        for sp in (1,.94,1.06,.88):
            x,_=k.create(ph,voice=mix[w],speed=CAST[w][1]*sp*sl,lang=lang,is_phonemes=True); y=sound(w,t,p,x); h=hear(y); e=wer(ref(t),h) if len(ref(t).split())>1 else 0; miss=sum(1 for q in norm(ref(t)) if q not in [NUM.get(z,z) for z in norm(h)])/max(1,len(norm(ref(t)))); e=min(e,miss)
            if best is None or e<best[0]: best=(e,y,h)
            if e<=.12: break
        e,y,h=best; tot+=len(y)/SR; sf.write(OUT+f'v_{key(w,t)}.ogg',y.astype(np.float32),SR,format='OGG',subtype='VORBIS')
        if e>.12: bad.append((round(e,2),w,t,h))
        if i%20==0: print(i,flush=True)
    print('seconds',round(tot)); [print(b) for b in sorted(bad,reverse=True)]
if __name__=='__main__': main()
