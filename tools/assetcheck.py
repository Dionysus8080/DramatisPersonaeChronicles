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
