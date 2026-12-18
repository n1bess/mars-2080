"""Colonist skeleton and a small pose solver with inverse kinematics.

Poses are described as positions of hands, feet and pelvis. From these
come finished bone rotations, which land frame by frame as keyframes.
"""
import math

import bpy
from mathutils import Matrix, Vector

from colonist_model import J, side

PARENT = {'root': None, 'pelvis': 'root', 'spine': 'pelvis', 'chest': 'spine', 'head': 'chest', 'tool': 'root', 'bit': 'tool'}
for _n in 'LR':
    PARENT.update({f'upper.{_n}': 'chest', f'fore.{_n}': f'upper.{_n}', f'hand.{_n}': f'fore.{_n}',
                   f'thigh.{_n}': 'pelvis', f'shin.{_n}': f'thigh.{_n}', f'foot.{_n}': f'shin.{_n}'})
X = Vector((1, 0, 0))


def frame(head, direction, hinge):
    """Bone matrix: Y runs along the bone, X is the joint axis."""
    y = direction.normalized()
    x = (hinge - y * hinge.dot(y)).normalized()
    z = x.cross(y)
    m = Matrix((x, y, z)).transposed().to_4x4()
    m.translation = head
    return m


def rest_segments():
    s = {'root': (Vector((0, 0, 0)), Vector((0, 0, 0.2))), 'pelvis': (J['pelvis'], J['spine']), 'spine': (J['spine'], J['chest']),
         'chest': (J['chest'], J['neck']), 'head': (J['neck'], J['top']),
         'tool': (J['tool'], J['tool'] + Vector((0, 0, 0.2))), 'bit': (J['tool'] - Vector((0, 0, 0.29)), J['tool'] - Vector((0, 0, 0.1)))}
    for sign, n in ((1, 'L'), (-1, 'R')):
        for name, a, b in (('upper', 'shoulder', 'elbow'), ('fore', 'elbow', 'wrist'), ('hand', 'wrist', 'knuckle'),
                           ('thigh', 'hip', 'knee'), ('shin', 'knee', 'ankle'), ('foot', 'ankle', 'toe')):
            s[f'{name}.{n}'] = (side(J[a], sign), side(J[b], sign))
    return s


SEGMENTS = rest_segments()
REST = {b: frame(h, t - h, X) for b, (h, t) in SEGMENTS.items()}


def create_armature():
    data = bpy.data.armatures.new('Rig')
    rig = bpy.data.objects.new('Rig', data)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    rig.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    for name, (head, tail) in SEGMENTS.items():
        bone = data.edit_bones.new(name)
        bone.head, bone.tail = head, tail
        bone.align_roll(REST[name].col[2].to_3d())
    for name, parent in PARENT.items():
        if parent:
            data.edit_bones[name].parent = data.edit_bones[parent]
    bpy.ops.object.mode_set(mode='OBJECT')
    for name in SEGMENTS:
        difference = max(abs(a - b) for ra, rb in zip(data.bones[name].matrix_local, REST[name]) for a, b in zip(ra, rb))
        assert difference < 1e-3, f'Rest pose of {name} deviates: {difference}'
        rig.pose.bones[name].rotation_mode = 'QUATERNION'
    return rig


def bind(rig, obj):
    obj.parent = rig
    obj.modifiers.new('Rig', 'ARMATURE').object = rig


def euler(pitch=0, roll=0, yaw=0):
    """Degrees. pitch > 0 bends forward, roll > 0 tilts left, yaw > 0 turns left."""
    return (Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Rotation(math.radians(roll), 4, 'Y')
            @ Matrix.Rotation(math.radians(pitch), 4, 'X'))


def about(point, rotation):
    return Matrix.Translation(point) @ rotation @ Matrix.Translation(-point)


def two_bone(a, target, la, lb, pole):
    """Joint position between a and target; pole gives the direction in which it bends."""
    to = target - a
    distance = min(to.length, (la + lb) * 0.9985)
    direction = to.normalized()
    along = (la * la - lb * lb + distance * distance) / (2 * distance)
    height = math.sqrt(max(0.0, la * la - along * along))
    bend = pole - direction * pole.dot(direction)
    bend.normalize()
    joint = a + direction * along + bend * height
    return joint, a + direction * distance


class Pose:
    """All values in metres and degrees, relative to the rest pose."""

    def __init__(self):
        self.pelvis = Vector((0, 0, -0.018))
        self.pelvis_rot = (0, 0, 0)
        self.spine = (0, 0, 0)
        self.chest = (0, 0, 0)
        self.head = (0, 0, 0)
        self.foot = {n: Vector((0, 0, 0)) for n in 'LR'}
        self.foot_rot = {n: (0, 0, 0) for n in 'LR'}
        self.knee = {'L': Vector((0.12, -1, 0)), 'R': Vector((-0.12, -1, 0))}
        # Hands in absolute terms; hand_space 'chest' makes them follow the upper body
        self.hand = {'L': side(J['wrist'], 1), 'R': side(J['wrist'], -1)}
        self.hand_space = {'L': 'chest', 'R': 'chest'}
        self.elbow = {'L': Vector((0.45, 1, -0.2)), 'R': Vector((-0.45, 1, -0.2))}
        self.hand_dir = {'L': None, 'R': None}
        self.tool = Matrix.Identity(4)
        self.bit = 0.0

    def solve(self):
        d = {'root': Matrix.Identity(4)}
        d['pelvis'] = Matrix.Translation(self.pelvis) @ about(J['pelvis'], euler(*self.pelvis_rot))
        d['spine'] = d['pelvis'] @ about(J['spine'], euler(*self.spine))
        d['chest'] = d['spine'] @ about(J['chest'], euler(*self.chest))
        d['head'] = d['chest'] @ about(J['neck'], euler(*self.head))
        d['tool'] = self.tool
        d['bit'] = self.tool @ about(J['tool'], Matrix.Rotation(math.radians(self.bit), 4, 'Z'))
        m = {b: d[b] @ REST[b] for b in d}

        for sign, n in ((1, 'L'), (-1, 'R')):
            hip = d['pelvis'] @ side(J['hip'], sign)
            ankle = side(J['ankle'], sign) + self.foot[n]
            la, lb = (J['knee'] - J['hip']).length, (J['ankle'] - J['knee']).length
            knee, ankle = two_bone(hip, ankle, la, lb, self.knee[n])
            hinge = self.knee[n].cross(ankle - hip).normalized()
            m[f'thigh.{n}'] = frame(hip, knee - hip, hinge)
            m[f'shin.{n}'] = frame(knee, ankle - knee, hinge)
            foot = euler(*self.foot_rot[n]) @ REST[f'foot.{n}'].to_3x3().to_4x4()
            foot.translation = ankle
            m[f'foot.{n}'] = foot

            shoulder = d['chest'] @ side(J['shoulder'], sign)
            space = d[self.hand_space[n]] if self.hand_space[n] else Matrix.Identity(4)
            target = space @ Vector(self.hand[n])
            pole = d['chest'].to_3x3() @ self.elbow[n]
            la, lb = (J['elbow'] - J['shoulder']).length, (J['wrist'] - J['elbow']).length
            elbow, wrist = two_bone(shoulder, target, la, lb, pole)
            hinge = (wrist - shoulder).cross(pole).normalized()
            m[f'upper.{n}'] = frame(shoulder, elbow - shoulder, hinge)
            m[f'fore.{n}'] = frame(elbow, wrist - elbow, hinge)
            direction = self.hand_dir[n]
            direction = space.to_3x3() @ Vector(direction) if direction is not None else wrist - elbow
            m[f'hand.{n}'] = frame(wrist, direction, hinge)
        return m


def bake(rig, name, seconds, pose_at, fps=30):
    """Writes an animation; pose_at gets the progress from 0 to 1."""
    frames = round(seconds * fps)
    rig.animation_data_create()
    rig.animation_data.action = bpy.data.actions.new(name)
    rig.animation_data.action.use_fake_user = True
    last = {}
    for f in range(frames + 1):
        m = pose_at(f / frames).solve()
        for bone, parent in PARENT.items():
            rest_local = REST[parent].inverted() @ REST[bone] if parent else REST[bone]
            above = m[parent] if parent else Matrix.Identity(4)
            basis = (above @ rest_local).inverted() @ m[bone]
            location, rotation, _ = basis.decompose()
            if bone in last and last[bone].dot(rotation) < 0:
                rotation.negate()
            last[bone] = rotation
            pose_bone = rig.pose.bones[bone]
            pose_bone.location = location
            pose_bone.rotation_quaternion = rotation
            pose_bone.keyframe_insert('rotation_quaternion', frame=f)
            if bone in ('pelvis', 'tool', 'bit', 'root'):
                pose_bone.keyframe_insert('location', frame=f)
    return rig.animation_data.action
