# The air of the harbour: small waves against quay and boats, ropes that creak now and then, a boat engine far out. No birds.
#   python3 harbour.py   -> unity/Assets/Resources/Audio/harbour_loop.ogg  (a loop of 20 s without a seam)
import os,numpy as np,soundfile as sf
from scipy.signal import butter,sosfilt
S=44100; T=20; X=4; n=S*(T+X); R=np.random.default_rng(7); H=os.path.dirname(os.path.abspath(__file__)); t=np.arange(n)/S
def band(x,a,b,k=2): return sosfilt(butter(k,[a,b],'band',fs=S,output='sos'),x)
def slow(f,seed): r=np.random.default_rng(seed); m=int(T*f)+1; p=r.uniform(0,1,m); q=np.interp(np.arange(n)/S*f%(m-1),np.arange(m),np.append(p[:-1],p[0])); return np.convolve(q,np.hanning(int(S*.4)),'same')/np.hanning(int(S*.4)).sum()
out=np.zeros((n,2))
for c in range(2):
    w=R.standard_normal(n); sea=band(w,90,520,1)*(.35+.9*slow(.23,3+c)**1.6)+.42*band(w,500,1700,1)*(.12+slow(.31,9+c)**2.4); out[:,c]+=sea*.9
for i in range(26):       # laps: a short round slap of water, each a little different
    a=R.uniform(0,T); d=R.uniform(.22,.55); m=int(S*d); e=np.sin(np.pi*np.linspace(0,1,m)**.55)**2; f0=R.uniform(260,620); s=band(R.standard_normal(m+400),f0*.7,f0*1.7,2)[400:]*e*R.uniform(.12,.32); g=R.uniform(.25,.75); k=int(a*S); out[k:k+m,0]+=s*(1-g); out[k:k+m,1]+=s*g
for a,f,g in((3.1,118,.4),(9.7,96,.65),(15.2,131,.3)):     # a rope takes the weight of a boat
    m=int(S*1.1); q=np.linspace(0,1,m); s=np.sin(2*np.pi*np.cumsum(f*(1+.25*q)+7*np.sin(2*np.pi*11*q))/S); s=np.sign(s)*np.abs(s)**.6; s=band(s*(np.random.default_rng(int(a*10)).random(m)*.6+.4),180,900)*np.sin(np.pi*q)**1.5*.05; k=int(a*S); out[k:k+m,0]+=s*(1-g); out[k:k+m,1]+=s*g
ph=2*np.pi*3.35*t; put=np.maximum(0,np.sin(ph))**6*np.sin(2*np.pi*58*t); put=band(put,40,210,2)*(.5+.5*np.sin(2*np.pi*t/T*1))*.10; out+=put[:,None]*np.array([.8,.55])
f=S*X; k=np.linspace(0,1,f)[:,None]; o=out[:S*T].copy(); o[:f]=out[:f]*np.sqrt(k)+out[S*T:S*T+f]*np.sqrt(1-k); o*=.030/np.sqrt((o**2).mean()); print('loudness',np.sqrt((o**2).mean()),'highest',np.abs(o).max()); sf.write(H+'/../../unity/Assets/Resources/Audio/harbour_loop.ogg',o.astype(np.float32),S,format='OGG',subtype='VORBIS')
