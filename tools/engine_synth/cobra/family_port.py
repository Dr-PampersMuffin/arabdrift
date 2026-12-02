import numpy as np, re, math, subprocess, sys
src=open('/home/claude/arabdrift/client/Assets/DriftKuwait/Scripts/Audio/EngineVoice.cs').read()
def arr(n): return np.array([float(v[:-1]) for v in re.search(n+r' = \{([^}]*)\}',src).group(1).replace(' ','').split(',')])
SR=44100; N=2048
NORM=0.3
P=dict(bandRpm=[1400,3300,5500],bands=[arr('CobraLow'),arr('CobraMid'),arr('CobraHigh')],eqF=arr('CobraEqF'),eqDb=arr('CobraEqDb'),
       fo=4,forms=[(560,1.2,0.5),(110,0.8,1.2),(55,1.0,0.6)],drive=1.6,lope=0.2,crackle=0.9,noise=0.2,wr=16.5,wl=0.06,rough=0.25,lp=3200,norm=NORM,level=0.8,pitch=1.0,echoMs=0,echoMix=0,echoFb=0,whistle=0)
BASE=dict(P)
def eq(hz):
    f=P['eqF'];d=P['eqDb']; return 10**(np.interp(np.log(hz),np.log(f),d)/20)
x=np.arange(N)/N*2*np.pi; sint=np.sin(x)
def build():
    global tOn,tOff
    rnd=np.random.default_rng(1234); ph=rnd.random(40)*2*np.pi
    sets=P['bands'] if P.get('amp') is None else [P['amp']]
    rpms=P['bandRpm'] if P.get('amp') is None else [4000]
    tOn=[];tOff=[]
    for b,am in enumerate(sets):
        g=am*np.array([eq((o+1)*0.5*rpms[b]/60) for o in range(40)])
        on=np.zeros(N); off=np.zeros(N)
        for o in range(40):
            sv=g[o]*np.sin((o+1)*x+ph[o]); on+=sv; off+=sv*(0.3 if (o+1)*0.5>5 else 0.85)
        tOn.append(on); tOff.append(off)
    m=max(np.abs(t).max() for t in tOn); tOn=[t/m for t in tOn]; tOff=[t/m for t in tOff]
co=[]
for f,q,g in P['forms']:
    w0=2*math.pi*f/SR; al=math.sin(w0)/(2*q); a0=1+al; co.append([al/a0,0,-al/a0,-2*math.cos(w0)/a0,(1-al)/a0,0.,0.,g])
lpK=1-math.exp(-2*math.pi*P['lp']/SR)
def render(rpm,load):
    R=np.random.default_rng(5); out=np.zeros(len(rpm)); phase=0.; cg=1.; ct=1.; nhp=0.; nlp=0.; pop=0.; wp=0.; sr_=900.; sl=0.; rl=0.; lps=0.; pre=[]
    br=P['bandRpm']; tw=[0.]; ep=[0]; ebuf=np.zeros(int(P['echoMs']*0.001*SR)) if P['echoMs']>0 else None
    for i in range(len(rpm)):
        sr_+=(rpm[i]-sr_)*0.002; sl+=(load[i]-sl)*0.0015
        phase+=sr_*P['pitch']/120/SR
        if phase>=1: phase-=1; ct=1+R.uniform(-1,1)*0.12
        cg+=(ct-cg)*0.01
        pos=phase*N; k0=int(pos); fr=pos-k0; k1=(k0+1)&(N-1); k0&=N-1
        def S(b): on=tOn[b][k0]+(tOn[b][k1]-tOn[b][k0])*fr; off=tOff[b][k0]+(tOff[b][k1]-tOff[b][k0])*fr; return off+(on-off)*sl
        if len(tOn)==1: v=S(0)
        elif sr_<=br[0]: v=S(0)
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
        wp+=sr_*P['pitch']/60*P['wr']/SR; wp-=int(wp); y+=sint[int(wp*N)&(N-1)]*P['wl']/max(P['norm'],0.05)*sl*min(max((sr_-2000)/3000,0),1)
        if P['whistle']:
            bst=min(1,max(0,(sr_-3000)/3000))*sl; tw[0]+=(1800+bst*3200)/SR; tw[0]-=int(tw[0]); y+=sint[int(tw[0]*N)&(N-1)]*0.06*bst*sl*P['whistle']/max(P['norm'],0.05)*0.5
        lps+=(y-lps)*lpK; y=lps; pre.append(abs(y))
        z=max(-3,min(3,y*P['norm']*P['drive'])); sv=z*(27+z*z)/(27+9*z*z)*P['level']*(0.55+0.45*sl)
        if P['whistle'] and sr_>3000 and False:
            tw[0]+=(1800+min(1,(sr_-3000)/3000)*3200)/SR; tw[0]-=int(tw[0]); sv+=0.06*min(1,(sr_-3000)/3000)*sl*sint[int(tw[0]*N)&(N-1)]*0.5
        if ebuf is not None:
            e=ebuf[ep[0]]; ebuf[ep[0]]=sv+e*P['echoFb']; ep[0]=(ep[0]+1)%len(ebuf); sv=sv*(1-P['echoMix']*0.5)+e*P['echoMix']
        out[i]=sv
    print('pre-sat p99 %.2f'%np.percentile(pre,99)); return out
T=np.arange(int(10*SR))/SR
rpm=np.interp(T,[0,1.5,1.7,2.0,2.6,2.8,3.1,3.8,6.8,8.5,8.8,10],[800,800,3800,900,800,4800,900,850,6200,6200,2500,800])
rpm=np.where((T>6.8)&(T<8.5),6200-350*(np.sin(2*np.pi*6*T)>0.3),rpm)
load=np.interp(T,[0,1.5,1.55,2.0,2.05,2.6,2.65,3.1,3.15,3.8,3.85,8.5,8.55,10],[0.1,0.1,1,1,0,0,1,1,0,0,1,1,0,0])
D6=arr('Deep6'); F4=arr('Four')
VAR={'cobra':{},
 'cobra_deep':dict(amp=D6,fo=3,pitch=0.9,lope=0.3,wl=0,forms=[(520,1.2,0.45),(100,0.8,1.3),(52,1.0,0.9)],echoMs=95,echoMix=0.28,echoFb=0.25),
 'cobra_light':dict(amp=D6,fo=3,pitch=1.15,lp=5200,drive=2.0,lope=0.1,wl=0,forms=[(700,1.4,0.6),(140,1,0.8)],echoMs=70,echoMix=0.2,echoFb=0.18),
 'cobra_turbo':dict(amp=D6,fo=3,pitch=1.0,lope=0.08,wl=0,whistle=2.2,lp=3800,forms=[(600,1.2,0.5),(120,0.9,1.0)],echoMs=85,echoMix=0.25,echoFb=0.22),
 'cobra_truck':dict(amp=F4,fo=2,pitch=0.75,lope=0.5,lp=2200,drive=2.1,wl=0,forms=[(420,1.2,0.4),(85,0.8,1.5),(42,1.0,1.1)],echoMs=125,echoMix=0.32,echoFb=0.32)}
parts=[]
for k in ['cobra_deep','cobra','cobra_light','cobra_turbo','cobra_truck']:
    P.clear(); P.update(BASE); P['amp']=None; P.update(VAR[k]); build()
    co.clear()
    for f,q,g in P['forms']:
        w0=2*math.pi*f/SR; al=math.sin(w0)/(2*q); a0=1+al; co.append([al/a0,0,-al/a0,-2*math.cos(w0)/a0,(1-al)/a0,0.,0.,g])
    lpK=1-math.exp(-2*math.pi*P['lp']/SR)
    y=render(rpm,load); print(k,'peak %.2f rms %.3f'%(np.abs(y).max(),np.sqrt((y**2).mean()))); parts+=[y,np.zeros(int(0.5*SR))]
y=np.concatenate(parts); open('fam2.f32','wb').write(y.astype(np.float32).tobytes())
subprocess.run(['ffmpeg','-v','error','-y','-f','f32le','-ar',str(SR),'-ac','1','-i','fam2.f32','-af','loudnorm=I=-14','-b:a','192k','Q8_engine_family2.mp3'],check=True)
