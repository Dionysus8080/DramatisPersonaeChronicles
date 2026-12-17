# v384: pad every UV island outward (nearest island texel) so far mip levels no longer mix in the dark background
import numpy as np, sys; from PIL import Image; from scipy import ndimage
src, dst = sys.argv[1], sys.argv[2]
d = np.array(Image.open(f'{src}/snikch_blade_diff.png'))
bg = np.all(d[..., :3] == 20, -1)
print('background fraction', bg.mean().round(3))
_, (iy, ix) = ndimage.distance_transform_edt(bg, return_indices=True)
for n in ['diff', 'spec', 'norm']:
    a = np.array(Image.open(f'{src}/snikch_blade_{n}.png'))
    a = a[iy, ix]
    Image.fromarray(a).save(f'{dst}/snikch_blade_{n}.png')
Image.open(f'{src}/snikch_blade_glow.png').save(f'{dst}/snikch_blade_glow.png')
print('padded')
