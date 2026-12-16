import sys, struct, os, numpy as np
from collections import defaultdict
def read_mesh(p):
    b=open(p,'rb').read(); m=b[:4].decode(); o=4
    nv,ni=struct.unpack_from('<ii',b,o); o+=8
    if m=='SNK2': o+=4
    if m=='SNKM':
        ns=struct.unpack_from('<i',b,o)[0]; o+=4+4*ns
    V=np.frombuffer(b,'<f4',nv*3,o).reshape(-1,3); o+=nv*12; o+=nv*12+nv*16+nv*8
    if m in('SNKS','SNK2','SNKM'): o+=nv*16+nv*16
    # find triangles: try at end
    T=np.frombuffer(b,'<i4',ni,len(b)-ni*4).reshape(-1,3)
    if T.max()>=nv or T.min()<0: return V,None
    return V,T
def read_aug(p):
    V=[];T=[]
    for l in open(p):
        s=l.split()
        if not s: continue
        if s[0]=='v': V.append([float(x) for x in s[1:4]])
        elif s[0]=='t': T.append([int(x) for x in s[1:4]])
    return np.array(V),np.array(T)
def comps(V,T):
    key=np.round(V/2e-4).astype(np.int64); _,w=np.unique(key,axis=0,return_inverse=True); w=w.ravel()
    par=list(range(w.max()+1))
    def f(a):
        while par[a]!=a: par[a]=par[par[a]]; a=par[a]
        return a
    for t in T:
        a,b,c=f(w[t[0]]),f(w[t[1]]),f(w[t[2]]); par[b]=a; par[f(c)]=a
    root=np.array([f(i) for i in range(len(par))])
    tc=root[w[T[:,0]]]
    out=[]
    for r in np.unique(tc):
        tt=T[tc==r]; vi=np.unique(tt); P=V[vi]
        c=P-P.mean(0); 
        if len(P)<4: continue
        s=np.linalg.svd(c,full_matrices=False)[2]; ext=np.sort(np.ptp(c@s.T,axis=0))
        E=defaultdict(int)
        for t in w[tt]:
            for a,b in((t[0],t[1]),(t[1],t[2]),(t[2],t[0])): E[(min(a,b),max(a,b))]+=1
        bd=sum(1 for v in E.values() if v==1)
        out.append((len(tt),ext,bd,len(E)))
    return out
for p in sys.argv[1:]:
    try: V,T=read_aug(p) if p.endswith('.aug') else read_mesh(p)
    except Exception as e: print(p,'ERR',e); continue
    if T is None or len(T)==0: print(p,'no tris'); continue
    flags=[]
    for nt,ext,bd,ne in comps(V,T):
        thin = ext[0]<0.0015 and ext[1]>0.02
        sheet = bd > 0.15*ne
        if thin or sheet: flags.append('%d tris ext(mm) %s open-edges %d/%d%s%s'%(nt,np.round(ext*1000,1),bd,ne,' THIN' if thin else '',' SHEET' if sheet else ''))
    print(os.path.relpath(p), len(V),'verts:', 'ok' if not flags else '')
    for f in flags[:6]: print('    ',f)
    if len(flags)>6: print('     ... %d more'%(len(flags)-6))
