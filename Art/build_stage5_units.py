"""Builds the vehicles, the robot dog and the drones of stage 5:
blender --background --factory-startup --python build_stage5_units.py -- NAME OUTPUT_FOLDER [PREVIEW [ICONS]]

NAME: ArtilleryRover, TransportRover, SiegeTank, MobileOutpost, SecurityMech,
      ReconDrone, StrikeDrone, CargoDrone, DroneSwarm
The front is -Y. Moving parts are separate objects with their pivot as origin; Unity animates them.
Wheeled vehicles use the Scout Rover's wheel and arm names (Wheel_FL ... Arm_BR), so the same suspension code drives them.
Drones are built around their centre of mass at the origin; the game lifts them to flight height.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector

import build_rover as scout
import marslib as lib
from build_rover import FRAME, GLASS, HULL, HULL2, LAMP, METAL, OLIVE, ORANGE, RUBBER, SOLAR, TAIL, TEAM, WARM, CYAN
from marslib import Mat, Part, at, rot

ARMOR = Mat((0.30, 0.31, 0.33), 0.5, 0.25, dust=0.8, wear=0.55)
DARK = Mat((0.12, 0.12, 0.13), 0.45, 0.3, dust=0.6)
HAZARD = Mat((0.95, 0.55, 0.08), 0.45, 0.1, dust=0.6)
STRIPE_DARK = Mat((0.14, 0.14, 0.15), 0.4, 0.1, dust=0.6)
RED = Mat((1.0, 0.16, 0.08), 0.7, glow=3.0, dust=0.0)
GREEN = Mat((0.3, 1.0, 0.45), 0.7, glow=2.2, dust=0.0)
ROTOR = Mat((0.20, 0.21, 0.23), 0.5, 0.4, dust=0.3)
SANDBAG = Mat((0.62, 0.55, 0.42), 0.1, dust=0.9)
WELD = Mat((0.55, 0.85, 1.0), 0.8, glow=3.2, dust=0.0)


def wheels(parts, axles, track):
    for axle, y in axles.items():
        for side_name, x in (('L', track), ('R', -track)):
            parts.append(scout.wheel(f'Wheel_{axle}{side_name}', x, y))
            parts.append(scout.arm(f'Arm_{axle}{side_name}', x, y))


def chassis(p, length, width, z=0.83):
    """Frame rails and cross tubes every wheeled vehicle stands on."""
    p.box((width, length, 0.2), FRAME, (0, 0, z), bevel=0.04)
    for s in (-1, 1):
        p.box((0.12, length + 0.15, 0.16), METAL, (s * (width / 2 + 0.02), 0, z + 0.07), bevel=0.03)
    for y in (-length * 0.3, 0, length * 0.3):
        p.cyl((-width / 2 - 0.05, y, z - 0.03), (width / 2 + 0.05, y, z - 0.03), 0.05, METAL, seg=10)


def headlights(p, y, z, x=0.62):
    for s in (-1, 1):
        p.box((0.24, 0.08, 0.14), FRAME, (s * x, y, z), bevel=0.02)
        p.box((0.2, 0.03, 0.1), LAMP, (s * x, y - 0.045, z), bevel=0.01)


def taillights(p, y, z, x=0.7):
    for s in (-1, 1):
        p.box((0.16, 0.04, 0.08), TAIL, (s * x, y, z), bevel=0.01)


def cab(p, y0, y1, width, mat=HULL, glass=None):
    """Driver's cab at the front: sloped windscreen, side windows, roof light."""
    p.prism([(y0, 0.95), (y0 - 0.05, 1.25), (y0 + 0.45, 1.95), (y1, 1.98), (y1, 0.95)], width, mat, bevel=0.06, inset=0.1, segments=3)
    if glass is not None:
        glass.prism([(y0 + 0.02, 1.3), (y0 + 0.42, 1.88), (y0 + 0.75, 1.88), (y0 + 0.75, 1.3)], width - 0.2, GLASS, bevel=0.02, inset=0.06)
    for s in (-1, 1):
        p.box((0.03, (y1 - y0) * 0.45, 0.32), WARM, (s * (width / 2 - 0.04), (y0 + y1) / 2 + 0.15, 1.55), bevel=0.01)
        p.box((0.035, y1 - y0 + 0.1, 0.12), TEAM, (s * (width / 2 - 0.03), (y0 + y1) / 2, 1.18), bevel=0.01)
    p.box((0.5, 0.12, 0.08), HAZARD, (0, (y0 + y1) / 2 + 0.2, 2.02), bevel=0.02)


# ---- Artillery Rover ----

ART_TURRET = Vector((0, 0.75, 1.55))


def artillery_rover():
    parts = []
    p, g = Part('Body'), Part('Glass')
    chassis(p, 4.6, 1.5)
    cab(p, -2.35, -0.9, 1.9, HULL, g)
    headlights(p, -2.38, 1.05)
    # Ammunition lockers on both flanks, turntable base at the back
    for s in (-1, 1):
        p.box((0.36, 2.0, 0.55), OLIVE, (s * 0.88, 0.75, 1.2), bevel=0.04)
        for k in range(4):
            p.box((0.04, 0.4, 0.42), FRAME, (s * 1.07, 0.05 + k * 0.48, 1.2), bevel=0.01)
        p.box((0.04, 1.9, 0.1), TEAM, (s * 1.07, 0.75, 1.42), bevel=0.01)
    p.box((1.5, 2.3, 0.4), HULL2, (0, 0.8, 1.1), bevel=0.05)
    p.cyl((0, ART_TURRET.y, 1.3), (0, ART_TURRET.y, 1.55), 0.72, FRAME, seg=24, bevel=0.03)
    taillights(p, 2.33, 1.05)
    for i in range(3):
        p.cyl((-0.3 + i * 0.3, 2.2, 1.3), (-0.3 + i * 0.3, 2.2, 1.75), 0.09, ORANGE, seg=10, bevel=0.03)
        p.cyl((-0.3 + i * 0.3, 2.2, 1.75), (-0.3 + i * 0.3, 2.2, 1.88), 0.09, METAL, r1=0.02, seg=10)
    parts += [p, g]
    wheels(parts, {'F': -1.65, 'M': 0.0, 'B': 1.65}, 1.25)

    # Stabiliser legs at the rear swing down when the gun braces
    for name, s in (('Leg_BL', 1), ('Leg_BR', -1)):
        leg = Part(name, (s * 0.85, 2.15, 1.0))
        leg.matrix = at(s * 0.85, 2.15, 1.0)
        leg.box((0.18, 0.18, 1.0), HAZARD, (s * 0.1, 0.2, -0.0), (40, 0, 0), 0.03)
        leg.cyl((s * 0.1, 0.52, -0.38), (s * 0.1, 0.55, -0.45), 0.2, DARK, seg=10, bevel=0.03)
        parts.append(leg)

    turret = Part('Turret', tuple(ART_TURRET))
    turret.matrix = at(*ART_TURRET)
    turret.cyl((0, 0, 0), (0, 0, 0.18), 0.68, FRAME, seg=24, bevel=0.03)
    for s in (-1, 1):
        turret.box((0.14, 1.3, 0.9), ARMOR, (s * 0.5, 0.05, 0.6), bevel=0.04)
        turret.box((0.15, 1.0, 0.1), TEAM, (s * 0.5, 0.05, 0.95), bevel=0.01)
    turret.box((0.86, 0.5, 0.5), ARMOR, (0, 0.55, 0.45), bevel=0.04)
    turret.box((0.5, 0.3, 0.35), DARK, (0.2, -0.45, 0.35), bevel=0.03)
    turret.cyl((0.2, -0.6, 0.38), (0.2, -0.63, 0.38), 0.07, CYAN, seg=12)
    gun = Part('Gun', tuple(ART_TURRET + Vector((0, -0.05, 0.6))))
    gun.matrix = at(*(ART_TURRET + Vector((0, -0.05, 0.6))))
    gun.cyl((-0.42, 0, 0), (0.42, 0, 0), 0.2, METAL, seg=16)
    gun.box((0.6, 1.0, 0.5), ARMOR, (0, 0.15, 0), bevel=0.05)
    gun.cyl((0, -0.3, 0), (0, -3.3, 0), 0.12, METAL, r1=0.1, seg=16)
    gun.cyl((0, -0.45, 0), (0, -1.2, 0), 0.18, FRAME, seg=16, bevel=0.03)
    gun.cyl((0, -3.2, 0), (0, -3.6, 0), 0.17, DARK, seg=16, bevel=0.03)
    for k in range(4):
        gun.box((0.38, 0.05, 0.12), DARK, (0, -3.3 - k * 0.08, 0), bevel=0.01)
    for s in (-1, 1):
        gun.cyl((s * 0.22, 0.3, 0.2), (s * 0.18, -1.1, 0.12), 0.05, METAL, seg=8)
    parts += [turret, gun]
    return parts


# ---- Transport Rover ----

def transport_rover():
    parts = []
    p, g = Part('Body'), Part('Glass')
    chassis(p, 4.8, 1.5)
    cab(p, -2.45, -1.1, 2.1, HULL, g)
    headlights(p, -2.48, 1.05, 0.7)
    # Passenger module: tall box with a row of windows and roof rails
    p.box((2.3, 3.4, 1.6), HULL, (0, 0.65, 1.75), bevel=0.1, segments=3)
    p.box((2.35, 3.3, 0.14), TEAM, (0, 0.65, 1.3), bevel=0.02)
    for s in (-1, 1):
        for k in range(4):
            p.box((0.04, 0.48, 0.34), WARM, (s * 1.15, -0.45 + k * 0.72, 2.0), bevel=0.03)
            p.box((0.05, 0.56, 0.06), FRAME, (s * 1.16, -0.45 + k * 0.72, 2.2), bevel=0.01)
        p.cyl((s * 0.95, -0.9, 2.62), (s * 0.95, 2.2, 2.62), 0.035, METAL, seg=8)
        for y in (-0.9, 0.6, 2.2):
            p.cyl((s * 0.95, y, 2.55), (s * 0.95, y, 2.62), 0.03, METAL, seg=6)
    p.box((1.0, 0.8, 0.2), DARK, (0, 0.2, 2.62), bevel=0.03)
    p.box((0.5, 0.4, 0.3), OLIVE, (-0.5, 1.6, 2.7), bevel=0.03)
    p.box((0.5, 0.4, 0.3), ORANGE, (0.2, 1.7, 2.7), bevel=0.03)
    taillights(p, 2.38, 1.2, 0.95)
    for s in (-1, 1):
        p.box((0.12, 0.08, 1.4), HAZARD, (s * 1.02, 2.38, 1.75), bevel=0.01)
    parts += [p, g]
    wheels(parts, {'F': -1.7, 'M': 0.0, 'B': 1.7}, 1.28)

    ramp = Part('Ramp', (0, 2.36, 0.98))
    ramp.matrix = at(0, 2.36, 0.98)
    ramp.box((1.7, 0.12, 1.5), HULL2, (0, 0.05, 0.75), bevel=0.04)
    for k in range(5):
        ramp.box((1.5, 0.04, 0.05), FRAME, (0, -0.03, 0.2 + k * 0.28), bevel=0.01)
    ramp.box((1.6, 0.05, 0.12), TEAM, (0, 0.12, 1.3), bevel=0.01)
    parts.append(ramp)
    return parts


# ---- Siege Tank (Solar Union) ----

SIEGE_TURRET = Vector((0, 0.35, 1.75))


def siege_tank():
    parts = []
    p = Part('Body')
    chassis(p, 5.0, 1.7, 0.85)
    # Sloped armour hull with bolted skirts and sandbags on the rear deck
    p.prism([(-2.7, 0.95), (-2.55, 1.45), (-1.6, 1.8), (2.4, 1.8), (2.6, 1.4), (2.55, 0.95)], 2.4, ARMOR, bevel=0.06, inset=0.12, segments=3)
    for s in (-1, 1):
        p.box((0.1, 4.6, 0.55), ARMOR, (s * 1.62, 0.0, 1.35), (0, s * -6, 0), 0.03)
        for k in range(8):
            p.bolts([(s * 1.68, -2.0 + k * 0.57, 1.5)], (s, 0, 0), 0.04, METAL)
        p.box((0.06, 4.4, 0.12), TEAM, (s * 1.66, 0.0, 1.2), (0, s * -6, 0), 0.01)
    for k in range(6):
        p.box((0.32, 0.12, 0.05), HAZARD if k % 2 else STRIPE_DARK, (-0.8 + k * 0.32, -2.62, 1.2), (60, 0, 0), 0.005)
    headlights(p, -2.68, 1.15, 0.85)
    taillights(p, 2.6, 1.15, 0.85)
    for x in (-0.75, -0.15, 0.45):
        p.box((0.58, 0.34, 0.22), SANDBAG, (x, 2.2, 1.92), (0, 0, (x * 37) % 7 - 3), 0.08)
    p.cyl((0, SIEGE_TURRET.y, 1.75), (0, SIEGE_TURRET.y, 1.8), 1.0, FRAME, seg=24)
    parts.append(p)
    wheels(parts, {'F': -1.8, 'M': 0.0, 'B': 1.8}, 1.42)

    turret = Part('Turret', tuple(SIEGE_TURRET))
    turret.matrix = at(*SIEGE_TURRET)
    turret.prism([(-1.2, 0.05), (-1.25, 0.45), (-0.8, 0.95), (0.9, 1.0), (1.3, 0.6), (1.3, 0.05)], 1.9, ARMOR, bevel=0.06, inset=0.25, segments=3)
    turret.box((1.92, 0.5, 0.14), TEAM, (0, 0.2, 0.75), bevel=0.02)
    for s in (-1, 1):
        for k in range(3):
            turret.bolts([(s * 0.86, -0.6 + k * 0.6, 0.55)], (s, 0, 0.3), 0.045, METAL)
    turret.box((0.5, 0.5, 0.3), DARK, (0.55, 0.3, 1.1), bevel=0.04)
    turret.cyl((0.55, 0.05, 1.12), (0.55, 0.02, 1.12), 0.08, CYAN, seg=12)
    turret.cyl((-0.5, 0.7, 1.0), (-0.5, 0.7, 2.2), 0.025, METAL, seg=6)
    gun = Part('Gun', tuple(SIEGE_TURRET + Vector((0, -1.05, 0.5))))
    gun.matrix = at(*(SIEGE_TURRET + Vector((0, -1.05, 0.5))))
    gun.box((0.8, 0.5, 0.6), ARMOR, (0, 0.1, 0), bevel=0.05)
    gun.cyl((0, -0.1, 0), (0, -2.6, 0), 0.2, METAL, r1=0.17, seg=18)
    gun.cyl((0, -0.6, 0), (0, -1.1, 0), 0.26, FRAME, seg=18, bevel=0.03)
    gun.cyl((0, -2.5, 0), (0, -3.0, 0), 0.3, DARK, seg=18, bevel=0.04)
    for s in (-1, 1):
        gun.box((0.14, 0.35, 0.3), DARK, (s * 0.3, -2.75, 0), bevel=0.02)
    parts += [turret, gun]
    return parts


# ---- Mobile Outpost (Solar Union) ----

def mobile_outpost():
    parts = []
    p, g = Part('Body'), Part('Glass')
    chassis(p, 5.2, 1.6)
    cab(p, -2.6, -1.3, 2.3, HULL2, g)
    headlights(p, -2.63, 1.05, 0.8)
    p.box((2.5, 3.6, 1.8), HULL2, (0, 0.6, 1.9), bevel=0.08, segments=3)
    p.box((2.55, 3.5, 0.16), TEAM, (0, 0.6, 1.5), bevel=0.02)
    for s in (-1, 1):
        for k in range(3):
            p.box((0.05, 0.9, 1.2), FRAME, (s * 1.25, -0.6 + k * 1.2, 1.95), bevel=0.02)
        p.box((0.2, 0.6, 0.25), HAZARD, (s * 1.2, -1.15, 1.0), bevel=0.02)
        p.box((0.2, 0.6, 0.25), HAZARD, (s * 1.2, 2.35, 1.0), bevel=0.02)
    for x, y in ((-1.15, -1.15), (1.15, -1.15), (-1.15, 2.35), (1.15, 2.35)):
        p.cyl((x, y, 0.95), (x, y, 0.45), 0.08, METAL, seg=8)
        p.cyl((x, y, 0.45), (x, y, 0.4), 0.24, DARK, seg=10)
    taillights(p, 2.42, 1.15, 1.0)
    parts += [p, g]
    wheels(parts, {'F': -1.85, 'M': 0.0, 'B': 1.85}, 1.35)

    # Folded solar wings lie on the roof, the dish mast is retracted
    for name, s in (('WingL', 1), ('WingR', -1)):
        wing = Part(name, (s * 1.25, 0.6, 2.8))
        wing.matrix = at(s * 1.25, 0.6, 2.8) @ rot(0, s * -178, 0)
        wing.box((1.2, 3.3, 0.06), FRAME, (s * 0.62, 0, 0), bevel=0.02)
        for k in range(2):
            wing.box((0.52, 3.1, 0.03), SOLAR, (s * (0.32 + k * 0.6), 0, 0.04), bevel=0.005)
        parts.append(wing)
    mast = Part('Mast', (0, 1.9, 2.8))
    mast.matrix = at(0, 1.9, 2.8)
    mast.cyl((0, 0, 0), (0, 0, 0.4), 0.12, METAL, seg=10)
    mast.cyl((0, 0, 0.4), (0, 0, 0.5), 0.25, DARK, seg=12)
    mast.lathe([(0.0, 0.0), (0.22, 0.02), (0.44, 0.11), (0.43, 0.13), (0.21, 0.05), (0.0, 0.04)], HULL, (0, -0.1, 0.55), seg=18, axis=(0, -0.6, 0.8))
    parts.append(mast)
    return parts


# ---- Security Mech (Tharsis): four-legged robot dog with a rotary gun ----

HIPS = {'FL': (0.55, -0.85), 'FR': (-0.55, -0.85), 'BL': (0.55, 0.85), 'BR': (-0.55, 0.85)}
HIP_Z = 1.25
THIGH = 0.72
SHIN = 0.78
MECH_HEAD = Vector((0, -1.02, 1.42))
# The rotary gun rides on a turret ring on the back; the head is only a sensor head
MECH_TURRET = Vector((0, 0.2, 1.79))
MECH_GUN = MECH_TURRET + Vector((0, -0.05, 0.42))


def security_mech():
    parts = []
    p = Part('Body')
    # Torso: armoured capsule with a spine, battery packs and a tail antenna
    p.box((0.95, 2.1, 0.55), HULL, (0, 0, 1.42), bevel=0.18, segments=4, taper=(0.92, 0.95))
    p.box((0.7, 1.8, 0.12), DARK, (0, 0, 1.73), bevel=0.04)
    p.box((0.98, 1.4, 0.12), TEAM, (0, 0.1, 1.38), bevel=0.04)
    for s in (-1, 1):
        p.box((0.12, 0.9, 0.3), OLIVE, (s * 0.52, 0.25, 1.4), bevel=0.04)
        p.box((0.04, 0.5, 0.06), GREEN, (s * 0.585, 0.25, 1.45), bevel=0.01)
        p.cyl((s * 0.5, HIPS['FL'][1], HIP_Z), (s * 0.66, HIPS['FL'][1], HIP_Z), 0.17, FRAME, seg=14, bevel=0.03)
        p.cyl((s * 0.5, HIPS['BL'][1], HIP_Z), (s * 0.66, HIPS['BL'][1], HIP_Z), 0.17, FRAME, seg=14, bevel=0.03)
    p.tube([(0, 1.05, 1.6), (0, 1.25, 1.9), (0, 1.3, 2.3)], [0.03, 0.02, 0.012], METAL, seg=6)
    p.sphere((0, 1.3, 2.32), 0.035, RED, 8, 5)
    p.box((0.45, 0.3, 0.25), DARK, (0, -0.95, 1.5), bevel=0.05)
    parts.append(p)

    for leg, (x, y) in HIPS.items():
        s = 1 if x > 0 else -1
        hip = Vector((x + s * 0.16, y, HIP_Z))
        upper = Part(f'Upper_{leg}', tuple(hip))
        upper.matrix = at(*hip)
        knee = Vector((0, 0.2, -THIGH))
        tilt = math.degrees(math.atan2(knee.y, THIGH))
        # Hip motor, a thick thigh shell and the knee motor
        upper.cyl((-s * 0.04, 0, 0), (s * 0.14, 0, 0), 0.2, HULL, seg=20, bevel=0.04)
        upper.cyl((s * 0.14, 0, 0), (s * 0.16, 0, 0), 0.12, DARK, seg=16)
        upper.box((0.17, 0.27, THIGH * 0.85), HULL, (s * 0.04, knee.y * 0.5, -THIGH * 0.48), (tilt, 0, 0), 0.07, (0.8, 0.75), segments=2)
        upper.box((0.18, 0.06, 0.26), TEAM, (s * 0.04, knee.y * 0.5 - 0.13, -THIGH * 0.42), (tilt, 0, 0), 0.02)
        upper.cyl((-s * 0.06, knee.y, knee.z), (s * 0.12, knee.y, knee.z), 0.11, FRAME, seg=16, bevel=0.03)
        lower = Part(f'Lower_{leg}', tuple(hip + knee))
        lower.matrix = at(*(hip + knee))
        foot = Vector((0, -0.2, -SHIN))
        bend = math.degrees(math.atan2(foot.y, SHIN))
        lower.box((0.1, 0.13, SHIN * 0.92), HULL2, (s * 0.03, foot.y * 0.5, -SHIN * 0.48), (bend, 0, 0), 0.04, (0.7, 0.7), segments=2)
        lower.box((0.03, 0.08, SHIN * 0.4), DARK, (s * 0.085, foot.y * 0.45, -SHIN * 0.45), (bend, 0, 0), 0.01)
        lower.sphere(tuple(foot + Vector((s * 0.03, 0, 0.05))), (0.09, 0.1, 0.08), RUBBER, 14, 7)
        parts += [upper, lower]

    head = Part('Head', tuple(MECH_HEAD))
    head.matrix = at(*MECH_HEAD)
    # Sensor block: rounded housing, flat front face with a camera strip and a lens, guard bars below
    head.box((0.7, 0.42, 0.44), HULL, (0, -0.12, 0.08), bevel=0.12, segments=3, taper=(0.92, 0.9))
    head.box((0.56, 0.04, 0.3), DARK, (0, -0.335, 0.1), bevel=0.03)
    head.box((0.09, 0.02, 0.22), METAL, (0, -0.36, 0.13), bevel=0.01)
    head.cyl((0, -0.35, 0.2), (0, -0.375, 0.2), 0.035, CYAN, seg=12)
    head.cyl((0, -0.35, 0.06), (0, -0.375, 0.06), 0.03, CYAN, seg=12)
    for s in (-1, 1):
        head.cyl((s * 0.2, -0.35, 0.15), (s * 0.2, -0.375, 0.15), 0.025, LAMP, seg=10)
    # Low bumper under the sensor face
    head.box((0.5, 0.2, 0.12), DARK, (0, -0.22, -0.18), bevel=0.05)
    for s in (-1, 1):
        head.tube([(s * 0.22, -0.3, -0.12), (s * 0.24, -0.38, -0.12), (s * 0.24, -0.38, 0.0)], 0.025, METAL, seg=6)
    head.box((0.72, 0.1, 0.05), TEAM, (0, 0.02, 0.31), bevel=0.015)
    parts.append(head)

    # Turret ring and armoured mount on the back
    turret = Part('Turret', tuple(MECH_TURRET))
    turret.matrix = at(*MECH_TURRET)
    turret.cyl((0, 0, 0), (0, 0, 0.1), 0.36, FRAME, seg=22, bevel=0.02)
    turret.box((0.58, 0.62, 0.26), HULL, (0, 0.05, 0.22), bevel=0.07, segments=2)
    turret.box((0.6, 0.3, 0.06), TEAM, (0, 0.12, 0.36), bevel=0.015)
    for s in (-1, 1):
        turret.box((0.08, 0.36, 0.34), HULL, (s * 0.3, -0.05, 0.44), bevel=0.03)
    # Ammunition drum on the left, belt feeding the gun
    turret.cyl((0.42, 0.2, 0.22), (0.42, -0.08, 0.22), 0.17, OLIVE, seg=16, bevel=0.03)
    turret.cyl((0.42, 0.21, 0.22), (0.42, 0.24, 0.22), 0.12, DARK, seg=14)
    turret.tube([(0.36, -0.05, 0.32), (0.28, -0.12, 0.42), (0.16, -0.12, 0.44)], 0.035, METAL, seg=6)
    turret.sphere((-0.24, 0.3, 0.4), 0.03, RED, 8, 5)
    parts.append(turret)

    gun = Part('Gun', tuple(MECH_GUN))
    gun.matrix = at(*MECH_GUN)
    gun.cyl((0, 0.28, 0), (0, -0.22, 0), 0.15, FRAME, seg=14, bevel=0.03)
    gun.cyl((0, -0.22, 0), (0, -0.3, 0), 0.12, TEAM, seg=14)
    gun.box((0.1, 0.3, 0.1), DARK, (0, 0.05, 0.17), bevel=0.02)
    gun.cyl((0, -0.05, 0.22), (0, -0.25, 0.22), 0.045, DARK, seg=10)
    parts.append(gun)
    barrels = Part('Barrels', tuple(MECH_GUN + Vector((0, -0.6, 0))))
    barrels.matrix = at(*(MECH_GUN + Vector((0, -0.6, 0))))
    for k in range(6):
        a = k / 6 * math.tau
        barrels.cyl((math.cos(a) * 0.07, 0.32, math.sin(a) * 0.07), (math.cos(a) * 0.07, -0.62, math.sin(a) * 0.07), 0.028, METAL, seg=8)
    for y in (0.2, -0.2, -0.52):
        barrels.cyl((0, y, 0), (0, y - 0.05, 0), 0.12, DARK, seg=14)
    parts.append(barrels)
    return parts


# ---- Drones ----

def rotor(name, centre, radius, arm_from=None):
    """Rotor with hub and two blades; spins around its own up axis."""
    part = Part(name, centre)
    part.matrix = at(*centre)
    part.cyl((0, 0, -0.04), (0, 0, 0.05), radius * 0.16, METAL, seg=10, bevel=0.01)
    for k in range(2):
        part.matrix = at(*centre) @ rot(z=k * 180)
        part.box((radius * 0.92, radius * 0.16, 0.02), ROTOR, (radius * 0.5, 0, 0.03), (12, 0, 0), 0.006)
        part.box((radius * 0.12, radius * 0.17, 0.022), TEAM, (radius * 0.9, 0, 0.032), (12, 0, 0), 0.004)
    return part


def drone_frame(p, span, z=0.0, ducts=True):
    """Four arms with ducted rotor rings; returns the rotor centres."""
    centres = []
    for k in range(4):
        a = math.radians(45 + k * 90)
        c = Vector((math.cos(a) * span, math.sin(a) * span, z))
        p.tube([Vector((math.cos(a) * 0.25, math.sin(a) * 0.25, z)), c], 0.05, FRAME, seg=8)
        p.cyl(c - Vector((0, 0, 0.12)), c + Vector((0, 0, 0.03)), 0.08, DARK, seg=10, bevel=0.02)
        if ducts:
            p.torus(c + Vector((0, 0, 0.02)), (0, 0, 1), span * 0.42, 0.035, HULL2, seg=24, sides=6)
        p.sphere(tuple(c - Vector((0, 0, 0.14))), 0.03, GREEN if k < 2 else RED, 8, 5)
        centres.append(c + Vector((0, 0, 0.06)))
    return centres


def recon_drone():
    p = Part('Body')
    p.sphere((0, 0, 0), (0.32, 0.5, 0.18), HULL, 20, 10)
    p.box((0.3, 0.6, 0.06), TEAM, (0, 0.05, 0.15), bevel=0.02)
    centres = drone_frame(p, 0.62)
    # Sensor ball under the nose, long antenna, solar skin on top
    p.cyl((0, -0.32, -0.12), (0, -0.32, -0.2), 0.06, FRAME, seg=10)
    eye = Part('Eye', (0, -0.32, -0.26))
    eye.matrix = at(0, -0.32, -0.26)
    eye.sphere((0, 0, 0), 0.12, DARK, 14, 8)
    eye.cyl((0, -0.1, 0), (0, -0.13, 0), 0.06, CYAN, seg=12)
    p.box((0.22, 0.35, 0.02), SOLAR, (0, 0.1, 0.18), bevel=0.005)
    p.tube([(0, 0.45, 0.05), (0, 0.75, 0.2), (0, 0.95, 0.25)], 0.008, METAL, seg=5)
    return [p, eye] + [rotor(f'Rotor_{i + 1}', c, 0.3) for i, c in enumerate(centres)]


def strike_drone():
    p = Part('Body')
    p.prism([(-0.6, -0.05), (-0.45, 0.15), (0.35, 0.18), (0.55, 0.05), (0.45, -0.15), (-0.4, -0.18)], 0.5, ARMOR, bevel=0.04, inset=0.05)
    p.box((0.52, 0.5, 0.05), TEAM, (0, -0.05, 0.16), bevel=0.02)
    p.box((0.1, 0.06, 0.04), RED, (0, -0.6, 0.02), bevel=0.01)
    centres = drone_frame(p, 0.7)
    for s in (-1, 1):
        # Missile pods under the arms
        p.box((0.06, 0.4, 0.06), FRAME, (s * 0.3, 0, -0.18), bevel=0.01)
        for k in range(2):
            c = (s * (0.36 + k * 0.1), 0.0, -0.26)
            p.cyl((c[0], 0.25, c[2]), (c[0], -0.3, c[2]), 0.045, HULL2, seg=10)
            p.cyl((c[0], -0.3, c[2]), (c[0], -0.4, c[2]), 0.045, ORANGE, r1=0.005, seg=10)
    return [p] + [rotor(f'Rotor_{i + 1}', c, 0.34) for i, c in enumerate(centres)]


def cargo_drone():
    p = Part('Body')
    p.box((0.9, 1.0, 0.3), HULL, (0, 0, 0.05), bevel=0.1, segments=3)
    p.box((0.92, 0.6, 0.05), TEAM, (0, 0, 0.2), bevel=0.02)
    for x in (-0.2, 0.2):
        p.box((0.06, 0.8, 0.03), HAZARD, (x, 0, 0.21), bevel=0.01)
    centres = drone_frame(p, 0.95)
    # Grabber claws and the crate it carries (shown when loaded)
    for s in (-1, 1):
        p.tube([(s * 0.35, 0, -0.1), (s * 0.5, 0, -0.3), (s * 0.42, 0, -0.55)], 0.03, FRAME, seg=6)
    crate = Part('Crate', (0, 0, -0.45))
    crate.matrix = at(0, 0, -0.45)
    crate.box((0.6, 0.6, 0.45), ORANGE, (0, 0, -0.05), bevel=0.04)
    for s in (-1, 1):
        crate.box((0.08, 0.64, 0.49), METAL, (s * 0.2, 0, -0.05), bevel=0.01)
    return [p, crate] + [rotor(f'Rotor_{i + 1}', c, 0.42) for i, c in enumerate(centres)]


def drone_swarm():
    """Eight palm-sized attack drones, each its own part, circling around the swarm's centre."""
    parts = []
    for i in range(8):
        a = i / 8 * math.tau
        c = Vector((math.cos(a) * 0.9, math.sin(a) * 0.9, (i % 3) * 0.18))
        mini = Part(f'Mini_{i + 1}', tuple(c))
        mini.matrix = at(*c)
        mini.sphere((0, 0, 0), (0.12, 0.17, 0.07), ARMOR, 12, 6)
        mini.box((0.08, 0.12, 0.02), TEAM, (0, 0.02, 0.065), bevel=0.005)
        mini.sphere((0, -0.15, 0), 0.03, RED, 6, 4)
        for k in range(4):
            b = math.radians(45 + k * 90)
            d = Vector((math.cos(b) * 0.2, math.sin(b) * 0.2, 0.03))
            mini.tube([Vector((0, 0, 0)), d], 0.012, FRAME, seg=5)
            mini.cyl(d, d + Vector((0, 0, 0.01)), 0.09, CYAN, seg=12)
        mini.box((0.03, 0.14, 0.03), METAL, (0, -0.1, -0.06), bevel=0.005)
        parts.append(mini)
    return parts


BUILDERS = {
    'ArtilleryRover': (artillery_rover, 'vehicle'), 'TransportRover': (transport_rover, 'vehicle'), 'SiegeTank': (siege_tank, 'vehicle'),
    'MobileOutpost': (mobile_outpost, 'vehicle'), 'SecurityMech': (security_mech, 'mech'),
    'ReconDrone': (recon_drone, 'drone'), 'StrikeDrone': (strike_drone, 'drone'),
    'CargoDrone': (cargo_drone, 'drone'), 'DroneSwarm': (drone_swarm, 'drone'),
}


def main():
    name, folder, *preview = sys.argv[sys.argv.index('--') + 1:]
    builder, kind = BUILDERS[name]
    lib.reset()
    parts = builder()
    if kind == 'vehicle':
        import upgrade_kit
        parts += upgrade_kit.vehicle(parts[0])
    lib.ambient_occlusion([p for p in parts if p.name != 'Glass'], 0.5 if kind == 'vehicle' else 0.3, strength=0.95, ground=kind != 'drone')
    objects = {p.name: lib.to_object(p) for p in parts}
    print('TRIANGLES', name, lib.triangle_count(parts))
    lib.export_fbx(f'{folder}/{name}.fbx', list(objects.values()))
    if not preview:
        return
    for key, obj in objects.items():
        if key == 'Glass':
            obj.hide_render = True
        if kind == 'drone':
            obj.location.z += 1.2
    bpy.context.view_layer.update()
    corners = [o.matrix_world @ Vector(c) for o in objects.values() for c in o.bound_box]
    low = Vector([min(c[i] for c in corners) for i in range(3)])
    high = Vector([max(c[i] for c in corners) for i in range(3)])
    middle = tuple((low + high) / 2)
    size = (high - low).length * 0.8
    upgrades = [obj for key, obj in objects.items() if key.startswith('Upg_')]
    for obj in upgrades:
        obj.hide_render = True
    lib.render_preview(f'{preview[0]}/{name}.png', middle, size * 3.0, yaw=35, pitch=24, size=(1000, 800), lens=72)
    if upgrades:
        for obj in upgrades:
            obj.hide_render = False
        lib.render_preview(f'{preview[0]}/{name}_upgraded.png', middle, size * 3.0, yaw=35, pitch=24, size=(1000, 800), lens=72)
        for obj in upgrades:
            obj.hide_render = True
    if len(preview) > 1:
        lib.render_icon(f'{preview[1]}/{name}.png', middle, size * 2.5, yaw=32, pitch=22)


if __name__ == '__main__':
    main()
