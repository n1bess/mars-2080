"""Colonist: slim space suit, backpack and tools including bone weights."""
import math

from mathutils import Vector

from marslib import Mat, Part, at, rot

SUIT = Mat((0.90, 0.895, 0.88), 0.36, dust=0.55)
TEXTILE = Mat((0.135, 0.145, 0.165), 0.22, dust=0.55)
SEAM = Mat((0.24, 0.25, 0.28), 0.3, dust=0.3)
BOOT = Mat((0.085, 0.09, 0.10), 0.45, dust=0.28)
LED = Mat((0.55, 0.9, 1.0), 0.8, glow=2.8, dust=0.0)
JOINT = Mat((0.30, 0.32, 0.35), 0.25, dust=0.7)
TEAM = Mat((0.1, 0.36, 0.85), 0.42, dust=0.35, team=1.0)
SHELL = Mat((0.94, 0.94, 0.935), 0.68, dust=0.35)
METAL = Mat((0.58, 0.59, 0.61), 0.62, 0.75, dust=0.35)
DARK = Mat((0.13, 0.135, 0.15), 0.4, 0.3, dust=0.55)
RUBBER = Mat((0.085, 0.08, 0.08), 0.18, dust=0.6)
GLOVE = Mat((0.16, 0.17, 0.19), 0.3, dust=0.6)
LAMP = Mat((1.0, 0.93, 0.78), 0.8, glow=3.2, dust=0.0)
GREEN = Mat((0.25, 1.0, 0.45), 0.6, glow=2.6, dust=0.0)
RED = Mat((1.0, 0.2, 0.12), 0.6, glow=2.6, dust=0.0)
SCREEN = Mat((0.25, 0.85, 1.0), 0.8, glow=1.5, dust=0.0)
YELLOW = Mat((0.95, 0.66, 0.08), 0.45, 0.1, dust=0.55)

# Joints in the rest pose, left side (+X)
J = {
    'pelvis': Vector((0, 0.005, 0.86)), 'spine': Vector((0, 0.005, 0.98)), 'chest': Vector((0, 0.005, 1.14)),
    'neck': Vector((0, 0.0, 1.40)), 'top': Vector((0, 0.0, 1.80)),
    'hip': Vector((0.092, 0.0, 0.84)), 'knee': Vector((0.102, -0.018, 0.475)), 'ankle': Vector((0.106, 0.012, 0.125)),
    'toe': Vector((0.11, -0.15, 0.05)),
    'shoulder': Vector((0.197, 0.005, 1.315)), 'elbow': Vector((0.283, 0.02, 1.065)), 'wrist': Vector((0.345, -0.02, 0.83)),
    'knuckle': Vector((0.366, -0.03, 0.74)),
    'tool': Vector((0, -0.42, 0.95)),
}


def side(v, s):
    return Vector((v.x * s, v.y, v.z))


def smooth(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def strip(part, path, radii, s, weights, mat_at, seg=20, bulge=None):
    """Smooth limb whose material is chosen per ring and side (outer, front)."""
    tmp = Part('tmp')
    tmp.tube(path, radii, SUIT, seg=seg, weights=weights, up=(1, 0, 0))
    n = len(path)
    for i in range(n - 1):
        for k in range(seg):
            a = (k + 0.5) / seg * math.tau
            tmp.mats[i * seg + k] = mat_at(i / (n - 1), s * math.cos(a), math.sin(a))
    part.add(tmp.verts, tmp.faces, tmp.mats, tmp.weights)
    return tmp


def slim_limb(part, joints, bones, radii, s, bellows, rings, mat_at, anchor=None):
    """Slim limb: smooth, ribbed only at the joint. radii: top, muscle, joint, muscle, bottom."""
    a, b, c = joints
    la, lb = (b - a).length, (c - b).length
    total = la + lb
    stops = [0, la * 0.4, la, la + lb * 0.35, total]
    path, radius, weights = [], [], []
    for i in range(rings + 1):
        d = total * i / rings
        p = a.lerp(b, d / la) if d < la else b.lerp(c, (d - la) / lb)
        for j in range(4):
            if d <= stops[j + 1] + 1e-6:
                r = radii[j] + (radii[j + 1] - radii[j]) * smooth((d - stops[j]) / (stops[j + 1] - stops[j]))
                break
        near = max(0.0, 1.0 - abs(d - la) / bellows)
        if near > 0:
            r *= 1.0 + (0.055 if i % 2 else -0.03) * min(1.0, near * 2)
        blend = smooth((d - la) / (bellows * 1.1) * 0.5 + 0.5)
        weight = {bones[0]: 1 - blend, bones[1]: blend}
        if anchor:
            share = 0.5 * (1 - smooth(d / 0.08))
            weight = {k: v * (1 - share) for k, v in weight.items()}
            weight[anchor] = share
        path.append(side(p, s))
        radius.append(r)
        weights.append(weight)
    strip(part, path, radius, s, weights, lambda u, out, front: mat_at(u, abs(u * total - la) / bellows, out, front))


def shoe(p, origin, layers, w):
    """Boot foot made of layers: round at the front, narrower at the heel; at the top it draws back to the shaft."""
    seg = 28
    verts, faces, mats = [], [], []
    for z, scale, _ in layers:
        for i in range(seg):
            a = i / seg * math.tau
            x, y = math.cos(a), math.sin(a)
            x = math.copysign(abs(x) ** 0.75, x)
            y = math.copysign(abs(y) ** 0.85, y)
            width = 0.056 - 0.008 * max(0.0, y) - 0.004 * max(0.0, -y)
            center = -0.046 + 0.062 * (1 - scale) / 0.6
            verts.append(origin + Vector((x * width * (0.35 + 0.65 * scale), center + y * 0.128 * scale, z)))
    for r in range(len(layers) - 1):
        for i in range(seg):
            j = (i + 1) % seg
            faces.append((r * seg + i, r * seg + j, (r + 1) * seg + j, (r + 1) * seg + i))
            mats.append(layers[r][2])
    last = (len(layers) - 1) * seg
    faces += [tuple(range(seg))[::-1], tuple(range(last, last + seg))]
    mats += [RUBBER, BOOT]
    p.add(verts, faces, mats, w)


def helmet(p, c, w):
    """Elongated helmet with an angular visor; the grille follows the visor edge."""
    outline = [(0, 40), (36, 41), (80, 13), (47, -33), (17, -58), (0, -60)]
    outline += [(-x, z) for x, z in outline[-2:0:-1]]
    seg = 56

    def edge(phi):
        d = Vector((math.cos(phi), math.sin(phi)))
        best = 0
        for (x0, z0), (x1, z1) in zip(outline, outline[1:] + outline[:1]):
            ex, ez = x1 - x0, z1 - z0
            det = d.x * -ez + ex * d.y
            if abs(det) < 1e-9:
                continue
            t = (x0 * -ez + ex * z0) / det
            k = (d.x * z0 - d.y * x0) / det
            if t > 0 and -1e-6 <= k <= 1 + 1e-6:
                best = max(best, t)
        return best

    raw = [edge(i / seg * math.tau) for i in range(seg)]
    limit = [math.radians((raw[i - 1] + 4 * raw[i] + raw[(i + 1) % seg]) / 6) for i in range(seg)]

    def surface(theta, phi, scale=1.0):
        x, y, z = math.sin(theta) * math.cos(phi), -math.cos(theta), math.sin(theta) * math.sin(phi)
        low, front = max(0.0, -z), max(0.0, -y)
        px = x * 0.142 * (1 - 0.20 * low ** 1.3) * (1 - 0.06 * front)
        py = y * (0.178 if y < 0 else 0.17) - 0.022 * low * front
        pz = z * 0.172 - 0.012 * low * front
        pz = max(pz, -0.128 - 0.05 * smooth(front * 1.3) + 0.03 * max(0.0, y))
        return c + Vector((px, py, pz)) * scale

    def grid(rows, mats):
        verts, faces, face_mats = [], [], []
        for row in rows:
            verts += row
        for r in range(len(rows) - 1):
            for i in range(seg):
                j = (i + 1) % seg
                faces.append((r * seg + i, (r + 1) * seg + i, (r + 1) * seg + j, r * seg + j))
                face_mats.append(mats(r, (i + 0.5) / seg * 360))
        p.add(verts, faces, face_mats, w)

    angles = [i / seg * math.tau for i in range(seg)]
    rows = [[surface(limit[i] * max(0.004, k / 14), angles[i], 0.985) for i in range(seg)] for k in range(15)]
    def copper(v):
        """Copper tint: dark ground reflected below, bright sky above."""
        d = v - c
        dark, mid, light, sky = Vector((0.20, 0.07, 0.03)), Vector((0.56, 0.24, 0.08)), Vector((0.92, 0.52, 0.22)), Vector((1.0, 0.84, 0.62))
        k = (d.z + 0.11) / 0.2
        color = dark.lerp(mid, smooth(k * 2)) if k < 0.5 else mid.lerp(light, smooth(k * 2 - 1))
        arc = (d.x * 0.5 + d.z) - 0.075
        return tuple(color.lerp(sky, 0.85 * smooth(1 - abs(arc) / 0.022) * smooth((d.x + 0.02) / 0.05)))

    glass = Mat(copper, 0.96, 0.7, glow=0.13, dust=0.03)

    def visor(r, phi):
        return glass
    grid(rows, visor)

    steps = [(0.0, 0.985), (0.012, 1.012), (0.05, 1.028), (0.07, 1.03), (0.12, 1.012), (0.22, 1.004), (0.34, 1.0), (0.405, 1.0), (0.41, 0.965), (0.44, 0.965), (0.445, 1.0), (0.54, 1.0), (0.64, 1.0), (0.74, 1.0), (0.84, 1.0), (0.93, 1.0), (0.998, 1.0)]
    rows = [[surface(limit[i] + (math.pi - limit[i]) * t, angles[i], scale) for i in range(seg)] for t, scale in steps]

    def shell(r, phi):
        if r == 0 or r in (7, 8, 9):
            return DARK
        if 79 < phi < 101 and 3 <= r <= 12:
            return TEAM
        return SHELL
    grid(rows, shell)

    # Light strips inside the visor edge light up the face
    for first, last in ((-58, 2), (178, 238)):
        path = [surface(limit[int(a / 360 * seg) % seg] * 0.93, math.radians(a), 0.995) for a in range(first, last + 1, 6)]
        p.tube(path, 0.0042, LED, seg=6, weights=w)
    for s in (-1, 1):
        # Temple module with a recessed lamp
        p.box((0.022, 0.082, 0.036), DARK, c + Vector((s * 0.126, -0.022, 0.064)), (-14, s * 12, s * 7), 0.009, weights=w)
        p.box((0.018, 0.012, 0.022), LAMP, c + Vector((s * 0.1215, -0.0655, 0.075)), (-14, s * 12, s * 7), 0.004, weights=w)
        p.box((0.016, 0.07, 0.05), TEAM, c + Vector((s * 0.140, 0.055, -0.02)), (20, 0, -s * 6), 0.008, weights=w)
    p.box((0.05, 0.03, 0.02), DARK, c + Vector((0, 0.165, -0.075)), bevel=0.006, weights=w)


def build_body():
    p = Part('Body')
    chest, pelvis, head = {'chest': 1}, {'pelvis': 1}, {'head': 1}

    # ---- Torso: tapered waist, with dark side panels ----
    profile = [
        # Height, width, depth, offset, weights, half width of the side panel in degrees
        (0.770, 0.075, 0.070, 0.005, {'pelvis': 1}, 90),
        (0.795, 0.138, 0.104, 0.005, {'pelvis': 1}, 34),
        (0.840, 0.164, 0.120, 0.006, {'pelvis': 1}, 30),
        (0.890, 0.160, 0.119, 0.005, {'pelvis': 0.9, 'spine': 0.1}, 30),
        (0.940, 0.147, 0.110, 0.003, {'pelvis': 0.55, 'spine': 0.45}, 36),
        (0.990, 0.140, 0.105, 0.002, {'spine': 1}, 42),
        (1.040, 0.145, 0.109, 0.001, {'spine': 0.8, 'chest': 0.2}, 42),
        (1.100, 0.162, 0.121, 0.0, {'spine': 0.35, 'chest': 0.65}, 36),
        (1.170, 0.180, 0.133, 0.0, {'chest': 1}, 28),
        (1.240, 0.191, 0.138, 0.0, {'chest': 1}, 22),
        (1.300, 0.190, 0.133, 0.002, {'chest': 1}, 16),
        (1.350, 0.168, 0.119, 0.004, {'chest': 1}, 0),
        (1.388, 0.125, 0.103, 0.004, {'chest': 1}, 0),
        (1.405, 0.098, 0.094, 0.003, {'chest': 1}, 0),
    ]
    seg = 40

    def point(a, row, lift=0.0):
        z, w, d, y = row[:4]
        k = 1.0 - 0.035 * math.cos(4 * a)
        return Vector((math.cos(a) * (w * k + lift), math.sin(a) * (d * k + lift) + y, z))

    def panel_angle(i, half):
        """Shifts the grid lines so the panel edge lies exactly on a line."""
        quarter, k = divmod(i, 10)
        if quarter % 2:
            k = 10 - k
        half = max(6, min(half, 60))
        a = k * half / 3 if k <= 3 else half + (k - 3) * (90 - half) / 7
        return math.radians((quarter + 1) * 90 - a if quarter % 2 else quarter * 90 + a)

    verts, faces, mats, weights = [], [], [], []
    for row in profile:
        for i in range(seg):
            verts.append(point(panel_angle(i, row[5]), row))
            weights.append(row[4])
    for r in range(len(profile) - 1):
        for i in range(seg):
            j = (i + 1) % seg
            faces.append((r * seg + i, r * seg + j, (r + 1) * seg + j, (r + 1) * seg + i))
            k = i % 20
            mats.append(TEXTILE if (k < 3 or k >= 17) and profile[r][5] > 0 or r == 0 else SUIT)
    faces.append(tuple(range(seg))[::-1])
    mats.append(TEXTILE)
    p.add(verts, faces, mats, weights)

    # Fine seams: two curved vertical seams at the front, waist line, collar line
    for s in (-1, 1):
        for base, bend in ((-90, 30), (90, 34)):
            angles = [math.radians(base + s * (bend + 7 * math.sin(i / (len(profile) - 3) * math.pi))) for i in range(len(profile) - 2)]
            p.tube([point(a, row, 0.0008) for a, row in zip(angles, profile[1:-1])], 0.0032, SEAM, seg=5, weights=[row[4] for row in profile[1:-1]], cap=False)
    for row, lift, thick, mat in ((profile[4], 0.004, 0.011, DARK), (profile[11], 0.0, 0.0035, SEAM)):
        p.tube([point(i / 32 * math.tau, row, lift) for i in range(32)], thick, mat, seg=6, weights=row[4], closed=True)

    # ---- Collar: ribbed dark fabric up under the helmet ----
    path, radius, ring_weights = [], [], []
    for i in range(13):
        k = i / 12
        path.append((0, 0.004 + 0.004 * k, 1.385 + 0.135 * k))
        radius.append((0.101 - 0.012 * math.sin(k * math.pi)) * (1.02 if i % 2 else 0.985))
        ring_weights.append({'chest': 1 - smooth(k), 'head': smooth(k)})
    p.tube(path, radius, TEXTILE, seg=22, weights=ring_weights, up=(1, 0, 0))
    p.lathe([(0.134, 1.372), (0.131, 1.396), (0.117, 1.411), (0.104, 1.409), (0.102, 1.39)], SHELL, (0, 0.004, 0), seg=30, weights=chest, squash=(0.92, 1.04))
    p.torus((0, 0.004, 1.411), (0, 0, 1), 0.111, 0.0045, TEAM, seg=30, sides=6, weights=chest, squash=(0.92, 1.04))

    # ---- Flat chest plate with light band and connectors ----
    for s in (-1, 1):
        p.box((0.112, 0.026, 0.135), SHELL, (s * 0.066, -0.131, 1.250), (5, 0, s * 13), 0.011, (0.95, 1), (s * 0.012, 0), 3, weights=chest)
        p.box((0.056, 0.008, 0.014), TEAM, (s * 0.078, -0.145, 1.296), (5, 0, s * 13), 0.003, weights=chest)
        p.box((0.062, 0.02, 0.05), DARK, (s * 0.058, -0.124, 1.145), (9, 0, s * 11), 0.008, weights=chest)
        p.cyl((s * 0.058, -0.130, 1.145), (s * 0.061, -0.146, 1.143), 0.015, METAL, seg=14, bevel=0.004, weights=chest)
    p.box((0.022, 0.018, 0.118), DARK, (0, -0.141, 1.250), (5, 0, 0), 0.005, weights=chest)
    p.box((0.008, 0.006, 0.085), LED, (0, -0.150, 1.255), (5, 0, 0), 0.002, weights=chest)
    p.box((0.05, 0.012, 0.034), DARK, (0.074, -0.146, 1.238), (5, 0, 13), 0.004, weights=chest)
    p.box((0.04, 0.005, 0.024), SCREEN, (0.0745, -0.1525, 1.239), (5, 0, 13), 0.002, weights=chest)

    # ---- Belt with flat pouches ----
    for s in (-1, 1):
        p.box((0.03, 0.095, 0.075), DARK, (s * 0.163, -0.012, 0.892), (0, s * 4, 0), 0.01, weights=pelvis)
        p.box((0.008, 0.075, 0.012), TEAM, (s * 0.179, -0.012, 0.915), (0, s * 4, 0), 0.002, weights=pelvis)
        p.box((0.05, 0.022, 0.05), DARK, (s * 0.072, -0.118, 0.905), (0, 0, s * 14), 0.008, weights=pelvis)
    p.box((0.05, 0.016, 0.028), METAL, (0, -0.112, 0.938), bevel=0.006, weights={'pelvis': 0.5, 'spine': 0.5})

    helmet(p, Vector((0, 0.002, 1.60)), head)

    # ---- Slim backpack ----
    p.box((0.265, 0.095, 0.37), SHELL, (0, 0.168, 1.205), (-2, 0, 0), 0.03, (0.84, 0.75), (0, -0.01), 3, weights=chest)
    p.box((0.175, 0.03, 0.25), DARK, (0, 0.212, 1.215), (2, 0, 0), 0.012, (0.84, 1), weights=chest)
    p.box((0.15, 0.016, 0.092), TEAM, (0, 0.228, 1.268), (2, 0, 0), 0.007, (0.95, 1), weights=chest)
    p.text('07', 0.072, 0.002, SHELL, (0, 0.2375, 1.268), (88, 0, 180), weights=chest)
    for s in (-1, 1):
        p.cyl((s * 0.128, 0.165, 1.035), (s * 0.118, 0.160, 1.33), 0.029, METAL, seg=14, bevel=0.012, weights=chest)
        p.cyl((s * 0.1262, 0.164, 1.09), (s * 0.1252, 0.1635, 1.12), 0.0305, TEAM, seg=14, weights=chest)
        p.box((0.008, 0.008, 0.1), LED, (s * 0.052, 0.2285, 1.155), (2, 0, 0), 0.002, weights=chest)
        # Narrow straps over the shoulder
        p.tube([(s * 0.085, -0.134, 1.305), (s * 0.098, -0.110, 1.350), (s * 0.103, -0.02, 1.388), (s * 0.103, 0.06, 1.378), (s * 0.1, 0.125, 1.335)],
               0.019, DARK, seg=8, squash=(1, 0.3), up=(1, 0, 0), weights=chest)
    p.box((0.07, 0.014, 0.018), DARK, (0, 0.228, 1.19), (2, 0, 0), 0.003, weights=chest)
    p.box((0.012, 0.008, 0.008), GREEN, (-0.018, 0.236, 1.19), bevel=0.001, weights=chest)
    p.box((0.012, 0.008, 0.008), GREEN, (0.0, 0.236, 1.19), bevel=0.001, weights=chest)
    p.box((0.012, 0.008, 0.008), RED, (0.018, 0.236, 1.19), bevel=0.001, weights=chest)
    p.box((0.014, 0.05, 0.11), DARK, (0.088, 0.172, 1.42), (-12, 0, 0), 0.005, (0.6, 0.45), weights=chest)

    # ---- Arms and legs ----
    for s, n in ((1, 'L'), (-1, 'R')):
        def arm_mat(u, near, out, front):
            if near < 1:
                return TEXTILE
            return TEXTILE if out < -0.62 else SUIT

        def leg_mat(u, near, out, front):
            if near < 0.62:
                return TEXTILE
            return TEXTILE if out < -0.55 and u < 0.9 else SUIT

        upper, fore, hand = {f'upper.{n}': 1}, {f'fore.{n}': 1}, {f'hand.{n}': 1}
        slim_limb(p, (J['shoulder'], J['elbow'], J['wrist']), (f'upper.{n}', f'fore.{n}'), (0.078, 0.066, 0.053, 0.055, 0.043), s, 0.062, 30, arm_mat, 'chest')

        # Shoulder made of two flat, overlapping shells, the upper one in team colour
        cap = {f'upper.{n}': 0.65, 'chest': 0.35}
        shoulder = side(J['shoulder'], s)
        p.sphere(shoulder + Vector((s * 0.012, 0, -0.012)), (0.077, 0.084, 0.088), DARK, seg=20, rings=7, weights=cap, low=-18, r=(0, s * 34, 0))
        p.sphere(shoulder + Vector((s * 0.015, 0, -0.004)), (0.082, 0.089, 0.090), SHELL, seg=20, rings=7, weights=cap, low=2, r=(0, s * 34, 0))
        p.sphere(shoulder + Vector((s * 0.018, 0, 0.002)), (0.084, 0.091, 0.092), TEAM, seg=20, rings=5, weights=cap, low=38, r=(0, s * 34, 0))

        direction = side((J['wrist'] - J['elbow']).normalized(), s)
        wrist, elbow = side(J['wrist'], s), side(J['elbow'], s)
        tilt = math.degrees(math.atan2(direction.x, -direction.z))
        middle = elbow.lerp(wrist, 0.58)
        # Forearm guard, the left one with a screen
        p.box((0.026, 0.078, 0.135), SHELL, middle + Vector((s * 0.043, -0.004, 0.012)), (0, -tilt, 0), 0.011, (1, 1.12), segments=3, weights=fore)
        if s > 0:
            p.box((0.012, 0.06, 0.088), DARK, middle + Vector((s * 0.058, -0.004, 0.016)), (0, -tilt, 0), 0.004, weights=fore)
            p.box((0.005, 0.048, 0.072), SCREEN, middle + Vector((s * 0.0645, -0.004, 0.0175)), (0, -tilt, 0), 0.002, weights=fore)
        else:
            p.box((0.008, 0.02, 0.1), TEAM, middle + Vector((s * 0.057, -0.004, 0.014)), (0, -tilt, 0), 0.003, weights=fore)
        p.cyl(wrist - direction * 0.03, wrist + direction * 0.006, 0.050, DARK, r1=0.048, seg=20, bevel=0.006, weights=fore)
        p.cyl(wrist - direction * 0.040, wrist - direction * 0.030, 0.0495, TEAM, seg=20, weights=fore)

        # Glove: white back, dark fingertips
        palm = wrist + direction * 0.047
        p.sphere(palm, (0.030, 0.046, 0.054), SUIT, seg=14, rings=8, weights=hand, r=(0, -tilt, 0))
        p.sphere(palm - Vector((s * 0.007, 0, 0.002)), (0.028, 0.041, 0.048), GLOVE, seg=14, rings=8, weights=hand, r=(0, -tilt, 0))
        for f in range(4):
            length = (0.9, 1.04, 1.0, 0.84)[f]
            base = palm + direction * 0.030 + Vector((0, -0.033 + f * 0.0215, 0))
            path = [base, base + direction * 0.03 * length + Vector((-s * 0.005, 0, 0)), base + direction * 0.052 * length + Vector((-s * 0.018, 0, 0)), base + direction * 0.064 * length + Vector((-s * 0.032, 0, 0))]
            p.tube(path, [0.0125, 0.013, 0.012, 0.0085], [SUIT, GLOVE, GLOVE, GLOVE], seg=8, weights=hand)
        p.tube([palm + Vector((0, -0.034, 0.016)), palm + Vector((-s * 0.014, -0.056, -0.008)), palm + Vector((-s * 0.028, -0.060, -0.032))],
               [0.0135, 0.0135, 0.0095], [SUIT, GLOVE, GLOVE], seg=8, weights=hand)

        # ---- Leg ----
        foot_top = J['ankle'] + Vector((0, 0.004, 0.05))
        slim_limb(p, (J['hip'], J['knee'], foot_top), (f'thigh.{n}', f'shin.{n}'), (0.094, 0.090, 0.064, 0.066, 0.052), s, 0.085, 34, leg_mat)
        shin, thigh, foot = {f'shin.{n}': 1}, {f'thigh.{n}': 1}, {f'foot.{n}': 1}
        knee, hip, ankle = side(J['knee'], s), side(J['hip'], s), side(J['ankle'], s)
        # Slim thigh plate and narrow knee shield
        p.box((0.018, 0.088, 0.15), SHELL, hip + Vector((s * 0.084, -0.012, -0.155)), (0, s * 2, 0), 0.008, (1, 0.9), segments=3, weights=thigh)
        p.box((0.007, 0.016, 0.112), TEAM, hip + Vector((s * 0.094, -0.012, -0.155)), (0, s * 2, 0), 0.002, weights=thigh)
        p.box((0.07, 0.022, 0.082), SHELL, knee + Vector((0, -0.062, 0.002)), (3, 0, 0), 0.010, (0.8, 1), segments=3, weights={f'shin.{n}': 0.6, f'thigh.{n}': 0.4})

        # Tall black boot with shin plate
        boot = [ankle + Vector((0, 0.002, z)) for z in (-0.055, -0.02, 0.03, 0.09, 0.15, 0.205, 0.212)]
        p.tube(boot, [0.060, 0.061, 0.057, 0.062, 0.070, 0.073, 0.068], BOOT, seg=20, up=(1, 0, 0),
               weights=[{f'foot.{n}': w, f'shin.{n}': 1 - w} for w in (1, 0.8, 0.35, 0, 0, 0, 0)])
        p.torus(ankle + Vector((0, 0.002, 0.203)), (0, 0, 1), 0.0725, 0.0055, TEAM, seg=22, sides=6, weights=shin)
        p.box((0.062, 0.02, 0.125), SHELL, ankle + Vector((0, -0.065, 0.125)), (5, 0, 0), 0.009, (1.15, 1), segments=3, weights=shin)
        layers = ((0.004, 0.96, RUBBER), (0.012, 1.0, RUBBER), (0.026, 1.0, RUBBER), (0.028, 0.95, SEAM), (0.033, 0.95, SEAM), (0.036, 0.97, BOOT), (0.058, 0.94, BOOT), (0.078, 0.82, BOOT), (0.094, 0.60, BOOT), (0.104, 0.40, BOOT))
        shoe(p, Vector((ankle.x, 0, 0)), layers, foot)
        p.box((0.05, 0.05, 0.012), SHELL, (ankle.x, -0.118, 0.0835), (24, 0, 0), 0.005, weights=foot)
        for k in range(6):
            p.box((0.088 if 0 < k < 5 else 0.06, 0.018, 0.012), RUBBER, (ankle.x, -0.150 + k * 0.044, 0.006), bevel=0.003, weights=foot)
    return p


def build_drill():
    """Rock drill with two handles, held upright in front of the body."""
    o = J['tool']
    tool, bit = {'tool': 1}, {'bit': 1}
    p = Part('Drill')
    p.cyl(o + Vector((0, 0, -0.22)), o + Vector((0, 0, 0.13)), 0.07, YELLOW, seg=16, bevel=0.02, weights=tool)
    p.cyl(o + Vector((0, 0, 0.12)), o + Vector((0, 0, 0.19)), 0.05, DARK, seg=14, bevel=0.012, weights=tool)
    p.cyl(o + Vector((0, 0, -0.30)), o + Vector((0, 0, -0.21)), 0.048, METAL, r1=0.06, seg=14, bevel=0.01, weights=tool)
    for z in (-0.15, -0.05, 0.05):
        p.torus(o + Vector((0, 0, z)), (0, 0, 1), 0.071, 0.009, DARK, seg=16, sides=6, weights=tool)
    for s in (-1, 1):
        p.tube([o + Vector((0, 0, 0.145)), o + Vector((s * 0.1, 0, 0.16)), o + Vector((s * 0.17, 0, 0.145))], [0.02, 0.02, 0.02], METAL, seg=8, weights=tool)
        p.cyl(o + Vector((s * 0.13, 0, 0.152)), o + Vector((s * 0.25, 0, 0.12)), 0.026, RUBBER, seg=10, bevel=0.006, weights=tool)
    p.box((0.06, 0.05, 0.09), DARK, o + Vector((0, 0.075, 0.0)), bevel=0.01, weights=tool)
    p.cyl(o + Vector((0, -0.068, 0.06)), o + Vector((0, -0.084, 0.06)), 0.02, GREEN, seg=10, weights=tool)
    # Drill rod with spiral
    p.cyl(o + Vector((0, 0, -0.78)), o + Vector((0, 0, -0.29)), 0.026, METAL, seg=10, weights=bit)
    p.cyl(o + Vector((0, 0, -0.90)), o + Vector((0, 0, -0.78)), 0.004, METAL, r1=0.05, seg=10, weights=bit)
    helix = [o + Vector((math.cos(i * 0.7) * 0.034, math.sin(i * 0.7) * 0.034, -0.80 + i * 0.0115)) for i in range(42)]
    p.tube(helix, 0.011, DARK, seg=6, weights=bit)
    return p


def build_torch():
    """Welding torch; the flame itself is made in Unity."""
    o = J['tool']
    w = {'tool': 1}
    p = Part('Torch')
    p.tube([o + Vector((0, 0.10, -0.03)), o + Vector((0, 0.02, 0.0)), o + Vector((0, -0.08, 0.005))], [0.026, 0.028, 0.024], RUBBER, seg=10, weights=w)
    p.tube([o + Vector((0, -0.08, 0.005)), o + Vector((0, -0.16, 0.0)), o + Vector((0, -0.21, -0.04))], [0.014, 0.013, 0.011], METAL, seg=8, weights=w)
    p.cyl(o + Vector((0, -0.205, -0.035)), o + Vector((0, -0.235, -0.063)), 0.017, YELLOW, r1=0.01, seg=10, weights=w)
    p.cyl(o + Vector((0, 0.03, 0.02)), o + Vector((0, 0.03, 0.05)), 0.018, YELLOW, seg=10, bevel=0.004, weights=w)
    p.tube([o + Vector((0, 0.10, -0.03)), o + Vector((0.01, 0.17, -0.10)), o + Vector((0.0, 0.2, -0.22))], 0.012, DARK, seg=6, weights=w)
    return p


def build_crate(kind):
    """Transport crate with visible contents: Ice, Iron or Silicon."""
    o = J['tool']
    w = {'tool': 1}
    p = Part(f'Crate{kind}')
    ice = Mat((0.60, 0.86, 0.97), 0.9, glow=0.22, dust=0.05)
    quartz = Mat((0.80, 0.68, 0.95), 0.93, glow=0.16, dust=0.05)
    rock = Mat((0.22, 0.16, 0.15), 0.25, 0.1, dust=0.3)
    ore = Mat((0.86, 0.42, 0.20), 0.72, 0.75, glow=0.12, dust=0.05)
    p.box((0.44, 0.32, 0.22), TEAM, o + Vector((0, 0, -0.02)), bevel=0.02, weights=w)
    for z in (-0.12, 0.085):
        p.box((0.47, 0.35, 0.04), METAL, o + Vector((0, 0, z)), bevel=0.012, weights=w)
    for s in (-1, 1):
        p.box((0.03, 0.12, 0.05), RUBBER, o + Vector((s * 0.235, 0, 0.02)), bevel=0.01, weights=w)
        p.box((0.05, 0.36, 0.22), METAL, o + Vector((s * 0.14, 0, -0.02)), bevel=0.012, weights=w)
    p.box((0.4, 0.28, 0.02), DARK, o + Vector((0, 0, 0.095)), bevel=0.004, weights=w)
    for i, (x, y, size, lean) in enumerate([(-0.11, 0.03, 0.095, 14), (0.02, -0.04, 0.12, -9), (0.12, 0.04, 0.085, 24), (-0.04, 0.07, 0.075, -22), (0.1, -0.07, 0.07, 8), (-0.13, -0.07, 0.07, -15)]):
        p.matrix = at(*(o + Vector((x, y, 0.09)))) @ rot(lean, lean * 0.7, i * 50)
        if kind == 'Iron':
            p.box((size * 1.15, size, size * 1.1), rock, (0, 0, size * 0.45), bevel=size * 0.22, segments=1, weights=w)
            p.box((size * 0.6, size * 0.5, size * 0.5), ore, (size * 0.25, -size * 0.2, size * 0.85), (20, 35, 10), size * 0.08, segments=1, weights=w)
            continue
        mat, slim = (ice, 0.42) if kind == 'Ice' else (quartz, 0.27)
        p.cyl((0, 0, -0.02), (0, 0, size), size * slim, mat, r1=size * slim * 0.86, seg=6, weights=w)
        p.cyl((0, 0, size), (0, 0, size * 1.5), size * slim * 0.86, mat, r1=0.004, seg=6, weights=w)
    return p
