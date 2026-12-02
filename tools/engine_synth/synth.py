import numpy as np, json, subprocess
SR=44100; fit=json.load(open('fit.json'))
O=np.array(fit['orders']); A=np.array(fit['amp'])
rng=np.random.default_rng(7)
def lowpass_noise(n, hz):
    w=rng.standard_normal(n); a=np.exp(-2*np.pi*hz/SR); y=np.zeros(n); acc=0
    # one-pole filter via lfilter-like loop (vectorised with scipy if present)
    from scipy.signal import lfilter
    return lfilter([1-a],[1,-a],w)
def engine(rpm, load):
    n=len(rpm); crank=rpm/60.0
    ph=2*np.pi*np.cumsum(crank)/SR
    out=np.zeros(n)
    for o,a in zip(O,A):
        if a<1e-3: continue
        f=o*crank
        if f.max()>SR*0.45: continue
        am=1+0.35*lowpass_noise(n,40)*np.sqrt(o)          # combustion roughness, stronger on the high orders
        # high orders open up with load (the rasp), low orders stay
        lk=np.where(o>6, 0.35+0.65*load, 0.8+0.2*load)
        out+=a*lk*am*np.sin(o*ph+rng.uniform(0,6.28))
    # broadband exhaust noise shaped by the fitted noise floor, gated by the firing pulses
    from scipy.signal import firwin2, lfilter
    edges=np.array(fit['noise_edges']); N=np.array(fit['noise'])
    fc=np.concatenate([[0],np.sqrt(edges[:-1]*edges[1:]),[SR/2]])/(SR/2); g=np.concatenate([[N[0]],N,[N[-1]*0.3]])
    taps=firwin2(511,np.clip(fc,0,1),g/g.max())
    nz=lfilter(taps,[1],rng.standard_normal(n))
    gate=0.55+0.45*np.maximum(0,np.sin(3*ph))**2               # noise bursts on each firing
    out+=nz*gate*(0.4+0.6*load)*np.abs(out).mean()*2.2/ (np.abs(nz).mean()+1e-9)*0.25
    # exhaust saturation
    out=np.tanh(out/np.abs(out).max()*1.8)
    return out
if __name__=="__main__":
    # rpm curve taken from the reference's measured pitch (10-16 s), firing tone / 3 * 60
    import wave
    tr=[363,378,349,363,335,347,351,316,316,330,349,371,359,361,345,355,292,341,357,357,351,357,359,333,324,375,367,365,367,375,339,302,316,380,371,378,363,312,279,289,302,316,326,341,361,365,339,361,333,371]
    t=np.linspace(0,6,len(tr)); T=np.arange(int(6*SR))/SR
    rpm=np.interp(T,t,np.array(tr)/3*60); load=np.ones_like(rpm)*0.9
    y=engine(rpm,load)
    tyre=np.frombuffer(subprocess.run(['ffmpeg','-v','error','-i','/home/claude/arabdrift/client/Assets/DriftKuwait/Resources/DriftKuwait/Audio/tyre_drift_roar.wav','-f','f32le','-ac','1','-ar',str(SR),'-'],capture_output=True).stdout,np.float32)
    tyre=np.resize(tyre,len(y)); y=y/np.abs(y).max()*0.8+tyre/np.abs(tyre).max()*0.25
    y=y/np.abs(y).max()*0.9
    open('six_syn.f32','wb').write(y.astype(np.float32).tobytes())
    subprocess.run(['ffmpeg','-v','error','-y','-f','f32le','-ar',str(SR),'-ac','1','-i','six_syn.f32','six_syn.wav'],check=True)
