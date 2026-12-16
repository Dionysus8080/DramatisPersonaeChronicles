# Reference profile for wickedly sharp blades and claws (signed off in-game on Snikch's Weeping Blades, v356).
# Use it as the starting point for any new blade, claw or talon, then scale to the weapon's size.
# Coordinates: L = 0 at the root (hilt/knuckle) .. 1 at the point; v = 0 on the centre ridge .. 1 at either edge.
import numpy as np

RIDGE_HALF_ROOT = 0.0190   # m: half thickness on the ridge at the root (38 mm across; blade about 0.95 m long, 0.12 m wide)
RIDGE_HALF_TIP = 0.0065    # m: at the point (13 mm across)
EDGE_HALF = 0.00045        # m: the edge itself, hellishly thin
GRIND = 0.85               # <1: slightly hollow grind from ridge to edge
SHADE_K = 3.5              # shading normals tilted this much steeper than the faces (reads in Mordheim's soft IBL light)
HONE_MM = 4.0              # spec/gloss boost decaying over this distance from the edge (honed edges glint)

def half_thickness(L, v, d_to_outline, double_edged=True):
    """Half thickness at a point. L along the blade, v across it (0 ridge, 1 edge; for single-edged use v from spine),
    d_to_outline in metres (rounds off the outline so the shell closes)."""
    t = RIDGE_HALF_ROOT * (1 - L) + RIDGE_HALF_TIP * L
    flat = np.clip(v, 0, 1)                          # a true diamond: the ridge is a crease, no flat plateau (no sawtooth)
    h = np.maximum(t * (1 - flat ** GRIND), EDGE_HALF)
    return h * np.clip(d_to_outline / 0.0022, 0, 1) ** 0.5

# Mesh rules that made it read as 3D in the game (all needed, not just the thickness):
#  - the centre ridge is a constrained polyline in the triangulation AND its vertices are split, so each half has its
#    own normals (hard crease; light breaks at the ridge)
#  - normals computed with the thickness axis scaled by SHADE_K
#  - UVs planar from the blade's face, so runes and paint never stretch when the thickness changes
#  - spec + gloss raised near the edge: spec += 0.45 * exp(-d / HONE_MM mm), gloss += 0.2 * same
# Scale for smaller weapons by the blade's width: thickness ~ 0.30 x width at the root, ~ 0.11 x at the point.
# Source: blades/make_blade.py (height_fn 'blade', pillow()).
