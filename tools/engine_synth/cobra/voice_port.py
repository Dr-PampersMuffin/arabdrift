import numpy as np, re, math, subprocess, sys
src=open('/home/claude/arabdrift/client/Assets/DriftKuwait/Scripts/Audio/EngineVoice.cs').read()
def arr(n): return np.array([float(v[:-1]) for v in re.search(n+r' = \{([^}]*)\}',src).group(1).replace(' ','').split(',')])
SR=44100; N=2048
NORM=float(sys.argv[1]) if len(sys.argv)>1 else 0.3
P=dict(bandRpm=[1400,3300,5500],bands=[arr('CobraLow'),arr('CobraMid'),arr('CobraHigh')],eqF=arr('CobraEqF'),eqDb=arr('CobraEqDb'),
       fo=4,forms=[(560,1.2,0.5),(110,0.8,1.2),(55,1.0,0.6)],drive=1.6,lope=0.2,crackle=0.9,noise=0.2,wr=16.5,wl=0.06,rough=0.25,lp=3200,norm=NORM,level=0.5)
def eq(hz):
    f=P['eqF'];d=P['eqDb']; return 10**(np.interp(np.log(hz),np.log(f),d)/20)
rnd=np.random.default_rng(1234); ph=rnd.random(40)*2*np.pi; x=np.arange(N)/N*2*np.pi
tOn=[];tOff=[]
for b,am in enumerate(P['bands']):
    g=am*np.array([eq((o+1)*0.5*P['bandRpm'][b]/60) for o in range(40)])
    on=np.zeros(N); off=np.zeros(N)
    for o in range(40):
        s=g[o]*np.sin((o+1)*x+ph[o]); on+=s; off+=s*(0.3 if (o+1)*0.5>5 else 0.85)
    tOn.append(on); tOff.append(off)
m=max(np.abs(t).max() for t in tOn); tOn=[t/m for t in tOn]; tOff=[t/m for t in tOff]; sint=np.sin(x)
co=[]
for f,q,g in P['forms']:
    w0=2*math.pi*f/SR; al=math.sin(w0)/(2*q); a0=1+al; co.append([al/a0,0,-al/a0,-2*math.cos(w0)/a0,(1-al)/a0,0.,0.,g])
lpK=1-math.exp(-2*math.pi*P['lp']/SR)
def render(rpm,load):
    R=np.random.default_rng(5); out=np.zeros(len(rpm)); phase=0.; cg=1.; ct=1.; nhp=0.; nlp=0.; pop=0.; wp=0.; sr_=900.; sl=0.; rl=0.; lps=0.; pre=[]
    br=P['bandRpm']
    for i in range(len(rpm)):
        sr_+=(rpm[i]-sr_)*0.002; sl+=(load[i]-sl)*0.0015
        phase+=sr_/120/SR
        if phase>=1: phase-=1; ct=1+R.uniform(-1,1)*0.12
        cg+=(ct-cg)*0.01
        pos=phase*N; k0=int(pos); fr=pos-k0; k1=(k0+1)&(N-1); k0&=N-1
        def S(b): on=tOn[b][k0]+(tOn[b][k1]-tOn[b][k0])*fr; off=tOff[b][k0]+(tOff[b][k1]-tOff[b][k0])*fr; return off+(on-off)*sl
        if sr_<=br[0]: v=S(0)
        elif sr_>=br[-1]: v=S(2)
        else:
            b=0 if sr_<br[1] else 1; kk=(sr_-br[b])/(br[b+1]-br[b]); v=S(b)*(1-kk)+S(b+1)*kk
        v*=cg; rl+=(R.uniform(-1,1)-rl)*0.005; v*=1+P['rough']*rl*6
        lk=P['lope']*min(max(1-(sr_-900)/4000,0.15),1); v*=1+lk*sint[k0]
        fk=int(phase*P['fo']*2*N)&(N-1); gt=max(0,sint[fk]); gt=0.5+0.5*gt*gt
        w=R.uniform(-1,1); nhp+=(w-nhp)*0.01; hp=w-nhp; nlp+=(hp-nlp)*0.3
        v+=nlp*gt*P['noise']*(0.4+0.6*sl)*3
        if sl<0.2 and sr_>2500 and R.uniform(-1,1)>0.9965: pop=1.
        pop*=0.9985; v+=P['crackle']*pop*R.uniform(-1,1)*1.2
        y=v
        for c in co:
            o=c[0]*v+c[5]; c[5]=c[1]*v-c[3]*o+c[6]; c[6]=c[2]*v-c[4]*o; y+=c[7]*o
        wp+=sr_/60*P['wr']/SR; wp-=int(wp); y+=sint[int(wp*N)&(N-1)]*P['wl']/max(P['norm'],0.05)*sl*min(max((sr_-2000)/3000,0),1)
        lps+=(y-lps)*lpK; y=lps; pre.append(abs(y))
        z=max(-3,min(3,y*P['norm']*P['drive'])); out[i]=z*(27+z*z)/(27+9*z*z)*P['level']*(0.55+0.45*sl)
    print('pre-sat p99 %.2f'%np.percentile(pre,99)); return out
T=np.arange(int(10*SR))/SR
rpm=np.interp(T,[0,1.5,1.7,2.0,2.6,2.8,3.1,3.8,6.8,8.5,8.8,10],[800,800,3800,900,800,4800,900,850,6200,6200,2500,800])
rpm=np.where((T>6.8)&(T<8.5),6200-350*(np.sin(2*np.pi*6*T)>0.3),rpm)
load=np.interp(T,[0,1.5,1.55,2.0,2.05,2.6,2.65,3.1,3.15,3.8,3.85,8.5,8.55,10],[0.1,0.1,1,1,0,0,1,1,0,0,1,1,0,0])
y=render(rpm,load); print('peak %.2f rms %.3f'%(np.abs(y).max(),np.sqrt((y**2).mean())))
open('ing.f32','wb').write(y.astype(np.float32).tobytes())
subprocess.run(['ffmpeg','-v','error','-y','-f','f32le','-ar',str(SR),'-ac','1','-i','ing.f32','ingame.wav'],check=True)
