"""Builds the Terraforming Tower: blender --background --factory-startup --python build_terraformer.py -- TerraformingTower OUTPUT_FOLDER [PREVIEW [ICONS]]

An atmospheric processor that rises in five visible stages: base with heat exchangers, core shaft,
lattice spire with a tank ring, radiator fins and a glowing emitter crown.
The front is -Y. RingLow, RingHigh and Crown turn in Unity around their pivot on the Z axis.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Vector

import build_economy as eco
from build_command_center import CONCRETE, DARK, FRAME, LAMP, LED, METAL, PANEL, RED, SHELL, TEAM, YELLOW, lattice
from marslib import Mat, Part, at, rot

BIO = Mat((0.35, 1.0, 0.8), 0.8, glow=2.8, dust=0.0)
BIO_DIM = Mat((0.2, 0.62, 0.55), 0.7, glow=0.9, dust=0.0)
STEEL = Mat((0.70, 0.71, 0.72), 0.55, 0.6, dust=0.5)
HAZARD = (YELLOW, DARK)

# Top of each construction stage; Unity reveals the tower stage by stage
STAGES = (3.2, 12.0, 19.0, 26.0, 31.0)
RING_LOW = 8.6
RING_HIGH = 21.6
CROWN = 27.2


def polar(angle, radius, z=0.0):
    a = math.radians(angle)
    return Vector((math.cos(a) * radius, math.sin(a) * radius, z))


def facing(angle, radius, z=0.0):
    """Places local coordinates (x sideways, -y outwards) on the ring at this angle."""
    return rot(z=angle + 90) @ at(0, -radius, z)


def base(p):
    """Stage 1: octagonal platform, four heat exchangers, ramp and pipes."""
    p.matrix = rot(z=22.5)
    p.lathe([(0, -0.6), (6.0, -0.6), (6.0, 0.05), (5.7, 0.4), (5.1, 0.45), (0, 0.45)], CONCRETE, seg=8)
    p.lathe([(4.9, 0.44), (4.9, 0.62), (4.7, 0.7), (0, 0.7)], FRAME, seg=8)
    p.matrix = rot()
    for i in range(16):
        a = i * 22.5
        p.matrix = facing(a, 5.55, 0.43)
        p.box((1.0, 0.28, 0.04), HAZARD[i % 2], bevel=0)
    # Heat exchangers on the diagonals: housing, fins, pipe into the core
    for k in range(4):
        a = 45 + k * 90
        p.matrix = facing(a, 3.6, 0.7)
        p.box((2.3, 1.5, 2.2), PANEL, (0, 0, 1.1), bevel=0.12, taper=(0.92, 0.9))
        p.box((2.36, 1.2, 0.2), TEAM, (0, 0, 1.7), bevel=0.02)
        for f in range(7):
            p.box((0.06, 0.5, 1.5), DARK, (-0.9 + f * 0.3, -0.85, 1.0), bevel=0.01)
        p.cyl((0, -0.2, 2.2), (0, -0.2, 2.55), 0.4, FRAME, seg=12, bevel=0.03)
        p.cyl((0, -0.2, 2.55), (0, -0.2, 2.62), 0.3, DARK, seg=12)
        p.cyl((0, 0.7, 1.5), (0, 1.55, 1.9), 0.18, METAL, seg=10)
        p.cyl((0.7, -0.75, 0.3), (0.7, -0.8, 0.5), 0.05, LED, seg=6)
    # Front ramp and hatch
    p.matrix = rot()
    p.prism([(-6.4, 0.0), (-4.6, 0.0), (-4.6, 0.7), (-4.9, 0.7)], 2.4, CONCRETE, bevel=0.03)
    for i in range(6):
        p.box((0.4, 0.22, 0.02), HAZARD[i % 2], (-1.0 + i * 0.4, -4.7, 0.71), bevel=0)
    p.box((1.6, 0.2, 2.1), DARK, (0, -2.75, 1.75), bevel=0.05)
    p.box((1.3, 0.1, 1.8), SHELL, (0, -2.86, 1.7), bevel=0.04)
    p.box((1.3, 0.12, 0.08), LED, (0, -2.9, 2.68), bevel=0.01)
    # Core plinth
    p.matrix = rot(z=22.5)
    p.lathe([(3.2, 0.7), (3.2, 2.6), (2.9, 3.2), (0, 3.2)], SHELL, seg=8)
    p.lathe([(3.22, 1.2), (3.22, 1.55), (3.2, 1.55)], TEAM, seg=8)
    p.matrix = rot()
    for k in range(8):
        a = k * 45
        p.bolts([polar(a, 3.25, 0.95), polar(a, 3.25, 2.3)], polar(a, 1), 0.06, METAL)
    # Floodlights on the platform corners
    for k in range(4):
        a = k * 90
        c = polar(a, 5.0)
        p.cyl(c + Vector((0, 0, 0.6)), c + Vector((0, 0, 2.2)), 0.07, FRAME, seg=8)
        head = c + Vector((0, 0, 2.25)) - polar(a, 0.25)
        p.cyl(head + polar(a, 0.12), head - polar(a, 0.12), 0.18, DARK, seg=12, bevel=0.02)
        p.cyl(head - polar(a, 0.12), head - polar(a, 0.14), 0.14, LAMP, seg=12)


def shaft(p):
    """Stage 2: tapered core shaft with ribs, intake louvres, ladder and team band."""
    p.matrix = rot(z=22.5)
    p.lathe([(2.6, 3.1), (2.2, 12.0), (0, 12.0)], SHELL, seg=8)
    p.lathe([(2.33, 9.6), (2.28, 10.4), (2.2, 10.4)], TEAM, seg=8)
    p.lathe([(2.47, 6.0), (2.47, 6.25), (2.44, 6.25)], DARK, seg=8)
    p.matrix = rot()
    for k in range(8):
        a = k * 45
        bottom, top = polar(a, 2.62, 3.2), polar(a, 2.22, 12.0)
        p.cyl(bottom, top, 0.12, FRAME, seg=6)
        p.matrix = facing(a + 22.5, 2.45, 0)
        for row in range(3):
            z = 4.0 + row * 0.42
            p.box((1.2, 0.12, 0.14), DARK, (0, 0, z), (-12, 0, 0), 0.02)
        p.box((0.9, 0.12, 1.1), PANEL, (0, 0.05, 7.6), (0, 0, 0), 0.04)
        p.box((0.6, 0.14, 0.06), LED if k % 2 else BIO_DIM, (0, 0.03, 8.3), bevel=0.01)
        p.matrix = rot()
    # Ladder up the back
    for s in (-1, 1):
        p.cyl((s * 0.28, 2.68, 3.2), (s * 0.28, 2.32, 12.0), 0.035, METAL, seg=6)
    for k in range(28):
        z = 3.5 + k * 0.3
        y = 2.68 - (z - 3.2) / 8.8 * 0.36
        p.cyl((-0.28, y, z), (0.28, y, z), 0.025, METAL, seg=5)
    p.text('T-1', 0.9, 0.03, DARK, (0, -2.36, 10.9))


def ring_low():
    ring = Part('RingLow', (0, 0, RING_LOW))
    ring.torus((0, 0, RING_LOW), (0, 0, 1), 3.55, 0.16, STEEL, seg=48, sides=8)
    ring.torus((0, 0, RING_LOW + 0.45), (0, 0, 1), 3.55, 0.08, FRAME, seg=48, sides=6)
    for k in range(12):
        a = k * 30
        ring.matrix = facing(a, 3.62, RING_LOW)
        ring.box((1.1, 0.12, 0.42), BIO if k % 3 == 0 else BIO_DIM, (0, 0, 0.22), bevel=0.02)
        ring.matrix = rot()
        ring.cyl(polar(a, 3.4, RING_LOW + 0.2), polar(a, 2.48, RING_LOW + 0.2), 0.06, FRAME, seg=6)
    return ring


def spire(p):
    """Stage 3: lattice spire around the inner core, platform with tanks and railing."""
    p.matrix = rot()
    p.cyl((0, 0, 11.9), (0, 0, 19.1), 1.25, DARK, r1=1.05, seg=12, bevel=0.03)
    for z in (13.2, 16.8):
        p.cyl((0, 0, z), (0, 0, z + 0.25), 1.32, BIO_DIM, seg=12)
    for k in range(4):
        a = 45 + k * 90
        lattice(p, polar(a, 2.15, 12.0), polar(a, 1.3, 19.0), 0.28, 9, FRAME)
    # Platform
    p.lathe([(1.2, 14.9), (3.4, 14.9), (3.4, 15.15), (1.2, 15.15)], FRAME, seg=24)
    p.lathe([(3.42, 14.95), (3.42, 15.1), (3.4, 15.1)], TEAM, seg=24)
    for k in range(24):
        a = k * 15
        p.cyl(polar(a, 3.3, 15.1), polar(a, 3.3, 16.0), 0.025, METAL, seg=5)
    p.torus((0, 0, 16.0), (0, 0, 1), 3.3, 0.035, METAL, seg=32, sides=5)
    for k in range(6):
        a = k * 60 + 30
        c = polar(a, 2.45, 15.1)
        p.cyl(c, c + Vector((0, 0, 1.6)), 0.48, STEEL, seg=14, bevel=0.06)
        p.cyl(c + Vector((0, 0, 1.6)), c + Vector((0, 0, 1.75)), 0.3, DARK, seg=12)
        p.cyl(c + Vector((0, 0, 0.9)), c + Vector((0, 0, 1.0)), 0.49, TEAM if k % 2 else YELLOW, seg=14)
        p.tube([c + Vector((0, 0, 1.7)), c * 0.75 + Vector((0, 0, 17.3)), polar(a, 1.15, 17.0)], 0.07, METAL, seg=6)
    # Underside struts
    for k in range(8):
        a = k * 45
        p.cyl(polar(a, 3.2, 14.9), polar(a, 1.3, 13.4), 0.07, FRAME, seg=6)


def fins(p):
    """Stage 4: narrow upper core with three radiator fins."""
    p.matrix = rot()
    p.cyl((0, 0, 18.9), (0, 0, 26.1), 1.0, SHELL, r1=0.72, seg=12, bevel=0.03)
    p.cyl((0, 0, 24.6), (0, 0, 25.0), 0.86, TEAM, r1=0.82, seg=12)
    for k in range(3):
        a = 90 + k * 120
        p.matrix = rot(z=a)
        p.prism([(0.7, 19.4), (2.6, 20.6), (2.4, 24.8), (0.6, 25.6)], 0.16, PANEL, bevel=0.03)
        for row in range(6):
            z = 20.4 + row * 0.75
            p.box((0.2, 1.5 - row * 0.05, 0.08), BIO if row % 2 else DARK, (0, 1.65, z), bevel=0.01)
        p.cyl((0, 2.55, 20.6), (0, 2.45, 24.8), 0.06, FRAME, seg=6)
        p.cyl((0, 2.47, 24.85), (0, 2.47, 25.0), 0.09, RED, seg=8)
    p.matrix = rot()


def ring_high():
    ring = Part('RingHigh', (0, 0, RING_HIGH))
    ring.torus((0, 0, RING_HIGH), (0, 0, 1), 2.35, 0.11, STEEL, seg=40, sides=8)
    for k in range(9):
        a = k * 40
        ring.matrix = facing(a, 2.4, RING_HIGH)
        ring.box((0.7, 0.1, 0.3), BIO, (0, 0, 0.0), bevel=0.02)
        ring.matrix = rot()
        if k % 3 == 0:
            ring.cyl(polar(a, 2.3, RING_HIGH), polar(a, 0.95, RING_HIGH), 0.05, FRAME, seg=6)
    return ring


def crown():
    """Stage 5: emitter cage with a glowing core, dish ring and mast."""
    c = Part('Crown', (0, 0, CROWN))
    c.cyl((0, 0, 26.0), (0, 0, CROWN), 0.75, DARK, r1=0.95, seg=16, bevel=0.03)
    c.lathe([(0.9, CROWN), (2.0, CROWN + 0.5), (2.1, CROWN + 0.62), (1.95, CROWN + 0.62), (0.9, CROWN + 0.25)], STEEL, seg=32)
    c.torus((0, 0, CROWN + 0.62), (0, 0, 1), 2.03, 0.06, BIO, seg=32, sides=6)
    c.sphere((0, 0, CROWN + 1.55), 0.72, BIO, 20, 14)
    for k in range(6):
        a = k * 60
        c.tube([polar(a, 1.4, CROWN + 0.6), polar(a + 12, 1.15, CROWN + 1.6), polar(a + 24, 0.35, CROWN + 2.65)], 0.06, FRAME, seg=6)
    c.cyl((0, 0, CROWN + 2.55), (0, 0, 31.0), 0.07, METAL, seg=8)
    c.cyl((0, 0, CROWN + 2.55), (0, 0, CROWN + 2.75), 0.22, DARK, seg=10)
    c.sphere((0, 0, 31.05), 0.1, RED, 10, 6)
    return c


def terraforming_tower():
    stage1, stage2, stage3, stage4 = Part('S1_Base'), Part('S2_Shaft'), Part('S3_Spire'), Part('S4_Fins')
    base(stage1)
    shaft(stage2)
    spire(stage3)
    fins(stage4)
    for p in (stage2, stage3, stage4):
        p.dust_height = None
    return [stage1, stage2, stage3, stage4, ring_low(), ring_high(), crown()], []


BUILDERS = {'TerraformingTower': (terraforming_tower, 2.4)}

if __name__ == '__main__':
    eco.BUILDERS.update(BUILDERS)
    eco.main()
