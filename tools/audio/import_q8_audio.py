#!/usr/bin/env python3
"""Imports Dr Z's supplied audio (bible cues M/C/D/A/V/W/U) into Resources/DriftKuwait/Audio/Q8.
Loops are encoded untouched (they were cut to loop); one-shots get leading silence trimmed.
Everything is Ogg Vorbis q6 at the source rate. Usage: import_q8_audio.py <uploads dir>"""
import os, re, subprocess, sys
src = sys.argv[1]
dst = os.path.join(os.path.dirname(__file__), '../../client/Assets/DriftKuwait/Resources/DriftKuwait/Audio/Q8')
os.makedirs(dst, exist_ok=True)
seen = {}
for f in sorted(os.listdir(src)):
    m = re.match(r'^[0-9a-f]{8}-([MCDAVWU]\d\d_[A-Za-z0-9_]+)\.(wav|ogg)$', f)
    if not m: continue
    name = m.group(1)
    p = os.path.join(src, f)
    if name in seen and os.path.getmtime(p) < os.path.getmtime(seen[name]): continue
    seen[name] = p
for name, p in sorted(seen.items()):
    out = os.path.join(dst, name + '.ogg')
    loop = name.endswith('_loop') or name.startswith('M') and not name.startswith(('M11', 'M12'))
    af = [] if loop else ['-af', 'silenceremove=start_periods=1:start_threshold=-55dB:start_silence=0.004']
    if p.endswith('.ogg') and loop:
        subprocess.run(['cp', p, out], check=True)
    else:
        subprocess.run(['ffmpeg', '-v', 'error', '-y', '-i', p] + af + ['-c:a', 'libvorbis', '-q:a', '6', out], check=True)
    print(name, 'loop' if loop else 'one-shot')
print(len(seen), 'cues')
