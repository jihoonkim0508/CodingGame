# The approved 육각 거북봇 (육각 거북봇.blend, from rig_turtle.py) as the Reflector's game model, for Unity (ReflectorTurtleModel.Apply):
#
#   blender -b --factory-startup "육각 거북봇.blend" -P export_game.py -- <Unity Models/Monsters folder>
#
# Writes MonsterReflectTurtle.fbx (armature Reflector, skinned ReflectorTurtle and ReflectShield, the takes Walk, Curl, Curled,
# Uncurl at 60 fps) and MonsterReflectTurtle.json (the draft's height, walk speed and cycle in design units). The turtle's
# colours become cells of MonsterModels' palette (its REGIONS order; UVs on the cell centres, one material); the shield keeps
# its two materials (dome, spikes) as two sub-meshes.
import bpy, sys, os, re, json

OUT = os.path.abspath(sys.argv[sys.argv.index('--') + 1])
NAME = 'MonsterReflectTurtle'
HERE = os.path.dirname(bpy.data.filepath)
REGIONS = {(246, 246, 246): 0, (174, 174, 174): 1, (108, 108, 108): 2, (33, 33, 33): 3, (255, 150, 30): 5, (255, 236, 170): 6}
COLS = 4

turtle = bpy.data.objects['ReflectorTurtle']
me = turtle.data
cells = [REGIONS[tuple(int(c) for c in re.findall(r'\d+', m.name))] for m in me.materials]
uv = me.uv_layers.new(name='UV')
for poly in me.polygons:
    cell = cells[poly.material_index]
    c = ((cell % COLS + 0.5) / COLS, 1 - (cell // COLS + 0.5) / COLS)
    for li in poly.loop_indices: uv.data[li].uv = c
for poly in me.polygons: poly.material_index = 0
material = bpy.data.materials.new(NAME)
me.materials.clear(); me.materials.append(material)

arm = bpy.data.objects['Reflector']
# One NLA track per clip: the exporter writes each strip as its own take, named after it.
arm.animation_data.action = None
for name in ('Walk', 'Curl', 'Curled', 'Uncurl'):
    track = arm.animation_data.nla_tracks.new(); track.name = name
    strip = track.strips.new(name, 0, bpy.data.actions[name]); strip.name = name
    track.mute = False

for o in bpy.context.scene.objects: o.select_set(o.name in ('Reflector', 'ReflectorTurtle', 'ReflectShield'))
bpy.context.view_layer.objects.active = arm
os.makedirs(OUT, exist_ok=True)
bpy.context.scene.render.fps = 60
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, NAME + '.fbx'), use_selection=True, object_types={'ARMATURE', 'MESH'},
                         apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                         bake_space_transform=False, mesh_smooth_type='OFF', use_mesh_modifiers=False, add_leaf_bones=False,
                         primary_bone_axis='Y', secondary_bone_axis='X', armature_nodetype='NULL', use_armature_deform_only=False,
                         bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False,
                         bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.0, path_mode='STRIP')
info = json.load(open(os.path.join(HERE, '육각 거북봇.json'), encoding='utf-8'))
json.dump(dict(height=round(info['height'], 4), speed=info['speed'], cycle=info['cycle']),
          open(os.path.join(OUT, NAME + '.json'), 'w', encoding='utf-8'), indent=1)
print('[export]', NAME, len(me.polygons), 'faces', [t.name for t in arm.animation_data.nla_tracks])
