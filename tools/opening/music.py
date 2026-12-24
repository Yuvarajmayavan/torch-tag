# The music of the opening, made for exactly these pictures (times.py): two heartbeats, three knocks, strings that climb, the burst, a tune of
# seven notes for the seven letters W-A-R-D-O-O-R on Chennai street drums and brass, four shots, one great chord, and the flight.
# Instruments: the free FluidR3 GM sound bank (MIT) and drums made from scratch (tools/sound).   python3 music.py out.wav
import os,sys,numpy as np,soundfile as sf
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE); sys.path.insert(0,HERE+'/../sound')
from times import *; import score as Z; from score import Band,parai,thavil,ring,urumi,cym,hall; from story import SR,PI2,R,T,nz,bp,lp,hp,env,modes,sweep,drive,pan,put,boom,room,thud
LEN=9.4; new=lambda: np.zeros((int(LEN*SR),2)); st=lambda x,p=0: pan(x,p) if x.ndim==1 else x; A=HERE+'/../../unity/Assets/Resources/Audio/'
def wide(x,d=.011): n=int(d*SR); a=np.concatenate([x,np.zeros(n)]); b=np.concatenate([np.zeros(n),x])*.9; return np.stack([a,b],1)
def ramp(n,a=2.0): return np.linspace(0,1,n)**a
def noise_rise(s,f0,f1,p=2.2):
    # air that gets faster: a band of noise that climbs
    x=nz(s); n=len(x); o=np.zeros(n); k=24; w=n//k+1
    for i in range(k+1): f=f0*(f1/f0)**(i/k); y=bp(x,f*.75,min(f*1.45,19000)); c=np.clip(1-np.abs(np.arange(n)/w-i),0,1); o+=y*c/max(1e-9,np.sqrt((y**2).mean()))
    return o*ramp(n,p)
def sub(s,f0,f1,d,k=2.4): return drive(boom(s,f0,f1,d),k)
def gong(s=3.6): x=modes(s,[58,93,131,176,223,287,361,447,560,713],[1.9,1.6,1.4,1.1,.9,.8,.6,.45,.35,.25],[1,.9,.8,.7,.6,.5,.45,.35,.3,.2],.006); t=T(s); return x*np.minimum(1,t/.06)*.22
def anvil(p=1): return modes(.9,[523*p,1187*p,1874*p,2611*p,3630*p,5120*p],[.16,.12,.09,.06,.04,.02],[1,.8,.7,.5,.35,.2],.003)*.20+bp(nz(.9),2500,9000)*env(int(.9*SR),.0002,.006)*.35
def bell(f): return modes(1.6,[f,f*1.506,f*2.07,f*2.83,f*3.91,f*5.2],[.62,.46,.34,.22,.14,.08],[1,.7,.55,.4,.25,.15],.002)*.24
def slap(f): n=nz(.22); return drive(bp(n,f*.42,f*2.6)*env(len(n),.0004,.020)+bp(n,f*.42,f*1.1)*env(len(n),.0004,.055)*.5,1.6)          # the part of a hit that a small speaker can play
D,M,F,H=new(),new(),new(),new()                # drums (short room), music (great hall), effects, and the hits that everything else makes way for
# ---- the dark: a heart, a breath
def heart(t,v=1): put(F,t,st(sub(.5,74,41,.13)*.55*v)); put(F,t+.15,st(sub(.42,64,38,.10)*.38*v))
for t,v in ((.10,.7),(.78,.7),(1.32,.8),(1.90,1.0),(2.32,1.15),(2.66,1.3),(2.90,1.5)): heart(t,v)
for i,k in enumerate(KNOCK):
    v=(1,1.05,1.5)[i]; x=thud(82 if i<2 else 70,1.0,1.25)+.5*np.roll(thud(131,1.0,.8),int(.003*SR)); x=drive(x/np.abs(x).max(),1.9)*.95*v; n=modes(1.4,[212,341,527,811,1240,1890],[.42,.34,.26,.18,.10,.05],[1,.8,.7,.5,.35,.2],.002)*.15*v      # wood, and the ring that struck it
    put(F,k,st(x,(-.35,.35,0)[i])); put(F,k,wide(n)); put(F,k,st(sub(1.1,96 if i<2 else 110,36,.26)*(.50,.55,.95)[i]))
    if i==2: put(F,k+.012,st(drive(thud(94,.9,1.2),1.2)*.30,-.5)); put(F,k,st(gong(2.6)*.8))
for t,p in ((1.98,780),(2.09,640),(2.20,520)): put(F,t,st(modes(.3,[p,p*2.17,p*3.4,p*5.1],[.045,.03,.02,.01],[1,.7,.5,.3])*.26+np.pad(thud(170,.2,.6)*.16,(0,int(.1*SR))),.1))     # the bolts of the lock
class Orchestra:
    # more players than one MIDI cable has channels
    def __init__(s): s.p=[]
    def play(s,*a): s.p.append(a); return s
    def render(s,sec):
        o=0
        for i in range(0,len(s.p),14): q=Band(60); [q.play(*a) for a in s.p[i:i+14]]; o=o+q.render(sec)
        return o
b=Orchestra(); b.play(43,104,0,[(0,1.7,'D1',52),(1.6,1.47,'D1',84),(2.2,.86,'A1',88)]).play(48,96,-.2,[(.25,2.8,['D2','A2'],44),(1.7,1.36,['D3','Eb3'],66)]).play(52,84,.1,[(1.62,1.44,['D3','Ab3'],62)]).play(91,58,0,[(0,3.0,['D2','D3'],50)])
b.play(44,112,-.35,[(1.72,1.34,['D4','Eb4'],70,-3),(2.16,.90,['A4','Bb4'],82,-4),(2.52,.54,['D5','Eb5'],96,-5),(2.78,.28,['A5','Bb5'],108,-5)]).play(44,104,.35,[(1.94,1.12,['F#4','G4'],74,-3),(2.36,.70,['C5','C#5'],90,-4),(2.68,.38,['F5','F#5'],102,-5)])
s=T(1.36); sw=np.zeros(len(s))
for d in(-.13,0,.11): f=73.4*2**(2.0*(s/1.36)**1.7+d/12); sw+=2*np.mod(np.cumsum(f)/SR,1)-1
sw=lp(sw,2600)*ramp(len(s),1.6)*(.62+.38*np.sign(np.sin(PI2*np.cumsum(7+17*(s/1.36)**2)/SR)))*.085; put(M,1.70,wide(sw)); put(F,1.72,wide(noise_rise(1.34,260,9000)*.055)); a=1.95
while a<3.00: u=(a-1.95)/1.05; put(D,a,st(thavil(.25+.75*u),-.2+.4*(int(a*50)%2)),.55); put(D,a+.02,st(parai(.2+.6*u),.4),.35); a+=.16-.105*u
# ---- the doors burst open
X=BURST; put(F,X,st(sub(2.2,165,31,.46,3.2)*1.15)); put(F,X,wide(slap(1150)*2.6)); put(F,X+.03,wide(slap(800)*1.6)); put(F,X,wide(bp(nz(1.6),180,2600)*env(int(1.6*SR),.001,.16)*.42)); put(F,X,wide(hp(nz(2.4),2400)*env(int(2.4*SR),.001,.55)*.17)); put(F,X,st(gong(4.0)*1.0)); put(F,X+.004,wide(drive(thud(61,1.2,1.3),1.4)*.55))
for d,p in((0,-.5),(.009,.45),(.017,0)): put(D,X+d,st(thavil(1.25),p),1.0); put(D,X+d*1.4,st(parai(1.2,.94),-p),.7)
put(F,X+.13,wide(modes(1.3,[97,163,241,388,610],[.32,.26,.2,.14,.08],[1,.8,.7,.5,.3])*.30)); w=noise_rise(.62,240,5200,1.2)[::-1]; put(F,X+.02,wide(w*.085))
# ---- seven letters, seven notes
g=BEAT/4; TUNE=['D4','F4','G4','A4','C5','C5','D5']; oc=lambda p,k: p[:-1]+str(int(p[-1])+k)
b.play(42,112,-.30,[(X+BEAT*.5+i*g,g*.80,p,82+22*(i%4==0)) for i,p in enumerate(['D3','D3','D3','F3','D3','D3','E3','C#3']*3) if X+BEAT*.5+i*g<CHORD-.02]).play(41,104,.30,[(X+BEAT*.5+i*g,g*.80,p,76+22*(i%4==0)) for i,p in enumerate(['D4','A3','D4','F4','D4','A3','E4','C#4']*3) if X+BEAT*.5+i*g<CHORD-.02])
b.play(43,120,0,[(X,1.0,['D1','D2'],122)]+[(X+BEAT*2+i*BEAT/2,BEAT*.40,'D2',104) for i in range(7)]).play(58,116,.05,[(X,1.15,['D1','D2'],124,-1)]).play(57,118,-.15,[(X,1.05,['D2','A2','D3'],122,-1)]).play(61,112,.15,[(X,.9,['D3','F3','A3','D4'],120,-1)]).play(52,92,0,[(X,1.2,['D4','A4','D5'],116)])
b.play(61,122,-.10,[(h,(BEAT*.44 if i<6 else .40),[p,oc(p,-1)],104+3*i,-.5) for i,(h,p) in enumerate(zip(HIT,TUNE))]).play(60,112,.25,[(h,(BEAT*.44 if i<6 else .40),[oc(p,-1),oc(p,-2)],104+3*i) for i,(h,p) in enumerate(zip(HIT,TUNE))]).play(56,104,.10,[(h,(BEAT*.40 if i<6 else .40),p,92+4*i) for i,(h,p) in enumerate(zip(HIT,TUNE)) if i>2]).play(48,96,0,[(h,BEAT*.5,[p,oc(p,1)],86+4*i) for i,(h,p) in enumerate(zip(HIT,TUNE))])
for i,h in enumerate(HIT):
    v=.80+.05*i if i<6 else 1.45; pn=(-.55,0,.55,-.55,-.2,.2,.55)[i]; put(H,h,st(sub(.9,150,44,.17 if i<6 else .46,2.8)*.62*v)); put(H,h,st(thavil(1.1*v),pn*.4),.95); put(H,h+.006,st(parai(1.1*v,.97),-.5),.62); put(H,h+.011,st(parai(1.0*v,1.08),.5),.55); put(D,h-g*.98,st(parai(.55*v,1.1),.35),.5); put(D,h-g*.5 if i%2 else h-g*.66,st(ring(.7*v),-.3),.45)
    put(H,h,wide(slap(1500+90*i)*1.55*v)); put(H,h,st((bell(293.7) if i==4 else bell(349.2)) if i in(4,5) else anvil(.62+.07*i)*(.8 if i<6 else 1.3),pn),.85); put(H,h,wide(bp(nz(.5),260,3200)*env(int(.5*SR),.0006,.045)*.24*v))
put(H,HIT[6],wide(hp(nz(1.8),2600)*env(int(1.8*SR),.001,.42)*.13)); put(H,HIT[0]-.30,wide(noise_rise(.28,500,6500,1.6)*.045))
# ---- four shots into the letters
gun,_=sf.read(A+'g_rifle1.ogg'); gun=gun if gun.ndim>1 else np.stack([gun,gun],1)
for i,h in enumerate(SHOT): put(H,h,gun[:int(.40*SR)]*(.95+.09*i)); put(H,h+.012,st(modes(.5,[f*(1.0+.07*i) for f in(1720,2690,3910,5230)],[.09,.06,.04,.02],[1,.7,.5,.3])*.24,(.6,.45,-.5,-.65)[i]))
# ---- the great chord
C=CHORD; b.play(43,124,0,[(C,1.9,['D1','D2'],126)]).play(58,120,0,[(C,1.7,['D1','D2','A2'],126)]).play(57,120,-.2,[(C,1.6,['D3','A3','D4'],124)]).play(61,122,.15,[(C,1.5,['D4','F4','A4','D5'],122)]).play(60,112,.3,[(C,1.6,['A3','D4','F4'],120)]).play(56,108,-.05,[(C,1.3,['A4','D5'],114)]).play(48,118,-.1,[(C,2.1,['D3','A3','D4','F4','A4','D5'],116)]).play(52,116,.1,[(C,2.2,['D3','A3','D4','F4','A4','D5'],120)]).play(47,120,0,[(C-.22+i*.037,.05,'D2',70+9*i) for i in range(6)]+[(C,1.2,['D2','D1'],127)]).play(19,64,0,[(C,1.5,['D2','D3'],96)])
put(H,C,st(sub(3.2,140,29,1.05,3.0)*1.25)); put(H,C,wide(slap(1250)*3.4)); put(H,C,st(gong(4.6)*1.6)); put(H,C,wide(hp(nz(2.8),2200)*env(int(2.8*SR),.001,.70)*.20)); put(H,C-.20,wide(cym(.20,.8)[:int(.2*SR)]))
for d,p in((0,-.6),(.008,.55),(.015,0),(.022,-.2)): put(H,C+d,st(thavil(1.35),p),1.0); put(H,C+d*1.3,st(parai(1.3,.92+.05*p),-p),.75)
heart(6.05,.9); heart(6.42,1.0)
# ---- through the door
b.play(44,112,-.3,[(6.28,1.14,['D5','A5'],78,-2),(6.62,.80,['D6','F#5'],96,-4)]).play(44,104,.3,[(6.42,1.0,['F#5','A5'],84,-3)]).play(52,104,0,[(6.60,.82,['D4','A4','D5','F#5'],96)]); L0=.92; put(F,WHITE-L0,wide(noise_rise(L0,220,11000,2.2)*.24)); s=T(L0); f=55*2**(2.6*(s/L0)**2.0); put(M,WHITE-L0,wide(lp(sum(2*np.mod(np.cumsum(f*2**(d/12))/SR,1)-1 for d in(-.1,.1)),2400)*ramp(len(s),2)*.075))
door,_=sf.read(A+'door_burst.ogg'); door=door if door.ndim>1 else np.stack([door,door],1); put(F,6.70,door[:int(1.2*SR)]*.38)
put(H,WHITE,st(sub(1.9,120,33,.50,2.6)*1.25)); put(H,WHITE,wide(hp(nz(2.0),2800)*env(int(2.0*SR),.002,.50)*.15)); put(H,WHITE,st(thavil(1.2),-.3),.8); put(H,WHITE+.01,st(thavil(1.1),.4),.7); b.play(14,92,.1,[(WHITE,1.8,['D5','A5','D6'],92)]).play(48,104,0,[(WHITE,1.0,['D3','A3','D4','F#4','A4'],84)]).play(52,100,0,[(WHITE,1.1,['D4','A4','D5','F#5'],92)]).play(11,84,-.1,[(WHITE+.03,1.6,['D6','F#6','A6'],72)])
M+=b.render(LEN)[:len(M)]*1.0
def n(x,k): return hall(x,*k)[:len(x)]
def rms(x): return np.sqrt((x**2).mean())
def line(*q): return np.interp(np.arange(len(M))/SR,[a for a,_ in q],[b for _,b in q])[:,None]
way=np.ones(len(M)); tt=np.arange(len(M))/SR                                                             # everything else makes way for the hits
for h in HIT+[CHORD]: way=np.minimum(way,np.interp(tt,[h-.062,h-.018,h+.050,h+.170],[1,.17,.22,.95]))
way=np.minimum(way,np.interp(tt,[SHOT[0]-.03,SHOT[0],SHOT[3]+.03,CHORD],[1,.20,.20,.55]))[:,None]
air=np.interp(tt,[BURST-.075,BURST-.062,BURST-.0008,BURST],[1,.02,.02,1])[:,None]                         # one moment without air before the doors burst
bed=line((0,1),(BURST,1),(BURST+.25,1),(BURST+.8,.62),(CHORD-.01,.70),(CHORD,1.05),(CHORD+.35,.80),(6.45,.42),(FLY,.50),(7.0,1.0),(WHITE-.03,1.75),(WHITE,.95),(LEN,.95))
mix=(n(M,(2.2,.36))*.105/rms(M)*bed*way+n(D,(.7,.18))*.062/rms(D)*way+n(F,(1.2,.24))*.105/rms(F)*(.35+.65*way))*air+n(H,(.75,.20))*.150/rms(H); mix=hp(mix.T,26).T
# a phone's speaker cannot play the deepest notes: their overtones are added, so that they are heard there, too
lo=lp(mix.mean(1),110); h=bp(np.tanh(lo*5),150,520); mix+=wide(h*.30,.0004)[:len(mix)]
e=np.sqrt(np.convolve((mix**2).mean(1),np.ones(int(.05*SR))/int(.05*SR),'same')); g_=np.minimum(1,(.40/np.maximum(e,1e-6))**.35); k=np.exp(-np.arange(int(.12*SR))/(.04*SR)); g_=np.convolve(g_,k/k.sum(),'same'); mix=mix*g_[:,None]; mix=np.tanh(mix*1.55)/np.tanh(1.55); mix/=np.abs(mix).max()/.97; fo=int(1.0*SR); mix[-fo:]*=np.linspace(1,0,fo)[:,None]**1.5
sf.write(sys.argv[1],mix.astype(np.float32),SR,subtype='PCM_24'); print('ok',len(mix)/SR,'s, loud',rms(mix),'peak',np.abs(mix).max())
for a_,b_ in((0,.44),(.45,1),(1,1.55),(1.55,2.1),(2.1,3.03),(3.03,3.1),(3.1,3.9),(3.95,5.24),(5.24,5.66),(5.67,6.6),(6.6,7.4),(7.4,9.4)): y=mix[int(a_*SR):int(b_*SR)]; print('%.2f-%.2f  loud %.3f  peak %.2f'%(a_,b_,rms(y),np.abs(y).max()))
