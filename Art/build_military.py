"""Builds the military buildings: blender --background --factory-startup --python build_military.py -- NAME OUTPUT_FOLDER [PREVIEW [ICONS]]

NAME: Barracks, VehicleFactory, Wall, Gate, GunTurret
The front is -Y. Moving parts are separate objects with their pivot as origin.
"""
import math
import os
import sys

import bmesh

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Vector

import build_economy as eco
import marslib as lib
from build_command_center import (BRIDGE, CONCRETE, DARK, FRAME, LAMP, LED, METAL, OLIVE, ORANGE, PANEL, RED, ROOF, SHELL, TEAM,
                                  WINDOW, YELLOW, lattice)
from marslib import Mat, Part, at, rot

MIL = Mat((0.66, 0.62, 0.54), 0.4, 0.08, dust=0.75, wear=0.45)
MIL2 = Mat((0.52, 0.49, 0.43), 0.38, 0.1, dust=0.8, wear=0.5)
ARMOR = Mat((0.30, 0.31, 0.33), 0.5, 0.25, dust=0.8, wear=0.55)
REGOLITH = Mat((0.58, 0.40, 0.29), 0.12, dust=0.9, wear=0.3)
REGOLITH2 = Mat((0.47, 0.32, 0.23), 0.12, dust=0.9, wear=0.3)
SANDBAG = Mat((0.62, 0.55, 0.42), 0.1, dust=0.9)
INSIDE = Mat((0.05, 0.05, 0.06), 0.2, dust=0.0)
HAZARD = (YELLOW, DARK)


def sandbags(p, a, b, rows=2):
    """Row of regolith sacks from a to b."""
    a, b = Vector((*a, 0)), Vector((*b, 0))
    count = max(1, round((b - a).length / 0.62))
    angle = math.degrees(math.atan2((b - a).y, (b - a).x))
    for row in range(rows):
        for i in range(count - (row % 2)):
            t = (i + 0.5 + (row % 2) * 0.5) / count
            c = a.lerp(b, t)
            p.box((0.6, 0.36, 0.22), SANDBAG, (c.x, c.y, 0.38 + row * 0.2), (0, 0, angle + (i * 37 % 7 - 3)), 0.09, (0.9, 0.85), segments=2)


def lamp_post(p, x, y, height, toward):
    p.cyl((x, y, 0.3), (x, y, height + 0.1), 0.06, FRAME, seg=8)
    d = Vector((*toward, 0)).normalized()
    head = Vector((x, y, height)) + d * 0.32
    p.cyl((x, y, height + 0.05), head + Vector((0, 0, 0.08)), 0.03, FRAME, seg=6)
    p.cyl(head + Vector((0, 0, 0.1)) - d * 0.08, head - Vector((0, 0, 0.06)) + d * 0.08, 0.13, DARK, seg=12, bevel=0.02)
    p.cyl(head - Vector((0, 0, 0.06)) + d * 0.08, head - Vector((0, 0, 0.075)) + d * 0.1, 0.1, LAMP, seg=12)


def banner(part, length, height, mat):
    """Waving flag as a closed, wavy plate; hangs from the pivot towards -X."""
    bm = bmesh.new()
    nx, nz, t = 10, 4, 0.012
    layers = []
    for side in (-1, 1):
        grid = []
        for i in range(nx + 1):
            u = i / nx
            column = []
            for k in range(nz + 1):
                v = k / nz
                wave = math.sin(u * 5.2 + v * 0.8) * 0.09 * u + math.sin(u * 11 + 1) * 0.02 * u
                column.append(bm.verts.new((-u * length, wave + side * t, -v * height - u * 0.08)))
            grid.append(column)
        layers.append(grid)
    for g, flip in ((layers[0], False), (layers[1], True)):
        for i in range(nx):
            for k in range(nz):
                quad = [g[i][k], g[i + 1][k], g[i + 1][k + 1], g[i][k + 1]]
                bm.faces.new(quad[::-1] if flip else quad)
    a, b = layers
    for i in range(nx):
        bm.faces.new((a[i][0], a[i + 1][0], b[i + 1][0], b[i][0]))
        bm.faces.new((a[i][nz], b[i][nz], b[i + 1][nz], a[i + 1][nz]))
    for k in range(nz):
        bm.faces.new((a[0][k], b[0][k], b[0][k + 1], a[0][k + 1]))
        bm.faces.new((a[nx][k], a[nx][k + 1], b[nx][k + 1], b[nx][k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    part.add_bmesh(bm, mat)


# ---- Barracks ----

def barracks():
    p = Part('Body')
    eco.slab(p, 10, 8, 0.25)
    # Drill yard at the front: lines on the ground
    for x0, y0, x1, y1 in ((-3.6, -3.55, 3.6, -3.55), (-3.6, -1.75, 3.6, -1.75), (-3.6, -3.55, -3.6, -1.75), (3.6, -3.55, 3.6, -1.75)):
        length = max(abs(x1 - x0), abs(y1 - y0)) + 0.08
        p.box((length if y0 == y1 else 0.08, 0.08 if y0 == y1 else length, 0.02), YELLOW, ((x0 + x1) / 2, (y0 + y1) / 2, 0.315), bevel=0)
    for x in (-2.4, -1.2, 0, 1.2, 2.4):
        p.cyl((x, -2.65, 0.3), (x, -2.65, 0.32), 0.12, PANEL, seg=12)

    # Arched hall with ribs
    eco.vault(p, -4.3, 4.3, 2.3, MIL, base=0.3, seg=16, center_y=1.45, flat=0.9, between=(-2.15, 0, 2.15))
    for x in (-4.3, -2.9, -1.45, 1.45, 2.9, 4.3):
        eco.vault(p, x - 0.07, x + 0.07, 2.36, MIL2, base=0.3, seg=16, center_y=1.45, flat=0.9)
    # End faces, windows on the side
    for s in (-1, 1):
        p.box((0.12, 3.2, 1.2), FRAME, (s * 4.36, 1.45, 1.15), bevel=0.03)
        p.box((0.05, 1.4, 0.36), WINDOW, (s * 4.42, 1.45, 1.45), bevel=0.02)
        p.box((0.06, 4.3, 0.18), TEAM, (s * 4.37, 1.45, 0.75), bevel=0.02)
    for x in (-3.2, -2.1, 2.1, 3.2):
        p.box((0.6, 0.1, 0.34), WINDOW, (x, -0.72, 1.5), (-18, 0, 0), 0.03)
        p.box((0.7, 0.14, 0.08), FRAME, (x, -0.76, 1.72), (-18, 0, 0), 0.02)

    # Airlock with door and emblem
    p.box((2.4, 1.5, 2.6), MIL, (0, -0.65, 1.55), bevel=0.08, segments=3)
    p.box((2.5, 1.6, 0.22), FRAME, (0, -0.65, 2.9), bevel=0.04)
    p.box((1.3, 0.08, 2.0), DARK, (0, -1.41, 1.3), bevel=0.04)
    for s in (-1, 1):
        p.box((0.6, 0.04, 1.9), PANEL, (s * 0.31, -1.46, 1.27), bevel=0.02)
        p.box((0.08, 0.05, 2.1), HAZARD[0], (s * 0.75, -1.43, 1.3), bevel=0.01)
        p.box((0.16, 0.04, 0.06), LED, (s * 0.95, -1.44, 1.9), bevel=0.01)
    p.box((1.6, 0.06, 0.34), TEAM, (0, -1.43, 2.55), bevel=0.02)
    p.text('B-07', 0.26, 0.02, DARK, (0, -1.47, 2.46))
    p.box((0.2, 0.05, 0.08), RED, (0, -1.44, 2.8), bevel=0.01)

    # Roof: ventilation, satellite dish, cable duct
    for x in (-2.2, 2.2):
        p.cyl((x, 2.2, 2.8), (x, 2.2, 3.4), 0.24, FRAME, seg=14, bevel=0.03)
        p.cyl((x, 2.2, 3.4), (x, 2.2, 3.5), 0.32, DARK, seg=14, bevel=0.02)
    p.cyl((0.9, 1.1, 3.0), (0.9, 1.1, 3.7), 0.04, METAL, seg=8)
    p.lathe([(0.0, 0.0), (0.18, 0.02), (0.34, 0.09), (0.33, 0.11), (0.17, 0.05), (0.0, 0.03)], SHELL, (0.9, 1.0, 3.78), seg=18, axis=(0, -0.6, 0.8))

    # Weapon rack left, sandbags right, crates at the back
    p.box((1.4, 0.36, 0.1), FRAME, (-2.9, -1.05, 1.25), bevel=0.02)
    p.box((1.4, 0.36, 0.08), FRAME, (-2.9, -1.05, 0.45), bevel=0.02)
    for k in range(5):
        x = -3.45 + k * 0.28
        p.box((0.06, 0.08, 1.0), DARK, (x, -1.12, 0.85), (8, 0, 0), 0.01)
        p.box((0.03, 0.05, 0.2), LED if k % 2 else METAL, (x, -1.17, 1.15), (8, 0, 0), 0.005)
    sandbags(p, (-4.7, -3.8), (-4.7, -1.2), 3)
    sandbags(p, (4.7, -1.0), (4.7, 1.2), 2)
    for i, (x, y) in enumerate(((3.4, 3.4), (4.3, 3.4), (3.85, 3.35))):
        eco.goods(p, x, y, 0.3 if i < 2 else 0.95, i + 1)
    for x in (-3.8, -3.2):
        p.cyl((x, 3.55, 0.35), (x, 3.55, 2.0), 0.26, SHELL, seg=16, bevel=0.1)
        p.box((0.53, 0.06, 0.2), TEAM, (x, 3.3, 1.6), bevel=0.01)
    lamp_post(p, -4.4, -3.6, 3.2, (0.8, 0.6))
    lamp_post(p, 4.4, -3.6, 3.2, (-0.8, 0.6))

    # Flag pole; the flag itself flutters in Unity
    p.cyl((4.45, -2.4, 0.3), (4.45, -2.4, 5.3), 0.05, METAL, seg=8)
    p.sphere((4.45, -2.4, 5.33), 0.07, METAL, 10, 6)
    p.cyl((4.45, -2.4, 0.3), (4.45, -2.4, 0.6), 0.18, FRAME, seg=10, bevel=0.03)
    flag = Part('Flag', (4.45, -2.4, 5.2))
    flag.matrix = at(4.45, -2.4, 5.2)
    flag.cyl((0, 0, 0.02), (0, 0, -0.9), 0.035, METAL, seg=6)
    banner(flag, 1.4, 0.85, TEAM)
    return [p, flag], []


# ---- Vehicle factory ----

DOOR_TOP = 4.6
DOOR_WIDTH = 5.4


def vehicle_factory():
    p = Part('Body')
    eco.slab(p, 12, 10, 0.25)
    # Hall with a mono-pitch roof, high at the front
    p.prism([(-3.6, 0.3), (-3.6, 6.2), (-3.0, 6.6), (4.2, 5.5), (4.6, 5.1), (4.6, 0.3)], 9.0, MIL, bevel=0.08, segments=3)
    for x in (-4.5, -2.25, 2.25, 4.5):
        p.prism([(-3.7, 0.3), (-3.7, 6.25), (-3.05, 6.7), (4.25, 5.6), (4.7, 5.15), (4.7, 0.3)], 0.28, ARMOR, loc=(x, 0, 0), bevel=0.04)
    p.prism([(-3.02, 6.58), (4.18, 5.48), (4.18, 5.62), (-3.02, 6.72)], 8.6, ROOF, bevel=0.02)
    # Skylights
    for x in (-3.3, -1.1, 1.1, 3.3):
        p.prism([(-1.5, 6.4), (2.5, 5.82), (2.5, 6.0), (-1.5, 6.58)], 1.2, WINDOW, loc=(x, 0, 0.08), bevel=0.02)
    # Door: dark hall behind it, frame with hazard stripes, drum on top
    p.box((DOOR_WIDTH, 2.4, DOOR_TOP - 0.25), INSIDE, (0, -2.45, DOOR_TOP / 2 + 0.15), bevel=0)
    p.box((DOOR_WIDTH - 0.4, 0.05, 0.12), LAMP, (0, -1.3, DOOR_TOP - 0.15), bevel=0.01)
    for s in (-1, 1):
        p.box((0.5, 0.4, DOOR_TOP + 0.3), FRAME, (s * (DOOR_WIDTH / 2 + 0.25), -3.65, DOOR_TOP / 2 + 0.3), bevel=0.04)
        for k in range(9):
            p.box((0.42, 0.04, 0.3), HAZARD[k % 2], (s * (DOOR_WIDTH / 2 + 0.25), -3.86, 0.5 + k * 0.32), bevel=0.005, segments=1)
        p.box((0.2, 0.1, 0.12), ORANGE, (s * (DOOR_WIDTH / 2 + 0.25), -3.88, DOOR_TOP + 0.55), bevel=0.02)
    p.box((DOOR_WIDTH + 1.2, 0.9, 0.8), ARMOR, (0, -3.9, DOOR_TOP + 0.45), bevel=0.06)
    p.box((DOOR_WIDTH + 1.0, 0.06, 0.24), TEAM, (0, -4.36, DOOR_TOP + 0.5), bevel=0.02)
    p.text('VF-2', 0.42, 0.03, DARK, (-3.3, -3.66, 5.7))
    # Side walls: team band, row of windows, panel seams
    for s in (-1, 1):
        p.box((0.06, 8.2, 0.3), TEAM, (s * 4.52, 0.5, 3.6), bevel=0.02)
        for y in (-1.6, 0.0, 1.6, 3.2):
            p.box((0.05, 0.9, 0.4), WINDOW, (s * 4.52, y, 4.4), bevel=0.02)
    for x in (-3.4, 3.4):
        p.box((0.05, 0.06, 5.0), DARK, (x, -3.63, 3.0), bevel=0.01)
    eco.hazard(p, (-2.8, -4.6), (2.8, -4.6), 0.3, 0.31, 18)
    for s in (-1, 1):
        p.box((0.3, 0.9, 0.12), METAL, (s * 1.6, -4.15, 0.33), bevel=0.03)
    # Control room on the left with windows
    p.box((1.6, 3.8, 3.2), MIL2, (-5.2, -0.6, 1.85), bevel=0.06)
    p.box((0.06, 3.2, 0.7), BRIDGE, (-6.02, -0.6, 2.55), bevel=0.02)
    p.box((1.5, 0.06, 0.7), BRIDGE, (-5.2, -2.52, 2.55), bevel=0.02)
    p.box((1.8, 4.0, 0.16), FRAME, (-5.2, -0.6, 3.5), bevel=0.03)
    p.cyl((-5.4, 0.6, 3.55), (-5.4, 0.6, 4.4), 0.04, METAL, seg=8)
    p.sphere((-5.4, 0.6, 4.42), 0.05, RED, 8, 6)
    # Right: parts store with crane
    p.box((1.6, 4.5, 0.2), FRAME, (5.25, 0.4, 0.35), bevel=0.03)
    for i, y in enumerate((-1.3, -0.3, 0.7)):
        eco.goods(p, 5.2, y, 0.42, i)
    p.cyl((5.3, 2.3, 0.3), (5.3, 2.3, 2.6), 0.55, SHELL, seg=18, bevel=0.15)
    p.box((1.12, 0.06, 0.3), TEAM, (5.3, 1.75, 2.0), bevel=0.01)
    lattice(p, (5.6, -2.6, 0.3), (5.6, -2.6, 4.2), 0.18, 7, FRAME)
    lattice(p, (5.6, -2.6, 4.2), (3.2, -2.6, 4.2), 0.14, 5, YELLOW)
    p.tube([(3.4, -2.6, 4.05), (3.4, -2.6, 2.9)], 0.015, METAL, seg=5)
    p.box((0.3, 0.2, 0.14), DARK, (3.4, -2.6, 2.84), bevel=0.03)
    # Exhaust stacks at the back
    for x in (-2.6, -1.4):
        p.cyl((x, 4.0, 4.2), (x, 4.0, 7.0), 0.26, METAL, seg=14)
        p.cyl((x, 4.0, 6.7), (x, 4.0, 6.85), 0.31, DARK, seg=14, bevel=0.02)
    for s in (-1, 1):
        lamp_post(p, s * 3.7, -4.5, 3.6, (-s * 0.5, 0.8))

    # Roller door: slats hang from the pivot at the top and are pushed together in Unity
    door = Part('Door', (0, -3.62, DOOR_TOP))
    door.matrix = at(0, -3.62, DOOR_TOP)
    slats = 14
    for k in range(slats):
        z = -(k + 0.5) * (DOOR_TOP - 0.3) / slats
        door.box((DOOR_WIDTH, 0.12, (DOOR_TOP - 0.3) / slats - 0.02), PANEL if k % 4 else MIL2, (0, 0, z), bevel=0.02, segments=1)
    door.box((DOOR_WIDTH, 0.16, 0.12), FRAME, (0, 0, -(DOOR_TOP - 0.3) - 0.02), bevel=0.02)
    for x in (-1.6, 1.6):
        door.box((1.1, 0.04, 0.25), TEAM, (x, -0.07, -1.0), bevel=0.01)
    return [p, door], []


# ---- Wall and gate ----

WALL_HEIGHT = 2.6


def wall_body(p, x0, x1, post=True):
    width = x1 - x0
    middle = (x0 + x1) / 2
    p.box((width + 0.02, 1.3, 1.0), CONCRETE, (middle, 0, -0.3), bevel=0.06)
    p.prism([(-0.62, 0.15), (-0.42, WALL_HEIGHT), (0.42, WALL_HEIGHT), (0.62, 0.15)], width, REGOLITH, loc=(middle, 0, 0), bevel=0.04)
    for z in (0.75, 1.45):
        t = (z - 0.15) / (WALL_HEIGHT - 0.15)
        y = 0.62 - 0.2 * t
        for s in (-1, 1):
            p.box((width - 0.1, 0.04, 0.08), REGOLITH2, (middle, s * (y + 0.01), z), (s * 4.7, 0, 0), 0.01, segments=1)
    # Sintered blocks, staggered joints
    for row, (z0, z1) in enumerate(((0.15, 0.75), (0.75, 1.45), (1.45, 2.1))):
        z = (z0 + z1) / 2
        t = (z - 0.15) / (WALL_HEIGHT - 0.15)
        y = 0.62 - 0.2 * t
        for k in range(2):
            x = x0 + width * (0.3 + 0.4 * k + (0.2 if row % 2 else 0))
            if x0 + 0.2 < x < x1 - 0.2:
                for s in (-1, 1):
                    p.box((0.05, 0.04, z1 - z0 - 0.06), REGOLITH2, (x, s * (y + 0.01), z), (s * 4.7, 0, 0), 0.01, segments=1)
    for s in (-1, 1):
        p.box((width, 0.04, 0.14), TEAM, (middle, s * 0.475, 2.15), (s * 4.7, 0, 0), 0.01)
        # Rubble at the foot
        for k in range(3):
            x = x0 + width * (0.2 + 0.3 * k) + s * 0.2
            p.sphere((x, s * 0.7, 0.12), (0.22 - k * 0.04, 0.16, 0.12), REGOLITH2, 7, 4)
    p.box((width + 0.02, 0.95, 0.14), FRAME, (middle, 0, WALL_HEIGHT + 0.05), bevel=0.03)
    p.box((width + 0.02, 0.3, 0.1), METAL, (middle, 0, WALL_HEIGHT + 0.15), bevel=0.02)
    if post:
        p.box((0.46, 1.42, WALL_HEIGHT + 0.5), ARMOR, (x1, 0, (WALL_HEIGHT + 0.5) / 2 + 0.05), bevel=0.05, taper=(0.85, 0.8))
        p.box((0.3, 0.9, 0.12), FRAME, (x1, 0, WALL_HEIGHT + 0.6), bevel=0.03)
        for s in (-1, 1):
            p.box((0.12, 0.03, 0.06), LED, (x1, s * 0.62, WALL_HEIGHT + 0.2), (s * 4, 0, 0), 0.01)


def wall():
    p = Part('Body')
    wall_body(p, -1.5, 1.5)
    return [p], []


GATE_OPEN = 2.3


def gate():
    p = Part('Body')
    p.box((7.0, 1.6, 1.0), CONCRETE, (0, 0, -0.35), bevel=0.06)
    eco.hazard(p, (-2.3, -0.62), (2.3, -0.62), 0.16, 0.16, 12)
    eco.hazard(p, (-2.3, 0.62), (2.3, 0.62), 0.16, 0.16, 12)
    p.box((4.6, 0.2, 0.06), METAL, (0, 0, 0.17), bevel=0.02)
    for s in (-1, 1):
        x = s * 2.95
        p.box((1.3, 1.6, 3.5), ARMOR, (x, 0, 1.85), bevel=0.07, taper=(0.9, 0.86))
        p.box((1.32, 1.5, 0.2), TEAM, (x, 0, 2.7), bevel=0.03, taper=(0.98, 0.98))
        p.box((1.0, 1.1, 0.2), FRAME, (x, 0, 3.65), bevel=0.04)
        p.cyl((x, 0, 3.75), (x, 0, 3.95), 0.14, DARK, seg=12)
        p.cyl((x, 0, 3.95), (x, 0, 4.15), 0.11, ORANGE, seg=12, bevel=0.02)
        for k in range(4):
            p.box((0.06, 0.05, 2.4), HAZARD[k % 2], (x - s * 0.62, -0.72 + k * 0.48, 1.4), bevel=0.01)
        p.box((0.36, 0.06, 0.5), PANEL, (x, -0.77, 1.3), bevel=0.02)
        p.box((0.2, 0.03, 0.06), LED, (x, -0.81, 1.45), bevel=0.005)
    # Guide rail above the passage
    p.box((5.0, 0.4, 0.3), FRAME, (0, 0, 3.4), bevel=0.04)
    p.box((4.6, 0.05, 0.12), YELLOW, (0, -0.22, 3.4), bevel=0.01)
    beacon = Part('Beacon', (0, 0, 3.6))
    beacon.cyl((0, 0, 3.55), (0, 0, 3.78), 0.12, ORANGE, seg=12, bevel=0.03)
    leaves = []
    for name, s in (('LeafL', 1), ('LeafR', -1)):
        leaf = Part(name, (s * GATE_OPEN / 2, 0, 0.2))
        leaf.matrix = at(s * GATE_OPEN / 2, 0, 0.2)
        leaf.box((GATE_OPEN, 0.26, 3.0), ARMOR, (0, 0, 1.55), bevel=0.04)
        for z in (0.6, 1.5, 2.4):
            leaf.box((GATE_OPEN - 0.2, 0.32, 0.12), FRAME, (0, 0, z), bevel=0.02)
        leaf.box((GATE_OPEN - 0.3, 0.3, 0.14), TEAM, (0, 0, 2.0), bevel=0.02)
        for k in range(8):
            leaf.box((GATE_OPEN / 8 - 0.01, 0.3, 0.22), HAZARD[k % 2], (-GATE_OPEN / 2 + (k + 0.5) * GATE_OPEN / 8, 0, 0.3), bevel=0.01, segments=1)
        leaf.box((0.1, 0.34, 2.9), MIL2, (-s * (GATE_OPEN / 2 - 0.05), 0, 1.55), bevel=0.02)
        leaves.append(leaf)
    return [p, beacon] + leaves, []


# ---- Gun turret ----

HEAD = Vector((0, 0, 2.35))
GUN = Vector((0, -0.25, 0.55))


def gun_turret():
    p = Part('Body')
    p.cyl((0, 0, -0.8), (0, 0, 0.3), 1.6, CONCRETE, seg=8, bevel=0.1)
    p.cyl((0, 0, 0.3), (0, 0, 0.36), 1.45, FRAME, seg=8, bevel=0.02)
    p.cyl((0, 0, 0.36), (0, 0, 2.15), 1.1, ARMOR, r1=0.85, seg=8, bevel=0.06)
    p.cyl((0, 0, 1.55), (0, 0, 1.75), 0.95, TEAM, r1=0.92, seg=8, bevel=0.02)
    p.cyl((0, 0, 2.1), (0, 0, 2.3), 0.9, DARK, seg=24, bevel=0.03)
    for k in range(8):
        a = (k + 0.5) / 8 * math.tau
        p.bolts([(math.cos(a) * 1.0, math.sin(a) * 1.0, 0.5)], (math.cos(a), math.sin(a), 0.2), 0.05, METAL)
    # Ladder and service hatch at the back
    for s in (-1, 1):
        p.cyl((s * 0.22, 1.12, 0.36), (s * 0.22, 0.88, 2.15), 0.03, METAL, seg=6)
    for k in range(6):
        z = 0.6 + k * 0.28
        y = 1.12 - (z - 0.36) / 1.79 * 0.24
        p.cyl((-0.22, y, z), (0.22, y, z), 0.022, METAL, seg=6)
    p.box((0.6, 0.08, 0.7), PANEL, (0, -1.0, 0.95), (-8, 0, 0), 0.03)
    for i in range(10):
        a = i / 10 * math.tau
        p.box((0.32, 0.12, 0.03), HAZARD[i % 2], (math.cos(a) * 1.38, math.sin(a) * 1.38, 0.31), (0, 0, math.degrees(a) + 90), 0)

    head = Part('Head', tuple(HEAD))
    head.matrix = at(*HEAD)
    head.cyl((0, 0, 0), (0, 0, 0.15), 0.8, FRAME, seg=24, bevel=0.03)
    head.prism([(-0.75, 0.15), (-0.9, 0.42), (-0.55, 0.95), (0.55, 1.0), (0.85, 0.75), (0.85, 0.15)], 1.4, ARMOR, bevel=0.05, inset=0.12, segments=3)
    head.prism([(-0.5, 0.94), (0.5, 0.99), (0.55, 1.03), (-0.45, 1.0)], 1.0, MIL, bevel=0.02)
    for s in (-1, 1):
        head.box((0.04, 1.0, 0.14), TEAM, (s * 0.67, 0.1, 0.55), bevel=0.01)
    # Sensor eye left, ammunition box right
    head.box((0.3, 0.36, 0.3), DARK, (-0.78, -0.35, 0.65), bevel=0.05)
    head.cyl((-0.78, -0.53, 0.68), (-0.78, -0.56, 0.68), 0.09, LED, seg=14)
    head.cyl((-0.78, -0.53, 0.55), (-0.78, -0.55, 0.55), 0.03, RED, seg=8)
    head.box((0.3, 0.7, 0.45), OLIVE, (0.8, 0.15, 0.5), bevel=0.04)
    head.tube([(0.7, -0.15, 0.6), (0.5, -0.35, 0.62), (0.2, -0.42, 0.55)], 0.05, METAL, seg=6, squash=(1, 0.4))
    head.cyl((0, 0.7, 1.0), (0, 0.7, 1.6), 0.02, METAL, seg=6)
    head.sphere((0, 0.7, 1.62), 0.03, RED, 8, 6)
    head.box((0.7, 0.3, 0.55), DARK, (0, -0.72, 0.55), bevel=0.08)

    gun = Part('Gun', tuple(HEAD + GUN))
    gun.matrix = at(*(HEAD + GUN))
    gun.cyl((0, 0.1, 0), (0, -0.7, 0), 0.2, FRAME, seg=16, bevel=0.03)
    for k in range(3):
        a = k / 3 * math.tau
        gun.cyl((math.cos(a) * 0.07, -0.6, math.sin(a) * 0.07), (math.cos(a) * 0.07, -1.85, math.sin(a) * 0.07), 0.035, METAL, seg=8)
    for y in (-0.95, -1.45, -1.8):
        gun.cyl((0, y, 0), (0, y - 0.08, 0), 0.13, DARK, seg=12, bevel=0.01)
    gun.cyl((0, -0.6, 0), (0, -0.75, 0), 0.16, TEAM, seg=12, bevel=0.01)
    return [p, head, gun], []


BUILDERS = {
    'Barracks': (barracks, 1.0), 'VehicleFactory': (vehicle_factory, 1.3), 'Wall': (wall, 0.5), 'Gate': (gate, 0.6), 'GunTurret': (gun_turret, 0.6),
}

if __name__ == '__main__':
    eco.BUILDERS.update(BUILDERS)
    eco.main()
