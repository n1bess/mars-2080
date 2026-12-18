"""Builds the Construction Rover: blender --background --factory-startup --python build_construction_rover.py -- OUTPUT.fbx [PREVIEW [ICONS]]

Chassis with the same wheels as the Scout Rover. The crane has the joints Slew (turn), Boom (lift), Hook (rope).
At rest the boom lies forward over the cab.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Vector

import marslib as lib
from build_command_center import DARK, FRAME, LAMP, METAL, ORANGE, PANEL, RED, SHELL, TEAM, WINDOW, YELLOW, lattice
from build_rover import TRACK, WHEEL_RADIUS, arm, wheel
from marslib import Part

AXLES = {'F': -1.75, 'M': 0.35, 'B': 1.75}


def body():
    p = Part('Body')
    # Frame and flatbed
    p.box((1.35, 4.7, 0.22), FRAME, (0, 0, 0.85), bevel=0.04)
    for s in (-1, 1):
        p.box((0.14, 4.9, 0.18), METAL, (s * 0.7, 0, 0.92), bevel=0.03)
    p.box((1.95, 3.1, 0.12), DARK, (0, 0.85, 1.1), bevel=0.03)
    for s in (-1, 1):
        p.box((0.06, 3.1, 0.2), TEAM, (s * 0.98, 0.85, 1.12), bevel=0.02)
        for k in range(8):
            p.box((0.02, 0.19, 0.08), (YELLOW, DARK)[k % 2], (s * 1.015, -0.5 + k * 0.386, 1.12), (0, 0, 0), 0.0)

    # Cab at the front with a large windscreen
    p.prism([(-1.15, 0.95), (-1.15, 2.2), (-1.3, 2.32), (-2.05, 2.32), (-2.35, 1.6), (-2.4, 0.95)], 1.8, SHELL, bevel=0.08, inset=0.1, segments=3)
    p.box((1.4, 0.06, 0.62), DARK, (0, -2.24, 1.9), (-23, 0, 0), 0.04)
    p.box((1.28, 0.04, 0.5), WINDOW, (0, -2.265, 1.9), (-23, 0, 0), 0.03)
    p.box((0.05, 0.05, 0.56), DARK, (0, -2.285, 1.9), (-23, 0, 0), 0.01)
    # Driver as a silhouette against the warm light
    for x in (-0.34, 0.34):
        p.sphere((x, -2.272, 1.93), (0.095, 0.03, 0.11), DARK, 14, 8)
        p.box((0.34, 0.03, 0.16), DARK, (x, -2.352, 1.745), (-23, 0, 0), 0.05)
    p.torus((-0.34, -2.39, 1.70), (0, -0.92, 0.39), 0.1, 0.014, METAL, seg=16, sides=6)
    for s in (-1, 1):
        p.box((0.04, 0.62, 0.5), DARK, (s * 0.885, -1.7, 1.88), (0, -s * 4, 0), 0.03)
        p.box((0.03, 0.52, 0.4), WINDOW, (s * 0.905, -1.7, 1.88), (0, -s * 4, 0), 0.02)
        p.box((0.035, 1.1, 0.15), TEAM, (s * 0.915, -1.75, 1.42), bevel=0.012)
        p.tube([(s * 0.92, -1.3, 1.5), (s * 0.97, -1.3, 1.5), (s * 0.97, -1.3, 1.75), (s * 0.92, -1.3, 1.75)], 0.015, METAL, seg=6)
        p.box((0.2, 0.46, 0.035), METAL, (s * 1.0, -1.2, 0.82), bevel=0.01)
        # Side mirrors
        p.tube([(s * 0.86, -2.05, 2.05), (s * 1.12, -2.12, 2.05)], 0.018, DARK, seg=6)
        p.box((0.06, 0.05, 0.24), DARK, (s * 1.13, -2.12, 2.0), bevel=0.02)
        # Headlights, indicators, tail lights
        p.cyl((s * 0.6, -2.36, 1.18), (s * 0.6, -2.48, 1.18), 0.14, FRAME, seg=18, bevel=0.025)
        p.cyl((s * 0.6, -2.47, 1.18), (s * 0.6, -2.492, 1.18), 0.105, LAMP, seg=18)
        p.box((0.14, 0.04, 0.07), RED, (s * 0.82, 2.46, 0.98), bevel=0.01)
        # Mudguards
        for y in AXLES.values():
            arc = [(s * TRACK, y + math.cos(math.radians(18 + k * 14.4)) * 0.76, WHEEL_RADIUS + 0.06 + math.sin(math.radians(18 + k * 14.4)) * 0.74) for k in range(11)]
            p.tube(arc, 0.27, YELLOW if y == AXLES['F'] else SHELL, seg=8, squash=(1.0, 0.14), up=(1, 0, 0))
    p.box((1.9, 0.18, 0.28), YELLOW, (0, -2.5, 0.82), bevel=0.05)
    for k in range(5):
        p.box((0.16, 0.02, 0.27), DARK, (-0.72 + k * 0.36, -2.592, 0.82), (0, 25, 0), 0.0)
    for k in range(3):
        x = -0.42 + k * 0.42
        p.box((0.2, 0.1, 0.12), DARK, (x, -2.0, 2.38), bevel=0.02)
        p.box((0.15, 0.02, 0.08), LAMP, (x, -2.06, 2.38), bevel=0.01)

    # Load: walls, girders and tool box
    for k in range(3):
        p.box((0.7, 1.15, 0.09), (PANEL, SHELL, PANEL)[k], (0.52, 1.72, 1.22 + k * 0.11), bevel=0.02)
    for y in (1.35, 2.1):
        p.box((0.74, 0.06, 0.36), ORANGE, (0.52, y, 1.32), bevel=0.01)
    for k in range(4):
        p.cyl((-0.82 + k * 0.12, 1.1, 1.23), (-0.82 + k * 0.12, 2.35, 1.23), 0.05, METAL, seg=8)
    for k in range(3):
        p.cyl((-0.76 + k * 0.12, 1.1, 1.33), (-0.76 + k * 0.12, 2.35, 1.33), 0.05, METAL, seg=8)
    p.box((0.5, 0.34, 0.34), TEAM, (-0.62, -0.72, 1.34), bevel=0.03)
    p.box((0.52, 0.36, 0.05), DARK, (-0.62, -0.72, 1.46), bevel=0.01)
    for x in (0.42, 0.68):
        p.cyl((x, -0.75, 1.16), (x, -0.75, 1.75), 0.11, ORANGE if x < 0.5 else TEAM, seg=14, bevel=0.03)
        p.cyl((x, -0.75, 1.75), (x, -0.75, 1.82), 0.04, METAL, seg=8)

    # Slewing ring
    p.cyl((0, 0.35, 1.12), (0, 0.35, 1.3), 0.52, DARK, seg=28, bevel=0.03)
    p.bolts([(math.cos(a) * 0.47, 0.35 + math.sin(a) * 0.47, 1.3) for a in [i * math.tau / 12 for i in range(12)]], (0, 0, 1), 0.022, METAL)
    # The beacon sits on the roof and turns as a separate part
    p.cyl((0.6, -1.55, 2.3), (0.6, -1.55, 2.37), 0.1, DARK, seg=14)
    return p


def crane():
    pivot = Vector((0, 0.35, 1.3))
    slew = Part('Slew', tuple(pivot))
    slew.cyl(pivot, pivot + Vector((0, 0, 0.14)), 0.46, YELLOW, seg=24, bevel=0.03)
    for s in (-1, 1):
        slew.box((0.1, 0.62, 0.95), YELLOW, pivot + Vector((s * 0.24, 0.1, 0.6)), bevel=0.04, taper=(1, 0.6))
    slew.box((0.66, 0.5, 0.42), DARK, pivot + Vector((0, 0.5, 0.38)), bevel=0.06)
    slew.box((0.5, 0.03, 0.2), TEAM, pivot + Vector((0, 0.76, 0.4)), bevel=0.01)
    slew.cyl(pivot + Vector((-0.2, 0.42, 0.75)), pivot + Vector((0.2, 0.42, 0.75)), 0.15, METAL, seg=16, bevel=0.02)

    root = pivot + Vector((0, 0.1, 1.0))
    tip = root + Vector((0, -3.55, 0.28))
    boom = Part('Boom', tuple(root))
    boom.cyl(root + Vector((-0.32, 0, 0)), root + Vector((0.32, 0, 0)), 0.09, METAL, seg=14, bevel=0.02)
    lattice(boom, root + Vector((0, 0.1, 0)), tip, 0.15, 9, YELLOW)
    boom.box((0.34, 0.5, 0.32), TEAM, root.lerp(tip, 0.16), (-4.5, 0, 0), 0.03)
    boom.box((0.3, 0.26, 0.3), DARK, tip, bevel=0.04)
    boom.cyl(tip + Vector((-0.08, -0.08, -0.02)), tip + Vector((0.08, -0.08, -0.02)), 0.14, METAL, seg=16, bevel=0.02)
    boom.sphere(tip + Vector((0, 0, 0.2)), 0.05, RED, 10, 6)
    boom.cyl(root + Vector((0, 0.3, -0.2)), tip + Vector((0, 0, 0.14)), 0.012, METAL, seg=5)

    top = tip + Vector((0, -0.2, 0))
    cable = Part('Cable', tuple(top))
    hook = Part('Hook', tuple(top))
    for x in (-0.06, 0.06):
        cable.cyl(top + Vector((x, 0, 0)), top + Vector((x, 0, -0.75)), 0.01, METAL, seg=5)
    hook.box((0.24, 0.16, 0.24), YELLOW, top + Vector((0, 0, -0.85)), bevel=0.04)
    hook.tube([top + Vector(v) for v in ((0, 0, -0.96), (0, 0, -1.08), (0.08, 0, -1.15), (0.13, 0, -1.07))], 0.026, METAL, seg=6)
    load = Part('Load', tuple(top + Vector((0, 0, -1.1))))
    for s in (-1, 1):
        load.cyl(top + Vector((0, 0, -1.12)), top + Vector((s * 0.5, 0, -1.6)), 0.009, METAL, seg=5)
    load.box((1.2, 0.5, 0.1), PANEL, top + Vector((0, 0, -1.65)), bevel=0.02)
    load.box((1.22, 0.1, 0.11), TEAM, top + Vector((0, 0, -1.65)), bevel=0.01)
    return [slew, boom, cable, hook, load]


def beacon():
    c = Vector((0.6, -1.55, 2.37))
    p = Part('Beacon', tuple(c))
    p.cyl(c, c + Vector((0, 0, 0.14)), 0.075, lib.Mat((1.0, 0.55, 0.08), 0.8, glow=2.2, dust=0), seg=14, bevel=0.03)
    return p


def outriggers():
    """Four outriggers that extend while working."""
    parts = []
    for name, x, y in (('Leg_FL', 1, -0.7), ('Leg_FR', -1, -0.7), ('Leg_BL', 1, 2.5), ('Leg_BR', -1, 2.5)):
        c = (x * 0.86, y, 0.95)
        p = Part(name, c)
        p.box((0.5, 0.14, 0.14), YELLOW, (x * 0.86, y, 0.95), bevel=0.02)
        p.box((0.12, 0.16, 0.3), DARK, (x * 1.1, y, 0.9), bevel=0.02)
        p.cyl((x * 1.1, y, 0.8), (x * 1.1, y, 0.62), 0.04, METAL, seg=10)
        p.cyl((x * 1.1, y, 0.62), (x * 1.1, y, 0.56), 0.16, DARK, seg=14, bevel=0.015)
        parts.append(p)
    return parts


def main():
    arguments = sys.argv[sys.argv.index('--') + 1:]
    lib.reset()
    parts = [body()] + crane() + [beacon()] + outriggers()
    for axle, y in AXLES.items():
        for side, s in (('L', 1), ('R', -1)):
            parts.append(wheel(f'Wheel_{axle}{side}', s * TRACK, y))
            parts.append(arm(f'Arm_{axle}{side}', s * TRACK, y))
    lib.ambient_occlusion(parts, 0.5, strength=0.95)
    objects = {p.name: lib.to_object(p) for p in parts}
    print('TRIANGLES ConstructionRover', lib.triangle_count(parts))
    lib.export_fbx(arguments[0], list(objects.values()))
    if len(arguments) > 1:
        lib.render_preview(arguments[1] + '/ConstructionRover.png', (0, -0.2, 1.4), 15, yaw=32, pitch=18, size=(1100, 800), lens=72)
        lib.render_preview(arguments[1] + '/ConstructionRover_back.png', (0, -0.2, 1.4), 15, yaw=205, pitch=26, size=(800, 600), lens=72, samples=12)
    if len(arguments) > 2:
        lib.render_icon(arguments[2] + '/ConstructionRover.png', (0, -0.2, 1.4), 14.5, yaw=32, pitch=18)


if __name__ == '__main__':
    main()
