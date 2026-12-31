# 3D 생성기로 만든 주인공 모델(GLB, 뼈대 없음)에 뼈대를 넣는다. Blender 에서 실행:
#   blender -b --factory-startup --python tools/rig_hero.py -- <in.glb> <out.glb> <joints.json> [stage]
# joints.json (public/assets/models/hero/joints.json, 단계별): 키 1 기준 비율. {"crotch":0.33,"hip":0.40,"knee":0.19,"ankle":0.05,"shoulderY":0.66,"shoulderX":0.12,
#   "elbow":[0.17,0.52],"wrist":[0.19,0.40],"hand":0.34,"neck":0.74,"headTop":1.0,"sit":false}
# 자동 무게(bone heat)가 실패하면 복셀로 다시 만든 대역 메시에서 무게를 계산해 원래 메시로 옮긴다.
# 웹(three.js)과 Unity 가 같은 결과 파일을 쓴다. 뼈 이름: hips spine chest neck head
#   upperArm_L lowerArm_L hand_L (R 도 같음) upperLeg_L lowerLeg_L foot_L
import bpy, json, sys
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1 :]
src, out, jpath = argv[0], argv[1], argv[2]
J = json.load(open(jpath, encoding="utf-8"))
if len(argv) > 3:
    J = J[argv[3]]

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
bpy.ops.object.select_all(action="DESELECT")
for o in meshes:
    o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
if len(meshes) > 1:
    bpy.ops.object.join()
body = bpy.context.view_layer.objects.active
bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
for o in list(bpy.context.scene.objects):
    if o.type != "MESH":
        bpy.data.objects.remove(o)

# 발바닥을 0, 키를 1 로 맞춘다 (Blender 는 Z 가 위, glTF 의 앞(+z)은 Blender 의 -Y)
vs = [body.matrix_world @ v.co for v in body.data.vertices]
zmin = min(v.z for v in vs)
zmax = max(v.z for v in vs)
cx = (min(v.x for v in vs) + max(v.x for v in vs)) / 2
cy = (min(v.y for v in vs) + max(v.y for v in vs)) / 2
H = zmax - zmin
flip = -1 if J.get("flip") else 1  # 뒤를 보고 나온 모델은 180도 돌린다
for v in body.data.vertices:
    v.co = Vector((flip * (v.co.x - cx) / H, flip * (v.co.y - cy) / H, (v.co.z - zmin) / H))
body.data.update()

# 메시 앞뒤 가운데 (뼈를 몸 두께 한가운데 두려고)
def mid_y(z0, z1, xmin=-1, xmax=1):
    ys = [v.co.y for v in body.data.vertices if z0 <= v.co.z <= z1 and xmin <= v.co.x <= xmax]
    return (min(ys) + max(ys)) / 2 if ys else 0.0

def P(x, z, y=None):
    return Vector((x, mid_y(z - 0.02, z + 0.02, x - 0.04, x + 0.04) if y is None else y, z))

arm = bpy.data.armatures.new("Armature")
rig = bpy.data.objects.new("Armature", arm)
bpy.context.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="EDIT")
eb = arm.edit_bones

def bone(name, head, tail, parent=None, connect=False):
    b = eb.new(name)
    b.head, b.tail = head, tail
    if parent:
        b.parent = eb[parent]
        b.use_connect = connect
    return b

hip, sh, nk = J["hip"], J["shoulderY"], J["neck"]
bone("hips", P(0, hip - 0.02), P(0, hip + 0.06))
bone("spine", P(0, hip + 0.06), P(0, (hip + sh) / 2 + 0.03), "hips", True)
bone("chest", P(0, (hip + sh) / 2 + 0.03), P(0, nk - 0.02), "spine", True)
bone("neck", P(0, nk - 0.02), P(0, nk + 0.04), "chest", True)
bone("head", P(0, nk + 0.04), P(0, J["headTop"]), "neck", True)
for side, s in (("L", 1), ("R", -1)):
    shx = J["shoulderX"] * s
    ex, ez = J["elbow"]
    wx, wz = J["wrist"]
    bone(f"shoulder_{side}", P(s * 0.03, sh - 0.01), P(shx, sh), "chest")
    bone(f"upperArm_{side}", P(shx, sh), P(ex * s, ez), f"shoulder_{side}", True)
    bone(f"lowerArm_{side}", P(ex * s, ez), P(wx * s, wz), f"upperArm_{side}", True)
    bone(f"hand_{side}", P(wx * s, wz), P(wx * s, J["hand"]), f"lowerArm_{side}", True)
    lx = J.get("legX", 0.06) * s
    if J.get("sit"):
        # 앉은 아기: 다리가 앞으로 뻗어 있다 (Blender -Y 가 앞)
        bone(f"upperLeg_{side}", P(lx, hip), Vector((lx * 1.4, -J["knee"], J["ankle"])), "hips")
        bone(f"lowerLeg_{side}", Vector((lx * 1.4, -J["knee"], J["ankle"])), Vector((lx * 1.6, -J["foot"], J["ankle"])), f"upperLeg_{side}", True)
    else:
        bone(f"upperLeg_{side}", P(lx, hip - 0.03), P(lx, J["knee"]), "hips")
        bone(f"lowerLeg_{side}", P(lx, J["knee"]), P(lx, J["ankle"]), f"upperLeg_{side}", True)
        bone(f"foot_{side}", P(lx, J["ankle"]), Vector((lx, mid_y(0, 0.04, lx - 0.05, lx + 0.05) - 0.06, 0.01)), f"lowerLeg_{side}", True)
bpy.ops.object.mode_set(mode="OBJECT")

def weighted(o):
    n = 0
    for v in o.data.vertices:
        if any(g.weight > 0.01 for g in v.groups):
            n += 1
    return n / max(1, len(o.data.vertices))

# 1차: 원래 메시에 바로 자동 무게
bpy.ops.object.select_all(action="DESELECT")
body.select_set(True)
rig.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.parent_set(type="ARMATURE_AUTO")
ratio = weighted(body)
print("auto weights ratio", round(ratio, 3))
if ratio < 0.97:
    # 2차: 구멍 없는 대역 메시(복셀)에서 무게를 계산해 옮긴다
    for g in list(body.vertex_groups):
        body.vertex_groups.remove(g)
    proxy = body.copy()
    proxy.data = body.data.copy()
    proxy.modifiers.clear()
    bpy.context.collection.objects.link(proxy)
    bpy.context.view_layer.objects.active = proxy
    m = proxy.modifiers.new("vox", "REMESH")
    m.mode = "VOXEL"
    m.voxel_size = 0.008
    bpy.ops.object.modifier_apply(modifier="vox")
    bpy.ops.object.select_all(action="DESELECT")
    proxy.select_set(True)
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    print("proxy weights ratio", round(weighted(proxy), 3))
    for g in proxy.vertex_groups:
        body.vertex_groups.new(name=g.name)
    bpy.context.view_layer.objects.active = body
    dt = body.modifiers.new("dt", "DATA_TRANSFER")
    dt.object = proxy
    dt.use_vert_data = True
    dt.data_types_verts = {"VGROUP_WEIGHTS"}
    dt.vert_mapping = "POLYINTERP_NEAREST"
    dt.layers_vgroup_select_src = "ALL"
    dt.layers_vgroup_select_dst = "NAME"
    bpy.ops.object.modifier_move_to_index(modifier="dt", index=0)
    bpy.ops.object.modifier_apply(modifier="dt")
    bpy.data.objects.remove(proxy)
    print("transferred ratio", round(weighted(body), 3))

# 한 정점에 뼈 4개까지, 합 1
bpy.context.view_layer.objects.active = body
bpy.ops.object.mode_set(mode="WEIGHT_PAINT")
bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
bpy.ops.object.mode_set(mode="OBJECT")

bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", use_selection=True, export_skins=True, export_animations=False, export_yup=True, export_apply=False, export_image_format="JPEG", export_jpeg_quality=88)
print("wrote", out)
