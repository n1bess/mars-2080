"""Soldier motions and the Colonist's combat motions. t runs from 0 to 1 for each animation.

Weapons are held in chest space so they follow every step and every turn of the upper body.
"""
import math

from mathutils import Matrix, Quaternion, Vector

from colonist_anims import TAU, curve, ease, gait, kneel, mix, mixr, relaxed, window
from colonist_model import J
from rig import Pose, about, euler
from soldier_model import LAUNCHER, O, PISTOL, RIFLE


def chest_frame(p):
    pelvis = Matrix.Translation(p.pelvis) @ about(J['pelvis'], euler(*p.pelvis_rot))
    spine = pelvis @ about(J['spine'], euler(*p.spine))
    return spine @ about(J['chest'], euler(*p.chest))


def blend(a, b, w):
    """Smooth transition between two poses, rotation via quaternions."""
    la, ra, _ = a.decompose()
    lb, rb, _ = b.decompose()
    return Matrix.Translation(la.lerp(lb, w)) @ ra.slerp(rb, w).to_matrix().to_4x4()


def grip_hand(p, n, point, direction, elbow):
    p.hand[n] = p.tool @ (O + point)
    p.hand_space[n] = None
    p.hand_dir[n] = p.tool.to_3x3() @ Vector(direction)
    p.elbow[n] = Vector(elbow)


def hold(p, weapon, anchor, at, rotation, kick=0.0, support=True):
    """Puts the weapon's reference point at a spot in chest space and places the hands on the grips."""
    frame = chest_frame(p)
    recoil = Matrix.Translation((0, 0.06 * kick, 0.012 * kick)) @ euler(-7 * kick, 0, 0)
    p.tool = frame @ Matrix.Translation(at) @ euler(*rotation) @ recoil @ Matrix.Translation(-(O + weapon[anchor]))
    grip_hand(p, 'R', weapon['grip'], (0.15, -0.55, -1), (-1, 0.2, -0.8))
    if support and 'fore' in weapon:
        grip_hand(p, 'L', weapon['fore'], (-0.2, -1, -0.3), (0.5, 0.1, -1))


# ---- Rifle ----

def low_ready(p, kick=0.0):
    hold(p, RIFLE, 'butt', Vector((-0.11, -0.12, 1.25)), (17, 0, 30), kick)


def rifle_idle(t):
    p = relaxed(t, 0.6)
    look = curve(t, [(0, 0), (0.2, 0), (0.3, 28), (0.5, 26), (0.6, -24), (0.8, -22), (0.9, 0), (1, 0)])
    p.chest = mixr(p.chest, (2, 0, -6), 1)
    p.head = (3 + 2 * math.sin(t * TAU * 2), 0, look + 6)
    low_ready(p)
    return p


def rifle_walk(t):
    p = gait(t, 0.92, 0.17, 0.034, 9, 0.56, 0.075)
    p.chest = (p.chest[0] + 3, p.chest[1], p.chest[2] * 0.4 - 6)
    p.head = (p.head[0], 0, p.head[2] * 0.4 + 6)
    low_ready(p)
    return p


def rifle_run(t):
    p = gait(t, 1.28, 0.30, 0.062, 19, 0.36, 0.085)
    p.chest = (p.chest[0], p.chest[1], p.chest[2] * 0.5 - 8)
    p.head = (p.head[0], 0, p.head[2] * 0.4 + 8)
    hold(p, RIFLE, 'butt', Vector((-0.12, -0.12, 1.14)), (-28, 0, 52))
    return p


def aim_stance(p, sway):
    """Turned sideways, weight forward, head on the stock."""
    p.pelvis = Vector((0.0, -0.02, -0.04))
    p.pelvis_rot = (3, 0, -16)
    p.spine = (4, 0, -9)
    p.chest = (5 + 0.6 * sway, 0, -11)
    p.head = (6, -6, 33)
    p.foot['L'] = Vector((0.04, -0.17, 0))
    p.foot['R'] = Vector((-0.05, 0.13, 0))
    p.foot_rot['L'] = (0, 0, -8)
    p.foot_rot['R'] = (0, 0, -32)
    p.knee = {'L': Vector((0.25, -1, 0)), 'R': Vector((-0.35, -1, 0))}


def rifle_aim(t):
    p = Pose()
    sway = math.sin(t * TAU)
    aim_stance(p, sway)
    hold(p, RIFLE, 'butt', Vector((-0.12, -0.11, 1.34)), (0.4 * sway, 0, 36 + 0.5 * math.cos(t * TAU)))
    return p


def rifle_fire(t):
    p = Pose()
    aim_stance(p, 0)
    kick = window(t, 0.0, 0.08, 0.15, 0.75)
    p.chest = (p.chest[0] - 4 * kick, 0, p.chest[2])
    hold(p, RIFLE, 'butt', Vector((-0.12, -0.11, 1.34)), (0, 0, 36), kick)
    return p


# ---- Rocket launcher ----

def shoulder_carry(p):
    hold(p, LAUNCHER, 'shoulder', Vector((-0.17, 0.02, 1.43)), (-24, 0, 4), support=False)


def free_arm(p, t, swing=0.0):
    p.hand['L'] = Vector((0.32 - 0.02 * swing, -0.10 + 0.20 * swing, 0.93 - 0.05 * swing))
    p.elbow['L'] = Vector((0.6, 1, -0.1))


def rocket_idle(t):
    p = relaxed(t, 0.6)
    look = curve(t, [(0, 0), (0.25, 0), (0.35, -26), (0.55, -24), (0.65, 20), (0.85, 18), (0.95, 0), (1, 0)])
    p.head = (2 + 2 * math.sin(t * TAU * 2), 0, look)
    shoulder_carry(p)
    return p


def rocket_walk(t):
    p = gait(t, 0.92, 0.17, 0.034, 9, 0.56, 0.075)
    shoulder_carry(p)
    free_arm(p, t, math.cos(t * TAU))
    return p


def rocket_run(t):
    p = gait(t, 1.28, 0.30, 0.062, 19, 0.36, 0.085)
    shoulder_carry(p)
    swing = math.cos(t * TAU)
    p.hand['L'] = Vector((0.285 - 0.04 * swing, -0.17 + 0.25 * swing, 1.055 - 0.10 * swing))
    p.elbow['L'] = Vector((0.7, 1, 0.1))
    return p


def kneel_aim(p, kick=0.0, sway=0.0):
    kneel(p)
    p.pelvis_rot = (6, 0, -14)
    p.spine = (6, 0, -8)
    p.chest = (4 + 0.5 * sway - 5 * kick, 0, -8)
    p.head = (4, -10, 28)
    hold(p, LAUNCHER, 'shoulder', Vector((-0.215, -0.02, 1.445)), (-3 + 0.4 * sway, 0, 30), kick)


def rocket_aim(t):
    p = Pose()
    kneel_aim(p, sway=math.sin(t * TAU))
    return p


def rocket_fire(t):
    p = Pose()
    kneel_aim(p, kick=window(t, 0.0, 0.06, 0.12, 0.8))
    return p


# ---- Colonist pistol ----

def pistol_pose(p, kick=0.0, sway=0.0):
    p.pelvis_rot = (2, 0, -8)
    p.spine = (3, 0, -4)
    p.chest = (3 + 0.5 * sway - 3 * kick, 0, -4)
    p.head = (5, -3, 14)
    p.foot['L'] = Vector((0.02, -0.12, 0))
    p.foot['R'] = Vector((-0.03, 0.09, 0))
    p.foot_rot['R'] = (0, 0, -18)
    frame = chest_frame(p)
    recoil = Matrix.Translation((0, 0.02 * kick, 0.02 * kick)) @ euler(-16 * kick, 0, 0)
    p.tool = frame @ Matrix.Translation((-0.06, -0.43, 1.37)) @ euler(0.4 * sway, 0, 12) @ recoil @ Matrix.Translation(-(O + PISTOL['grip']))
    grip_hand(p, 'R', PISTOL['grip'], (0.1, -0.6, -1), (-1, 0, -0.6))
    # The left hand supports the right from below
    p.hand['L'] = p.hand['R'] + p.tool.to_3x3() @ Vector((0.045, 0.02, -0.035))
    p.hand_space['L'] = None
    p.hand_dir['L'] = p.tool.to_3x3() @ Vector((-0.6, -0.6, -0.4))
    p.elbow['L'] = Vector((0.6, 0, -1))


def pistol_aim(t):
    p = Pose()
    pistol_pose(p, sway=math.sin(t * TAU))
    return p


def pistol_fire(t):
    p = Pose()
    pistol_pose(p, kick=window(t, 0.0, 0.07, 0.12, 0.75))
    return p


# ---- Falling ----

def die_with(holding):
    """Hit: flinch, buckle, fall slowly backwards in the low gravity."""

    def pose(t):
        p = Pose()
        flinch = window(t, 0.0, 0.08, 0.16, 0.4)
        buckle = ease((t - 0.10) / 0.32)
        fall = ease((t - 0.36) / 0.40) ** 1.4
        bounce = window(t, 0.76, 0.81, 0.82, 0.9)
        p.pelvis = Vector((0, 0.10 * buckle + 0.22 * fall, -0.018 - 0.24 * buckle * (1 - fall) - 0.71 * fall + 0.035 * bounce))
        p.pelvis_rot = (14 * buckle * (1 - fall) - 86 * fall, 3 * fall, 8 * fall)
        p.spine = (-8 * flinch + 6 * buckle * (1 - fall) + 2 * fall, 0, 0)
        p.chest = (-12 * flinch + 8 * buckle * (1 - fall) + 4 * fall, 0, -6 * fall)
        p.head = (-18 * flinch + 12 * buckle * (1 - fall) - 14 * fall, 0, 28 * fall)
        for n, s in (('L', 1), ('R', -1)):
            p.foot[n] = mix(Vector((0, 0.02 * s, 0)), Vector((0.03 * s, -0.47 if n == 'L' else -0.40, 0.0)), fall)
            p.foot_rot[n] = mixr((0, 0, 0), (-70, 0, s * 18), fall)
            p.knee[n] = mix(p.knee[n], Vector((s * 0.4, 0, 1)), fall)
        # The weapon first follows the body, then the hands let go and fall beside it
        if holding:
            holding(p)
        held = p.tool.copy()
        free = ease((t - 0.18) / 0.5)
        for n, s in (('L', 1), ('R', -1)):
            lying = Vector((s * 0.44, 0.30 + (0.12 if n == 'R' else 0), 0.07))
            reach = Vector((s * 0.32, -0.25, 1.05 - 0.2 * buckle))
            target = mix(reach, lying, fall)
            p.hand[n] = mix(p.hand[n], target, free) if p.hand_space[n] is None else target
            p.hand_space[n] = None
            p.elbow[n] = mix(p.elbow[n], Vector((s, 0, 0.4)), free)
            p.hand_dir[n] = None
        # The weapon tips out of the hands and stays next to the fallen soldier
        drop = ease((t - 0.25) / 0.55)
        ground = Matrix.Translation((-0.42, -0.25, 0.05)) @ euler(0, 88, 62) @ Matrix.Translation(-O)
        p.tool = blend(held, ground, drop) if holding else held
        return p

    return pose


SOLDIER_ANIMATIONS = {
    'Rifleman': {
        'Idle': (5.0, rifle_idle, True), 'Walk': (0.95, rifle_walk, True), 'Run': (0.8, rifle_run, True),
        'Aim': (3.0, rifle_aim, True), 'Fire': (0.3, rifle_fire, False), 'Die': (2.4, die_with(low_ready), False),
    },
    'RocketTrooper': {
        'Idle': (5.0, rocket_idle, True), 'Walk': (0.95, rocket_walk, True), 'Run': (0.8, rocket_run, True),
        'Aim': (3.0, rocket_aim, True), 'Fire': (0.6, rocket_fire, False), 'Die': (2.4, die_with(shoulder_carry), False),
    },
}

# The Sniper moves like the Rifleman
SOLDIER_ANIMATIONS['Sniper'] = dict(SOLDIER_ANIMATIONS['Rifleman'], Fire=(0.6, rifle_fire, False))

COLONIST_COMBAT = {
    'PistolAim': (3.0, pistol_aim, True), 'PistolFire': (0.32, pistol_fire, False), 'Die': (2.4, die_with(None), False),
}
