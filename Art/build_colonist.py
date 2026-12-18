"""Builds the Colonist: blender --background --factory-startup --python build_colonist.py -- OUTPUT.fbx [PREVIEW]"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy

import colonist_model as model
import marslib as lib
import rig as rigging
from colonist_anims import ANIMATIONS
from soldier_anims import COLONIST_COMBAT
from soldier_model import build_pistol

ANIMATIONS = {**ANIMATIONS, **COLONIST_COMBAT}

arguments = sys.argv[sys.argv.index('--') + 1:]
lib.reset()
body = model.build_body()
lib.ambient_occlusion([body], 0.35, ground=False)
tools = [model.build_drill(), model.build_torch(), build_pistol()] + [model.build_crate(kind) for kind in ('Ice', 'Iron', 'Silicon')]
for tool in tools:
    lib.ambient_occlusion([tool], 0.2, ground=False)

rig = rigging.create_armature()
objects = {}
for part in [body] + tools:
    objects[part.name] = lib.to_object(part)
    rigging.bind(rig, objects[part.name])
# From afar a fraction of the faces is enough
objects['BodyFar'] = lib.decimated(objects['Body'], 'BodyFar', 0.12)
rigging.bind(rig, objects['BodyFar'])
for name, (seconds, function, _) in ANIMATIONS.items():
    rigging.bake(rig, name, seconds, function)
print('AKTIONEN', sorted(a.name for a in bpy.data.actions))

lib.export_fbx(arguments[0], [rig] + list(objects.values()), animated=True)
print('EXPORT', os.path.getsize(arguments[0]) // 1024, 'KB')

if len(arguments) > 1:
    objects['BodyFar'].hide_render = True
    shots = [('Idle', 0.3, None), ('Walk', 0.0, None), ('Walk', 0.3, None), ('Run', 0.1, None), ('Run', 0.45, None), ('Carry', 0.2, 'CrateIce'),
             ('Mine', 0.5, 'Drill'), ('Weld', 0.3, 'Torch'), ('Wave', 0.45, None), ('Stretch', 0.5, None), ('WipeVisor', 0.4, None), ('Tablet', 0.5, None), ('Hop', 0.5, None),
             ('PistolAim', 0.3, 'Pistol'), ('PistolFire', 0.2, 'Pistol'), ('Die', 0.5, None), ('Die', 1.0, None)]
    for i, (name, t, tool) in enumerate(shots):
        rig.animation_data.action = bpy.data.actions[name]
        bpy.context.scene.frame_set(round(ANIMATIONS[name][0] * 30 * t))
        for part in tools:
            objects[part.name].hide_render = part.name != tool
        lib.render_preview(f'{arguments[1]}/anim_{i:02d}_{name}.png', (0, -0.05, 0.95), 5.6, yaw=50, pitch=12, size=(360, 420), samples=8, lens=80)
    for part in tools:
        objects[part.name].hide_render = True
    rig.animation_data.action = bpy.data.actions['Idle']
    bpy.context.scene.frame_set(5)
    if len(arguments) > 2:
        lib.render_icon(arguments[2] + '/Colonist.png', (0, 0, 1.02), 6.3, yaw=28, pitch=8)
