"""Sculpt the closed right hand in the character rig's bind pose. Requires numpy and scikit-image."""
from pathlib import Path
import struct
import numpy as np
from skimage.measure import marching_cubes

ROOT = Path(__file__).resolve().parents[2]
WRIST = np.array([.22936, .705, .024])
# In tool space +Z points to the blade, +X to the cook's right and +Y above the handle.
WRIST_IN_TOOL = np.array([.019, -.024, -.060])
BIND_ANGLE = np.radians(135)
STEP = .0024
axes = [np.arange(lo, hi, STEP) for lo, hi in [(-.048, .060), (-.060, .054), (-.100, .064)]]
points = np.stack(np.meshgrid(*axes, indexing="ij"), axis=-1)
field = np.ones(points.shape[:-1])


def join(shape, softness):
    global field
    blend = np.maximum(softness - np.abs(field - shape), 0) / softness
    field = np.minimum(field, shape) - .25 * softness * blend**2


def ellipsoid(center, radii, soft):
    join((np.linalg.norm((points - center) / radii, axis=-1) - 1) * min(radii), soft)


def segment(a, b, radius_a, radius_b, soft):
    a, b = np.asarray(a), np.asarray(b)
    span = b - a
    t = np.clip(np.sum((points - a) * span, axis=-1) / np.dot(span, span), 0, 1)
    join(np.linalg.norm(points - a - t[..., None] * span, axis=-1)
         - (radius_a + (radius_b-radius_a)*t), soft)


# Broad dorsal surface on the outside; the wrist meets the heel from behind the handle.
wrist_axis = np.array([0, .7071, .7071])
segment(WRIST_IN_TOOL - wrist_axis*.030, WRIST_IN_TOOL + wrist_axis*.016, .0185, .0205, .005)
segment(WRIST_IN_TOOL + wrist_axis*.004, [.016,.002,-.022], .0205, .023, .007)
ellipsoid([.013,.004,-.008], [.019,.019,.040], .007)
segment([.018,.010,-.022], [.016,.013,.021], .014,.015,.006)
# The index knuckle is furthest forward. Each digit curls beneath the shaft toward the palm.
for z,r in zip([.023,.009,-.005,-.019], [.0089,.0090,.0083,.0074]):
    arc = [(.014,.014,z),(.022,.004,z),(.022,-.006,z),(.015,-.015,z+.001),
           (.002,-.019,z+.003),(-.009,-.015,z+.005),(-.014,-.006,z+.006)]
    for i,(a,b) in enumerate(zip(arc,arc[1:])):
        segment(a,b,r*(1-.025*i),r*(1-.025*(i+1)),.005)
# The thumb originates on the inner heel and lies lengthwise on top, over the index-side grip.
thumb = [(.003,.006,-.027),(-.008,.012,-.014),(-.010,.016,.004),
         (-.008,.016,.018),(-.010,.013,.030),(-.013,.010,.036)]
for i,(a,b) in enumerate(zip(thumb,thumb[1:])):
    segment(a,b,.012-i*.00065,.012-(i+1)*.00065,.005)
# This capped channel ends inside the heel and is open only on the blade side.
radial = np.linalg.norm(points[...,:2],axis=-1)-.0116
field=np.maximum(field,-np.maximum(radial,-.0193-points[...,2]))
verts, faces, normals, _ = marching_cubes(field, 0, spacing=(STEP,)*3, allow_degenerate=False)
verts += np.array([a[0] for a in axes])
normals *= -1  # skimage gradients point into the surface for this distance field
dots = np.sum(np.cross(verts[faces[:,1]]-verts[faces[:,0]], verts[faces[:,2]]-verts[faces[:,0]])*normals[faces[:,0]],axis=1)
if np.median(dots)<0:
    faces=faces[:,::-1]
# Store the same physical grip in the existing wrist bone's bind coordinates.
c,s=np.cos(BIND_ANGLE),np.sin(BIND_ANGLE)
rotation=np.array([[1,0,0],[0,c,-s],[0,s,c]])
verts=(verts-WRIST_IN_TOOL) @ rotation.T
normals=normals @ rotation.T
target = ROOT / 'Assets/Resources/Characters/PlayerB-SpatulaHand.bytes'
with target.open('wb') as stream:
    stream.write(b'PBM1'+struct.pack('<IBII',1,0,len(verts),faces.size))
    for pos,normal in zip(verts+WRIST,normals):
        hand = np.interp(pos[1], [.684,.696,.705,.711,.719,.725,.739], [1,.976,.907,.819,.671,.571,.30])
        stream.write(struct.pack('<6f4B4f',*pos,*normal,8,7,0,0,hand,1-hand,0,0))
    stream.write(faces.astype('<u2').tobytes())
