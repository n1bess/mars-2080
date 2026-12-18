"""Builds the economy buildings, the scaffold and the deposits:
blender --background --factory-startup --python build_economy.py -- NAME OUTPUT_FOLDER [PREVIEW]

NAME: PowerPylon, SolarArray, BatteryBank, Depot, Habitat, Electrolyzer, Scaffold, Deposits
The front is -Y. Moving parts are separate objects with their pivot as origin.
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Matrix, Vector, noise

import marslib as lib
from build_command_center import (BRIDGE, CONCRETE, DARK, FRAME, GLASS, GREEN, LAMP, LED, METAL, OLIVE, ORANGE, PANEL, RED, ROOF, SHELL,
                                  SOLAR, TEAM, WINDOW, YELLOW, lattice)
from marslib import Mat, Part, at, rot

COPPER = Mat((0.72, 0.36, 0.17), 0.6, 0.8, dust=0.3)
CERAMIC = Mat((0.50, 0.21, 0.13), 0.75, dust=0.2)
WATER = Mat((0.16, 0.55, 0.75), 0.8, glow=0.55, dust=0.0)
ROOM = Mat((1.0, 0.72, 0.42), 0.4, glow=0.85, dust=0.0)
SHADOW = Mat((0.10, 0.07, 0.06), 0.1, dust=0.0)
ICE = Mat((0.62, 0.86, 0.96), 0.85, glow=0.14, dust=0.08)
CHARGE = Mat((0.35, 1.0, 0.55), 0.7, glow=2.3, dust=0.0)
STRIPE = (YELLOW, DARK)


def slab(p, width, depth, height=0.3, bolts=True):
    """Foundation with a bevelled edge; reaches deep enough for uneven ground."""
    p.box((width, depth, height + 1.0), CONCRETE, (0, 0, height / 2 - 0.5), bevel=0.12, taper=(0.985, 0.985))
    p.box((width - 0.35, depth - 0.35, 0.06), FRAME, (0, 0, height + 0.01), bevel=0.02)
    if not bolts:
        return
    for x in (-1, 1):
        for y in (-1, 1):
            c = (x * (width / 2 - 0.12), y * (depth / 2 - 0.12))
            p.box((0.42, 0.42, 0.16), DARK, (c[0], c[1], height - 0.02), bevel=0.04)
            p.cyl((c[0], c[1], height), (c[0], c[1], height + 0.16), 0.07, METAL, seg=8, bevel=0.02)


def hazard(p, a, b, width, z, count):
    """Hazard stripes on the ground from a to b."""
    a, b = Vector((*a, z)), Vector((*b, z))
    angle = math.degrees(math.atan2((b - a).y, (b - a).x))
    for i in range(count):
        c = a.lerp(b, (i + 0.5) / count)
        p.box(((b - a).length / count, width, 0.02), STRIPE[i % 2], tuple(c), (0, 0, angle), bevel=0)


def insulator(p, base, direction, length=0.36, radius=0.07):
    base, direction = Vector(base), Vector(direction).normalized()
    p.cyl(base, base + direction * length, radius * 0.45, METAL, seg=8)
    for i in range(4):
        c = base + direction * length * (0.15 + i * 0.22)
        p.cyl(c, c + direction * 0.035, radius, CERAMIC, r1=radius * 0.7, seg=12)


# ---- Power pylon ----

def power_pylon():
    p = Part('Body')
    p.lathe([(0, -0.9), (0.98, -0.9), (0.98, 0.14), (0.82, 0.26), (0, 0.26)], CONCRETE, seg=8)
    for s in (45, 135, 225, 315):
        p.matrix = rot(z=s)
        p.box((0.3, 0.3, 0.14), DARK, (0, -0.62, 0.3), bevel=0.03)
        p.bolts([(x, -0.62 + y, 0.37) for x in (-0.09, 0.09) for y in (-0.09, 0.09)], (0, 0, 1), 0.025, METAL)
    p.matrix = Matrix.Identity(4)

    def half(z):
        return 0.44 - 0.3 * (z - 0.3) / 5.2

    levels = [0.3, 1.25, 2.15, 2.95, 3.65, 4.3, 4.9, 5.5]
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.tube([(sx * half(z), sy * half(z), z) for z in (0.3, 5.5)], 0.045, METAL, seg=6)
    for a, b in zip(levels, levels[1:]):
        for side in range(4):
            p.matrix = rot(z=side * 90)
            p.cyl((-half(a), -half(a), a), (half(b), -half(b), b), 0.02, METAL, seg=5)
            p.cyl((half(a), -half(a), a), (-half(b), -half(b), b), 0.02, METAL, seg=5)
            p.cyl((-half(b), -half(b), b), (half(b), -half(b), b), 0.024, FRAME, seg=5)
    p.matrix = Matrix.Identity(4)

    # Team coloured collar, cross arms with insulators, head
    p.box((0.50, 0.50, 0.34), TEAM, (0, 0, 4.1), bevel=0.04)
    for angle in (0, 90):
        p.matrix = rot(z=angle)
        for s in (-1, 1):
            p.tube([(s * 0.1, 0, 5.45), (s * 0.72, 0, 5.6), (s * 0.86, 0, 5.58)], [0.07, 0.05, 0.04], SHELL, seg=8)
            p.cyl((s * 0.12, 0, 5.12), (s * 0.66, 0, 5.56), 0.02, METAL, seg=5)
            insulator(p, (s * 0.8, 0, 5.6), (0, 0, 1), 0.42)
    p.matrix = Matrix.Identity(4)
    p.cyl((0, 0, 5.4), (0, 0, 5.78), 0.2, SHELL, r1=0.14, seg=16, bevel=0.03)
    p.torus((0, 0, 6.04), (0, 0, 1), 0.8, 0.028, COPPER, seg=32, sides=6)
    p.cyl((0, 0, 5.75), (0, 0, 6.3), 0.035, METAL, seg=8)

    # Switch box with display and conduit
    p.box((0.46, 0.26, 0.72), SHELL, (0, -0.62, 0.72), bevel=0.04)
    p.box((0.36, 0.03, 0.5), PANEL, (0, -0.755, 0.72), bevel=0.02)
    p.box((0.24, 0.02, 0.12), LED, (0, -0.775, 0.86), bevel=0.005)
    p.box((0.05, 0.02, 0.05), GREEN, (-0.08, -0.775, 0.7), bevel=0.005)
    p.box((0.05, 0.02, 0.05), LAMP, (0.02, -0.775, 0.7), bevel=0.005)
    p.tube([(0.16, -0.6, 1.05), (0.2, -0.5, 1.3), (0.3, -0.36, 1.9)], 0.03, DARK, seg=6)
    # Rungs
    for i in range(9):
        z = 1.6 + i * 0.42
        p.cyl((half(z) + 0.01, -0.1, z), (half(z) + 0.01, 0.1, z), 0.014, YELLOW, seg=5)

    beacon = Part('Beacon', (0, 0, 6.3))
    beacon.cyl((0, 0, 6.28), (0, 0, 6.34), 0.07, DARK, seg=10)
    beacon.sphere((0, 0, 6.4), (0.06, 0.06, 0.08), RED, 12, 8)
    return [p, beacon], []


# ---- Solar array ----

def solar_panel(p, x0, x1, half_depth, columns):
    width = (x1 - x0) / columns
    p.box((x1 - x0, half_depth * 2, 0.05), FRAME, ((x0 + x1) / 2, 0, 0), bevel=0.015)
    for i in range(columns):
        for k in range(3):
            cx, cy = x0 + (i + 0.5) * width, (k - 1) * half_depth * 2 / 3
            w, d = width - 0.05, half_depth * 2 / 3 - 0.05
            p.box((w, d, 0.03), SOLAR, (cx, cy, 0.035), bevel=0.008)
            for line in (-0.25, 0.25):
                p.box((0.012, d - 0.04, 0.004), METAL, (cx + line * w, cy, 0.052), bevel=0)
    for y in (-half_depth * 0.55, half_depth * 0.55):
        p.box((x1 - x0, 0.07, 0.1), METAL, ((x0 + x1) / 2, y, -0.07), bevel=0.015)
    # Back side: cable ducts, so it also looks like something from behind
    for i in range(columns):
        cx = x0 + (i + 0.5) * width
        p.box((width * 0.5, half_depth * 0.5, 0.03), PANEL, (cx, 0.0, -0.045), bevel=0.01)
        p.box((0.16, 0.12, 0.05), DARK, (cx, half_depth * 0.3, -0.06), bevel=0.01)
    p.box((x1 - x0, 0.04, 0.07), TEAM, ((x0 + x1) / 2, -half_depth - 0.01, 0.0), bevel=0.01)


def solar_array():
    body = Part('Body')
    body.lathe([(0, -0.9), (1.05, -0.9), (1.05, 0.16), (0.9, 0.28), (0, 0.28)], CONCRETE, seg=8)
    body.cyl((0, 0, 0.26), (0, 0, 0.42), 0.52, DARK, seg=20, bevel=0.04)
    body.cyl((0, 0, 0.4), (0, 0, 1.05), 0.26, SHELL, r1=0.2, seg=20, bevel=0.03)
    body.cyl((0, 0, 0.62), (0, 0, 0.72), 0.262, TEAM, seg=20)
    body.bolts([(math.cos(a) * 0.42, math.sin(a) * 0.42, 0.42) for a in [i * math.tau / 8 for i in range(8)]], (0, 0, 1), 0.035, METAL)
    body.box((0.5, 0.34, 0.5), SHELL, (-0.9, 1.15, 0.45), bevel=0.04)
    body.box((0.8, 0.6, 0.3), CONCRETE, (-0.9, 1.15, 0.05), bevel=0.04)
    body.box((0.26, 0.02, 0.14), LED, (-0.9, 0.97, 0.55), bevel=0.005)
    body.tube([(-0.9, 1.0, 0.25), (-0.8, 0.7, 0.2), (-0.35, 0.4, 0.3)], 0.04, DARK, seg=8)

    turn = Part('Turn', (0, 0, 1.05))
    turn.cyl((0, 0, 1.0), (0, 0, 1.3), 0.24, DARK, seg=20, bevel=0.03)
    for s in (-1, 1):
        turn.box((0.1, 0.34, 0.7), SHELL, (s * 0.27, 0, 1.55), bevel=0.04, taper=(1, 0.6))
        turn.cyl((s * 0.2, 0, 1.8), (s * 0.38, 0, 1.8), 0.11, METAL, seg=14, bevel=0.02)
    turn.box((0.5, 0.2, 0.2), DARK, (0, 0.12, 1.38), bevel=0.03)

    c = (0, 0, 1.8)
    panel = Part('Panel', c)
    panel.matrix = at(0, 0, 1.9)
    solar_panel(panel, -0.98, 0.98, 1.36, 2)
    panel.box((0.36, 0.5, 0.18), DARK, (0, 0, -0.14), bevel=0.03)
    wings = []
    for name, s in (('WingL', 1), ('WingR', -1)):
        wing = Part(name, (s * 1.0, 0, 1.9))
        wing.matrix = at(0, 0, 1.9)
        solar_panel(wing, min(s * 1.02, s * 2.9), max(s * 1.02, s * 2.9), 1.36, 2)
        for y in (-0.9, 0, 0.9):
            wing.cyl((s * 1.0, y - 0.1, 0), (s * 1.0, y + 0.1, 0), 0.04, METAL, seg=8)
        wings.append(wing)
    return [body, turn, panel] + wings, []


# ---- Battery ----

def battery_bank():
    p = Part('Body')
    slab(p, 4.0, 2.8, 0.26)
    bars = [Part(f'Bar{i + 1}') for i in range(5)]
    for i, x in enumerate((-1.25, 0, 1.25)):
        p.box((1.08, 1.5, 1.6), SHELL, (x, 0.15, 1.12), bevel=0.1, segments=3)
        p.box((1.12, 1.54, 0.16), DARK, (x, 0.15, 0.42), bevel=0.04)
        p.box((1.11, 0.5, 0.12), TEAM, (x, 0.15, 1.75), bevel=0.03)
        # Charge display behind a dark bezel
        p.box((0.5, 0.06, 1.12), DARK, (x - 0.16, -0.62, 1.1), bevel=0.03)
        for k, bar in enumerate(bars):
            bar.box((0.36, 0.03, 0.15), CHARGE, (x - 0.16, -0.655, 0.68 + k * 0.21), bevel=0.02)
        p.box((0.2, 0.05, 0.34), PANEL, (x + 0.32, -0.61, 1.38), bevel=0.02)
        p.box((0.1, 0.02, 0.05), LED, (x + 0.32, -0.64, 1.46), bevel=0.004)
        p.tube([(x + 0.24, -0.63, 0.75), (x + 0.24, -0.68, 0.78), (x + 0.24, -0.68, 1.02), (x + 0.24, -0.63, 1.05)], 0.018, METAL, seg=6)
        # Cooling fins at the back, terminals on top
        for k in range(7):
            p.box((0.05, 0.16, 1.2), METAL, (x - 0.42 + k * 0.14, 0.95, 1.1), bevel=0.01)
        for s in (-0.25, 0.25):
            insulator(p, (x + s, 0.35, 1.9), (0, 0, 1), 0.24, 0.07)
    p.tube([(-1.55, 0.35, 2.16), (-1.0, 0.35, 2.2), (-0.25, 0.35, 2.16), (0.25, 0.35, 2.16), (1.0, 0.35, 2.2), (1.55, 0.35, 2.16)], 0.035, COPPER, seg=8)
    p.cyl((1.55, 0.7, 1.9), (1.55, 0.7, 2.26), 0.05, METAL, seg=8)
    hazard(p, (-1.8, -1.12), (1.8, -1.12), 0.2, 0.31, 14)
    p.box((0.8, 0.34, 0.3), FRAME, (0, 0.2, 2.02), bevel=0.04)
    p.cyl((0, 0.2, 2.14), (0, 0.2, 2.26), 0.3, DARK, seg=20, cap=False)
    p.torus((0, 0.2, 2.26), (0, 0, 1), 0.3, 0.025, METAL, seg=20, sides=6)
    fan = fan_part('Fan', (0, 0.2, 2.22), 0.27)
    return [p, fan] + bars, []


def fan_part(name, center, radius, axis='z', blades=5):
    part = Part(name, center)
    part.matrix = at(*center) @ (rot(x=90) if axis == 'y' else Matrix.Identity(4))
    part.cyl((0, 0, -0.04), (0, 0, 0.05), radius * 0.22, METAL, seg=12, bevel=0.01)
    for i in range(blades):
        part.matrix = at(*center) @ (rot(x=90) if axis == 'y' else Matrix.Identity(4)) @ rot(z=i * 360 / blades)
        part.box((radius * 0.34, radius * 0.76, 0.015), PANEL, (0, radius * 0.58, 0), (0, 28, 0), 0.004)
    return part


# ---- Depot ----

def goods(p, x, y, z, kind):
    """A crate with 0.9 m edges."""
    body = (TEAM, SHELL, ORANGE, OLIVE)[kind % 4]
    p.box((0.92, 0.82, 0.62), body, (x, y, z + 0.33), bevel=0.04)
    for s in (-1, 1):
        p.box((0.1, 0.86, 0.66), METAL, (x + s * 0.3, y, z + 0.33), bevel=0.015)
        p.box((0.2, 0.04, 0.06), DARK, (x, y + s * 0.42, z + 0.46), bevel=0.01)
    p.box((0.22, 0.02, 0.14), PANEL, (x, y - 0.42, z + 0.26), bevel=0.01)


def depot():
    p = Part('Body')
    slab(p, 7.0, 5.0, 0.28)
    # Four posts, two crane rails
    for x in (-1, 1):
        for y in (-1, 1):
            p.box((0.3, 0.3, 3.5), SHELL, (x * 3.1, y * 2.1, 2.0), bevel=0.04)
            p.box((0.42, 0.42, 0.3), DARK, (x * 3.1, y * 2.1, 0.42), bevel=0.04)
            p.box((0.32, 0.32, 0.4), TEAM, (x * 3.1, y * 2.1, 2.9), bevel=0.03)
            p.cyl((x * 3.1, y * 1.95, 3.0), (x * 2.4, y * 2.1, 3.65), 0.05, METAL, seg=6)
        p.box((0.22, 4.4, 0.24), FRAME, (x * 3.1, 0, 3.78), bevel=0.03)
    for y in (-1, 1):
        p.box((6.5, 0.22, 0.28), FRAME, (0, y * 2.1, 3.78), bevel=0.03)
        p.box((6.3, 0.08, 0.06), METAL, (0, y * 2.1, 3.95), bevel=0.01)
        for k in range(4):
            p.cyl((-2.2 + k * 1.45, y * 2.1 - y * 0.12, 3.62), (-2.2 + k * 1.45, y * 2.1 - y * 0.12, 3.55), 0.09, LAMP, seg=12)
    p.box((2.4, 0.1, 0.5), SHELL, (0, -2.24, 3.72), bevel=0.04)
    p.text('DEPOT', 0.36, 0.01, TEAM, (0, -2.3, 3.71))

    # Marked storage bays, shelving wall at the back
    for i in range(4):
        x = -1.1 + i * 1.12
        p.box((1.0, 0.9, 0.04), PANEL, (x, 0.95, 0.33), bevel=0.01)
    p.box((5.0, 0.08, 1.3), FRAME, (0.4, 1.72, 1.0), bevel=0.02)
    for k in range(9):
        p.box((0.06, 0.12, 1.36), METAL, (-2.0 + k * 0.6, 1.7, 1.0), bevel=0.01)
    hazard(p, (-2.9, -0.35), (2.9, -0.35), 0.16, 0.32, 22)

    # Intake at the front: roller conveyor and scales
    p.box((1.7, 1.4, 0.3), DARK, (1.6, -1.45, 0.42), bevel=0.05)
    for k in range(6):
        p.cyl((0.85, -1.98 + k * 0.21, 0.6), (2.35, -1.98 + k * 0.21, 0.6), 0.075, METAL, seg=10, bevel=0.01)
    for s in (-1, 1):
        p.box((0.07, 1.4, 0.2), YELLOW, (1.6 + s * 0.82, -1.45, 0.62), bevel=0.02)

    # Control booth with window
    p.box((1.5, 1.5, 1.9), SHELL, (-2.2, -1.35, 1.25), bevel=0.1, segments=3)
    p.box((1.6, 1.6, 0.14), ROOF, (-2.2, -1.35, 2.25), bevel=0.04)
    p.box((1.1, 0.06, 0.62), DARK, (-2.2, -2.1, 1.62), bevel=0.03)
    p.box((0.06, 1.0, 0.62), DARK, (-1.45, -1.35, 1.62), bevel=0.03)
    p.box((0.98, 0.03, 0.5), WINDOW, (-2.2, -2.13, 1.62), bevel=0.02)
    p.box((0.03, 0.88, 0.5), WINDOW, (-1.42, -1.35, 1.62), bevel=0.02)
    p.box((1.52, 1.52, 0.14), TEAM, (-2.2, -1.35, 1.14), bevel=0.02)
    p.box((0.4, 0.4, 0.2), DARK, (-2.4, -1.2, 2.42), bevel=0.03)
    p.cyl((-1.8, -1.0, 2.3), (-1.8, -1.0, 3.1), 0.025, METAL, seg=6)
    p.sphere((-1.8, -1.0, 3.13), 0.05, RED, 10, 6)

    # Gantry (x), trolley (y), hook (z), load
    gantry = Part('Gantry', (1.6, 0, 4.1))
    for s in (-1, 1):
        gantry.box((0.16, 4.5, 0.26), YELLOW, (1.6 + s * 0.3, 0, 4.18), bevel=0.03)
        gantry.box((0.86, 0.36, 0.26), DARK, (1.6, s * 2.1, 4.1), bevel=0.04)
        for w in (-0.3, 0.3):
            gantry.cyl((1.6 + w, s * 2.05, 4.0), (1.6 + w, s * 2.15, 4.0), 0.09, METAL, seg=12)
    trolley = Part('Trolley', (1.6, -1.45, 4.3))
    trolley.box((0.9, 0.6, 0.22), SHELL, (1.6, -1.45, 4.38), bevel=0.04)
    trolley.cyl((1.35, -1.45, 4.4), (1.85, -1.45, 4.4), 0.17, METAL, seg=14)
    trolley.box((0.3, 0.3, 0.2), TEAM, (1.98, -1.45, 4.52), bevel=0.03)
    cable = Part('Cable', (1.6, -1.45, 4.3))
    for x in (-0.12, 0.12):
        cable.cyl((1.6 + x, -1.45, 4.3), (1.6 + x, -1.45, 1.5), 0.016, METAL, seg=5)
    hook = Part('Hook', (1.6, -1.45, 4.2))
    hook.box((0.46, 0.3, 0.2), YELLOW, (1.6, -1.45, 1.45), bevel=0.04)
    for s in (-1, 1):
        hook.box((0.05, 0.14, 0.34), DARK, (1.6 + s * 0.36, -1.45, 1.22), (0, s * 12, 0), 0.01)
        hook.cyl((1.6 + s * 0.18, -1.45, 1.42), (1.6 + s * 0.35, -1.45, 1.36), 0.03, METAL, seg=6)
    cargo = Part('Cargo', (1.6, -1.45, 0.66))
    goods(cargo, 1.6, -1.45, 0.66, 0)
    crates = []
    for i in range(8):
        x, level = -1.1 + (i % 4) * 1.12, i // 4
        crate = Part(f'Crate{i + 1}', (x, 0.95, 0.35 + level * 0.67))
        goods(crate, x, 0.95, 0.35 + level * 0.67, i * 3 + level)
        crates.append(crate)
    return [p, gantry, trolley, cable, hook, cargo] + crates, []


# ---- Habitat ----

def vault(p, x0, x1, radius, mat, base=0.5, seg=14, center_y=0.0, flat=0.86, between=()):
    """Barrel vault along X with straight lower edges; between are intermediate cuts for clean shading."""
    verts = []
    cuts = (x0, *between, x1)
    for x in cuts:
        for k in range(seg + 1):
            a = math.pi * k / seg
            verts.append((x, center_y - math.cos(a) * radius, base + math.sin(a) ** 0.9 * radius * flat + 0.45))
        verts.append((x, center_y + radius, base))
        verts.append((x, center_y - radius, base))
    n = seg + 3
    last = (len(cuts) - 1) * n
    faces = [(c * n + i, c * n + (i + 1) % n, (c + 1) * n + (i + 1) % n, (c + 1) * n + i) for c in range(len(cuts) - 1) for i in range(n)]
    faces += [tuple(range(n)), tuple(range(last, last + n))]
    p.add(verts, faces, mat)


# ---- Living room inside the habitat ----

WALL = Mat((0.93, 0.85, 0.71), 0.35, glow=0.42, dust=0.0)
FLOOR = Mat((0.45, 0.34, 0.25), 0.45, glow=0.14, dust=0.0)
FURNITURE = Mat((0.88, 0.88, 0.86), 0.6, glow=0.22, dust=0.0)
CHAIR = Mat((0.18, 0.30, 0.55), 0.4, glow=0.18, dust=0.0)
INK = Mat((0.14, 0.14, 0.16), 0.4, glow=0.05, dust=0.0)
SKIN_LIGHT = Mat((0.86, 0.62, 0.48), 0.35, glow=0.28, dust=0.0)
SKIN_DARK = Mat((0.50, 0.33, 0.23), 0.35, glow=0.28, dust=0.0)
HAIR_DARK = Mat((0.16, 0.10, 0.07), 0.3, glow=0.06, dust=0.0)
HAIR_BLOND = Mat((0.82, 0.62, 0.33), 0.35, glow=0.18, dust=0.0)
SHIRT_GREY = Mat((0.88, 0.87, 0.84), 0.35, glow=0.24, dust=0.0)
SHIRT_ORANGE = Mat((0.80, 0.42, 0.17), 0.35, glow=0.22, dust=0.0)
PANTS = Mat((0.22, 0.25, 0.33), 0.35, glow=0.12, dust=0.0)
MUG = Mat((0.1, 0.36, 0.85), 0.55, glow=0.2, dust=0.0, team=1.0)
LEAVES = Mat((0.24, 0.56, 0.18), 0.35, glow=0.32, dust=0.0)
TOMATO = Mat((0.88, 0.2, 0.1), 0.55, glow=0.35, dust=0.0)
GROW = Mat((0.85, 0.35, 1.0), 0.8, glow=2.2, dust=0.0)
SCREEN = Mat((0.08, 0.22, 0.42), 0.9, glow=1.1, dust=0.0)
PLANET = Mat((0.95, 0.46, 0.2), 0.8, glow=1.3, dust=0.0)
EARTH = Mat((0.2, 0.45, 0.85), 0.8, glow=0.6, dust=0.0)
INDOOR = {'Room', 'HeadA', 'ArmA', 'HandA', 'HeadB', 'ArmB'}


def person(room, x, y, s, skin, hair, shirt, name, bun=False):
    """Seated person in profile; s=1 looks towards +X. The arm towards the window can move."""
    for side in (-1, 1):
        yy = y + side * 0.06
        room.cyl((x - s * 0.02, yy, 1.24), (x + s * 0.21, yy, 1.25), 0.05, PANTS, seg=10)
        room.cyl((x + s * 0.215, yy, 1.26), (x + s * 0.23, yy, 0.96), 0.042, PANTS, seg=10)
        room.box((0.13, 0.065, 0.045), INK, (x + s * 0.26, yy, 0.94), bevel=0.015)
    room.box((0.15, 0.25, 0.37), shirt, (x - s * 0.01, y, 1.42), bevel=0.055, segments=3)
    room.cyl((x, y, 1.58), (x, y, 1.66), 0.036, skin, seg=10)
    # The arm on the far side rests on the table
    far = y + 0.145
    room.cyl((x, far, 1.56), (x + s * 0.03, far + 0.005, 1.39), 0.036, shirt, seg=10)
    room.sphere((x + s * 0.03, far + 0.005, 1.39), 0.036, shirt, 10, 6)
    room.cyl((x + s * 0.03, far + 0.005, 1.39), (x + s * 0.2, far - 0.02, 1.37), 0.032, shirt, seg=10)
    room.sphere((x + s * 0.225, far - 0.025, 1.37), 0.03, skin, 10, 6)

    head = Part('Head' + name, (x, y, 1.64))
    head.sphere((x + s * 0.005, y, 1.735), (0.078, 0.07, 0.088), skin, 18, 12)
    head.sphere((x + s * 0.083, y, 1.725), (0.018, 0.014, 0.02), skin, 8, 6)
    for side in (-1, 1):
        head.sphere((x + s * 0.066, y + side * 0.03, 1.752), 0.011, INK, 8, 5)
        head.sphere((x - s * 0.005, y + side * 0.07, 1.735), (0.016, 0.012, 0.024), skin, 8, 5)
    head.sphere((x - s * 0.012, y, 1.754), (0.085, 0.077, 0.085), hair, 18, 10, low=-8)
    head.sphere((x - s * 0.035, y, 1.72), (0.062, 0.07, 0.075), hair, 14, 8)
    if bun:
        head.sphere((x - s * 0.09, y, 1.79), 0.042, hair, 12, 8)
    return head


def habitat_room(gy):
    room = Part('Room')
    y = -2.22
    # Walls, floor, ceiling: glow a little themselves, as if lit by the lamp
    room.box((3.66, 0.8, 0.02), FLOOR, (-0.75, y, 0.91), bevel=0)
    room.box((3.66, 0.8, 0.02), WALL, (-0.75, y, 2.385), bevel=0)
    room.box((3.66, 0.06, 1.5), WALL, (-0.75, -1.82, 1.65), bevel=0)
    for x in (-2.57, 1.07):
        room.box((0.02, 0.8, 1.5), WALL, (x, y, 1.65), bevel=0)
    room.box((3.66, 0.02, 0.06), FLOOR, (-0.75, -1.855, 0.95), bevel=0.005)

    # Table with a pendant lamp in the middle
    room.box((0.46, 0.44, 0.035), FURNITURE, (-0.75, y, 1.33), bevel=0.012)
    room.cyl((-0.75, y, 0.92), (-0.75, y, 1.32), 0.025, INK, seg=10)
    room.cyl((-0.75, y, 0.92), (-0.75, y, 0.94), 0.12, INK, seg=16)
    room.cyl((-0.75, y, 2.385), (-0.75, y, 2.17), 0.008, INK, seg=5)
    room.cyl((-0.75, y, 2.06), (-0.75, y, 2.18), 0.13, FURNITURE, r1=0.035, seg=18)
    room.cyl((-0.75, y, 2.055), (-0.75, y, 2.07), 0.115, LAMP, seg=18)
    room.cyl((-0.62, y + 0.1, 1.35), (-0.62, y + 0.1, 1.44), 0.034, MUG, seg=12)
    room.box((0.16, 0.11, 0.012), INK, (-0.86, y + 0.11, 1.354), r=(0, 0, 14), bevel=0.004)
    room.box((0.14, 0.09, 0.004), SCREEN, (-0.86, y + 0.11, 1.361), r=(0, 0, 14), bevel=0)
    for cx, bx in ((-1.22, -1.36), (-0.28, -0.14)):
        room.box((0.26, 0.28, 0.05), CHAIR, (cx, y, 1.185), bevel=0.02)
        room.cyl((cx, y, 0.92), (cx, y, 1.16), 0.022, INK, seg=8)
        room.box((0.04, 0.26, 0.34), CHAIR, (bx, y, 1.4), bevel=0.02)

    # Two residents: left someone drinks from a mug, right someone tells a story
    head_a = person(room, -1.2, y, 1, SKIN_LIGHT, HAIR_DARK, SHIRT_GREY, 'A')
    near = y - 0.145
    arm_a = Part('ArmA', (-1.2, near, 1.56))
    arm_a.sphere((-1.2, near, 1.565), 0.04, SHIRT_GREY, 10, 6)
    arm_a.cyl((-1.2, near, 1.56), (-1.17, near - 0.005, 1.39), 0.037, SHIRT_GREY, seg=10)
    arm_a.sphere((-1.17, near - 0.005, 1.39), 0.036, SHIRT_GREY, 10, 6)
    hand_a = Part('HandA', (-1.17, near - 0.005, 1.39))
    hand_a.cyl((-1.17, near - 0.005, 1.39), (-1.0, near - 0.005, 1.39), 0.032, SHIRT_GREY, seg=10)
    hand_a.sphere((-0.98, near - 0.005, 1.395), 0.03, SKIN_LIGHT, 10, 6)
    hand_a.cyl((-0.952, near - 0.005, 1.35), (-0.952, near - 0.005, 1.45), 0.034, MUG, seg=12)

    head_b = person(room, -0.3, y, -1, SKIN_DARK, HAIR_BLOND, SHIRT_ORANGE, 'B', bun=True)
    arm_b = Part('ArmB', (-0.3, near, 1.56))
    arm_b.sphere((-0.3, near, 1.565), 0.04, SHIRT_ORANGE, 10, 6)
    arm_b.cyl((-0.3, near, 1.56), (-0.33, near - 0.005, 1.39), 0.037, SHIRT_ORANGE, seg=10)
    arm_b.sphere((-0.33, near - 0.005, 1.39), 0.036, SHIRT_ORANGE, 10, 6)
    arm_b.cyl((-0.33, near - 0.005, 1.39), (-0.5, near - 0.01, 1.38), 0.032, SHIRT_ORANGE, seg=10)
    arm_b.sphere((-0.525, near - 0.01, 1.38), 0.03, SKIN_DARK, 10, 6)

    # Left a shelf with vegetables under violet grow light
    rng = random.Random(8)
    for x in (-2.48, -1.74):
        for yy in (-2.12, -1.88):
            room.box((0.03, 0.03, 1.44), INK, (x, yy, 1.63), bevel=0.005)
    for k, z in enumerate((1.12, 1.5, 1.88)):
        room.box((0.78, 0.28, 0.025), FURNITURE, (-2.11, -2.0, z), bevel=0.006)
        room.box((0.7, 0.18, 0.07), FURNITURE, (-2.11, -2.0, z + 0.048), bevel=0.015)
        room.box((0.7, 0.03, 0.015), GROW, (-2.11, -2.08, z + 0.35), bevel=0.004)
        for n in range(6):
            px = -2.4 + n * 0.115 + rng.uniform(-0.02, 0.02)
            py = -2.0 + rng.uniform(-0.04, 0.04)
            size = rng.uniform(0.75, 1.15)
            room.sphere((px, py, z + 0.12), (0.055 * size, 0.05 * size, 0.06 * size), LEAVES, 8, 6)
            for leaf in range(3):
                a = leaf * 2.1 + n
                tip = (px + math.cos(a) * 0.05, py + math.sin(a) * 0.05, z + 0.2 + leaf * 0.02)
                room.tube([(px, py, z + 0.1), tip], [0.018, 0.004], LEAVES, seg=5)
            if k == 1 and n % 2 == 0:
                room.sphere((px + 0.03, py - 0.04, z + 0.15), 0.022, TOMATO, 8, 6)

    # Right a small kitchenette and a screen showing Mars
    room.box((0.8, 0.3, 0.5), FURNITURE, (0.62, -2.0, 1.16), bevel=0.015)
    room.box((0.84, 0.33, 0.03), INK, (0.62, -2.0, 1.425), bevel=0.008)
    for x in (0.42, 0.82):
        room.box((0.36, 0.006, 0.47), FURNITURE, (x, -2.152, 1.16), bevel=0.004)
        room.box((0.12, 0.01, 0.014), INK, (x, -2.158, 1.36), bevel=0.003)
    room.box((0.14, 0.16, 0.22), INK, (0.9, -1.95, 1.55), bevel=0.02)
    room.sphere((0.86, -2.032, 1.6), 0.009, LED, 6, 4)
    room.cyl((0.74, -2.0, 1.44), (0.74, -2.0, 1.52), 0.03, MUG, seg=12)
    room.box((0.62, 0.03, 0.38), INK, (0.55, -1.84, 1.92), bevel=0.012)
    room.box((0.56, 0.012, 0.32), SCREEN, (0.55, -1.858, 1.92), bevel=0)
    room.cyl((0.42, -1.866, 1.92), (0.42, -1.87, 1.92), 0.1, PLANET, seg=22)
    for k in range(3):
        room.box((0.17, 0.006, 0.016), LED, (0.7, -1.866, 2.0 - k * 0.05), bevel=0)
    # A photo of Earth above the table
    room.box((0.24, 0.02, 0.24), INK, (-1.22, -1.84, 1.98), bevel=0.01)
    room.cyl((-1.22, -1.852, 1.98), (-1.22, -1.856, 1.98), 0.09, EARTH, seg=18)
    room.sphere((-1.25, -1.857, 2.0), (0.04, 0.004, 0.03), LEAVES, 8, 5)
    return room, [head_a, arm_a, hand_a, head_b, arm_b]


def habitat():
    p = Part('Body')
    slab(p, 10.0, 7.0, 0.3)
    r = 2.35
    # Main vault with ribs; the front leaves a niche for the panorama window
    clear = (-4.0, -3.75, -3.25, -2.95, -2.55, -1.6, -0.75, 0.2, 1.05, 1.45, 2.55, 2.95, 3.25, 3.75, 4.0)
    vault(p, -4.3, 4.3, r, SHELL, 0.35, center_y=0.55, between=clear)
    for x in (-4.3, -2.75, 1.25, 2.75, 4.3):
        wide = 0.34 if abs(x) > 4 else 0.2
        vault(p, x - wide / 2, x + wide / 2, r + 0.09, DARK if abs(x) > 4 else PANEL, 0.33, center_y=0.55)
    for x in (-3.5, 3.5):
        vault(p, x - 0.16, x + 0.16, r + 0.05, TEAM, 0.34, center_y=0.55)
    # End caps with round window
    for s in (-1, 1):
        p.cyl((s * 4.4, 0.55, 1.75), (s * 4.52, 0.55, 1.75), 0.72, DARK, seg=24, bevel=0.04)
        p.cyl((s * 4.5, 0.55, 1.75), (s * 4.55, 0.55, 1.75), 0.55, WINDOW, seg=24, bevel=0.02)
        p.box((0.05, 0.06, 1.1), DARK, (s * 4.56, 0.55, 1.75), bevel=0.01)
        p.box((0.05, 1.1, 0.06), DARK, (s * 4.56, 0.55, 1.75), bevel=0.01)

    # Panorama window: a bay with a warmly lit living room
    gy = -2.62
    p.box((4.1, 1.1, 0.2), SHELL, (-0.75, -2.25, 2.5), bevel=0.06)
    p.box((4.1, 1.1, 0.24), SHELL, (-0.75, -2.25, 0.78), bevel=0.06)
    for x in (-2.7, 1.2):
        p.box((0.24, 1.1, 1.9), SHELL, (x, -2.25, 1.64), bevel=0.06)
    for z in (0.93, 2.37):
        p.box((3.72, 0.08, 0.07), DARK, (-0.75, gy - 0.03, z), bevel=0.015)
    for x in (-2.55, -1.6, 0.1, 1.05):
        p.box((0.07, 0.08, 1.5), DARK, (x, gy - 0.03, 1.65), bevel=0.015)
    room, people = habitat_room(gy)

    # Airlock at the front right
    p.box((1.7, 1.9, 2.1), SHELL, (2.75 - 0.35, -2.2, 1.4), bevel=0.12, segments=3)
    p.box((1.78, 1.98, 0.14), TEAM, (2.4, -2.2, 1.98), bevel=0.03)
    p.box((1.16, 0.08, 1.6), DARK, (2.4, -3.15, 1.2), bevel=0.04)
    for s in (-1, 1):
        p.box((0.47, 0.06, 1.44), PANEL, (2.4 + s * 0.25, -3.2, 1.18), bevel=0.03)
        p.cyl((2.4 + s * 0.25, -3.22, 1.5), (2.4 + s * 0.25, -3.245, 1.5), 0.12, WINDOW, seg=14)
        p.box((0.05, 0.04, 1.5), LED, (2.4 + s * 0.62, -3.18, 1.2), bevel=0.01)
    p.box((0.9, 0.3, 0.1), DARK, (2.4, -3.2, 2.2), bevel=0.03)
    p.cyl((2.4, -3.26, 2.13), (2.4, -3.26, 2.1), 0.08, LAMP, seg=12)
    for k in range(3):
        p.box((1.3, 0.2, 0.08), METAL, (2.4, -3.36 - k * 0.0 + 0.04, 0.2 + k * 0.08), bevel=0.01)

    # Roof: climate unit, tank, roof hatches, antenna
    p.box((1.5, 1.1, 0.5), PANEL, (-2.0, 0.55, 2.98), bevel=0.06)
    p.cyl((-2.35, 0.55, 3.2), (-2.35, 0.55, 3.3), 0.36, DARK, seg=20, cap=False)
    p.torus((-2.35, 0.55, 3.3), (0, 0, 1), 0.36, 0.03, METAL, seg=20, sides=6)
    for k in range(4):
        p.box((0.5, 0.05, 0.05), DARK, (-1.65, 0.2 + k * 0.2, 3.24), bevel=0.01)
    p.cyl((0.1, 0.55, 2.95), (1.5, 0.55, 2.95), 0.34, SHELL, seg=20, bevel=0.1)
    for x in (0.4, 1.2):
        p.cyl((x - 0.05, 0.55, 2.95), (x + 0.05, 0.55, 2.95), 0.352, TEAM, seg=20)
        p.box((0.12, 0.8, 0.3), DARK, (x, 0.55, 2.72), bevel=0.02)
    p.tube([(1.5, 0.55, 2.95), (1.85, 0.55, 2.95), (1.95, 0.3, 2.85), (1.95, -0.2, 2.72)], 0.05, COPPER, seg=8)
    p.cyl((3.55, 0.9, 2.7), (3.55, 0.9, 4.1), 0.03, METAL, seg=6)
    p.sphere((3.55, 0.9, 4.13), 0.05, RED, 10, 6)
    p.lathe([(0.0, 0.0), (0.16, 0.02), (0.3, 0.09), (0.36, 0.16), (0.345, 0.165), (0.28, 0.105), (0.15, 0.04), (0.0, 0.02)], SHELL, (3.0, 0.4, 2.95), seg=20, axis=(0.2, -0.7, 0.7))
    p.cyl((3.0, 0.4, 2.6), (3.0, 0.4, 2.98), 0.04, METAL, seg=8)

    # Junction box, supplies, bench and planter
    p.box((0.6, 0.5, 1.0), PANEL, (4.2, 1.6 - 3.0, 0.8), bevel=0.05)
    p.box((0.7, 0.6, 0.5), OLIVE, (-4.1, -2.5, 0.58), bevel=0.04)
    p.box((0.5, 0.5, 0.4), ORANGE, (-4.05, -2.5, 1.03), bevel=0.04)
    p.box((1.3, 0.35, 0.07), ORANGE, (0.2, -3.0, 0.68), bevel=0.02)
    for x in (-0.3, 0.7):
        p.box((0.08, 0.3, 0.34), DARK, (x, -3.0, 0.48), bevel=0.01)
    leaf = Mat((0.16, 0.42, 0.14), 0.3, dust=0.1)
    for x in (-2.6, -1.4):
        p.cyl((x, -2.95, 0.3), (x, -2.95, 0.68), 0.2, SHELL, r1=0.26, seg=14, bevel=0.02)
        for k in range(7):
            a = k * 2.4
            tip = Vector((x + math.cos(a) * 0.26, -2.95 + math.sin(a) * 0.26, 1.02 + (k % 3) * 0.1))
            p.tube([(x, -2.95, 0.66), (Vector((x, -2.95, 0.85)) + tip) / 2 + Vector((0, 0, 0.08)), tip], [0.02, 0.06, 0.005], leaf, seg=5)

    glass = Part('Glass')
    glass.box((3.62, 0.02, 1.44), GLASS, (-0.75, gy, 1.65), bevel=0)
    return [p, room, *people, fan_part('Fan', (-2.35, 0.55, 3.26), 0.33)], [glass]


# ---- Electrolyzer ----

def electrolyzer():
    p = Part('Body')
    slab(p, 7.4, 6.4, 0.3)
    # Two horizontal oxygen tanks at the back
    for x in (-1.75, 1.75):
        p.cyl((x, 2.35, 1.75), (x, -0.35, 1.75), 1.08, SHELL, seg=28, bevel=0.45)
        for y in (0.2, 1.75):
            p.cyl((x, y - 0.09, 1.75), (x, y + 0.09, 1.75), 1.1, TEAM, seg=28)
            p.box((1.7, 0.3, 0.9), DARK, (x, y, 0.65), bevel=0.06, taper=(0.8, 1))
        p.text('O2', 0.7, 0.012, TEAM, (x, -0.365, 1.78))
        p.cyl((x, 1.0, 2.8), (x, 1.0, 3.05), 0.2, METAL, seg=14, bevel=0.03)
        p.torus((x, 1.0, 3.1), (0, 0, 1), 0.2, 0.025, ORANGE, seg=16, sides=6)
    for k in range(5):
        p.cyl((-0.35, 2.3 - k * 0.0, 0.6 + k * 0.4), (0.35, 2.3, 0.6 + k * 0.4), 0.025, YELLOW, seg=6)
    for s in (-1, 1):
        p.cyl((s * 0.35, 2.3, 0.3), (s * 0.35, 2.3, 2.9), 0.03, YELLOW, seg=6)
    p.box((1.5, 2.2, 0.08), FRAME, (0, 1.1, 2.85), bevel=0.02)

    # Bubble towers at the front: water behind glass
    glass = Part('Glass')
    for x in (-1.1, 1.1):
        p.cyl((x, -1.75, 0.3), (x, -1.75, 0.75), 0.82, DARK, seg=28, bevel=0.06)
        p.cyl((x, -1.75, 0.74), (x, -1.75, 0.84), 0.74, LED, seg=28)
        p.cyl((x, -1.75, 3.3), (x, -1.75, 3.75), 0.82, SHELL, seg=28, bevel=0.08)
        p.cyl((x, -1.75, 3.42), (x, -1.75, 3.56), 0.835, TEAM, seg=28)
        p.lathe([(0.8, 3.74), (0.62, 3.98), (0.3, 4.1), (0, 4.12)], SHELL, (x, -1.75, 0), seg=28)
        p.cyl((x, -1.75, 0.82), (x, -1.75, 2.9), 0.3, WATER, seg=20)
        p.cyl((x, -1.75, 0.82), (x, -1.75, 3.3), 0.1, METAL, seg=10)
        for k in range(4):
            a = math.radians(45 + k * 90)
            c = (x + math.cos(a) * 0.78, -1.75 + math.sin(a) * 0.78)
            p.cyl((*c, 0.7), (*c, 3.35), 0.045, METAL, seg=8)
        glass.cyl((x, -1.75, 0.8), (x, -1.75, 3.32), 0.7, GLASS, seg=28, cap=False)
        # Riser pipe to the tank
        p.tube([(x, -1.75, 4.1), (x, -1.75, 4.5), (x, -1.45, 4.72), (x * 1.3, 0.4, 4.72), (x * 1.55, 0.95, 4.5), (x * 1.59, 1.0, 3.0)], 0.09, COPPER, seg=10)
        p.cyl((x, -1.75, 4.2), (x, -1.75, 4.3), 0.14, DARK, seg=12)

    # Ice hopper with screw conveyor on the right
    p.box((1.3, 1.5, 1.0), PANEL, (-2.85, -1.75, 0.85), bevel=0.08)
    verts = [(sx * h, sy * h, z) for z, h in ((1.3, 0.35), (2.2, 0.78)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    p.matrix = at(-2.85, -1.75, 0)
    p.add(verts, [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (0, 3, 2, 1), (4, 5, 6, 7)], YELLOW)
    for k in range(4):
        p.matrix = at(-2.85, -1.75, 0) @ rot(z=k * 90)
        p.box((1.66, 0.08, 0.12), DARK, (0, -0.79, 2.2), bevel=0.02)
    p.matrix = Matrix.Identity(4)
    rng = random.Random(4)
    for k in range(16):
        c = (-2.85 + rng.uniform(-0.55, 0.55), -1.75 + rng.uniform(-0.55, 0.55), 2.2 + rng.uniform(0, 0.16))
        p.box((rng.uniform(0.2, 0.36),) * 3, ICE, c, (rng.uniform(0, 90), rng.uniform(0, 90), rng.uniform(0, 90)), 0.03, segments=1)
    p.tube([(-2.4, -1.75, 0.8), (-1.95, -1.75, 0.65), (-1.6, -1.75, 0.6)], 0.2, METAL, seg=12)

    # Control cabinet on the left, pipes, drain valve
    p.box((1.0, 0.8, 1.7), SHELL, (2.95, -2.0, 1.15), bevel=0.07)
    p.box((0.74, 0.04, 0.5), DARK, (2.95, -2.42, 1.55), bevel=0.02)
    p.box((0.62, 0.02, 0.38), BRIDGE, (2.95, -2.445, 1.55), bevel=0.01)
    for k, mat in enumerate((GREEN, GREEN, LAMP)):
        p.box((0.09, 0.02, 0.09), mat, (2.75 + k * 0.2, -2.41, 1.1), bevel=0.01)
    p.box((1.02, 0.82, 0.12), TEAM, (2.95, -2.0, 1.88), bevel=0.02)
    p.tube([(2.95, -1.7, 0.5), (2.95, -0.9, 0.5), (2.2, -0.75, 0.55), (0.0, -0.75, 0.55), (-2.4, -0.75, 0.55), (-2.85, -1.0, 0.6)], 0.07, COPPER, seg=8)
    p.tube([(0, -0.75, 0.55), (0, -0.75, 1.2), (0, -0.4, 1.4)], 0.07, COPPER, seg=8)
    for x in (-1.2, 1.2):
        p.torus((x, -0.75, 0.75), (0, 0, 1), 0.13, 0.02, ORANGE, seg=14, sides=6)
        p.cyl((x, -0.75, 0.55), (x, -0.75, 0.76), 0.02, METAL, seg=6)
    p.cyl((0, 0.6, 2.88), (0, 0.6, 3.6), 0.16, DARK, seg=14)
    p.cyl((0, 0.6, 3.55), (0, 0.6, 3.7), 0.22, METAL, seg=14, bevel=0.02)
    hazard(p, (-2.1, -2.85), (2.2, -2.85), 0.18, 0.35, 16)

    pumps = []
    for i, x in enumerate((-0.28, 0.28)):
        p.cyl((x, -1.3, 0.3), (x, -1.3, 1.1), 0.19, FRAME, seg=14, bevel=0.03)
        pump = Part(f'Pump{i + 1}', (x, -1.3, 1.1))
        pump.cyl((x, -1.3, 0.7), (x, -1.3, 1.5), 0.07, METAL, seg=10)
        pump.cyl((x, -1.3, 1.45), (x, -1.3, 1.62), 0.17, TEAM, seg=14, bevel=0.03)
        pumps.append(pump)
    return [p] + pumps, [glass]


# ---- Scaffold tower, 1.6 m base, 2 m per storey ----

def scaffold():
    p = Part('Tower')
    h = 0.75
    for x in (-h, h):
        for y in (-h * 0.6, h * 0.6):
            p.cyl((x, y, 0), (x, y, 2.0), 0.04, YELLOW, seg=6)
        p.cyl((x, -h * 0.6, 1.94), (x, h * 0.6, 1.94), 0.03, YELLOW, seg=6)
        p.cyl((x, -h * 0.6, 0.1), (x, h * 0.6, 1.9), 0.02, METAL, seg=5)
    for y in (-h * 0.6, h * 0.6):
        p.cyl((-h, y, 1.94), (h, y, 1.94), 0.03, YELLOW, seg=6)
        p.cyl((-h, y, 0.95), (h, y, 0.95), 0.025, YELLOW, seg=6)
        p.cyl((-h, y, 0.1), (h, y, 1.9), 0.02, METAL, seg=5)
    for k in range(3):
        p.box((1.56, 0.27, 0.05), OLIVE, (0, -0.3 + k * 0.3, 1.97), bevel=0.01)
    return [p], []


# ---- Deposits ----

def boulder(p, center, radius, seed, dark, light, squash=0.8):
    """Angular chunk; edges on top lighter than notches."""
    import bmesh
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0)
    offset = Vector((seed * 3.7, seed * 1.9, seed * 0.7))
    for v in bm.verts:
        d = v.co.normalized()
        bump = 1 + 0.38 * noise.noise(d * 1.4 + offset) + 0.16 * noise.noise(d * 3.6 + offset)
        step = round(bump * 7) / 7
        v.co = Vector((d.x, d.y, d.z * squash)) * radius * (bump * 0.5 + step * 0.5)
    bm.verts.index_update()
    top = center[2] + radius * squash

    def color(v):
        t = max(0.0, min(1.0, (v.z - center[2] + radius * 0.4) / max(0.01, top - center[2] + radius * 0.4)))
        t = max(0.0, min(1.0, t + 0.35 * noise.noise(v * 1.6)))
        return tuple(a + (b - a) * t for a, b in zip(dark, light))

    p.add_bmesh(bm, _flat(color), matrix=at(*center) @ rot(seed * 47, seed * 31, seed * 83))


class _Rock(Mat):
    def worn(self):
        return self


def _flat(color):
    return _Rock(color, 0.22, 0.05, dust=0.45)


def crystal(p, root, axis, radius, length, low, high, smooth=0.9, glow=0.34, sides=6, tip=0.34):
    """Hexagonal crystal with a crooked tip and a bright gradient towards the top."""
    root, axis = Vector(root), Vector(axis).normalized()
    _, u, w = lib.basis_from(axis)
    rng = random.Random(int(root.x * 91 + root.y * 37 + length * 13))

    def color(v):
        t = max(0.0, min(1.0, (v - root).dot(axis) / length))
        return tuple(a + (b - a) * t ** 0.8 for a, b in zip(low, high))

    mat = _Rock(color, smooth, 0.0, glow, 0.0)
    verts = []
    radii = [radius * rng.uniform(0.85, 1.15) for _ in range(sides)]
    for t, r in ((0.0, 0.92), (1.0 - tip, 1.0)):
        for i in range(sides):
            a = i / sides * math.tau
            verts.append(root + axis * length * (t + (rng.uniform(-0.05, 0.05) if t else 0)) + (u * math.cos(a) + w * math.sin(a)) * radii[i] * r)
    lean = (u * rng.uniform(-0.4, 0.4) + w * rng.uniform(-0.4, 0.4)) * radius
    for i in range(sides):
        a = i / sides * math.tau
        verts.append(root + axis * length * 0.985 + lean + (u * math.cos(a) + w * math.sin(a)) * radius * 0.16)
    faces = []
    for ring in (0, 1):
        for i in range(sides):
            j = (i + 1) % sides
            faces.append((ring * sides + i, ring * sides + j, (ring + 1) * sides + j, (ring + 1) * sides + i))
    faces += [tuple(range(sides))[::-1], tuple(range(2 * sides, 3 * sides))]
    p.add(verts, faces, mat)


GROUPS = 6


def scatter(count, radius, seed):
    """Evenly spread points, outer ones first, so the field shrinks from the outside in."""
    rng = random.Random(seed)
    points = []
    for i in range(count):
        a = i * 2.39996 + seed
        r = radius * math.sqrt((i + 0.4) / count)
        points.append((math.cos(a) * r + rng.uniform(-0.15, 0.15), math.sin(a) * r + rng.uniform(-0.15, 0.15), r / radius))
    return points[::-1]


def deposits():
    parts = []
    rng = random.Random(11)
    # Ice: crystal needles on a snow drift
    rest = Part('IceRest')
    snow = (0.80, 0.86, 0.90)
    for k, (x, y, t) in enumerate(scatter(16, 3.3, 2)):
        boulder(rest, (x, y, -0.18), 0.75 - t * 0.25, k + 3, (0.55, 0.62, 0.68), snow, 0.5)
    parts.append(rest)
    groups = [Part(f'Ice{i + 1}') for i in range(GROUPS)]
    for k, (x, y, t) in enumerate(scatter(30, 3.0, 5)):
        size = (2.9 - 1.9 * t) * rng.uniform(0.75, 1.2)
        lean = Vector((x * 0.17 + rng.uniform(-0.15, 0.15), y * 0.17 + rng.uniform(-0.15, 0.15), 1))
        p = groups[k * GROUPS // 30]
        crystal(p, (x, y, -0.2), lean, 0.16 + size * 0.13, size, (0.07, 0.36, 0.62), (0.62, 0.90, 1.0))
        for m in range(2):
            a = rng.uniform(0, math.tau)
            root = (x + math.cos(a) * 0.35, y + math.sin(a) * 0.35, -0.12)
            crystal(p, root, (math.cos(a) * 0.6, math.sin(a) * 0.6, 1), 0.09 + size * 0.05, size * 0.42, (0.12, 0.42, 0.68), (0.68, 0.92, 1.0))
    parts += groups

    # Iron: dark chunks with rusty veins and metallic ore
    rest = Part('IronRest')
    for k, (x, y, t) in enumerate(scatter(20, 3.2, 3)):
        boulder(rest, (x, y, -0.1), 0.46 - t * 0.16, k + 20, (0.13, 0.08, 0.07), (0.36, 0.19, 0.13), 0.55)
    parts.append(rest)
    groups = [Part(f'Iron{i + 1}') for i in range(GROUPS)]
    ore = Mat((0.86, 0.42, 0.20), 0.6, 0.55, glow=0.12, dust=0.08)
    for k, (x, y, t) in enumerate(scatter(18, 2.75, 9)):
        size = (1.25 - 0.6 * t) * rng.uniform(0.85, 1.15)
        p = groups[k * GROUPS // 18]
        center = (x, y, size * 0.34)
        boulder(p, center, size, k + 40, (0.10, 0.085, 0.09), (0.40, 0.27, 0.23), 0.85)
        for m in range(9):
            a, e = rng.uniform(0, math.tau), rng.uniform(0.15, 1.3)
            d = Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e)))
            c = Vector(center) + Vector((d.x, d.y, d.z * 0.85)) * size * rng.uniform(0.96, 1.08)
            s = size * rng.uniform(0.2, 0.38)
            p.box((s, s * 0.8, s * 0.7), ore, tuple(c), (rng.uniform(0, 90), rng.uniform(0, 90), rng.uniform(0, 90)), s * 0.14, segments=1)
    parts += groups

    # Silicon: dense, violet shimmering quartz geodes on light rock
    rest = Part('SiliconRest')
    for k, (x, y, t) in enumerate(scatter(18, 3.2, 4)):
        boulder(rest, (x, y, -0.14), 0.55 - t * 0.18, k + 70, (0.30, 0.22, 0.24), (0.56, 0.45, 0.46), 0.55)
    parts.append(rest)
    groups = [Part(f'Silicon{i + 1}') for i in range(GROUPS)]
    for k, (x, y, t) in enumerate(scatter(12, 2.5, 7)):
        p = groups[k * GROUPS // 12]
        size = 1.0 - 0.45 * t
        boulder(p, (x, y, size * 0.15), size * 0.85, k + 90, (0.24, 0.17, 0.20), (0.50, 0.40, 0.43), 0.7)
        for m in range(9):
            a, e = m * 2.4 + k, 0.45 + 1.1 * (m % 4) / 4 + rng.uniform(-0.1, 0.15)
            d = Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e)))
            root = Vector((x, y, size * 0.1)) + d * size * 0.45
            crystal(p, root, d + Vector((0, 0, 0.3)), size * rng.uniform(0.11, 0.2), size * rng.uniform(1.0, 1.75), (0.24, 0.10, 0.46), (0.80, 0.62, 1.0), 0.94, 0.3, tip=0.24)
    parts += groups
    return parts, []


BUILDERS = {
    'PowerPylon': (power_pylon, 0.8), 'SolarArray': (solar_array, 0.9), 'BatteryBank': (battery_bank, 0.6), 'Depot': (depot, 1.2),
    'Habitat': (habitat, 1.3), 'Electrolyzer': (electrolyzer, 1.1), 'Scaffold': (scaffold, 0.4), 'Deposits': (deposits, 0.8),
}


def main():
    name, folder, *preview = sys.argv[sys.argv.index('--') + 1:]
    builder, reach = BUILDERS[name]
    lib.reset()
    parts, glass = builder()
    import faction_kit
    extra, extra_glass = faction_kit.make(name, parts)
    parts, glass = parts + extra, glass + extra_glass
    if name == 'Deposits':
        for kind in ('Ice', 'Iron', 'Silicon'):
            lib.ambient_occlusion([p for p in parts if p.name.startswith(kind)], reach, strength=0.9)
    else:
        # The living room only gets fine contact shadows, otherwise it would drown in its own box
        inside = [p for p in parts if p.name in INDOOR]
        lib.ambient_occlusion([p for p in parts if p.name not in INDOOR], reach, strength=0.95)
        if inside:
            lib.ambient_occlusion(inside, 0.3, strength=0.55, ground=False)
    sharp = 20 if name == 'Deposits' else 34
    objects = {p.name: lib.to_object(p, sharp_angle=sharp) for p in parts + glass}
    print('TRIANGLES', name, lib.triangle_count(parts + glass))
    lib.export_fbx(f'{folder}/{name}.fbx', list(objects.values()))
    if not preview:
        return
    for p in glass:
        objects[p.name].hide_render = True

    def show_faction(faction):
        for key, obj in objects.items():
            if key.startswith('Tharsis_'):
                obj.hide_render = faction != 'Tharsis' or key.endswith('Glass')
            elif key.startswith('Union_'):
                obj.hide_render = faction != 'Union'
    show_faction('Tharsis')
    if name == 'Deposits':
        for i, kind in enumerate(('Ice', 'Iron', 'Silicon')):
            for key, obj in objects.items():
                if key.startswith(kind):
                    obj.location.x += (i - 1) * 9
        lib.render_preview(f'{preview[0]}/{name}.png', (0, 0, 0.6), 34, yaw=25, pitch=32, size=(1300, 600), lens=60)
        return
    if name == 'SolarArray':
        for key in ('Panel', 'WingL', 'WingR'):
            lib.tilt(objects[key], (0, 0, 1.8), 30)
    bpy.context.view_layer.update()
    corners = [o.matrix_world @ Vector(c) for key, o in objects.items() if key != 'Glass' for c in o.bound_box]
    corners = [Vector((c.x, c.y, max(0.0, c.z))) for c in corners]
    low = Vector([min(c[i] for c in corners) for i in range(3)])
    high = Vector([max(c[i] for c in corners) for i in range(3)])
    middle = tuple((low + high) / 2)
    size = (high - low).length * 0.8
    lib.render_preview(f'{preview[0]}/{name}.png', middle, size * 2.9, yaw=32, pitch=24, size=(1000, 800), lens=72)
    lib.render_preview(f'{preview[0]}/{name}_back.png', middle, size * 2.9, yaw=212, pitch=34, size=(700, 560), lens=72, samples=12)
    if any(key.startswith('Union_') for key in objects):
        show_faction('Union')
        lib.render_preview(f'{preview[0]}/{name}_union.png', middle, size * 2.9, yaw=32, pitch=24, size=(1000, 800), lens=72)
    show_faction(None)
    if len(preview) > 1:
        lib.render_icon(f'{preview[1]}/{name}.png', middle, size * 2.45, yaw=32, pitch=24)


if __name__ == '__main__':
    main()
