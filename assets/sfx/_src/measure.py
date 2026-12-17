import sys, subprocess, json, numpy as np
SR = 44100
def load_native(path):
    ch = int(subprocess.run(['ffprobe','-v','error','-select_streams','a:0','-show_entries','stream=channels','-of','csv=p=0',path],capture_output=True,text=True).stdout.strip())
    raw = subprocess.run(['ffmpeg','-v','error','-i',path,'-f','f32le','-ar',str(SR),'-'],capture_output=True,check=True).stdout
    return np.frombuffer(raw, dtype=np.float32).astype(np.float64).reshape(-1, ch)
def db(v): return 20*np.log10(max(v,1e-12))
def spec_power(x):
    X = np.fft.rfft(x, axis=0); return (np.abs(X)**2).sum(axis=1), np.fft.rfftfreq(len(x), 1/SR)
def hp(x, fc, order=2):
    X = np.fft.rfft(x, axis=0); f = np.fft.rfftfreq(len(x), 1/SR)
    H = 1/np.sqrt(1+(fc/np.maximum(f,1e-3))**(2*order))
    return np.fft.irfft(X*H[:,None], len(x), axis=0)
def win_rms(x, w):
    p = (x**2).mean(axis=1)
    return np.sqrt(np.convolve(p, np.ones(w)/w, 'valid').max()) if len(p) > w else np.sqrt(p.mean())
def metrics(x):
    w = int(.1*SR)
    peak = np.abs(x).max(); rms = win_rms(x, w); phone = win_rms(hp(x, 300, 2), w)
    P, f = spec_power(x); tot = P[(f>=20)].sum()
    b = [P[(f>=lo)&(f<hi)].sum()/tot for lo, hi in [(20,250),(250,2000),(2000,8000),(8000,22050)]]
    return dict(peak=db(peak), rms100=db(rms), crest=db(peak)-db(rms), phone=db(phone), split=[round(100*v) for v in b], dur=len(x)/SR)
if __name__ == '__main__':
    print(f"{'file':22s} {'dur':>5s} {'peak':>6s} {'RMS100':>7s} {'crest':>6s} {'phoneL':>7s}  <250/250-2k/2-8k/>8k %")
    for p in sys.argv[1:]:
        m = metrics(load_native(p))
        print(f"{p.split('/')[-2][:4]+'/'+p.split('/')[-1]:22s} {m['dur']:5.2f} {m['peak']:6.1f} {m['rms100']:7.1f} {m['crest']:6.1f} {m['phone']:7.1f}  {m['split']}")
