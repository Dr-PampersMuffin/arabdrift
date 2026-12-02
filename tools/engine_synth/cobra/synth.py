import numpy as np, subprocess, json, math
from scipy.signal import lfilter, firwin2, butter, sosfilt
SR=22050; rng=np.random.default_rng(4)
fit=json.load(open('cobra_fit.json')); BANDS=[(1400,np.array(fit['low'])),(3300,np.array(fit['mid'])),(5500,np.array(fit['high']))]
x=np.frombuffer(subprocess.run(['ffmpeg','-v','error','-i','ref.mp3','-f','f32le','-ac','1','-ar',str(SR),'-'],capture_output=True).stdout,np.float32)
# rpm track from the reference (same method as the fit), smoothed
exec(open('fit.py').read().split("print('tonal windows'")[0].replace("x=np.frombuffer","_x=np.frombuffer"))
t=np.array([r[0] for r in rows])+0.18; rp=np.array([r[1] for r in rows])
def amps_at(r):
    rs=[b[0] for b in BANDS]; 
    if r<=rs[0]: return BANDS[0][1]
    if r>=rs[-1]: return BANDS[-1][1]
    for (r0,a0),(r1,a1) in zip(BANDS[:-1],BANDS[1:]):
        if r0<=r<=r1: k=(r-r0)/(r1-r0); return a0*(1-k)+a1*k
def render(rpm, eq_taps=None, whine=0.0):
    n=len(rpm); crank=rpm/60; ph=2*np.pi*np.cumsum(crank)/SR
    out=np.zeros(n); blk=2048
    A=np.array([amps_at(r) for r in rpm[::blk]]); A=np.repeat(A,blk,axis=0)[:n]
    for k in range(40):
        if k>=A.shape[1]: break
        am=1+0.3*lfilter([0.01],[1,-0.99],rng.standard_normal(n))*10*np.sqrt((k+1)*0.5)/3
        out+=A[:,k]*am*np.sin((k+1)*0.5*ph+rng.uniform(0,6.28))
    out/=np.abs(out).max()
    nz=rng.standard_normal(n); gate=0.5+0.5*np.maximum(0,np.sin(4*ph))**2
    out+=nz*gate*0.25
    if eq_taps is not None: out=lfilter(eq_taps,[1],out)
    wph=2*np.pi*np.cumsum(crank*16.5)/SR; out+=whine*np.sin(wph)*np.clip((rpm-2000)/3000,0,1)*np.abs(out).max()
    out=np.tanh(out/np.percentile(np.abs(out),99.5)*1.6)
    return out/np.abs(out).max()*0.9
seg=(40.0,60.0)
T=np.arange(int((seg[1]-seg[0])*SR))/SR+seg[0]
rpm=np.interp(T,t,rp); rpm=lfilter([0.002],[1,-0.998],rpm-rpm[0])+rpm[0]
ref=x[int(seg[0]*SR):int(seg[1]*SR)]
edges=np.geomspace(40,8000,32)
def bands(y):
    n=4096; spec=np.zeros(len(edges)-1); c=0
    for i in range(0,len(y)-n,n//2):
        f=np.abs(np.fft.rfft(y[i:i+n]*np.hanning(n)))**2; fr=np.fft.rfftfreq(n,1/SR)
        spec+=[f[(fr>=edges[k])&(fr<edges[k+1])].mean() for k in range(len(edges)-1)]; c+=1
    s=10*np.log10(spec/c+1e-12); return s-s.mean()
y0=render(rpm); d=bands(ref)-bands(y0); print('before EQ: %.2f dB'%np.sqrt((d**2).mean()))
# corrective EQ from the measured difference (smooth), applied before the saturation
cent=np.sqrt(edges[:-1]*edges[1:]); g=10**(np.clip(d,-18,18)/20)
fq=np.concatenate([[0],cent,[SR/2]])/(SR/2); gg=np.concatenate([[g[0]],g,[g[-1]]])
taps=firwin2(1023,fq,gg)
for it in range(2):
    y1=render(rpm,taps,whine=0.06); d2=bands(ref)-bands(y1); print('after EQ pass %d: %.2f dB'%(it+1,np.sqrt((d2**2).mean())))
    g=g*10**(np.clip(d2,-6,6)/20*0.8); gg=np.concatenate([[g[0]],g,[g[-1]]]); taps=firwin2(1023,fq,gg)
y1=render(rpm,taps,whine=0.06); d2=bands(ref)-bands(y1); print('final: %.2f dB'%np.sqrt((d2**2).mean()))
json.dump({'eq_freq':cent.tolist(),'eq_gain_db':(20*np.log10(g)).tolist()},open('cobra_eq.json','w'))
open('syn.f32','wb').write(y1.astype(np.float32).tobytes())
subprocess.run(['ffmpeg','-v','error','-y','-f','f32le','-ar',str(SR),'-ac','1','-i','syn.f32','syn.wav'],check=True)
subprocess.run(['ffmpeg','-v','error','-y','-ss',str(seg[0]),'-t',str(seg[1]-seg[0]),'-i','ref.mp3','-ac','1','refseg.wav'],check=True)
