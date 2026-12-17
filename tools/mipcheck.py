# v385: distance check. Seen from afar the game draws the blurrier copies (mips) of a texture; if a model's painted
# areas sit on a dark, unused background, those copies mix it in and the model shows dark patches that grow and
# flicker with distance (Snikch's hilt "black rectangles", fixed in v384 by padding the texture: tools/blade_pad.py).
# For every model file of ours (SNKB .mesh) with a colour texture of the same name (<name>_diff.png, trailing
# _<number> dropped), this samples the texture under every triangle at full size and at the 1/16 copy and adds up
# the surface that turns clearly darker. More than LIMIT of the model: the build stops.
import os, re, struct, sys, numpy as np
from PIL import Image
root = sys.argv[1]; LIMIT = 0.04; bad = []; done = []; skipped = []
for dp, _, fs in os.walk(root):
    for f in sorted(fs):
        if not f.endswith('.mesh'): continue
        p = os.path.join(dp, f); b = open(p, 'rb').read()
        if b[:4] != b'SNKB': skipped.append(f + ' (format)'); continue
        nv, ni = struct.unpack_from('<ii', b, 4); o = 12
        V = np.frombuffer(b, '<f4', nv * 3, o).reshape(-1, 3); o += nv * 12 * 2 + nv * 16
        UV = np.frombuffer(b, '<f4', nv * 2, o).reshape(-1, 2); o += nv * 8
        T = np.frombuffer(b, '<i4', ni, o).reshape(-1, 3)
        # v388: broken shading data: a zero or invalid normal/tangent makes the shader produce NaN, which the screen effects
        # grow into black blocks (Snikch's hilt rectangles). tools/blade_tangents.py repairs tangents.
        Nn = np.frombuffer(b, '<f4', nv * 3, 12 + nv * 12).reshape(-1, 3); Tg = np.frombuffer(b, '<f4', nv * 4, 12 + nv * 24).reshape(-1, 4)
        nb = int((~np.isfinite(V).all(1)).sum() + (np.linalg.norm(Nn, axis=1) < 0.5).sum() + (np.linalg.norm(Tg[:, :3], axis=1) < 0.5).sum() + (~np.isfinite(Tg).all(1)).sum() + (~np.isfinite(UV).all(1)).sum())
        if nb: bad.append('%s: %d vertex(es) with a zero or invalid normal/tangent/position/UV (black blocks on screen)' % (f, nb))
        stem = re.sub(r'_\d+$', '', f[:-5]); tp = os.path.join(dp, stem + '_diff.png')
        if not os.path.exists(tp): skipped.append(f + ' (no ' + stem + '_diff.png)'); continue
        img = np.asarray(Image.open(tp).convert('RGB'), np.float32) / 255; h, w, _ = img.shape
        if h % 16 or w % 16: skipped.append(f + ' (texture size)'); continue
        far = img.reshape(h // 16, 16, w // 16, 16, 3).mean((1, 3))
        c = UV[T].mean(1); u = np.mod(c[:, 0], 1.0); v = np.mod(c[:, 1], 1.0)
        x = np.clip((u * w).astype(int), 0, w - 1); y = np.clip(((1 - v) * h).astype(int), 0, h - 1)
        near_l = img[y, x].mean(-1); far_l = far[y // 16, x // 16].mean(-1)
        area = np.linalg.norm(np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]), axis=1) / 2
        share = float(area[(near_l - far_l) > 0.15].sum() / max(area.sum(), 1e-9))
        (bad if share > LIMIT else done).append('%s with %s: %.1f%% of its surface darkens at a distance' % (f, stem + '_diff.png', share * 100))
for s in done: print('distance check: ' + s)
if skipped: print('distance check: not measured: ' + ', '.join(skipped))
if bad:
    print('BUILD STOPPED: model check:')
    for s in bad: print('  ' + s)
    sys.exit(1)
