# Going Nuts - procedural low-poly flying squirrel (model + rig + 6 animations).
# Run headless:
#   blender.exe -b --factory-startup -P Tools/Blender/make_new_squirrel.py -- <out.fbx> [preview_dir]
#
# Conventions (Blender space): squirrel faces -Y, up is +Z, its left side is +X.
# Rest pose = glide pose (limbs spread) so the membranes are flat when bound.

import bpy, bmesh, math, sys, os
from mathutils import Vector, Matrix, Quaternion

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_FBX = argv[0] if argv else os.path.join(os.getcwd(), "NewSquirrel.fbx")
PREVIEW_DIR = argv[1] if len(argv) > 1 else None

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = 30

# ----------------------------------------------------------------------------- materials
def make_mat(name, rgb, rough=0.85):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*rgb, 1.0)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
        bsdf.inputs["Roughness"].default_value = rough
    return m

def srgb(h):
    h = h.lstrip("#")
    c = [int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    return tuple(((x + 0.055) / 1.055) ** 2.4 if x > 0.04045 else x / 12.92 for x in c)

MATS = [
    make_mat("SQ_Fur", srgb("C8915A")),
    make_mat("SQ_FurDark", srgb("8E5E36")),
    make_mat("SQ_Belly", srgb("F4E3C3")),
    make_mat("SQ_Pink", srgb("F2A5A8")),
    make_mat("SQ_Eye", srgb("1E1714"), 0.25),
    make_mat("SQ_EyeShine", srgb("FFFFFF"), 0.2),
]
FUR, DARK, BELLY, PINK, EYE, SHINE = range(6)

# ----------------------------------------------------------------------------- mesh builder
V, F, FM, W = [], [], [], []   # verts, faces, face material, vertex weights {bone: w}

def add_vert(p, weights):
    V.append(Vector(p))
    W.append(dict(weights))
    return len(V) - 1

def add_face(idx, mat):
    F.append(tuple(idx))
    FM.append(mat)

def frame(d, up_hint=Vector((0, 0, 1))):
    d = Vector(d).normalized()
    if abs(d.dot(up_hint)) > 0.95:
        up_hint = Vector((0, -1, 0))
    side = d.cross(up_hint).normalized()
    up = side.cross(d).normalized()
    return d, side, up

def ring(center, d, r_side, r_up, n, weights, phase=0.0, up_hint=Vector((0, 0, 1))):
    d, side, up = frame(d, up_hint)
    out = []
    for i in range(n):
        a = 2 * math.pi * i / n + phase
        p = Vector(center) + side * (math.cos(a) * r_side) + up * (math.sin(a) * r_up)
        out.append(add_vert(p, weights))
    return out

def face_normal(idx):
    pts = [V[i] for i in idx]
    n = (pts[1] - pts[0]).cross(pts[2] - pts[0])
    return n.normalized() if n.length > 1e-9 else Vector((0, 0, 1))

def loft(rings, mat_fn, cap0=None, cap1=None):
    """rings: list of vertex-index lists (same n). cap0/cap1: (point, weights) or None."""
    n = len(rings[0])
    for r in range(len(rings) - 1):
        a, b = rings[r], rings[r + 1]
        for i in range(n):
            j = (i + 1) % n
            quad = (a[i], a[j], b[j], b[i])
            add_face(quad, mat_fn(quad))
    if cap0:
        c = add_vert(*cap0)
        a = rings[0]
        for i in range(n):
            tri = (c, a[(i + 1) % n], a[i])
            add_face(tri, mat_fn(tri))
    if cap1:
        c = add_vert(*cap1)
        b = rings[-1]
        for i in range(n):
            tri = (c, b[i], b[(i + 1) % n])
            add_face(tri, mat_fn(tri))

def fix_winding_outward(start_face, center, mat_fn=None):
    """Flip faces so normals point away from center (for closed blobs); then (re)assign materials."""
    for k in range(start_face, len(F)):
        idx = F[k]
        c = sum((V[i] for i in idx), Vector()) / len(idx)
        if face_normal(idx).dot(c - Vector(center)) < 0:
            F[k] = tuple(reversed(idx))
        if mat_fn:
            FM[k] = mat_fn(F[k])

def sphere(center, radii, seg, rings_n, weights, mat, d=(0, -1, 0)):
    d, side, up = frame(d)
    start = len(F)
    rws = []
    for r in range(1, rings_n):
        t = math.pi * r / rings_n
        rr = math.sin(t)
        off = -math.cos(t)
        cen = Vector(center) + d * (off * radii[0])
        rws.append(ring(cen, d, rr * radii[1], rr * radii[2], seg, weights))
    loft(rws, lambda f: mat,
         cap0=(Vector(center) - d * radii[0], weights),
         cap1=(Vector(center) + d * radii[0], weights))
    fix_winding_outward(start, center)

def cone(base, tip, r, n, weights, mat):
    start = len(F)
    d = Vector(tip) - Vector(base)
    rw = ring(base, d, r, r * 0.8, n, weights)
    t = add_vert(tip, weights)
    for i in range(n):
        add_face((rw[i], rw[(i + 1) % n], t), mat)
    c = add_vert(base, weights)
    for i in range(n):
        add_face((rw[(i + 1) % n], rw[i], c), mat)
    fix_winding_outward(start, Vector(base) + d * 0.3)

def lerp(a, b, t):
    return Vector(a).lerp(Vector(b), t)

def blend(*pairs):
    out = {}
    for bone, w in pairs:
        if w > 0:
            out[bone] = out.get(bone, 0) + w
    return out

# ----------------------------------------------------------------------------- skeleton (rest = glide)
B = {}  # name -> (head, tail, parent, connected)
def bone(name, head, tail, parent=None, connected=False):
    B[name] = (Vector(head), Vector(tail), parent, connected)

bone("root", (0, 0, 0), (0, 0, 0.06))
bone("hips", (0, 0.10, 0.20), (0, 0.0, 0.21), "root")
bone("spine", (0, 0.0, 0.21), (0, -0.10, 0.22), "hips", True)
bone("chest", (0, -0.10, 0.22), (0, -0.18, 0.23), "spine", True)
bone("neck", (0, -0.18, 0.23), (0, -0.22, 0.26), "chest", True)
bone("head", (0, -0.22, 0.26), (0, -0.36, 0.28), "neck", True)
bone("tail1", (0, 0.11, 0.20), (0, 0.17, 0.215), "hips")
bone("tail2", (0, 0.17, 0.215), (0, 0.24, 0.23), "tail1", True)
bone("tail3", (0, 0.24, 0.23), (0, 0.31, 0.24), "tail2", True)
bone("tail4", (0, 0.31, 0.24), (0, 0.38, 0.245), "tail3", True)
for s, sx in (("L", 1), ("R", -1)):
    bone("upperarm." + s, (0.05 * sx, -0.15, 0.215), (0.13 * sx, -0.18, 0.212), "chest")
    bone("forearm." + s, (0.13 * sx, -0.18, 0.212), (0.21 * sx, -0.20, 0.21), "upperarm." + s, True)
    bone("hand." + s, (0.21 * sx, -0.20, 0.21), (0.25 * sx, -0.215, 0.21), "forearm." + s, True)
    bone("thigh." + s, (0.05 * sx, 0.06, 0.195), (0.12 * sx, 0.095, 0.19), "hips")
    bone("shin." + s, (0.12 * sx, 0.095, 0.19), (0.20 * sx, 0.125, 0.19), "thigh." + s, True)
    bone("foot." + s, (0.20 * sx, 0.125, 0.19), (0.25 * sx, 0.14, 0.19), "shin." + s, True)

ORDER = []
def _order(name):
    if name in ORDER:
        return
    p = B[name][2]
    if p:
        _order(p)
    ORDER.append(name)
for k in B:
    _order(k)

# ----------------------------------------------------------------------------- body
def body_mat(f):
    n = face_normal(f)
    return BELLY if n.z < -0.45 else FUR

def spine_w(y):
    # piecewise blend along the body (y: +rear, -front)
    keys = [(0.14, "hips"), (0.06, "hips"), (0.0, "spine"), (-0.09, "spine"), (-0.15, "chest"), (-0.19, "neck"), (-0.23, "neck")]
    if y >= keys[0][0]:
        return {"hips": 1}
    for (y0, b0), (y1, b1) in zip(keys, keys[1:]):
        if y1 <= y <= y0:
            t = (y0 - y) / (y0 - y1)
            return blend((b0, 1 - t), (b1, t))
    return {"neck": 1}

NB = 10
body_rings_def = [  # y, z, rx, rz
    (0.115, 0.20, 0.055, 0.05),
    (0.085, 0.20, 0.08, 0.072),
    (0.04, 0.205, 0.09, 0.08),
    (-0.01, 0.21, 0.088, 0.078),
    (-0.07, 0.215, 0.08, 0.072),
    (-0.13, 0.222, 0.068, 0.064),
    (-0.18, 0.235, 0.052, 0.054),
    (-0.215, 0.255, 0.045, 0.047),
]
rws = [ring((0, y, z), (0, -1, 0), rx, rz, NB, spine_w(y), phase=math.pi / NB) for y, z, rx, rz in body_rings_def]
start = len(F)
loft(rws, body_mat, cap0=((0, 0.135, 0.20), {"hips": 1}), cap1=((0, -0.225, 0.258), {"neck": 1}))
fix_winding_outward(start, (0, -0.04, 0.21), body_mat)

# ----------------------------------------------------------------------------- head
HW = {"head": 1}
def head_mat(f):
    n = face_normal(f)
    c = sum((V[i] for i in f), Vector()) / len(f)
    if n.z < -0.2 and c.y < -0.25:
        return BELLY   # cream chin/cheeks
    if n.y < -0.75 and c.z < 0.275:
        return BELLY   # cream muzzle
    return FUR

NH = 10
head_rings_def = [
    (-0.205, 0.29, 0.06, 0.055),
    (-0.235, 0.292, 0.092, 0.084),
    (-0.275, 0.292, 0.102, 0.09),
    (-0.315, 0.285, 0.092, 0.08),
    (-0.35, 0.272, 0.062, 0.058),
    (-0.375, 0.262, 0.032, 0.032),
]
rws = [ring((0, y, z), (0, -1, 0), rx, rz, NH, HW, phase=math.pi / NH) for y, z, rx, rz in head_rings_def]
start = len(F)
loft(rws, head_mat, cap0=((0, -0.19, 0.29), HW), cap1=((0, -0.386, 0.26), HW))
fix_winding_outward(start, (0, -0.28, 0.285), head_mat)

for sx in (1, -1):
    ec = Vector((0.058 * sx, -0.322, 0.302))
    sphere(ec, (0.032, 0.036, 0.038), 8, 5, HW, EYE, d=(0.55 * sx, -1, 0.1))
    sphere(ec + Vector((0.012 * sx, -0.03, 0.017)), (0.009, 0.009, 0.009), 6, 3, HW, SHINE)
    # ears: outer fur cone + pink inner
    base = Vector((0.052 * sx, -0.245, 0.355))
    tip = base + Vector((0.025 * sx, 0.01, 0.075))
    cone(base, tip, 0.03, 5, HW, FUR)
    cone(base + Vector((0.004 * sx, -0.012, 0.004)), tip + Vector((0, -0.012, -0.012)), 0.019, 5, HW, PINK)
    # cheeks
    sphere((0.05 * sx, -0.335, 0.255), (0.03, 0.035, 0.025), 6, 3, HW, BELLY)
sphere((0, -0.388, 0.268), (0.014, 0.016, 0.012), 6, 3, HW, PINK)  # nose

# ----------------------------------------------------------------------------- limbs
def limb(names, radii, n=6, paw=None):
    pts = [B[names[0]][0]] + [B[nm][1] for nm in names[:-1]]
    start = len(F)
    rws = []
    for k, p in enumerate(pts):
        if k == 0:
            w = {names[0]: 1}
        else:
            w = blend((names[k - 1], 0.5), (names[k], 0.5))
        dirv = (pts[min(k + 1, len(pts) - 1)] - pts[max(k - 1, 0)])
        rws.append(ring(p, dirv, radii[k], radii[k], n, w))
    loft(rws, lambda f: FUR, cap0=(pts[0] - (pts[1] - pts[0]).normalized() * 0.01, {names[0]: 1}))
    mid = sum(pts, Vector()) / len(pts)
    fix_winding_outward(start, mid)
    # paw
    h, t = B[names[-1]][0], B[names[-1]][1]
    c = h.lerp(t, 0.45)
    sphere(c, (paw[0], paw[1], paw[2]), 6, 4, {names[-1]: 1}, PINK, d=(t - h))

for s in ("L", "R"):
    limb(["upperarm." + s, "forearm." + s, "hand." + s], [0.03, 0.022, 0.016], paw=(0.028, 0.02, 0.012))
    limb(["thigh." + s, "shin." + s, "foot." + s], [0.042, 0.026, 0.018], paw=(0.036, 0.022, 0.013))

# ----------------------------------------------------------------------------- tail (bushy, flat)
tail_names = ["tail1", "tail2", "tail3", "tail4"]
tail_pts = [B["tail1"][0]] + [B[t][1] for t in tail_names]
tail_r = [(0.03, 0.028), (0.065, 0.036), (0.08, 0.042), (0.082, 0.042), (0.06, 0.036)]
start = len(F)
rws = []
for k, p in enumerate(tail_pts):
    if k == 0:
        w = {"tail1": 1}
    elif k == len(tail_pts) - 1:
        w = {"tail4": 1}
    else:
        w = blend((tail_names[k - 1], 0.5), (tail_names[k], 0.5))
    rws.append(ring(p, (0, 1, 0.08), tail_r[k][0], tail_r[k][1], 8, w, phase=math.pi / 8))
tip_start = len(F)
def tail_mat(f):
    c = sum((V[i] for i in f), Vector()) / len(f)
    return DARK if c.y > 0.33 else FUR
loft(rws, tail_mat, cap1=(tail_pts[-1] + Vector((0, 0.035, 0.004)), {"tail4": 1}))
fix_winding_outward(start, (0, 0.25, 0.23), tail_mat)

# ----------------------------------------------------------------------------- gliding membranes
ROWS = 5
for s, sx in (("L", 1), ("R", -1)):
    inner_a, inner_b = Vector((0.06 * sx, -0.13, 0.215)), Vector((0.065 * sx, 0.06, 0.2))
    outer_a = B["forearm." + s][1] + Vector((0, 0.005, 0))     # wrist
    outer_b = B["shin." + s][1] + Vector((0, -0.005, 0))       # ankle
    inner_w = [blend(("chest", 1 - t), ("spine", t)) if t < 0.5 else blend(("spine", 2 - 2 * t), ("hips", 2 * t - 1))
               for t in [r / (ROWS - 1) for r in range(ROWS)]]
    for k in range(ROWS):
        t = k / (ROWS - 1)
        inner_w[k] = spine_w(lerp(inner_a, inner_b, t).y)
    grid_top, grid_bot = [], []
    for k in range(ROWS):
        t = k / (ROWS - 1)
        pin = lerp(inner_a, inner_b, t)
        pout = lerp(outer_a, outer_b, t)
        pout.x -= sx * 0.035 * math.sin(math.pi * t)   # scalloped trailing edge
        wout = blend(("forearm." + s, 1 - t), ("shin." + s, t))
        cols_t, cols_b = [], []
        for c, ct in enumerate((0.0, 0.5, 1.0)):
            p = lerp(pin, pout, ct)
            p.z += 0.012 * math.sin(math.pi * ct)   # slight sail curve
            if c == 0:
                w = inner_w[k]
            elif c == 2:
                w = wout
            else:
                w = {}
                for b_, v_ in inner_w[k].items():
                    w[b_] = w.get(b_, 0) + 0.5 * v_
                for b_, v_ in wout.items():
                    w[b_] = w.get(b_, 0) + 0.5 * v_
            cols_t.append(add_vert(p + Vector((0, 0, 0.003)), w))
            cols_b.append(add_vert(p - Vector((0, 0, 0.003)), w))
        grid_top.append(cols_t)
        grid_bot.append(cols_b)
    for k in range(ROWS - 1):
        for c in range(2):
            q = [grid_top[k][c], grid_top[k][c + 1], grid_top[k + 1][c + 1], grid_top[k + 1][c]]
            if face_normal(q).z < 0:
                q.reverse()
            add_face(q, FUR)
            qb = [grid_bot[k][c], grid_bot[k][c + 1], grid_bot[k + 1][c + 1], grid_bot[k + 1][c]]
            if face_normal(qb).z > 0:
                qb.reverse()
            add_face(qb, BELLY)
    # close the outer edge
    for k in range(ROWS - 1):
        q = [grid_top[k][2], grid_top[k + 1][2], grid_bot[k + 1][2], grid_bot[k][2]]
        add_face(q, FUR)

# ----------------------------------------------------------------------------- create objects
mesh = bpy.data.meshes.new("NewSquirrelMesh")
mesh.from_pydata([tuple(v) for v in V], [], F)
mesh.update()
for m in MATS:
    mesh.materials.append(m)
for poly, mi in zip(mesh.polygons, FM):
    poly.material_index = mi
    poly.use_smooth = False
body_obj = bpy.data.objects.new("NewSquirrel_Body", mesh)
scene.collection.objects.link(body_obj)

arm_data = bpy.data.armatures.new("NewSquirrelArmature")
arm = bpy.data.objects.new("NewSquirrelRig", arm_data)
scene.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm
arm.select_set(True)
bpy.ops.object.mode_set(mode="EDIT")
for name in ORDER:
    h, t, p, con = B[name]
    eb = arm_data.edit_bones.new(name)
    eb.head, eb.tail = h, t
    eb.roll = 0.0
    if p:
        eb.parent = arm_data.edit_bones[p]
        eb.use_connect = con
bpy.ops.object.mode_set(mode="OBJECT")

for name in B:
    body_obj.vertex_groups.new(name=name)
for vi, w in enumerate(W):
    tot = sum(w.values()) or 1.0
    for bn, val in w.items():
        body_obj.vertex_groups[bn].add([vi], val / tot, "REPLACE")
body_obj.parent = arm
mod = body_obj.modifiers.new("Armature", "ARMATURE")
mod.object = arm

tri_count = sum(len(f) - 2 for f in F)
print("NEW_SQUIRREL_TRIS", tri_count, "VERTS", len(V))

# ----------------------------------------------------------------------------- pose solver
REST = {b.name: b.matrix_local.copy() for b in arm_data.bones}

def d(f, l, u):
    """direction in squirrel terms: forward, left, up -> Blender vector."""
    return Vector((l, -f, u)).normalized()

SIDE_KEYS = ["upperarm", "forearm", "hand", "thigh", "shin", "foot"]

def expand(spec):
    """spec values are (f,l,u) tuples; side-less limb keys get mirrored to L/R."""
    out = {}
    for k, v in spec.items():
        if k in SIDE_KEYS:
            out[k + ".L"] = d(*v)
            out[k + ".R"] = d(v[0], -v[1], v[2])
        elif k.startswith("_"):
            continue
        else:
            out[k] = d(*v)
    return out

def solve(spec, hips_loc):
    dirs = expand(spec)
    posed, basis = {}, {}
    for name in ORDER:
        parent = B[name][2]
        rest = REST[name]
        if parent:
            base = posed[parent] @ REST[parent].inverted() @ rest
        else:
            base = rest.copy()
        if name == "hips":
            base = Matrix.Translation(Vector(hips_loc)) @ base.to_3x3().to_4x4()
        new = base
        if name in dirs:
            cur_y = Vector(base.col[1][:3]).normalized()
            q = cur_y.rotation_difference(dirs[name])
            new = Matrix.Translation(base.translation) @ q.to_matrix().to_4x4() @ base.to_3x3().normalized().to_4x4()
        posed[name] = new
        basis[name] = base.inverted() @ new
    return posed, basis

CONTACT_ALL = ["hand.L", "hand.R", "foot.L", "foot.R"]
CONTACT_FEET = ["foot.L", "foot.R"]
PAW_PAD = 0.012

def tail_of(posed, name):
    h = posed[name].translation
    length = (B[name][1] - B[name][0]).length
    return h + Vector(posed[name].col[1][:3]).normalized() * length

def pose_frame(spec):
    hips = Vector(spec.get("_hips", (0, 0.10, 0.20)))
    posed, basis = solve(spec, hips)
    contact = spec.get("_ground")
    if contact:
        minz = min(min(tail_of(posed, c).z, posed[c].translation.z) for c in contact)
        hips.z += -minz + PAW_PAD + spec.get("_lift", 0.0)
        posed, basis = solve(spec, hips)
    wall = spec.get("_wall")
    if wall:
        # climbing: push the body so the front-most paw touches a vertical plane at y = plane_y
        contacts, plane_y = wall
        miny = min(min(tail_of(posed, c).y, posed[c].translation.y) for c in contacts)
        hips.y += plane_y - miny + PAW_PAD
        posed, basis = solve(spec, hips)
    return basis

def make_action(name, keys, loop=True):
    """keys: list of (frame, spec)."""
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    arm.animation_data_create()
    arm.animation_data.action = act
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
    prev = {}
    for fr, spec in keys:
        basis = pose_frame(spec)
        for pb in arm.pose.bones:
            m = basis[pb.name]
            q = m.to_quaternion()
            if pb.name in prev and prev[pb.name].dot(q) < 0:
                q.negate()
            prev[pb.name] = q.copy()
            pb.rotation_quaternion = q
            pb.location = m.translation if pb.name == "hips" else Vector()
            pb.scale = Vector((1, 1, 1))
            pb.keyframe_insert("rotation_quaternion", frame=fr, group=pb.name)
            pb.keyframe_insert("location", frame=fr, group=pb.name)
    act.frame_range = (keys[0][0], keys[-1][0])
    return act

def merged(base, **over):
    s = dict(base)
    s.update(over)
    return s

# ----------------------------------------------------------------------------- animations
TAIL_UP = dict(tail1=(-1, 0, 0.25), tail2=(-0.5, 0, 1), tail3=(0.15, 0, 1), tail4=(0.8, 0, 0.45))

IDLE = dict(TAIL_UP,
    _ground=CONTACT_FEET,
    hips=(0.35, 0, 1), spine=(0.12, 0, 1), chest=(0.0, 0, 1), neck=(0.45, 0, 1), head=(1, 0, 0.12),
    upperarm=(0.55, 0.3, -0.55), forearm=(0.7, -0.25, 0.35), hand=(0.6, -0.15, -0.5),
    thigh=(0.9, 0.35, -0.25), shin=(-0.45, 0.1, -1), foot=(1, 0.15, -0.08))
idle_keys = [
    (0, IDLE),
    (20, merged(IDLE, head=(1, 0.45, 0.1), chest=(0.06, 0, 1), tail4=(0.6, 0.3, 0.6))),
    (30, merged(IDLE, head=(1, 0.0, 0.25), chest=(0.02, 0, 1))),
    (45, merged(IDLE, head=(1, -0.45, 0.1), chest=(0.06, 0, 1), tail4=(0.6, -0.3, 0.6))),
    (60, IDLE),
]

RUN_BASE = dict(neck=(1, 0, 0.6), head=(1, 0, 0.05))
run_keys = [
    (0, dict(RUN_BASE, _ground=CONTACT_ALL, _lift=0.05,
             hips=(1, 0, 0.05), spine=(1, 0, 0.0), chest=(1, 0, -0.05),
             upperarm=(1, 0.1, -0.5), forearm=(1, 0.0, -0.4), hand=(1, 0, -0.3),
             thigh=(-0.6, 0.12, -0.7), shin=(-1, 0.05, -0.3), foot=(-1, 0, -0.2),
             tail1=(-1, 0, 0.3), tail2=(-1, 0, 0.45), tail3=(-0.8, 0, 0.6), tail4=(-0.6, 0, 0.6))),
    (3, dict(RUN_BASE, _ground=CONTACT_ALL,
             hips=(1, 0, -0.15), spine=(1, 0, 0.05), chest=(1, 0, 0.15),
             upperarm=(0.1, 0.1, -1), forearm=(-0.2, 0.0, -1), hand=(1, 0, -0.2),
             thigh=(0.3, 0.15, -0.8), shin=(-0.8, 0.05, -0.5), foot=(0.5, 0, -0.5),
             tail1=(-1, 0, 0.45), tail2=(-0.8, 0, 0.7), tail3=(-0.5, 0, 0.9), tail4=(-0.2, 0, 1))),
    (6, dict(RUN_BASE, _ground=CONTACT_ALL,
             hips=(1, 0, -0.35), spine=(1, 0, 0.1), chest=(1, 0, 0.35),
             upperarm=(-0.5, 0.1, -0.8), forearm=(-0.6, 0.0, -0.6), hand=(-0.3, 0, -0.5),
             thigh=(1, 0.2, -0.4), shin=(0.2, 0.1, -1), foot=(1, 0, -0.1),
             tail1=(-1, 0, 0.6), tail2=(-0.6, 0, 1), tail3=(-0.1, 0, 1), tail4=(0.3, 0, 1))),
    (9, dict(RUN_BASE, _ground=CONTACT_ALL, _lift=0.01,
             hips=(1, 0, -0.1), spine=(1, 0, 0.0), chest=(1, 0, 0.05),
             upperarm=(0.8, 0.1, -0.4), forearm=(0.4, 0.0, -0.6), hand=(1, 0, 0),
             thigh=(-0.2, 0.12, -1), shin=(-0.8, 0.05, -0.6), foot=(-0.5, 0, -0.8),
             tail1=(-1, 0, 0.4), tail2=(-0.8, 0, 0.6), tail3=(-0.6, 0, 0.8), tail4=(-0.4, 0, 0.8))),
]
run_keys.append((12, run_keys[0][1]))

jump_keys = [
    (0, dict(run_keys[2][1], _ground=CONTACT_ALL)),
    (4, dict(RUN_BASE, _hips=(0, 0.10, 0.22),
             hips=(1, 0, 0.6), spine=(1, 0, 0.55), chest=(1, 0, 0.5), head=(1, 0, 0.3),
             upperarm=(1, 0.15, 0.3), forearm=(1, 0.05, 0.2), hand=(1, 0, 0.1),
             thigh=(-0.6, 0.12, -1), shin=(-0.7, 0.05, -0.9), foot=(-0.5, 0, -1),
             tail1=(-1, 0, -0.4), tail2=(-1, 0, -0.3), tail3=(-1, 0, -0.1), tail4=(-1, 0, 0.1))),
    (9, dict(RUN_BASE, _hips=(0, 0.10, 0.22),
             hips=(1, 0, 0.2), spine=(1, 0, 0.15), chest=(1, 0, 0.1), head=(1, 0, 0.1),
             upperarm=(0.8, 0.35, -0.3), forearm=(0.6, 0.3, -0.2), hand=(1, 0.1, 0),
             thigh=(0.3, 0.4, -0.6), shin=(-0.5, 0.4, -0.5), foot=(0, 0.6, -0.4),
             tail1=(-1, 0, 0.1), tail2=(-1, 0, 0.2), tail3=(-1, 0, 0.3), tail4=(-1, 0, 0.3))),
]

GLIDE = dict(_hips=(0, 0.10, 0.20),
    hips=(1, 0, 0.05), spine=(1, 0, 0.08), chest=(1, 0, 0.1), neck=(1, 0, 0.6), head=(1, 0, 0.2),
    upperarm=(0.35, 1, 0.03), forearm=(0.25, 1, 0.0), hand=(0.35, 1, 0.0),
    thigh=(-0.4, 1, 0.0), shin=(-0.38, 1, 0.0), foot=(-0.3, 1, 0.0),
    tail1=(-1, 0, 0.05), tail2=(-1, 0, 0.03), tail3=(-1, 0, 0.0), tail4=(-1, 0, 0.02))
glide_keys = [
    (0, GLIDE),
    (15, merged(GLIDE, upperarm=(0.35, 1, 0.12), forearm=(0.25, 1, 0.1), thigh=(-0.4, 1, 0.1), shin=(-0.38, 1, 0.08),
                tail2=(-1, 0, -0.05), tail3=(-1, 0, -0.1), tail4=(-1, 0, -0.06), head=(1, 0, 0.3))),
    (30, GLIDE),
]

FALL_A = dict(_hips=(0, 0.10, 0.20),
    hips=(1, 0, -0.25), spine=(1, 0, -0.15), chest=(1, 0, 0.0), neck=(1, 0, 0.8), head=(1, 0, 0.5),
    **{"upperarm.L": (0.3, 0.7, 0.9), "forearm.L": (0.2, 0.5, 1), "hand.L": (0.3, 0.4, 1),
       "upperarm.R": (0.6, -0.6, -0.5), "forearm.R": (0.8, -0.4, -0.2), "hand.R": (1, -0.3, 0),
       "thigh.L": (-0.2, 0.8, -0.6), "shin.L": (-0.4, 0.8, -0.2), "foot.L": (-0.3, 0.8, 0),
       "thigh.R": (0.4, -0.6, 0.6), "shin.R": (0.2, -0.6, 0.9), "foot.R": (0.2, -0.5, 1)},
    tail1=(-1, 0.4, 0.5), tail2=(-0.8, 0.6, 0.7), tail3=(-0.5, 0.6, 0.9), tail4=(-0.2, 0.4, 1))
def mirror_spec(spec):
    out = {}
    for k, v in spec.items():
        if k.endswith(".L"):
            out[k[:-2] + ".R"] = (v[0], -v[1], v[2])
        elif k.endswith(".R"):
            out[k[:-2] + ".L"] = (v[0], -v[1], v[2])
        elif k.startswith("tail") or k in ("head",):
            out[k] = (v[0], -v[1], v[2]) if k.startswith("tail") else v
        else:
            out[k] = v
    return out
FALL_B = mirror_spec(FALL_A)
FALL_B["head"] = (1, 0.2, 0.4)
fall_keys = [(0, FALL_A), (8, FALL_B), (16, FALL_A)]

PERCH = dict(_ground=CONTACT_ALL,
    hips=(1, 0, 0.3), spine=(1, 0, -0.05), chest=(1, 0, -0.12), neck=(1, 0, 0.9), head=(1, 0, 0.0),
    upperarm=(0.1, -0.25, -1), forearm=(0.35, -0.2, -1), hand=(1, -0.25, -0.4),
    thigh=(0.9, 0.3, -0.45), shin=(-0.75, -0.25, -0.6), foot=(1, -0.15, -0.2),
    tail1=(-1, 0, 0.7), tail2=(-0.3, 0, 1), tail3=(0.5, 0, 1), tail4=(1, 0, 0.25))
perch_keys = [
    (0, PERCH),
    (25, merged(PERCH, head=(0.8, 0.5, -0.35), neck=(1, 0.1, 0.8), tail4=(1, 0.25, 0.4))),
    (35, merged(PERCH, head=(0.8, 0.5, -0.35), neck=(1, 0.1, 0.8), tail4=(1, -0.1, 0.5))),
    (60, PERCH),
]

# Climb: the run's bounding gait turned 90 degrees, so "forward" becomes "up" and the paws grip
# a vertical trunk in front of the squirrel (the player faces the trunk while climbing).
def to_climb(spec):
    out = {}
    for k, v in spec.items():
        if k.startswith("_") or k.startswith("tail"):
            continue
        f, l, u = v
        out[k] = (-u, l, f)
    return out

CLIMB_TAIL = [
    dict(tail1=(-0.35, 0, -1), tail2=(-0.6, 0.15, -1), tail3=(-0.9, 0.2, -0.6), tail4=(-1, 0.1, -0.2)),
    dict(tail1=(-0.35, 0, -1), tail2=(-0.6, -0.15, -1), tail3=(-0.9, -0.2, -0.6), tail4=(-1, -0.1, -0.2)),
]
climb_keys = []
for i, (fr, spec) in enumerate(run_keys[:4]):
    c = to_climb(spec)
    c.update(CLIMB_TAIL[i // 2])
    c["head"] = (0.2, 0, 1)
    c["neck"] = (-0.2, 0, 1)
    c["_hips"] = (0, 0.0, 0.16 + (0.04 if i in (0, 3) else 0.0))
    c["_wall"] = (CONTACT_ALL, -0.10)
    climb_keys.append((fr * 7 // 6 if fr else 0, c))
climb_keys = [(0, climb_keys[0][1]), (4, climb_keys[1][1]), (7, climb_keys[2][1]), (11, climb_keys[3][1]), (14, climb_keys[0][1])]

ACTIONS = [
    make_action("Idle", idle_keys),
    make_action("Run", run_keys),
    make_action("Jump", jump_keys, loop=False),
    make_action("Glide", glide_keys),
    make_action("Fall", fall_keys),
    make_action("Perch", perch_keys),
    make_action("Climb", climb_keys),
]
arm.animation_data.action = None
for pb in arm.pose.bones:
    pb.rotation_quaternion = Quaternion()
    pb.location = Vector()

# ----------------------------------------------------------------------------- previews (optional)
def render_previews(out_dir):
    os.makedirs(out_dir, exist_ok=True)
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "MATERIAL"
    scene.display.shading.show_shadows = False
    scene.render.resolution_x = 520
    scene.render.resolution_y = 400
    scene.render.film_transparent = False
    world = bpy.data.worlds.new("W")
    scene.world = world
    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = 50
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    views = {
        "front34": (Vector((1.0, -1.25, 0.75)), Vector((0, -0.05, 0.22))),
        "side": (Vector((1.6, -0.05, 0.3)), Vector((0, -0.02, 0.22))),
        "top": (Vector((0.0, 0.25, 1.7)), Vector((0, -0.0, 0.2))),
        "back": (Vector((0.6, 1.4, 0.6)), Vector((0, 0.0, 0.3))),
    }
    shots = [("Idle", 0, "front34"), ("Idle", 0, "side"), ("Run", 0, "side"), ("Run", 6, "side"),
             ("Jump", 4, "side"), ("Glide", 0, "top"), ("Glide", 0, "front34"), ("Fall", 0, "front34"),
             ("Perch", 0, "front34"), ("Perch", 0, "side"), ("Climb", 0, "side"), ("Climb", 7, "side"),
             ("Climb", 4, "front34"), ("Climb", 11, "back")]
    for act_name, fr, view in shots:
        arm.animation_data.action = bpy.data.actions[act_name]
        scene.frame_set(fr)
        loc, target = views[view]
        cam.location = loc
        dvec = target - loc
        cam.rotation_euler = dvec.to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(out_dir, f"{act_name}_{fr}_{view}.png")
        bpy.ops.render.render(write_still=True)
    arm.animation_data.action = None
    scene.frame_set(0)
    bpy.data.objects.remove(cam)

if PREVIEW_DIR:
    render_previews(PREVIEW_DIR)

# ----------------------------------------------------------------------------- export
os.makedirs(os.path.dirname(os.path.abspath(OUT_FBX)), exist_ok=True)
bpy.ops.object.select_all(action="DESELECT")
arm.select_set(True)
body_obj.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.export_scene.fbx(
    filepath=OUT_FBX,
    use_selection=True,
    object_types={"ARMATURE", "MESH"},
    apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_ALL",
    axis_forward="-Z",
    axis_up="Y",
    add_leaf_bones=False,
    use_armature_deform_only=False,
    bake_anim=True,
    bake_anim_use_all_bones=True,
    bake_anim_use_nla_strips=False,
    bake_anim_use_all_actions=True,
    bake_anim_force_startend_keying=True,
    bake_anim_simplify_factor=0.0,
    mesh_smooth_type="FACE",
)
blend_path = os.path.splitext(OUT_FBX)[0] + "_source.blend"
print("NEW_SQUIRREL_EXPORTED", OUT_FBX)
