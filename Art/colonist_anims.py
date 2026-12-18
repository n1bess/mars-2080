"""All Colonist motions. t runs from 0 to 1 for each animation."""
import math

from mathutils import Matrix, Vector

from colonist_model import J, side
from rig import Pose, euler

TAU = math.tau


def ease(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def window(t, start, full, release, end):
    """Ease in and out softly."""
    return ease((t - start) / (full - start)) * (1 - ease((t - release) / (end - release)))


def curve(t, keys):
    """Smooth interpolation of (time, value) keys."""
    for (t0, a), (t1, b) in zip(keys, keys[1:]):
        if t <= t1:
            return a + (b - a) * ease((t - t0) / (t1 - t0))
    return keys[-1][1]


def mix(a, b, w):
    return Vector(a).lerp(Vector(b), w)


def mixr(a, b, w):
    return tuple(x + (y - x) * w for x, y in zip(a, b))


def relaxed(t, sway=1.0):
    """Relaxed stance with breathing and weight shifts."""
    p = Pose()
    breath = math.sin(t * TAU * 2)
    shift = math.sin(t * TAU) * sway
    p.pelvis = Vector((0.014 * shift, 0, -0.022 - 0.004 * breath))
    p.pelvis_rot = (0, 1.3 * shift, 1.5 * shift)
    p.spine = (1.0 + 0.5 * breath, -1.2 * shift, 0)
    p.chest = (-0.5 - 1.1 * breath, -0.9 * shift, -1.0 * shift)
    p.hand['L'] = Vector((0.325, -0.06, 0.835 + 0.006 * breath))
    p.hand['R'] = Vector((-0.325, -0.06, 0.835 + 0.006 * breath))
    return p


def idle(t):
    p = relaxed(t)
    p.head = (2 + 2 * math.sin(t * TAU + 1), 0, curve(t, [(0, 0), (0.14, 0), (0.22, 24), (0.40, 22), (0.50, -20), (0.68, -18), (0.78, 0), (1, 0)]))
    return p


def gait(t, stride, lift, bounce, lean, stance, drop):
    """Basic step. In the low gravity the body bounces far upwards."""
    p = Pose()
    p.pelvis = Vector((0.012 * math.sin(t * TAU), 0, -drop + bounce * -math.cos(t * TAU * 2 - 0.5)))
    p.pelvis_rot = (lean * 0.35, 2.2 * math.sin(t * TAU), -7 * math.cos(t * TAU))
    p.spine = (lean * 0.4, -1.6 * math.sin(t * TAU), 4 * math.cos(t * TAU))
    p.chest = (lean * 0.35, -1.2 * math.sin(t * TAU), 8 * math.cos(t * TAU))
    p.head = (-lean * 0.85 + 1.8 * math.cos(t * TAU * 2), 0, -5 * math.cos(t * TAU))
    for n, offset in (('L', 0.0), ('R', 0.5)):
        u = (t + offset) % 1.0
        if u < stance:
            k = u / stance
            y = (-0.5 + k) * stride
            z = 0.045 * ease((k - 0.62) / 0.38)
            pitch = curve(k, [(0, -16), (0.2, 0), (0.6, 2), (1, 34)])
        else:
            k = (u - stance) / (1 - stance)
            y = (0.5 - ease(k)) * stride
            z = 0.045 * (1 - ease(k * 2.2)) + lift * math.sin(math.pi * k) ** 0.9
            pitch = curve(k, [(0, 34), (0.35, 42), (0.8, -18), (1, -16)])
        p.foot[n] = Vector((0, y, z))
        p.foot_rot[n] = (pitch, 0, 0)
    return p


def walk(t):
    p = gait(t, 0.92, 0.17, 0.034, 9, 0.56, 0.075)
    for n, s, offset in (('L', 1, 0.0), ('R', -1, 0.5)):
        swing = math.cos((t + offset) * TAU)
        p.hand[n] = Vector((s * (0.315 - 0.02 * swing), -0.10 + 0.20 * swing, 0.93 - 0.05 * swing))
        p.elbow[n] = Vector((s * 0.6, 1, -0.1))
    return p


def run(t):
    p = gait(t, 1.28, 0.30, 0.062, 19, 0.36, 0.085)
    for n, s, offset in (('L', 1, 0.0), ('R', -1, 0.5)):
        swing = math.cos((t + offset) * TAU)
        p.hand[n] = Vector((s * (0.285 - 0.04 * swing), -0.17 + 0.25 * swing, 1.055 - 0.10 * swing))
        p.elbow[n] = Vector((s * 0.7, 1, 0.1))
    return p


def hold_crate(p, lift=0.0):
    o = J['tool'] + Vector((0, 0.045, 0.085 + lift))
    p.tool = Matrix.Translation(o - J['tool'])
    for n, s in (('L', 1), ('R', -1)):
        p.hand[n] = o + Vector((s * 0.295, 0.05, 0.0))
        p.hand_space[n] = None
        p.hand_dir[n] = Vector((-s * 0.35, -1, -0.05))
        p.elbow[n] = Vector((s * 0.8, 0.8, -0.6))


def carry(t):
    p = gait(t, 0.74, 0.12, 0.026, -5, 0.6, 0.07)
    hold_crate(p, 0.02 * math.cos(t * TAU * 2 - 1.2))
    p.chest = (-3, 0, 3 * math.cos(t * TAU))
    return p


def mine(t):
    """Drilling: brace, shake, push again."""
    p = Pose()
    push = window(t, 0.0, 0.18, 0.72, 0.92)
    shake = push * math.sin(t * TAU * 48)
    shake2 = push * math.cos(t * TAU * 41)
    depth = curve(t, [(0, 0.0), (0.2, -0.05), (0.72, -0.175), (0.88, 0.035), (1, 0.0)])
    p.pelvis = Vector((0, 0.10, -0.105 + depth * 0.45 + 0.002 * shake2))
    p.pelvis_rot = (11, 0, 0)
    p.spine = (10 - depth * 45, 0, 0.4 * shake)
    p.chest = (9 - depth * 40, 0, 0.5 * shake2)
    p.head = (-8 + 3 * math.sin(t * TAU), 0, 5 * math.sin(t * TAU))
    p.foot['L'] = Vector((0.065, -0.15, 0))
    p.foot['R'] = Vector((-0.085, 0.20, 0.012))
    p.foot_rot['L'] = (0, 0, 12)
    p.foot_rot['R'] = (10, 0, -20)
    p.knee = {'L': Vector((0.4, -1, 0)), 'R': Vector((-0.45, -1, 0))}
    tool = Vector((0.004 * shake, -0.03 + 0.004 * shake2, 0.06 + depth + 0.005 * shake))
    p.tool = Matrix.Translation(tool) @ Matrix.Translation(J['tool']) @ euler(-3 + 0.6 * shake, 0.7 * shake2, 0) @ Matrix.Translation(-J['tool'])
    p.bit = t * 360 * 14
    for n, s in (('L', 1), ('R', -1)):
        p.hand[n] = p.tool @ (J['tool'] + Vector((s * 0.215, 0.035, 0.20)))
        p.hand_space[n] = None
        p.hand_dir[n] = Vector((-s * 0.1, -0.55, -1))
        p.elbow[n] = Vector((s * 1.0, 0.55, 0.15))
    return p


def kneel(p, w=1.0):
    p.pelvis = mix(p.pelvis, (0, 0.06, -0.415), w)
    p.foot['L'] = mix(p.foot['L'], (0.03, -0.27, 0), w)
    p.foot['R'] = mix(p.foot['R'], (-0.02, 0.33, 0.015), w)
    p.foot_rot['R'] = mixr(p.foot_rot['R'], (62, 0, -6), w)
    p.foot_rot['L'] = mixr(p.foot_rot['L'], (0, 0, 7), w)


def weld(t):
    """Welding on one knee, pausing now and then to check the seam."""
    p = Pose()
    kneel(p)
    check = window(t, 0.66, 0.74, 0.90, 0.98)
    trace = math.sin(t * TAU * 1.5)
    p.pelvis_rot = (6, 0, 4)
    p.spine = (9 - 5 * check, 0, 2 * trace)
    p.chest = (10 - 9 * check, 0, -4 + 2.5 * trace)
    p.head = (7 + 6 * check, 9 * check * math.sin(t * TAU * 3), 4 * trace)
    working = Vector((-0.06 + 0.085 * trace, -0.10, -0.20 + 0.012 * math.sin(t * TAU * 9)))
    resting = Vector((-0.20, 0.02, -0.17))
    p.tool = Matrix.Translation(working.lerp(resting, check)) @ Matrix.Translation(J['tool']) @ euler(8 - 35 * check, 0, -16) @ Matrix.Translation(-J['tool'])
    p.hand['R'] = p.tool @ (J['tool'] + Vector((-0.035, 0.085, 0.03)))
    p.hand_space['R'] = None
    p.hand_dir['R'] = Vector((0.25, -1, -0.25))
    p.elbow['R'] = Vector((-1, 0.6, -0.4))
    # The left hand rests on the knee and wipes over the seam while checking
    knee = Vector((0.19, -0.30, 0.60))
    seam = Vector((0.10 + 0.07 * math.sin(t * TAU * 5), -0.52, 0.66))
    p.hand['L'] = knee.lerp(seam, check)
    p.hand_space['L'] = None
    p.hand_dir['L'] = Vector((-0.15, -1, -0.35))
    p.elbow['L'] = Vector((1, 0.6, 0))
    return p


def wave(t):
    """Waving with a little hop."""
    p = relaxed(t, 0.4)
    w = window(t, 0.05, 0.25, 0.75, 0.95)
    beat = math.sin((t - 0.25) * TAU * 4.5)
    p.pelvis += Vector((0.02 * w, 0, 0.012 * w * abs(beat)))
    p.spine = mixr(p.spine, (-2, 5, 0), w)
    p.chest = mixr(p.chest, (-4, 5, -6), w)
    p.head = (-5 * w, 8 * w, -6 * w)
    up = Vector((-0.50 - 0.10 * beat, -0.12, 1.66))
    p.hand['R'] = mix(p.hand['R'], up, w)
    p.hand_dir['R'] = Vector((-0.35, -0.3, -1)).lerp(Vector((-0.45 * beat, -0.05, 1)), w) if w > 0.001 else None
    p.elbow['R'] = mix(p.elbow['R'], (-1, 0.1, -0.7), w)
    return p


def stretch(t):
    """Arms up, arch the back, lean briefly left and right."""
    p = relaxed(t, 0.3)
    w = window(t, 0.04, 0.32, 0.74, 0.96)
    lean = curve(t, [(0, 0), (0.38, 0), (0.5, 1), (0.62, -1), (0.74, 0), (1, 0)]) * w
    p.pelvis += Vector((-0.03 * lean, -0.015 * w, 0.012 * w))
    p.spine = mixr(p.spine, (-7, 7 * lean, 0), w)
    p.chest = mixr(p.chest, (-10, 9 * lean, 0), w)
    p.head = (-13 * w, 6 * lean, 0)
    for n, s in (('L', 1), ('R', -1)):
        p.hand[n] = mix(p.hand[n], (s * 0.34, 0.0, 1.765), w)
        mid = w * (1 - w) * 4
        p.hand[n] += Vector((s * 0.12 * mid, -0.16 * mid, 0))
        p.elbow[n] = mix(p.elbow[n], (s, -0.1, -0.2), w)
    return p


def wipe(t):
    """Wipe dust off the visor, then shake out the hand."""
    p = relaxed(t, 0.3)
    w = window(t, 0.06, 0.24, 0.60, 0.76)
    shake = window(t, 0.68, 0.76, 0.88, 0.97)
    rub = math.sin((t - 0.24) * TAU * 5.5)
    p.chest = mixr(p.chest, (4, 0, 5), w)
    p.head = (9 * w, 3 * rub * w, 5 * w)
    p.hand['R'] = mix(p.hand['R'], (-0.085 - 0.06 * rub, -0.262, 1.575 + 0.03 * math.cos((t - 0.24) * TAU * 11)), w)
    p.hand['R'] += Vector((-0.04, -0.10, 0.06)) * shake + Vector((0.03 * math.sin(t * TAU * 18), 0, 0)) * shake
    p.hand_dir['R'] = Vector((-0.3, -0.35, -1)).lerp(Vector((1, 0.12, 0.28)), w) if w > 0.001 else None
    p.elbow['R'] = mix(p.elbow['R'], (-1, 0.1, -0.5), w)
    return p


def tablet(t):
    """Tap the screen on the left arm."""
    p = relaxed(t, 0.5)
    w = window(t, 0.05, 0.2, 0.82, 0.96)
    tap = max(0.0, math.sin(t * TAU * 7)) * w
    nod = window(t, 0.62, 0.66, 0.72, 0.78)
    p.spine = mixr(p.spine, (3, 0, 0), w)
    p.chest = mixr(p.chest, (5, 0, 3), w)
    p.head = (20 * w + 8 * nod, 0, 9 * w)
    p.hand['L'] = mix(p.hand['L'], (0.055, -0.335, 1.135), w)
    p.elbow['L'] = mix(p.elbow['L'], (1, 0.2, -0.5), w)
    p.hand['R'] = mix(p.hand['R'], (-0.02, -0.375, 1.255 - 0.035 * tap), w)
    p.elbow['R'] = mix(p.elbow['R'], (-1, 0.1, -0.35), w)
    p.hand_dir['R'] = Vector((-0.3, -0.35, -1)).lerp(Vector((1, -0.1, -0.55)), w) if w > 0.001 else None
    return p


def hop(t):
    """Jump for joy at a third of Earth's gravity."""
    p = relaxed(t, 0.0)
    crouch = window(t, 0.05, 0.2, 0.22, 0.32) + 0.75 * window(t, 0.72, 0.78, 0.8, 0.96)
    k = (t - 0.28) / 0.46
    air = 4 * k * (1 - k) if 0 < k < 1 else 0.0
    p.pelvis = Vector((0, 0, -0.022 - 0.16 * crouch + 0.46 * air))
    p.spine = (12 * crouch - 5 * air, 0, 0)
    p.chest = (9 * crouch - 6 * air, 0, 0)
    p.head = (-10 * crouch - 6 * air, 0, 0)
    for n, s in (('L', 1), ('R', -1)):
        p.foot[n] = Vector((0.03 * s * air, 0.07 * air, 0.44 * air + 0.07 * air * air))
        p.foot_rot[n] = (26 * min(1, air * 2), 0, 0)
        p.hand[n] = mix(p.hand[n], (s * 0.40, 0.14, 0.92), min(1, crouch)) if air <= 0 else mix(p.hand[n], (s * 0.46, -0.10, 1.64), ease(air * 1.25))
        p.elbow[n] = mix(p.elbow[n], (s, 0, -0.3), min(1, air * 2))
    return p


# Name: (Dauer in Sekunden, Funktion, Schleife)
ANIMATIONS = {
    'Idle': (6.0, idle, True), 'Walk': (0.95, walk, True), 'Run': (0.8, run, True), 'Carry': (1.05, carry, True),
    'Mine': (3.2, mine, True), 'Weld': (4.5, weld, True), 'Wave': (2.6, wave, False), 'Stretch': (4.0, stretch, False),
    'WipeVisor': (3.4, wipe, False), 'Tablet': (4.2, tablet, False), 'Hop': (1.9, hop, False),
}
