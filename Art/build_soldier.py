"""Builds a soldier: blender --background --factory-startup --python build_soldier.py -- KIND OUTPUT.fbx [PREVIEW [ICONS]]

KIND is Rifleman or RocketTrooper.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy

import marslib as lib
import rig as rigging
import soldier_model as model
from soldier_anims import SOLDIER_ANIMATIONS

arguments = sys.argv[sys.argv.index('--') + 1:]
kind = arguments[0]
lib.reset()
body = model.build_body(kind)
lib.ambient_occlusion([body], 0.35, ground=False)
weapon = {'Rifleman': model.build_rifle, 'RocketTrooper': model.build_launcher, 'Sniper': model.build_long_rifle}[kind]()
lib.ambient_occlusion([weapon], 0.2, ground=False)
upgrades = model.build_upgrades()
lib.ambient_occlusion(upgrades, 0.2, ground=False)

rig = rigging.create_armature()
objects = {}
for part in [body, weapon] + upgrades:
    objects[part.name] = lib.to_object(part)
    rigging.bind(rig, objects[part.name])
objects['BodyFar'] = lib.decimated(objects['Body'], 'BodyFar', 0.12)
rigging.bind(rig, objects['BodyFar'])
animations = SOLDIER_ANIMATIONS[kind]
for name, (seconds, function, _) in animations.items():
    rigging.bake(rig, name, seconds, function)
print('AKTIONEN', sorted(a.name for a in bpy.data.actions))
print('TRIANGLES', lib.triangle_count([body, weapon]))

lib.export_fbx(arguments[1], [rig] + list(objects.values()), animated=True)
print('EXPORT', os.path.getsize(arguments[1]) // 1024, 'KB')

if len(arguments) > 2:
    objects['BodyFar'].hide_render = True
    for part in upgrades:
        objects[part.name].hide_render = True
    shots = [('Idle', 0.1, 50), ('Walk', 0.3, 50), ('Run', 0.2, 60), ('Aim', 0.3, 50), ('Aim', 0.3, -40), ('Fire', 0.25, 80),
             ('Die', 0.3, 80), ('Die', 0.55, 80), ('Die', 1.0, 80)]
    for i, (name, t, yaw) in enumerate(shots):
        rig.animation_data.action = bpy.data.actions[name]
        bpy.context.scene.frame_set(round(animations[name][0] * 30 * t))
        lib.render_preview(f'{arguments[2]}/{kind}_{i:02d}_{name}.png', (0, -0.1, 0.85), 5.8, yaw=yaw, pitch=12, size=(360, 420), samples=8, lens=80)
    rig.animation_data.action = bpy.data.actions['Idle']
    bpy.context.scene.frame_set(5)
    if len(arguments) > 3:
        lib.render_icon(f'{arguments[3]}/{kind}.png', (0, 0, 1.02), 6.3, yaw=28, pitch=8)
