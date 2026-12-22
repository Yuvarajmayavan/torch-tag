# The music of the story. Melodies are written here as notes and played by the FluidR3 GM sound bank (MIT) through fluidsynth;
# the drums (parai, thavil, urumi, udukkai) are made from scratch, because no free bank has them.
#   python3 score.py [name ...]     needs fluidsynth and FluidR3_GM.sf2 in $SF2, writes unity/Assets/Resources/Music/<name>.ogg
import numpy as np,soundfile as sf,os,sys,subprocess,mido
from story import SR,PI2,R,T,nz,bp,lp,hp,env,modes,drive,pan,put,boom,room,thud
SF2=os.environ.get('SF2','/tmp/ft3/x/usr/share/sounds/sf2/FluidR3_GM.sf2'); O=os.path.dirname(os.path.abspath(__file__))+'/../../unity/Assets/Resources/Music/'
N={'C':0,'Db':1,'D':2,'Eb':3,'E':4,'F':5,'F#':6,'G':7,'Ab':8,'A':9,'Bb':10,'B':11,'C#':1,'G#':8}
def m(n): return N[n[:-1]]+12*(int(n[-1])+1)
# one player: program, volume 0..127, pan -1..1, notes (beat, length, pitch or list, loudness, slide from: half tones, shake)
class Band:
    def __init__(s,bpm): s.b=60/bpm; s.p=[]
    def play(s,prog,vol,pn,notes,chorus=0): s.p.append((prog,vol,pn,notes,chorus)); return s
    def render(s,sec):
        f=mido.MidiFile(ticks_per_beat=480); tr=mido.MidiTrack(); f.tracks.append(tr); ev=[(0,mido.MetaMessage('set_tempo',tempo=500000))]; tk=lambda t:int(max(0,t)*960); ch=0
        for prog,vol,pn,notes,cho in s.p:
            if ch==9: ch+=1
            c=ch; ch+=1; ev+=[(0,mido.Message('program_change',channel=c,program=prog)),(0,mido.Message('control_change',channel=c,control=7,value=vol)),(0,mido.Message('control_change',channel=c,control=10,value=int(64+63*pn))),(0,mido.Message('control_change',channel=c,control=91,value=0)),(0,mido.Message('control_change',channel=c,control=93,value=cho)),(0,mido.Message('control_change',channel=c,control=101,value=0)),(0,mido.Message('control_change',channel=c,control=100,value=0)),(0,mido.Message('control_change',channel=c,control=6,value=4))]     # bend range: 4 half tones
            for q in notes:
                at,ln,p,v=q[:4]; sl=q[4] if len(q)>4 else 0; vib=q[5] if len(q)>5 else 0; hum=R.normal(0,.006); t0=at*s.b+hum; t1=(at+ln)*s.b
                for pp in (p if isinstance(p,(list,tuple)) else [p]): k=m(pp) if isinstance(pp,str) else pp; ev+=[(tk(t0),mido.Message('note_on',channel=c,note=k,velocity=int(np.clip(v+R.normal(0,2.5),1,127)))),(tk(t1),mido.Message('note_off',channel=c,note=k))]
                if sl or vib:
                    n=int((t1-t0)/.012)
                    for i in range(n): t=t0+i*.012; b=sl*np.exp(-(t-t0)/.055)+vib*np.sin(PI2*5.4*(t-t0))*np.clip((t-t0-.22)/.3,0,1); ev.append((tk(t),mido.Message('pitchwheel',channel=c,pitch=int(np.clip(b/4*8191,-8191,8191)))))
                    ev.append((tk(t1)-1,mido.Message('pitchwheel',channel=c,pitch=0)))
        ev.sort(key=lambda e:(e[0],0 if e[1].type in('program_change','control_change','set_tempo') else 1 if e[1].type=='note_off' else 2)); last=0
        for t,e in ev: tr.append(e.copy(time=t-last)); last=t
        f.save('/tmp/score.mid'); subprocess.run(['fluidsynth','-ni','-r',str(SR),'-g','0.7','-R','0','-C','0','-F','/tmp/score.wav',SF2,'/tmp/score.mid'],check=True,capture_output=True); x,_=sf.read('/tmp/score.wav'); n=int(sec*SR); x=x[:n]; return np.pad(x,((0,max(0,n-len(x))),(0,0)))
# ---- drums
def parai(v=1,f=1): x=modes(.32,[298*f,455*f,640*f,905*f,1310*f,1820*f],[.060,.045,.034,.022,.014,.009],[.8,1,.8,.6,.45,.3],.012)+bp(nz(.32),900,7500)*env(int(.32*SR),.0003,.011)*1.4*v; return drive(x*.35,2.0)*v
def rim(v=1): return (modes(.12,[1240,1890,2760],[.016,.011,.007],[1,.7,.4],.02)+bp(nz(.12),2000,9000)*env(int(.12*SR),.0002,.004))*.30*v
def thavil(v=1): x=boom(.55,150,74,.17)+modes(.55,[74,121,176],[.20,.10,.06],[.6,.35,.2])*.8+bp(nz(.55),300,2400)*env(int(.55*SR),.0006,.014)*.6; return drive(x*.8,1.9)*v
def ring(v=1): return modes(.4,[372,744,1118,1490],[.12,.08,.05,.03],[1,.55,.35,.2],.004)*.34*v+bp(nz(.4),1500,7000)*env(int(.4*SR),.0003,.006)*.3*v
def urumi(s=1.0,a=92,b=196,v=1):                     # a stick rubbed over the skin: it moans
    t=T(s); f=np.interp(t,[0,s*.42,s*.62,s],[a,b,b*.98,a*.92])*(1+.012*np.sin(PI2*27*t)); ph=np.cumsum(f)/SR; x=(2*np.mod(ph,1)-1)*.6+np.sin(PI2*ph)*.8; x=lp(x,950)+bp(nz(s),200,1400)*.16; x*=np.interp(t,[0,.03*s,.5*s,.85*s,s],[0,.8,1,.5,0])*(.75+.25*np.sin(PI2*27*t)); return drive(x,1.6)*.7*v
def uduk(v=1,up=1): t=T(.5); f=(210+190*up*np.exp(-((t-.07)/.05)**2)); x=np.sin(PI2*np.cumsum(f)/SR)*np.exp(-t/.12)+.35*np.sin(PI2*np.cumsum(f*1.62)/SR)*np.exp(-t/.07)+bp(nz(.5),900,5200)*env(len(t),.0004,.008)*.5; return drive(x*.7,1.5)*v
def jalra(v=1,op=1): return modes(1.1 if op else .16,[3120,4310,5230,6870,8120],[.42*op+.03,.34*op+.02,.26*op+.02,.18*op+.01,.12*op+.01],[1,.8,.7,.5,.4],.006)*.085*v
def cym(s,v=1): n=int(s*SR); return hp(nz(s),2600)*np.linspace(0,1,n)**2.6*.20*v
def beat(L,b,at,x,g=1,p=0): put(L,at*b,pan(x,p),g)
def master(x,loud=.16,k=1.5): x=hp(x.T,28).T; r=np.sqrt((x**2).mean()); x=x*loud/max(1e-6,r); return np.tanh(x*k)/k*1.0
def loop(x,n): n=int(n*SR); y=x[:n].copy(); q=x[n:]; y[:len(q)]+=q[:n]; return y
S={}
def piece(f): S[f.__name__]=f; return f
def hall(x,sec=2.2,wet=.38): return room(x,sec,wet,180,7000)[:len(x)+int(sec*SR)]
@piece
def boss():
    # 138 beats a minute, three to a beat: the street rhythm that makes everybody's feet move, under a dark melody
    B=Band(138); b=B.b; bars=32; L=np.zeros((int((bars*4*b+4)*SR),2)); D=np.zeros_like(L); dr=[]
    for i in range(0,bars,2): r=['D2','D2','Eb2','D2','D2','F2','Eb2','C#2'][i//2%8]; dr.append((i*4,7.6,[r,r[:-1]+'1' if r[0]!='C' else 'C#1'],84))
    B.play(43,110,0,dr).play(48,92,-.2,[(i*4+k*2+o,.9,p,70+16*(k==0)) for i in range(4,bars) for k in range(2) for o,p in ((0,'D3'),(2/3,'D3'),(1,'A3'),(5/3,['Eb3','F3','G3','F3'][i%4]))])
    mel=[('D5',2),('Eb5',1),('D5',1),('C#5',1),('D5',3),('F5',1),('Eb5',1),('D5',2),('Bb4',1),('A4',3),('G4',1),('A4',1),('Bb4',1),('C#5',1),('D5',2),('F5',1),('G5',1),('A5',2.5),('G5',.5),('F5',1),('Eb5',1),('D5',3)]
    def tune(at,o=0,v=96): t=at; r=[]; [r.append((t+sum(d for _,d in mel[:i]),l*.94,m(p)+o,v,-1.2 if l>=1 else -.6,.30 if l>=2 else 0)) for i,(p,l) in enumerate(mel)]; return r
    B.play(111,98,.12,tune(8*4)+tune(24*4)+[(q[0]+.0,q[1],q[2],q[3]-10,q[4],q[5]) for q in tune(16*4)]).play(61,84,-.1,[(i*4,3.2,c,80) for i,c in zip(range(16,32),(['D3','A3','D4'],['D3','A3','D4'],['Eb3','Bb3','Eb4'],['D3','A3','D4'])*4)]).play(52,74,0,[(i*4,7.8,c,76) for i,c in zip(range(16,32,2),(['D4','F4','A4'],['Eb4','G4','Bb4'],['D4','F4','Bb4'],['C#4','E4','A4'])*2)]).play(44,66,.3,[(i*4,3.9,c,72) for i,c in zip(range(8,16),(['A4','D5'],['A4','D5'],['Bb4','Eb5'],['A4','C#5'])*2)])
    x=B.render(len(L)/SR); th=1/3; pat=[(0,1.0),(2*th,.55),(1,.85),(1+th,.45),(1+2*th,.70),(2,1.0),(2+2*th,.6),(3,.9),(3+th,.6),(3+2*th,.75)]
    for i in range(bars):
        a=i*4; full=i>=2
        for k in range(4): beat(D,b,a+k,thavil(1 if k%2==0 else .8),.95)
        beat(D,b,a+2*th,thavil(.5),.6); beat(D,b,a+2+2*th,thavil(.55),.6)
        for q,v in pat:
            if full or q in(0,2): beat(D,b,a+q+R.normal(0,.006),parai(v*R.uniform(.9,1.05),R.uniform(.985,1.015)),.62,-.45); beat(D,b,a+q+R.normal(.012,.006),parai(v*.8,1.12),.42,.5)
        if i%4==3:
            for k in range(9): beat(D,b,a+2.5+k/6,parai(.5+k*.07,1.05+.02*k),.6,-.3+.08*k)
            beat(D,b,a+3.0,ring(1),.8,.2); beat(D,b,a+3.5,ring(1.1),.8,.2)
        for k in range(4): beat(D,b,a+k+.5+th/2,jalra(.8,0),.8,.6); beat(D,b,a+k,jalra(.7,k==0),.7,.6)
        if i%4==1 or i>=16 and i%2==1: beat(D,b,a+1,urumi(1.5*b*2,86,188,1),.62,-.1)
        if i in(7,15,23,31): put(D,(a+2)*b,pan(cym(2*b),0),1)
        if i in(0,8,16,24): put(D,a*b,pan(drive(boom(2.4,150,38,.7),2),0),.9); put(D,a*b,pan(hp(nz(2),2200)*env(int(2*SR),.001,.5)*.14,.3),1)
    y=hall(x*1.0,1.8,.30)[:len(L)]+hall(D,.9,.22)[:len(L)]*.62; return loop(master(y,.145,1.7),bars*4*b)
@piece
def film_dark():
    B=Band(60); L=52; B.play(48,86,-.3,[(i*8,8.3,c,58) for i,c in enumerate((['D2','A2'],['D2','A2','Eb3'],['D2','Bb2'],['C#2','A2'],['D2','A2'],['D2','G2','Bb2']))]).play(43,96,.1,[(i*4,4.2,'D1' if i%4<3 else 'C#1',60) for i in range(13)]).play(91,66,0,[(i*8,8.6,c,56) for i,c in enumerate((['D4','A4'],['Eb4','A4'],['D4','Bb4'],['C#4','G4'],['D4','F#4'],['D4','A4']))])
    B.play(77,92,.25,[(6,1.6,'A4',62,-2,.35),(7.6,.5,'Bb4',58,-1),(8.1,2.4,'A4',60,-1,.3),(11,.6,'G4',54,-1),(11.6,2.8,'F#4',60,-1,.35),(20,1.4,'D5',60,-2,.35),(21.4,.5,'C#5',54,-1),(21.9,.6,'Bb4',54,-1),(22.5,3.2,'A4',60,-1,.35),(33,.7,'Eb5',58,-1),(33.7,2.4,'D5',60,-1.5,.35),(36.4,.6,'Bb4',52,-1),(37,.5,'A4',54,-1),(37.5,3,'F#4',58,-1,.35),(44,1.2,'G4',54,-1,.3),(45.2,3.4,'D4',58,-2,.3)]); x=B.render(L+6); D=np.zeros((len(x),2))
    for a in (0,4.2,4.5,16,16.35,16.7,28,31.9,32.2,40,46.6,46.95,47.3): put(D,a,pan(uduk(R.uniform(.5,.9),R.uniform(.5,1)),R.uniform(-.5,.5)),.34)
    for a in range(0,L,4): put(D,a,pan(drive(boom(1.6,80,40,.5),1.4),0),.30)
    return loop(master(hall(x,3.0,.65)[:len(x)]+hall(D,2.4,.7)[:len(x)],.105),L)
@piece
def film_rise():
    B=Band(60); B.play(44,110,-.3,[(0,3.4,['D3','Eb3','A3'],74),(.8,2.6,['D4','Eb4'],78),(1.6,1.8,['A4','Bb4'],86),(2.1,1.3,['D5','Eb5'],96)]).play(48,100,.3,[(0,3.4,['D2','A2'],80)]).play(52,90,0,[(1.2,2.2,['D4','Eb4','A4'],88)]); x=B.render(3.6); t=T(3.6)[:len(x)]; x*=(np.interp(t,[0,2.7,3.6],[.16,1,1])**1.5)[:,None]; D=np.zeros((len(x),2))
    a=0; k=0
    while a<3.4: put(D,a,pan(thavil(.35+.65*a/3.4),0),.42); a+=max(.09,.52-.14*a); k+=1
    return master(hall(x,1.6,.4)[:len(x)]+D,.17)
@piece
def film_red():
    B=Band(100); b=B.b; bars=16; Z=bars*4*b; B.play(43,118,0,[(i*2+o,.8,p,92) for i in range(bars*2) for o,p in ((0,'D2'),(1,'Eb2' if i%4==3 else 'D2'))]).play(61,92,.15,[(i*4,3.6,c,86) for i,c in enumerate((['D2','A2','D3'],['D2','A2','D3'],['Eb2','Bb2','Eb3'],['D2','Ab2','D3'])*4)]).play(52,96,-.1,[(i*8,8.2,c,84) for i,c in enumerate((['D4','Eb4','A4'],['Eb4','G4','Bb4'],['D4','F4','Ab4'],['C#4','D4','G4'])*2)]).play(44,84,.3,[(i*4,4,c,80) for i,c in enumerate((['A4','Bb4'],['D5','Eb5'],['Bb4','C#5'],['A4','D5'])*4)]).play(111,84,.1,[(16,2.5,'D5',84,-3,.4),(18.5,.5,'Eb5',80,-1),(19,3,'D5',82,-1,.4),(24,1,'F5',84,-2),(25,1,'Eb5',80,-1),(26,4,'D5',84,-1,.45),(40,2,'A5',86,-3,.4),(42,1,'G5',80,-1),(43,1,'F5',80,-1),(44,4,'Eb5',84,-1,.45),(52,1,'D5',80,-1),(53,1,'C#5',80,-1),(54,5,'D5',86,-1,.45)])
    x=B.render(Z+5); D=np.zeros((len(x),2))
    for i in range(bars): put(D,(i*4)*b,pan(urumi(2.6*b,82,180 if i%2 else 210),-.2 if i%2 else .2),.8); [beat(D,b,i*4+k,thavil(1 if k in(0,2) else .6),.9) for k in range(4)]; [beat(D,b,i*4+q,parai(v),.40,-.5) for q,v in ((1.5,.6),(1.75,.8),(3,.9),(3.5,.7),(3.75,1))]
    put(D,0,pan(drive(boom(3,150,34,1),2.2),0),1); return loop(master(hall(x,2.2,.45)[:len(x)]+hall(D,1.4,.35)[:len(x)]*.7,.18,1.6),Z)
@piece
def film_kanmani():
    # a music box that has played this tune too often
    B=Band(76); b=B.b; bars=20; Z=bars*3*b; t=[(0,1,'A5'),(1,.5,'F#5'),(1.5,.5,'A5'),(2,1,'B5'),(3,2,'A5'),(5,1,'F#5'),(6,1,'E5'),(7,.5,'F#5'),(7.5,.5,'E5'),(8,1,'D5'),(9,3,'E5'),(12,1,'A5'),(13,.5,'F#5'),(13.5,.5,'A5'),(14,1,'D6'),(15,2,'B5'),(17,1,'A5'),(18,1,'F#5'),(19,1,'E5'),(20,1,'F#5'),(21,3,'D5')]
    ch=(['D3','A3'],['D3','A3'],['B2','F#3'],['A2','E3'],['D3','A3'],['G2','D3'],['A2','E3'],['D3','A3']); mb=[(6+q+o,l,m(p)+k,v) for o,k,v in ((0,0,72),(24,0,66)) for q,l,p in t]; arp=[(i*3+j,1,m(p)+12,38) for i in range(bars-2) for j,p in enumerate((ch[i%8][0],ch[i%8][1],ch[i%8][1]))]
    B.play(10,104,.1,mb+arp).play(48,72,-.2,[(i*3,3.2,c+[m(c[0])+16 if i%8 in(0,1,4,5,7) else m(c[0])+15 if i%8==2 else m(c[0])+19],44+min(20,i*2)) for i,c in zip(range(2,bars),ch*3)]).play(42,82,.15,[(30+q,l*.97,m(p)-24,52,-1,.25) for q,l,p in t if q<24]).play(89,60,0,[(i*6,6.3,['D3','A3','D4'],40) for i in range(bars//2)]); x=B.render(Z+5); n=len(x); tt=np.arange(n)/SR; w=np.arange(n)+SR*.0010*(np.sin(PI2*.47*tt)+.5*np.sin(PI2*1.3*tt)); x=np.stack([np.interp(w,np.arange(n),x[:,c]) for c in (0,1)],1); return loop(master(hall(x,2.6,.55)[:n],.10),Z)
@piece
def film_dawn():
    # Mohanam, the five notes of every happy morning: a drone, the shanai, then everybody
    B=Band(92); b=B.b; bars=28; Z=bars*4*b; dr=[(i*2+o,1.9,p,56) for i in range(bars*2) for o,p in ((0,'D3'),(.5,'A3'),(1,'D4'),(1.5,'A3'))]
    A=[(0,1.5,'A4'),(1.5,.5,'B4'),(2,2,'D5'),(4,1,'E5'),(5,1,'D5'),(6,2,'B4'),(8,1.5,'A4'),(9.5,.5,'B4'),(10,1,'A4'),(11,1,'F#4'),(12,3.6,'E4')]; C_=[(0,1.5,'A4'),(1.5,.5,'B4'),(2,2,'D5'),(4,1,'F#5'),(5,1,'E5'),(6,1.5,'D5'),(7.5,.5,'E5'),(8,1,'D5'),(9,1,'B4'),(10,1,'A4'),(11,1,'B4'),(12,3.8,'D5')]; E_=[(0,2,'F#5'),(2,1,'E5'),(3,1,'F#5'),(4,2,'A5'),(6,1,'F#5'),(7,1,'E5'),(8,1.5,'D5'),(9.5,.5,'E5'),(10,1,'D5'),(11,1,'B4'),(12,3.8,'A4')]
    ln=lambda q,at,v,o=0,sl=-1.4: [(at+a,l*.96,m(p)+o,v+(6 if l>1 else 0),sl if l>=1 else -.5,.28 if l>=1.5 else 0) for a,l,p in q]; cd=[['D3','A3','F#4'],['D3','A3','F#4'],['G2','D3','B3'],['A2','E3','C#4'],['D3','A3','F#4'],['B2','F#3','D4'],['G2','D3','B3'],['D3','A3','F#4']]
    B.play(104,62,-.3,dr).play(73,82,.2,ln(A,8,58,12)+ln(C_,88,62,12)).play(111,90,.05,ln(A,24,84)+ln(C_,40,88)+ln(E_,56,92)+ln(C_,72,94)).play(48,96,-.15,[(i*4,4.1,c,46+min(34,i*2)) for i,c in zip(range(4,bars),cd*4)]).play(49,84,.3,ln(E_,56,70,0,0)+ln(C_,72,74,0,0)+ln(A,88,60,0,0)).play(60,88,.1,[(i*4,3.9,[c[0],c[2]],74) for i,c in zip(range(14,24),cd*3)]).play(43,100,0,[(i*4+o,1.9,c[0][:-1]+'2' if c[0][-1]=='3' else c[0],74) for i,c in zip(range(10,bars),(cd*4)[10:]) for o in (0,2)]).play(14,64,.4,[(i*16,8,'D5',66) for i in range(1,7)]+[(40,6,'A5',60),(72,6,'D6',64)])
    x=B.render(Z+5); D=np.zeros((len(x),2))
    for i in range(6,bars):
        g=min(1,.35+(i-6)*.08); a=i*4; [beat(D,b,a+q,thavil(v),.55*g) for q,v in ((0,1),(1.5,.55),(2,.9),(3.25,.5))]; [beat(D,b,a+q,ring(v),.55*g,.3) for q,v in ((.5,.6),(1,.9),(1.75,.5),(2.5,.7),(3,.9),(3.5,.6),(3.75,.7))]; [beat(D,b,a+k,jalra(.8,1),.75*g,.5) for k in range(4)]; [beat(D,b,a+k+.5,jalra(.5,0),.6*g,.5) for k in range(4)]
        if i>=14: [beat(D,b,a+q,parai(v),.22*g,-.5) for q,v in ((0,.8),(.75,.5),(1.5,.7),(2,.8),(2.75,.5),(3.5,.8))]
    return loop(master(hall(x,2.0,.40)[:len(x)]+hall(D,1.0,.28)[:len(x)]*.60,.135,1.4),Z)
@piece
def film_kneel():
    B=Band(56); b=B.b; bars=14; Z=bars*4*b; B.play(42,104,.05,[(4,2.6,'D3',62,-1.5,.3),(6.6,.7,'Eb3',56,-1),(7.3,.7,'D3',54,-1),(8,3.4,'A2',62,-1.5,.3),(12,1.5,'Bb2',58,-1,.2),(13.5,1.5,'D3',60,-1,.2),(15,1,'C#3',56,-1),(16,3.6,'D3',62,-1,.3),(20,1.4,'F3',64,-1.5,.25),(21.4,.6,'Eb3',58,-1),(22,2,'D3',62,-1,.3),(24,1.5,'G3',66,-1.5,.25),(25.5,.5,'F3',60,-1),(26,2,'Eb3',62,-1,.3),(28,1,'D3',60,-1),(29,1,'C#3',58,-1),(30,2,'Bb2',58,-1,.2),(32,4,'A2',62,-1,.3),(38,1,'D3',58,-1),(39,1,'Eb3',58,-1),(40,3.6,'F3',64,-1.5,.3),(44,1.5,'Eb3',60,-1,.2),(45.5,.5,'D3',56,-1),(46,2,'C#3',58,-1,.25),(48,6,'D3',60,-1,.3)]).play(91,74,0,[(i*8,8.4,c,52) for i,c in enumerate((['D3','A3','D4'],['Bb2','F3','D4'],['G2','D3','Bb3'],['A2','E3','C#4'],['D3','A3','F4'],['Eb3','Bb3','G4'],['D3','A3','D4']))]).play(48,64,-.25,[(i*8,8.4,c,44) for i,c in enumerate((['D3','F4'],['Bb2','D4'],['G2','Bb3'],['A2','C#4'],['D3','F4'],['Eb3','G4'],['D3','F#4']))]).play(8,58,.35,[(8*i+o,1,p,44) for i in range(7) for o,p in ((4,'D6'),(5.5,'A5'))]); x=B.render(Z+6); D=np.zeros((len(x),2))
    for i in range(bars*2): put(D,i*2*b,pan(lp(boom(.7,72,44,.14),240),0),.42); put(D,i*2*b+.30,pan(lp(boom(.6,64,40,.12),220),0),.26)
    return loop(master(hall(x,3.0,.6)[:len(x)]+D,.10),Z)
@piece
def film_tree():
    B=Band(66); b=B.b; bars=8; Z=bars*4*b; tn=[(0,1,'D5'),(1,.5,'Eb5'),(1.5,.5,'D5'),(2,1.5,'A4'),(3.5,.5,'Bb4'),(4,3,'A4'),(8,1,'G4'),(9,.5,'A4'),(9.5,.5,'G4'),(10,1.5,'F#4'),(11.5,.5,'Eb4'),(12,3.5,'D4'),(16,1,'D5'),(17,.5,'Eb5'),(17.5,.5,'F#5'),(18,1.5,'G5'),(19.5,.5,'F#5'),(20,3,'Eb5'),(24,1,'D5'),(25,1,'C#5'),(26,1.5,'D5'),(28,4,'D5')]
    B.play(8,96,.15,[(a,l,p,64) for a,l,p in tn]).play(10,70,-.2,[(a,l,m(p)+12,40) for a,l,p in tn if l>=1]).play(52,72,0,[(i*8,8.5,c,54) for i,c in enumerate((['D3','A3','D4'],['G2','D3','Bb3'],['Eb3','Bb3','G4'],['D3','A3','D4']))]).play(43,96,0,[(i*8,8.2,p,60) for i,p in enumerate(('D1','G1','Eb1','D1'))]).play(77,78,.3,[(20.5,2.6,'Eb5',46,-2,.35),(28,3.5,'A4',50,-2,.35)]); x=B.render(Z+6); D=np.zeros((len(x),2)); [put(D,a*b,pan(uduk(.7,.9),.3),.30) for a in (7,7.4,15,15.35,15.7,23.2,23.6)]; [put(D,a*b,pan(drive(boom(2,86,38,.6),1.4),0),.4) for a in (0,8,16,24)]; return loop(master(hall(x,3.0,.7)[:len(x)]+hall(D,2.2,.6)[:len(x)],.11),Z)
def save(p,x):
    with sf.SoundFile(p,'w',SR,2,format='OGG',subtype='VORBIS') as f:           # in pieces: the encoder falls over long blocks
        for i in range(0,len(x),16384): f.write(x[i:i+16384])
if __name__=='__main__':
    os.makedirs(O,exist_ok=True)
    for k in (sys.argv[1:] or list(S)): x=np.asarray(S[k](),np.float32); x=x/max(1,np.abs(x).max()/.97); save(O+k+'.ogg',x); print(k,round(len(x)/SR,1),'s peak',round(float(np.abs(x).max()),2),'loud',round(float(np.sqrt((x**2).mean())),3),os.path.getsize(O+k+'.ogg')//1024,'KB',flush=True)
