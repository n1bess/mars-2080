"""Builds the Scout Rover: blender --background --factory-startup --python build_rover.py -- OUTPUT.fbx [PREVIEW]

Moving parts are separate objects with their pivot as origin; Unity animates them.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Matrix, Vector

import marslib as lib
from colonist_model import helmet
from marslib import Mat, Part, at, rot

HULL = Mat((0.87, 0.85, 0.81), 0.5, 0.05, dust=0.7)
HULL2 = Mat((0.68, 0.67, 0.65), 0.45, 0.1, dust=0.7)
TEAM = Mat((0.1, 0.36, 0.85), 0.5, dust=0.5, team=1.0)
FRAME = Mat((0.17, 0.175, 0.19), 0.42, 0.35, dust=0.8)
METAL = Mat((0.56, 0.57, 0.58), 0.62, 0.75, dust=0.5)
RUBBER = Mat((0.10, 0.095, 0.092), 0.18, dust=0.45, wear=0.2)
LAMP = Mat((1.0, 0.93, 0.78), 0.85, glow=3.6, dust=0.0)
TAIL = Mat((1.0, 0.13, 0.08), 0.7, glow=2.4, dust=0.0)
WARM = Mat((1.0, 0.72, 0.36), 0.7, glow=1.7, dust=0.0)
CYAN = Mat((0.25, 0.85, 1.0), 0.8, glow=2.0, dust=0.0)
GLASS = Mat((0.35, 0.62, 0.72), 0.95, 0.0, dust=0.1)
SOLAR = Mat((0.05, 0.12, 0.36), 0.8, 0.35, dust=0.3)
ORANGE = Mat((0.9, 0.42, 0.1), 0.4, dust=0.6)
OLIVE = Mat((0.36, 0.35, 0.25), 0.2, dust=0.8)
SUIT = Mat((0.87, 0.85, 0.80), 0.28, dust=0.1)
VISOR = Mat((0.98, 0.56, 0.14), 0.93, 0.85, glow=0.15, dust=0.0)

WHEEL_RADIUS = 0.6
AXLES = {'F': -1.52, 'M': 0.05, 'B': 1.52}
TRACK = 1.18


def body():
    p = Part('Body')
    # ---- Frame and hull ----
    p.box((1.35, 4.05, 0.2), FRAME, (0, 0, 0.83), bevel=0.04)
    for s in (-1, 1):
        p.box((0.12, 4.2, 0.16), METAL, (s * 0.7, 0, 0.9), bevel=0.03)
    for y in (-1.0, -0.4, 0.6, 1.1):
        p.cyl((-0.72, y, 0.8), (0.72, y, 0.8), 0.05, METAL, seg=10)
    p.box((0.8, 1.1, 0.16), FRAME, (0, 0.3, 0.7), bevel=0.05, taper=(1.15, 1.1))

    # ---- Pressurised cabin ----
    p.prism([(-1.12, 0.96), (-1.12, 1.96), (-0.95, 2.06), (1.42, 2.06), (1.82, 1.8), (1.95, 1.3), (1.95, 0.96)], 1.86, HULL, bevel=0.075, inset=0.13, segments=3)
    p.prism([(-2.12, 0.93), (-2.2, 1.1), (-2.04, 1.24), (-1.08, 1.24), (-1.08, 0.93)], 1.84, HULL, bevel=0.05, inset=0.03)
    p.prism([(-2.16, 1.06), (-2.09, 1.15), (-2.02, 1.15), (-2.1, 1.02)], 1.2, TEAM, bevel=0.01)

    for s in (-1, 1):
        # Team stripe, window band, door
        p.box((0.035, 2.72, 0.14), TEAM, (s * 0.925, 0.42, 1.18), bevel=0.012)
        p.box((0.05, 0.68, 0.72), HULL2, (s * 0.895, -0.62, 1.52), (0, -s * 7.4, 0), 0.03)
        p.box((0.03, 0.4, 0.24), WARM, (s * 0.895, -0.62, 1.66), (0, -s * 7.4, 0), 0.02)
        p.torus((s * 0.905, -0.62, 1.66), (s * 1, 0, 0.13), 1.0, 0.018, FRAME, seg=20, sides=6, squash=(0.22, 0.14))
        p.tube([(s * 0.93, -0.40, 1.44), (s * 0.975, -0.40, 1.43), (s * 0.975, -0.40, 1.33), (s * 0.94, -0.40, 1.32)], 0.014, METAL, seg=6)
        for y in (0.28, 0.82):
            p.cyl((s * 0.855, y, 1.66), (s * 0.915, y, 1.65), 0.155, FRAME, seg=18, bevel=0.02)
            p.cyl((s * 0.9, y, 1.651), (s * 0.922, y, 1.649), 0.115, WARM, seg=18, bevel=0.008)
            p.bolts([(s * 0.914, y + math.cos(a) * 0.137, 1.65 + math.sin(a) * 0.137) for a in [i * math.tau / 8 for i in range(8)]], (s, 0, 0.1), 0.009, METAL)
        # Vents, hatches, rivets
        for k in range(5):
            p.box((0.03, 0.26, 0.022), FRAME, (s * 0.885, 1.38, 1.48 + k * 0.05), (s * 0, -s * 7.4, 0), 0.006)
        p.bolts([(s * 0.932, -0.9 + i * 0.28, 1.04) for i in range(11)], (s, 0, 0), 0.013, METAL)
        # Step
        p.box((0.2, 0.46, 0.035), METAL, (s * 1.0, -0.72, 0.8), bevel=0.01)
        for y in (-0.92, -0.52):
            p.tube([(s * 0.75, y, 0.9), (s * 1.02, y, 0.9), (s * 1.05, y, 0.81)], 0.018, METAL, seg=6)

        # Mudguards over the wheels
        for y in AXLES.values():
            arc = []
            for k in range(11):
                a = math.radians(18 + k * 14.4)
                arc.append((s * TRACK, y + math.cos(a) * 0.76, WHEEL_RADIUS + 0.06 + math.sin(a) * 0.74))
            p.tube(arc, 0.27, TEAM if y == AXLES['F'] else HULL2, seg=8, squash=(1.0, 0.14), up=(1, 0, 0))
            p.box((0.3, 0.1, 0.08), FRAME, (s * 0.92, y, 1.27), bevel=0.02)

    p.text('SCOUT 03', 0.2, 0.004, TEAM, (-0.3, 1.892, 1.58), (75.4, 0, 180))

    # ---- Cockpit: driver, dashboard, pillars ----
    p.box((1.6, 0.9, 0.05), FRAME, (0, -1.5, 1.24), bevel=0.01)
    p.box((1.5, 0.16, 0.2), FRAME, (0, -1.86, 1.3), (-25, 0, 0), 0.03)
    for x, mat in ((-0.45, CYAN), (-0.2, WARM), (0.05, CYAN), (0.42, CYAN)):
        p.box((0.2, 0.01, 0.09), mat, (x, -1.79, 1.37), (-28, 0, 0), 0.004)
    for s in (-1, 1):
        x = s * 0.4
        p.box((0.46, 0.14, 0.6), OLIVE, (x, -1.2, 1.5), (-8, 0, 0), 0.05)
        # Occupants in the same suit as the Colonist
        p.sphere((x, -1.34, 1.42), (0.2, 0.145, 0.23), SUIT, 18, 10)
        p.box((0.22, 0.04, 0.17), SUIT, (x, -1.475, 1.45), (8, 0, 0), 0.02)
        p.box((0.02, 0.012, 0.12), CYAN, (x, -1.5, 1.45), (8, 0, 0), 0.004)
        p.cyl((x, -1.34, 1.56), (x, -1.35, 1.68), 0.1, RUBBER, seg=16)
        p.matrix = at(x, -1.35, 1.75) @ Matrix.Scale(1.15, 4)
        helmet(p, Vector((0, 0, 0)), {})
        p.matrix = Matrix.Identity(4)
        for arm in (-1, 1):
            p.sphere((x + arm * 0.2, -1.34, 1.55), (0.085, 0.09, 0.08), TEAM, 14, 8)
            p.tube([(x + arm * 0.2, -1.36, 1.52), (x + arm * 0.24, -1.52, 1.4), (x + arm * 0.11, -1.7, 1.42)], [0.06, 0.052, 0.042], [SUIT, RUBBER, RUBBER], seg=10)
    p.torus((-0.4, -1.71, 1.42), (0, 0.8, 0.6), 0.12, 0.016, RUBBER, seg=16, sides=6)
    for s in (-1, 1):
        p.tube([(s * 0.905, -2.03, 1.22), (s * 0.84, -1.47, 1.95), (s * 0.82, -1.08, 2.02)], 0.04, HULL, seg=8)
        p.tube([(s * 0.9, -1.1, 1.22), (s * 0.83, -1.1, 1.99)], 0.045, HULL, seg=8)
    p.tube([(-0.84, -1.47, 1.95), (0.84, -1.47, 1.95)], 0.04, HULL, seg=8)
    p.tube([(0, -2.05, 1.23), (0, -1.48, 1.96), (0, -1.08, 2.03)], 0.028, HULL, seg=8)

    # ---- Front: Rammbuegel, Winde, Scheinwerfer ----
    p.tube([(-0.78, -2.18, 0.9), (-0.8, -2.4, 0.92), (-0.8, -2.42, 1.1), (-0.5, -2.44, 1.2), (0.5, -2.44, 1.2), (0.8, -2.42, 1.1), (0.8, -2.4, 0.92), (0.78, -2.18, 0.9)], 0.04, FRAME, seg=8)
    p.tube([(-0.8, -2.42, 0.98), (0.8, -2.42, 0.98)], 0.035, FRAME, seg=8)
    for x in (-0.3, 0.3):
        p.tube([(x, -2.42, 0.98), (x, -2.44, 1.2)], 0.03, FRAME, seg=8)
    p.cyl((-0.2, -2.26, 0.93), (0.2, -2.26, 0.93), 0.085, METAL, seg=14, bevel=0.02)
    for s in (-1, 1):
        p.cyl((s * 0.62, -2.1, 1.09), (s * 0.62, -2.25, 1.09), 0.125, FRAME, seg=18, bevel=0.025)
        p.cyl((s * 0.62, -2.24, 1.09), (s * 0.62, -2.262, 1.09), 0.095, LAMP, seg=18)
        p.box((0.16, 0.04, 0.05), Mat((1, 0.5, 0.1), 0.7, glow=1.4, dust=0), (s * 0.86, -2.13, 1.14), bevel=0.01)

    # ---- Roof: light bar, solar panel, luggage ----
    p.box((1.3, 0.1, 0.08), FRAME, (0, -1.06, 2.1), bevel=0.02)
    for i in range(4):
        x = -0.48 + i * 0.32
        p.cyl((x, -1.06, 2.17), (x, -1.15, 2.165), 0.07, FRAME, seg=14, bevel=0.015)
        p.cyl((x, -1.145, 2.165), (x, -1.16, 2.165), 0.054, LAMP, seg=14)
    p.box((1.3, 1.0, 0.05), FRAME, (0, 0.82, 2.11), bevel=0.015)
    for i in range(3):
        for k in range(2):
            p.box((0.39, 0.45, 0.03), SOLAR, (-0.42 + i * 0.42, 0.58 + k * 0.48, 2.14), bevel=0.008)
            p.box((0.36, 0.012, 0.004), METAL, (-0.42 + i * 0.42, 0.58 + k * 0.48, 2.158), bevel=0)
    for s in (-1, 1):
        p.tube([(s * 0.76, 0.2, 2.07), (s * 0.78, 0.2, 2.2), (s * 0.78, 1.42, 2.2), (s * 0.76, 1.42, 2.06)], 0.022, METAL, seg=6)

    # ---- Rear: crates, canisters, tail lights, ladder ----
    p.box((1.3, 0.34, 0.06), METAL, (0, 2.1, 0.98), bevel=0.015)
    p.box((0.5, 0.28, 0.32), OLIVE, (-0.36, 2.1, 1.18), bevel=0.03)
    p.box((0.53, 0.05, 0.36), FRAME, (-0.36, 2.1, 1.18), bevel=0.01)
    for i in range(2):
        p.box((0.14, 0.25, 0.36), ORANGE, (0.12 + i * 0.18, 2.1, 1.2), bevel=0.03)
        p.cyl((0.12 + i * 0.18, 2.04, 1.37), (0.12 + i * 0.18, 2.02, 1.43), 0.03, FRAME, seg=8)
    for s in (-1, 1):
        p.box((0.16, 0.05, 0.1), FRAME, (s * 0.78, 1.97, 1.14), bevel=0.015)
        p.box((0.12, 0.03, 0.06), TAIL, (s * 0.78, 2.0, 1.14), bevel=0.008)
    for s in (-1, 1):
        p.tube([(0.55 + s * 0.14, 2.0, 1.36), (0.55 + s * 0.14, 1.9, 1.78), (0.55 + s * 0.14, 1.55, 2.1)], 0.018, METAL, seg=6)
    for k in range(4):
        z = 1.45 + k * 0.14
        p.cyl((0.41, 1.99 - k * 0.04, z), (0.69, 1.99 - k * 0.04, z), 0.014, METAL, seg=6)
    return p


def glass():
    p = Part('Glass')
    p.prism([(-2.0, 1.25), (-1.46, 1.93), (-1.1, 2.0), (-1.1, 1.25)], 1.74, GLASS, bevel=0.03, inset=0.08)
    return p


def wheel(name, x, y):
    """Wire mesh tyre with coarse lugs, spokes and hub cap."""
    p = Part(name, (x, y, WHEEL_RADIUS))
    p.dust_height = None
    s = 1 if x > 0 else -1
    c = Vector((x, y, WHEEL_RADIUS))
    r = WHEEL_RADIUS - 0.035
    p.lathe([(r * 0.66, -0.2), (r * 0.9, -0.215), (r * 0.985, -0.16), (r, 0), (r * 0.985, 0.16), (r * 0.9, 0.215), (r * 0.66, 0.2), (r * 0.62, 0.12), (r * 0.62, -0.12), (r * 0.66, -0.2)],
            RUBBER, c, seg=32, axis=(1, 0, 0))
    for i in range(20):
        a = i / 20 * 360
        for half in (-1, 1):
            p.matrix = at(*c) @ rot(a + half * 4.5, 0, 0)
            p.box((0.2, 0.085, 0.06), RUBBER, (half * 0.105, 0, r + 0.012), (0, 0, half * 24), 0.014, segments=1)
    p.matrix = at(*c)
    p.torus((s * 0.155, 0, 0), (1, 0, 0), r * 0.64, 0.03, METAL, seg=28, sides=8)
    for i in range(6):
        a = i / 6 * math.tau
        rim = Vector((s * 0.13, math.cos(a) * r * 0.62, math.sin(a) * r * 0.62))
        p.tube([(s * 0.16, math.cos(a) * 0.1, math.sin(a) * 0.1), (s * 0.19, math.cos(a + 0.12) * 0.24, math.sin(a + 0.12) * 0.24), rim], [0.042, 0.032, 0.036], METAL, seg=6)
    p.cyl((-s * 0.16, 0, 0), (s * 0.2, 0, 0), 0.115, FRAME, seg=16, bevel=0.02)
    p.cyl((s * 0.18, 0, 0), (s * 0.235, 0, 0), 0.08, TEAM, seg=12, bevel=0.018)
    p.bolts([(s * 0.2, math.cos(i / 6 * math.tau + 0.5) * 0.098, math.sin(i / 6 * math.tau + 0.5) * 0.098) for i in range(6)], (s, 0, 0), 0.013, METAL)
    return p


def arm(name, x, y):
    """Control arm with spring; turns in Unity around the rover's long axis."""
    s = 1 if x > 0 else -1
    p = Part(name, (s * 0.68, y, 0.86))
    hub = (x - s * 0.2, y, WHEEL_RADIUS)
    for d in (-0.14, 0.14):
        p.tube([(s * 0.68, y + d, 0.84), (s * 0.84, y + d * 0.7, 0.74), hub], [0.042, 0.04, 0.05], FRAME, seg=8)
    p.cyl((hub[0] - s * 0.04, y, WHEEL_RADIUS), (hub[0] + s * 0.08, y, WHEEL_RADIUS), 0.1, METAL, seg=12, bevel=0.02)
    top, low = Vector((s * 0.74, y, 1.06)), Vector((s * 0.93, y, 0.7))
    p.cyl(top, low, 0.022, METAL, seg=8)
    axis, u, w = lib.basis_from(low - top)
    length = (low - top).length
    p.tube([top + axis * (length * i / 40) + (u * math.cos(i * 0.95) + w * math.sin(i * 0.95)) * 0.055 for i in range(41)], 0.013, TEAM, seg=5)
    return p


def turret():
    p = Part('Turret', (0, -0.42, 2.06))
    p.matrix = at(0, -0.42, 2.06)
    p.lathe([(0.42, 0), (0.42, 0.06), (0.36, 0.09), (0.34, 0.15), (0, 0.15)], FRAME, seg=24)
    p.prism([(-0.4, 0.17), (-0.45, 0.28), (-0.28, 0.47), (0.22, 0.5), (0.42, 0.4), (0.42, 0.17)], 0.56, HULL, bevel=0.035, inset=0.05)
    p.prism([(-0.2, 0.16), (-0.1, 0.515), (0.12, 0.52), (0.12, 0.16)], 0.6, TEAM, bevel=0.02, inset=0.05)
    p.box((0.2, 0.36, 0.2), FRAME, (0.38, 0.02, 0.31), bevel=0.03)
    p.cyl((0.38, -0.16, 0.34), (0.38, -0.19, 0.34), 0.06, CYAN, seg=14)
    p.cyl((0.38, -0.175, 0.25), (0.38, -0.19, 0.25), 0.026, TAIL, seg=10)
    p.box((0.18, 0.4, 0.24), OLIVE, (-0.37, 0.1, 0.3), bevel=0.025)
    p.tube([(-0.36, -0.08, 0.38), (-0.3, -0.28, 0.42), (-0.12, -0.36, 0.36)], 0.035, METAL, seg=6, squash=(1, 0.45))
    p.cyl((0.14, 0.26, 0.47), (0.14, 0.26, 0.53), 0.1, HULL2, seg=14, bevel=0.015)
    return p


def barrel():
    p = Part('Barrel', (0, -0.42, 2.38))
    p.matrix = at(0, -0.42, 2.38)
    p.cyl((0, -0.3, 0), (0, -0.62, 0), 0.085, FRAME, seg=14, bevel=0.02)
    p.cyl((0, -0.6, 0), (0, -1.42, 0), 0.046, METAL, r1=0.042, seg=12)
    p.cyl((0, -1.36, 0), (0, -1.62, 0), 0.066, FRAME, seg=12, bevel=0.014)
    for k in range(3):
        p.box((0.15, 0.026, 0.04), METAL, (0, -1.42 - k * 0.06, 0), bevel=0.004)
    for k in range(4):
        p.torus((0, -0.72 - k * 0.09, 0), (0, 1, 0), 0.05, 0.011, FRAME, seg=12, sides=5)
    return p


def antenna():
    p = Part('Antenna', (-0.72, 1.5, 2.05))
    p.matrix = at(-0.72, 1.5, 2.05)
    p.cyl((0, 0, 0), (0, 0, 0.14), 0.045, FRAME, seg=10, bevel=0.01)
    p.tube([(0, 0, 0.12), (0, 0, 0.8), (0, 0, 1.75)], [0.015, 0.012, 0.007], METAL, seg=6)
    p.sphere((0, 0, 1.77), 0.028, TAIL, 10, 6)
    # Wimpel in Teamfarbe
    p.prism([(0.0, 1.46), (0.0, 1.68), (0.36, 1.57)], 0.012, TEAM, bevel=0)
    return p


def dish():
    p = Part('Dish', (0.62, 1.52, 2.06))
    p.matrix = at(0.62, 1.52, 2.06)
    p.cyl((0, 0, 0), (0, 0, 0.26), 0.035, METAL, seg=8)
    p.box((0.12, 0.1, 0.1), FRAME, (0, 0, 0.27), bevel=0.02)
    p.lathe([(0.0, 0.0), (0.1, 0.012), (0.2, 0.05), (0.27, 0.11), (0.262, 0.12), (0.19, 0.066), (0.09, 0.028), (0.0, 0.016)], HULL, (0, -0.04, 0.34), seg=20, axis=(0, -0.8, 0.6))
    p.cyl((0, -0.05, 0.35), (0, -0.19, 0.455), 0.01, METAL, seg=6)
    p.sphere((0, -0.2, 0.46), 0.022, TEAM, 8, 6)
    return p


def main():
    arguments = sys.argv[sys.argv.index('--') + 1:]
    lib.reset()
    parts = [body(), glass(), turret(), barrel(), antenna(), dish()]
    for axle, y in AXLES.items():
        for side_name, x in (('L', TRACK), ('R', -TRACK)):
            parts.append(wheel(f'Wheel_{axle}{side_name}', x, y))
            parts.append(arm(f'Arm_{axle}{side_name}', x, y))
    import upgrade_kit
    parts += upgrade_kit.vehicle(parts[0])
    lib.ambient_occlusion([p for p in parts if p.name != 'Glass'], 0.5, strength=0.95)
    objects = [lib.to_object(p) for p in parts]
    for obj in objects:
        obj.hide_render = obj.name.startswith('Upg_')
    print('TRIANGLES', lib.triangle_count(parts), {p.name: lib.triangle_count([p]) for p in parts if p.name in ('Body', 'Wheel_FL')})
    lib.export_fbx(arguments[0], objects)

    if len(arguments) > 1:
        for obj in objects:
            if obj.name == 'Glass':
                obj.hide_render = True
        if len(arguments) > 2:
            lib.render_icon(arguments[2] + '/ScoutRover.png', (0, 0, 1.25), 14, yaw=38, pitch=20)
            return
        lib.render_preview(arguments[1] + '/rover_front.png', (0, 0, 1.1), 11.5, yaw=38, pitch=24, size=(1100, 800), lens=70)
        lib.render_preview(arguments[1] + '/rover_back.png', (0, 0, 1.1), 11.5, yaw=215, pitch=32, size=(1100, 800), lens=70)


if __name__ == '__main__':
    main()
