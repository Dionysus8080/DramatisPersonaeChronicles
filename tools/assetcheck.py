# v212: every mesh/texture file the helper names literally must ship in the release folder.
import re,os,sys,glob
helper,root=sys.argv[1],sys.argv[2]
have={f for _,_,fs in os.walk(root) for f in fs}
need=set()
for p in glob.glob(os.path.join(helper,'*.cs')):
    for m in re.finditer(r'"([A-Za-z0-9][A-Za-z0-9_]*\.(?:mesh|png|skm|mats))"',open(p,encoding='utf-8').read()):
        need.add(m.group(1))
miss=sorted(n for n in need if n not in have)
if miss: print("BUILD STOPPED: the helper loads files the release lacks: "+", ".join(miss)); sys.exit(1)
print("asset check: all %d named mesh/texture files ship"%len(need))
# v401: a glow map is read through its alpha: saved without one (RGB), the whole part glows and ignores the light
# (Thanquol's head was lit from within). Every *_glow.png must carry an alpha mask.
try:
    from PIL import Image
    bad=[]
    for d,_,fs in os.walk(root):
        for f in fs:
            if f.endswith('_glow.png'):
                im=Image.open(os.path.join(d,f))
                if 'A' not in im.getbands(): bad.append(f)
    if bad: print("BUILD STOPPED: glow map(s) without an alpha mask (the whole part would glow): "+", ".join(sorted(set(bad)))); sys.exit(1)
    print("glow check: every glow map carries an alpha mask")
except ImportError: print("glow check skipped (no PIL)")
