# v388: repair zero or invalid normals/tangents in our SNKB model files (normalising zero gives NaN -> black blocks on screen).
# Normals: area-weighted direction of the faces using the vertex. Tangents: at right angles to the normal.
import numpy as np, struct, sys
for p in sys.argv[1:]:
    b = bytearray(open(p, 'rb').read()); nv, ni = struct.unpack_from('<ii', b, 4)
    oV, oN, oT, oI = 12, 12 + nv * 12, 12 + nv * 24, 12 + nv * 48
    V = np.frombuffer(bytes(b), '<f4', nv * 3, oV).reshape(-1, 3).astype(np.float64)
    N = np.frombuffer(bytes(b), '<f4', nv * 3, oN).reshape(-1, 3).copy()
    T = np.frombuffer(bytes(b), '<f4', nv * 4, oT).reshape(-1, 4).copy()
    I = np.frombuffer(bytes(b), '<i4', ni, oI).reshape(-1, 3)
    badN = np.where((np.linalg.norm(N, axis=1) < 0.5) | ~np.isfinite(N).all(1))[0]
    if len(badN):
        fn = np.cross(V[I[:, 1]] - V[I[:, 0]], V[I[:, 2]] - V[I[:, 0]]); acc = np.zeros((nv, 3))
        for k in range(3): np.add.at(acc, I[:, k], fn)
        for i in badN:
            a = acc[i]; L = np.linalg.norm(a); N[i] = a / L if L > 1e-12 else np.array([0, 1, 0])
    badT = np.where((np.linalg.norm(T[:, :3], axis=1) < 0.5) | ~np.isfinite(T).all(1))[0]
    for i in badT:
        n = N[i].astype(np.float64); a = np.array([0, 1, 0]) if abs(n[1]) < 0.9 else np.array([1, 0, 0])
        t = np.cross(a, n); t /= np.linalg.norm(t); T[i, :3] = t; T[i, 3] = 1 if T[i, 3] >= 0 else -1
    # a repaired normal must keep its tangent at right angles
    for i in badN:
        n = N[i].astype(np.float64); t = T[i, :3].astype(np.float64); t = t - n * np.dot(n, t); L = np.linalg.norm(t)
        if L < 1e-6: a = np.array([0, 1, 0]) if abs(n[1]) < 0.9 else np.array([1, 0, 0]); t = np.cross(a, n); L = np.linalg.norm(t)
        T[i, :3] = t / L
    b[oN:oN + nv * 12] = N.astype('<f4').tobytes(); b[oT:oT + nv * 16] = T.astype('<f4').tobytes(); open(p, 'wb').write(bytes(b))
    print('%s: %d normal(s), %d tangent(s) repaired' % (p.split('/')[-1], len(badN), len(badT)))
