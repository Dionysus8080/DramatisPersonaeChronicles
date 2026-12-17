# v387: draw the grip before the fittings that sleeve it. The game's material may not record depth, so whatever is drawn
# last wins: with the grip last, its dark leather ends painted over the silver collar and pommel cap (hilt rectangles).
import numpy as np, struct, sys
src, dst = sys.argv[1], sys.argv[2]
b = bytearray(open(src, 'rb').read()); nv, ni = struct.unpack_from('<ii', b, 4); o = 12 + nv * (12 + 12 + 16 + 8)
T = np.frombuffer(bytes(b), '<i4', ni, o).reshape(-1, 3)
blade, collar, pommel, ring, grip = T[0:7854], T[7854:8174], T[8174:8574], T[8574:9510], T[9510:12198]
assert len(T) == 12198
N = np.concatenate([blade, grip, ring, collar, pommel]).astype('<i4')
b[o:o + ni * 4] = N.tobytes(); open(dst, 'wb').write(bytes(b)); print('reordered: blade, grip, ring, collar, pommel cap (each drawn before what sleeves it)')
