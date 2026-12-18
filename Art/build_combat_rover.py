"""Builds the Combat Rover: blender --background --factory-startup --python build_combat_rover.py -- OUTPUT.fbx [PREVIEW [ICONS]]

Armoured hull on the Scout Rover chassis, turret with a twin autocannon.
Moving parts are separate objects with their pivot as origin; Unity animates them.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Vector

import build_rover as scout
import marslib as lib
from marslib import Mat, Part, at, rot

ARMOR = Mat((0.30, 0.31, 0.33), 0.5, 0.25, dust=0.8, wear=0.55)
SAND = Mat((0.58, 0.53, 0.44), 0.4, 0.1, dust=0.8, wear=0.5)
DARK = Mat((0.12, 0.125, 0.135), 0.45, 0.4, dust=0.7)
TEAM = scout.TEAM
FRAME = scout.FRAME
METAL = scout.METAL
RUBBER = scout.RUBBER
LAMP = scout.LAMP
TAIL = scout.TAIL
CYAN = scout.CYAN
OLIVE = scout.OLIVE
HAZARD = Mat((0.95, 0.55, 0.08), 0.45, 0.1, dust=0.6)

AXLES = {'F': -1.55, 'M': 0.0, 'B': 1.55}
TRACK = 1.22
TURRET = Vector((0, 0.15, 1.66))
BARREL_Y = -0.62
BARREL_Z = 0.3
GUN_X = 0.15


def body():
    p = Part('Body')
    # ---- Frame ----
    p.box((1.4, 4.0, 0.2), FRAME, (0, 0, 0.83), bevel=0.04)
    for s in (-1, 1):
        p.box((0.12, 4.1, 0.16), METAL, (s * 0.72, 0, 0.9), bevel=0.03)

    # ---- Armoured hull: flat, steeply sloped at the front ----
    p.prism([(-2.32, 0.92), (-2.42, 1.08), (-1.55, 1.52), (1.85, 1.62), (2.12, 1.45), (2.14, 0.92)], 1.96, ARMOR, bevel=0.06, inset=0.1, segments=3)
    p.prism([(-1.5, 1.5), (-1.1, 1.68), (1.55, 1.7), (1.8, 1.6)], 1.7, SAND, bevel=0.04, inset=0.06)
    p.prism([(-2.3, 1.02), (-2.36, 1.1), (-1.6, 1.48), (-1.56, 1.4)], 1.5, SAND, bevel=0.02)
    for s in (-1, 1):
        # Side skirts over the wheels, with team stripes and bolts
        p.box((0.07, 4.25, 0.42), ARMOR, (s * 1.18, -0.02, 1.28), (0, -s * 6, 0), 0.025, (1, 0.97))
        p.box((0.02, 3.6, 0.09), TEAM, (s * 1.215, 0.05, 1.37), (0, -s * 6, 0), 0.01)
        p.box((0.02, 0.4, 0.06), HAZARD, (s * 1.215, -1.95, 1.2), (0, -s * 6, 0), 0.008)
        p.bolts([(s * 1.22, y, 1.12) for y in (-1.8, -1.2, -0.6, 0.0, 0.6, 1.2, 1.8)], (s, 0, 0.1), 0.025, METAL)
        # Headlights in deep housings
        p.box((0.3, 0.16, 0.16), DARK, (s * 0.6, -2.27, 1.12), (-24, 0, 0), 0.03)
        p.cyl((s * 0.53, -2.33, 1.13), (s * 0.53, -2.36, 1.12), 0.05, LAMP, seg=12)
        p.cyl((s * 0.68, -2.33, 1.13), (s * 0.68, -2.36, 1.12), 0.04, LAMP, seg=12)
        p.box((0.22, 0.04, 0.07), TAIL, (s * 0.62, 2.15, 1.32), bevel=0.01)
        # Smoke launcher cups at the rear sides, stowage boxes
        p.box((0.42, 0.9, 0.3), OLIVE, (s * 0.7, 1.35, 1.82), bevel=0.04)
        for k in range(3):
            p.box((0.02, 0.88, 0.02), DARK, (s * 0.7 + s * (0.1 * k - 0.1), 1.35, 1.975), bevel=0.004)
        # Tow hooks
        p.tube([(s * 0.45, 2.15, 1.0), (s * 0.45, 2.3, 1.0), (s * 0.45, 2.3, 0.88)], 0.035, METAL, seg=8)
    # Driver vision slit with a glowing screen behind it
    p.box((0.9, 0.06, 0.1), DARK, (0, -1.72, 1.47), (-26, 0, 0), 0.02)
    p.box((0.8, 0.02, 0.05), CYAN, (0, -1.745, 1.48), (-26, 0, 0), 0.01)
    p.box((0.5, 0.02, 0.06), TEAM, (0, -2.0, 1.33), (-27, 0, 0), 0.01)
    # Engine and battery deck with louvres
    for k in range(7):
        p.box((1.0, 0.06, 0.04), DARK, (0, 0.55 + k * 0.13, 1.72), bevel=0.01)
    p.box((1.1, 1.0, 0.04), FRAME, (0, 0.95, 1.69), bevel=0.01)
    # Turret ring
    p.cyl(TURRET + Vector((0, 0, -0.06)), TURRET + Vector((0, 0, 0.02)), 0.74, DARK, seg=32, bevel=0.02)
    # Spare wheel at the rear
    p.matrix = at(0, 2.2, 1.35) @ rot(90, 0, 0)
    p.lathe([(0.3, -0.12), (0.4, -0.1), (0.42, 0), (0.4, 0.1), (0.3, 0.12), (0.28, 0)], RUBBER, seg=24, axis=(0, 0, 1))
    p.matrix = at(0, 0, 0)
    p.cyl((0, 2.16, 1.35), (0, 2.34, 1.35), 0.12, TEAM, seg=12, bevel=0.02)
    return p


def turret():
    p = Part('Turret', tuple(TURRET))
    p.matrix = at(*TURRET)
    p.prism([(-0.62, 0.0), (-0.78, 0.16), (-0.6, 0.46), (0.62, 0.5), (0.86, 0.34), (0.86, 0.0)], 1.3, ARMOR, bevel=0.05, inset=0.06, segments=3)
    p.prism([(-0.55, 0.45), (-0.45, 0.52), (0.55, 0.54), (0.62, 0.49)], 1.1, SAND, bevel=0.025)
    for s in (-1, 1):
        p.box((0.04, 0.9, 0.12), TEAM, (s * 0.665, 0.1, 0.3), bevel=0.012)
        # Nebelwurfbecher in Dreierreihe
        for k in range(3):
            p.cyl((s * 0.62, -0.25 + k * 0.14, 0.32), (s * 0.82, -0.32 + k * 0.14, 0.46), 0.05, DARK, seg=10, bevel=0.01)
            p.cyl((s * 0.81, -0.318 + k * 0.14, 0.455), (s * 0.83, -0.322 + k * 0.14, 0.468), 0.035, HAZARD, seg=10)
    # Commander hatch, sensor mast with eye, radio antenna
    p.cyl((0.3, 0.3, 0.5), (0.3, 0.3, 0.62), 0.2, ARMOR, seg=20, bevel=0.03)
    p.cyl((0.3, 0.3, 0.62), (0.3, 0.3, 0.66), 0.17, DARK, seg=20, bevel=0.01)
    p.box((0.05, 0.05, 0.3), FRAME, (-0.35, 0.35, 0.68), bevel=0.01)
    p.box((0.22, 0.16, 0.14), DARK, (-0.35, 0.33, 0.86), bevel=0.03)
    p.cyl((-0.4, 0.24, 0.87), (-0.4, 0.22, 0.87), 0.04, CYAN, seg=12)
    p.cyl((-0.29, 0.24, 0.87), (-0.29, 0.22, 0.87), 0.025, TAIL, seg=10)
    p.cyl((0.42, 0.75, 0.5), (0.42, 0.75, 0.58), 0.04, FRAME, seg=10)
    p.tube([(0.42, 0.75, 0.56), (0.42, 0.78, 1.2), (0.42, 0.82, 1.95)], [0.014, 0.011, 0.006], METAL, seg=6)
    p.sphere((0.42, 0.82, 1.96), 0.025, TAIL, 8, 6)
    # Mantlet for the guns
    p.box((0.62, 0.22, 0.36), DARK, (0, BARREL_Y + 0.02, BARREL_Z), bevel=0.05)
    return p


def gun(name, x):
    p = Part(name, tuple(TURRET + Vector((x, BARREL_Y, BARREL_Z))))
    p.matrix = at(*(TURRET + Vector((x, BARREL_Y, BARREL_Z))))
    p.cyl((0, 0.1, 0), (0, -0.32, 0), 0.085, FRAME, seg=14, bevel=0.02)
    p.cyl((0, -0.3, 0), (0, -1.55, 0), 0.05, METAL, r1=0.045, seg=12)
    for k in range(5):
        p.torus((0, -0.42 - k * 0.07, 0), (0, 1, 0), 0.058, 0.012, FRAME, seg=12, sides=5)
    p.cyl((0, -1.5, 0), (0, -1.75, 0), 0.07, FRAME, seg=12, bevel=0.015)
    for k in range(3):
        p.box((0.16, 0.025, 0.045), METAL, (0, -1.56 - k * 0.06, 0), bevel=0.004)
    # Ammunition feed
    p.tube([(-math.copysign(0.06, x), 0.05, -0.05), (-math.copysign(0.12, x), 0.18, -0.12), (-math.copysign(0.1, x), 0.3, -0.2)], 0.035, OLIVE, seg=6, squash=(1, 0.5))
    return p


def antenna():
    p = Part('Antenna', (-0.62, 1.9, 1.7))
    p.matrix = at(-0.62, 1.9, 1.7)
    p.cyl((0, 0, 0), (0, 0, 0.12), 0.045, FRAME, seg=10, bevel=0.01)
    p.tube([(0, 0, 0.1), (0, 0, 0.9), (0, 0, 2.0)], [0.015, 0.011, 0.006], METAL, seg=6)
    p.sphere((0, 0, 2.02), 0.028, TAIL, 10, 6)
    p.prism([(0.0, 1.7), (0.0, 1.92), (0.36, 1.81)], 0.012, TEAM, bevel=0)
    return p


def main():
    arguments = sys.argv[sys.argv.index('--') + 1:]
    lib.reset()
    parts = [body(), turret(), gun('GunL', GUN_X), gun('GunR', -GUN_X), antenna()]
    for axle, y in AXLES.items():
        for side_name, x in (('L', TRACK), ('R', -TRACK)):
            parts.append(scout.wheel(f'Wheel_{axle}{side_name}', x, y))
            parts.append(scout.arm(f'Arm_{axle}{side_name}', x, y))
    import upgrade_kit
    parts += upgrade_kit.vehicle(parts[0])
    lib.ambient_occlusion(parts, 0.5, strength=0.95)
    objects = [lib.to_object(p) for p in parts]
    for obj in objects:
        obj.hide_render = obj.name.startswith('Upg_')
    print('TRIANGLES', lib.triangle_count(parts))
    lib.export_fbx(arguments[0], objects)
    if len(arguments) > 1:
        lib.render_preview(arguments[1] + '/combat_front.png', (0, 0, 1.2), 12, yaw=38, pitch=24, size=(1100, 800), lens=70)
        lib.render_preview(arguments[1] + '/combat_back.png', (0, 0, 1.2), 12, yaw=215, pitch=30, size=(1100, 800), lens=70)
    if len(arguments) > 2:
        lib.render_icon(arguments[2] + '/CombatRover.png', (0, 0, 1.3), 14, yaw=38, pitch=20)


if __name__ == '__main__':
    main()
