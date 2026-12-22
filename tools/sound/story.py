# The sounds of the story, all made from scratch: knocks and taps, the old door, crackers far away, an auto, a small lamp going out.
#   python3 story.py [name ...]        writes unity/Assets/Resources/Audio/<name>.ogg
import numpy as np,soundfile as sf,os,sys
from scipy.signal import butter,sosfilt,fftconvolve,resample_poly
SR=44100; O=os.path.dirname(os.path.abspath(__file__))+'/../../unity/Assets/Resources/Audio/'; R=np.random.default_rng(11); PI2=2*np.pi
def T(s): return np.arange(int(s*SR))/SR
def nz(s): return R.normal(0,1,int(s*SR))
def bp(x,a,b,o=2): return sosfilt(butter(o,[a/(SR/2),min(.99,b/(SR/2))],'band',output='sos'),x)
def lp(x,f,o=2): return sosfilt(butter(o,min(.99,f/(SR/2)),'low',output='sos'),x)
def hp(x,f,o=2): return sosfilt(butter(o,f/(SR/2),'high',output='sos'),x)
def env(n,a,d,p=1): t=np.arange(n)/SR; return np.minimum(1,t/max(1e-5,a))*np.exp(-np.maximum(0,t-a)/d)**p
def modes(s,fs,ds,gs,jit=.004): t=T(s); return sum(g*np.sin(PI2*f*(1+R.normal(0,jit))*t+R.random()*6)*np.exp(-t/d) for f,d,g in zip(fs,ds,gs))
def sweep(s,f0,f1,p=1): t=T(s); f=f0+(f1-f0)*(t/s)**p; return np.sin(PI2*np.cumsum(f)/SR)
def room(x,sec,wet,a=250,b=6000,st=True,pre=.008):
    n=int(sec*2.4*SR); out=[]
    for c in range(2 if st else 1): ir=np.exp(-np.arange(n)/(sec*.36*SR))*R.normal(0,1,n); ir=bp(ir,a,b); ir/=np.sqrt((ir**2).sum()); d=np.concatenate([x if x.ndim==1 else x[:,c],np.zeros(int(sec*1.5*SR))]); w=fftconvolve(np.concatenate([np.zeros(int(pre*SR)),d]),ir)[:len(d)]; out.append(d+w*wet)
    return np.stack(out,1) if st else out[0]
def put(L,at,x,g=1):
    i=int(max(0,at)*SR); n=min(len(x),len(L)-i)
    if n>0:
        if L.ndim==2 and x.ndim==1: L[i:i+n]+=x[:n,None]*g
        else: L[i:i+n]+=x[:n]*g
def pan(x,p): return np.stack([x*np.cos((p+1)*np.pi/4),x*np.sin((p+1)*np.pi/4)],1)*1.2
def drive(x,k): return np.tanh(x*k)/np.tanh(k)
def fin(x,peak=.9,fade=.02): x=x/max(1e-9,np.abs(x).max())*peak; n=int(fade*SR); x[-n:]=(x[-n:].T*np.linspace(1,0,n)).T; return x
S={}
def sound(f): S[f.__name__]=f; return f
# ---- wood, iron, glass
def thud(f=92,s=.6,hard=1): return modes(s,[f,f*1.63,f*2.41,f*3.3,f*4.6,f*6.9],[.11,.075,.05,.035,.02,.012],[1,.8,.55,.40*hard,.28*hard,.16*hard])+bp(nz(s),700,4200)*env(int(s*SR),.0004,.006)*.9*hard+lp(nz(s),260)*env(int(s*SR),.001,.03)*2.2
@sound
def knock(): x=thud(104,.7,1.1)+.35*np.roll(thud(150,.7,.7),int(.004*SR)); x+=modes(.7,[1180,1790],[.02,.014],[.12,.08]); return fin(room(drive(x/np.abs(x).max(),1.6),.55,.42,160,5200),.97)
@sound
def tap3(): x=modes(.25,[420,980,1650,2500],[.022,.016,.010,.006],[.8,1,.55,.3])+bp(nz(.25),1400,5200)*env(int(.25*SR),.0003,.004)*1.1; x=bp(x,350,3600); return fin(drive(x/np.abs(x).max(),2.2),.9)
@sound
def glass(): x=modes(.5,[1450,2380,3720,5230,7100],[.045,.032,.02,.012,.007],[1,.7,.45,.25,.12])+modes(.5,[210,330],[.03,.02],[.9,.5])+bp(nz(.5),2500,9000)*env(int(.5*SR),.0002,.0025)*.8; return fin(room(x,.12,.10,900,8000),.95)
@sound
def door_open():
    n=2.4; L=np.zeros(int(n*SR)); put(L,0,modes(.4,[610,1330,2210,3150],[.05,.035,.02,.012],[1,.8,.6,.3])*.55); put(L,.09,thud(120,.4,.8)*.35); put(L,.16,modes(.3,[480,1120,1990],[.04,.03,.02],[1,.7,.4])*.40)      # the bolt
    t=T(1.9); f=np.interp(t,[0,.25,.6,.95,1.3,1.9],[118,176,152,214,168,96])*(1+.02*np.sin(PI2*5.3*t)); ph=np.cumsum(f)/SR; g=(np.mod(ph,1)<.10).astype(float); g=g*(1+.6*R.normal(0,1,len(g))); c=sum(bp(g,a,a*1.22)*k for a,k in ((540,1),(910,.8),(1480,.55),(2350,.3)))      # dry hinges stick and slip
    c*=np.interp(t,[0,.08,.5,.8,1.2,1.7,1.9],[0,1,.55,.95,.5,.25,0]); put(L,.34,c/np.abs(c).max()*.75); w=bp(nz(1.9),70,420)*np.interp(t,[0,.6,1.9],[0,1,0]); put(L,.3,w/np.abs(w).max()*.35); return fin(room(L,.8,.32,180,5200),.95)
@sound
def door_shut(): L=np.zeros(int(1.6*SR)); t=T(.7); f=np.interp(t,[0,.3,.7],[170,205,120]); g=(np.mod(np.cumsum(f)/SR,1)<.1)*(1+.5*R.normal(0,1,len(t))); c=sum(bp(g,a,a*1.25)*k for a,k in ((620,1),(1100,.6),(1900,.3)))*np.interp(t,[0,.1,.5,.7],[0,1,.6,0]); put(L,0,c/np.abs(c).max()*.42); put(L,.62,thud(74,.8,.9)*.42); put(L,.70,modes(.3,[560,1240,2100],[.05,.03,.02],[1,.7,.4])*.22); return fin(room(L,.8,.35,140,5000),.95)
@sound
def door_slam(): L=np.zeros(int(1.5*SR)); w=bp(nz(.16),120,900)*np.linspace(0,1,int(.16*SR))**2; put(L,0,w/np.abs(w).max()*.4); put(L,.14,drive(thud(58,.9,1.4),1.8)*.8); put(L,.15,thud(88,.7,1.2)*.5); put(L,.19,modes(.6,[430,980,1720,2680],[.09,.06,.04,.02],[1,.8,.5,.3])*.28); return fin(room(L,1.1,.45,110,4600),.98)
@sound
def door_burst(): L=np.zeros(int(1.6*SR)); put(L,0,drive(thud(66,.8,1.6),2)*.9); put(L,.05,bp(nz(.3),900,6500)*env(int(.3*SR),.001,.05)*.35); put(L,.32,thud(82,.7,1.2)*.55); put(L,.44,thud(90,.5,.8)*.28); return fin(room(L,.9,.42,120,5200),.97)
@sound
def door_rise():
    n=2.6; t=T(n); low=sweep(n,34,62,1.4)*np.interp(t,[0,1.6,2.2,2.6],[0,1,.9,0]); rum=lp(nz(n),140)*np.interp(t,[0,1.8,2.3,2.6],[.1,1,.6,0]); rum/=np.abs(rum).max(); cr=np.zeros(len(t))
    for i in range(150): a=R.random()**.7*2.1; put(cr,a,bp(nz(.02),1800,8000)*env(int(.02*SR),.0002,.003),R.uniform(.05,.4))
    return fin(room(low*.55+rum*.7+cr*.16,1.0,.35,90,6000),.9)
@sound
def door_gold():
    n=3.6; t=T(n); x=np.zeros((len(t),2))
    for i,f in enumerate((146.83,220,293.66,369.99,440,587.33,739.99)):
        for d in (-1,1): v=sum(np.sin(PI2*f*k*(1+d*.0016*(1+i*.2))*t+R.random()*6)/k**1.5 for k in range(1,6)); x+=pan(v*np.interp(t,[0,.9+i*.06,2.0,n],[0,1,.6,0])/(1+i*.35),d*.6)
    sh=np.zeros(len(t)); [put(sh,.3+i*.075,modes(1.2,[1174.7*q,1174.7*q*2.76],[.35,.12],[1,.4]),R.uniform(.3,.8)) for i,q in enumerate((1,1.2599,1.4983,2,1.4983,2.5198,2,2.9966,2.5198,3.36))]; return fin(room(x*.16+sh[:,None]*.10+lp(nz(n),400)[:,None]*np.interp(t,[0,.8,n],[0,.10,0])[:,None],1.8,.5,300,9000),.88)
# ---- the voice without a body, films
@sound
def vedha_on(): L=np.zeros(int(1.5*SR)); [put(L,a,modes(1.2,[f,f*2.0,f*3.01],[.42,.22,.10],[1,.28,.10]),g) for a,f,g in ((0,523.25,.55),(.11,783.99,.75),(.22,1046.5,.5))]; L+=np.sin(PI2*np.cumsum(np.interp(T(1.5),[0,.3,1.5],[90,196,196]))/SR)*env(len(L),.18,.3)*.22; return fin(room(L,1.2,.4,400,9000),.7)
@sound
def vedha_off(): L=np.zeros(int(1.3*SR)); [put(L,a,modes(1.0,[f,f*2.0],[.34,.16],[1,.2]),g) for a,f,g in ((0,783.99,.6),(.12,523.25,.7),(.25,392,.6))]; return fin(room(L,1.1,.4,300,8000),.6)
def boom(s,f0,f1,d): t=T(s); f=f1+(f0-f1)*np.exp(-t/.05); return np.sin(PI2*np.cumsum(f)/SR)*np.exp(-t/d)
@sound
def film_hit(): n=3.4; t=T(n); x=drive(boom(n,130,37,.75),2.2)*.9+bp(nz(n),60,700)*env(len(t),.001,.10)*.8; m=modes(n,[92.5,138.6,185,277,311,466,622],[1.3,1.1,.9,.6,.5,.3,.2],[.5,.4,.4,.3,.3,.2,.12],.01); return fin(room(x+m*.32,2.2,.5,60,3500),.97)
@sound
def title_hit(): n=5.0; t=T(n); x=drive(boom(n,160,31,1.25),2.6)+bp(nz(n),50,900)*env(len(t),.001,.16)*.9; m=modes(n,[73.4,110,146.8,155.6,220,233,440,466],[2.2,2,1.6,1.4,1,.8,.5,.4],[.6,.5,.5,.35,.35,.25,.16,.12],.006); a=np.zeros(len(t)); sw=bp(nz(.5),200,3000)*np.linspace(0,1,int(.5*SR))**3; x=np.concatenate([sw/np.abs(sw).max()*.30,x+m*.4]); return fin(room(x,3.0,.55,50,4200),.98)
@sound
def chapter(): n=3.6; L=np.zeros(int(n*SR)); [put(L,a,drive(boom(1.4,118,46,.32),1.8)+bp(nz(1.4),200,1800)*env(int(1.4*SR),.0008,.03)*.5,g) for a,g in ((0,1),(.26,.45),(.52,.8))]; L+=modes(n,[146.8,220,293.7,440],[1.4,1.1,.8,.5],[.12,.10,.10,.06]); return fin(room(L,2.0,.45,60,5000),.92)
@sound
def answer(): L=np.zeros(int(2*SR)); put(L,0,drive(boom(1.2,96,48,.35),1.5),.8); put(L,.02,modes(1.6,[293.66,440,587.33,880],[.7,.5,.4,.3],[.5,.4,.3,.15]),.5); return fin(room(L,1.4,.4,120,6000),.85)
@sound
def static():
    n=1.5; t=T(n); x=bp(nz(n),700,5200); g=np.ones(len(t)); 
    for i in range(14): a=int(R.random()*len(t)); b=a+int(R.uniform(.01,.09)*SR); g[a:b]*=R.uniform(0,.35)
    w=np.sin(PI2*np.cumsum(np.interp(t,[0,.4,1.5],[1500,900,2600]))/SR)*.12; return fin((x*.28+w)*g*np.interp(t,[0,.02,1.1,1.5],[0,1,.8,0]),.6)
@sound
def click(): L=np.zeros(int(.5*SR)); put(L,0,modes(.2,[1700,3100,4700],[.012,.008,.005],[1,.7,.4])+thud(210,.2,.5)*.25); put(L,.055,modes(.2,[1300,2600],[.012,.008],[.6,.4])); return fin(room(L,.18,.14),.85)
@sound
def paper(): n=.55; t=T(n); g=np.interp(np.arange(len(t)),np.linspace(0,len(t),26),R.random(26)); return fin(hp(bp(nz(n),1600,9000),1500)*g*np.interp(t,[0,.03,.3,n],[0,1,.5,0]),.32)
@sound
def wind(): n=4.0; t=T(n); x=sum(bp(nz(n),a,a*1.5)*(.55+.45*np.sin(PI2*r*t+q)) for a,r,q in ((180,.31,0),(320,.23,2),(560,.41,4))); return fin(np.stack([x,np.roll(x,2100)],1)*np.interp(t,[0,1,3,n],[0,1,.8,0])[:,None],.5)
# ---- steps, lights, robots
def step(f): return lp(thud(f,.3,.5),1900)+bp(nz(.3),900,3800)*env(int(.3*SR),.002,.018)*.20
@sound
def step1(): return fin(room(step(118),.35,.22),.8)
@sound
def step2(): return fin(room(step(134),.35,.22),.8)
def bare(f): return lp(modes(.2,[f,f*1.9,f*3.1],[.03,.018,.01],[1,.5,.25])+nz(.2)*env(int(.2*SR),.002,.010)*.6,1500)
@sound
def bare1(): return fin(room(bare(170),.3,.2),.7)
@sound
def bare2(): return fin(room(bare(195),.3,.2),.7)
@sound
def bare3(): return fin(room(bare(182),.3,.2),.7)
@sound
def soul(): x=modes(1.4,[1174.7,1760,2349.3,3520],[.5,.34,.22,.12],[1,.5,.3,.1])*np.minimum(1,T(1.4)/.05); return fin(room(x,1.4,.6,600,9000),.4)
@sound
def lamp_out(): L=np.zeros(int(1.8*SR)); put(L,0,bp(nz(.3),1500,7000)*env(int(.3*SR),.001,.03),.4); put(L,.02,np.sin(PI2*np.cumsum(np.interp(T(1.2),[0,1.2],[320,48]))/SR)*env(int(1.2*SR),.01,.35),.8); return fin(room(L,.9,.3),.8)
@sound
def power_out(): n=2.0; t=T(n); f=np.interp(t,[0,.25,2],[100,96,22]); ph=np.cumsum(f)/SR; x=sum(np.sin(PI2*ph*k)/k for k in range(1,9)); x=lp(x,900)*np.interp(t,[0,.02,.3,2],[0,1,.9,0]); L=x*.6; put(L,0,thud(140,.4,1.2)*.5); return fin(room(L,.8,.3),.9)
@sound
def veil_up(): n=1.8; t=T(n); x=bp(nz(n),200,2600)*np.interp(t,[0,.7,1.8],[0,1,0])*.5; b=sum(np.sin(PI2*np.cumsum(np.interp(t,[0,1.0,1.8],[a,a*2,a*2.02]))/SR) for a in (62,93,124.7))*np.interp(t,[0,.8,1.8],[0,1,0]); return fin(room(drive(b*.5,2)+x*.35,1.0,.35),.9)
@sound
def glass_break():
    L=np.zeros(int(1.8*SR)); put(L,0,bp(nz(.4),1800,12000)*env(int(.4*SR),.0005,.06),.8); put(L,0,drive(boom(.8,150,55,.2),1.6),.7)
    for i in range(46): put(L,.01+R.random()**2*1.0,modes(.35,[R.uniform(2200,8200)*k for k in (1,1.47,2.09)],[.05,.03,.015],[1,.5,.25]),R.uniform(.04,.28))
    return fin(room(L,1.0,.35,300,10000),.95)
@sound
def robot_kneel():
    L=np.zeros(int(2.6*SR)); t=T(1.1); w=sum(np.sin(PI2*np.cumsum(np.interp(t,[0,.9,1.1],[f,f*.42,f*.40]))/SR*k)/k for f in (230,) for k in (1,2,3,5)); put(L,0,w*np.interp(t,[0,.05,.9,1.1],[0,1,.7,0]),.22); put(L,.85,drive(thud(52,1.2,1.3),2),.8); put(L,.87,modes(1.4,[174,286,455,731,1130],[.4,.3,.22,.14,.08],[1,.8,.6,.4,.25]),.35); put(L,1.18,thud(64,.8,1),.4); put(L,1.2,modes(1,[320,610,1240],[.2,.15,.08],[1,.6,.3]),.16); return fin(room(L,1.0,.35,60,5000),.95)
@sound
def leaf(): L=np.zeros(int(5.2*SR)); [put(L,.5+i*.42,modes(2.2,[f,f*2.005,f*3.01],[.8,.4,.2],[1,.25,.08]),g) for i,(f,g) in enumerate(((587.33,.5),(739.99,.5),(880,.6),(1174.66,.7),(987.77,.5),(1479.98,.6)))]; put(L,0,bp(nz(.5),1200,6000)*env(int(.5*SR),.002,.05),.05); return fin(room(L,2.0,.55,400,9000),.6)
# ---- outside: crackers, rockets, the night, an auto
def bang(d): x=drive(boom(.5,240,85,.05),1.6)*.7+bp(nz(.5),250,3800)*env(int(.5*SR),.0004,.035); return lp(x,{0:9000,1:2600,2:1150}[d])
def crackers(L,at,n,gap,d,g,p=0):
    a=at
    for i in range(n): put(L,a,pan(bang(d)*R.uniform(.5,1),p+R.uniform(-.12,.12)),g); a+=gap*R.uniform(.4,1.7)
@sound
def crackers_far():
    L=np.zeros((int(4.2*SR),2)); crackers(L,.15,26,.055,1,.5,-.5); crackers(L,1.5,9,.13,2,.8,.6); crackers(L,2.2,30,.04,2,.5,.2); put(L,1.1,pan(bang(1),.4),1); return fin(room(L,1.8,.5,90,2200),.7,.5)
def wrap(L,n): k=len(L)-n; L[:k]+=L[n:]; return L[:n]          # the end goes over into the beginning
@sound
def crackers_loop():
    n=22; L=np.zeros((int((n+4)*SR),2))
    for i in range(15): crackers(L,R.uniform(0,n-3),int(R.uniform(3,34)),R.choice([.035,.06,.14]),2 if R.random()<.8 else 1,R.uniform(.2,.75),R.uniform(-.9,.9))
    for i in range(7): t=R.uniform(0,n-1); put(L,t,pan(lp(bang(2),700),R.uniform(-.8,.8)),R.uniform(.8,1.5))
    h=lp(nz(n+4),320)[:,None]*.020; x=room(L,2.0,.6,70,2000)[:int((n+4)*SR)]; return fin(wrap(x+h,int(n*SR)),.6,.0001)
@sound
def night_loop():
    n=18; N=int(n*SR); t=T(n+1); x=np.zeros((len(t),2))
    for f,r,p,g in ((4150,7.0,-.6,.05),(4620,11.0,.5,.035),(3890,5.0,.1,.03)): c=np.sin(PI2*f*t)*np.clip(np.sin(PI2*r*t)*2.4,0,1)*(np.sin(PI2*.33*t+f)>-.4); x+=pan(lp(c,6000)*g,p)
    x+=np.stack([lp(nz(n+1),260),lp(nz(n+1),260)],1)*.11
    for a,p in ((3.1,-.7),(3.5,-.65),(11.2,.6),(11.6,.62),(12.0,.6)): b=sum(np.sin(PI2*np.cumsum(np.interp(T(.22),[0,.05,.22],[420,540,380]))/SR*k)/k for k in range(1,6))*env(int(.22*SR),.01,.07); put(x,a,pan(lp(room(b,1.2,.9,200,1800,False),1300),p),.05)          # a dog, streets away
    return fin(wrap(x,N),.5,.0001)
@sound
def rocket(): n=.9; t=T(n); x=bp(nz(n),1500,6500)*np.interp(t,[0,.05,.5,n],[0,1,.5,0]); w=np.sin(PI2*np.cumsum(np.interp(t,[0,n],[1500,3300]))/SR)*np.interp(t,[0,.1,n],[0,.25,0]); return fin(room(x*.4+w*.5,.9,.4,500,6000),.5)
def flower(k):
    L=np.zeros(int(2.6*SR)); put(L,0,drive(boom(1.2,170,42,.22),1.8)+lp(nz(1.2),900)*env(int(1.2*SR),.001,.09)*1.2,1)
    for i in range(k): put(L,.28+R.random()**.8*1.2,bp(nz(.03),1800,9000)*env(int(.03*SR),.0002,.004),R.uniform(.08,.35))
    return fin(room(L,2.0,.5,60,5000),.9)
@sound
def firework1(): return flower(0)
@sound
def firework2(): return flower(90)
@sound
def firework3(): return flower(180)
@sound
def auto_ride():
    n=4.6; t=T(n); f=np.interp(t,[0,.7,1.3,1.5,2.6,4.6],[16,23,27,19,26,24]); ph=np.cumsum(f)/SR; p=np.mod(ph,1); x=np.exp(-p*9)*np.sin(PI2*ph*7.0)+.5*np.exp(-p*14)*nz(n); x=bp(x,90,1500)+.35*bp(x,1500,4200); x*=np.interp(t,[0,.3,3.8,n],[0,1,1,0]); L=drive(x/np.abs(x).max(),2)*.45
    for a,d in ((1.7,.13),(1.92,.13),(2.14,.32)): tt=T(d); h=sum(np.sin(PI2*q*k*tt)/k for q in (415,523) for k in range(1,8)); put(L,a,lp(h,3200)*np.minimum(1,np.minimum(tt/.008,(d-tt)/.012)),.16)
    x=bp(L,300,3600); return fin(drive(x/np.abs(x).max(),1.8),.7)
if __name__=='__main__':
    os.makedirs(O,exist_ok=True); names=sys.argv[1:] or list(S)
    for k in names: x=np.asarray(S[k](),np.float32); sf.write(O+k+'.ogg',x,SR,format='OGG',subtype='VORBIS'); print(k,round(len(x)/SR,2),'s',x.ndim,'peak',round(float(np.abs(x).max()),2),'loud',round(float(np.sqrt((x**2).mean())),3),os.path.getsize(O+k+'.ogg')//1024,'KB')
