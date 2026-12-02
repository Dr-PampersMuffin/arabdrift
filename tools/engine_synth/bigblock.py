# Big-block V8 voice, same structure as the game's EngineVoice plus: rpm scale (lower firing pitch), body low-pass,
# supercharger whine, sub "chest" layer. Vectorised where possible for quick iteration.
import numpy as np, subprocess, math
from scipy.signal import lfilter, butter, sosfilt
SR=44100; rng=np.random.default_rng(3)
def voice(rpm, load, amps, scale, forms, lp, drive, lope, whine, sub, crackle):
    n=len(rpm); f=rpm*scale/120.0; ph=2*np.pi*np.cumsum(f)/SR   # one cycle = two (scaled) crank turns
    load_s=lfilter([0.0015],[1,-0.9985],load); 
    out=np.zeros(n)
    for o,a in enumerate(amps):
        h=o+1; order=h*0.5
        if a<1e-3: continue
        lk=np.where(order>5,0.3,0.85)*(1-load_s)+load_s
        out+=a*lk*np.sin(h*ph+rng.uniform(0,6.28))
    out/=np.abs(out).max()
    cyc=np.floor(ph/(2*np.pi)); jit=1+0.14*rng.uniform(-1,1,int(cyc.max())+2)[cyc.astype(int)]
    out*=lfilter([0.01],[1,-0.99],jit)/0.01*0.01*100/100
    out*=1+lope*np.clip(1-(rpm-900)/4000,0.15,1)*np.sin(ph)          # big-cam lope
    gate=np.maximum(0,np.sin(8*ph/2*2/2*1)); gate=0.5+0.5*gate**2     # firing bursts (V8: 4 per crank turn = 8 per cycle)
    gate=0.5+0.5*np.maximum(0,np.sin(8*ph))**2
    nz=sosfilt(butter(2,[50,1500],btype='band',fs=SR,output='sos'),rng.standard_normal(n))
    out+=nz/np.abs(nz).max()*gate*0.35*(0.4+0.6*load_s)
    pop=np.zeros(n); lift=(load_s<0.2)&(rpm>2500); idx=np.where(lift&(rng.random(n)<0.0018))[0]; pop[idx]=1
    out+=crackle*lfilter([1],[1,-0.9985],pop)*rng.uniform(-1,1,n)
    y=out.copy()
    for fc,q,g in forms:
        w0=2*math.pi*fc/SR; al=math.sin(w0)/(2*q); a0=1+al
        y+=g*lfilter([al/a0,0,-al/a0],[1,-2*math.cos(w0)/a0,(1-al)/a0],out)
    y=sosfilt(butter(2,lp,fs=SR,output='sos'),y)                   # big mufflers/headers swallow the fizz
    # chest sub: an octave under the firing fundamental of one bank
    y+=sub*np.sin(ph*1)*(0.6+0.4*load_s)
    y=np.tanh(y/np.percentile(np.abs(y),99.5)*drive)
    # supercharger whine (blower spins with the crank)
    wph=2*np.pi*np.cumsum(rpm/60*13.0)/SR
    y+=whine*np.sin(wph)*load_s*np.clip((rpm-1500)/4000,0,1)
    return y/np.abs(y).max()*0.9
V8=np.full(40,0.03)
for o,a in {0.5:0.9,1:1.0,1.5:0.6,2:1.0,2.5:0.4,3:0.45,4:0.9,5:0.25,6:0.3,8:0.3}.items(): V8[int(o*2)-1]=a
V8*=np.exp(-np.arange(1,41)*0.5/14)
T=np.arange(int(9*SR))/SR
rpm=np.interp(T,[0,1.5,1.6,4.5,7,7.3,7.8,9],[850,850,1100,6600,6600,3200,3000,6400])
rpm=np.where((T>4.5)&(T<7),6600-400*(np.sin(2*np.pi*5*T)>0.3),rpm)
load=np.interp(T,[0,1.5,1.55,7,7.05,7.8,7.85,9],[0.1,0.1,1,1,0,0,1,1])
# idle blips at the start (rev in place)
for t0 in [0.5,1.0]: rpm=np.where((T>t0)&(T<t0+0.25),850+2600*np.sin(np.pi*(T-t0)/0.25),rpm)
variants={
 "A_blower_bigblock": dict(scale=0.72, forms=[(55,1.8,2.4),(110,2.2,1.6),(230,3,0.6)], lp=1400, drive=2.4, lope=0.5, whine=0.10, sub=0.5, crackle=0.8),
 "C_growl_phone":     dict(scale=0.66, forms=[(52,1.8,2.2),(120,2,1.8),(260,2.5,1.0)], lp=2200, drive=3.4, lope=0.5, whine=0.12, sub=0.35, crackle=0.9),
 "B_truck_headers":   dict(scale=0.6,  forms=[(48,1.6,2.8),(95,2,1.8),(190,3,0.8)],   lp=1100, drive=2.8, lope=0.55, whine=0.07, sub=0.7, crackle=0.9),
}
parts=[]
for k,v in variants.items():
    y=voice(rpm,load,V8,**v); parts+=[y,np.zeros(int(0.6*SR))]
    F=np.abs(np.fft.rfft(y))**2; fr=np.fft.rfftfreq(len(y),1/SR); print(k,'below150Hz %.2f centroid %.0f'%(F[fr<150].sum()/F.sum(),(fr*F).sum()/F.sum()))
x=np.concatenate(parts); open('big.f32','wb').write(x.astype(np.float32).tobytes())
subprocess.run(['ffmpeg','-v','error','-y','-f','f32le','-ar',str(SR),'-ac','1','-i','big.f32','-af','loudnorm=I=-14','-b:a','192k','Q8_bigblock.mp3'],check=True)
