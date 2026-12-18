"""Visible research upgrades for vehicles: Vehicle Plating I and II.

Upg_Plating1: riveted skirt plates along both flanks.
Upg_Plating2: a second, lower row of skirts plus a front and a rear plate.
The game shows each part once that level is researched. Spots are found by casting rays at the body.
"""
from mathutils import Vector
from mathutils.bvhtree import BVHTree

from marslib import Mat, Part

PLATE = Mat((0.34, 0.35, 0.37), 0.5, 0.3, dust=0.75, wear=0.55)
EDGE = Mat((0.95, 0.55, 0.08), 0.45, 0.1, dust=0.6)
RIVET = Mat((0.55, 0.56, 0.58), 0.6, 0.7, dust=0.5)


def vehicle(body):
    tree = BVHTree.FromPolygons(body.verts, body.faces)
    xs = [v.x for v in body.verts]
    ys = [v.y for v in body.verts if v.z > 0.9]
    width, front, back = max(xs), min(ys), max(ys)
    first, second = Part('Upg_Plating1'), Part('Upg_Plating2')
    length = back - front
    count = max(3, round(length / 0.85))
    for s in (-1, 1):
        for i in range(count):
            y = front + length * (i + 0.5) / count
            for part, z in ((first, 1.25), (second, 0.98)):
                hit = tree.ray_cast(Vector((s * (width + 3), y, z)), Vector((-s, 0, 0)), 10)
                if hit[0] is None or abs(hit[1].x) < 0.6:
                    continue
                skirt(part, hit[0] + Vector((s * 0.07, 0, 0)), s, length / count * 0.92)
    for part, y0, direction in ((second, front - 3, 1), (second, back + 3, -1)):
        for x in (-0.45, 0.45):
            hit = tree.ray_cast(Vector((x, y0, 1.15)), Vector((0, direction, 0)), 10)
            if hit[0] is None:
                continue
            c = hit[0] - Vector((0, direction * 0.07, 0))
            part.box((0.8, 0.1, 0.42), PLATE, tuple(c), (direction * -14, 0, 0), 0.03)
            part.box((0.82, 0.11, 0.06), EDGE, tuple(c + Vector((0, -direction * 0.01, 0.2))), (direction * -14, 0, 0), 0.01)
            part.bolts([c + Vector((sx, -direction * 0.06, sz)) for sx in (-0.32, 0.32) for sz in (-0.12, 0.12)], (0, -direction, 0), 0.03, RIVET)
    return [p for p in (first, second) if p.verts]


def skirt(part, centre, s, length):
    part.box((0.08, length, 0.36), PLATE, tuple(centre), (0, s * 4, 0), 0.025)
    part.box((0.09, length, 0.05), EDGE, tuple(centre + Vector((s * 0.005, 0, 0.17))), (0, s * 4, 0), 0.01)
    part.bolts([centre + Vector((s * 0.05, dy, dz)) for dy in (-length * 0.38, length * 0.38) for dz in (-0.1, 0.08)], (s, 0, 0), 0.028, RIVET)
