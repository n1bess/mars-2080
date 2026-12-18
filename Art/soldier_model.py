"""Soldiers: Colonist suit with armour, helmet shell and weapons.

All weapons hang on the 'tool' bone and point forward (-Y). Their reference point is J['tool'].
"""
import math

from mathutils import Vector

import colonist_model as base
from colonist_model import J, side
from marslib import Mat, Part

# Military colours: sand grey suit, graphite armour, team colour as stripes
SUIT = Mat((0.50, 0.47, 0.42), 0.32, dust=0.6)
ARMOR = Mat((0.23, 0.24, 0.26), 0.55, 0.25, dust=0.5, wear=0.5)
ARMOR_LIGHT = Mat((0.36, 0.37, 0.39), 0.5, 0.2, dust=0.5, wear=0.5)
WEBBING = Mat((0.20, 0.19, 0.16), 0.2, dust=0.65)
POUCH = Mat((0.30, 0.28, 0.23), 0.2, dust=0.65)
GUN = Mat((0.11, 0.115, 0.125), 0.5, 0.45, dust=0.35, wear=0.6)
GUN_LIGHT = Mat((0.30, 0.31, 0.33), 0.5, 0.55, dust=0.35, wear=0.6)
COIL = Mat((0.35, 0.85, 1.0), 0.8, glow=3.0, dust=0.0)
HAZARD = Mat((0.95, 0.55, 0.08), 0.45, 0.1, dust=0.5)
WARHEAD = Mat((0.78, 0.30, 0.10), 0.55, 0.3, dust=0.3)
OLIVE = Mat((0.30, 0.31, 0.24), 0.35, 0.15, dust=0.55, wear=0.5)
GHILLIE = Mat((0.55, 0.36, 0.24), 0.08, dust=0.9)
GHILLIE2 = Mat((0.42, 0.28, 0.19), 0.08, dust=0.9)

O = J['tool']

# Weapon grip points relative to J['tool'] (wrist target, hand direction)
RIFLE = {'butt': Vector((0, 0.235, 0.0)), 'grip': Vector((-0.012, 0.035, -0.035)), 'fore': Vector((0.03, -0.215, -0.045)),
         'muzzle': Vector((0, -0.52, 0.012))}
LAUNCHER = {'shoulder': Vector((0, 0.06, -0.075)), 'grip': Vector((-0.014, -0.02, -0.105)), 'fore': Vector((0.03, -0.25, -0.105)),
            'muzzle': Vector((0, -0.56, 0.0))}
PISTOL = {'grip': Vector((-0.01, 0.055, -0.005)), 'muzzle': Vector((0, -0.125, 0.03))}


def recolor(part, pairs):
    """Swaps materials including their chipped edges, recognised by colour."""
    mapping = {}
    for old, new in pairs:
        mapping[(old.color, old.smooth)] = new
        worn_old, worn_new = old.worn(), new.worn()
        mapping[(worn_old.color, worn_old.smooth)] = worn_new
    part.mats = [mapping.get((m.color, m.smooth), m) if not callable(m.color) else m for m in part.mats]


def build_body(kind):
    """kind: 'Rifleman', 'RocketTrooper' or 'Sniper'."""
    p = base.build_body()
    plate = ARMOR
    recolor(p, [(base.SUIT, SUIT), (base.SHELL, plate), (base.JOINT, WEBBING)])
    chest, pelvis, head = {'chest': 1}, {'pelvis': 1}, {'head': 1}
    team = base.TEAM

    # ---- Plate carrier front and back, with pouches ----
    p.box((0.29, 0.05, 0.27), ARMOR, (0, -0.142, 1.215), (6, 0, 0), 0.02, (0.92, 0.9), (0, 0.004), 3, weights=chest)
    p.box((0.24, 0.012, 0.03), team, (0, -0.168, 1.31), (6, 0, 0), 0.006, weights=chest)
    p.box((0.29, 0.045, 0.24), ARMOR, (0, 0.128, 1.21), (-4, 0, 0), 0.02, (0.92, 0.9), segments=3, weights=chest)
    for s in (-1, 1):
        # Shoulder straps and side buckles
        p.box((0.045, 0.27, 0.02), WEBBING, (s * 0.095, -0.005, 1.37), (0, s * -8, 0), 0.006, weights=chest)
        p.box((0.03, 0.12, 0.05), WEBBING, (s * 0.165, -0.01, 1.12), (0, s * 6, 0), 0.008, weights=chest)
        p.box((0.024, 0.02, 0.028), GUN_LIGHT, (s * 0.172, -0.072, 1.12), bevel=0.005, weights=chest)
    for i, x in enumerate((-0.095, 0.0, 0.095)):
        # Energy cells in pouches on the belly, one still glows
        p.box((0.075, 0.045, 0.085), POUCH, (x, -0.168, 1.045), (8, 0, 0), 0.012, (1, 0.9), weights=chest)
        p.box((0.07, 0.05, 0.02), WEBBING, (x, -0.17, 1.088), (8, 0, 0), 0.006, weights=chest)
        if i == 1:
            p.box((0.03, 0.006, 0.01), COIL, (x, -0.194, 1.05), (8, 0, 0), 0.002, weights=chest)
    # Radio on the left chest with antenna
    p.box((0.05, 0.03, 0.075), GUN, (0.105, -0.17, 1.25), (6, 0, 8), 0.008, weights=chest)
    p.cyl((0.12, -0.165, 1.29), (0.13, -0.15, 1.46), 0.004, GUN_LIGHT, seg=6, weights=chest)
    p.sphere((0.13, -0.15, 1.462), (0.008, 0.008, 0.008), base.RED, seg=8, rings=4, weights=chest)

    # ---- Belt with thigh pouch ----
    p.tube([Vector((math.cos(a) * 0.168, math.sin(a) * 0.125 + 0.005, 0.84)) for a in [i / 32 * math.tau for i in range(32)]],
           0.018, WEBBING, seg=6, weights=pelvis, closed=True)
    p.box((0.05, 0.03, 0.04), GUN_LIGHT, (0, -0.13, 0.84), bevel=0.008, weights=pelvis)
    thigh = {'thigh.R': 1}
    hip = side(J['hip'], -1)
    p.box((0.05, 0.09, 0.11), POUCH, hip + Vector((-0.088, -0.01, -0.17)), (0, -3, 0), 0.012, weights=thigh)
    p.box((0.052, 0.07, 0.012), WEBBING, hip + Vector((-0.089, -0.01, -0.105)), (0, -3, 0), 0.004, weights=thigh)

    # ---- Knee pads ----
    for s, n in ((1, 'L'), (-1, 'R')):
        knee = side(J['knee'], s)
        w = {f'shin.{n}': 0.7, f'thigh.{n}': 0.3}
        p.box((0.085, 0.03, 0.10), ARMOR_LIGHT, knee + Vector((0, -0.075, 0.0)), (4, 0, 0), 0.014, (0.85, 1), segments=3, weights=w)
        p.box((0.05, 0.006, 0.012), team, knee + Vector((0, -0.091, 0.03)), (4, 0, 0), 0.002, weights=w)

    # ---- Helmet shell over the space helmet, with a sensor on the side ----
    c = Vector((0, 0.002, 1.60))
    p.sphere(c + Vector((0, 0.012, 0.012)), (0.152, 0.19, 0.18), ARMOR, seg=28, rings=10, weights=head, low=18, high=90)
    p.box((0.09, 0.05, 0.014), team, c + Vector((0, -0.05, 0.178)), (12, 0, 0), 0.006, weights=head)
    p.box((0.30, 0.04, 0.03), ARMOR, c + Vector((0, -0.166, 0.085)), (-18, 0, 0), 0.012, (0.8, 1), weights=head)
    p.box((0.045, 0.075, 0.06), GUN, c + Vector((-0.158, -0.02, 0.04)), (0, -6, 0), 0.01, weights=head)
    p.cyl(c + Vector((-0.16, -0.06, 0.045)), c + Vector((-0.16, -0.085, 0.045)), 0.017, GUN_LIGHT, seg=12, weights=head)
    p.cyl(c + Vector((-0.16, -0.084, 0.045)), c + Vector((-0.16, -0.088, 0.045)), 0.012, COIL, seg=12, weights=head)
    p.cyl(c + Vector((0.15, 0.04, 0.09)), c + Vector((0.19, 0.09, 0.36)), 0.0035, GUN_LIGHT, seg=6, weights=head)

    if kind == 'RocketTrooper':
        # Two spare rockets on the backpack, plus hazard stripes on the shoulders
        for s in (-1, 1):
            x = s * 0.085
            p.cyl((x, 0.245, 0.98), (x, 0.245, 1.42), 0.042, OLIVE, seg=14, bevel=0.01, weights=chest)
            p.cyl((x, 0.245, 1.42), (x, 0.245, 1.52), 0.042, WARHEAD, r1=0.008, seg=14, weights=chest)
            p.torus((x, 0.245, 1.38), (0, 0, 1), 0.044, 0.006, HAZARD, seg=14, sides=5, weights=chest)
            p.box((0.02, 0.03, 0.4), WEBBING, (x, 0.205, 1.2), bevel=0.005, weights=chest)
            shoulder = side(J['shoulder'], s)
            cap = {f'upper.{"L" if s > 0 else "R"}': 0.7, 'chest': 0.3}
            p.box((0.07, 0.09, 0.012), HAZARD, shoulder + Vector((s * 0.03, 0, 0.088)), (0, s * 30, 0), 0.004, weights=cap)
    if kind == 'Sniper':
        # Sand-coloured camouflage cape over the shoulders with ragged strips, a scope cover on the helmet
        for i in range(14):
            a = math.radians(-70 + i * 140 / 13)
            x, y = math.sin(a) * 0.2, 0.05 + math.cos(a) * 0.15
            p.box((0.07, 0.03, 0.34 + (i * 7 % 5) * 0.04), GHILLIE if i % 2 else GHILLIE2, (x, y, 1.27), (-12 * math.cos(a), 12 * math.sin(a), math.degrees(a)), 0.012, weights=chest)
        p.sphere(c + Vector((0, 0.03, 0.03)), (0.165, 0.2, 0.17), GHILLIE2, seg=20, rings=8, weights=head, low=30, high=90)
        p.box((0.16, 0.06, 0.09), GUN, (0.0, 0.2, 1.22), bevel=0.02, weights=chest)
    return p


def build_upgrades():
    """Infantry Armour I: shoulder pads. Infantry Armour II: thigh plates, a neck collar and a thicker chest plate."""
    first, second = Part('Upg_Armour1'), Part('Upg_Armour2')
    chest = {'chest': 1}
    for s, n in ((1, 'L'), (-1, 'R')):
        shoulder = side(J['shoulder'], s)
        cap = {f'upper.{n}': 0.75, 'chest': 0.25}
        first.sphere(shoulder + Vector((s * 0.035, 0, 0.045)), (0.085, 0.1, 0.06), ARMOR_LIGHT, seg=14, rings=6, weights=cap, low=-10, high=90)
        first.box((0.07, 0.11, 0.012), base.TEAM, shoulder + Vector((s * 0.06, 0, 0.098)), (0, s * 35, 0), 0.004, weights=cap)
        hip = side(J['hip'], s)
        w = {f'thigh.{n}': 1}
        second.box((0.07, 0.035, 0.16), ARMOR, hip + Vector((s * 0.02, -0.085, -0.16)), (4, 0, 0), 0.012, (0.85, 1), segments=2, weights=w)
    second.box((0.31, 0.03, 0.2), ARMOR_LIGHT, (0, -0.175, 1.22), (6, 0, 0), 0.015, (0.9, 0.9), segments=2, weights=chest)
    second.box((0.2, 0.012, 0.02), HAZARD, (0, -0.192, 1.3), (6, 0, 0), 0.004, weights=chest)
    second.tube([Vector((math.cos(a) * 0.12, math.sin(a) * 0.1 + 0.01, 1.43)) for a in [i / 20 * math.tau for i in range(20)]],
                0.022, ARMOR, seg=6, weights=chest, closed=True)
    return [first, second]


def build_long_rifle():
    """Long-barrelled railgun with a big scope and a folded bipod."""
    w = {'tool': 1}
    p = Part('LongRifle')
    o = O
    p.box((0.05, 0.42, 0.08), GHILLIE2, o + Vector((0, 0.06, -0.005)), bevel=0.014, taper=(0.9, 1.0), weights=w)
    p.box((0.055, 0.025, 0.11), base.RUBBER, o + Vector((0, 0.27, -0.012)), bevel=0.008, weights=w)
    p.box((0.032, 0.042, 0.10), base.RUBBER, o + Vector((0, -0.015, -0.085)), (-16, 0, 0), 0.01, weights=w)
    p.box((0.044, 0.07, 0.09), GUN_LIGHT, o + Vector((0, 0.1, -0.08)), (-6, 0, 0), 0.01, weights=w)
    p.cyl(o + Vector((0, -0.12, 0.0)), o + Vector((0, -0.95, 0.0)), 0.016, GUN, seg=10, weights=w)
    for k in range(4):
        p.torus(o + Vector((0, -0.3 - k * 0.12, 0.0)), (0, 1, 0), 0.024, 0.006, COIL if k % 2 == 0 else GUN, seg=12, sides=5, weights=w)
    p.cyl(o + Vector((0, -0.93, 0.0)), o + Vector((0, -1.0, 0.0)), 0.026, GUN, seg=10, weights=w)
    p.cyl(o + Vector((0, 0.06, 0.08)), o + Vector((0, -0.2, 0.08)), 0.024, GUN, seg=14, weights=w)
    p.cyl(o + Vector((0, -0.2, 0.08)), o + Vector((0, -0.21, 0.08)), 0.02, base.SCREEN, seg=12, weights=w)
    for s in (-1, 1):
        p.cyl(o + Vector((0, -0.6, -0.02)), o + Vector((s * 0.02, -0.35, -0.035)), 0.006, GUN_LIGHT, seg=5, weights=w)
    p.box((0.008, 0.25, 0.02), base.TEAM, o + Vector((0.026, 0.05, -0.004)), bevel=0.003, weights=w)
    return p




def build_rifle():
    """Bullpup railgun: stock at the shoulder, magazine behind the grip, rails with glowing coils."""
    w = {'tool': 1}
    p = Part('Rifle')
    o = O
    p.box((0.056, 0.36, 0.085), GUN, o + Vector((0, 0.055, -0.005)), bevel=0.014, taper=(0.9, 1.0), segments=2, weights=w)
    p.box((0.06, 0.025, 0.11), base.RUBBER, o + Vector((0, 0.245, -0.012)), bevel=0.008, weights=w)
    p.box((0.05, 0.16, 0.022), GUN_LIGHT, o + Vector((0, 0.13, 0.048)), bevel=0.008, weights=w)
    p.box((0.008, 0.2, 0.03), base.TEAM, o + Vector((0.029, 0.06, -0.004)), bevel=0.003, weights=w)
    # Pistol grip with trigger guard
    p.box((0.034, 0.042, 0.10), base.RUBBER, o + Vector((0, -0.015, -0.085)), (-16, 0, 0), 0.01, weights=w)
    p.tube([o + Vector((0, -0.035, -0.045)), o + Vector((0, -0.075, -0.075)), o + Vector((0, -0.045, -0.105))], 0.005, GUN_LIGHT, seg=6, weights=w)
    # Energy cell behind the grip
    p.box((0.044, 0.07, 0.095), GUN_LIGHT, o + Vector((0, 0.10, -0.085)), (-6, 0, 0), 0.01, weights=w)
    p.box((0.046, 0.012, 0.06), COIL, o + Vector((0, 0.064, -0.09)), (-6, 0, 0), 0.003, weights=w)
    # Handguard and rails
    p.box((0.054, 0.2, 0.055), GUN_LIGHT, o + Vector((0, -0.215, -0.002)), bevel=0.012, taper=(0.9, 1.0), weights=w)
    for z in (-0.012, 0.03):
        p.box((0.014, 0.28, 0.012), base.METAL, o + Vector((0, -0.39, z)), bevel=0.003, weights=w)
    for k in range(5):
        y = -0.29 - k * 0.045
        p.torus(o + Vector((0, y, 0.009)), (0, 1, 0), 0.026, 0.005, COIL if k % 2 == 0 else GUN, seg=12, sides=5, weights=w)
    p.box((0.05, 0.03, 0.006), GUN, o + Vector((0, -0.52, 0.009)), bevel=0.002, weights=w)
    # Scope with glowing lens
    p.box((0.032, 0.12, 0.038), GUN, o + Vector((0, -0.04, 0.085)), bevel=0.01, weights=w)
    p.cyl(o + Vector((0, -0.1, 0.087)), o + Vector((0, -0.106, 0.087)), 0.014, base.SCREEN, seg=12, weights=w)
    p.box((0.012, 0.03, 0.03), GUN_LIGHT, o + Vector((0, -0.01, 0.06)), bevel=0.003, weights=w)
    return p


def build_launcher():
    """Shoulder launcher: tube with a flared rear, rocket visible at the front, sight on the left."""
    w = {'tool': 1}
    p = Part('Launcher')
    o = O
    p.cyl(o + Vector((0, 0.36, 0)), o + Vector((0, -0.50, 0)), 0.062, OLIVE, seg=20, bevel=0.01, cap=False, weights=w)
    p.cyl(o + Vector((0, 0.44, 0)), o + Vector((0, 0.34, 0)), 0.085, GUN, r1=0.066, seg=20, cap=False, weights=w)
    p.cyl(o + Vector((0, -0.48, 0)), o + Vector((0, -0.56, 0)), 0.07, GUN, r1=0.075, seg=20, cap=False, weights=w)
    p.cyl(o + Vector((0, -0.50, 0)), o + Vector((0, -0.58, 0)), 0.05, WARHEAD, r1=0.006, seg=16, weights=w)
    for y in (0.22, -0.05, -0.36):
        p.torus(o + Vector((0, y, 0)), (0, 1, 0), 0.064, 0.008, HAZARD if y == -0.36 else GUN, seg=20, sides=6, weights=w)
    # Shoulder rest, grips, sight
    p.box((0.05, 0.16, 0.03), base.RUBBER, o + Vector((0, 0.06, -0.072)), bevel=0.01, weights=w)
    p.box((0.032, 0.04, 0.10), base.RUBBER, o + Vector((0, -0.02, -0.11)), (-12, 0, 0), 0.01, weights=w)
    p.box((0.03, 0.04, 0.085), base.RUBBER, o + Vector((0, -0.25, -0.10)), (-6, 0, 0), 0.01, weights=w)
    p.box((0.05, 0.1, 0.06), GUN, o + Vector((0.085, -0.12, 0.03)), bevel=0.01, weights=w)
    p.box((0.006, 0.07, 0.04), base.SCREEN, o + Vector((0.111, -0.12, 0.035)), bevel=0.002, weights=w)
    p.box((0.008, 0.25, 0.012), base.TEAM, o + Vector((0, 0.0, 0.063)), bevel=0.003, weights=w)
    return p


def build_pistol():
    """Small railgun pistol of the Colonists."""
    w = {'tool': 1}
    p = Part('Pistol')
    o = O
    p.box((0.03, 0.17, 0.038), GUN_LIGHT, o + Vector((0, -0.035, 0.03)), bevel=0.008, weights=w)
    p.box((0.028, 0.04, 0.095), base.RUBBER, o + Vector((0, 0.035, -0.03)), (-14, 0, 0), 0.008, weights=w)
    p.box((0.032, 0.03, 0.012), COIL, o + Vector((0, -0.085, 0.053)), bevel=0.003, weights=w)
    for z in (0.016, 0.044):
        p.box((0.008, 0.06, 0.006), base.METAL, o + Vector((0, -0.13, z)), bevel=0.002, weights=w)
    p.tube([o + Vector((0, 0.005, 0.005)), o + Vector((0, -0.03, -0.02)), o + Vector((0, 0.0, -0.035))], 0.004, GUN, seg=6, weights=w)
    return p
