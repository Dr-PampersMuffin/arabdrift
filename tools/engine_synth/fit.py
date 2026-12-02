import numpy as np, subprocess, json
SR=22050
x=np.frombuffer(subprocess.run(['ffmpeg','-v','error','-ss','0.5','-t','46','-i','../tt/v.mp4','-f','f32le','-ac','1','-ar',str(SR),'-'],capture_output=True).stdout,np.float32)
n=8192; orders=np.arange(1,41)*0.5   # half-orders of crank speed, up to 20th
amps=[]; noise=[]; f0s=[]
edges=np.geomspace(60,10000,30)
for i in range(0,len(x)-n,n//2):
    s=x[i:i+n]; 
    if np.sqrt((s**2).mean())<0.05: continue
    F=np.abs(np.fft.rfft(s*np.hanning(n))); fr=np.fft.rfftfreq(n,1/SR)
    b=(fr>290)&(fr<420)
    if F[b].max()< 8*np.median(F[(fr>200)&(fr<600)]): continue   # need a clear firing tone (engine near the limiter)
    fire=fr[b][np.argmax(F[b])]; crank=fire/3
    f0s.append(crank)
    a=[]
    for o in orders:
        k=o*crank; w=(fr>k-crank*0.18)&(fr<k+crank*0.18)
        a.append(F[w].max() if w.any() else 0)
    amps.append(a)
    # noise floor per band = median magnitude (between harmonics)
    noise.append([np.median(F[(fr>=edges[j])&(fr<edges[j+1])]) for j in range(len(edges)-1)])
amps=np.array(amps); noise=np.array(noise)
A=np.median(amps,0); N=np.median(noise,0)
ref=A.max(); A=A/ref; N=N/ref
print("windows",len(amps),"crank Hz median",np.median(f0s),"-> rpm",np.median(f0s)*60)
for o,a in zip(orders,A): print(f"order {o:4.1f}: {20*np.log10(a+1e-6):6.1f} dB")
json.dump({"orders":orders.tolist(),"amp":A.tolist(),"noise_edges":edges.tolist(),"noise":N.tolist(),"rpm":float(np.median(f0s)*60)},open('fit.json','w'))
