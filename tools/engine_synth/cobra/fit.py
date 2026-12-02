import numpy as np, subprocess, json
SR=22050
x=np.frombuffer(subprocess.run(['ffmpeg','-v','error','-i','ref.mp3','-f','f32le','-ac','1','-ar',str(SR),'-'],capture_output=True).stdout,np.float32)
n=8192; hop=2048; win=np.hanning(n)
cands=np.arange(11,125,0.25)   # crank Hz (660-7500 rpm)
rows=[]
for i in range(0,len(x)-n,hop):
    s=x[i:i+n]
    if np.sqrt((s**2).mean())<0.02: continue
    F=np.abs(np.fft.rfft(s*win)); fr=np.fft.rfftfreq(n,1/SR); L=np.log(F+1e-6)
    def score(c):
        ks=np.arange(1,25)*0.5*c; ks=ks[ks<SR/2-50]; idx=np.round(ks/(SR/n)).astype(int)
        # harmonic peaks vs the midpoints between them
        mid=np.round((ks+0.25*c)/(SR/n)).astype(int)
        return (L[idx]-L[mid]).mean()
    sc=np.array([score(c) for c in cands]); j=np.argmax(sc)
    if sc[j]<0.9: continue
    c=cands[j]
    # refine: avoid octave errors by preferring the lowest candidate with nearly the best score
    for div in [2,3]:
        if c/div>=11 and score(c/div)>sc[j]*0.85: c=c/div
    a=[]
    for k in range(1,41):
        f=k*0.5*c; w=(fr>f-0.15*c)&(fr<f+0.15*c)
        a.append(F[w].max() if w.any() and f<SR/2 else 0)
    rows.append((i/SR, c*60, np.array(a), sc[j]))
print('tonal windows', len(rows))
rpm=np.array([r[1] for r in rows]); print('rpm percentiles', np.percentile(rpm,[5,25,50,75,95]).astype(int))
out={}
for name,lo,hi in [('low',600,2200),('mid',2200,4500),('high',4500,8000)]:
    sel=[r[2]/r[2].max() for r in rows if lo<=r[1]<hi]
    if not sel: continue
    A=np.median(np.array(sel),0); A/=A.max(); out[name]=A.tolist()
    print(name, len(sel), ' '.join(f'{o*0.5:g}:{20*np.log10(a+1e-6):.0f}' for o,a in zip(range(1,41),A) if a>0.1))
json.dump(out,open('cobra_fit.json','w'))
# supercharger whine: strong narrow peaks above 1.5 kHz that are not on half-orders, as a ratio to crank
ratios=[]
for t,r,_,_ in rows:
    if r<3000: continue
    i=int(t*SR); s=x[i:i+n]; F=np.abs(np.fft.rfft(s*win)); fr=np.fft.rfftfreq(n,1/SR)
    b=(fr>1200)&(fr<6000); fb=fr[b]; Fb=F[b]
    k=np.argmax(Fb); ratios.append(fb[k]/(r/60))
ratios=np.array(ratios); print('top HF peak / crank ratio median %.2f  IQR %.2f-%.2f' % tuple(np.percentile(ratios,[50,25,75])))
