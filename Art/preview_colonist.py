import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import colonist_model as model
import marslib as lib

out = sys.argv[sys.argv.index('--') + 1]
lib.reset()
body = model.build_body()
lib.ambient_occlusion([body], 0.35)
lib.to_object(body)
drill, torch, crate = model.build_drill(), model.build_torch(), model.build_crate('Ice')
for i, part in enumerate((drill, torch, crate)):
    lib.ambient_occlusion([part], 0.2)
    obj = lib.to_object(part)
    obj.location.x += 1.0 + i * 0.55
    obj.location.y += 0.4
print('TRIANGLES body', lib.triangle_count([body]), 'drill', lib.triangle_count([drill]), 'torch', lib.triangle_count([torch]), 'crate', lib.triangle_count([crate]))
lib.render_preview(out + '/col_front.png', (0, 0, 0.92), 5.2, yaw=28, pitch=12, size=(800, 900), lens=85)
lib.render_preview(out + '/col_back.png', (0, 0, 0.92), 5.2, yaw=205, pitch=18, size=(800, 900), lens=85)
