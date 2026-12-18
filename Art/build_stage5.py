"""Builds the buildings of stage 5: blender --background --factory-startup --python build_stage5.py -- NAME OUTPUT_FOLDER [PREVIEW [ICONS]]

NAME: Reactor, GeothermalPlant, AutoDrill, SupplyPad, DroneHangar, RepairBay, MedBay,
      MissileTurret, SensorMast, Shelter, Minefield, ForwardBase
The front is -Y. Moving parts are separate objects with their pivot as origin.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Vector

import build_economy as eco
import build_military as mil
from build_command_center import (CONCRETE, DARK, FRAME, GLASS, GREEN, LAMP, LED, METAL, OLIVE, ORANGE, PANEL, RED, ROOF, SHELL, SOIL,
                                  SOLAR, TEAM, WINDOW, YELLOW, lattice)
from build_military import ARMOR, HAZARD, INSIDE, MIL, MIL2, SANDBAG
from marslib import Mat, Part, at, rot

CORE = Mat((0.35, 0.85, 1.0), 0.9, glow=3.0, dust=0.0)
STEAM_PIPE = Mat((0.62, 0.42, 0.30), 0.5, 0.6, dust=0.7)
RUST = Mat((0.45, 0.24, 0.14), 0.25, 0.3, dust=0.8, wear=0.6)
PLANT = Mat((0.26, 0.58, 0.20), 0.35, glow=0.25, dust=0.1)
PLANT2 = Mat((0.42, 0.66, 0.22), 0.35, glow=0.25, dust=0.1)
CROSS = Mat((0.92, 0.14, 0.12), 0.5, glow=0.6, dust=0.3)
WHITE = Mat((0.94, 0.94, 0.92), 0.55, dust=0.5)
SAND = Mat((0.66, 0.46, 0.33), 0.12, dust=1.0)
HEAT = Mat((1.0, 0.45, 0.12), 0.8, glow=2.4, dust=0.0)


def ring_slab(p, radius, height=0.3, sides=16):
    """Round foundation that reaches into uneven ground."""
    p.cyl((0, 0, -1.0), (0, 0, height), radius, CONCRETE, seg=sides, bevel=0.12)
    p.cyl((0, 0, height), (0, 0, height + 0.05), radius - 0.25, FRAME, seg=sides, bevel=0.02)


def warning_lamp(p, x, y, z, mat=RED):
    p.cyl((x, y, z), (x, y, z + 0.12), 0.09, DARK, seg=8, bevel=0.02)
    p.sphere((x, y, z + 0.17), 0.08, mat, 10, 6)


def pipe_run(p, points, radius=0.16, mat=STEAM_PIPE):
    p.tube(points, radius, mat, seg=10)
    for a, b in zip(points, points[1:]):
        middle = (Vector(a) + Vector(b)) / 2
        p.torus(tuple(middle), Vector(b) - Vector(a), radius * 1.05, 0.04, FRAME, seg=12, sides=6)


# ---- Reactor ----

def reactor():
    p = Part('Body')
    ring_slab(p, 4.45)
    # Containment: drum with a dome, ribs and a glowing inspection band
    p.cyl((0, 0, 0.3), (0, 0, 4.6), 2.55, SHELL, seg=32, bevel=0.06)
    p.sphere((0, 0, 4.6), (2.55, 2.55, 1.9), SHELL, 32, 10, low=0)
    p.cyl((0, 0, 1.9), (0, 0, 2.2), 2.6, CORE, seg=32)
    p.cyl((0, 0, 3.6), (0, 0, 3.95), 2.62, TEAM, seg=32, bevel=0.02)
    for k in range(12):
        a = k / 12 * math.tau
        c, s = math.cos(a), math.sin(a)
        p.box((0.2, 0.2, 4.4), FRAME, (c * 2.62, s * 2.62, 2.45), (0, 0, math.degrees(a)), 0.03)
    p.cyl((0, 0, 6.3), (0, 0, 6.55), 0.6, DARK, seg=16, bevel=0.04)
    warning_lamp(p, 0, 0, 6.55)
    # Trefoil sign above the door
    p.box((1.9, 1.0, 2.3), PANEL, (0, -2.6, 1.45), bevel=0.06)
    p.box((1.0, 0.08, 1.8), DARK, (0, -3.12, 1.2), bevel=0.03)
    p.cyl((0, -3.12, 2.35), (0, -3.18, 2.35), 0.34, YELLOW, seg=24)
    for k in range(3):
        a = math.radians(90 + k * 120)
        p.box((0.2, 0.03, 0.22), DARK, (math.cos(a) * 0.17, -3.19, 2.35 + math.sin(a) * 0.17), (0, math.degrees(a) + 90, 0), 0.01)
    p.cyl((0, -3.12, 2.35), (0, -3.2, 2.35), 0.06, DARK, seg=10)
    # Coolant tower with fan on the right rear
    tower = (2.55, 2.4)
    p.lathe([(1.25, 0.25), (1.1, 1.5), (0.82, 3.6), (0.9, 5.4), (1.02, 6.0), (0.9, 6.05), (0.0, 6.0)], CONCRETE, (*tower, 0))
    for z in (1.0, 3.0, 5.0):
        p.torus((*tower, z), (0, 0, 1), {1.0: 1.13, 3.0: 0.85, 5.0: 0.93}[z], 0.05, FRAME, seg=24)
    hazard_ring(p, tower, 1.3, 0.27)
    # Pipes from the dome to the tower and the transformer
    pipe_run(p, [(1.8, 1.6, 1.0), (2.1, 1.9, 1.0), (2.1, 1.9, 2.6)], 0.2)
    pipe_run(p, [(1.2, 2.2, 3.0), (1.75, 2.2, 3.0), (1.75, 2.2, 3.9)], 0.15)
    p.box((1.6, 1.2, 1.4), DARK, (-3.0, 1.6, 1.0), bevel=0.06)
    for k in range(5):
        p.box((0.05, 1.25, 1.1), FRAME, (-3.65 + k * 0.32, 1.6, 1.0), bevel=0.01)
    for x in (-3.4, -2.6):
        eco.insulator(p, (x, 1.6, 1.7), (0, 0, 1), 0.5, 0.09)
    for k in range(6):
        a = (k + 0.5) / 6 * math.tau
        warning_lamp(p, math.cos(a) * 4.1, math.sin(a) * 4.1, 0.3, LAMP if k % 2 else RED)

    fan = eco.fan_part('Fan', (*tower, 5.7), 0.78, blades=6)
    return [p, fan], []


def hazard_ring(p, center, radius, z, count=14):
    for i in range(count):
        a = i / count * math.tau
        p.box((radius * math.tau / count, 0.14, 0.03), HAZARD[i % 2], (center[0] + math.cos(a) * radius, center[1] + math.sin(a) * radius, z),
              (0, 0, math.degrees(a) + 90), 0)


# ---- Geothermal plant ----

def geothermal_plant():
    p = Part('Body')
    eco.slab(p, 9, 7, 0.3)
    # Well head in the middle, where the vent is
    p.cyl((0, 0, 0.3), (0, 0, 1.1), 1.1, RUST, seg=20, bevel=0.06)
    p.cyl((0, 0, 1.1), (0, 0, 1.3), 1.25, FRAME, seg=20, bevel=0.03)
    for k in range(8):
        a = k / 8 * math.tau
        p.bolts([(math.cos(a) * 1.15, math.sin(a) * 1.15, 1.3)], (0, 0, 1), 0.06, METAL)
    p.cyl((0, 0, 1.3), (0, 0, 2.6), 0.42, STEAM_PIPE, seg=14)
    for z in (1.7, 2.2):
        p.cyl((0, 0, z), (0, 0, z + 0.12), 0.55, FRAME, seg=14, bevel=0.02)
    # Separator tanks left, turbine hall right
    for y in (-1.4, 1.4):
        p.cyl((-3.0, y, 0.3), (-3.0, y, 3.8), 0.85, SHELL, seg=20, bevel=0.1)
        p.sphere((-3.0, y, 3.8), (0.85, 0.85, 0.5), SHELL, 20, 6, low=0)
        p.cyl((-3.0, y, 2.4), (-3.0, y, 2.6), 0.88, TEAM, seg=20)
        pipe_run(p, [(-2.2, y, 3.2), (-0.4, y * 0.3, 3.2), (-0.2, 0, 2.6)], 0.14)
    p.box((3.4, 4.6, 2.9), MIL, (2.6, 0.4, 1.75), bevel=0.08, segments=3)
    p.box((3.5, 4.7, 0.2), FRAME, (2.6, 0.4, 3.25), bevel=0.04)
    for y in (-1.2, 0, 1.2):
        p.box((0.06, 0.8, 0.5), WINDOW, (0.88, 0.4 + y, 2.1), bevel=0.02)
    p.box((1.6, 0.06, 0.3), TEAM, (2.6, -1.93, 2.85), bevel=0.02)
    pipe_run(p, [(0.4, 0, 2.3), (0.9, 0, 2.3)], 0.2)
    # Condensers on the roof, cooling fins at the back
    for x in (1.8, 3.4):
        p.box((1.2, 1.2, 0.5), DARK, (x, 1.4, 3.6), bevel=0.05)
    for k in range(9):
        p.box((3.2, 0.05, 1.6), FRAME, (2.6, 2.75 + k * 0.08, 1.2), bevel=0.01)
    p.box((3.4, 0.2, 0.2), DARK, (2.6, 3.1, 2.1), bevel=0.02)
    # Exhaust stack with heat glow at the top
    p.cyl((-0.9, 2.6, 0.3), (-0.9, 2.6, 6.4), 0.34, RUST, seg=14, r1=0.28, bevel=0.03)
    p.cyl((-0.9, 2.6, 6.35), (-0.9, 2.6, 6.5), 0.33, HEAT, seg=14)
    for z in (2.0, 4.0):
        p.torus((-0.9, 2.6, z), (0, 0, 1), 0.36, 0.04, FRAME, seg=16)
    eco.hazard(p, (-1.6, -3.1), (1.6, -3.1), 0.25, 0.32, 10)

    turbine = Part('Turbine', (2.6, -2.0, 1.4))
    turbine.matrix = at(2.6, -2.0, 1.4)
    turbine.cyl((0, 0.02, 0), (0, -0.2, 0), 0.75, FRAME, seg=20, bevel=0.03)
    for k in range(6):
        turbine.matrix = at(2.6, -2.0, 1.4) @ rot(y=k * 60)
        turbine.box((0.12, 0.08, 0.66), METAL, (0, -0.24, 0.34), bevel=0.01)
    turbine.matrix = at(2.6, -2.0, 1.4)
    turbine.cyl((0, -0.2, 0), (0, -0.3, 0), 0.16, YELLOW, seg=12)
    return [p, turbine], []


# ---- Research lab ----

def auto_drill():
    p = Part('Body')
    eco.slab(p, 4, 4, 0.25)
    # Four-legged derrick, power box, conveyor chute towards the deposit (front)
    for x in (-1.3, 1.3):
        for y in (-1.3, 1.3):
            p.cyl((x, y, 0.25), (x * 0.35, y * 0.35, 4.6), 0.09, FRAME, seg=8)
    for z in (1.4, 2.6, 3.7):
        f = 1 - (z - 0.25) / 4.35 * 0.65
        for a, b in (((-1, -1), (1, -1)), ((1, -1), (1, 1)), ((1, 1), (-1, 1)), ((-1, 1), (-1, -1))):
            p.cyl((a[0] * 1.3 * f, a[1] * 1.3 * f, z), (b[0] * 1.3 * f, b[1] * 1.3 * f, z), 0.04, YELLOW, seg=6)
    p.box((0.9, 0.9, 0.35), DARK, (0, 0, 4.7), bevel=0.04)
    p.cyl((0, 0, 4.9), (0, 0, 5.1), 0.3, METAL, seg=12)
    warning_lamp(p, 0.35, 0.35, 4.9, LAMP)
    p.box((1.2, 0.9, 1.1), MIL, (1.2, 1.3, 0.8), bevel=0.05)
    p.box((1.0, 0.06, 0.18), TEAM, (1.2, 0.83, 1.15), bevel=0.01)
    p.box((0.2, 0.04, 0.08), GREEN, (1.5, 0.83, 0.9), bevel=0.01)
    p.box((0.7, 2.2, 0.12), FRAME, (-1.0, -1.7, 0.75), (14, 0, 0), 0.02)
    p.box((0.6, 2.1, 0.05), RUST, (-1.0, -1.7, 0.82), (14, 0, 0), 0.01)
    p.box((1.0, 0.9, 0.6), OLIVE, (-1.0, -0.4, 0.55), bevel=0.04)
    p.cyl((0, 0, 0.25), (0, 0, 0.45), 0.55, RUST, seg=16, bevel=0.03)

    hammer = Part('Hammer', (0, 0, 3.2))
    hammer.matrix = at(0, 0, 3.2)
    hammer.box((0.55, 0.55, 1.1), ORANGE, (0, 0, 0), bevel=0.05)
    hammer.box((0.6, 0.6, 0.12), HAZARD[1], (0, 0, 0.3), bevel=0.01)
    hammer.cyl((0, 0, -0.55), (0, 0, -2.6), 0.13, METAL, seg=10)
    hammer.cyl((0, 0, -2.6), (0, 0, -2.95), 0.13, DARK, seg=10, r1=0.02)
    for k in range(4):
        hammer.matrix = at(0, 0, 3.2) @ rot(z=k * 90)
        hammer.box((0.05, 0.25, 0.08), YELLOW, (0, -0.32, 0.45), bevel=0.01)
    return [p, hammer], []


# ---- Supply pad ----

def supply_pad():
    p = Part('Body')
    ring_slab(p, 4.45, 0.25, 20)
    p.cyl((0, 0, 0.3), (0, 0, 0.34), 3.4, DARK, seg=32)
    p.torus((0, 0, 0.35), (0, 0, 1), 3.0, 0.08, YELLOW, seg=32)
    p.torus((0, 0, 0.35), (0, 0, 1), 1.6, 0.06, YELLOW, seg=24)
    hazard_ring(p, (0, 0), 3.65, 0.33, 24)
    p.text('S', 1.6, 0.02, YELLOW, (0, 0, 0.36), (0, 0, 0))
    for k in range(8):
        a = (k + 0.5) / 8 * math.tau
        warning_lamp(p, math.cos(a) * 4.05, math.sin(a) * 4.05, 0.28, LAMP if k % 2 else GREEN)
    # Control post with dish at the edge
    p.box((1.0, 0.8, 1.5), MIL, (3.1, -3.1, 0.95), (0, 0, 45), 0.05)
    p.box((0.7, 0.05, 0.4), SCREEN_MAT, (2.82, -3.38, 1.25), (0, 0, 45), 0.01)
    p.cyl((3.25, -3.0, 1.7), (3.25, -3.0, 2.5), 0.04, METAL, seg=6)
    p.lathe([(0.0, 0.0), (0.22, 0.02), (0.42, 0.11), (0.41, 0.13), (0.2, 0.06), (0.0, 0.04)], SHELL, (3.25, -3.0, 2.55), seg=18, axis=(-0.4, 0.4, 0.8))
    p.box((0.6, 0.05, 0.12), TEAM, (2.85, -3.42, 1.55), (0, 0, 45), 0.01)

    capsule = Part('Capsule', (0, 0, 0.35))
    capsule.matrix = at(0, 0, 0.35)
    capsule.lathe([(0.0, 0.0), (1.05, 0.05), (1.15, 0.35), (0.95, 1.6), (0.55, 2.6), (0.3, 2.85), (0.0, 2.9)], SHELL, seg=20)
    capsule.cyl((0, 0, 0.0), (0, 0, 0.32), 1.17, DARK, seg=20, bevel=0.03)
    capsule.torus((0, 0, 1.3), (0, 0, 1), 1.0, 0.06, TEAM, seg=20)
    for k in range(4):
        a = k / 4 * math.tau + 0.4
        capsule.cyl((math.cos(a) * 0.9, math.sin(a) * 0.9, 0.4), (math.cos(a) * 1.45, math.sin(a) * 1.45, -0.0), 0.05, FRAME, seg=6)
        capsule.cyl((math.cos(a) * 1.45, math.sin(a) * 1.45, 0.0), (math.cos(a) * 1.45, math.sin(a) * 1.45, 0.06), 0.16, DARK, seg=8)
    capsule.box((0.5, 0.06, 0.7), DARK, (0, -0.98, 1.3), (-12, 0, 0), 0.03)
    capsule.cyl((0, 0, 2.9), (0, 0, 3.1), 0.1, RED, seg=8)
    return [p, capsule], []


SCREEN_MAT = Mat((0.08, 0.30, 0.55), 0.9, glow=1.2, dust=0.0)


# ---- Drone hangar ----

def drone_hangar():
    p = Part('Body')
    eco.slab(p, 10, 9, 0.25)
    # Low hall with a flat roof and two launch hatches
    p.box((9.0, 6.8, 2.8), MIL, (0, 0.6, 1.65), bevel=0.1, segments=3)
    p.box((9.2, 7.0, 0.22), FRAME, (0, 0.6, 3.1), bevel=0.04)
    for x in (-2.2, 2.2):
        p.box((3.0, 3.0, 0.12), DARK, (x, 0.6, 3.25), bevel=0.02)
        mil_hazard_square(p, x, 0.6, 3.3, 3.3)
    # Front: roller door, landing lights, side workshop
    p.box((4.4, 0.1, 2.2), DARK, (0, -2.83, 1.35), bevel=0.03)
    for k in range(9):
        p.box((4.3, 0.05, 0.05), FRAME, (0, -2.89, 0.5 + k * 0.24), bevel=0)
    p.box((4.8, 0.14, 0.3), TEAM, (0, -2.86, 2.65), bevel=0.02)
    p.text('DRONE OPS', 0.24, 0.02, DARK, (0, -2.95, 2.65))
    for k in range(6):
        warning_lamp(p, -3.4 + k * 1.36, -3.95, 0.25, GREEN if k % 2 else LAMP)
    eco.hazard(p, (-2.4, -3.6), (2.4, -3.6), 0.25, 0.27, 12)
    p.box((1.6, 2.0, 2.0), PANEL, (-5.0 + 0.8, 2.9, 1.25), bevel=0.05)
    # Mast with antennas and a wind sock
    p.cyl((4.2, 3.4, 3.2), (4.2, 3.4, 5.6), 0.06, METAL, seg=8)
    p.cyl((4.2, 3.4, 5.5), (4.9, 3.4, 5.3), 0.14, ORANGE, seg=10, r1=0.05)
    warning_lamp(p, 4.2, 3.4, 5.6)
    for x in (-3.5, 3.5):
        p.box((1.2, 1.2, 0.6), DARK, (x, 3.2, 3.5), bevel=0.05)

    hatches = []
    for name, x in (('HatchL', -2.2), ('HatchR', 2.2)):
        hatch = Part(name, (x - 1.4, 0.6, 3.32))
        hatch.matrix = at(x - 1.4, 0.6, 3.32)
        hatch.box((2.8, 2.8, 0.12), ARMOR, (1.4, 0, 0.06), bevel=0.02)
        hatch.box((2.4, 0.2, 0.04), TEAM, (1.4, 0, 0.14), bevel=0.01)
        for y in (-1.0, 1.0):
            hatch.box((2.6, 0.08, 0.05), FRAME, (1.4, y, 0.14), bevel=0.01)
        hatches.append(hatch)
    return [p] + hatches, []


def mil_hazard_square(p, x, y, z, size):
    half = size / 2
    for a, b in (((-half, -half), (half, -half)), ((half, -half), (half, half)), ((half, half), (-half, half)), ((-half, half), (-half, -half))):
        eco.hazard(p, (x + a[0], y + a[1]), (x + b[0], y + b[1]), 0.16, z - 0.03, 8)


# ---- Repair bay ----

def repair_bay():
    """Open service yard: a gantry crane runs on two rails over the pad, its trolley carries a welding arm.
    Moving parts: Gantry (along the rails), Trolley (along the beam), Arm (turns under the trolley)."""
    p = Part('Body')
    eco.slab(p, 9, 7, 0.25)
    # Service pad between the rails, hazard edge at the open front
    p.box((6.4, 4.6, 0.1), DARK, (0, -0.9, 0.3), bevel=0.02)
    for y in (-2.3, -1.2, -0.1, 1.0):
        p.box((6.2, 0.07, 0.03), FRAME, (0, y, 0.36), bevel=0)
    for x in (-2.0, 0.0, 2.0):
        p.box((0.07, 4.4, 0.03), FRAME, (x, -0.9, 0.36), bevel=0)
    eco.hazard(p, (-3.2, -3.25), (3.2, -3.25), 0.25, 0.32, 12)
    # Crane rails with end stops and lamps
    for x in (-3.85, 3.85):
        p.box((0.55, 5.8, 0.36), CONCRETE, (x, -0.7, 0.42), bevel=0.04)
        p.box((0.18, 5.8, 0.1), METAL, (x, -0.7, 0.65), bevel=0.01)
        for y in (-3.45, 2.05):
            p.box((0.62, 0.26, 0.42), YELLOW, (x, y, 0.8), bevel=0.03)
        warning_lamp(p, x, -3.45, 1.02, LAMP)
    # Workshop at the back: roll door, tool board, sign, tanks and floodlights on the roof
    p.box((8.4, 1.6, 2.6), PANEL, (0, 2.65, 1.55), bevel=0.08, segments=3)
    p.box((8.6, 1.8, 0.2), FRAME, (0, 2.65, 2.92), bevel=0.03)
    p.box((3.0, 0.08, 1.9), DARK, (-2.0, 1.83, 1.2), bevel=0.02)
    for k in range(8):
        p.box((2.9, 0.04, 0.04), FRAME, (-2.0, 1.78, 0.4 + k * 0.22), bevel=0)
    p.box((2.8, 0.08, 1.2), DARK, (2.0, 1.83, 1.45), bevel=0.02)
    for k in range(6):
        for j in range(2):
            p.box((0.06, 0.06, 0.42), METAL, (0.95 + k * 0.42, 1.77, 1.15 + j * 0.55), (0, 15 - j * 30, 0), 0.01)
    p.box((8.0, 0.14, 0.3), TEAM, (0, 1.82, 2.6), bevel=0.02)
    p.text('SERVICE', 0.24, 0.02, DARK, (0, 1.74, 2.6))
    for y in (2.35, 3.0):
        p.cyl((-3.6, y, 3.35), (-0.9, y, 3.35), 0.3, SHELL, seg=14, bevel=0.06)
    p.box((2.4, 1.2, 0.5), DARK, (2.4, 2.65, 3.3), bevel=0.05)
    for k in range(5):
        p.box((2.2, 0.06, 0.05), FRAME, (2.4, 2.05, 3.15 + k * 0.08), bevel=0)
    for x in (-4.0, 4.0):
        p.cyl((x, 3.3, 3.0), (x, 3.3, 5.0), 0.07, METAL, seg=8)
        p.box((0.7, 0.35, 0.4), DARK, (x * 0.96, 3.15, 5.05), (35, 0, 0), 0.04)
        p.box((0.6, 0.06, 0.3), LAMP, (x * 0.96, 2.97, 4.95), (35, 0, 0), 0.01)
    # Tyre stack and a crate beside the workshop door
    for k in range(3):
        p.torus((-3.6, 1.45, 0.45 + k * 0.28), (0, 0, 1), 0.36, 0.13, DARK, seg=18, sides=8)
    p.box((0.8, 0.6, 0.6), ORANGE, (3.5, 1.4, 0.6), bevel=0.04)

    # Gantry: two legs on bogies and the beam, runs along the rails (pivot at pad centre, rail height)
    gantry = Part('Gantry', (0, -0.9, 0.7))
    gantry.matrix = at(0, -0.9, 0.7)
    for x in (-3.85, 3.85):
        gantry.box((0.72, 1.1, 0.42), YELLOW, (x, 0, 0.32), bevel=0.05)
        for y in (-0.35, 0.35):
            gantry.cyl((x - 0.38, y, 0.14), (x + 0.38, y, 0.14), 0.15, DARK, seg=12)
        gantry.box((0.42, 0.55, 3.4), YELLOW, (x, 0, 2.2), bevel=0.04)
        for k in range(4):
            gantry.box((0.44, 0.57, 0.12), DARK, (x, 0, 1.0 + k * 0.7), bevel=0.01)
        gantry.box((0.75, 0.85, 0.5), DARK, (x, 0, 4.55), bevel=0.04)
        warning_lamp(gantry, x, 0, 4.82, LAMP)
    gantry.box((8.1, 0.6, 0.6), YELLOW, (0, 0, 4.05), bevel=0.05)
    gantry.box((7.6, 0.14, 0.24), TEAM, (0, -0.31, 4.05), bevel=0.02)
    gantry.box((7.2, 0.12, 0.06), METAL, (0, 0, 3.72), bevel=0)

    # Trolley on the beam
    trolley = Part('Trolley', (0, -0.9, 4.35))
    trolley.matrix = at(0, -0.9, 4.35)
    trolley.box((1.1, 0.95, 0.5), DARK, (0, 0, 0.05), bevel=0.05)
    trolley.box((1.0, 0.85, 0.12), YELLOW, (0, 0, 0.36), bevel=0.03)
    trolley.cyl((0.35, -0.5, 0.1), (0.35, -0.5, 0.45), 0.08, LAMP, seg=8)

    # Welding arm hanging from the trolley: turntable, upper arm, angled forearm, torch
    arm = Part('Arm', (0, -0.9, 4.1))
    arm.matrix = at(0, -0.9, 4.1)
    arm.cyl((0, 0, 0), (0, 0, -0.22), 0.32, METAL, seg=14, bevel=0.03)
    arm.box((0.28, 0.28, 1.4), YELLOW, (0, 0, -0.95), bevel=0.04)
    arm.cyl((-0.2, 0, -1.7), (0.2, 0, -1.7), 0.2, DARK, seg=12)
    arm.box((0.22, 0.22, 1.1), YELLOW, (0, -0.3, -2.15), (25, 0, 0), 0.03)
    arm.box((0.32, 0.32, 0.36), DARK, (0, -0.55, -2.68), bevel=0.04)
    arm.cyl((0, -0.6, -2.85), (0, -0.6, -3.05), 0.05, LAMP, seg=8)
    arm.cyl((0.12, -0.3, -1.8), (0.12, -0.55, -2.55), 0.03, METAL, seg=6)
    return [p, gantry, trolley, arm], []


# ---- Med bay ----

def med_bay():
    p = Part('Body')
    eco.slab(p, 8, 6, 0.25)
    # Inflatable ward: a half cylinder whose lower half sits under the slab
    p.cyl((-3.4, 0.7, 0.2), (3.4, 0.7, 0.2), 2.0, WHITE, seg=32, bevel=0.15)
    for x in (-3.35, -1.7, 0, 1.7, 3.35):
        p.torus((x, 0.7, 0.2), (1, 0, 0), 2.03, 0.07, FRAME, seg=32, sides=6)
    for s in (-1, 1):
        p.box((0.12, 3.0, 1.1), PANEL, (s * 3.45, 0.7, 1.0), bevel=0.03)
    # Entrance tent with a red cross, stretchers outside
    p.box((2.2, 1.8, 2.3), WHITE, (0, -1.6, 1.4), bevel=0.08, segments=3)
    p.box((1.2, 0.06, 1.8), DARK, (0, -2.52, 1.2), bevel=0.03)
    for w, h in ((0.8, 0.26), (0.26, 0.8)):
        p.box((w, 0.05, h), CROSS, (0, -2.55, 2.4 + 0.0), bevel=0.01)
    for w, h in ((1.3, 0.4), (0.4, 1.3)):
        p.box((w, h, 0.05), CROSS, (1.6, 0.7, 2.2), bevel=0.01)
    p.box((2.0, 0.06, 0.22), TEAM, (0, -2.55, 2.85), bevel=0.02)
    for x in (-2.6, -1.6):
        p.box((0.6, 1.8, 0.08), OLIVE, (x, -2.2, 0.62), bevel=0.02)
        for dx in (-0.25, 0.25):
            for dy in (-0.8, 0.8):
                p.cyl((x + dx, -2.2 + dy, 0.25), (x + dx, -2.2 + dy, 0.6), 0.03, METAL, seg=6)
    # Oxygen bottles and a beacon
    for k in range(4):
        p.cyl((2.6 + (k % 2) * 0.32, -2.0 - (k // 2) * 0.32, 0.25), (2.6 + (k % 2) * 0.32, -2.0 - (k // 2) * 0.32, 1.25), 0.13, GREEN if k % 2 else SHELL, seg=10, bevel=0.05)
    p.cyl((-2.8, 2.2, 0.25), (-2.8, 2.2, 3.6), 0.05, METAL, seg=6)

    beacon = Part('Beacon', (-2.8, 2.2, 3.6))
    beacon.matrix = at(-2.8, 2.2, 3.6)
    beacon.cyl((0, 0, 0), (0, 0, 0.25), 0.14, CROSS, seg=12, bevel=0.03)
    beacon.box((0.3, 0.06, 0.16), LAMP, (0, -0.13, 0.12), bevel=0.01)
    return [p, beacon], []


# ---- Missile turret ----

HEAD = Vector((0, 0, 2.2))
LAUNCHER = Vector((0, 0.1, 0.75))


def missile_turret():
    p = Part('Body')
    p.cyl((0, 0, -0.8), (0, 0, 0.3), 1.75, CONCRETE, seg=8, bevel=0.1)
    p.cyl((0, 0, 0.3), (0, 0, 0.36), 1.6, FRAME, seg=8, bevel=0.02)
    p.cyl((0, 0, 0.36), (0, 0, 2.0), 1.0, ARMOR, r1=0.8, seg=8, bevel=0.06)
    p.cyl((0, 0, 1.35), (0, 0, 1.55), 0.93, TEAM, r1=0.89, seg=8, bevel=0.02)
    p.cyl((0, 0, 1.95), (0, 0, 2.15), 0.85, DARK, seg=24, bevel=0.03)
    for i in range(10):
        a = i / 10 * math.tau
        p.box((0.36, 0.12, 0.03), HAZARD[i % 2], (math.cos(a) * 1.5, math.sin(a) * 1.5, 0.31), (0, 0, math.degrees(a) + 90), 0)
    p.box((0.7, 0.5, 0.9), OLIVE, (0.95, 0.6, 0.8), (0, 0, 30), 0.04)

    head = Part('Head', tuple(HEAD))
    head.matrix = at(*HEAD)
    head.cyl((0, 0, 0), (0, 0, 0.15), 0.75, FRAME, seg=24, bevel=0.03)
    for s in (-1, 1):
        head.box((0.18, 0.9, 1.1), ARMOR, (s * 0.95, 0.1, 0.65), bevel=0.04)
    head.box((1.7, 0.5, 0.3), ARMOR, (0, 0.5, 0.3), bevel=0.04)
    head.box((0.4, 0.4, 0.35), DARK, (0, 0.6, 0.62), bevel=0.04)
    head.cyl((0.0, 0.42, 0.75), (0.0, 0.38, 0.75), 0.1, LED, seg=12)
    head.cyl((0, 0.6, 0.8), (0, 0.6, 1.5), 0.02, METAL, seg=6)
    head.sphere((0, 0.6, 1.52), 0.03, RED, 8, 6)

    launcher = Part('Launcher', tuple(HEAD + LAUNCHER))
    launcher.matrix = at(*(HEAD + LAUNCHER))
    for s in (-1, 1):
        launcher.box((0.66, 1.3, 0.66), MIL, (s * 0.48, -0.2, 0), bevel=0.05)
        launcher.box((0.68, 0.06, 0.68), FRAME, (s * 0.48, -0.88, 0), bevel=0.02)
        for i in range(2):
            for k in range(2):
                c = (s * 0.48 + (i - 0.5) * 0.3, -0.9, (k - 0.5) * 0.3)
                launcher.cyl(c, (c[0], -0.93, c[2]), 0.1, DARK, seg=10)
                launcher.sphere((c[0], -0.88, c[2]), 0.08, RED, 8, 5)
        launcher.box((0.68, 1.0, 0.08), TEAM, (s * 0.48, -0.2, 0.35), bevel=0.01)
    launcher.cyl((-0.85, 0, 0), (0.85, 0, 0), 0.12, METAL, seg=12)
    return [p, head, launcher], []


# ---- Sensor mast ----

def sensor_mast():
    p = Part('Body')
    p.cyl((0, 0, -0.8), (0, 0, 0.3), 1.2, CONCRETE, seg=8, bevel=0.08)
    lattice(p, Vector((0, 0, 0.3)), Vector((0, 0, 10.4)), 0.42, 9, FRAME)
    p.box((1.2, 1.2, 0.18), FRAME, (0, 0, 10.5), bevel=0.03)
    p.box((0.8, 0.7, 1.0), MIL, (0.85, -0.6, 0.8), bevel=0.04)
    p.box((0.6, 0.05, 0.2), TEAM, (0.85, -0.97, 1.05), bevel=0.01)
    for z in (3.5, 7.0):
        p.box((0.9, 0.9, 0.08), YELLOW, (0, 0, z), bevel=0.01)
    for k in range(3):
        a = k / 3 * math.tau
        p.tube([(0, 0, 9.5), (math.cos(a) * 3.6, math.sin(a) * 3.6, 0.25)], 0.015, METAL, seg=4)
        p.cyl((math.cos(a) * 3.6, math.sin(a) * 3.6, 0.0), (math.cos(a) * 3.6, math.sin(a) * 3.6, 0.3), 0.12, DARK, seg=8)
    warning_lamp(p, 0, 0, 12.1)
    p.cyl((0, 0, 10.6), (0, 0, 12.1), 0.05, METAL, seg=6)

    radar = Part('Radar', (0, 0, 10.6))
    radar.matrix = at(0, 0, 10.6)
    radar.cyl((0, 0, 0), (0, 0, 0.3), 0.3, DARK, seg=14, bevel=0.03)
    radar.box((3.0, 0.2, 0.75), SHELL, (0, -0.2, 0.75), (-12, 0, 0), 0.04)
    radar.box((3.0, 0.06, 0.12), TEAM, (0, -0.32, 0.4), (-12, 0, 0), 0.01)
    radar.box((2.8, 0.04, 0.6), DARK, (0, -0.32, 0.77), (-12, 0, 0), 0.01)
    radar.box((0.2, 0.5, 0.3), FRAME, (0, 0.1, 0.4), bevel=0.02)
    return [p, radar], []


# ---- Shelter ----

def shelter():
    p = Part('Body')
    # Half-buried bunker: regolith berm, concrete roof, firing slits
    p.box((8.0, 6.0, 1.4), CONCRETE, (0, 0, -0.2), bevel=0.15)
    p.box((6.6, 4.6, 2.3), CONCRETE, (0, 0, 1.4), bevel=0.25, taper=(0.9, 0.86), segments=3)
    p.box((6.0, 4.0, 0.3), ROOF, (0, 0, 2.65), bevel=0.08)
    for s in (-1, 1):
        p.box((7.6, 1.1, 1.3), mil.REGOLITH, (0, s * 2.6, 0.55), bevel=0.35, taper=(0.95, 0.55), segments=3)
        p.box((1.1, 5.6, 1.3), mil.REGOLITH2, (s * 3.6, 0, 0.55), bevel=0.35, taper=(0.55, 0.95), segments=3)
    for x in (-2.0, 0.0, 2.0):
        p.box((1.2, 0.3, 0.22), INSIDE, (x, -2.1, 1.85), bevel=0.04)
        p.box((1.4, 0.4, 0.1), FRAME, (x, -2.15, 2.03), bevel=0.02)
    for y in (-1.0, 1.0):
        p.box((0.3, 1.2, 0.22), INSIDE, (-3.05, y, 1.85), bevel=0.04)
        p.box((0.3, 1.2, 0.22), INSIDE, (3.05, y, 1.85), bevel=0.04)
    # Entrance trench at the back
    p.box((1.6, 1.2, 1.5), DARK, (1.8, 2.6, 0.9), bevel=0.05)
    p.box((1.8, 1.3, 0.15), FRAME, (1.8, 2.6, 1.7), bevel=0.03)
    p.box((2.2, 0.08, 0.3), TEAM, (0, -2.05, 2.45), bevel=0.02)
    mil.sandbags(p, (-3.7, -3.0), (-1.2, -3.0), 2)
    mil.sandbags(p, (1.2, -3.0), (3.7, -3.0), 2)
    p.cyl((-2.2, 1.0, 2.8), (-2.2, 1.0, 3.5), 0.18, FRAME, seg=10, bevel=0.03)
    p.cyl((-2.2, 1.0, 3.5), (-2.2, 1.0, 3.6), 0.25, DARK, seg=10)
    p.cyl((2.0, 0.6, 2.8), (2.0, 0.6, 3.4), 0.03, METAL, seg=6)

    hatch = Part('Hatch', (0, 0.4, 2.82))
    hatch.matrix = at(0, 0.4, 2.82)
    hatch.cyl((0, 0, 0), (0, 0, 0.12), 0.55, ARMOR, seg=16, bevel=0.03)
    hatch.box((0.6, 0.08, 0.06), YELLOW, (0, 0, 0.14), bevel=0.01)
    return [p, hatch], []


# ---- Minefield ----

def minefield():
    p = Part('Body')
    p.dust_height = None
    for k, (x, y) in enumerate(((-1.2, -1.1), (0.9, -1.3), (-0.2, 0.0), (1.3, 0.6), (-1.3, 1.1), (0.4, 1.4))):
        p.cyl((x, y, -0.1), (x, y, 0.05), 0.36, SAND, seg=12, bevel=0.03)
        p.cyl((x, y, 0.0), (x, y, 0.1), 0.26, OLIVE, seg=12, bevel=0.02)
        p.cyl((x, y, 0.1), (x, y, 0.13), 0.07, DARK, seg=8)
        p.sphere((x, y, 0.14), 0.025, RED, 6, 4)
    for x, y in ((-1.9, -1.9), (1.9, -1.9), (1.9, 1.9), (-1.9, 1.9)):
        p.cyl((x, y, -0.2), (x, y, 0.9), 0.025, METAL, seg=5)
        p.box((0.32, 0.02, 0.22), YELLOW, (x + 0.17, y, 0.76), bevel=0)
        p.box((0.12, 0.025, 0.12), DARK, (x + 0.17, y, 0.76), (0, 45, 0), 0)
    return [p], []


# ---- Forward base (an unfolded Mobile Outpost) ----

def forward_base():
    p = Part('Body')
    # Vehicle chassis on stabiliser feet, container in the middle
    p.box((3.2, 6.0, 0.6), FRAME, (0, 0, 0.85), bevel=0.05)
    for x in (-1.5, 1.5):
        for y in (-2.0, 0.0, 2.0):
            p.cyl((x * 1.18, y, 0.65), (x * 1.18 + (0.25 if x > 0 else -0.25), y, 0.65), 0.6, DARK, seg=16, bevel=0.06)
            p.cyl((x * 1.18 + (0.27 if x > 0 else -0.27), y, 0.65), (x * 1.18 + (0.3 if x > 0 else -0.3), y, 0.65), 0.28, METAL, seg=12)
    for x, y in ((-2.2, -2.6), (2.2, -2.6), (-2.2, 2.6), (2.2, 2.6)):
        p.box((1.2, 0.3, 0.25), YELLOW, (x * 0.7, y, 0.9), (0, 0, 0), 0.03)
        p.cyl((x, y, 0.95), (x, y, 0.1), 0.1, METAL, seg=8)
        p.cyl((x, y, 0.1), (x, y, 0.0), 0.35, DARK, seg=12, bevel=0.02)
    p.box((3.0, 4.2, 2.0), MIL, (0, 0.4, 2.15), bevel=0.06, segments=3)
    p.box((3.1, 4.3, 0.12), FRAME, (0, 0.4, 3.2), bevel=0.02)
    p.box((2.9, 1.4, 1.5), MIL2, (0, -2.4, 1.85), bevel=0.08, taper=(1, 0.8))
    p.box((2.4, 0.06, 0.6), WINDOW, (0, -3.12, 2.1), (-10, 0, 0), 0.02)
    p.box((3.06, 4.0, 0.2), TEAM, (0, 0.4, 2.7), bevel=0.02)
    # Antenna and a drop-off chute
    p.cyl((1.2, 2.2, 3.25), (1.2, 2.2, 4.4), 0.05, METAL, seg=6)
    warning_lamp(p, 1.2, 2.2, 4.4)
    p.box((1.2, 0.9, 1.2), DARK, (-1.9, 1.6, 1.3), (0, 0, 0), 0.04)
    p.box((0.9, 1.1, 0.08), FRAME, (-2.3, 1.6, 0.6), (0, -30, 0), 0.02)

    panels = []
    for name, s in (('WingL', 1), ('WingR', -1)):
        wing = Part(name, (s * 1.5, 0.4, 3.2))
        wing.matrix = at(s * 1.5, 0.4, 3.2)
        wing.box((2.2, 3.6, 0.08), FRAME, (s * 1.1, 0, 0), bevel=0.02)
        for k in range(3):
            wing.box((0.66, 3.4, 0.03), SOLAR, (s * (0.4 + k * 0.7), 0, 0.05), bevel=0.005)
        panels.append(wing)
    mast = Part('Mast', (0, 0.4, 3.25))
    mast.matrix = at(0, 0.4, 3.25)
    mast.cyl((0, 0, 0), (0, 0, 1.4), 0.12, METAL, seg=10)
    mast.cyl((0, 0, 1.4), (0, 0, 1.5), 0.3, DARK, seg=12)
    mast.lathe([(0.0, 0.0), (0.25, 0.02), (0.5, 0.12), (0.49, 0.14), (0.24, 0.06), (0.0, 0.04)], SHELL, (0, -0.1, 1.55), seg=18, axis=(0, -0.6, 0.8))
    return [p, mast] + panels, []


BUILDERS = {
    'Reactor': (reactor, 1.0), 'GeothermalPlant': (geothermal_plant, 1.0),
    'AutoDrill': (auto_drill, 0.6), 'SupplyPad': (supply_pad, 0.8),
    'DroneHangar': (drone_hangar, 1.0), 'RepairBay': (repair_bay, 1.0), 'MedBay': (med_bay, 0.9),
    'MissileTurret': (missile_turret, 0.6), 'SensorMast': (sensor_mast, 0.6), 'Shelter': (shelter, 0.9),
    'Minefield': (minefield, 0.3), 'ForwardBase': (forward_base, 0.9),
}

if __name__ == '__main__':
    eco.BUILDERS.update(mil.BUILDERS)
    eco.BUILDERS.update(BUILDERS)
    eco.main()
