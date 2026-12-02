import numpy as np, json, subprocess
from scipy.signal import lfilter, iirpeak, butter, sosfilt
SR=44100; rng=np.random.default_rng(11)
def lpn(n,hz):
    a=np.exp(-2*np.pi*hz/SR); return lfilter([1-a],[1,-a],rng.standard_normal(n))
def build(rpm, load, orders, amps, formants, drive, lope, crackle):
    n=len(rpm); crank=rpm/60.0; ph=2*np.pi*np.cumsum(crank)/SR
    out=np.zeros(n)
    for o,a in zip(orders,amps):
        if o*crank.max()>SR*0.45 or a<1e-3: continue
        am=1+0.35*lpn(n,35)*np.sqrt(o)
        lk=np.where(o>5, 0.3+0.7*load, 0.85+0.15*load)
        out+=a*lk*am*np.sin(o*ph+rng.uniform(0,6.28))
    # lope: the uneven cross-plane beat, strongest at low revs
    out*=1+lope*np.clip(1-(rpm-900)/4000,0.15,1)*np.sin(0.5*ph)
    # exhaust noise bursts on each firing
    nz=sosfilt(butter(2,[60,2500],btype='band',fs=SR,output='sos'),rng.standard_normal(n))
    out+=nz*(0.5+0.5*np.maximum(0,np.sin(4*ph)))*0.12*(0.4+0.6*load)*np.abs(out).mean()/(np.abs(nz).mean()+1e-9)
    # header / pipe resonances: the barrel boom
    for f,q,g in formants:
        b,a=iirpeak(f,q,fs=SR); out+=g*lfilter(b,a,out)
    # crackle and pops on the overrun (lift-offs)
    lift=(load<0.2)&(rpm>2500)
    pops=(rng.random(n)<0.0016)*lift
    env=lfilter([1],[1,-0.9985],pops.astype(float))
    out+=crackle*env*sosfilt(butter(2,[80,3000],btype='band',fs=SR,output='sos'),rng.standard_normal(n))*np.abs(out).max()
    out=np.tanh(out/np.abs(out).max()*drive)
    return out/np.abs(out).max()
fit=json.load(open('fit.json')); O=np.array(fit['orders']); A=np.array(fit['amp'])
# deep six: the fitted six with the low orders pushed up and a big pipe boom
A6=A.copy(); A6[O<=2]*=3.2; A6[O==0.5]*=4; A6[O>8]*=0.6
# V8 monster: cross-plane V8 orders (4 = firing, 0.5/1/1.5/2 lope and rumble), header rasp on top
O8=np.arange(1,41)*0.5; A8=np.full(len(O8),0.04)
for o,a in {0.5:0.55,1:0.8,1.5:0.5,2:0.9,2.5:0.35,3:0.4,4:1.0,5:0.3,6:0.35,8:0.45,12:0.18}.items(): A8[O8==o]=a
A8*=np.exp(-O8/30)
T=np.arange(int(8*SR))/SR
rpm=np.interp(T,[0,1.2,1.3,4,7,7.4,8],[900,900,1200,6800,6800,3500,6600])
rpm=np.where((T>4)&(T<7),6800-420*(np.sin(2*np.pi*5*T)>0.3)-280*np.sin(2*np.pi*0.7*T),rpm)
load=np.interp(T,[0,1.2,1.3,7,7.05,7.4,7.45,8],[0.15,0.15,1,1,0,0,1,1])
deep6=build(rpm,load,O,A6,[(95,2.5,1.4),(210,3,0.8)],2.6,0.15,0.6)
v8=build(rpm*0.92,load,O8,A8,[(75,2,1.8),(160,3,1.0),(420,4,0.3)],3.0,0.45,0.9)
for name,y in [('deep6',deep6),('v8monster',v8)]:
    open(name+'.f32','wb').write((y*0.85).astype(np.float32).tobytes())
    subprocess.run(['ffmpeg','-v','error','-y','-f','f32le','-ar',str(SR),'-ac','1','-i',name+'.f32',name+'.wav'],check=True)
