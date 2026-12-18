"""Faction add-ons for any building: "same shape, own skin".

Tharsis Consortium: glass domes and solar panels on free roof spots (parts Tharsis_Kit, Tharsis_Glass).
Solar Union: riveted armour plates on the walls and sandbag rows at the front (part Union_Kit).
The game shows only the owner's parts. Spots are found by casting rays at the building's body.
"""
import math

from mathutils import Vector
from mathutils.bvhtree import BVHTree

from build_command_center import DARK, FRAME, GLASS, LED, METAL, SOLAR, YELLOW
from build_military import ARMOR, SANDBAG
from marslib import Mat, Part

GOLD = Mat((0.86, 0.62, 0.26), 0.75, 0.9, dust=0.3)
RIVET = Mat((0.40, 0.41, 0.42), 0.5, 0.7, dust=0.6)
PLANT = Mat((0.30, 0.62, 0.22), 0.35, glow=0.25, dust=0.1)

# Buildings without a usable roof or walls, or too small for add-ons
SKIP = {'PowerPylon', 'Wall', 'Gate', 'Minefield', 'Scaffold', 'Deposits', 'SensorMast', 'GunTurret', 'MissileTurret',
        'SolarArray', 'AutoDrill', 'SupplyPad'}


def make(name, parts):
    if name in SKIP:
        return [], []
    # Moving parts count too, so nothing grows through a turning dish
    verts, faces = [], []
    for part in parts:
        faces += [[i + len(verts) for i in face] for face in part.faces]
        verts += list(part.verts)
    tree = BVHTree.FromPolygons(verts, faces)
    tall = [v for v in parts[0].verts if v.z > 0.6]
    low = Vector((min(v.x for v in tall), min(v.y for v in tall), 0))
    high = Vector((max(v.x for v in tall), max(v.y for v in tall), max(v.z for v in tall)))
    tharsis, glass = Part('Tharsis_Kit'), Part('Tharsis_Glass')
    tharsis_kit(tree, low, high, tharsis, glass)
    union = Part('Union_Kit')
    union_kit(tree, low, high, union)
    parts = [p for p in (tharsis, union) if p.verts]
    return parts, [glass] if glass.verts else []


def roof_at(tree, x, y, top):
    hit = tree.ray_cast(Vector((x, y, top + 5)), Vector((0, 0, -1)), 40)
    return hit if hit[0] is not None else None


def flat_spot(tree, x, y, top, radius):
    """Height of a flat roof patch of this radius around (x, y), or None."""
    centre = roof_at(tree, x, y, top)
    if centre is None or centre[1].z < 0.95 or centre[0].z < 1.4:
        return None
    for a in range(8):
        angle = a / 8 * math.tau
        side = roof_at(tree, x + math.cos(angle) * radius, y + math.sin(angle) * radius, top)
        if side is None or abs(side[0].z - centre[0].z) > 0.04 or side[1].z < 0.95:
            return None
    return centre[0].z


def best_spots(tree, low, high, radius, count):
    """Highest flat roof spots, at least a dome apart, back half first."""
    found = []
    steps = 9
    for i in range(steps):
        for k in range(steps):
            x = low.x + (high.x - low.x) * (i + 0.5) / steps
            y = low.y + (high.y - low.y) * (k + 0.5) / steps
            z = flat_spot(tree, x, y, high.z, radius * 1.15)
            if z is not None:
                found.append((z + (0.4 if y > (low.y + high.y) / 2 else 0) + abs(x) * 0.02, Vector((x, y, z))))
    found.sort(key=lambda f: -f[0])
    chosen = []
    for _, spot in found:
        if all((spot - c).length > radius * 2.6 for c in chosen):
            chosen.append(spot)
        if len(chosen) == count:
            break
    return chosen


def tharsis_kit(tree, low, high, kit, glass):
    # A small glass pod with plants on free foundation at the front left
    side = -1
    pod = free_ground(tree, low, high, side)
    if pod is None:
        side = 1
        pod = free_ground(tree, low, high, side)
    if pod is not None:
        x, y, base = pod
        centre = Vector((x - side * 0.55, y + 0.6, base))
        kit.cyl(centre, centre + Vector((0, 0, 0.18)), 0.62, FRAME, seg=20, bevel=0.03)
        kit.torus(centre + Vector((0, 0, 0.19)), (0, 0, 1), 0.58, 0.04, GOLD, seg=20, sides=6)
        for k in range(5):
            a = k / 5 * math.tau
            kit.sphere(tuple(centre + Vector((math.cos(a) * 0.3, math.sin(a) * 0.3, 0.32))), (0.13, 0.13, 0.2), PLANT, 8, 5)
        glass.sphere(tuple(centre + Vector((0, 0, 0.18))), 0.56, GLASS, 18, 7, low=0)
        for k in range(3):
            a = k / 3 * math.pi
            arc = [centre + Vector((math.cos(a) * math.cos(t) * 0.57, math.sin(a) * math.cos(t) * 0.57, 0.18 + math.sin(t) * 0.57))
                   for t in [math.pi * j / 10 for j in range(11)]]
            kit.tube(arc, 0.02, GOLD, seg=5)
    size = min(high.x - low.x, high.y - low.y)
    radius = max(0.5, min(1.3, size * 0.17))
    spots = []
    for scale in (1.0, 0.8, 0.62, 0.48):
        spots = best_spots(tree, low, high, max(0.42, radius * scale), 2)
        if spots:
            radius = max(0.42, radius * scale)
            break
    for index, spot in enumerate(spots):
        if index == 0:
            # Glass dome on a gold-rimmed ring, lit from inside
            kit.cyl(spot, spot + Vector((0, 0, 0.14)), radius * 1.1, FRAME, seg=24, bevel=0.03)
            kit.torus(spot + Vector((0, 0, 0.15)), (0, 0, 1), radius * 1.02, 0.045, GOLD, seg=24, sides=6)
            kit.cyl(spot + Vector((0, 0, 0.14)), spot + Vector((0, 0, 0.2)), radius * 0.35, LED, seg=12)
            glass.sphere(tuple(spot + Vector((0, 0, 0.14))), radius, GLASS, 20, 8, low=0)
            # Gold ribs over the glass, so the dome reads from afar
            for k in range(4):
                a = k / 4 * math.pi
                arc = [spot + Vector((math.cos(a) * math.cos(t) * radius * 1.01, math.sin(a) * math.cos(t) * radius * 1.01, 0.14 + math.sin(t) * radius * 1.01))
                       for t in [math.pi * j / 12 for j in range(13)]]
                kit.tube(arc, 0.03, GOLD, seg=5)
            kit.sphere(tuple(spot + Vector((0, 0, 0.16 + radius))), 0.08, GOLD, 8, 5)
            mast = spot + Vector((radius * 0.8, radius * 0.4, 0.14))
            kit.cyl(mast, mast + Vector((0, 0, radius * 1.6)), 0.025, METAL, seg=6)
            kit.sphere(tuple(mast + Vector((0, 0, radius * 1.6 + 0.03))), 0.05, GOLD, 8, 5)
        else:
            # Tilted solar panels on struts
            for s in (-1, 1):
                c = spot + Vector((s * radius * 0.55, 0, 0.32))
                kit.box((radius * 1.0, radius * 1.5, 0.05), FRAME, tuple(c), (22, 0, 0), 0.01)
                kit.box((radius * 0.92, radius * 1.42, 0.03), SOLAR, tuple(c + Vector((0, 0, 0.03))), (22, 0, 0), 0.005)
                kit.cyl(spot + Vector((s * radius * 0.55, 0, 0)), c, 0.03, METAL, seg=6)


def union_kit(tree, low, high, kit):
    # Riveted armour plates on the front and the sides at chest height
    z = 1.15
    plates = 0
    width = high.x - low.x
    for i in range(5):
        x = low.x + width * (i + 0.5) / 5
        hit = tree.ray_cast(Vector((x, low.y - 4, z)), Vector((0, 1, 0)), 12)
        if hit[0] is None or hit[1].y > -0.8 or plates >= 3 or i == 2:
            continue
        plate(kit, hit[0], hit[1])
        plates += 1
    for s in (-1, 1):
        y = (low.y + high.y) / 2
        edge = high.x if s > 0 else low.x
        hit = tree.ray_cast(Vector((edge + s * 4, y, z)), Vector((-s, 0, 0)), 12)
        if hit[0] is not None and abs(hit[1].x) > 0.8:
            plate(kit, hit[0], hit[1])
    # Sandbag nests on free foundation near the front corners
    for s in (-1, 1):
        nest = free_ground(tree, low, high, s)
        if nest is None:
            continue
        x, y, base = nest
        bags(kit, (x, y + 1.1), (x, y), base)
        bags(kit, (x, y), (x - s * 1.3, y), base)


def free_ground(tree, low, high, s):
    """A spot on the foundation (not on the building) near the front corner on side s."""
    corner_x = high.x if s > 0 else low.x
    for inward in (0.4, 0.9, 1.4, 1.9, 2.4):
        for forward in (0.5, 1.0, 1.5, 2.0):
            x, y = corner_x - s * inward, low.y + forward
            ok = True
            for dx in (-1.4 * s, 0, 0.3 * s):
                for dy in (0, 1.2):
                    hit = tree.ray_cast(Vector((x + dx, y + dy, 30)), Vector((0, 0, -1)), 60)
                    if hit[0] is None or not 0.15 < hit[0].z < 0.45 or hit[1].z < 0.95:
                        ok = False
            if ok:
                return x, y, tree.ray_cast(Vector((x, y, 30)), Vector((0, 0, -1)), 60)[0].z
    return None


def plate(kit, point, normal):
    n = normal.normalized()
    side = Vector((0, 0, 1)).cross(n).normalized()
    centre = point + n * 0.06
    yaw = math.degrees(math.atan2(n.x, -n.y))
    kit.box((1.3, 0.12, 1.15), ARMOR, tuple(centre), (0, 0, yaw), 0.04)
    for k in range(6):
        kit.box((0.2, 0.05, 0.16), (YELLOW, DARK)[k % 2], tuple(centre + n * 0.07 + side * (k - 2.5) * 0.2 + Vector((0, 0, 0.42))), (0, 0, yaw), 0.0)
    for sx in (-0.54, 0.54):
        for sz in (-0.45, 0.2):
            kit.bolts([centre + n * 0.05 + side * sx + Vector((0, 0, sz))], n, 0.04, RIVET)


def bags(kit, a, b, base):
    a, b = Vector((*a, 0)), Vector((*b, 0))
    count = max(1, round((b - a).length / 0.62))
    angle = math.degrees(math.atan2((b - a).y, (b - a).x))
    for row in range(2):
        for i in range(count - row):
            c = a.lerp(b, (i + 0.5 + row * 0.5) / count)
            kit.box((0.6, 0.36, 0.22), SANDBAG, (c.x, c.y, base + 0.12 + row * 0.2), (0, 0, angle + (i * 37 % 7 - 3)), 0.09, (0.9, 0.85))
