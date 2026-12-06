# -*- coding: utf-8 -*-
"""
Remodelagem COMPLETA do Avatar Alquimista V3 (Nivel Estudio Indie - bmesh + Subsurf 2)
+ Gerador dos 13 Icones PNG Transparentes (256x256) dos Moveis do Porao Lo-Fi.

Uso:
  blender -b --python Tools/Blender/remodelar_avatar_e_icones.py -- [--only avatar|icons|all]
"""

import json
import math
import os
import sys
import tempfile

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector

# =============================================================================
# CAMINHOS DO PROJETO
# =============================================================================
SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
OUT_MODELS_DIR = os.path.join(PROJECT_ROOT, "Assets", "_Game", "Resources", "Art", "Models")
OUT_ICONS_DIR = os.path.join(PROJECT_ROOT, "Assets", "_Game", "Resources", "UI", "Icons")
OUT_PREVIEWS_DIR = os.path.join(SCRIPT_DIR, "Previas")

os.makedirs(OUT_MODELS_DIR, exist_ok=True)
os.makedirs(OUT_ICONS_DIR, exist_ok=True)
os.makedirs(OUT_PREVIEWS_DIR, exist_ok=True)

ICON_MAPPING = [
    ("VasoBarro_LoFi.fbx", "icon_pot_clay.png"),
    ("LuminariaUV_4Hastes.fbx", "icon_grow_lamp_uv.png"),
    ("VaralCura_LoFi.fbx", "icon_curing_rack.png"),
    ("InfusorTerpenos_LoFi.fbx", "icon_terpene_infuser.png"),
    ("BancadaEmbalagem_LoFi.fbx", "icon_packing_bench.png"),
    ("FiltroCarvao_LoFi.fbx", "icon_carbon_filter.png"),
    ("RadioLoFi_LoFi.fbx", "icon_lofi_radio.png"),
    ("Geladeira_LoFi.fbx", "icon_fridge.png"),
    ("Cama_LoFi.fbx", "icon_bed.png"),
    ("Sofa_LoFi.fbx", "icon_sofa.png"),
    ("TvRetro_LoFi.fbx", "icon_tv_stand.png"),
    ("EstanteArmazenamento_LoFi.fbx", "icon_storage_shelf.png"),
    ("CozinhaComestiveis_LoFi.fbx", "icon_edibles_kitchen.png"),
]


# =============================================================================
# CORES E MATERIAIS LO-FI ESTILIZADOS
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


AVATAR_MATERIALS = {
    # Roupas principais (ClothHoodie e Beanie sao trocados por cor nos Operadores!)
    "Mat_ClothHoodie":       dict(color="#433A63", rough=0.84, metal=0.00),
    "Mat_TrimMustard":       dict(color="#DCA03C", rough=0.78, metal=0.00),
    "Mat_HoodInner":         dict(color="#CFC0A6", rough=0.88, metal=0.00),
    "Mat_BeanieTerracotta":  dict(color="#D15638", rough=0.86, metal=0.00),
    # Avental e acessorios alquimicos
    "Mat_LeatherApron":      dict(color="#914F2A", rough=0.56, metal=0.00),
    "Mat_LeatherDark":       dict(color="#542B16", rough=0.50, metal=0.00),
    "Mat_Brass":             dict(color="#DDA94B", rough=0.26, metal=0.88),
    "Mat_NotebookCover":     dict(color="#3A5944", rough=0.72, metal=0.00),
    "Mat_NotebookPaper":     dict(color="#EFE6D2", rough=0.82, metal=0.00),
    "Mat_VialCyan":          dict(color="#3EE0D8", rough=0.14, metal=0.05, emit="#1EA8A2", emit_str=0.65, coat=0.75),
    "Mat_VialEmerald":       dict(color="#4AE07A", rough=0.14, metal=0.05, emit="#1EA64A", emit_str=0.65, coat=0.75),
    "Mat_Cork":              dict(color="#B88757", rough=0.86, metal=0.00),
    # Fone Lo-Fi over-ear
    "Mat_Headphones":        dict(color="#262431", rough=0.36, metal=0.22),
    "Mat_HeadphonePad":      dict(color="#191720", rough=0.70, metal=0.00),
    "Mat_HeadphoneGlow":     dict(color="#FFB042", rough=0.20, metal=0.00, emit="#FF9624", emit_str=1.80),
    # Pele, rosto e cabelo
    "Mat_SkinWarm":          dict(color="#EBBC99", rough=0.56, metal=0.00),
    "Mat_MouthLine":         dict(color="#9A5448", rough=0.55, metal=0.00),
    "Mat_HairDark":          dict(color="#2D1D16", rough=0.54, metal=0.00),
    "Mat_EyeSclera":         dict(color="#F6F3ED", rough=0.18, metal=0.00),
    "Mat_EyeIris":           dict(color="#472B1C", rough=0.12, metal=0.00, coat=0.85),
    "Mat_EyePupil":          dict(color="#0F0C14", rough=0.08, metal=0.00, coat=0.90),
    "Mat_EyeHighlight":      dict(color="#FFFFFF", rough=0.05, metal=0.00, emit="#FFFFFF", emit_str=0.90),
    # Calca e Tenis urbanos estilizados
    "Mat_ClothPants":        dict(color="#2B3144", rough=0.85, metal=0.00),
    "Mat_ClothPantsCuff":    dict(color="#47506B", rough=0.84, metal=0.00),
    "Mat_SockCream":         dict(color="#E2D9C8", rough=0.86, metal=0.00),
    "Mat_SneakerSole":       dict(color="#EEEAE2", rough=0.66, metal=0.00),
    "Mat_SneakerMain":       dict(color="#A84232", rough=0.62, metal=0.00),
    "Mat_SneakerAccent":     dict(color="#DED0BA", rough=0.68, metal=0.00),
    "Mat_SneakerLace":       dict(color="#F5F2EC", rough=0.76, metal=0.00),
}


def get_material(name):
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    spec = AVATAR_MATERIALS[name]
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = hex_lin(spec["color"])
    bsdf.inputs["Roughness"].default_value = spec["rough"]
    bsdf.inputs["Metallic"].default_value = spec["metal"]
    if "coat" in spec and "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = spec["coat"]
    if "emit" in spec:
        bsdf.inputs["Emission Color"].default_value = hex_lin(spec["emit"])
        bsdf.inputs["Emission Strength"].default_value = spec.get("emit_str", 1.0)
    return mat


# =============================================================================
# UTILITARIOS DE MODELAGEM ORGANICA (BMESH + SUBSURF 2)
# =============================================================================
def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def set_smooth_mesh(mesh):
    n_polys = len(mesh.polygons)
    if n_polys > 0:
        mesh.polygons.foreach_set("use_smooth", [True] * n_polys)


def bm_to_subsurf_object(bm, name, mat_names, subsurf_levels=2, bevel_width=0.0, location=(0, 0, 0)):
    """Converte bmesh em objeto, aplica Subdivision Surface real (Catmull-Clark) e retorna objeto pronto."""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    set_smooth_mesh(mesh)

    for mn in mat_names:
        mesh.materials.append(get_material(mn))

    obj = bpy.data.objects.new(name, mesh)
    obj.location = Vector(location)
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
    eval_obj = obj.evaluated_get(deps)
    baked_mesh = bpy.data.meshes.new_from_object(eval_obj)
    set_smooth_mesh(baked_mesh)

    old_mesh = obj.data
    obj.modifiers.clear()
    obj.data = baked_mesh
    bpy.data.meshes.remove(old_mesh)
    return obj


def join_parts_at_pivot(part_objs, final_name, pivot_world):
    """Une todas as sub-pecas em um unico objeto final com pivo exato em pivot_world."""
    bpy.ops.object.select_all(action="DESELECT")
    for o in part_objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = part_objs[0]
    if len(part_objs) > 1:
        bpy.ops.object.join()
    final_obj = bpy.context.view_layer.objects.active
    final_obj.name = final_name
    final_obj.data.name = final_name + "_Mesh"
    final_obj.location = Vector(pivot_world)
    final_obj.rotation_euler = (0.0, 0.0, 0.0)
    final_obj.scale = (1.0, 1.0, 1.0)
    set_smooth_mesh(final_obj.data)
    return final_obj


def add_loft_rings(bm, rings_pts, mat_idx=0, cap_start=True, cap_end=True, closed_v=False):
    """Cria malha quad limpa a partir de aneis de pontos [(x,y,z), ...]."""
    ring_verts = []
    for ring in rings_pts:
        rv = [bm.verts.new(Vector(p)) for p in ring]
        ring_verts.append(rv)

    n_rings = len(ring_verts)
    n_seg = len(ring_verts[0])
    pair_count = n_rings if closed_v else n_rings - 1

    for i in range(pair_count):
        r0 = ring_verts[i]
        r1 = ring_verts[(i + 1) % n_rings]
        for s in range(n_seg):
            sn = (s + 1) % n_seg
            try:
                f = bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
                f.material_index = mat_idx
            except ValueError:
                pass

    if not closed_v and cap_start:
        c0 = sum((v.co for v in ring_verts[0]), Vector()) / n_seg
        vc0 = bm.verts.new(c0)
        for s in range(n_seg):
            sn = (s + 1) % n_seg
            try:
                f = bm.faces.new((vc0, ring_verts[0][sn], ring_verts[0][s]))
                f.material_index = mat_idx
            except ValueError:
                pass

    if not closed_v and cap_end:
        c1 = sum((v.co for v in ring_verts[-1]), Vector()) / n_seg
        vc1 = bm.verts.new(c1)
        for s in range(n_seg):
            sn = (s + 1) % n_seg
            try:
                f = bm.faces.new((vc1, ring_verts[-1][s], ring_verts[-1][sn]))
                f.material_index = mat_idx
            except ValueError:
                pass

    return ring_verts


def add_curved_tube(bm, points, radii, mat_idx=0, segs=10, cap_start=True, cap_end=True, flatten_vec=None):
    """Cria tubo organico com raio variavel (float, tupla (ra,rb) ou lista por ponto) ao longo de curva 3D."""
    pts = [Vector(p) for p in points]
    if isinstance(radii, (int, float)):
        r_list = [(float(radii), float(radii))] * len(pts)
    elif isinstance(radii, tuple) and len(radii) == 2 and isinstance(radii[0], (int, float)):
        r_list = [(float(radii[0]), float(radii[1]))] * len(pts)
    else:
        r_list = [(r[0], r[1]) if isinstance(r, (tuple, list)) else (float(r), float(r)) for r in radii]

    tangents = []
    for i in range(len(pts)):
        if i == 0:
            t = (pts[1] - pts[0]).normalized()
        elif i == len(pts) - 1:
            t = (pts[-1] - pts[-2]).normalized()
        else:
            t = (pts[i + 1] - pts[i]).normalized() + (pts[i] - pts[i - 1]).normalized()
            t = t.normalized() if t.length > 1e-6 else (pts[i + 1] - pts[i]).normalized()
        tangents.append(t)

    ref = Vector(flatten_vec) if flatten_vec is not None else Vector((0.0, 0.0, 1.0))
    if abs(tangents[0].dot(ref)) > 0.92:
        ref = Vector((1.0, 0.0, 0.0))
    normal = tangents[0].cross(ref).normalized()
    binormal = tangents[0].cross(normal).normalized()

    rings = []
    for i, p in enumerate(pts):
        if i > 0:
            rot_axis = tangents[i - 1].cross(tangents[i])
            if rot_axis.length > 1e-6:
                ang = tangents[i - 1].angle(tangents[i])
                rot_m = Matrix.Rotation(ang, 3, rot_axis.normalized())
                normal = (rot_m @ normal).normalized()
                binormal = tangents[i].cross(normal).normalized()
        ra, rb = r_list[i]
        ring = []
        for s in range(segs):
            ang = 2.0 * math.pi * s / segs
            offset = normal * (ra * math.cos(ang)) + binormal * (rb * math.sin(ang))
            ring.append(p + offset)
        rings.append(ring)

    return add_loft_rings(bm, rings, mat_idx=mat_idx, cap_start=cap_start, cap_end=cap_end)


def add_sculpted_strand(bm, spine_pts, width_profile, thick_profile, mat_idx=0, outward_hint=None):
    """Cria uma mecha de cabelo estilizada (secao em gota/diamante suave) perfeita para Subsurf 2!"""
    pts = [Vector(p) for p in spine_pts]
    n = len(pts)
    tangents = []
    for i in range(n):
        if i == 0:
            t = (pts[1] - pts[0]).normalized()
        elif i == n - 1:
            t = (pts[-1] - pts[-2]).normalized()
        else:
            t = ((pts[i + 1] - pts[i]).normalized() + (pts[i] - pts[i - 1]).normalized()).normalized()
        tangents.append(t)

    rings = []
    for i, p in enumerate(pts):
        t = tangents[i]
        out = Vector(outward_hint) if outward_hint is not None else Vector((p.x, p.y, 0.0))
        if out.length < 1e-4:
            out = Vector((0.0, -1.0, 0.0))
        out.normalize()
        out = out - t * out.dot(t)
        if out.length < 1e-4:
            out = Vector((0.0, -1.0, 0.0))
        out.normalize()
        side = t.cross(out).normalized()

        w = width_profile[i]
        th = thick_profile[i]
        profile_2d = [
            (0.0, th * 1.08),
            (w * 0.78, th * 0.32),
            (w * 0.90, -th * 0.35),
            (0.0, -th * 0.65),
            (-w * 0.90, -th * 0.35),
            (-w * 0.78, th * 0.32),
        ]
        ring = [p + side * sx + out * sy for sx, sy in profile_2d]
        rings.append(ring)

    return add_loft_rings(bm, rings, mat_idx=mat_idx, cap_start=True, cap_end=True)


def add_box_subsurf(bm, center, size, mat_idx=0, rot_euler=None, cuts=0):
    res = bmesh.ops.create_cube(bm, size=1.0)
    verts = res["verts"]
    bmesh.ops.transform(bm, matrix=Matrix.Diagonal((size[0], size[1], size[2], 1.0)), verts=verts)
    if cuts > 0:
        vset = set(verts)
        edges = [e for e in bm.edges if e.verts[0] in vset and e.verts[1] in vset]
        sub = bmesh.ops.subdivide_edges(bm, edges=edges, cuts=cuts, use_grid_fill=True)
        verts = [v for v in (vset | set(g for g in sub["geom"] if isinstance(g, bmesh.types.BMVert))) if v.is_valid]
    mat = Matrix.Translation(Vector(center))
    if rot_euler is not None:
        mat = mat @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=mat, verts=verts)
    vset = set(verts)
    for f in bm.faces:
        if all(v in vset for v in f.verts):
            f.material_index = mat_idx
    return verts


def add_uv_sphere(bm, center, radii, mat_idx=0, u_segs=14, v_segs=10, rot_euler=None, matrix_extra=None):
    res = bmesh.ops.create_uvsphere(bm, u_segments=u_segs, v_segments=v_segs, radius=1.0)
    verts = res["verts"]
    bmesh.ops.transform(bm, matrix=Matrix.Diagonal((radii[0], radii[1], radii[2], 1.0)), verts=verts)
    mat = Matrix.Translation(Vector(center))
    if rot_euler is not None:
        mat = mat @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    if matrix_extra is not None:
        mat = matrix_extra @ mat
    bmesh.ops.transform(bm, matrix=mat, verts=verts)
    vset = set(verts)
    for f in bm.faces:
        if all(v in vset for v in f.verts):
            f.material_index = mat_idx
    return verts


def add_beveled_cyl(bm, center, r_bot, r_top, height, mat_idx=0, segs=16, bevel=0.004, rot_euler=None):
    res = bmesh.ops.create_cone(
        bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r_bot, radius2=r_top, depth=height
    )
    verts = res["verts"]
    b_amt = min(bevel, min(r_bot, r_top, height * 0.4) * 0.42)
    if b_amt > 0.0004:
        vset = set(verts)
        edges = [
            e for e in bm.edges
            if e.verts[0] in vset and e.verts[1] in vset and abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-4
        ]
        if edges:
            bev = bmesh.ops.bevel(
                bm, geom=edges, offset=b_amt, offset_type="OFFSET",
                segments=2, profile=0.5, affect="EDGES", clamp_overlap=True
            )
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


# =============================================================================
# 1. CABECA (HEAD) - ANATOMIA INDIE FOFA + OLHOS VIVOS + FRANJA + BEANIE + FONE
#    Pivo exato na base do pescoco: (0.0, 0.0, 0.870)
#    Topo do arco do fone em Z_local ~ 0.470 => Z_world ~ 1.340m!
# =============================================================================
def head_surface_point(t, ang):
    """Retorna ponto (x, y, z) da superficie esculpida da cabeca (t in (0,1), ang in [0, 2pi))."""
    z_bot = 0.042
    z_top = 0.342
    phi = (t - 0.5) * math.pi
    cp = math.cos(phi)
    sp = math.sin(phi)

    # Silhueta cozy indie harmoniosa: queixo gentil arredondado, bochechas fofas e proporcao equilibrada!
    jaw_taper = 0.78 + 0.22 * (1.0 / (1.0 + math.exp(-7.5 * (t - 0.26))))
    temple_full = 1.0 + 0.05 * math.exp(-((t - 0.64) / 0.22) ** 2)
    rx = 0.132 * cp * jaw_taper * temple_full

    ry_front = 0.128 * cp * (0.84 + 0.16 * (1.0 / (1.0 + math.exp(-6.0 * (t - 0.20)))))
    ry_back = 0.138 * cp * (0.68 + 0.34 * (1.0 / (1.0 + math.exp(-6.5 * (t - 0.34)))))

    z_base = 0.5 * (z_bot + z_top) + 0.5 * (z_top - z_bot) * sp
    ca = math.cos(ang)
    sa = math.sin(ang)

    x = rx * ca
    y = (ry_front * sa) if sa < 0 else (ry_back * sa)
    z = z_base

    if sa < 0.15:
        # 1) Queixo delicado e arredondado
        d_chin = ((x / 0.048) ** 2) + (((z - 0.064) / 0.024) ** 2) + (((sa + 1.0) / 0.48) ** 2)
        g_chin = math.exp(-d_chin)
        y -= 0.007 * g_chin
        z -= 0.003 * g_chin

        # 2) Bochechas cheinhas e simpaticas
        d_cheek = (((abs(x) - 0.068) / 0.042) ** 2) + (((z - 0.136) / 0.032) ** 2) + (((sa + 0.78) / 0.50) ** 2)
        g_cheek = math.exp(-d_cheek)
        y -= 0.015 * g_cheek
        x += math.copysign(0.009 * g_cheek, x)

        # 3) Orbitas oculares suavemente rebaixadas
        d_eye = (((abs(x) - 0.047) / 0.028) ** 2) + (((z - 0.178) / 0.024) ** 2) + (((sa + 0.92) / 0.36) ** 2)
        g_eye = math.exp(-d_eye)
        y += 0.010 * g_eye

        # 4) Arco supraciliar sutil
        d_brow = (((abs(x) - 0.044) / 0.040) ** 2) + (((z - 0.214) / 0.016) ** 2) + (((sa + 0.92) / 0.36) ** 2)
        y -= 0.005 * math.exp(-d_brow)

        # 5) NARIZ ESCULPIDO DELICADO E LEGIVEL NO PERFIL E 3/4!
        d_nbridge = ((x / 0.014) ** 2) + (((z - 0.168) / 0.018) ** 2) + (((sa + 1.0) / 0.24) ** 2)
        d_ntip = ((x / 0.017) ** 2) + (((z - 0.146) / 0.014) ** 2) + (((sa + 1.0) / 0.24) ** 2)
        g_nose = 0.013 * math.exp(-d_nbridge) + 0.028 * math.exp(-d_ntip)
        y -= g_nose
        z += 0.003 * math.exp(-d_ntip)

        # 6) Labios sutis e sulco mentolabial
        d_lips = ((x / 0.028) ** 2) + (((z - 0.112) / 0.012) ** 2) + (((sa + 1.0) / 0.30) ** 2)
        y -= 0.006 * math.exp(-d_lips)
        d_mento = ((x / 0.024) ** 2) + (((z - 0.094) / 0.009) ** 2) + (((sa + 1.0) / 0.28) ** 2)
        y += 0.004 * math.exp(-d_mento)

    if t < 0.24 and sa > 0.1:
        y -= 0.016 * (1.0 - t / 0.24) * sa

    return Vector((x, y, z))


def build_head_part():
    sub_objs = []

    # ---- A) PESCOCO CURTO E NATURAL (bem integrado a gola do moletom!) ----
    bm = bmesh.new()
    neck_specs = [
        (-0.026,  0.008, 0.056, 0.054),
        ( 0.002,  0.004, 0.052, 0.051),
        ( 0.026,  0.001, 0.050, 0.050),
        ( 0.050, -0.001, 0.054, 0.055),
        ( 0.072, -0.002, 0.060, 0.062),
    ]
    neck_rings = []
    for z, yo, rx, ry in neck_specs:
        neck_rings.append([(rx * math.cos(2 * math.pi * s / 12), yo + ry * math.sin(2 * math.pi * s / 12), z) for s in range(12)])
    add_loft_rings(bm, neck_rings, mat_idx=0, cap_start=True, cap_end=True)
    sub_objs.append(bm_to_subsurf_object(bm, "Head_Neck", ["Mat_SkinWarm"], subsurf_levels=2))

    # ---- B) CABECA ESCULPIDA (Subsurf 2) ----
    bm = bmesh.new()
    n_u, n_v = 20, 15
    head_rings = []
    for iv in range(1, n_v):
        t = iv / n_v
        ring = [head_surface_point(t, 2.0 * math.pi * iu / n_u) for iu in range(n_u)]
        head_rings.append(ring)
    add_loft_rings(bm, head_rings, mat_idx=0, cap_start=True, cap_end=True)
    sub_objs.append(bm_to_subsurf_object(bm, "Head_Sculpt", ["Mat_SkinWarm"], subsurf_levels=2))

    # Pequeno nariz esculpido macio reforcado para leitura perfeita em frente + 3/4 + perfil!
    bm = bmesh.new()
    nose_tip = head_surface_point(0.355, -math.pi * 0.5)
    add_uv_sphere(bm, (0.0, nose_tip.y + 0.008, 0.146), (0.0155, 0.0145, 0.0125), mat_idx=0, u_segs=14, v_segs=10)
    sub_objs.append(bm_to_subsurf_object(bm, "Head_NoseSoft", ["Mat_SkinWarm"], subsurf_levels=1))

    # ---- C) ORELHAS ESCULPIDAS ----
    bm = bmesh.new()
    for sx in (-1.0, 1.0):
        ear_rings = []
        ear_layers = [
            (0.000, 0.022, 0.032, False),
            (0.011, 0.026, 0.038, False),
            (0.020, 0.024, 0.035, False),
            (0.015, 0.014, 0.022, True),
        ]
        for xo, sy, sz, is_in in ear_layers:
            ring = []
            for s in range(10):
                a = 2.0 * math.pi * s / 10
                py = sy * math.sin(a)
                pz = sz * math.cos(a)
                if pz < 0:
                    py *= 0.80
                px = sx * (0.126 + xo - (0.008 if is_in else 0.0))
                ring.append((px, 0.012 + py + pz * 0.14, 0.168 + pz))
            ear_rings.append(ring)
        add_loft_rings(bm, ear_rings, mat_idx=0, cap_start=True, cap_end=True)
    sub_objs.append(bm_to_subsurf_object(bm, "Head_Ears", ["Mat_SkinWarm"], subsurf_levels=1))

    # ---- D) OLHOS ESTILIZADOS COM VIDA (ASSENTADOS NA ORBITA + 2 BRILHOS PERFEITOS!) ----
    for side_tag, sx in [("L", 1.0), ("R", -1.0)]:
        eye_center = Vector((sx * 0.047, -0.1155, 0.178))
        eye_rot = Euler((0.03, 0.0, -sx * 0.24), "XYZ")
        rot_m = eye_rot.to_matrix()
        eye_xform = Matrix.Translation(eye_center) @ rot_m.to_4x4()

        def eye_pt(lx, ly, lz):
            return eye_center + rot_m @ Vector((lx, ly, lz))

        # Esclera lisa sem Subsurf redundante
        bm = bmesh.new()
        add_uv_sphere(bm, (0, 0, 0), (0.024, 0.0076, 0.0255), mat_idx=0, u_segs=20, v_segs=14, matrix_extra=eye_xform)
        sub_objs.append(bm_to_subsurf_object(bm, f"Head_Sclera_{side_tag}", ["Mat_EyeSclera"], subsurf_levels=0))

        # Iris grande castanho-ambar
        bm = bmesh.new()
        add_uv_sphere(bm, (-sx * 0.001, -0.0036, 0.000), (0.0176, 0.0062, 0.0198), mat_idx=0, u_segs=20, v_segs=14, matrix_extra=eye_xform)
        sub_objs.append(bm_to_subsurf_object(bm, f"Head_Iris_{side_tag}", ["Mat_EyeIris"], subsurf_levels=0))

        # Pupila profunda
        bm = bmesh.new()
        add_uv_sphere(bm, (-sx * 0.001, -0.0056, 0.000), (0.0108, 0.0052, 0.0124), mat_idx=0, u_segs=16, v_segs=12, matrix_extra=eye_xform)
        sub_objs.append(bm_to_subsurf_object(bm, f"Head_Pupil_{side_tag}", ["Mat_EyePupil"], subsurf_levels=0))

        # 2 Pontinhos brancos de brilho (eye highlight)
        bm = bmesh.new()
        add_uv_sphere(bm, (0.0062, -0.0098, 0.0072), (0.0048, 0.0024, 0.0052), mat_idx=0, u_segs=12, v_segs=8, matrix_extra=eye_xform)
        add_uv_sphere(bm, (-0.0056, -0.0096, -0.0062), (0.0024, 0.0018, 0.0026), mat_idx=0, u_segs=10, v_segs=6, matrix_extra=eye_xform)
        sub_objs.append(bm_to_subsurf_object(bm, f"Head_Highlight_{side_tag}", ["Mat_EyeHighlight"], subsurf_levels=0))

        # Linha superior da palpebra / cilios bem definida emoldurando o olho!
        bm = bmesh.new()
        lid_pts, lid_rads = [], []
        for k in range(9):
            u = (k / 8.0) * 2.0 - 1.0
            lx = sx * u * 0.0265
            lz = 0.0245 * math.cos(u * math.pi * 0.44) + 0.001
            ly = -0.0075 + (u * u) * 0.0045
            if u > 0.65:
                lz += (u - 0.65) * 0.006
            lid_pts.append(eye_pt(lx, ly, lz))
            r_mid = 0.0038 * (1.0 - 0.42 * (u * u))
            lid_rads.append((r_mid * 0.85, r_mid * 1.15))
        add_curved_tube(bm, lid_pts, lid_rads, mat_idx=0, segs=8)
        sub_objs.append(bm_to_subsurf_object(bm, f"Head_Eyelid_{side_tag}", ["Mat_HairDark"], subsurf_levels=1))

        # Sobrancelha curva expressiva 100% visivel acima dos olhos!
        bm = bmesh.new()
        brow_pts, brow_rads = [], []
        for k in range(7):
            u = (k / 6.0) * 2.0 - 1.0
            bx = sx * (0.047 + u * 0.026)
            bz = 0.214 + 0.0065 * math.cos(u * math.pi * 0.48) - 0.0025 * u
            by = -0.1255 + 0.013 * ((bx / 0.088) ** 2)
            brow_pts.append((bx, by, bz))
            thick = 0.0048 * (1.0 - 0.40 * abs(u))
            brow_rads.append((thick * 0.75, thick * 1.05))
        add_curved_tube(bm, brow_pts, brow_rads, mat_idx=0, segs=8)
        sub_objs.append(bm_to_subsurf_object(bm, f"Head_Brow_{side_tag}", ["Mat_HairDark"], subsurf_levels=1))

    # ---- E) SORRISO DISCRETO E CALMO (100% COLADO NA SUPERFICIE DO ROSTO, PROPORCAO HARMONIOSA!) ----
    bm = bmesh.new()
    mouth_pts, mouth_rads = [], []
    for k in range(9):
        u = (k / 8.0) * 2.0 - 1.0
        ang_m = -math.pi * 0.5 + u * 0.215
        t_m = 0.258 + 0.017 * (u * u)  # sobe o sorriso para perto do narizinho!
        sp = head_surface_point(t_m, ang_m)
        out_dir = Vector((math.cos(ang_m), math.sin(ang_m), 0.0)).normalized()
        mouth_pts.append(sp + out_dir * 0.0014)
        r = 0.0024 * (1.0 - 0.45 * (u * u))
        mouth_rads.append((r * 0.85, r))
    add_curved_tube(bm, mouth_pts, mouth_rads, mat_idx=0, segs=8)
    sub_objs.append(bm_to_subsurf_object(bm, "Head_Smile", ["Mat_MouthLine"], subsurf_levels=1))

    # ---- F) CABELO ESTILIZADO EM MECHAS VOLUMOSAS (FRANJA CHEIA + NUCA 100% COBERTA!) ----
    bm = bmesh.new()
    # 1) Calota base cobrindo 100% da nuca e temporas por baixo do gorro
    cap_rings = []
    for iv in range(1, 9):
        t = iv / 9.0
        phi = -0.38 + t * (math.pi * 0.5 + 0.34)
        cp = math.cos(phi)
        sp = math.sin(phi)
        z = 0.194 + 0.140 * sp
        ring = []
        for iu in range(16):
            ang = 2.0 * math.pi * iu / 16
            ca, sa = math.cos(ang), math.sin(ang)
            rx = 0.141 * cp
            ry = (0.128 if sa < 0 else 0.150) * cp
            z_mod = z
            if sa < -0.35:
                z_mod += 0.058 * (1.0 - t) * ((-sa - 0.35) / 0.65)
            else:
                z_mod -= 0.044 * (1.0 - t) * max(0.0, sa + 0.35)
            ring.append((rx * ca, ry * sa, z_mod))
        cap_rings.append(ring)
    add_loft_rings(bm, cap_rings, mat_idx=0, cap_start=True, cap_end=True)

    # 2) FRANJA VOLUMOSA EM 6 MECHAS CURVAS ASSIMETRICAS (100% VISIVEIS SAINDO DO GORRO!)
    bangs_specs = [
        # Mecha central principal (varre com charme da esquerda para o centro-direita da testa!)
        ([( 0.036, -0.106, 0.285), ( 0.022, -0.132, 0.262), ( 0.002, -0.138, 0.240), (-0.018, -0.134, 0.220)],
         [0.026, 0.030, 0.024, 0.008], [0.013, 0.017, 0.015, 0.006], (0.0, -1.0, 0.05)),
        # Mecha centro-esquerda (enquadra sobrancelha esquerda)
        ([( 0.064, -0.096, 0.282), ( 0.066, -0.122, 0.258), ( 0.058, -0.130, 0.236), ( 0.044, -0.126, 0.218)],
         [0.022, 0.025, 0.020, 0.007], [0.012, 0.015, 0.013, 0.005], (0.25, -1.0, 0.05)),
        # Mecha centro-direita (varre suavemente para a direita)
        ([(-0.016, -0.108, 0.286), (-0.036, -0.132, 0.262), (-0.056, -0.130, 0.240), (-0.072, -0.120, 0.220)],
         [0.024, 0.027, 0.021, 0.007], [0.013, 0.016, 0.014, 0.005], (-0.28, -1.0, 0.05)),
        # Mecha fininha central quebrando simetria (detalhe indie!)
        ([( 0.008, -0.110, 0.286), (-0.004, -0.136, 0.262), (-0.012, -0.140, 0.244), (-0.016, -0.136, 0.228)],
         [0.015, 0.017, 0.013, 0.005], [0.010, 0.013, 0.011, 0.004], (0.0, -1.0, 0.05)),
        # Mecha lateral esquerda emoldurando rosto
        ([( 0.088, -0.082, 0.275), ( 0.104, -0.094, 0.246), ( 0.114, -0.084, 0.212), ( 0.112, -0.068, 0.180)],
         [0.022, 0.024, 0.019, 0.006], [0.012, 0.015, 0.012, 0.005], (0.75, -0.65, 0.0)),
        # Mecha lateral direita emoldurando rosto
        ([(-0.088, -0.082, 0.275), (-0.104, -0.094, 0.246), (-0.114, -0.084, 0.212), (-0.112, -0.068, 0.180)],
         [0.022, 0.024, 0.019, 0.006], [0.012, 0.015, 0.012, 0.005], (-0.75, -0.65, 0.0)),
    ]
    for pts, ws, ths, outh in bangs_specs:
        add_sculpted_strand(bm, pts, ws, ths, mat_idx=0, outward_hint=outh)

    # 3) COSTELETAS + COBERTURA LATERAL DA TEMPORA (fecha 100% entre o gorro e a almofada do fone!)
    for sx in (-1.0, 1.0):
        add_sculpted_strand(
            bm,
            [(sx * 0.118, -0.036, 0.268), (sx * 0.128, -0.034, 0.220), (sx * 0.124, -0.030, 0.172), (sx * 0.110, -0.024, 0.130)],
            [0.024, 0.026, 0.020, 0.007],
            [0.013, 0.015, 0.012, 0.005],
            mat_idx=0,
            outward_hint=(sx, -0.25, 0.0),
        )
        # Mecha de cobertura da tempora atras da costeleta (por baixo do arco do fone)
        add_sculpted_strand(
            bm,
            [(sx * 0.122, -0.004, 0.276), (sx * 0.136, -0.002, 0.232), (sx * 0.134,  0.004, 0.185), (sx * 0.120,  0.012, 0.140)],
            [0.032, 0.036, 0.030, 0.012],
            [0.015, 0.018, 0.015, 0.006],
            mat_idx=0,
            outward_hint=(sx, 0.0, 0.0),
        )

    # 4) MECHAS VOLUMOSAS NA NUCA (comecam BEM DENTRO DO GORRO -> ZERO pele careca atras!)
    back_angles_deg = [-74, -52, -30, -10, 10, 30, 52, 74]
    for idx_b, deg in enumerate(back_angles_deg):
        rad = math.radians(deg)
        sa, ca = math.sin(rad), math.cos(rad)
        len_var = 0.014 if (idx_b % 2 == 0) else 0.0
        pts_b = [
            (0.128 * sa, 0.132 * ca, 0.270),
            (0.146 * sa, 0.152 * ca, 0.205),
            (0.144 * sa, 0.150 * ca, 0.138 - len_var * 0.4),
            (0.120 * sa, 0.126 * ca, 0.088 - len_var),
            (0.096 * sa, 0.102 * ca, 0.064 - len_var),
        ]
        add_sculpted_strand(
            bm,
            pts_b,
            [0.032, 0.036, 0.032, 0.024, 0.008],
            [0.015, 0.019, 0.018, 0.013, 0.005],
            mat_idx=0,
            outward_hint=(sa, ca, -0.10),
        )

    sub_objs.append(bm_to_subsurf_object(bm, "Head_Hair", ["Mat_HairDark"], subsurf_levels=2))

    # ---- G) GORRO BEANIE TRICOTADO COM DOBRA CANELADA (INCLINADO PARA TRAS = -0.18 RAD EM X!) ----
    # Em Blender, rotacao NEGATIVA em X sobe a frente (-Y -> +Z) liberando testa/franja e DESCE atras (+Y -> -Z) cobrindo a nuca!
    beanie_pivot = Vector((0.0, 0.018, 0.278))
    beanie_rot = Euler((-0.18, 0.0, 0.0), "XYZ").to_matrix()

    bm = bmesh.new()
    dome_prof = [
        (0.126, -0.010),
        (0.146,  0.008),
        (0.155,  0.038),
        (0.150,  0.072),
        (0.130,  0.106),
        (0.094,  0.132),
        (0.048,  0.146),
        (0.012,  0.150),
    ]
    n_ribs = 18
    n_seg_b = n_ribs * 2
    dome_rings = []
    for ir, (r_base, zr) in enumerate(dome_prof):
        rib_amp = 0.0034 * (1.0 - (ir / len(dome_prof)) * 0.65)
        ring = []
        for s in range(n_seg_b):
            ang = 2.0 * math.pi * s / n_seg_b
            rib = rib_amp if (s % 2 == 0) else -rib_amp
            rx = (r_base + rib) * 1.00
            ry = (r_base + rib) * 1.05
            slouch_y = 0.020 * ((ir / (len(dome_prof) - 1)) ** 1.5)
            p_loc = Vector((rx * math.cos(ang), ry * math.sin(ang) + slouch_y, zr))
            ring.append(beanie_pivot + beanie_rot @ p_loc)
        dome_rings.append(ring)
    add_loft_rings(bm, dome_rings, mat_idx=0, cap_start=True, cap_end=True)

    cuff_prof = [
        (0.136, -0.026),
        (0.158, -0.024),
        (0.167, -0.002),
        (0.165,  0.024),
        (0.155,  0.040),
        (0.140,  0.038),
        (0.134,  0.006),
    ]
    cuff_rings = []
    for r_base, zr in cuff_prof:
        is_outer = r_base > 0.148
        rib_amp = 0.0042 if is_outer else 0.0005
        ring = []
        for s in range(n_seg_b):
            ang = 2.0 * math.pi * s / n_seg_b
            rib = rib_amp if (s % 2 == 0) else -rib_amp
            rx = (r_base + rib) * 1.00
            ry = (r_base + rib) * 1.05
            p_loc = Vector((rx * math.cos(ang), ry * math.sin(ang), zr))
            ring.append(beanie_pivot + beanie_rot @ p_loc)
        cuff_rings.append(ring)
    add_loft_rings(bm, cuff_rings, mat_idx=0, closed_v=True)
    sub_objs.append(bm_to_subsurf_object(bm, "Head_Beanie", ["Mat_BeanieTerracotta"], subsurf_levels=1))

    # Etiqueta tecida mostarda costurada limpa no meio da dobra frontal-esquerda do gorro!
    bm = bmesh.new()
    tag_ang = -math.pi * 0.5 + 0.50
    tx = 0.170 * math.cos(tag_ang)
    ty = 0.170 * 1.05 * math.sin(tag_ang)
    tag_world = beanie_pivot + beanie_rot @ Vector((tx, ty, 0.008))
    tag_rot = (beanie_rot @ Euler((0.0, 0.0, tag_ang + math.pi * 0.5), "XYZ").to_matrix()).to_euler()
    add_box_subsurf(bm, tag_world, (0.036, 0.014, 0.026), mat_idx=0, rot_euler=tag_rot, cuts=0)
    sub_objs.append(bm_to_subsurf_object(bm, "Head_BeanieTag", ["Mat_TrimMustard"], subsurf_levels=0, bevel_width=0.003))

    # ---- H) FONE DE OUVIDO LO-FI OVER-EAR (PASSANDO LIMPO SOBRE O GORRO, ZERO INTERPENETRACAO!) ----
    # Topo do arco em Z_local = 0.470 => Z_world = 0.870 + 0.470 = 1.340m!
    bm = bmesh.new()
    band_pts, band_rads = [], []
    n_band = 19
    for k in range(n_band):
        t = k / (n_band - 1)
        ang = math.pi * (1.0 - t)
        bx = 0.176 * math.cos(ang)
        bz = 0.232 + 0.222 * math.sin(ang)
        by = 0.012 + 0.010 * math.sin(ang)
        band_pts.append((bx, by, bz))
        top_w = math.sin(ang)
        band_rads.append((0.012 + 0.004 * top_w, 0.016 + 0.007 * top_w))
    add_curved_tube(bm, band_pts, band_rads, mat_idx=0, segs=10, flatten_vec=(0.0, 1.0, 0.0))
    sub_objs.append(bm_to_subsurf_object(bm, "Head_PhoneBand", ["Mat_Headphones"], subsurf_levels=1))

    bm = bmesh.new()
    pad_pts, pad_rads = [], []
    for k in range(11):
        t = 0.22 + 0.56 * (k / 10.0)
        ang = math.pi * (1.0 - t)
        bx = 0.166 * math.cos(ang)
        bz = 0.232 + 0.208 * math.sin(ang)
        by = 0.012 + 0.010 * math.sin(ang)
        pad_pts.append((bx, by, bz))
        pad_rads.append((0.008, 0.017))
    add_curved_tube(bm, pad_pts, pad_rads, mat_idx=0, segs=8, flatten_vec=(0.0, 1.0, 0.0))
    sub_objs.append(bm_to_subsurf_object(bm, "Head_PhoneTopPad", ["Mat_HeadphonePad"], subsurf_levels=1))

    bm_brass = bmesh.new()
    bm_cup = bmesh.new()
    bm_pad = bmesh.new()
    bm_glow = bmesh.new()

    for sx in (-1.0, 1.0):
        add_beveled_cyl(bm_brass, (sx * 0.174, 0.012, 0.212), 0.007, 0.007, 0.056, mat_idx=0, segs=10, bevel=0.002)
        add_curved_tube(
            bm_brass,
            [(sx * 0.172, -0.032, 0.174), (sx * 0.180, -0.022, 0.198), (sx * 0.174, 0.012, 0.206),
             (sx * 0.180, 0.046, 0.198), (sx * 0.172, 0.056, 0.174)],
            0.0055, mat_idx=0, segs=8,
        )

        pad_rings = []
        for s_maj in range(16):
            a_maj = 2.0 * math.pi * s_maj / 16
            cy = 0.012 + 0.037 * math.cos(a_maj)
            cz = 0.174 + 0.045 * math.sin(a_maj)
            ring = []
            for s_min in range(8):
                a_min = 2.0 * math.pi * s_min / 8
                px = sx * (0.148 + 0.015 * math.cos(a_min))
                py = cy + 0.015 * math.sin(a_min) * math.cos(a_maj)
                pz = cz + 0.015 * math.sin(a_min) * math.sin(a_maj)
                ring.append((px, py, pz))
            pad_rings.append(ring)
        add_loft_rings(bm_pad, pad_rings, mat_idx=0, closed_v=True)

        cup_prof = [
            (0.154, 0.047, 0.056),
            (0.169, 0.045, 0.054),
            (0.181, 0.036, 0.043),
            (0.186, 0.022, 0.027),
            (0.187, 0.004, 0.005),
        ]
        cup_rings = []
        for rx_pos, ry_r, rz_r in cup_prof:
            cup_rings.append([(sx * rx_pos, 0.012 + ry_r * math.cos(2 * math.pi * s / 16), 0.174 + rz_r * math.sin(2 * math.pi * s / 16)) for s in range(16)])
        add_loft_rings(bm_cup, cup_rings, mat_idx=0, cap_start=True, cap_end=True)

        glow_rings = []
        for s_maj in range(16):
            a_maj = 2.0 * math.pi * s_maj / 16
            cy = 0.012 + 0.024 * math.cos(a_maj)
            cz = 0.174 + 0.029 * math.sin(a_maj)
            ring = []
            for s_min in range(6):
                a_min = 2.0 * math.pi * s_min / 6
                px = sx * (0.184 + 0.0038 * math.cos(a_min))
                py = cy + 0.0038 * math.sin(a_min) * math.cos(a_maj)
                pz = cz + 0.0038 * math.sin(a_min) * math.sin(a_maj)
                ring.append((px, py, pz))
            glow_rings.append(ring)
        add_loft_rings(bm_glow, glow_rings, mat_idx=0, closed_v=True)

        add_beveled_cyl(
            bm_brass, (sx * 0.185, 0.012, 0.174), 0.015, 0.014, 0.008,
            mat_idx=0, segs=14, bevel=0.002, rot_euler=(0.0, math.pi * 0.5, 0.0)
        )

    sub_objs.append(bm_to_subsurf_object(bm_brass, "Head_PhoneBrass", ["Mat_Brass"], subsurf_levels=0))
    sub_objs.append(bm_to_subsurf_object(bm_cup, "Head_PhoneCups", ["Mat_Headphones"], subsurf_levels=1))
    sub_objs.append(bm_to_subsurf_object(bm_pad, "Head_PhonePads", ["Mat_HeadphonePad"], subsurf_levels=1))
    sub_objs.append(bm_to_subsurf_object(bm_glow, "Head_PhoneGlow", ["Mat_HeadphoneGlow"], subsurf_levels=0))

    return join_parts_at_pivot(sub_objs, "Head", (0.0, 0.0, 0.870))


# =============================================================================
# 2. TORSO (MOLETOM OVERSIZED + OMBROS INCLINADOS NATURAIS + CAPUZ + AVENTAL)
#    Pivo na cintura/quadril: (0.0, 0.0, 0.480)
# =============================================================================
def torso_surface_xy(ang, z_loc):
    """Superficie organica do moletom com ombros inclinados naturais e cintura suave."""
    table = [
        (-0.025, 0.155, 0.118, 0.120,  0.000),
        ( 0.010, 0.172, 0.132, 0.134,  0.000),
        ( 0.055, 0.183, 0.144, 0.142, -0.003),  # blouson oversized
        ( 0.115, 0.168, 0.135, 0.132, -0.002),  # cintura suave
        ( 0.195, 0.175, 0.141, 0.134, -0.004),  # torax
        ( 0.270, 0.188, 0.144, 0.136, -0.003),  # peito
        ( 0.322, 0.194, 0.132, 0.132,  0.004),  # ombros largos suavizados
        ( 0.362, 0.148, 0.108, 0.112,  0.006),  # trapezio inclinado suave!
        ( 0.394, 0.090, 0.080, 0.086,  0.006),  # base da gola
        ( 0.412, 0.068, 0.066, 0.070,  0.005),  # abertura do pescoco
    ]
    if z_loc <= table[0][0]:
        _, rx, ryf, ryb, ys = table[0]
    elif z_loc >= table[-1][0]:
        _, rx, ryf, ryb, ys = table[-1]
    else:
        for i in range(len(table) - 1):
            if table[i][0] <= z_loc <= table[i + 1][0]:
                t = (z_loc - table[i][0]) / (table[i + 1][0] - table[i][0])
                rx = table[i][1] + t * (table[i + 1][1] - table[i][1])
                ryf = table[i][2] + t * (table[i + 1][2] - table[i][2])
                ryb = table[i][3] + t * (table[i + 1][3] - table[i][3])
                ys = table[i][4] + t * (table[i + 1][4] - table[i][4])
                break

    ca, sa = math.cos(ang), math.sin(ang)
    sq_x = math.copysign(abs(ca) ** 0.90, ca)
    sq_y = math.copysign(abs(sa) ** 0.94, sa)
    x = rx * sq_x
    y = ys + (ryf * sq_y if sa < 0 else ryb * sq_y)

    if 0.02 < z_loc < 0.18:
        fold_env = math.sin(((z_loc - 0.02) / 0.16) * math.pi)
        fold = 0.0040 * fold_env * math.sin(5.0 * ang + z_loc * 18.0)
        x += ca * fold
        y += sa * fold

    return x, y


def build_torso_part():
    sub_objs = []

    # ---- A) MOLETOM OVERSIZED (Subsurf 2) ----
    bm = bmesh.new()
    z_levels = [-0.025, 0.005, 0.032, 0.068, 0.115, 0.165, 0.220, 0.270, 0.312, 0.344, 0.372, 0.396, 0.412]
    n_u = 20
    torso_rings = []
    for zl in z_levels:
        ring = []
        for iu in range(n_u):
            ang = 2.0 * math.pi * iu / n_u
            x, y = torso_surface_xy(ang, zl)
            z_adj = zl
            if 0.31 < zl < 0.395:
                z_adj -= 0.018 * (math.cos(ang) ** 2) * ((zl - 0.31) / 0.085)
            ring.append((x, y, z_adj))
        torso_rings.append(ring)
    add_loft_rings(bm, torso_rings, mat_idx=0, cap_start=True, cap_end=True)
    sub_objs.append(bm_to_subsurf_object(bm, "Torso_Hoodie", ["Mat_ClothHoodie"], subsurf_levels=2))

    # ---- B) BAINHA ELASTICA CANELADA (Mat_TrimMustard) ----
    bm = bmesh.new()
    hem_z = [-0.026, -0.014, 0.006, 0.022, 0.026]
    hem_sc = [0.98, 1.032, 1.038, 1.026, 0.985]
    n_u_hem = 36
    hem_rings = []
    for zl, sc in zip(hem_z, hem_sc):
        ring = []
        for iu in range(n_u_hem):
            ang = 2.0 * math.pi * iu / n_u_hem
            x, y = torso_surface_xy(ang, max(zl, -0.022))
            rib = 1.008 if (iu % 2 == 0 and sc > 1.0) else 0.994
            ring.append((x * sc * rib, y * sc * rib, zl))
        hem_rings.append(ring)
    add_loft_rings(bm, hem_rings, mat_idx=0, cap_start=True, cap_end=True)
    sub_objs.append(bm_to_subsurf_object(bm, "Torso_Hem", ["Mat_TrimMustard"], subsurf_levels=1))

    # ---- C) GOLA + CAPUZ CAIDO NAS COSTAS (Mat_ClothHoodie + Mat_HoodInner) ----
    bm_hood = bmesh.new()
    bm_inner = bmesh.new()

    collar_pts, collar_rads = [], []
    for k in range(15):
        t = k / 14.0
        ang = -math.pi * 0.5 + t * 2.0 * math.pi
        ca, sa = math.cos(ang), math.sin(ang)
        is_back = max(0.0, sa)
        rx = 0.086 + 0.044 * is_back
        ry = 0.080 + 0.064 * is_back
        cz = 0.390 - 0.032 * is_back + 0.010 * (1.0 - abs(ca))
        collar_pts.append((rx * ca, ry * sa + 0.012 * is_back, cz))
        r_tube = 0.022 + 0.026 * is_back
        collar_rads.append((r_tube * 0.85, r_tube * 1.15))
    add_curved_tube(bm_hood, collar_pts, collar_rads, mat_idx=0, segs=10, cap_start=False, cap_end=False)

    hood_back_rings = []
    hood_prof = [
        (0.084, 0.388, 0.110, 0.040),
        (0.130, 0.368, 0.136, 0.054),
        (0.164, 0.345, 0.128, 0.048),
        (0.180, 0.328, 0.092, 0.032),
        (0.182, 0.322, 0.040, 0.016),
    ]
    for yc, zc, rx, rz in hood_prof:
        hood_back_rings.append([(rx * math.cos(2 * math.pi * s / 14), yc + 0.022 * math.sin(2 * math.pi * s / 14), zc + rz * math.sin(2 * math.pi * s / 14)) for s in range(14)])
    add_loft_rings(bm_hood, hood_back_rings, mat_idx=0, cap_start=True, cap_end=True)

    inner_pts = [
        (-0.072, 0.070, 0.394),
        (-0.050, 0.114, 0.396),
        ( 0.000, 0.130, 0.394),
        ( 0.050, 0.114, 0.396),
        ( 0.072, 0.070, 0.394),
    ]
    add_curved_tube(bm_inner, inner_pts, [(0.013, 0.016), (0.018, 0.022), (0.022, 0.024), (0.018, 0.022), (0.013, 0.016)], mat_idx=0, segs=8)

    sub_objs.append(bm_to_subsurf_object(bm_hood, "Torso_Hood", ["Mat_ClothHoodie"], subsurf_levels=2))
    sub_objs.append(bm_to_subsurf_object(bm_inner, "Torso_HoodInner", ["Mat_HoodInner"], subsurf_levels=1))

    # ---- D) CORDOES DO MOLETOM CAINDO LIVRES POR CIMA DO PEITORAL DO AVENTAL! ----
    bm_cord = bmesh.new()
    bm_brass = bmesh.new()
    for sx, len_off, sway in [(-1.0, 0.0, -0.008), (1.0, 0.016, 0.009)]:
        pts_c = [
            (sx * 0.034, -0.098, 0.384),
            (sx * 0.042, -0.156, 0.340),
            (sx * 0.042 + sway * 0.5, -0.172, 0.285),
            (sx * 0.038 + sway, -0.170, 0.228 - len_off),
        ]
        add_curved_tube(bm_cord, pts_c, 0.0055, mat_idx=0, segs=8)
        tip = pts_c[-1]
        add_beveled_cyl(bm_brass, (tip[0], tip[1], tip[2] - 0.009), 0.0072, 0.0068, 0.020, mat_idx=0, segs=10, bevel=0.002)

    sub_objs.append(bm_to_subsurf_object(bm_cord, "Torso_Drawstrings", ["Mat_TrimMustard"], subsurf_levels=1))

    # ---- E) AVENTAL DE ALQUIMISTA CURVADO AO CONTORNO DO TRONCO (Subsurf 2) ----
    bm_apron = bmesh.new()
    apron_rows = [
        (-0.018, 0.68, 0.016),
        ( 0.035, 0.66, 0.015),
        ( 0.095, 0.64, 0.014),
        ( 0.145, 0.60, 0.013),
        ( 0.195, 0.50, 0.012),
        ( 0.255, 0.45, 0.012),
        ( 0.312, 0.43, 0.012),
    ]
    n_cols = 8
    thickness = 0.011
    front_grid, back_grid = [], []
    for zl, half_ang, off in apron_rows:
        frow, brow = [], []
        for ic in range(n_cols + 1):
            u = (ic / n_cols) * 2.0 - 1.0
            ang = -math.pi * 0.5 + u * half_ang
            sx, sy = torso_surface_xy(ang, max(zl, -0.020))
            n_dir = Vector((math.cos(ang), math.sin(ang), 0.0)).normalized()
            brow.append(bm_apron.verts.new(Vector((sx, sy, zl)) + n_dir * (off - thickness * 0.4)))
            frow.append(bm_apron.verts.new(Vector((sx, sy, zl)) + n_dir * (off + thickness * 0.6)))
        front_grid.append(frow)
        back_grid.append(brow)

    nr, nc = len(apron_rows), n_cols + 1
    for r in range(nr - 1):
        for c in range(nc - 1):
            bm_apron.faces.new((front_grid[r][c], front_grid[r][c + 1], front_grid[r + 1][c + 1], front_grid[r + 1][c]))
            bm_apron.faces.new((back_grid[r][c + 1], back_grid[r][c], back_grid[r + 1][c], back_grid[r + 1][c + 1]))
    for c in range(nc - 1):
        bm_apron.faces.new((back_grid[0][c], back_grid[0][c + 1], front_grid[0][c + 1], front_grid[0][c]))
        bm_apron.faces.new((front_grid[-1][c], front_grid[-1][c + 1], back_grid[-1][c + 1], back_grid[-1][c]))
    for r in range(nr - 1):
        bm_apron.faces.new((back_grid[r][0], front_grid[r][0], front_grid[r + 1][0], back_grid[r + 1][0]))
        bm_apron.faces.new((front_grid[r][-1], back_grid[r][-1], back_grid[r + 1][-1], front_grid[r + 1][-1]))

    # Bolso frontal curvado
    pkt_rows = [(0.016, 0.44, 0.029), (0.055, 0.44, 0.031), (0.100, 0.44, 0.028)]
    p_front, p_back = [], []
    for zl, half_ang, off in pkt_rows:
        frow, brow = [], []
        for ic in range(7):
            u = (ic / 6.0) * 2.0 - 1.0
            ang = -math.pi * 0.5 + u * half_ang
            sx, sy = torso_surface_xy(ang, zl)
            n_dir = Vector((math.cos(ang), math.sin(ang), 0.0)).normalized()
            brow.append(bm_apron.verts.new(Vector((sx, sy, zl)) + n_dir * (off - 0.013)))
            frow.append(bm_apron.verts.new(Vector((sx, sy, zl)) + n_dir * (off + 0.008)))
        p_front.append(frow)
        p_back.append(brow)
    for r in range(2):
        for c in range(6):
            bm_apron.faces.new((p_front[r][c], p_front[r][c + 1], p_front[r + 1][c + 1], p_front[r + 1][c]))
            bm_apron.faces.new((p_back[r][c + 1], p_back[r][c], p_back[r + 1][c], p_back[r + 1][c + 1]))
    for c in range(6):
        bm_apron.faces.new((p_back[0][c], p_back[0][c + 1], p_front[0][c + 1], p_front[0][c]))
        bm_apron.faces.new((p_front[-1][c], p_front[-1][c + 1], p_back[-1][c + 1], p_back[-1][c]))
    for r in range(2):
        bm_apron.faces.new((p_back[r][0], p_front[r][0], p_front[r + 1][0], p_back[r + 1][0]))
        bm_apron.faces.new((p_front[r][-1], p_back[r][-1], p_back[r + 1][-1], p_front[r + 1][-1]))

    sub_objs.append(bm_to_subsurf_object(bm_apron, "Torso_Apron", ["Mat_LeatherApron"], subsurf_levels=2))

    # ---- F) CINTO JUSTO NA CINTURA + ALCAS RENTES AS COSTAS + FIVELAS DE LATAO ----
    bm_belt = bmesh.new()
    belt_prof = [(0.128, -0.002), (0.128, 0.014), (0.156, 0.014), (0.156, -0.002)]
    belt_rings = []
    for zl, off in belt_prof:
        ring = []
        for iu in range(26):
            ang = 2.0 * math.pi * iu / 26
            sx, sy = torso_surface_xy(ang, zl)
            n_dir = Vector((math.cos(ang), math.sin(ang), 0.0)).normalized()
            extra = 0.014 * max(0.0, -math.sin(ang))  # passa justo nas costas, folga certa na frente do avental!
            ring.append(Vector((sx, sy, zl)) + n_dir * (off + extra))
        belt_rings.append(ring)
    add_loft_rings(bm_belt, belt_rings, mat_idx=0, closed_v=True)

    for sx in (-1.0, 1.0):
        strap_pts = [
            (sx * 0.072, -0.146, 0.305),
            (sx * 0.086, -0.118, 0.355),
            (sx * 0.090, -0.030, 0.392),
            (sx * 0.082,  0.075, 0.382),
            (sx * 0.064,  0.138, 0.300),
            (sx * 0.044,  0.138, 0.148),
        ]
        add_curved_tube(bm_belt, strap_pts, (0.011, 0.0055), mat_idx=0, segs=8, flatten_vec=(0.0, 0.0, 1.0))
        add_beveled_cyl(bm_brass, (sx * 0.072, -0.156, 0.304), 0.012, 0.012, 0.008, mat_idx=0, segs=12, bevel=0.002, rot_euler=(math.pi * 0.5, 0.0, 0.0))

    _, by_s = torso_surface_xy(-math.pi * 0.5, 0.142)
    b_y = by_s - 0.030
    add_box_subsurf(bm_brass, (0.0, b_y, 0.157), (0.052, 0.010, 0.008), mat_idx=0)
    add_box_subsurf(bm_brass, (0.0, b_y, 0.127), (0.052, 0.010, 0.008), mat_idx=0)
    add_box_subsurf(bm_brass, (-0.022, b_y, 0.142), (0.009, 0.010, 0.036), mat_idx=0)
    add_box_subsurf(bm_brass, ( 0.022, b_y, 0.142), (0.009, 0.010, 0.036), mat_idx=0)
    add_box_subsurf(bm_brass, (-0.006, b_y - 0.003, 0.142), (0.026, 0.005, 0.005), mat_idx=0)

    sub_objs.append(bm_to_subsurf_object(bm_belt, "Torso_BeltStraps", ["Mat_LeatherDark"], subsurf_levels=1))
    sub_objs.append(bm_to_subsurf_object(bm_brass, "Torso_Brass", ["Mat_Brass"], subsurf_levels=0))

    # ---- G) CADERNINHO + 2 FRASCOS BOTANICOS NO BOLSO FRONTAL ----
    nb_pos = Vector((0.036, -0.164, 0.112))
    nb_rot = (0.14, 0.18, -0.22)
    bm_nb = bmesh.new()
    add_box_subsurf(bm_nb, (0, 0, 0), (0.048, 0.014, 0.064), mat_idx=0, cuts=1)
    bmesh.ops.transform(bm_nb, matrix=Matrix.Translation(nb_pos) @ Euler(nb_rot, "XYZ").to_matrix().to_4x4(), verts=bm_nb.verts)
    sub_objs.append(bm_to_subsurf_object(bm_nb, "Torso_NotebookCover", ["Mat_NotebookCover"], subsurf_levels=1))

    bm_pg = bmesh.new()
    add_box_subsurf(bm_pg, (0.002, 0.0, 0.002), (0.044, 0.010, 0.062), mat_idx=0)
    bmesh.ops.transform(bm_pg, matrix=Matrix.Translation(nb_pos) @ Euler(nb_rot, "XYZ").to_matrix().to_4x4(), verts=bm_pg.verts)
    sub_objs.append(bm_to_subsurf_object(bm_pg, "Torso_NotebookPages", ["Mat_NotebookPaper"], subsurf_levels=0))

    vials = [
        ("Cyan",    Vector((-0.022, -0.168, 0.095)), (-0.08, -0.06, 0.0), "Mat_VialCyan", 1.00),
        ("Emerald", Vector((-0.056, -0.160, 0.092)), (-0.10, -0.18, 0.0), "Mat_VialEmerald", 0.90),
    ]
    bm_cork = bmesh.new()
    for vtag, vpos, vrot, vmat, vsc in vials:
        bm_v = bmesh.new()
        vprof = [
            (0.011 * vsc, -0.018 * vsc),
            (0.016 * vsc,  0.000),
            (0.015 * vsc,  0.018 * vsc),
            (0.008 * vsc,  0.028 * vsc),
            (0.008 * vsc,  0.042 * vsc),
            (0.011 * vsc,  0.045 * vsc),
        ]
        v_rings = [[(r * math.cos(2 * math.pi * s / 12), r * math.sin(2 * math.pi * s / 12), z) for s in range(12)] for r, z in vprof]
        add_loft_rings(bm_v, v_rings, mat_idx=0, cap_start=True, cap_end=True)
        vm = Matrix.Translation(vpos) @ Euler(vrot, "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(bm_v, matrix=vm, verts=bm_v.verts)
        sub_objs.append(bm_to_subsurf_object(bm_v, f"Torso_Vial_{vtag}", [vmat], subsurf_levels=1))

        c_verts = add_beveled_cyl(bm_cork, (0, 0, 0.052 * vsc), 0.0065 * vsc, 0.0082 * vsc, 0.014 * vsc, mat_idx=0, segs=10, bevel=0.0015)
        bmesh.ops.transform(bm_cork, matrix=vm, verts=c_verts)

    sub_objs.append(bm_to_subsurf_object(bm_cork, "Torso_VialCorks", ["Mat_Cork"], subsurf_levels=0))

    return join_parts_at_pivot(sub_objs, "Torso", (0.0, 0.0, 0.480))


# =============================================================================
# 3 & 4. BRACOS (LEFT ARM / RIGHT ARM) - OMBRO CONTINUO SUAVE + MANGA + MAO ESCULPIDA!
#    Pivo no ombro integrado ao torso: (sx * 0.162, 0.004, 0.795)
# =============================================================================
def build_arm_part(side_name, sx):
    sub_objs = []

    # ---- A) MANGA OVERSIZED CONTINUA (SEM CALOMBO DE OMBREIRA!) ----
    sleeve_spine = [
        ((-sx * 0.030,  0.000,  0.010), 0.046, 0.048),  # entra fundo e macio no trapezio!
        (( sx * 0.002,  0.000, -0.006), 0.058, 0.060),  # transicao suave do ombro (sem bola saltada!)
        (( sx * 0.030,  0.004, -0.062), 0.058, 0.058),  # braco superior
        (( sx * 0.046,  0.010, -0.132), 0.056, 0.056),  # cotovelo natural
        (( sx * 0.056, -0.008, -0.198), 0.062, 0.061),  # volume oversized antes do punho
        (( sx * 0.060, -0.022, -0.242), 0.059, 0.059),  # prega fofa
        (( sx * 0.062, -0.028, -0.260), 0.042, 0.042),  # entrada no punho
    ]
    bm_sl = bmesh.new()
    pts_s = [Vector(item[0]) for item in sleeve_spine]
    rads_s = [(item[1], item[2]) for item in sleeve_spine]
    add_curved_tube(bm_sl, pts_s, rads_s, mat_idx=0, segs=14, cap_start=True, cap_end=True, flatten_vec=(0.0, 1.0, 0.0))
    sub_objs.append(bm_to_subsurf_object(bm_sl, f"{side_name}_Sleeve", ["Mat_ClothHoodie"], subsurf_levels=2))

    # ---- B) PUNHO CANELADO DOBRADO (Mat_TrimMustard) ----
    wrist_pos = Vector((sx * 0.063, -0.032, -0.274))
    wrist_rot = Euler((0.20, -sx * 0.11, 0.0), "XYZ").to_matrix()

    bm_cuff = bmesh.new()
    cuff_z = [-0.022, -0.014, 0.000, 0.014, 0.022]
    cuff_r = [0.042, 0.047, 0.049, 0.048, 0.043]
    cuff_rings = []
    for cz, cr in zip(cuff_z, cuff_r):
        ring = []
        for s in range(24):
            a = 2.0 * math.pi * s / 24
            rib = 1.028 if (s % 2 == 0) else 0.978
            ring.append(wrist_pos + wrist_rot @ Vector((cr * rib * math.cos(a), cr * rib * math.sin(a), cz)))
        cuff_rings.append(ring)
    add_loft_rings(bm_cuff, cuff_rings, mat_idx=0, cap_start=True, cap_end=True)
    sub_objs.append(bm_to_subsurf_object(bm_cuff, f"{side_name}_Cuff", ["Mat_TrimMustard"], subsurf_levels=1))

    # ---- C) MAO ESCULPIDA REAL (PALMA ACHATADA + POLEGAR SEPARADO + DEDOS CURVADOS!) ----
    hand_origin = wrist_pos + wrist_rot @ Vector((0.0, 0.0, -0.024))
    hand_rot = wrist_rot @ Euler((0.08, sx * 0.05, 0.0), "XYZ").to_matrix()

    def h_pt(lx, ly, lz):
        return hand_origin + hand_rot @ Vector((sx * lx, ly, lz))

    bm_hand = bmesh.new()
    palm_sections = [
        ( 0.016,  0.000,  0.000, 0.025, 0.028,  0.000),
        (-0.004,  0.000,  0.000, 0.021, 0.032,  0.000),
        (-0.026,  0.002, -0.002, 0.018, 0.038,  0.003),
        (-0.048,  0.000, -0.003, 0.016, 0.039,  0.005),
        (-0.068, -0.008, -0.003, 0.014, 0.035,  0.006),
        (-0.084, -0.020, -0.002, 0.011, 0.028,  0.005),
        (-0.092, -0.026, -0.001, 0.007, 0.018,  0.002),
    ]
    hand_rings = []
    for lz, xc, yc, htx, hwy, cp in palm_sections:
        ring = []
        for s in range(12):
            a = 2.0 * math.pi * s / 12
            ca, sa = math.cos(a), math.sin(a)
            px = xc + htx * ca - cp * (1.0 - abs(sa))
            py = yc + hwy * sa
            pz = lz
            if lz < -0.055:
                finger_len = -0.007 * math.exp(-((sa + 0.15) / 0.45) ** 2) + 0.009 * max(0.0, sa - 0.35)
                groove = 0.003 * math.exp(-((sa + 0.45) / 0.12) ** 2)
                pz += finger_len
                px -= groove * (1.0 if ca > 0 else -0.5)
            ring.append(h_pt(px, py, pz))
        hand_rings.append(ring)
    add_loft_rings(bm_hand, hand_rings, mat_idx=0, cap_start=True, cap_end=True)

    thumb_pts = [
        h_pt(-0.004, -0.022, -0.014),
        h_pt(-0.014, -0.038, -0.028),
        h_pt(-0.020, -0.048, -0.046),
        h_pt(-0.022, -0.044, -0.062),
        h_pt(-0.020, -0.036, -0.068),
    ]
    thumb_rads = [(0.016, 0.014), (0.013, 0.012), (0.011, 0.010), (0.009, 0.008), (0.005, 0.005)]
    add_curved_tube(bm_hand, thumb_pts, thumb_rads, mat_idx=0, segs=8, cap_start=True, cap_end=True)

    sub_objs.append(bm_to_subsurf_object(bm_hand, f"{side_name}_Hand", ["Mat_SkinWarm"], subsurf_levels=2))

    return join_parts_at_pivot(sub_objs, side_name, (sx * 0.162, 0.004, 0.795))


# =============================================================================
# 5 & 6. PERNAS (LEFT LEG / RIGHT LEG) - CALCA CARGO CUFFED + TENIS URBANO COM CADARCOS!
#    Pivo exato nos quadris: (sx * 0.092, 0.000, 0.480)
#    Sola do tenis toca EXATAMENTE Z_local = -0.480 => Z_world = 0.0000m!
# =============================================================================
def build_leg_part(side_name, sx):
    sub_objs = []

    # ---- A) CALCA CARGO / JEANS ESTILIZADA (Subsurf 2) ----
    bm_pants = bmesh.new()
    pants_prof = [
        ( 0.032,  0.000,       0.000, 0.062, 0.062),
        ( 0.005,  0.000,       0.000, 0.080, 0.082),
        (-0.070,  0.002 * sx, -0.002, 0.077, 0.079),
        (-0.155,  0.004 * sx, -0.005, 0.068, 0.071),
        (-0.235,  0.005 * sx,  0.002, 0.062, 0.065),
        (-0.310,  0.005 * sx,  0.000, 0.056, 0.058),
        (-0.340,  0.005 * sx,  0.000, 0.054, 0.056),
    ]
    p_rings = []
    for zl, xo, yo, rx, ry in pants_prof:
        ring = []
        for s in range(14):
            a = 2.0 * math.pi * s / 14
            fold = 0.0025 * math.sin(a * 3.0) if abs(zl + 0.155) < 0.04 else 0.0
            ring.append((xo + (rx + fold) * math.cos(a), yo + (ry + fold) * math.sin(a), zl))
        p_rings.append(ring)
    add_loft_rings(bm_pants, p_rings, mat_idx=0, cap_start=True, cap_end=True)

    # Bolso cargo lateral na coxa
    add_box_subsurf(bm_pants, (sx * 0.078, 0.002, -0.105), (0.018, 0.062, 0.074), mat_idx=0, cuts=1)
    add_box_subsurf(bm_pants, (sx * 0.082, 0.002, -0.072), (0.016, 0.066, 0.020), mat_idx=0, cuts=1)
    sub_objs.append(bm_to_subsurf_object(bm_pants, f"{side_name}_Pants", ["Mat_ClothPants"], subsurf_levels=2))

    # ---- B) BARRA DOBRADA (CUFFED) ----
    bm_cuff = bmesh.new()
    cuff_prof = [(-0.332, 0.055, 0.057), (-0.336, 0.064, 0.066), (-0.352, 0.065, 0.067), (-0.366, 0.062, 0.064), (-0.368, 0.052, 0.054)]
    c_rings = [[(0.005 * sx + rx * math.cos(2 * math.pi * s / 16), ry * math.sin(2 * math.pi * s / 16), zl) for s in range(16)] for zl, rx, ry in cuff_prof]
    add_loft_rings(bm_cuff, c_rings, mat_idx=0, cap_start=True, cap_end=True)
    sub_objs.append(bm_to_subsurf_object(bm_cuff, f"{side_name}_PantsCuff", ["Mat_ClothPantsCuff"], subsurf_levels=1))

    # ---- C) MEIA CANELADA ----
    bm_sock = bmesh.new()
    add_beveled_cyl(bm_sock, (0.005 * sx, 0.000, -0.378), 0.047, 0.048, 0.044, mat_idx=0, segs=16, bevel=0.003)
    sub_objs.append(bm_to_subsurf_object(bm_sock, f"{side_name}_Sock", ["Mat_SockCream"], subsurf_levels=1))

    # ---- D) TENIS URBANO ESTILIZADO ----
    def sneaker_outline(ang, scale_w=1.0, scale_l=1.0):
        ca, sa = math.cos(ang), math.sin(ang)
        if sa < 0:
            y = -0.022 + sa * 0.118 * scale_l
            w_mod = 1.06 - 0.14 * ((-sa) ** 3)
            x = ca * 0.062 * scale_w * w_mod
        else:
            y = -0.022 + sa * 0.080 * scale_l
            x = ca * 0.056 * scale_w
        x += sx * 0.006
        return x, y

    # 1) SOLA BRANCA ESPESSA (Z_local = -0.4804 .. -0.448 -> Subsurf crava MinZ = 0.0000!)
    bm_sole = bmesh.new()
    sole_layers = [
        (-0.4803, 0.96, 0.97),
        (-0.4790, 1.01, 1.00),
        (-0.4640, 1.03, 1.02),
        (-0.4500, 1.02, 1.01),
        (-0.4460, 0.98, 0.98),
    ]
    sole_rings = []
    for zl, sw, sl in sole_layers:
        ring = []
        for s in range(20):
            a = 2.0 * math.pi * s / 20
            x, y = sneaker_outline(a, sw, sl)
            ring.append((x, y, zl))
        sole_rings.append(ring)
    add_loft_rings(bm_sole, sole_rings, mat_idx=0, cap_start=True, cap_end=True)
    sub_objs.append(bm_to_subsurf_object(bm_sole, f"{side_name}_SneakerSole", ["Mat_SneakerSole"], subsurf_levels=1))

    # 2) CABEDAL PRINCIPAL (Subsurf 2)
    bm_upper = bmesh.new()
    upper_layers = [
        (-0.452, -0.452, 0.97, 0.97,  0.000),
        (-0.432, -0.436, 0.97, 0.96,  0.000),
        (-0.412, -0.422, 0.92, 0.86,  0.008),
        (-0.394, -0.412, 0.86, 0.72,  0.018),
        (-0.384, -0.406, 0.82, 0.62,  0.024),
    ]
    up_rings = []
    for zb, zf, sw, sl, ysh in upper_layers:
        ring = []
        for s in range(18):
            a = 2.0 * math.pi * s / 18
            sa = math.sin(a)
            x, y = sneaker_outline(a, sw, sl)
            t_front = max(0.0, -sa)
            z = zb * (1.0 - t_front) + zf * t_front
            ankle_dip = 0.010 * (math.cos(a) ** 2) * (1.0 if zb > -0.405 else 0.0)
            ring.append((x, y + ysh * t_front, z - ankle_dip))
        up_rings.append(ring)
    add_loft_rings(bm_upper, up_rings, mat_idx=0, cap_start=True, cap_end=True)
    sub_objs.append(bm_to_subsurf_object(bm_upper, f"{side_name}_SneakerMain", ["Mat_SneakerMain"], subsurf_levels=2))

    # 3) DETALHES 2o TOM: Biqueira + Contraforte + Lingua + Faixa lateral
    cx = sx * 0.006
    bm_acc = bmesh.new()
    add_uv_sphere(bm_acc, (cx, -0.100, -0.434), (0.056, 0.044, 0.025), mat_idx=0, u_segs=14, v_segs=10)
    add_uv_sphere(bm_acc, (cx, 0.042, -0.418), (0.052, 0.024, 0.032), mat_idx=0, u_segs=12, v_segs=8)
    tongue_pts = [(cx, -0.072, -0.414), (cx, -0.056, -0.395), (cx, -0.045, -0.376)]
    add_curved_tube(bm_acc, tongue_pts, [(0.026, 0.008), (0.025, 0.008), (0.021, 0.006)], mat_idx=0, segs=8, flatten_vec=(0.0, 1.0, 0.0))
    for side_s in (-1.0, 1.0):
        stripe_pts = [
            (cx + side_s * 0.054, -0.068, -0.436),
            (cx + side_s * 0.058, -0.022, -0.425),
            (cx + side_s * 0.052,  0.026, -0.412),
        ]
        add_curved_tube(bm_acc, stripe_pts, (0.004, 0.008), mat_idx=0, segs=8)
    sub_objs.append(bm_to_subsurf_object(bm_acc, f"{side_name}_SneakerAccent", ["Mat_SneakerAccent"], subsurf_levels=1))

    # 4) 3 PARES DE CADARCOS CRUZADOS EM X BEM NITIDOS ACIMA DO PEITO DO PE!
    bm_lace = bmesh.new()
    lace_rows = [
        (-0.092, -0.409, 0.030),
        (-0.075, -0.399, 0.028),
        (-0.058, -0.388, 0.026),
    ]
    for ly, lz, hw in lace_rows:
        add_curved_tube(
            bm_lace,
            [(cx - hw, ly + 0.007, lz - 0.004), (cx, ly - 0.002, lz + 0.006), (cx + hw, ly - 0.007, lz - 0.004)],
            0.0042, mat_idx=0, segs=6,
        )
        add_curved_tube(
            bm_lace,
            [(cx + hw, ly + 0.007, lz - 0.004), (cx, ly - 0.002, lz + 0.009), (cx - hw, ly - 0.007, lz - 0.004)],
            0.0042, mat_idx=0, segs=6,
        )
    sub_objs.append(bm_to_subsurf_object(bm_lace, f"{side_name}_SneakerLaces", ["Mat_SneakerLace"], subsurf_levels=0))

    return join_parts_at_pivot(sub_objs, side_name, (sx * 0.092, 0.000, 0.480))


def build_avatar_v3():
    parts = [
        build_torso_part(),
        build_head_part(),
        build_arm_part("LeftArm", 1.0),
        build_arm_part("RightArm", -1.0),
        build_leg_part("LeftLeg", 1.0),
        build_leg_part("RightLeg", -1.0),
    ]
    # Garante MinZ = 0.0000 exato ajustando os vertices das pernas por micro-deslocamento se necessario
    stats = measure_objects(parts)
    dz = -stats["min_blender"][2]
    if abs(dz) > 1e-5:
        for p in parts:
            p.location.z += dz
    return parts


# =============================================================================
# MEDICAO, EXPORTACAO FBX E VALIDACAO ROUND-TRIP
# =============================================================================
def measure_objects(objs):
    deps = bpy.context.evaluated_depsgraph_get()
    min_co = Vector((1e9, 1e9, 1e9))
    max_co = Vector((-1e9, -1e9, -1e9))
    tris = 0
    for obj in objs:
        eval_obj = obj.evaluated_get(deps)
        mesh = eval_obj.to_mesh()
        mesh.calc_loop_triangles()
        tris += len(mesh.loop_triangles)
        for v in mesh.vertices:
            w = obj.matrix_world @ v.co
            min_co.x = min(min_co.x, w.x)
            min_co.y = min(min_co.y, w.y)
            min_co.z = min(min_co.z, w.z)
            max_co.x = max(max_co.x, w.x)
            max_co.y = max(max_co.y, w.y)
            max_co.z = max(max_co.z, w.z)
        eval_obj.to_mesh_clear()
    dims = max_co - min_co
    return {
        "min_blender": [round(min_co.x, 4), round(min_co.y, 4), round(min_co.z, 4)],
        "max_blender": [round(max_co.x, 4), round(max_co.y, 4), round(max_co.z, 4)],
        "dims_m": [round(dims.x, 4), round(dims.y, 4), round(dims.z, 4)],
        "tris": tris,
    }


def export_fbx(objs, filepath):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        object_types={"MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        axis_forward="-Z",
        axis_up="Y",
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=True,
        add_leaf_bones=False,
        path_mode="AUTO",
    )


def validate_fbx_roundtrip(filepath, expected_part_names):
    clear_scene()
    bpy.ops.import_scene.fbx(filepath=filepath)
    imported = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    stats = measure_objects(imported)
    parts_info = {}
    for o in imported:
        parts_info[o.name] = {
            "loc": [round(o.location.x, 4), round(o.location.y, 4), round(o.location.z, 4)],
            "rot_deg": [round(math.degrees(a), 1) for a in o.rotation_euler],
            "mats": [m.name for m in o.data.materials if m is not None],
        }
    ok_names = all(n in parts_info for n in expected_part_names)
    return {
        "imported_count": len(imported),
        "expected_names_ok": ok_names,
        "stats_after_import": stats,
        "parts": parts_info,
    }


# =============================================================================
# ESTUDIO DE RENDERIZACAO (PREVIAS DO AVATAR + ICONES TRANSPARENTES 256x256)
# =============================================================================
def setup_studio(scene, width, height, transparent=False, add_floor=True):
    scene.render.engine = "BLENDER_EEVEE_NEXT"
    scene.eevee.taa_render_samples = 32
    scene.render.resolution_x = width
    scene.render.resolution_y = height
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = transparent
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.image_settings.color_depth = "8"

    vt_items = [i.identifier for i in scene.view_settings.bl_rna.properties["view_transform"].enum_items]
    scene.view_settings.view_transform = "AgX" if "AgX" in vt_items else "Filmic"
    scene.view_settings.exposure = 0.25 if not transparent else 0.35

    world = bpy.data.worlds.new("LoFiStudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = hex_lin("#232030")
    bg.inputs["Strength"].default_value = 0.65 if not transparent else 0.72

    if add_floor and not transparent:
        bm = bmesh.new()
        bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=3.0)
        fmesh = bpy.data.meshes.new("StudioFloorMesh")
        bm.to_mesh(fmesh)
        bm.free()
        floor = bpy.data.objects.new("StudioFloor", fmesh)
        floor.location = (0.0, 0.0, -0.001)
        scene.collection.objects.link(floor)
        fmat = bpy.data.materials.new("StudioFloorMat")
        fmat.use_nodes = True
        nt = fmat.node_tree
        bsdf = nt.nodes.get("Principled BSDF")
        bsdf.inputs["Roughness"].default_value = 0.82
        tc = nt.nodes.new("ShaderNodeTexCoord")
        chk = nt.nodes.new("ShaderNodeTexChecker")
        chk.inputs["Scale"].default_value = 4.0
        chk.inputs["Color1"].default_value = hex_lin("#242030")
        chk.inputs["Color2"].default_value = hex_lin("#2E293D")
        nt.links.new(tc.outputs["Object"], chk.inputs["Vector"])
        nt.links.new(chk.outputs["Color"], bsdf.inputs["Base Color"])
        floor.data.materials.append(fmat)

    key_d = bpy.data.lights.new("KeyWarm", type="AREA")
    key_d.energy = 260.0
    key_d.color = (1.0, 0.86, 0.68)
    key_d.size = 2.6
    key_o = bpy.data.objects.new("KeyWarm", key_d)
    key_o.location = (2.4, -3.2, 3.0)
    key_o.rotation_euler = (Vector((0, 0, 0.65)) - key_o.location).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(key_o)

    fill_d = bpy.data.lights.new("FillCool", type="AREA")
    fill_d.energy = 115.0
    fill_d.color = (0.68, 0.78, 1.0)
    fill_d.size = 3.2
    fill_o = bpy.data.objects.new("FillCool", fill_d)
    fill_o.location = (-2.8, -2.6, 1.8)
    fill_o.rotation_euler = (Vector((0, 0, 0.65)) - fill_o.location).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(fill_o)

    rim_d = bpy.data.lights.new("RimPurple", type="AREA")
    rim_d.energy = 240.0
    rim_d.color = (0.82, 0.48, 1.0)
    rim_d.size = 2.4
    rim_o = bpy.data.objects.new("RimPurple", rim_d)
    rim_o.location = (-1.4, 3.0, 2.6)
    rim_o.rotation_euler = (Vector((0, 0, 0.7)) - rim_o.location).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(rim_o)

    cam_d = bpy.data.cameras.new("PreviewCam")
    cam_d.lens = 68.0
    cam_o = bpy.data.objects.new("PreviewCam", cam_d)
    scene.collection.objects.link(cam_o)
    scene.camera = cam_o
    return cam_o


def aim_cam_target(cam_o, target, azim_deg, elev_deg, dist):
    az = math.radians(azim_deg)
    el = math.radians(elev_deg)
    dir_v = Vector((math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el)))
    cam_o.location = Vector(target) + dir_v * dist
    cam_o.rotation_euler = (Vector(target) - cam_o.location).to_track_quat("-Z", "Y").to_euler()


def render_rgba(scene, tmp_png):
    scene.render.filepath = tmp_png
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(tmp_png)
    w, h = img.size[0], img.size[1]
    arr = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(arr)
    bpy.data.images.remove(img)
    return arr.reshape((h, w, 4))


def save_grid(tiles, cols, rows, out_path, gap=8, checker_bg=False):
    th, tw, _ = tiles[0].shape
    out_w = cols * tw + (cols + 1) * gap
    out_h = rows * th + (rows + 1) * gap
    canvas = np.zeros((out_h, out_w, 4), dtype=np.float32)
    canvas[:, :, 0] = 0.055
    canvas[:, :, 1] = 0.048
    canvas[:, :, 2] = 0.082
    canvas[:, :, 3] = 1.0

    if checker_bg:
        yy, xx = np.mgrid[0:th, 0:tw]
        chk = ((xx // 16) + (yy // 16)) % 2
        bg_tile = np.zeros((th, tw, 4), dtype=np.float32)
        bg_tile[:, :, 0] = np.where(chk == 0, 0.14, 0.20)
        bg_tile[:, :, 1] = np.where(chk == 0, 0.13, 0.18)
        bg_tile[:, :, 2] = np.where(chk == 0, 0.19, 0.26)
        bg_tile[:, :, 3] = 1.0

    for idx, tile in enumerate(tiles):
        r = idx // cols
        c = idx % cols
        y0 = out_h - (r + 1) * (th + gap)
        x0 = gap + c * (tw + gap)
        if checker_bg:
            alpha = tile[:, :, 3:4]
            comp = tile[:, :, :3] * alpha + bg_tile[:, :, :3] * (1.0 - alpha)
            canvas[y0:y0 + th, x0:x0 + tw, :3] = comp
            canvas[y0:y0 + th, x0:x0 + tw, 3] = 1.0
        else:
            canvas[y0:y0 + th, x0:x0 + tw, :] = tile

    img = bpy.data.images.new("GridOut", width=out_w, height=out_h, alpha=True)
    img.pixels.foreach_set(canvas.ravel())
    img.filepath_raw = out_path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def render_avatar_validation_sheet(fbx_path, out_png):
    """Importa o FBX exportado e renderiza 8 vistas + close-ups."""
    clear_scene()
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    cam = setup_studio(bpy.context.scene, width=560, height=560, transparent=False, add_floor=True)
    tmp_png = os.path.join(tempfile.gettempdir(), "avatar_v3_tile.png")

    shots = [
        ((0.00, -0.02, 1.11),   0.0,   4.0, 1.10, 85.0),  # 1) Close Rosto Frente
        ((0.00, -0.01, 1.11), -32.0,  10.0, 1.16, 85.0),  # 2) Close Rosto 3/4
        ((0.00,  0.00, 0.67),   0.0,   6.0, 2.85, 65.0),  # 3) Corpo Inteiro Frente
        ((0.00,  0.00, 0.67), -36.0,  22.0, 2.95, 65.0),  # 4) Corpo Inteiro 3/4 Isometrico
        ((0.00,  0.00, 0.67), -90.0,   6.0, 2.85, 65.0),  # 5) Perfil Lateral
        ((0.00,  0.00, 0.67), 180.0,   8.0, 2.85, 65.0),  # 6) Costas
        ((0.06, -0.04, 0.58), -26.0,  10.0, 1.25, 85.0),  # 7) Close Maos + Avental + Frascos
        ((0.00, -0.02, 0.14), -34.0,  18.0, 1.02, 85.0),  # 8) Close Tenis + Cadarcos + Barra
    ]

    tiles = []
    for target, az, el, dist, lens in shots:
        cam.data.lens = lens
        aim_cam_target(cam, target, az, el, dist)
        tiles.append(render_rgba(bpy.context.scene, tmp_png))

    save_grid(tiles, cols=4, rows=2, out_path=out_png, gap=8, checker_bg=False)
    if os.path.exists(tmp_png):
        os.remove(tmp_png)


# =============================================================================
# ENTREGA 2 — 13 ICONES PNG TRANSPARENTES (256x256) DOS MOVEIS
# =============================================================================
def frame_ortho_camera_exact(cam_o, mesh_objs, azim_deg=-38.0, elev_deg=33.0, fill_fraction=0.82):
    """Enquadra camera ortografica projetando TODOS os vertices -> exatamente ~82% do quadro, zero corte!"""
    deps = bpy.context.evaluated_depsgraph_get()
    world_pts = []
    for obj in mesh_objs:
        ev = obj.evaluated_get(deps)
        mesh = ev.to_mesh()
        mw = obj.matrix_world
        for v in mesh.vertices:
            world_pts.append(mw @ v.co)
        ev.to_mesh_clear()

    if not world_pts:
        return

    az = math.radians(azim_deg)
    el = math.radians(elev_deg)
    cam_dir = Vector((math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el))).normalized()

    approx_center = sum(world_pts, Vector()) / len(world_pts)
    cam_o.data.type = "ORTHO"
    cam_o.location = approx_center + cam_dir * 8.0
    cam_o.rotation_euler = (-cam_dir).to_track_quat("-Z", "Y").to_euler()
    bpy.context.view_layer.update()

    inv_cam = cam_o.matrix_world.inverted()
    xs, ys = [], []
    for wp in world_pts:
        lp = inv_cam @ wp
        xs.append(lp.x)
        ys.append(lp.y)

    min_x, max_x = min(xs), max(xs)
    min_y, max_y = min(ys), max(ys)
    span_x = max_x - min_x
    span_y = max_y - min_y
    cx_cam = 0.5 * (min_x + max_x)
    cy_cam = 0.5 * (min_y + max_y)

    right_w = cam_o.matrix_world.to_3x3() @ Vector((1.0, 0.0, 0.0))
    up_w = cam_o.matrix_world.to_3x3() @ Vector((0.0, 1.0, 0.0))
    cam_o.location += right_w * cx_cam + up_w * cy_cam
    cam_o.data.ortho_scale = max(span_x, span_y, 0.1) / fill_fraction
    cam_o.data.clip_start = 0.05
    cam_o.data.clip_end = 100.0
    bpy.context.view_layer.update()


def generate_13_furniture_icons():
    icon_report = []
    tiles_for_contact = []

    for fbx_name, icon_name in ICON_MAPPING:
        fbx_path = os.path.join(OUT_MODELS_DIR, fbx_name)
        out_icon = os.path.join(OUT_ICONS_DIR, icon_name)
        if not os.path.exists(fbx_path):
            raise FileNotFoundError(f"FBX nao encontrado: {fbx_path}")

        clear_scene()
        bpy.ops.import_scene.fbx(filepath=fbx_path)
        meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]

        cam = setup_studio(bpy.context.scene, width=256, height=256, transparent=True, add_floor=False)
        frame_ortho_camera_exact(cam, meshes, azim_deg=-38.0, elev_deg=33.0, fill_fraction=0.82)

        stats = measure_objects(meshes)
        dims = Vector(stats["dims_m"])
        center = (Vector(stats["min_blender"]) + Vector(stats["max_blender"])) * 0.5
        sc = max(dims.length, 0.6)
        for obj in bpy.context.scene.objects:
            if obj.type == "LIGHT":
                if obj.name == "KeyWarm":
                    obj.location = center + Vector((1.8, -2.4, 2.4)) * sc
                    obj.data.energy = 150.0 * (sc ** 2)
                elif obj.name == "FillCool":
                    obj.location = center + Vector((-2.4, -1.8, 1.4)) * sc
                    obj.data.energy = 80.0 * (sc ** 2)
                elif obj.name == "RimPurple":
                    obj.location = center + Vector((-1.2, 2.5, 2.1)) * sc
                    obj.data.energy = 165.0 * (sc ** 2)
                obj.rotation_euler = (center - obj.location).to_track_quat("-Z", "Y").to_euler()

        bpy.context.scene.render.filepath = out_icon
        bpy.ops.render.render(write_still=True)

        img = bpy.data.images.load(out_icon)
        w, h = img.size[0], img.size[1]
        arr = np.empty(w * h * 4, dtype=np.float32)
        img.pixels.foreach_get(arr)
        bpy.data.images.remove(img)
        rgba = arr.reshape((h, w, 4))
        tiles_for_contact.append(rgba)

        alpha = rgba[:, :, 3]
        border_max_alpha = float(max(
            alpha[0, :].max(), alpha[-1, :].max(), alpha[:, 0].max(), alpha[:, -1].max()
        ))
        ys_nz, xs_nz = np.where(alpha > 0.05)
        cov_w = float((xs_nz.max() - xs_nz.min() + 1) / w) if len(xs_nz) else 0.0
        cov_h = float((ys_nz.max() - ys_nz.min() + 1) / h) if len(ys_nz) else 0.0
        icon_report.append({
            "fbx": fbx_name,
            "icon": icon_name,
            "size": [w, h],
            "border_max_alpha": round(border_max_alpha, 4),
            "coverage_wh": [round(cov_w, 3), round(cov_h, 3)],
            "clipped": border_max_alpha > 0.05,
        })
        print(f"[ICON] {fbx_name} -> {icon_name} | cov=({cov_w:.2f}, {cov_h:.2f}) | border_a={border_max_alpha:.3f}")

    empty_tile = np.zeros((256, 256, 4), dtype=np.float32)
    while len(tiles_for_contact) < 15:
        tiles_for_contact.append(empty_tile)

    contact_path = os.path.join(OUT_PREVIEWS_DIR, "Icones_13_Moveis_Contato.png")
    save_grid(tiles_for_contact, cols=5, rows=3, out_path=contact_path, gap=10, checker_bg=True)
    return icon_report, contact_path


# =============================================================================
# MAIN
# =============================================================================
def main():
    mode = "all"
    if "--" in sys.argv:
        args = sys.argv[sys.argv.index("--") + 1:]
        if "--only" in args:
            idx = args.index("--only")
            if idx + 1 < len(args):
                mode = args[idx + 1].lower()

    report = {}

    if mode in ("all", "avatar"):
        clear_scene()
        parts = build_avatar_v3()
        pre_stats = measure_objects(parts)
        fbx_out = os.path.join(OUT_MODELS_DIR, "AvatarAlquimista_LoFi.fbx")
        export_fbx(parts, fbx_out)
        rt = validate_fbx_roundtrip(
            fbx_out, ["Head", "Torso", "LeftArm", "RightArm", "LeftLeg", "RightLeg"]
        )
        preview_out = os.path.join(OUT_PREVIEWS_DIR, "AvatarV3_Closeups_e_Vistas.png")
        render_avatar_validation_sheet(fbx_out, preview_out)
        report["avatar_v3"] = {
            "fbx": fbx_out,
            "preview": preview_out,
            "pre_export": pre_stats,
            "roundtrip": rt,
        }
        print("[AVATAR V3] Exportado:", fbx_out)
        print("[AVATAR V3] Pre-export:", json.dumps(pre_stats))
        print("[AVATAR V3] Round-trip:", json.dumps(rt["stats_after_import"]), "names_ok=", rt["expected_names_ok"])

    if mode in ("all", "icons"):
        icon_rep, contact_out = generate_13_furniture_icons()
        report["icons_13"] = {
            "out_dir": OUT_ICONS_DIR,
            "contact_sheet": contact_out,
            "items": icon_rep,
        }
        print("[ICONS 13] Folha de contato:", contact_out)

    rep_path = os.path.join(OUT_PREVIEWS_DIR, "relatorio_avatar_v3_e_icones.json")
    with open(rep_path, "w", encoding="utf-8") as f:
        json.dump(report, f, indent=2, ensure_ascii=False)
    print("[OK] Relatorio salvo em:", rep_path)


if __name__ == "__main__":
    main()
