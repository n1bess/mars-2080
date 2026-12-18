"""Toolkit for all Mars models: shapes, surfaces, shading and FBX export.

Axes in Blender: the front is -Y, the model's left is +X, up is +Z.
Surfaces are stored in the vertices instead of textures:
  Colour "Col" | UV "SM" = smoothness, metal | UV "GD" = glow, dust | UV "AT" = shading, team colour
"""
import math
import random

import bmesh
import bpy
from mathutils import Matrix, Vector, noise
from mathutils.bvhtree import BVHTree


class Mat:
    def __init__(self, color, smooth=0.3, metal=0.0, glow=0.0, dust=0.6, team=0.0, wear=0.35):
        self.color = color
        self.smooth = smooth
        self.metal = metal
        self.glow = glow
        self.dust = dust
        self.team = team
        self.wear = wear

    def worn(self):
        """Chipped edges: lighter and shinier than the surface."""
        c = tuple(v + (1.0 - v) * self.wear * 0.55 for v in self.color)
        return Mat(c, min(1.0, self.smooth + 0.12), self.metal, self.glow, self.dust * 0.5, self.team * (1 - self.wear * 0.4), 0)

    def shade(self, factor):
        c = tuple(min(1.0, v * factor) for v in self.color)
        return Mat(c, self.smooth, self.metal, self.glow, self.dust, self.team, self.wear)


def srgb_to_linear(v):
    return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4


def rot(x=0, y=0, z=0):
    return (Matrix.Rotation(math.radians(z), 4, 'Z') @ Matrix.Rotation(math.radians(y), 4, 'Y')
            @ Matrix.Rotation(math.radians(x), 4, 'X'))


def at(x=0, y=0, z=0):
    return Matrix.Translation((x, y, z))


def basis_from(axis):
    axis = Vector(axis).normalized()
    side = axis.cross(Vector((0, 0, 1)) if abs(axis.z) < 0.9 else Vector((1, 0, 0))).normalized()
    return axis, side, axis.cross(side).normalized()


class Part:
    """Collects shapes for exactly one Blender object."""

    def __init__(self, name, pivot=(0, 0, 0)):
        self.name = name
        self.pivot = Vector(pivot)
        self.verts = []
        self.faces = []
        self.mats = []
        self.weights = []
        self.matrix = Matrix.Identity(4)
        self.dust_height = 0.9  # dust settles up to this height; None: the same everywhere

    # ---- Basics ----

    def add(self, verts, faces, mats, weights=None, matrix=None):
        m = self.matrix @ matrix if matrix is not None else self.matrix
        start = len(self.verts)
        placed = [m @ Vector(v) for v in verts]
        self.verts.extend(placed)
        flip = self._inside_out(placed, faces)
        if not isinstance(mats, list):
            mats = [mats] * len(faces)
        for face, mat in zip(faces, mats):
            face = [start + i for i in face]
            self.faces.append(face[::-1] if flip else face)
            self.mats.append(mat)
        if not isinstance(weights, list):
            weights = [weights or {}] * len(verts)
        self.weights.extend(weights)

    @staticmethod
    def _inside_out(verts, faces):
        """Detects whether the faces of a shape point inwards (negative volume)."""
        center = sum(verts, Vector()) / len(verts)
        volume = size = 0.0
        for face in faces:
            for i in range(1, len(face) - 1):
                a, b, c = (verts[k] - center for k in (face[0], face[i], face[i + 1]))
                part = a.dot(b.cross(c))
                volume += part
                size += abs(part)
        return volume < -1e-3 * size

    def add_bmesh(self, bm, mat, worn_faces=(), weights=None, matrix=None):
        bm.verts.index_update()
        worn = set(worn_faces)
        worn_mat = mat.worn()
        self.add([v.co.copy() for v in bm.verts], [[v.index for v in f.verts] for f in bm.faces],
                 [worn_mat if f in worn else mat for f in bm.faces], weights, matrix)
        bm.free()

    # ---- Shapes ----

    def box(self, size, mat, loc=(0, 0, 0), r=(0, 0, 0), bevel=0.03, taper=(1, 1), shift=(0, 0), segments=2, weights=None):
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        for v in bm.verts:
            top = v.co.z > 0
            v.co.x = v.co.x * size[0] * (taper[0] if top else 1) + (shift[0] if top else 0)
            v.co.y = v.co.y * size[1] * (taper[1] if top else 1) + (shift[1] if top else 0)
            v.co.z *= size[2]
        worn = self._bevel(bm, bevel, segments)
        self.add_bmesh(bm, mat, worn, weights, at(*loc) @ rot(*r))

    @staticmethod
    def _bevel(bm, width, segments):
        if width <= 0:
            return []
        result = bmesh.ops.bevel(bm, geom=list(bm.edges), offset=width, segments=segments, profile=0.5,
                                 affect='EDGES', clamp_overlap=True)
        return [f for f in result['faces'] if f.is_valid]

    def prism(self, outline, width, mat, loc=(0, 0, 0), bevel=0.04, inset=0.0, segments=2, weights=None):
        """Side profile from (y, z) points, extruded along X; inset tapers towards the top."""
        low = min(p[1] for p in outline)
        high = max(p[1] for p in outline)
        bm = bmesh.new()
        sides = []
        for s in (-1, 1):
            sides.append([bm.verts.new((s * (width * 0.5 - inset * (z - low) / max(1e-6, high - low)), y, z)) for y, z in outline])
        bm.faces.new(sides[0])
        bm.faces.new(sides[1][::-1])
        n = len(outline)
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((sides[0][i], sides[1][i], sides[1][j], sides[0][j]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        worn = self._bevel(bm, bevel, segments)
        self.add_bmesh(bm, mat, worn, weights, at(*loc))

    def cyl(self, p0, p1, r0, mat, r1=None, seg=16, bevel=0.0, cap=True, weights=None, cap_mat=None):
        r1 = r0 if r1 is None else r1
        p0, p1 = Vector(p0), Vector(p1)
        axis, u, w = basis_from(p1 - p0)
        length = (p1 - p0).length
        rings = [(0.0, r0), (length, r1)]
        if bevel > 0:
            b = min(bevel, length * 0.45, max(r0, r1) * 0.9)
            rings = [(0.0, max(0.0, r0 - b)), (b, r0), (length - b, r1), (length, max(0.0, r1 - b))]
        verts, faces, mats = [], [], []
        for t, radius in rings:
            for i in range(seg):
                a = i / seg * math.tau
                verts.append(p0 + axis * t + (u * math.cos(a) + w * math.sin(a)) * radius)
        worn = mat.worn()
        for r in range(len(rings) - 1):
            for i in range(seg):
                j = (i + 1) % seg
                faces.append((r * seg + i, r * seg + j, (r + 1) * seg + j, (r + 1) * seg + i))
                mats.append(worn if bevel > 0 and r != 1 else mat)
        if cap:
            last = (len(rings) - 1) * seg
            faces.append(tuple(range(seg))[::-1])
            faces.append(tuple(range(last, last + seg)))
            mats += [cap_mat or mat] * 2
        self.add(verts, faces, mats, weights)

    def lathe(self, profile, mat, loc=(0, 0, 0), seg=24, axis=(0, 0, 1), arc=1.0, weights=None, squash=(1, 1)):
        """Solid of revolution from (radius, height[, material]) points."""
        axis, u, w = basis_from(axis)
        verts, faces, mats = [], [], []
        count = seg if arc >= 1.0 else seg + 1
        for point in profile:
            for i in range(count):
                a = i / seg * math.tau * arc
                verts.append(Vector(loc) + axis * point[1] + u * math.cos(a) * point[0] * squash[0] + w * math.sin(a) * point[0] * squash[1])
        for r in range(len(profile) - 1):
            ring_mat = profile[r][2] if len(profile[r]) > 2 else mat
            for i in range(seg):
                j = (i + 1) % count
                faces.append((r * count + i, r * count + j, (r + 1) * count + j, (r + 1) * count + i))
                mats.append(ring_mat)
        self.add(verts, faces, mats, weights)

    def sphere(self, center, radii, mat, seg=20, rings=12, weights=None, low=-90, high=90, r=(0, 0, 0)):
        if not isinstance(radii, (tuple, list)):
            radii = (radii,) * 3
        verts, faces = [], []
        for ring in range(rings + 1):
            lat = math.radians(low + (high - low) * ring / rings)
            for i in range(seg):
                lon = i / seg * math.tau
                verts.append((math.cos(lat) * math.cos(lon) * radii[0], math.cos(lat) * math.sin(lon) * radii[1], math.sin(lat) * radii[2]))
        for ring in range(rings):
            for i in range(seg):
                j = (i + 1) % seg
                quad = [ring * seg + i, ring * seg + j, (ring + 1) * seg + j, (ring + 1) * seg + i]
                if ring == 0 and low <= -90:
                    quad.pop(1)
                elif ring == rings - 1 and high >= 90:
                    quad.pop(2)
                faces.append(quad)
        self.add(verts, faces, mat, weights, at(*center) @ rot(*r))

    def tube(self, path, radii, mat, seg=10, weights=None, cap=True, squash=(1, 1), up=None, closed=False):
        """Tube along a path. radii, mat and weights may be given per ring."""
        path = [Vector(p) for p in path]
        n = len(path)
        if not isinstance(radii, (list, tuple)):
            radii = [radii] * n
        tangents = []
        for i in range(n):
            a = path[(i - 1) % n] if closed or i > 0 else path[i]
            b = path[(i + 1) % n] if closed or i < n - 1 else path[i]
            tangents.append((b - a).normalized())
        axis, u, _ = basis_from(tangents[0])
        if up is not None:
            u = (Vector(up) - axis * Vector(up).dot(axis)).normalized()
        verts, ring_weights = [], []
        for i in range(n):
            t = tangents[i]
            u = (u - t * u.dot(t)).normalized()
            w = t.cross(u)
            for k in range(seg):
                a = k / seg * math.tau
                verts.append(path[i] + (u * math.cos(a) * squash[0] + w * math.sin(a) * squash[1]) * radii[i])
                if isinstance(weights, list):
                    ring_weights.append(weights[i])
        faces, mats = [], []
        for i in range(n if closed else n - 1):
            nxt = (i + 1) % n
            for k in range(seg):
                j = (k + 1) % seg
                faces.append((i * seg + k, i * seg + j, nxt * seg + j, nxt * seg + k))
                mats.append(mat[i] if isinstance(mat, list) else mat)
        if cap and not closed:
            faces.append(tuple(range(seg))[::-1])
            faces.append(tuple(range((n - 1) * seg, n * seg)))
            mats += [mat[0], mat[-1]] if isinstance(mat, list) else [mat, mat]
        self.add(verts, faces, mats, ring_weights if isinstance(weights, list) else weights)

    def torus(self, center, axis, radius, thickness, mat, seg=24, sides=8, weights=None, squash=(1, 1)):
        _, u, w = basis_from(axis)
        path = [Vector(center) + u * math.cos(i / seg * math.tau) * radius * squash[0] + w * math.sin(i / seg * math.tau) * radius * squash[1]
                for i in range(seg)]
        self.tube(path, thickness, mat, seg=sides, weights=weights, closed=True)

    def text(self, string, size, depth, mat, loc, r=(90, 0, 0), weights=None):
        """Lettering as flat geometry."""
        curve = bpy.data.curves.new('Text', 'FONT')
        curve.body = string
        curve.size = size
        curve.extrude = depth
        curve.align_x = 'CENTER'
        curve.align_y = 'CENTER'
        curve.resolution_u = 2
        obj = bpy.data.objects.new('Text', curve)
        bpy.context.collection.objects.link(obj)
        bpy.context.view_layer.update()
        mesh = obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
        self.add([v.co.copy() for v in mesh.vertices], [list(p.vertices) for p in mesh.polygons], mat, weights, at(*loc) @ rot(*r))
        bpy.data.objects.remove(obj)
        bpy.data.curves.remove(curve)

    def bolts(self, points, normal, radius, mat, weights=None):
        normal = Vector(normal).normalized()
        for p in points:
            self.cyl(Vector(p) - normal * radius * 0.3, Vector(p) + normal * radius * 0.6, radius, mat, r1=radius * 0.8, seg=6, weights=weights)


# ---- Shading, objects and output ----

def ambient_occlusion(parts, reach, rays=28, strength=0.9, ground=True):
    """Simple per-vertex AO across all parts, so joints and undersides get darker."""
    verts, faces = [], []
    for part in parts:
        start = len(verts)
        verts += part.verts
        faces += [[start + i for i in f] for f in part.faces]
    if ground:
        start = len(verts)
        verts += [Vector((-60, -60, -0.02)), Vector((60, -60, -0.02)), Vector((60, 60, -0.02)), Vector((-60, 60, -0.02))]
        faces.append([start, start + 1, start + 2, start + 3])
    tree = BVHTree.FromPolygons(verts, faces)

    rng = random.Random(5)
    directions = []
    while len(directions) < rays:
        d = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1)))
        if 0.1 < d.length < 1:
            directions.append(d.normalized())

    for part in parts:
        normals = [Vector() for _ in part.verts]
        for f in part.faces:
            a, b, c = (part.verts[f[i]] for i in (0, 1, 2))
            n = (b - a).cross(c - a)
            for i in f:
                normals[i] += n
        part.ao = []
        for v, n in zip(part.verts, normals):
            if n.length < 1e-12:
                part.ao.append(1.0)
                continue
            n.normalize()
            origin = v + n * reach * 0.015
            blocked = total = 0.0
            for d in directions:
                facing = d.dot(n)
                if facing < 0:
                    d, facing = -d, -facing
                total += facing
                hit = tree.ray_cast(origin, d, reach)
                if hit[0] is not None:
                    blocked += facing * (1.0 - hit[3] / reach) ** 0.5
            part.ao.append(max(0.0, 1.0 - strength * blocked / total))


def to_object(part, parent=None, sharp_angle=38):
    mesh = bpy.data.meshes.new(part.name)
    mesh.from_pydata([v - part.pivot for v in part.verts], [], part.faces)
    ao = getattr(part, 'ao', None) or [1.0] * len(part.verts)

    colors = mesh.color_attributes.new('Col', 'FLOAT_COLOR', 'CORNER')
    layers = [mesh.uv_layers.new(name=n) for n in ('SM', 'GD', 'AT')]
    grime = []
    for v in part.verts:
        low = 0.75 if part.dust_height is None else max(0.0, 1.0 - max(0.0, v.z) / part.dust_height)
        grime.append(max(0.0, min(1.0, 0.22 + 0.72 * low + 0.3 * noise.noise(v * 3.1))))
    for polygon, mat in zip(mesh.polygons, part.mats):
        # A colour may also be a function of position (soft gradients)
        linear = None if callable(mat.color) else [srgb_to_linear(c) for c in mat.color]
        for loop in polygon.loop_indices:
            vertex = mesh.loops[loop].vertex_index
            if callable(mat.color):
                linear = [srgb_to_linear(c) for c in mat.color(part.verts[vertex])]
            colors.data[loop].color = (*linear, 1.0)
            layers[0].data[loop].uv = (mat.smooth, mat.metal)
            layers[1].data[loop].uv = (mat.glow, mat.dust * grime[vertex])
            layers[2].data[loop].uv = (ao[vertex], mat.team)
    mesh.shade_smooth()
    mesh.set_sharp_from_angle(angle=math.radians(sharp_angle))

    obj = bpy.data.objects.new(part.name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.location = part.pivot
    if parent is not None:
        obj.parent = parent
        obj.matrix_parent_inverse = parent.matrix_world.inverted()

    bones = sorted({b for w in part.weights for b in w})
    for bone in bones:
        group = obj.vertex_groups.new(name=bone)
        for i, w in enumerate(part.weights):
            if w.get(bone, 0) > 0.001:
                group.add([i], w[bone], 'REPLACE')
    return obj


def decimated(source, name, ratio):
    """Simplified copy for large distances; colours and weights are kept."""
    obj = source.copy()
    obj.data = source.data.copy()
    obj.name = obj.data.name = name
    obj.modifiers.clear()
    obj.parent = None
    bpy.context.collection.objects.link(obj)
    modifier = obj.modifiers.new('Vereinfachen', 'DECIMATE')
    modifier.ratio = ratio
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=modifier.name)
    print('FERNMODELL', name, len(obj.data.polygons), 'Flaechen')
    return obj


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = 30


def export_fbx(path, objects, animated=False):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={'MESH', 'ARMATURE', 'EMPTY'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
        use_mesh_modifiers=False, mesh_smooth_type='OFF', colors_type='LINEAR', use_triangles=True,
        add_leaf_bones=False, use_armature_deform_only=False,
        bake_anim=animated, bake_anim_use_all_actions=animated, bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.05)


def preview_material():
    """Replica of the Unity shader for preview images."""
    mat = bpy.data.materials.new('Vorschau')
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    bsdf = next(n for n in nodes if n.type == 'BSDF_PRINCIPLED')

    def uv(name):
        node = nodes.new('ShaderNodeUVMap')
        node.uv_map = name
        split = nodes.new('ShaderNodeSeparateXYZ')
        links.new(node.outputs[0], split.inputs[0])
        return split

    def mix(a, b, factor, mode='MIX'):
        node = nodes.new('ShaderNodeMix')
        node.data_type = 'RGBA'
        node.blend_type = mode
        color_in = [s for s in node.inputs if s.type == 'RGBA']
        if hasattr(factor, 'links'):
            links.new(factor, node.inputs[0])
        else:
            node.inputs[0].default_value = factor
        for socket, value in zip(color_in, (a, b)):
            if hasattr(value, 'links'):
                links.new(value, socket)
            else:
                socket.default_value = value
        return next(s for s in node.outputs if s.type == 'RGBA')

    color = nodes.new('ShaderNodeVertexColor')
    color.layer_name = 'Col'
    sm, gd, ao = uv('SM'), uv('GD'), uv('AT')
    base = mix(color.outputs[0], (0.008, 0.105, 0.68, 1), ao.outputs[1])
    gray = nodes.new('ShaderNodeCombineColor')
    for i in range(3):
        links.new(ao.outputs[0], gray.inputs[i])
    links.new(mix(base, gray.outputs[0], 1.0, 'MULTIPLY'), bsdf.inputs['Base Color'])
    rough = nodes.new('ShaderNodeMath')
    rough.operation = 'SUBTRACT'
    rough.inputs[0].default_value = 1.0
    links.new(sm.outputs[0], rough.inputs[1])
    links.new(rough.outputs[0], bsdf.inputs['Roughness'])
    links.new(sm.outputs[1], bsdf.inputs['Metallic'])
    links.new(base, bsdf.inputs['Emission Color'])
    links.new(gd.outputs[0], bsdf.inputs['Emission Strength'])
    return mat


def render_preview(path, target, distance, yaw=35, pitch=22, size=(900, 900), samples=24, lens=60):
    scene = bpy.context.scene
    if 'Boden' not in bpy.data.objects:
        mat = preview_material()
        for obj in list(bpy.data.objects):
            if obj.type == 'MESH':
                obj.data.materials.clear()
                obj.data.materials.append(mat)
        bpy.ops.mesh.primitive_plane_add(size=400, location=(0, 0, -0.01))
        ground = bpy.context.object
        ground.name = 'Boden'
        sand = bpy.data.materials.new('Sand')
        sand.use_nodes = True
        node = next(n for n in sand.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
        node.inputs['Base Color'].default_value = (0.42, 0.16, 0.07, 1)
        node.inputs['Roughness'].default_value = 0.95
        ground.data.materials.append(sand)
        sun = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN'))
        sun.data.energy = 4.2
        sun.data.angle = 0.02
        sun.data.color = (1, 0.88, 0.75)
        sun.rotation_euler = (math.radians(48), 0, math.radians(38))
        scene.collection.objects.link(sun)
        world = bpy.data.worlds.new('Himmel')
        world.use_nodes = True
        background = next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND')
        background.inputs[0].default_value = (0.72, 0.52, 0.42, 1)
        background.inputs[1].default_value = 0.6
        scene.world = world
        camera = bpy.data.objects.new('Kamera', bpy.data.cameras.new('Kamera'))
        scene.collection.objects.link(camera)
        scene.camera = camera
        scene.render.engine = 'CYCLES'
        scene.cycles.use_denoising = True
        scene.view_settings.view_transform = 'Standard'
    camera = bpy.data.objects['Kamera']
    camera.data.lens = lens
    y, p = math.radians(yaw), math.radians(pitch)
    offset = Vector((math.sin(y) * math.cos(p), -math.cos(y) * math.cos(p), math.sin(p))) * distance
    camera.location = Vector(target) + offset
    camera.rotation_euler = (-offset).to_track_quat('-Z', 'Y').to_euler()
    scene.cycles.samples = samples
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def render_icon(path, target, distance, yaw=32, pitch=24, size=(256, 208)):
    """Cut-out image for in-game buttons."""
    render_preview(path, target, distance, yaw, pitch, size, samples=1, lens=72)
    scene = bpy.context.scene
    bpy.data.objects['Boden'].hide_render = True
    scene.render.film_transparent = True
    scene.render.image_settings.color_mode = 'RGBA'
    scene.cycles.samples = 48
    bpy.ops.render.render(write_still=True)


def tilt(obj, pivot, degrees):
    """Tilts an object around the X axis for preview images."""
    bpy.context.view_layer.update()
    obj.matrix_world = at(*pivot) @ rot(x=degrees) @ at(*(-v for v in pivot)) @ obj.matrix_world


def triangle_count(parts):
    return sum(len(f) - 2 for p in parts for f in p.faces)
