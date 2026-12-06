# -*- coding: utf-8 -*-
"""
Gerador dos 11 Icones PNG Transparentes (256x256) de Produtos Vendaveis e Insumos
no Blender 4.5 (EEVEE Next + Principled BSDF Lo-Fi + Enquadramento Ortografico 83%).

Saidas em Assets/_Game/Resources/UI/Icons/:
  - icon_prod_flower_brisa.png
  - icon_prod_flower_nevoa.png
  - icon_prod_flower_ambar.png
  - icon_prod_brownie.png
  - icon_item_soil_bag.png
  - icon_item_zip_pouch.png
  - icon_item_fertilizer.png
  - icon_item_kitchen_base.png
  - icon_item_seed_brisa.png
  - icon_item_seed_nevoa.png
  - icon_item_seed_ambar.png

Previa de contato:
  - Tools/Blender/Previas/Icones_Produtos_Contato.png

Uso:
  blender -b --python Tools/Blender/gerar_icones_produtos_e_itens.py
"""

import json
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
OUT_ICONS_DIR = os.path.join(PROJECT_ROOT, "Assets", "_Game", "Resources", "UI", "Icons")
OUT_PREVIEWS_DIR = os.path.join(SCRIPT_DIR, "Previas")

os.makedirs(OUT_ICONS_DIR, exist_ok=True)
os.makedirs(OUT_PREVIEWS_DIR, exist_ok=True)


# =============================================================================
# MATERIAIS LO-FI
# =============================================================================
def srgb_to_linear(c):
    if c <= 0.04045:
        return c / 12.92
    return ((c + 0.055) / 1.055) ** 2.4


def hex_lin(hex_str):
    h = hex_str.lstrip("#")
    return (
        srgb_to_linear(int(h[0:2], 16) / 255.0),
        srgb_to_linear(int(h[2:4], 16) / 255.0),
        srgb_to_linear(int(h[4:6], 16) / 255.0),
        1.0,
    )


MAT_SPECS = {
    # Gerais / Embalagens / Neutros
    "Mat_WarmWood":       dict(color="#965D38", rough=0.52, metal=0.00),
    "Mat_DarkWood":       dict(color="#52321E", rough=0.58, metal=0.00),
    "Mat_SlateStone":     dict(color="#2D323E", rough=0.45, metal=0.08),
    "Mat_Brass":          dict(color="#E2AE4B", rough=0.25, metal=0.88),
    "Mat_DarkSteel":      dict(color="#282C38", rough=0.38, metal=0.72),
    "Mat_Parchment":      dict(color="#F2E7CF", rough=0.80, metal=0.00),
    "Mat_CreamLabel":     dict(color="#EFE4CA", rough=0.74, metal=0.00),
    "Mat_Cork":           dict(color="#BA8654", rough=0.85, metal=0.00),
    "Mat_Trichome":       dict(color="#F5FFE8", rough=0.14, metal=0.00, emit="#E4FFC8", emit_str=0.55, coat=0.85),

    # Brisa Verde (Bud + Pouch + Seed)
    "Mat_BudBrisaMain":   dict(color="#49A84B", rough=0.68, metal=0.00),
    "Mat_BudBrisaLight":  dict(color="#84DE62", rough=0.62, metal=0.00),
    "Mat_LeafBrisa":      dict(color="#2D7538", rough=0.64, metal=0.00),
    "Mat_PistilOrange":   dict(color="#F47928", rough=0.52, metal=0.00, emit="#D85814", emit_str=0.25),
    "Mat_PouchBrisa":     dict(color="#1F3B33", rough=0.34, metal=0.12, coat=0.55),
    "Mat_BadgeBrisa":     dict(color="#4FD46A", rough=0.36, metal=0.00, emit="#2DA848", emit_str=0.35),

    # Nevoa Roxa (Bud + Pouch + Seed)
    "Mat_BudNevoaMain":   dict(color="#7442B0", rough=0.66, metal=0.00),
    "Mat_BudNevoaLight":  dict(color="#B476FA", rough=0.60, metal=0.00),
    "Mat_LeafNevoa":      dict(color="#452B70", rough=0.64, metal=0.00),
    "Mat_PistilMagenta":  dict(color="#FF5EA4", rough=0.50, metal=0.00, emit="#DF3C84", emit_str=0.30),
    "Mat_PouchNevoa":     dict(color="#2A203D", rough=0.34, metal=0.12, coat=0.55),
    "Mat_BadgeNevoa":     dict(color="#A964F7", rough=0.36, metal=0.00, emit="#7D3FD1", emit_str=0.40),

    # Ambar Lo-Fi (Bud + Pouch + Seed)
    "Mat_BudAmbarMain":   dict(color="#BC7F26", rough=0.66, metal=0.00),
    "Mat_BudAmbarLight":  dict(color="#F2BC46", rough=0.58, metal=0.00),
    "Mat_LeafAmbar":      dict(color="#6D5824", rough=0.64, metal=0.00),
    "Mat_PistilRust":     dict(color="#DE4B24", rough=0.52, metal=0.00, emit="#B83214", emit_str=0.28),
    "Mat_PouchAmbar":     dict(color="#33271D", rough=0.34, metal=0.14, coat=0.55),
    "Mat_BadgeAmbar":     dict(color="#F5AC38", rough=0.36, metal=0.00, emit="#CF7F1A", emit_str=0.38),

    # Brownie
    "Mat_BrownieBody":    dict(color="#4C2618", rough=0.72, metal=0.00),
    "Mat_BrownieFudge":   dict(color="#6E3620", rough=0.28, metal=0.00, coat=0.72),
    "Mat_Walnut":         dict(color="#C98F4C", rough=0.62, metal=0.00),

    # Solo / Kraft Bag
    "Mat_KraftPaper":     dict(color="#B98758", rough=0.82, metal=0.00),
    "Mat_KraftDark":      dict(color="#8A5E38", rough=0.84, metal=0.00),
    "Mat_LeafGreen":      dict(color="#42964B", rough=0.58, metal=0.00),

    # Ziplock Pouch Vazio (superficie BLENDED suave sem ruido dithered!)
    "Mat_ZipPlastic":     dict(color="#C8E6F8", rough=0.10, metal=0.04, coat=0.95, alpha=0.52, blended=True),
    "Mat_ZipRim":         dict(color="#E6F4FC", rough=0.18, metal=0.06, coat=0.90),
    "Mat_ZipBar":         dict(color="#B4D4E8", rough=0.22, metal=0.10, coat=0.85),
    "Mat_ZipPinkLine":    dict(color="#F068A8", rough=0.28, metal=0.00, emit="#D84A8C", emit_str=0.35),
    "Mat_ZipCyanLine":    dict(color="#4ECDF5", rough=0.28, metal=0.00, emit="#2EAED8", emit_str=0.35),

    # Fertilizante
    "Mat_FertBottle":     dict(color="#2D6E48", rough=0.24, metal=0.05, coat=0.78),
    "Mat_FertCap":        dict(color="#EE872B", rough=0.32, metal=0.05, coat=0.45),

    # Base Cozinha (Manteiga + Cacau)
    "Mat_ButterGold":     dict(color="#F7CF4E", rough=0.36, metal=0.00, coat=0.35),
    "Mat_CocoaTin":       dict(color="#7A3E2A", rough=0.32, metal=0.18, coat=0.50),
    "Mat_CocoaPowder":    dict(color="#3A1D13", rough=0.92, metal=0.00),

    # Frascos de Semente (vidro BLENDED suave + nucleo brilhante interno + sementes nitidas!)
    "Mat_GlassVial":      dict(color="#CFEAFC", rough=0.06, metal=0.04, coat=1.00, alpha=0.18, blended=True),
    "Mat_SeedShell":      dict(color="#7A4C22", rough=0.40, metal=0.00),
    "Mat_SeedStripe":     dict(color="#2D190A", rough=0.48, metal=0.00),
    "Mat_VialGlowBrisa":  dict(color="#52EE7E", rough=0.18, metal=0.00, emit="#38D866", emit_str=1.85, alpha=0.52, blended=True),
    "Mat_VialGlowNevoa":  dict(color="#B668FF", rough=0.18, metal=0.00, emit="#9A48F5", emit_str=1.95, alpha=0.52, blended=True),
    "Mat_VialGlowAmbar":  dict(color="#FFB83A", rough=0.18, metal=0.00, emit="#F5961C", emit_str=1.95, alpha=0.52, blended=True),
    "Mat_CapBrisa":       dict(color="#3CB85E", rough=0.26, metal=0.28, coat=0.60),
    "Mat_CapNevoa":       dict(color="#8C42E2", rough=0.26, metal=0.28, coat=0.60),
    "Mat_CapAmbar":       dict(color="#E29024", rough=0.26, metal=0.28, coat=0.60),
}


def get_material(name):
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    spec = MAT_SPECS[name]
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    if spec.get("blended") and hasattr(mat, "surface_render_method"):
        mat.surface_render_method = "BLENDED"
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = hex_lin(spec["color"])
    bsdf.inputs["Roughness"].default_value = spec["rough"]
    bsdf.inputs["Metallic"].default_value = spec["metal"]
    if "coat" in spec and "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = spec["coat"]
    if "emit" in spec:
        bsdf.inputs["Emission Color"].default_value = hex_lin(spec["emit"])
        bsdf.inputs["Emission Strength"].default_value = spec.get("emit_str", 1.0)
    if "alpha" in spec:
        bsdf.inputs["Alpha"].default_value = spec["alpha"]
    return mat


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def set_smooth_mesh(mesh):
    n = len(mesh.polygons)
    if n > 0:
        mesh.polygons.foreach_set("use_smooth", [True] * n)


def bm_to_object(bm, name, mat_names, subsurf_levels=1, bevel_width=0.0, location=(0, 0, 0), rot_euler=None):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    set_smooth_mesh(mesh)
    for mn in mat_names:
        mesh.materials.append(get_material(mn))

    obj = bpy.data.objects.new(name, mesh)
    obj.location = Vector(location)
    if rot_euler is not None:
        obj.rotation_euler = Euler(rot_euler, "XYZ")
    bpy.context.scene.collection.objects.link(obj)

    if bevel_width > 0.0:
        bmod = obj.modifiers.new("Bevel", "BEVEL")
        bmod.width = bevel_width
        bmod.segments = 2
        bmod.limit_method = "ANGLE"
        bmod.angle_limit = math.radians(32.0)

    if subsurf_levels > 0:
        smod = obj.modifiers.new("Subsurf", "SUBSURF")
        smod.levels = subsurf_levels
        smod.render_levels = subsurf_levels
        smod.subdivision_type = "CATMULL_CLARK"

    deps = bpy.context.evaluated_depsgraph_get()
    ev = obj.evaluated_get(deps)
    baked = bpy.data.meshes.new_from_object(ev)
    set_smooth_mesh(baked)
    old = obj.data
    obj.modifiers.clear()
    obj.data = baked
    bpy.data.meshes.remove(old)
    return obj


def add_loft_rings(bm, rings_pts, mat_idx=0, cap_start=True, cap_end=True):
    ring_verts = [[bm.verts.new(Vector(p)) for p in ring] for ring in rings_pts]
    n_rings = len(ring_verts)
    n_seg = len(ring_verts[0])
    for i in range(n_rings - 1):
        r0, r1 = ring_verts[i], ring_verts[i + 1]
        for s in range(n_seg):
            sn = (s + 1) % n_seg
            try:
                f = bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
                f.material_index = mat_idx
            except ValueError:
                pass
    if cap_start:
        c0 = sum((v.co for v in ring_verts[0]), Vector()) / n_seg
        vc0 = bm.verts.new(c0)
        for s in range(n_seg):
            sn = (s + 1) % n_seg
            try:
                f = bm.faces.new((vc0, ring_verts[0][sn], ring_verts[0][s]))
                f.material_index = mat_idx
            except ValueError:
                pass
    if cap_end:
        c1 = sum((v.co for v in ring_verts[-1]), Vector()) / n_seg
        vc1 = bm.verts.new(c1)
        for s in range(n_seg):
            sn = (s + 1) % n_seg
            try:
                f = bm.faces.new((vc1, ring_verts[-1][s], ring_verts[-1][sn]))
                f.material_index = mat_idx
            except ValueError:
                pass


def add_curved_tube(bm, points, radii, mat_idx=0, segs=8, cap_start=True, cap_end=True):
    pts = [Vector(p) for p in points]
    if isinstance(radii, (int, float)):
        r_list = [(float(radii), float(radii))] * len(pts)
    else:
        r_list = [(float(r), float(r)) if isinstance(r, (int, float)) else (r[0], r[1]) for r in radii]

    tangents = []
    for i in range(len(pts)):
        if i == 0:
            t = (pts[1] - pts[0]).normalized()
        elif i == len(pts) - 1:
            t = (pts[-1] - pts[-2]).normalized()
        else:
            t = ((pts[i + 1] - pts[i]).normalized() + (pts[i] - pts[i - 1]).normalized()).normalized()
        tangents.append(t)

    ref = Vector((0.0, 0.0, 1.0))
    if abs(tangents[0].dot(ref)) > 0.92:
        ref = Vector((1.0, 0.0, 0.0))
    normal = tangents[0].cross(ref).normalized()
    binormal = tangents[0].cross(normal).normalized()

    rings = []
    for i, p in enumerate(pts):
        if i > 0:
            ra_v = tangents[i - 1].cross(tangents[i])
            if ra_v.length > 1e-6:
                ang = tangents[i - 1].angle(tangents[i])
                rm = Matrix.Rotation(ang, 3, ra_v.normalized())
                normal = (rm @ normal).normalized()
                binormal = tangents[i].cross(normal).normalized()
        ra, rb = r_list[i]
        ring = []
        for s in range(segs):
            a = 2.0 * math.pi * s / segs
            ring.append(p + normal * (ra * math.cos(a)) + binormal * (rb * math.sin(a)))
        rings.append(ring)
    add_loft_rings(bm, rings, mat_idx=mat_idx, cap_start=cap_start, cap_end=cap_end)


def add_beveled_box(bm, center, size, mat_idx=0, bevel=0.008, segs=2, rot_euler=None):
    sx, sy, sz = size
    res = bmesh.ops.create_cube(bm, size=1.0)
    verts = res["verts"]
    bmesh.ops.transform(bm, matrix=Matrix.Diagonal((sx, sy, sz, 1.0)), verts=verts)
    b_amt = min(bevel, min(sx, sy, sz) * 0.42)
    if b_amt > 0.0004:
        vset = set(verts)
        edges = [e for e in bm.edges if e.verts[0] in vset and e.verts[1] in vset]
        bev = bmesh.ops.bevel(bm, geom=edges, offset=b_amt, offset_type="OFFSET", segments=segs, profile=0.5, affect="EDGES", clamp_overlap=True)
        verts = list(vset | set(bev["verts"]))
    verts = [v for v in verts if v.is_valid]
    mat = Matrix.Translation(Vector(center))
    if rot_euler is not None:
        mat = mat @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=mat, verts=verts)
    vset = set(verts)
    for f in bm.faces:
        if all(v in vset for v in f.verts):
            f.material_index = mat_idx
    return verts


def add_beveled_cyl(bm, center, r_bot, r_top, height, mat_idx=0, segs=24, bevel=0.004, rot_euler=None):
    res = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r_bot, radius2=r_top, depth=height)
    verts = res["verts"]
    b_amt = min(bevel, min(r_bot, r_top, height * 0.42) * 0.42)
    if b_amt > 0.0003:
        vset = set(verts)
        edges = [e for e in bm.edges if e.verts[0] in vset and e.verts[1] in vset and abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-4]
        if edges:
            bev = bmesh.ops.bevel(bm, geom=edges, offset=b_amt, offset_type="OFFSET", segments=2, profile=0.5, affect="EDGES", clamp_overlap=True)
            verts = list(vset | set(bev["verts"]))
    verts = [v for v in verts if v.is_valid]
    mat = Matrix.Translation(Vector(center))
    if rot_euler is not None:
        mat = mat @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=mat, verts=verts)
    vset = set(verts)
    for f in bm.faces:
        if all(v in vset for v in f.verts):
            f.material_index = mat_idx
    return verts


def add_uv_sphere(bm, center, radii, mat_idx=0, u_segs=14, v_segs=10, rot_euler=None):
    res = bmesh.ops.create_uvsphere(bm, u_segments=u_segs, v_segments=v_segs, radius=1.0)
    verts = res["verts"]
    bmesh.ops.transform(bm, matrix=Matrix.Diagonal((radii[0], radii[1], radii[2], 1.0)), verts=verts)
    mat = Matrix.Translation(Vector(center))
    if rot_euler is not None:
        mat = mat @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=mat, verts=verts)
    vset = set(verts)
    for f in bm.faces:
        if all(v in vset for v in f.verts):
            f.material_index = mat_idx
    return verts


def add_leaf_blade(bm, base_pt, dir_vec, length, width, arch=0.025, mat_idx=0):
    d = Vector(dir_vec).normalized()
    up = Vector((0, 0, 1))
    side = d.cross(up)
    if side.length < 1e-4:
        side = Vector((1, 0, 0))
    side.normalize()
    up_loc = side.cross(d).normalized()
    p0 = Vector(base_pt)
    rings = []
    specs = [
        (0.00, 0.14, 0.00),
        (0.28, 0.52, arch * 0.55),
        (0.62, 0.42, arch),
        (0.88, 0.16, arch * 0.45),
        (1.00, 0.02, -arch * 0.15),
    ]
    for t, w_f, h_off in specs:
        c = p0 + d * (length * t) + up_loc * h_off
        w = width * w_f
        th = max(0.0025, w * 0.14)
        rings.append([
            c + side * w,
            c + up_loc * th,
            c - side * w,
            c - up_loc * th,
        ])
    add_loft_rings(bm, rings, mat_idx=mat_idx, cap_start=True, cap_end=True)


# =============================================================================
# MODELOS 3D DOS 11 ICONES
# =============================================================================
def build_flower_and_pouch(bud_main, bud_light, leaf_mat, pistil_mat, pouch_mat, badge_mat):
    objs = []

    # 1) Pouch estiloso atras (-X/+Y relativo a camera em azim=-38)
    bm = bmesh.new()
    # Bolsa gordinha embaixo, selada reta no topo
    pouch_prof = [
        (0.000, 0.105, 0.036),
        (0.035, 0.118, 0.046),
        (0.115, 0.116, 0.042),
        (0.205, 0.112, 0.026),
        (0.255, 0.110, 0.011),
        (0.295, 0.110, 0.008),
    ]
    rings = []
    for z, rx, ry in pouch_prof:
        ring = []
        for s in range(20):
            a = 2.0 * math.pi * s / 20
            # squircle suave
            ca, sa = math.cos(a), math.sin(a)
            px = rx * math.copysign(abs(ca) ** 0.72, ca)
            py = ry * math.copysign(abs(sa) ** 0.85, sa)
            ring.append((px, py, z))
        rings.append(ring)
    add_loft_rings(bm, rings, mat_idx=0, cap_start=True, cap_end=True)
    # Zip strip flush dentro da largura do pouch
    add_beveled_box(bm, (0.0, 0.0, 0.252), (0.194, 0.018, 0.012), mat_idx=1, bevel=0.003)
    # Etiqueta frontal colorida da cepa + aro dourado
    add_beveled_box(bm, (0.0, -0.042, 0.132), (0.118, 0.012, 0.086), mat_idx=2, bevel=0.004)
    add_beveled_box(bm, (0.0, -0.045, 0.168), (0.106, 0.008, 0.014), mat_idx=3, bevel=0.002)
    objs.append(bm_to_object(
        bm, "Pouch", [pouch_mat, "Mat_ZipBar", badge_mat, "Mat_Brass"],
        subsurf_levels=1, location=(-0.055, 0.055, 0.0), rot_euler=(0.04, -0.05, 0.18)
    ))

    # 2) Bud organico detalhado em primeiro plano (frente/direita)
    bm_bud = bmesh.new()
    # Caule
    add_curved_tube(
        bm_bud,
        [(0.0, 0.0, -0.010), (0.004, -0.004, 0.032), (0.008, -0.002, 0.072)],
        [0.014, 0.012, 0.009],
        mat_idx=2,
        segs=8,
    )
    # Folhinhas de acucar exuberantes na base e laterais
    for ang_deg, z_b, length, w in [(-145, 0.032, 0.105, 0.038), (-35, 0.038, 0.100, 0.036), (40, 0.046, 0.095, 0.034), (-95, 0.092, 0.082, 0.030), (15, 0.118, 0.074, 0.026)]:
        rad = math.radians(ang_deg)
        d = (math.cos(rad), math.sin(rad), 0.30)
        add_leaf_blade(bm_bud, (0.018 * math.cos(rad), 0.018 * math.sin(rad), z_b), d, length, w, arch=0.024, mat_idx=2)

    # Aglomerado organico de calices (formato cola piramidal fofa)
    calyx_layers = [
        (0.055, 0.042, 6, 0.034),
        (0.095, 0.040, 6, 0.033),
        (0.135, 0.034, 5, 0.030),
        (0.172, 0.025, 5, 0.026),
        (0.206, 0.014, 4, 0.022),
    ]
    for li, (zc, ring_r, count, rad_blob) in enumerate(calyx_layers):
        # Miolo central
        add_uv_sphere(bm_bud, (0.0, 0.0, zc), (rad_blob * 1.15, rad_blob * 1.15, rad_blob * 1.10), mat_idx=0, u_segs=10, v_segs=8)
        for k in range(count):
            a = 2.0 * math.pi * k / count + li * 0.55
            cx = ring_r * math.cos(a)
            cy = ring_r * math.sin(a)
            m_idx = 1 if ((k + li) % 2 == 0) else 0
            rx = rad_blob * (0.95 + 0.15 * math.sin(k * 2.1 + li))
            ry = rad_blob * (0.95 + 0.15 * math.cos(k * 1.7 + li))
            rz = rad_blob * 1.12
            add_uv_sphere(bm_bud, (cx, cy, zc), (rx, ry, rz), mat_idx=m_idx, u_segs=10, v_segs=8, rot_euler=(0.2 * math.sin(a), 0.2 * math.cos(a), a))
    # Topo da cola
    add_uv_sphere(bm_bud, (0.0, 0.0, 0.232), (0.024, 0.024, 0.030), mat_idx=1, u_segs=12, v_segs=10)

    # Pistilos enroladinhos vibrantes
    for pk in range(11):
        a = pk * 2.399
        zp = 0.065 + (pk / 10.0) * 0.155
        r0 = 0.048 * (1.0 - (zp - 0.06) / 0.24)
        p0 = Vector((r0 * math.cos(a), r0 * math.sin(a), zp))
        out = Vector((math.cos(a), math.sin(a), 0.45)).normalized()
        side = Vector((-math.sin(a), math.cos(a), 0.2)).normalized()
        pts = [
            p0,
            p0 + out * 0.018 + side * 0.008,
            p0 + out * 0.034 - side * 0.006 + Vector((0, 0, 0.012)),
            p0 + out * 0.042 + side * 0.010 + Vector((0, 0, 0.022)),
        ]
        add_curved_tube(bm_bud, pts, [0.0042, 0.0034, 0.0024, 0.0014], mat_idx=3, segs=6)

    # Tricomas brilhantes
    for tk in range(16):
        a = tk * 1.92 + 0.4
        zt = 0.070 + (tk / 15.0) * 0.160
        rt = 0.056 * (1.0 - (zt - 0.06) / 0.23)
        add_uv_sphere(bm_bud, (rt * math.cos(a), rt * math.sin(a), zt + 0.008), (0.0048, 0.0048, 0.0048), mat_idx=4, u_segs=6, v_segs=5)

    objs.append(bm_to_object(
        bm_bud, "Bud", [bud_main, bud_light, leaf_mat, pistil_mat, "Mat_Trichome"],
        subsurf_levels=1, location=(0.062, -0.055, 0.015), rot_euler=(-0.10, 0.14, -0.15)
    ))
    return objs


def build_brownie():
    bm = bmesh.new()
    # Tabua de madeira aconchegante + papel manteiga dobrado por baixo
    add_beveled_box(bm, (0.0, 0.0, 0.010), (0.295, 0.295, 0.020), mat_idx=0, bevel=0.007)
    add_beveled_box(bm, (0.0, 0.0, 0.023), (0.250, 0.250, 0.006), mat_idx=1, bevel=0.002, rot_euler=(0.0, 0.0, 0.10))

    # Corpo do brownie artesanal (camadas chanfradas ricas, zero subdivide_edges!)
    add_beveled_box(bm, (0.0, 0.0, 0.068), (0.184, 0.184, 0.086), mat_idx=2, bevel=0.010)
    # Textura artesanal macia na borda do topo
    for gx in (-0.046, 0.0, 0.046):
        for gy in (-0.046, 0.0, 0.046):
            add_uv_sphere(bm, (gx, gy, 0.111), (0.044, 0.044, 0.012), mat_idx=3, u_segs=10, v_segs=6)

    # Cobertura de fudge brilhante no topo
    add_beveled_box(bm, (0.0, 0.0, 0.112), (0.172, 0.172, 0.016), mat_idx=3, bevel=0.007)
    # Fios de calda cruzados no topo
    for off in (-0.044, 0.0, 0.044):
        add_curved_tube(
            bm,
            [(-0.072, off - 0.014, 0.123), (-0.020, off + 0.012, 0.125), (0.030, off - 0.010, 0.125), (0.072, off + 0.014, 0.123)],
            0.0055,
            mat_idx=3,
            segs=6,
        )

    # Pedacos de nozes douradas no topo e laterais
    walnuts = [
        (-0.042, -0.036, 0.124, (0.016, 0.012, 0.010)),
        ( 0.036,  0.032, 0.124, (0.018, 0.013, 0.011)),
        (-0.024,  0.044, 0.123, (0.014, 0.011, 0.009)),
        ( 0.046, -0.038, 0.124, (0.015, 0.012, 0.009)),
        ( 0.004, -0.090, 0.068, (0.012, 0.007, 0.011)),
        (-0.089, -0.024, 0.076, (0.007, 0.013, 0.011)),
    ]
    for wx, wy, wz, wr in walnuts:
        add_uv_sphere(bm, (wx, wy, wz), wr, mat_idx=4, u_segs=8, v_segs=6, rot_euler=(0.3, -0.2, wx * 8.0))

    # Folhinha verde fresca de toque alquimico no canto
    add_leaf_blade(bm, (0.032, -0.020, 0.126), (0.6, -0.7, 0.4), 0.044, 0.016, arch=0.009, mat_idx=5)
    add_leaf_blade(bm, (0.030, -0.022, 0.126), (0.9, 0.2, 0.45), 0.036, 0.013, arch=0.008, mat_idx=5)

    # Migalhas charmosas na tabua
    for cx, cy, cr in [(-0.105, -0.095, 0.009), (-0.082, -0.112, 0.006), (0.098, -0.096, 0.008), (0.112, -0.068, 0.005)]:
        add_uv_sphere(bm, (cx, cy, 0.028), (cr, cr * 0.85, cr * 0.75), mat_idx=2, u_segs=7, v_segs=5)

    return [bm_to_object(
        bm, "Brownie",
        ["Mat_WarmWood", "Mat_Parchment", "Mat_BrownieBody", "Mat_BrownieFudge", "Mat_Walnut", "Mat_BudBrisaLight"],
        subsurf_levels=1,
    )]


def build_soil_bag():
    bm = bmesh.new()
    # Saco kraft sanfonado gordinho embaixo e dobrado reto em cima
    prof = [
        (0.000, 0.098, 0.056, 0.000),
        (0.035, 0.114, 0.072, 0.010),
        (0.115, 0.116, 0.074, 0.014),
        (0.195, 0.108, 0.052, 0.008),
        (0.252, 0.104, 0.022, 0.002),
        (0.285, 0.104, 0.016, 0.000),
    ]
    rings = []
    for z, rx, ry, pinch in prof:
        ring = []
        for s in range(24):
            a = 2.0 * math.pi * s / 24
            ca, sa = math.cos(a), math.sin(a)
            # Entalhe suave da sanfona lateral
            gusset = 1.0 - (0.18 if (abs(ca) > 0.82 and z > 0.04 and z < 0.24) else 0.0)
            px = rx * math.copysign(abs(ca) ** 0.70, ca) * gusset
            py = ry * math.copysign(abs(sa) ** 0.82, sa)
            ring.append((px, py, z))
        rings.append(ring)
    add_loft_rings(bm, rings, mat_idx=0, cap_start=True, cap_end=True)

    # Dobra superior costurada
    add_beveled_box(bm, (0.0, 0.002, 0.284), (0.214, 0.038, 0.026), mat_idx=1, bevel=0.005)
    add_beveled_box(bm, (0.0, -0.018, 0.284), (0.204, 0.008, 0.012), mat_idx=2, bevel=0.002)

    # Faixa de rotulo creme + emblema folha verde marcante na frente (-Y)
    add_beveled_box(bm, (0.0, -0.070, 0.126), (0.148, 0.012, 0.110), mat_idx=2, bevel=0.004)
    add_curved_tube(bm, [(0.0, -0.077, 0.086), (0.0, -0.079, 0.136)], 0.0065, mat_idx=3, segs=6)
    add_leaf_blade(bm, (0.0, -0.078, 0.118), (0.65, -0.18, 0.72), 0.064, 0.030, arch=0.008, mat_idx=3)
    add_leaf_blade(bm, (0.0, -0.078, 0.106), (-0.75, -0.18, 0.62), 0.052, 0.025, arch=0.006, mat_idx=3)

    return [bm_to_object(
        bm, "SoilBag",
        ["Mat_KraftPaper", "Mat_KraftDark", "Mat_CreamLabel", "Mat_LeafGreen"],
        subsurf_levels=1,
    )]


def build_zip_pouch():
    bm = bmesh.new()
    # Corpo principal da bolsa plastica vazia (levemente estufada, com bordas seladas visiveis)
    prof = [
        (0.012, 0.096, 0.014),
        (0.055, 0.104, 0.032),
        (0.135, 0.104, 0.034),
        (0.205, 0.104, 0.020),
        (0.240, 0.104, 0.009),
    ]
    rings = []
    for z, rx, ry in prof:
        ring = []
        for s in range(24):
            a = 2.0 * math.pi * s / 24
            ca, sa = math.cos(a), math.sin(a)
            px = rx * math.copysign(abs(ca) ** 0.65, ca)
            py = ry * math.copysign(abs(sa) ** 0.85, sa)
            ring.append((px, py, z))
        rings.append(ring)
    add_loft_rings(bm, rings, mat_idx=0, cap_start=True, cap_end=True)

    # Moldura selada ao redor (laterais + base) para silhueta inconfundivel de ziplock
    add_beveled_box(bm, (-0.106, 0.0, 0.132), (0.014, 0.014, 0.248), mat_idx=1, bevel=0.003)
    add_beveled_box(bm, ( 0.106, 0.0, 0.132), (0.014, 0.014, 0.248), mat_idx=1, bevel=0.003)
    add_beveled_box(bm, ( 0.0,   0.0, 0.012), (0.220, 0.022, 0.018), mat_idx=1, bevel=0.004)
    # Cabeca superior (acima do zip)
    add_beveled_box(bm, (0.0, 0.0, 0.268), (0.224, 0.014, 0.032), mat_idx=1, bevel=0.003)
    # Ranhuras do fecho zip + linhas coloridas rosa e ciano!
    add_beveled_box(bm, (0.0, 0.0, 0.242), (0.224, 0.022, 0.016), mat_idx=2, bevel=0.003)
    add_beveled_box(bm, (0.0, -0.012, 0.236), (0.214, 0.006, 0.006), mat_idx=3, bevel=0.001)
    add_beveled_box(bm, (0.0, -0.012, 0.248), (0.214, 0.006, 0.006), mat_idx=4, bevel=0.001)

    return [bm_to_object(
        bm, "ZipPouch",
        ["Mat_ZipPlastic", "Mat_ZipRim", "Mat_ZipBar", "Mat_ZipPinkLine", "Mat_ZipCyanLine"],
        subsurf_levels=1,
    )]


def build_fertilizer():
    bm = bmesh.new()
    # Frasco ergonomico de fertilizante organico
    prof = [
        (0.000, 0.068, 0.048),
        (0.016, 0.076, 0.056),
        (0.145, 0.076, 0.056),
        (0.185, 0.064, 0.048),
        (0.218, 0.032, 0.032),
        (0.245, 0.030, 0.030),
    ]
    rings = []
    for z, rx, ry in prof:
        ring = []
        for s in range(24):
            a = 2.0 * math.pi * s / 24
            ca, sa = math.cos(a), math.sin(a)
            px = rx * math.copysign(abs(ca) ** 0.72, ca)
            py = ry * math.copysign(abs(sa) ** 0.78, sa)
            ring.append((px, py, z))
        rings.append(ring)
    add_loft_rings(bm, rings, mat_idx=0, cap_start=True, cap_end=True)

    # Colarinho escuro + tampa dosadora laranja com ranhuras
    add_beveled_cyl(bm, (0.0, 0.0, 0.242), 0.036, 0.036, 0.014, mat_idx=1, segs=20, bevel=0.002)
    add_beveled_cyl(bm, (0.0, 0.0, 0.275), 0.040, 0.037, 0.056, mat_idx=2, segs=20, bevel=0.005)
    # Ranhuras verticais na tampa
    for k in range(10):
        a = 2.0 * math.pi * k / 10
        add_beveled_box(bm, (0.040 * math.cos(a), 0.040 * math.sin(a), 0.275), (0.006, 0.006, 0.044), mat_idx=2, bevel=0.001, rot_euler=(0, 0, a))

    # Rotulo frontal creme + folha verde
    add_beveled_box(bm, (0.0, -0.054, 0.095), (0.106, 0.010, 0.102), mat_idx=3, bevel=0.003)
    add_uv_sphere(bm, (0.0, -0.059, 0.088), (0.020, 0.007, 0.024), mat_idx=4, u_segs=10, v_segs=8)
    add_leaf_blade(bm, (0.0, -0.060, 0.095), (0.65, -0.12, 0.75), 0.044, 0.018, arch=0.006, mat_idx=4)

    return [bm_to_object(
        bm, "FertilizerBottle",
        ["Mat_FertBottle", "Mat_DarkSteel", "Mat_FertCap", "Mat_CreamLabel", "Mat_LeafGreen"],
        subsurf_levels=1,
    )]


def build_kitchen_base():
    bm = bmesh.new()
    # Base de ardosia de cozinha
    add_beveled_box(bm, (0.0, 0.0, 0.012), (0.310, 0.230, 0.024), mat_idx=0, bevel=0.007)

    # 1) Pote/Lata de cacau artesanal (tras/direita)
    add_beveled_cyl(bm, (0.065, 0.028, 0.086), 0.068, 0.064, 0.128, mat_idx=1, segs=24, bevel=0.006)
    add_beveled_cyl(bm, (0.065, 0.028, 0.150), 0.068, 0.068, 0.014, mat_idx=2, segs=24, bevel=0.003)
    # Monte de cacau em po escuro por cima
    add_uv_sphere(bm, (0.065, 0.028, 0.152), (0.056, 0.056, 0.028), mat_idx=3, u_segs=14, v_segs=8)
    # Colher de latao enfiada no cacau
    add_curved_tube(bm, [(0.065, 0.028, 0.158), (0.105, -0.008, 0.205), (0.128, -0.028, 0.232)], 0.006, mat_idx=2, segs=8)

    # 2) Barra de manteiga dourada + papel aberto (frente/esquerda)
    add_beveled_box(bm, (-0.065, -0.036, 0.029), (0.145, 0.095, 0.010), mat_idx=4, bevel=0.003, rot_euler=(0, 0, -0.22))
    # Bloco principal de manteiga dourada
    add_beveled_box(bm, (-0.070, -0.038, 0.060), (0.120, 0.064, 0.054), mat_idx=5, bevel=0.008, rot_euler=(0, 0, -0.22))
    # Fatia cortada na ponta
    add_beveled_box(bm, (-0.004, -0.058, 0.056), (0.020, 0.062, 0.048), mat_idx=5, bevel=0.005, rot_euler=(0, 0.08, -0.35))
    # Rotulo creme no cacau
    add_beveled_box(bm, (0.065, -0.036, 0.084), (0.072, 0.010, 0.052), mat_idx=4, bevel=0.003)

    return [bm_to_object(
        bm, "KitchenBase",
        ["Mat_SlateStone", "Mat_CocoaTin", "Mat_Brass", "Mat_CocoaPowder", "Mat_Parchment", "Mat_ButterGold"],
        subsurf_levels=1,
    )]


def build_seed_vial(cap_mat, glow_mat):
    objs = []

    # 1) Vidro externo limpo (BLENDED suave sem dither)
    bm_glass = bmesh.new()
    glass_prof = [
        (0.000, 0.030, 0.030),
        (0.012, 0.046, 0.046),
        (0.165, 0.046, 0.046),
        (0.192, 0.031, 0.031),
        (0.222, 0.031, 0.031),
        (0.232, 0.038, 0.038),
        (0.240, 0.038, 0.038),
    ]
    rings = []
    for z, rx, ry in glass_prof:
        rings.append([(rx * math.cos(2 * math.pi * s / 24), ry * math.sin(2 * math.pi * s / 24), z) for s in range(24)])
    add_loft_rings(bm_glass, rings, mat_idx=0, cap_start=True, cap_end=True)
    objs.append(bm_to_object(bm_glass, "SeedVial_Glass", ["Mat_GlassVial"], subsurf_levels=1, rot_euler=(0.15, 0.42, 0.10)))

    # 2) Nucleo luminoso + rolha + tampa + 3 sementes nitidas!
    bm_in = bmesh.new()
    # Nucleo fino central luminoso (atras das sementes frontais para maxima leitura!)
    add_beveled_cyl(bm_in, (0.0, 0.004, 0.088), 0.026, 0.026, 0.128, mat_idx=0, segs=20, bevel=0.010)

    # Rolha de cortica + tampa metalica colorida + colarinho de latao
    add_beveled_cyl(bm_in, (0.0, 0.0, 0.234), 0.025, 0.028, 0.028, mat_idx=1, segs=18, bevel=0.004)
    add_beveled_cyl(bm_in, (0.0, 0.0, 0.220), 0.040, 0.040, 0.012, mat_idx=2, segs=20, bevel=0.002)
    add_beveled_cyl(bm_in, (0.0, 0.0, 0.260), 0.044, 0.042, 0.038, mat_idx=3, segs=22, bevel=0.006)

    # 3 Sementes de cannabis em formato gota bem nitidas na frente do nucleo luminoso!
    seeds = [
        (-0.015, -0.020, 0.056, (0.4, 0.3, 0.2)),
        ( 0.016, -0.022, 0.098, (-0.3, -0.5, 1.0)),
        (-0.006, -0.022, 0.140, (0.2, 0.6, -0.4)),
    ]
    for sx, sy, sz, srot in seeds:
        add_uv_sphere(bm_in, (sx, sy, sz), (0.015, 0.012, 0.021), mat_idx=4, u_segs=10, v_segs=8, rot_euler=srot)
        add_uv_sphere(bm_in, (sx, sy - 0.005, sz), (0.006, 0.008, 0.018), mat_idx=5, u_segs=8, v_segs=6, rot_euler=srot)

    objs.append(bm_to_object(
        bm_in, "SeedVial_Inner",
        [glow_mat, "Mat_Cork", "Mat_Brass", cap_mat, "Mat_SeedShell", "Mat_SeedStripe"],
        subsurf_levels=1,
        rot_euler=(0.15, 0.42, 0.10),
    ))
    return objs


# =============================================================================
# ESTUDIO + ENQUADRAMENTO + FOLHA DE CONTATO
# =============================================================================
def setup_studio(scene, width=256, height=256):
    scene.render.engine = "BLENDER_EEVEE_NEXT"
    scene.eevee.taa_render_samples = 32
    scene.render.resolution_x = width
    scene.render.resolution_y = height
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.color_depth = "8"

    vt_items = [i.identifier for i in scene.view_settings.bl_rna.properties["view_transform"].enum_items]
    scene.view_settings.view_transform = "AgX" if "AgX" in vt_items else "Filmic"
    scene.view_settings.exposure = 0.40

    world = bpy.data.worlds.new("LoFiIconWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = hex_lin("#262235")
    bg.inputs["Strength"].default_value = 0.85

    lights = [
        ("KeyWarm",  (1.0, 0.88, 0.72), 2.2),
        ("FillCool", (0.72, 0.84, 1.0), 2.8),
        ("RimPurple",(0.86, 0.56, 1.0), 2.0),
    ]
    for lname, lcol, lsize in lights:
        ld = bpy.data.lights.new(lname, type="AREA")
        ld.color = lcol
        ld.size = lsize
        lo = bpy.data.objects.new(lname, ld)
        scene.collection.objects.link(lo)

    cam_d = bpy.data.cameras.new("IconCam")
    cam_d.type = "ORTHO"
    cam_o = bpy.data.objects.new("IconCam", cam_d)
    scene.collection.objects.link(cam_o)
    scene.camera = cam_o
    return cam_o


def frame_and_light(cam_o, mesh_objs, azim_deg=-38.0, elev_deg=33.0, fill_fraction=0.83):
    deps = bpy.context.evaluated_depsgraph_get()
    world_pts = []
    min_co = Vector((1e9, 1e9, 1e9))
    max_co = Vector((-1e9, -1e9, -1e9))

    for obj in mesh_objs:
        ev = obj.evaluated_get(deps)
        mesh = ev.to_mesh()
        mw = obj.matrix_world
        for v in mesh.vertices:
            wp = mw @ v.co
            world_pts.append(wp)
            min_co.x = min(min_co.x, wp.x)
            min_co.y = min(min_co.y, wp.y)
            min_co.z = min(min_co.z, wp.z)
            max_co.x = max(max_co.x, wp.x)
            max_co.y = max(max_co.y, wp.y)
            max_co.z = max(max_co.z, wp.z)
        ev.to_mesh_clear()

    center = 0.5 * (min_co + max_co)
    dims = max_co - min_co
    sc = max(dims.length, 0.25)

    az = math.radians(azim_deg)
    el = math.radians(elev_deg)
    cam_dir = Vector((math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el))).normalized()

    cam_o.location = center + cam_dir * 6.0
    cam_o.rotation_euler = (-cam_dir).to_track_quat("-Z", "Y").to_euler()
    bpy.context.view_layer.update()

    inv_cam = cam_o.matrix_world.inverted()
    xs, ys = [], []
    for wp in world_pts:
        lp = inv_cam @ wp
        xs.append(lp.x)
        ys.append(lp.y)

    span_x = max(xs) - min(xs)
    span_y = max(ys) - min(ys)
    cx_cam = 0.5 * (min(xs) + max(xs))
    cy_cam = 0.5 * (min(ys) + max(ys))

    right_w = cam_o.matrix_world.to_3x3() @ Vector((1.0, 0.0, 0.0))
    up_w = cam_o.matrix_world.to_3x3() @ Vector((0.0, 1.0, 0.0))
    cam_o.location += right_w * cx_cam + up_w * cy_cam
    cam_o.data.ortho_scale = max(span_x, span_y, 0.05) / fill_fraction
    cam_o.data.clip_start = 0.05
    cam_o.data.clip_end = 50.0

    for obj in bpy.context.scene.objects:
        if obj.type == "LIGHT":
            if obj.name == "KeyWarm":
                obj.location = center + Vector((1.8, -2.4, 2.4)) * sc
                obj.data.energy = 260.0 * (sc ** 2)
                obj.data.size = 1.6 * sc
            elif obj.name == "FillCool":
                obj.location = center + Vector((-2.4, -1.8, 1.4)) * sc
                obj.data.energy = 140.0 * (sc ** 2)
                obj.data.size = 2.0 * sc
            elif obj.name == "RimPurple":
                obj.location = center + Vector((-1.2, 2.5, 2.1)) * sc
                obj.data.energy = 240.0 * (sc ** 2)
                obj.data.size = 1.5 * sc
            obj.rotation_euler = (center - obj.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.view_layer.update()


def save_grid(tiles, cols, rows, out_path, gap=10):
    th, tw, _ = tiles[0].shape
    out_w = cols * tw + (cols + 1) * gap
    out_h = rows * th + (rows + 1) * gap
    canvas = np.zeros((out_h, out_w, 4), dtype=np.float32)
    canvas[:, :, 0] = 0.055
    canvas[:, :, 1] = 0.048
    canvas[:, :, 2] = 0.082
    canvas[:, :, 3] = 1.0

    yy, xx = np.mgrid[0:th, 0:tw]
    chk = ((xx // 16) + (yy // 16)) % 2
    bg_tile = np.zeros((th, tw, 3), dtype=np.float32)
    bg_tile[:, :, 0] = np.where(chk == 0, 0.14, 0.20)
    bg_tile[:, :, 1] = np.where(chk == 0, 0.13, 0.18)
    bg_tile[:, :, 2] = np.where(chk == 0, 0.19, 0.26)

    for idx, tile in enumerate(tiles):
        r = idx // cols
        c = idx % cols
        y0 = out_h - (r + 1) * (th + gap)
        x0 = gap + c * (tw + gap)
        alpha = tile[:, :, 3:4]
        comp = tile[:, :, :3] * alpha + bg_tile * (1.0 - alpha)
        canvas[y0:y0 + th, x0:x0 + tw, :3] = comp
        canvas[y0:y0 + th, x0:x0 + tw, 3] = 1.0

    img = bpy.data.images.new("GridProducts", width=out_w, height=out_h, alpha=True)
    img.pixels.foreach_set(canvas.ravel())
    img.filepath_raw = out_path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def main():
    jobs = [
        ("icon_prod_flower_brisa.png", lambda: build_flower_and_pouch(
            "Mat_BudBrisaMain", "Mat_BudBrisaLight", "Mat_LeafBrisa", "Mat_PistilOrange", "Mat_PouchBrisa", "Mat_BadgeBrisa"
        )),
        ("icon_prod_flower_nevoa.png", lambda: build_flower_and_pouch(
            "Mat_BudNevoaMain", "Mat_BudNevoaLight", "Mat_LeafNevoa", "Mat_PistilMagenta", "Mat_PouchNevoa", "Mat_BadgeNevoa"
        )),
        ("icon_prod_flower_ambar.png", lambda: build_flower_and_pouch(
            "Mat_BudAmbarMain", "Mat_BudAmbarLight", "Mat_LeafAmbar", "Mat_PistilRust", "Mat_PouchAmbar", "Mat_BadgeAmbar"
        )),
        ("icon_prod_brownie.png", build_brownie),
        ("icon_item_soil_bag.png", build_soil_bag),
        ("icon_item_zip_pouch.png", build_zip_pouch),
        ("icon_item_fertilizer.png", build_fertilizer),
        ("icon_item_kitchen_base.png", build_kitchen_base),
        ("icon_item_seed_brisa.png", lambda: build_seed_vial("Mat_CapBrisa", "Mat_VialGlowBrisa")),
        ("icon_item_seed_nevoa.png", lambda: build_seed_vial("Mat_CapNevoa", "Mat_VialGlowNevoa")),
        ("icon_item_seed_ambar.png", lambda: build_seed_vial("Mat_CapAmbar", "Mat_VialGlowAmbar")),
    ]

    tiles = []
    report = []
    for filename, builder in jobs:
        clear_scene()
        meshes = builder()
        cam = setup_studio(bpy.context.scene, width=256, height=256)
        frame_and_light(cam, meshes, azim_deg=-38.0, elev_deg=33.0, fill_fraction=0.83)

        out_path = os.path.join(OUT_ICONS_DIR, filename)
        bpy.context.scene.render.filepath = out_path
        bpy.ops.render.render(write_still=True)

        img = bpy.data.images.load(out_path)
        w, h = img.size[0], img.size[1]
        arr = np.empty(w * h * 4, dtype=np.float32)
        img.pixels.foreach_get(arr)
        bpy.data.images.remove(img)
        rgba = arr.reshape((h, w, 4))
        tiles.append(rgba)

        alpha = rgba[:, :, 3]
        bmax = float(max(alpha[0, :].max(), alpha[-1, :].max(), alpha[:, 0].max(), alpha[:, -1].max()))
        ys_nz, xs_nz = np.where(alpha > 0.05)
        cov_w = float((xs_nz.max() - xs_nz.min() + 1) / w) if len(xs_nz) else 0.0
        cov_h = float((ys_nz.max() - ys_nz.min() + 1) / h) if len(ys_nz) else 0.0
        report.append({
            "icon": filename,
            "size": [w, h],
            "border_max_alpha": round(bmax, 4),
            "coverage_wh": [round(cov_w, 3), round(cov_h, 3)],
            "clipped": bmax > 0.05,
        })
        print(f"[PROD ICON] {filename} | cov=({cov_w:.2f}, {cov_h:.2f}) | border_a={bmax:.3f}")

    empty_tile = np.zeros((256, 256, 4), dtype=np.float32)
    while len(tiles) < 12:
        tiles.append(empty_tile)

    contact_path = os.path.join(OUT_PREVIEWS_DIR, "Icones_Produtos_Contato.png")
    save_grid(tiles, cols=4, rows=3, out_path=contact_path, gap=10)
    print(f"[OK] 11 icones 3D gerados e folha de contato salva em: {contact_path}")

    rep_path = os.path.join(OUT_PREVIEWS_DIR, "relatorio_icones_produtos.json")
    with open(rep_path, "w", encoding="utf-8") as f:
        json.dump({"contact_sheet": contact_path, "items": report}, f, indent=2, ensure_ascii=False)


if __name__ == "__main__":
    main()
