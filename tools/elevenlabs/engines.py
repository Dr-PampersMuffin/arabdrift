"""Per-car engine loops via ElevenLabs sound generation (looping), converted to 44.1 kHz mono wav, plus derived rasp/sub layers."""
import os, sys, json, subprocess, requests, concurrent.futures as cf
OUT = "/home/claude/arabdrift/client/Assets/DriftKuwait/Resources/DriftKuwait/Audio"
TMP = os.path.dirname(os.path.abspath(__file__))
ENG = {
 "six": "tuned 1980s Japanese 2.8 litre straight-six with triple side-draft carburettors and a loud straight-through header exhaust, smooth metallic howl with a raspy edge",
 "v8": "1980s American 5.0 litre V8 muscle car with a lumpy camshaft and loud dual exhaust, deep burbling cross-plane rumble, heavy chest-thumping bass",
 "four": "1980s Japanese 2.4 litre four-cylinder pickup truck engine with a loud aftermarket exhaust, gruff, buzzy and torquey, slightly rough",
}
RPM = {"idle": "idling at a steady 900 rpm, lumpy, no revving",
       "2000": "held at a steady 2000 rpm under light load, constant pitch",
       "4000": "held at a steady 4000 rpm at full throttle under load, aggressive, constant pitch",
       "6000": "screaming at a steady 6500 rpm at full throttle near the redline, constant pitch"}
def gen(eng, rpm):
    key = f"{eng}_{rpm}"; dst = f"{OUT}/{key}.wav"
    if os.path.exists(dst): return key + " exists"
    text = f"{ENG[eng]}, {RPM[rpm]}, recorded close to the exhaust, no gear changes, no tyres, no music, no other sounds, seamless loop"
    r = requests.post("https://api.elevenlabs.io/v1/sound-generation", headers={"xi-api-key": os.environ["ELEVENLABS_API_KEY"]},
                      json={"text": text, "duration_seconds": 6, "prompt_influence": 0.7, "loop": True, "model_id": "eleven_text_to_sound_v2"}, timeout=180)
    if r.status_code != 200: return f"{key} FAIL {r.status_code} {r.text[:200]}"
    mp3 = f"{TMP}/{key}.mp3"; open(mp3, "wb").write(r.content)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", mp3, "-ac", "1", "-ar", "44100", dst], check=True)
    # derived layers, as for the original engine: rasp (high-passed, driven) and sub (low-passed)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", dst, "-af", "highpass=f=900,acrusher=bits=10:mix=0.25,volume=1.6,alimiter=limit=0.9", f"{OUT}/{key}_rasp.wav"], check=True)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", dst, "-af", "lowpass=f=160,volume=2.2,alimiter=limit=0.9", f"{OUT}/{key}_sub.wav"], check=True)
    with open(f"{TMP}/provenance.jsonl", "a") as f: f.write(json.dumps({"key": key, "source": "ElevenLabs sound-generation eleven_text_to_sound_v2", "text": text}) + "\n")
    return key + " ok"
jobs = [(e, r) for e in ENG for r in RPM]
with cf.ThreadPoolExecutor(4) as ex:
    for res in ex.map(lambda a: gen(*a), jobs): print(res, flush=True)
