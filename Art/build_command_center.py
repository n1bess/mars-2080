"""Builds the Command Center: blender --background --factory-startup --python build_command_center.py -- OUTPUT.fbx [PREVIEW]

S1 to S5 are the construction stages; Scaffold and Crane* only stand during construction.
The front (airlock) is -Y.
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Matrix, Vector

import marslib as lib
from marslib import Mat, Part, at, rot

SHELL = Mat((0.90, 0.895, 0.88), 0.55, 0.03, dust=0.55)
PANEL = Mat((0.80, 0.795, 0.78), 0.45, 0.05, dust=0.6)
TEAM = Mat((0.1, 0.36, 0.85), 0.5, dust=0.4, team=1.0)
DARK = Mat((0.15, 0.16, 0.18), 0.45, 0.3, dust=0.6)
FRAME = Mat((0.30, 0.31, 0.33), 0.45, 0.5, dust=0.7)
ROOF = Mat((0.60, 0.61, 0.63), 0.4, 0.1, dust=0.8)
METAL = Mat((0.58, 0.59, 0.60), 0.62, 0.75, dust=0.45)
CONCRETE = Mat((0.52, 0.45, 0.40), 0.15, dust=0.95, wear=0.2)
WINDOW = Mat((1.0, 0.76, 0.42), 0.85, glow=1.5, dust=0.02)
BRIDGE = Mat((0.35, 0.80, 1.0), 0.9, glow=1.1, dust=0.02)
LAMP = Mat((1.0, 0.93, 0.78), 0.8, glow=3.4, dust=0.0)
LED = Mat((0.55, 0.9, 1.0), 0.8, glow=2.6, dust=0.0)
RED = Mat((1.0, 0.16, 0.08), 0.7, glow=3.0, dust=0.0)
GREEN = Mat((0.3, 1.0, 0.45), 0.7, glow=2.2, dust=0.0)
GROW = Mat((0.95, 0.35, 1.0), 0.7, glow=2.0, dust=0.0)
YELLOW = Mat((0.95, 0.66, 0.08), 0.42, 0.1, dust=0.5)
ORANGE = Mat((0.9, 0.42, 0.1), 0.4, dust=0.6)
OLIVE = Mat((0.36, 0.35, 0.25), 0.2, dust=0.8)
GLASS = Mat((0.55, 0.8, 0.88), 0.96, dust=0.05)
SOLAR = Mat((0.05, 0.12, 0.36), 0.8, 0.35, dust=0.3)
SOIL = Mat((0.20, 0.12, 0.07), 0.1, dust=0.0)

SIDES = 16
STEP = 360 / SIDES
R = 5.0          # distance of the main building's wall faces
R2 = 3.3         # command bridge


def around(angle, radius=0.0, z=0.0):
    """Maps local coordinates (x sideways, -y outwards) onto the wall at this angle."""
    return rot(z=angle) @ at(0, -radius, z)


def corner(flat):
    """Corner radius for a given face distance."""
    return flat / math.cos(math.pi / SIDES)


def foundation():
    p = Part('S1_Foundation')
    p.matrix = rot(z=STEP / 2)
    p.lathe([(0, -0.6), (corner(7.1), -0.6), (corner(7.1), 0.02), (corner(6.75), 0.30), (corner(6.1), 0.32), (0, 0.32)], CONCRETE, seg=SIDES)
    p.lathe([(corner(5.9), 0.30), (corner(5.9), 0.46), (corner(5.75), 0.54), (0, 0.54)], FRAME, seg=SIDES)
    for i in range(SIDES):
        a = i * STEP
        p.matrix = around(a, 6.42, 0.33)
        if i not in (0, 4, 8, 12):
            p.box((2.1, 0.5, 0.035), METAL, bevel=0.01)
            p.cyl((0, -0.42, -0.1), (0, -0.42, 0.04), 0.07, DARK, seg=10, bevel=0.015)
            p.cyl((0, -0.42, 0.035), (0, -0.42, 0.06), 0.045, LED if i % 2 else LAMP, seg=10)
        # Anchoring in the ground
        p.matrix = around(a + STEP / 2, 7.15, 0)
        p.box((0.5, 0.75, 0.22), DARK, (0, 0, 0.06), (12, 0, 0), 0.05)
        p.cyl((0, -0.15, 0.1), (0, -0.15, 0.3), 0.09, METAL, seg=8, bevel=0.02)
    return p


def drum():
    """Main building: sixteen wall panels with windows, hatches and ribs."""
    p = Part('S2_Hull')
    p.matrix = rot(z=STEP / 2)
    p.lathe([(corner(R), 0.45), (corner(R), 3.3), (corner(R - 0.25), 3.55), (corner(R2 + 0.35), 4.15), (corner(R2 + 0.3), 4.3), (0, 4.3)], DARK, seg=SIDES)
    width = 2 * R * math.tan(math.pi / SIDES)
    for i in range(SIDES):
        a = i * STEP
        p.matrix = around(a + STEP / 2, corner(R) - 0.02, 0)
        p.box((0.2, 0.26, 2.95), SHELL, (0, -0.02, 1.95), bevel=0.05)
        p.box((0.1, 0.1, 0.5), TEAM, (0, -0.13, 2.95), bevel=0.02)
        p.matrix = around(a, R, 0)
        if i not in (0, 4, 8, 12):
            p.box((width - 0.24, 0.16, 1.05), SHELL, (0, 0, 1.08), bevel=0.05)
            p.box((width - 0.24, 0.12, 0.2), TEAM, (0, -0.01, 1.78), bevel=0.03)
            p.box((width - 0.24, 0.16, 1.2), PANEL, (0, 0, 2.55), bevel=0.05)
            p.box((1.12, 0.12, 0.66), DARK, (0, -0.06, 2.55), bevel=0.06)
            kind = i % 4
            if kind == 1:
                for x in (-0.5, 0, 0.5):
                    p.cyl((x, 0, 0.72), (x, -0.14, 0.72), 0.06, METAL, seg=10, bevel=0.015)
                p.box((0.9, 0.06, 0.35), PANEL, (0, -0.07, 1.16), bevel=0.03)
                p.box((0.2, 0.04, 0.05), DARK, (0.25, -0.11, 1.16), bevel=0.01)
            elif kind == 2:
                for k in range(6):
                    p.box((1.15, 0.05, 0.05), DARK, (0, -0.085, 0.82 + k * 0.1), (28, 0, 0), 0.01)
            else:
                p.bolts([(x, -0.08, z) for x in (-0.72, 0.72) for z in (0.7, 1.46)], (0, -1, 0), 0.035, METAL)
                p.box((0.5, 0.05, 0.5), PANEL, (-0.3, -0.08, 1.08), bevel=0.03)
        # Roof panels on the slope
        slope = math.degrees(math.atan2(0.6, R - 0.25 - R2 - 0.35))
        p.matrix = around(a, (R - 0.25 + R2 + 0.35) / 2, 3.87) @ rot(x=slope)
        roof_panel(p, width * 0.9, width * 0.67, 1.26, SHELL if i % 2 else PANEL)
    # Pipes and railing along the roof edge
    p.matrix = Matrix.Identity(4)
    for i in range(SIDES):
        a = math.radians(i * STEP + STEP / 2)
        x, y = math.sin(a) * 4.95, -math.cos(a) * 4.95
        p.cyl((x, y, 3.35), (x, y, 3.82), 0.028, METAL, seg=6)
    for z in (3.6, 3.82):
        p.torus((0, 0, z), (0, 0, 1), 4.95, 0.022, METAL, seg=32, sides=6)
    return p


def roof_panel(p, low, high, length, mat):
    """Trapezoid panel, wide outside and narrow inside."""
    z0, z1 = -0.02, 0.07
    outline = [(-low / 2, -length / 2), (low / 2, -length / 2), (high / 2, length / 2), (-high / 2, length / 2)]
    inset = [(x * 0.95, y * 0.95) for x, y in outline]
    verts = [(x, y, z0) for x, y in outline] + [(x, y, z1 - 0.025) for x, y in outline] + [(x, y, z1) for x, y in inset]
    faces = [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (4, 5, 9, 8), (5, 6, 10, 9), (6, 7, 11, 10), (7, 4, 8, 11), (8, 9, 10, 11)]
    worn = mat.worn()
    p.add(verts, faces, [mat] * 4 + [worn] * 4 + [mat])


def windows(name, indices):
    """Windows in groups, so Unity can switch their light individually."""
    p = Part(name)
    for i in indices:
        p.matrix = around(i * STEP, R, 0)
        for x in (-0.27, 0.27):
            p.box((0.46, 0.05, 0.5), WINDOW, (x, -0.112, 2.55), bevel=0.03)
    return p


def bridge():
    """Command bridge with a slanted window band and a domed roof."""
    p = Part('S4_Bridge')
    p.matrix = rot(z=STEP / 2)
    p.lathe([(corner(R2), 4.25), (corner(R2), 4.75), (corner(R2 + 0.12), 4.85), (corner(R2 + 0.38), 5.75), (corner(R2 + 0.55), 5.85), (corner(R2 + 0.55), 6.02),
             (corner(R2 + 0.3), 6.16, ROOF), (2.9, 6.3, ROOF), (2.1, 6.62, ROOF), (1.1, 6.80), (0, 6.84)],
            SHELL, seg=SIDES)
    for i in range(SIDES):
        a = i * STEP
        lean = math.degrees(math.atan2(0.26, 0.9))
        width = 2 * (R2 + 0.2) * math.tan(math.pi / SIDES)
        p.matrix = around(a, R2 + 0.25, 5.3) @ rot(x=lean)
        p.box((width - 0.1, 0.05, 0.74), BRIDGE, (0, -0.012, 0), bevel=0.02)
        p.matrix = around(a + STEP / 2, corner(R2 + 0.25), 5.3) @ rot(x=lean)
        p.box((0.11, 0.12, 0.98), DARK, bevel=0.03)
        p.matrix = around(a, R2 + 0.56, 5.935)
        p.box((width * 1.04, 0.06, 0.12), TEAM, bevel=0.02)
        if i % 4 == 2:
            p.matrix = around(a, R2, 4.5)
            p.box((0.7, 0.1, 0.3), DARK, bevel=0.04)
            p.cyl((0, -0.05, 0), (0, -0.09, 0), 0.07, LAMP, seg=12)
    p.matrix = Matrix.Identity(4)
    # Seams and marking on the domed roof
    for i in range(SIDES):
        a = math.radians(i * STEP + STEP / 2)
        line = ((1.1, 6.80), (2.1, 6.62), (2.9, 6.30), (corner(R2 + 0.3), 6.16))
        p.tube([(math.sin(a) * r, -math.cos(a) * r, z + 0.005) for r, z in line], 0.03, FRAME, seg=6)
    p.torus((0, 0, 6.63), (0, 0, 1), 2.1, 0.028, FRAME, seg=48, sides=6)
    p.torus((0, 0, 6.17), (0, 0, 1), corner(R2 + 0.22), 0.05, TEAM, seg=SIDES * 2, sides=6)
    p.matrix = around(0, 2.5, 6.475) @ rot(x=21.8)
    p.text('01', 0.95, 0.012, SHELL, (0, 0, 0), (0, 0, 0))
    p.matrix = Matrix.Identity(4)
    p.lathe([(1.15, 6.72), (1.15, 6.92), (1.02, 7.0), (0.5, 7.02), (0, 7.02)], DARK, seg=24)
    # Roof equipment: climate units, solar panels, cables
    for a in (60, 120, 240, 300):
        p.matrix = around(a, 2.15, 6.6) @ rot(x=22)
        p.box((1.0, 0.8, 0.07), FRAME, (0, 0, 0.1), bevel=0.02)
        for x in (-0.24, 0.24):
            p.box((0.44, 0.72, 0.03), SOLAR, (x, 0, 0.15), bevel=0.008)
    p.matrix = around(180, 2.3, 6.5) @ rot(x=20)
    p.box((1.1, 0.7, 0.4), PANEL, (0, 0, 0.2), bevel=0.06)
    for k in range(5):
        p.box((0.9, 0.04, 0.04), DARK, (0, -0.36, 0.08 + k * 0.07), bevel=0.01)
    return p


def module(p, angle, length=2.5):
    """Round living module annex on stilts."""
    p.matrix = around(angle, 0, 0)
    start, end, z, radius = -4.75, -4.75 - length, 1.95, 1.28
    p.lathe([(radius, 0), (radius, length - 0.3), (radius * 0.93, length - 0.1), (radius * 0.72, length + 0.12), (0, length + 0.18)], SHELL, (0, start, z), seg=28, axis=(0, -1, 0))
    for t in (0.35, length * 0.5, length - 0.4):
        p.torus((0, start - t, z), (0, 1, 0), radius + 0.01, 0.055, DARK, seg=28, sides=8)
    p.torus((0, start - length * 0.5 - 0.28, z), (0, 1, 0), radius + 0.005, 0.045, TEAM, seg=28, sides=8)
    p.cyl((0, end - 0.1, z), (0, end - 0.24, z), 0.55, DARK, seg=24, bevel=0.05)
    p.torus((0, end - 0.22, z), (0, 1, 0), 0.5, 0.05, METAL, seg=24, sides=8)
    p.bolts([(math.cos(k / 8 * math.tau) * 0.75, end + 0.0, z + math.sin(k / 8 * math.tau) * 0.75) for k in range(8)], (0, -1, 0), 0.04, METAL)
    for y in (start - 0.6, end + 0.45):
        for s in (-1, 1):
            p.tube([(s * 0.75, y, z - 0.95), (s * 1.0, y, 0.4)], 0.09, FRAME, seg=8)
            p.cyl((s * 1.0, y, 0.28), (s * 1.0, y, 0.42), 0.2, METAL, seg=12, bevel=0.03)
    p.box((0.8, 1.3, 0.1), PANEL, (0, start - length * 0.5, z + radius + 0.02), bevel=0.03)
    for s in (-1, 1):
        p.tube([(s * 0.45, start, z + 1.2), (s * 0.45, end + 0.5, z + 1.2)], 0.045, METAL, seg=6)


def modules():
    p = Part('S3_Modules')
    module(p, 90)
    module(p, 180, 2.2)

    # ---- Greenhouse on the left: base, arches, beds ----
    p.matrix = around(-90, 0, 0)
    p.box((3.1, 2.75, 0.5), SHELL, (0, -6.15, 0.72), bevel=0.08)
    p.box((3.16, 2.81, 0.1), TEAM, (0, -6.15, 0.82), bevel=0.02)
    for y in (-4.9, -5.73, -6.57, -7.4):
        p.tube([(math.cos(math.radians(a)) * 1.42, y, 0.95 + math.sin(math.radians(a)) * 1.75) for a in range(0, 181, 15)], 0.055, SHELL, seg=8)
    p.tube([(0, -4.9, 2.7), (0, -7.4, 2.7)], 0.05, SHELL, seg=8)
    p.box((2.6, 2.35, 0.06), SOIL, (0, -6.15, 0.98), bevel=0)
    rng = random.Random(4)
    greens = [Mat((0.20, 0.52, 0.16), 0.3, dust=0), Mat((0.35, 0.66, 0.20), 0.3, dust=0), Mat((0.14, 0.40, 0.18), 0.3, dust=0)]
    for x in (-0.95, -0.32, 0.32, 0.95):
        p.box((0.06, 2.35, 0.12), METAL, (x - 0.31, -6.15, 1.0), bevel=0)
        for k in range(8):
            y = -5.1 - k * 0.3
            h = rng.uniform(0.16, 0.42) * (1.3 if abs(x) < 0.5 else 0.9)
            p.sphere((x + rng.uniform(-0.05, 0.05), y, 1.03 + h * 0.55), (0.14, 0.14, h * 0.6), greens[rng.randrange(3)], 8, 5)
            if rng.random() < 0.3:
                p.sphere((x + 0.1, y - 0.06, 1.05 + h * 0.8), 0.045, Mat((0.95, 0.25, 0.12), 0.6, dust=0), 6, 4)
    for s in (-1, 1):
        p.box((0.06, 2.3, 0.05), GROW, (s * 0.62, -6.15, 2.32), bevel=0.01)
        p.box((0.12, 2.35, 0.05), DARK, (s * 0.62, -6.15, 2.37), bevel=0.01)

    # ---- Airlock at the front ----
    p.matrix = Matrix.Identity(4)
    p.prism([(-7.0, 0.5), (-7.0, 2.75), (-6.75, 3.0), (-4.8, 3.0), (-4.8, 0.5)], 3.2, SHELL, bevel=0.09, inset=0.12, segments=3)
    p.box((2.4, 0.06, 2.0), Mat((0.06, 0.065, 0.075), 0.3, dust=0.1), (0, -7.03, 1.5), bevel=0)
    p.box((1.5, 0.03, 0.05), LAMP, (0, -7.06, 2.3), bevel=0.01)
    for s in (-1, 1):
        p.box((1.02, 0.1, 2.42), SHELL, (s * 1.86, -7.28, 1.72), bevel=0.04)
        p.box((1.02, 0.36, 0.12), SHELL, (s * 1.86, -7.15, 2.90), bevel=0.04)
        p.box((0.1, 0.36, 2.42), SHELL, (s * 2.33, -7.15, 1.72), bevel=0.04)
        p.box((0.62, 0.04, 0.9), PANEL, (s * 1.92, -7.335, 1.1), bevel=0.02)
        p.box((0.62, 0.04, 0.12), TEAM, (s * 1.92, -7.335, 1.72), bevel=0.02)
        p.box((0.26, 0.04, 0.34), DARK, (s * 1.78, -7.335, 2.14), bevel=0.02)
        p.box((0.2, 0.02, 0.12), LED, (s * 1.78, -7.36, 2.22), bevel=0.005)
        p.box((0.06, 0.02, 0.06), GREEN, (s * 1.78 - 0.06, -7.36, 2.06), bevel=0.005)
    for s in (-1, 1):
        p.box((0.26, 0.2, 2.5), TEAM, (s * 1.24, -7.33, 1.7), bevel=0.05)
        p.box((0.06, 0.04, 1.7), LED, (s * 1.24, -7.43, 1.75), bevel=0.012)
        p.box((0.36, 0.3, 0.16), DARK, (s * 1.2, -7.3, 3.1), bevel=0.04)
        p.cyl((s * 1.2, -7.44, 3.1), (s * 1.2, -7.48, 3.1), 0.06, LAMP, seg=12)
    p.box((2.8, 0.5, 0.36), SHELL, (0, -7.22, 2.86), bevel=0.06)
    p.text('COMMAND', 0.27, 0.012, TEAM, (0, -7.475, 2.86))
    # Airlock side walls: panels, stripes, portholes; roof hatch
    for s in (-1, 1):
        for y in (-6.35, -5.45):
            p.box((0.07, 0.78, 0.86), PANEL, (s * 1.60, y, 1.12), (0, -s * 2.8, 0), 0.03)
        p.box((0.06, 1.78, 0.14), TEAM, (s * 1.575, -5.9, 1.72), (0, -s * 2.8, 0), 0.02)
        p.cyl((s * 1.5, -6.2, 2.28), (s * 1.585, -6.2, 2.28), 0.27, DARK, seg=22, bevel=0.03)
        p.cyl((s * 1.57, -6.2, 2.28), (s * 1.60, -6.2, 2.28), 0.2, WINDOW, seg=22)
    p.box((1.7, 1.3, 0.07), PANEL, (0, -5.95, 3.02), bevel=0.03)
    p.box((1.0, 0.7, 0.07), DARK, (0, -5.95, 3.06), bevel=0.03)
    for k in range(5):
        p.box((0.9, 0.05, 0.04), METAL, (0, -6.2 + k * 0.125, 3.10), (25, 0, 0), 0.008)
    # Ramp with hazard stripes
    p.prism([(-7.0, 0.54), (-7.0, 0.3), (-9.0, -0.06), (-9.0, 0.03), (-7.4, 0.54)], 2.5, FRAME, bevel=0.02)
    slope = math.degrees(math.atan2(0.51, 1.6))
    for k in range(6):
        t = (k + 0.5) / 6
        p.box((2.1, 0.09, 0.03), METAL, (0, -7.4 - 1.6 * t, 0.54 - 0.51 * t + 0.015), (slope, 0, 0), 0.008)
    for s in (-1, 1):
        for k in range(8):
            t = (k + 0.5) / 8
            p.box((0.16, 0.207, 0.02), YELLOW if k % 2 else DARK, (s * 1.16, -7.4 - 1.6 * t, 0.54 - 0.51 * t + 0.008), (slope, 0, 0), 0)
        p.tube([(s * 1.2, -7.55, 0.5), (s * 1.2, -7.55, 1.3), (s * 1.2, -8.8, 0.9), (s * 1.2, -8.8, 0.08)], 0.03, METAL, seg=6)
    return p


def greenhouse_glass():
    p = Part('S3_Glass')
    p.matrix = around(-90, 0, 0)
    angles = range(0, 181, 15)
    for y0, y1 in ((-4.95, -5.68), (-5.78, -6.52), (-6.62, -7.36)):
        verts = [(math.cos(math.radians(a)) * 1.4, y, 0.95 + math.sin(math.radians(a)) * 1.73) for a in angles for y in (y0, y1)]
        n = len(angles)
        p.add(verts, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(n - 1)], GLASS)
    arc = [(math.cos(math.radians(a)) * 1.4, -7.4, 0.95 + math.sin(math.radians(a)) * 1.73) for a in angles]
    p.add(arc, [tuple(range(len(arc)))], GLASS)
    return p


def door(name, s):
    p = Part(name, (s * 0.54, -7.15, 1.48))
    p.matrix = at(s * 0.54, -7.15, 1.48)
    p.box((1.06, 0.1, 1.86), SHELL, bevel=0.035)
    p.box((0.8, 0.05, 0.7), PANEL, (0, -0.05, -0.42), bevel=0.04)
    p.box((0.46, 0.05, 0.4), WINDOW, (0, -0.045, 0.42), bevel=0.05)
    p.torus((0, -0.06, 0.42), (0, 1, 0), 1.0, 0.03, DARK, seg=20, sides=6, squash=(0.29, 0.26))
    for k in range(4):
        p.box((0.07, 0.03, 0.2), YELLOW if k % 2 else DARK, (-s * 0.47, -0.045, -0.72 + k * 0.2), bevel=0.005)
    return p


def details():
    """Fit-out: tanks, pipes, crates, masts, ladder."""
    p = Part('S5_Details')
    for angle, heights in ((135, (2.2, 2.6)), (-135, (1.7, 1.7))):
        for k, h in enumerate(heights):
            p.matrix = around(angle + (-9 if k == 0 else 9), 6.15, 0.33)
            p.cyl((0, 0, 0.15), (0, 0, 0.15 + h), 0.52, METAL if angle > 0 else SHELL, seg=22, bevel=0.16)
            for z in (0.5, h - 0.2):
                p.torus((0, 0, z), (0, 0, 1), 0.525, 0.035, TEAM, seg=22, sides=6)
            p.cyl((0, 0, 0.1 + h), (0, 0, 0.32 + h), 0.12, DARK, seg=12, bevel=0.03)
            p.tube([(0, 0, 0.3 + h), (0, 0.05, 0.45 + h), (0, 0.45, 0.45 + h), (0, 1.0, 0.45 + h)], 0.06, METAL, seg=8)
            for s in (-1, 1):
                p.box((0.1, 0.3, 0.2), DARK, (s * 0.42, 0, 0.08), bevel=0.03)
    # Pipes around the base
    for radius, z, mat in ((5.35, 0.72, METAL), (5.42, 0.60, ORANGE)):
        for a0, a1 in ((24, 64), (116, 156), (204, 244), (296, 336)):
            p.matrix = Matrix.Identity(4)
            p.tube([(math.sin(math.radians(a)) * radius, -math.cos(math.radians(a)) * radius, z) for a in range(a0, a1 + 1, 4)], 0.055, mat, seg=8)
    # Stack of crates right of the airlock
    for x, y, z, size, mat, turn in ((2.6, -6.1, 0.33, (0.8, 0.6, 0.5), OLIVE, 12), (2.65, -6.12, 0.83, (0.6, 0.5, 0.4), ORANGE, -8), (3.45, -5.75, 0.33, (0.65, 0.65, 0.6), TEAM, 34), (-2.75, -6.0, 0.33, (0.9, 0.55, 0.45), PANEL, -20)):
        p.matrix = at(x, y, z) @ rot(z=turn)
        p.box(size, mat, (0, 0, size[2] / 2), bevel=0.04)
        p.box((size[0] * 1.03, size[1] * 0.16, size[2] * 1.03), DARK, (0, 0, size[2] / 2), bevel=0.02)
    # Ladder to the bridge
    p.matrix = around(22.5 * 2, 0, 0)
    for s in (-1, 1):
        p.tube([(s * 0.22, -5.25, 0.5), (s * 0.22, -5.25, 3.5), (s * 0.22, -4.9, 4.0), (s * 0.22, -3.75, 4.55)], 0.03, METAL, seg=6)
    for k in range(11):
        p.cyl((-0.22, -5.25, 0.75 + k * 0.27), (0.22, -5.25, 0.75 + k * 0.27), 0.022, METAL, seg=6)
    # Antenna masts
    for x, y, h in ((-2.3, 1.6, 2.6), (-2.55, 1.2, 1.7), (2.2, 1.9, 2.0)):
        p.matrix = at(x, y, 6.1)
        p.cyl((0, 0, 0), (0, 0, 0.3), 0.07, DARK, seg=8, bevel=0.015)
        p.tube([(0, 0, 0.25), (0, 0, h)], [0.03, 0.014], METAL, seg=6)
        p.cyl((-0.22, 0, h * 0.7), (0.22, 0, h * 0.7), 0.012, METAL, seg=5)
        p.cyl((-0.15, 0, h * 0.82), (0.15, 0, h * 0.82), 0.012, METAL, seg=5)
    # Steam valves on the roof
    for a in (67.5, 202.5, 292.5):
        p.matrix = around(a, 4.2, 3.9)
        p.cyl((0, 0, 0), (0, 0, 0.42), 0.16, METAL, r1=0.13, seg=14, bevel=0.02)
        p.cyl((0, 0, 0.40), (0, 0, 0.47), 0.2, DARK, seg=14, bevel=0.02)
    return p


def dish_parts():
    base = Part('Dish', (0, 0, 7.0))
    base.matrix = at(0, 0, 7.0)
    base.cyl((0, 0, 0), (0, 0, 0.2), 0.55, METAL, seg=20, bevel=0.05)
    base.cyl((0, 0, 0.15), (0, 0, 0.75), 0.28, SHELL, r1=0.2, seg=16, bevel=0.03)
    for s in (-1, 1):
        base.box((0.12, 0.34, 0.85), SHELL, (s * 0.36, 0, 0.98), bevel=0.04)
        base.cyl((s * 0.28, 0, 1.22), (s * 0.47, 0, 1.22), 0.15, DARK, seg=16, bevel=0.02)
    base.box((0.84, 0.3, 0.16), SHELL, (0, 0, 0.62), bevel=0.04)

    bowl = Part('DishTilt', (0, 0, 8.22))
    bowl.matrix = at(0, 0, 8.22)
    profile = [(0.0, 0.0), (0.35, 0.03), (0.75, 0.15), (1.15, 0.37), (1.45, 0.62)]
    bowl.lathe(profile + [(1.48, 0.60), (1.17, 0.31), (0.77, 0.09), (0.36, -0.04), (0.0, -0.07)], SHELL, (0, -0.22, 0), seg=32, axis=(0, -1, 0))
    bowl.torus((0, -0.83, 0), (0, 1, 0), 1.465, 0.035, TEAM, seg=32, sides=6)
    bowl.cyl((-0.3, 0, 0), (0.3, 0, 0), 0.09, METAL, seg=10)
    bowl.box((0.4, 0.3, 0.4), DARK, (0, -0.06, 0), bevel=0.05)
    for k in range(3):
        a = k / 3 * math.tau + math.pi / 2
        bowl.tube([(math.cos(a) * 1.2, -0.63, math.sin(a) * 1.2), (math.cos(a) * 0.09, -1.35, math.sin(a) * 0.09)], 0.022, METAL, seg=6)
    bowl.cyl((0, -1.28, 0), (0, -1.5, 0), 0.12, DARK, seg=12, bevel=0.03)
    bowl.cyl((0, -1.25, 0), (0, -1.29, 0), 0.07, LED, seg=12)
    return [base, bowl]


def radar():
    p = Part('Radar', (1.75, -1.1, 6.6))
    p.matrix = at(1.75, -1.1, 6.6)
    p.cyl((0, 0, -0.15), (0, 0, 0.55), 0.09, METAL, seg=10, bevel=0.02)
    p.box((1.15, 0.14, 0.3), SHELL, (0, 0, 0.68), bevel=0.05)
    p.box((1.0, 0.02, 0.2), DARK, (0, -0.075, 0.68), bevel=0.01)
    return p


def fan(name, angle):
    p = Part(name, tuple((rot(z=angle) @ at(0, -4.2, 4.24)).translation))
    p.matrix = rot(z=angle) @ at(0, -4.2, 4.24)
    p.cyl((0, 0, 0), (0, 0, 0.1), 0.1, DARK, seg=10, bevel=0.02)
    for k in range(5):
        p.matrix = rot(z=angle) @ at(0, -4.2, 4.32) @ rot(z=k * 72) @ at(0.26, 0, 0) @ rot(x=28)
        p.box((0.36, 0.16, 0.02), METAL, bevel=0.005)
    return p


def fan_rings(p):
    for angle in (22.5, 157.5):
        p.matrix = around(angle, 4.2, 3.6)
        p.lathe([(0.66, 0.0), (0.64, 0.80), (0.57, 0.86), (0.51, 0.80), (0.51, 0.60), (0, 0.60)], DARK, seg=24)
        p.torus((0, 0, 0.70), (0, 0, 1), 0.65, 0.025, TEAM, seg=24, sides=6)


def beacons():
    p = Part('Beacons')
    for x, y, z in ((-2.3, 1.6, 8.72), (2.2, 1.9, 8.12)):
        p.sphere((x, y, z), 0.07, RED, 10, 6)
    for i in (2, 6, 10, 14):
        p.matrix = around(i * STEP, R2 + 0.5, 6.05)
        p.cyl((0, 0, 0), (0, 0, 0.12), 0.07, RED, seg=10, bevel=0.02)
    return p


def scaffold():
    p = Part('Scaffold')
    for angle in (45, 135, 225, 315):
        for level in range(3):
            p.matrix = around(angle, 6.0, 0.35 + level * 1.65)
            for x in (-1.0, 1.0):
                for y in (-0.45, 0.45):
                    p.cyl((x, y, 0), (x, y, 1.65), 0.04, YELLOW, seg=6)
                p.cyl((x, -0.45, 1.6), (x, 0.45, 1.6), 0.03, YELLOW, seg=6)
            p.cyl((-1.0, -0.45, 0.05), (1.0, -0.45, 1.6), 0.022, METAL, seg=5)
            p.cyl((1.0, 0.45, 0.05), (-1.0, 0.45, 1.6), 0.022, METAL, seg=5)
            p.box((2.1, 0.95, 0.06), OLIVE, (0, 0, 1.62), bevel=0.01)
            p.cyl((-1.0, -0.45, 2.15), (1.0, -0.45, 2.15), 0.025, YELLOW, seg=6)
    return p


def lattice(p, a, b, half, count, mat, up=Vector((0, 0, 1))):
    """Lattice girder from a to b."""
    a, b = Vector(a), Vector(b)
    axis = (b - a).normalized()
    u = axis.cross(up if abs(axis.dot(up)) < 0.9 else Vector((1, 0, 0))).normalized() * half
    v = axis.cross(u).normalized() * half
    corners = [u + v, u - v, -u - v, -u + v]
    for c in corners:
        p.cyl(a + c, b + c, 0.05, mat, seg=6)
    for i in range(count):
        s, e = a.lerp(b, i / count), a.lerp(b, (i + 1) / count)
        for k in range(4):
            p.cyl(s + corners[k], e + corners[(k + 1) % 4], 0.025, mat, seg=5)


def crane():
    base = Vector((5.9, 5.9, 0))
    mast = Part('Crane', tuple(base))
    mast.box((1.8, 1.8, 0.35), DARK, base + Vector((0, 0, 0.17)), bevel=0.05)
    lattice(mast, base + Vector((0, 0, 0.3)), base + Vector((0, 0, 11)), 0.35, 9, YELLOW)

    pivot = base + Vector((0, 0, 11))
    jib = Part('CraneJib', tuple(pivot))
    jib.cyl(pivot, pivot + Vector((0, 0, 0.3)), 0.5, DARK, seg=16, bevel=0.05)
    jib.box((0.9, 0.9, 1.0), SHELL, pivot + Vector((0.75, -0.3, 0.6)), bevel=0.08)
    jib.box((0.7, 0.05, 0.5), BRIDGE, pivot + Vector((0.75, -0.76, 0.75)), bevel=0.02)
    lattice(jib, pivot + Vector((0, 0.4, 0.75)), pivot + Vector((0, -10.5, 0.75)), 0.3, 10, YELLOW)
    lattice(jib, pivot + Vector((0, 0.4, 0.75)), pivot + Vector((0, 3.6, 0.75)), 0.3, 3, YELLOW)
    jib.box((1.2, 1.0, 1.3), DARK, pivot + Vector((0, 3.4, 0.2)), bevel=0.08)
    lattice(jib, pivot + Vector((0, 0, 1.0)), pivot + Vector((0, 0, 2.6)), 0.2, 2, YELLOW)
    for y in (-8.5, -4.5, 3.4):
        jib.cyl(pivot + Vector((0, 0, 2.6)), pivot + Vector((0, y, 1.05)), 0.02, METAL, seg=5)
    jib.sphere(pivot + Vector((0, 0, 2.72)), 0.09, RED, 10, 6)

    # Hook and carrier; Unity moves it up and down and along the jib
    top = pivot + Vector((0, -7.5, 0.4))
    hook = Part('CraneHook', tuple(top))
    hook.box((0.5, 0.6, 0.2), DARK, top, bevel=0.04)
    for x in (-0.12, 0.12):
        hook.cyl(top + Vector((x, 0, 0)), top + Vector((x, 0, -3.0)), 0.014, METAL, seg=5)
    hook.box((0.4, 0.22, 0.35), YELLOW, top + Vector((0, 0, -3.1)), bevel=0.05)
    hook.tube([top + Vector(v) for v in ((0, 0, -3.25), (0, 0, -3.5), (0.12, 0, -3.62), (0.2, 0, -3.5))], 0.04, METAL, seg=6)
    for s in (-1, 1):
        hook.cyl(top + Vector((0, 0, -3.55)), top + Vector((s * 0.8, 0, -4.2)), 0.012, METAL, seg=5)
    hook.box((1.9, 0.5, 0.12), PANEL, top + Vector((0, 0, -4.27)), bevel=0.03)
    hook.box((1.94, 0.12, 0.13), TEAM, top + Vector((0, 0, -4.27)), bevel=0.02)
    return [mast, jib, hook]


def main():
    arguments = sys.argv[sys.argv.index('--') + 1:]
    lib.reset()
    groups = [i for i in range(SIDES) if i not in (0, 4, 8, 12)]
    detail = details()
    fan_rings(detail)
    main = [foundation(), drum(), modules(), bridge(), detail, door('DoorL', 1), door('DoorR', -1), radar(), fan('Fan1', 22.5), fan('Fan2', 157.5), beacons(),
            windows('WindowsA', groups[0::3]), windows('WindowsB', groups[1::3]), windows('WindowsC', groups[2::3])] + dish_parts()
    glass = greenhouse_glass()
    site = [scaffold()] + crane()
    lib.ambient_occlusion(main, 1.6, strength=0.95)
    lib.ambient_occlusion(site, 0.6, rays=16)
    objects = {p.name: lib.to_object(p, sharp_angle=32) for p in main + [glass] + site}
    for child, parent in (('DishTilt', 'Dish'), ('CraneJib', 'Crane'), ('CraneHook', 'CraneJib')):
        bpy.context.view_layer.update()
        objects[child].parent = objects[parent]
        objects[child].matrix_parent_inverse = objects[parent].matrix_world.inverted()
    bpy.context.view_layer.update()
    print('TRIANGLES', lib.triangle_count(main + [glass]), 'site', lib.triangle_count(site))
    lib.export_fbx(arguments[0], list(objects.values()))

    if len(arguments) > 1:
        objects['S3_Glass'].hide_render = True
        hidden = [objects[p.name] for p in site]
        for obj in hidden:
            obj.hide_render = True
        if len(arguments) > 2:
            lib.render_icon(arguments[2] + '/CommandCenter.png', (0, 0, 3.6), 44, yaw=28, pitch=26)
            return
        lib.render_preview(arguments[1] + '/cc_front.png', (0, 0, 3.0), 34, yaw=28, pitch=26, size=(1200, 900), lens=62)
        lib.render_preview(arguments[1] + '/cc_left.png', (0, 0, 3.0), 34, yaw=-52, pitch=38, size=(1200, 900), lens=62)
        for obj in hidden:
            obj.hide_render = False
        for name in ('S4_Bridge', 'S5_Details', 'Dish', 'DishTilt', 'Radar', 'Beacons', 'Fan1', 'Fan2'):
            objects[name].hide_render = True
        lib.render_preview(arguments[1] + '/cc_site.png', (0, 0, 4.5), 46, yaw=35, pitch=24, size=(1000, 850), lens=62)


if __name__ == '__main__':
    main()
