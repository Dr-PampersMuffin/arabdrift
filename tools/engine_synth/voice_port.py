# Line-by-line port of EngineVoice.Render to check level, clipping and sound of the in-game algorithm
import numpy as np, re, subprocess, math, sys
src=open('/home/claude/arabdrift/client/Assets/DriftKuwait/Scripts/Audio/EngineVoice.cs').read()
def arr(name): return np.array([float(v[:-1]) for v in re.search(name+r' = \{([^}]*)\}',src).group(1).replace(' ','').split(',')])
P={'deep6':dict(norm=0.23,amp=arr('Deep6'),fo=3,form=[(95,2.5,1.4),(210,3,0.8)],drive=2.6,lope=0.15,crackle=0.6,whistle=0),
   'deep6t':dict(norm=0.23,amp=arr('Deep6'),fo=3,form=[(100,2.5,1.3),(230,3,0.8)],drive=2.4,lope=0.12,crackle=0.7,whistle=1),
   'v8monster':dict(norm=0.245,amp=arr('V8'),fo=4,form=[(75,2,1.8),(160,3,1.0),(420,4,0.3)],drive=3.0,lope=0.45,crackle=0.9,whistle=0),
   'deep4':dict(norm=0.31,amp=arr('Four'),fo=2,form=[(90,2.5,1.3),(240,3,0.7)],drive=2.8,lope=0.25,crackle=0.7,whistle=0)}
SR=44100; N=2048
def render(p,rpm,load,boost):
    rnd=np.random.default_rng(1234); ph=rnd.random(len(p['amp']))*2*np.pi
    x=np.arange(N)/N*2*np.pi; on=np.zeros(N); off=np.zeros(N)
    for o,a in enumerate(p['amp']):
        s=a*np.sin((o+1)*x+ph[o]); on+=s; off+=s*(0.3 if (o+1)*0.5>5 else 0.85)
    m=np.abs(on).max(); on/=m; off/=m; sint=np.sin(x)
    co=[]
    for f,q,g in p['form']:
        w0=2*math.pi*f/SR; al=math.sin(w0)/(2*q); a0=1+al; co.append([al/a0,0,-al/a0,-2*math.cos(w0)/a0,(1-al)/a0,0.,0.,g])
    out=np.zeros(len(rpm)); phase=0.; cg=1.; ct=1.; nhp=0.; nlp=0.; pop=0.; wp=0.; sr_=900.; sl=0.
    R=np.random.default_rng(5)
    for i in range(len(rpm)):
        sr_+= (rpm[i]-sr_)*0.002; sl+=(load[i]-sl)*0.0015
        phase+=sr_/120/SR
        if phase>=1: phase-=1; ct=1+R.uniform(-1,1)*0.12
        cg+=(ct-cg)*0.01
        pos=phase*N; k0=int(pos); fr=pos-k0; k1=(k0+1)&(N-1); k0&=N-1
        v=(off[k0]+(off[k1]-off[k0])*fr)*(1-sl)+(on[k0]+(on[k1]-on[k0])*fr)*sl; v*=cg
        lk=p['lope']*min(max(1-(sr_-900)/4000,0.15),1); v*=1+lk*sint[k0]
        fk=int(phase*p['fo']*2*N)&(N-1); gt=max(0,sint[fk]); gt=0.5+0.5*gt*gt
        w=R.uniform(-1,1); nhp+=(w-nhp)*0.01; hp=w-nhp; nlp+=(hp-nlp)*0.3
        v+=nlp*gt*0.12*(0.4+0.6*sl)*3
        if sl<0.2 and sr_>2500 and R.uniform(-1,1)>0.9965: pop=1.
        pop*=0.9985; v+=p['crackle']*pop*R.uniform(-1,1)*1.2
        y=v
        for c in co:
            o=c[0]*v+c[5]; c[5]=c[1]*v-c[3]*o+c[6]; c[6]=c[2]*v-c[4]*o; y+=c[7]*o
        if p['whistle'] and boost[i]>0.05:
            wp+=(1800+boost[i]*3200)/SR; wp-=int(wp); y+=sint[int(wp*N)&(N-1)]*0.06*boost[i]*sl
        z=max(-3,min(3,y*p['norm']*p['drive'])); s=z*(27+z*z)/(27+9*z*z)*0.5*(0.55+0.45*sl)
        out[i]=s
    return out
T=np.arange(int(7*SR))/SR
rpm=np.interp(T,[0,1,1.1,3.8,6,6.3,7],[900,900,1200,6900,6900,3500,6500]); rpm=np.where((T>3.8)&(T<6),6900-420*(np.sin(2*np.pi*5*T)>0.3),rpm)
load=np.interp(T,[0,1,1.05,6,6.05,6.3,6.35,7],[0.1,0.1,1,1,0,0,1,1]); boost=np.clip((rpm-3000)/3000,0,1)*load
parts=[]
for k in ['deep6','deep6t','v8monster','deep4']:
    y=render(P[k],rpm,load,boost); print(k,'peak %.2f rms %.3f'%(np.abs(y).max(),np.sqrt((y**2).mean()))); parts+= [y,np.zeros(int(0.5*SR))]
y=np.concatenate(parts); open('ingame.f32','wb').write(y.astype(np.float32).tobytes())
subprocess.run(['ffmpeg','-v','error','-y','-f','f32le','-ar',str(SR),'-ac','1','-i','ingame.f32','-b:a','192k','Q8_ingame_engines.mp3'],check=True)
