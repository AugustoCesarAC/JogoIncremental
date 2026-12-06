# -*- coding: utf-8 -*-
"""
Gerador da 1ª Leva de Arte 3D — Stylized Lo-Fi Diorama (Mid-Poly Chanfrado)
Projeto: Alquimista Urbano Lo-Fi (JogoIncremental)
Engine destino: Unity 6000.4 URP (Resources/Art/Models/*.fbx)

Convenções técnicas:
- 1 unidade = 1 metro (grade 1,0 m do Porão).
- Pivô na base (0, 0, 0) no centro da pegada; frente em -Y no Blender (+Z na Unity).
- Exportação FBX: axis_forward='-Z', axis_up='Y', use_mesh_modifiers=True,
  apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True.
- Materiais Principled BSDF puros (cores ricas + roughness/metallic + emissão suave).
- Renderiza prévias PNG em Tools/Blender/Previas/ para validação visual obrigatória.
"""

import json
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector

# =============================================================================
# CAMINHOS DE SAÍDA
# =============================================================================
SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
OUT_MODELS_DIR = os.path.join(PROJECT_ROOT, "Assets", "_Game", "Resources", "Art", "Models")
OUT_PREVIEWS_DIR = os.path.join(SCRIPT_DIR, "Previas")

os.makedirs(OUT_MODELS_DIR, exist_ok=True)
os.makedirs(OUT_PREVIEWS_DIR, exist_ok=True)


# =============================================================================
# PALETA DE MATERIAIS STYLIZED LO-FI (PRINCIPLED BSDF)
# =============================================================================
def srgb_to_linear(c):
    if c <= 0.04045:
        return c / 12.92
    return ((c + 0.055) / 1.055) ** 2.4


def hex_lin(hex_str):
    h = hex_str.lstrip("#")
    r = srgb_to_linear(int(h[0:2], 16) / 255.0)
    g = srgb_to_linear(int(h[2:4], 16) / 255.0)
    b = srgb_to_linear(int(h[4:6], 16) / 255.0)
    return (r, g, b, 1.0)


MATERIAL_SPECS = {
    # Terracota & Terra
    "Mat_Terracotta":       dict(color="#C96442", rough=0.66, metal=0.00),
    "Mat_TerracottaDark":   dict(color="#944329", rough=0.72, metal=0.00),
    "Mat_RichSoil":         dict(color="#3B2618", rough=0.92, metal=0.00),
    "Mat_SoilPebble":       dict(color="#5C4433", rough=0.84, metal=0.00),

    # Madeiras Lo-Fi quentes
    "Mat_WarmWood":         dict(color="#8A5634", rough=0.52, metal=0.00),
    "Mat_DarkWood":         dict(color="#4F301D", rough=0.58, metal=0.00),
    "Mat_LightWood":        dict(color="#B87E4E", rough=0.48, metal=0.00),

    # Metais (Latão, Cobre, Aço Escuro, Inox)
    "Mat_Brass":            dict(color="#D9A74A", rough=0.28, metal=0.88),
    "Mat_Copper":           dict(color="#D67647", rough=0.26, metal=0.90),
    "Mat_DarkSteel":        dict(color="#2D323E", rough=0.40, metal=0.76),
    "Mat_BrushedSteel":     dict(color="#9DA6B2", rough=0.30, metal=0.86),
    "Mat_UvHood":           dict(color="#423659", rough=0.36, metal=0.50),

    # Pedra, Borracha, Cerâmica, Alimentos
    "Mat_SlateStone":       dict(color="#343844", rough=0.45, metal=0.10),
    "Mat_MatRubber":        dict(color="#20232B", rough=0.84, metal=0.00),
    "Mat_CreamCeramic":     dict(color="#DFD2BC", rough=0.38, metal=0.00),
    "Mat_KraftPouch":       dict(color="#C9A87C", rough=0.68, metal=0.00),
    "Mat_Brownie":          dict(color="#4A2517", rough=0.78, metal=0.00),
    "Mat_ButterGold":       dict(color="#F2C94C", rough=0.22, metal=0.05),

    # Vidros & Emissivos Neon Suave Lo-Fi
    "Mat_UvGlow":           dict(color="#C66BFF", rough=0.18, metal=0.00, emit="#B44CFF", emit_str=4.2),
    "Mat_AmberGlow":        dict(color="#FFB042", rough=0.20, metal=0.00, emit="#FF9624", emit_str=3.2),
    "Mat_AmberGlass":       dict(color="#E89A2C", rough=0.12, metal=0.05, emit="#B56510", emit_str=0.65, coat=0.8),
    "Mat_CyanScreen":       dict(color="#3CD6E8", rough=0.18, metal=0.00, emit="#2CC9DE", emit_str=2.4),
    "Mat_VialCyan":         dict(color="#3CE0D8", rough=0.14, metal=0.05, emit="#1EA8A2", emit_str=0.70, coat=0.7),
    "Mat_VialViolet":       dict(color="#B66BFF", rough=0.14, metal=0.05, emit="#7E35CC", emit_str=0.70, coat=0.7),
    "Mat_VialEmerald":      dict(color="#4AE07A", rough=0.14, metal=0.05, emit="#1EA64A", emit_str=0.70, coat=0.7),

    # Avatar Alquimista Lo-Fi
    "Mat_ClothHoodie":      dict(color="#433D61", rough=0.84, metal=0.00),
    "Mat_ClothHoodieTrim":  dict(color="#D99B38", rough=0.80, metal=0.00),
    "Mat_LeatherApron":     dict(color="#8C4E2B", rough=0.60, metal=0.00),
    "Mat_ClothPants":       dict(color="#292D3B", rough=0.86, metal=0.00),
    "Mat_LeatherBoots":     dict(color="#4D2B1B", rough=0.54, metal=0.00),
    "Mat_BootSole":         dict(color="#1C1A1D", rough=0.78, metal=0.00),
    "Mat_BeanieTerracotta": dict(color="#CC5539", rough=0.86, metal=0.00),
    "Mat_SkinWarm":         dict(color="#E5B896", rough=0.60, metal=0.00),
    "Mat_EyesDark":         dict(color="#18151C", rough=0.18, metal=0.00),
}


def get_material(name):
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    spec = MATERIAL_SPECS[name]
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


class MatPaletteHelper:
    """Gerencia índices de materiais dentro de um único bmesh/objeto."""

    def __init__(self):
        self.names = []
        self.index_by_name = {}

    def idx(self, mat_name):
        if mat_name not in self.index_by_name:
            self.index_by_name[mat_name] = len(self.names)
            self.names.append(mat_name)
        return self.index_by_name[mat_name]

    def materials(self):
        return [get_material(n) for n in self.names]


# =============================================================================
# HELPERS DE MODELAGEM MID-POLY CHANFRADA (BMESH)
# =============================================================================
def _apply_transform_and_mat(bm, geom_verts, mat_idx, center=(0, 0, 0), rot_euler=None):
    valid_verts = [v for v in geom_verts if v.is_valid]
    mat = Matrix.Translation(Vector(center))
    if rot_euler is not None:
        mat = mat @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=mat, verts=valid_verts)
    vert_set = set(valid_verts)
    for f in bm.faces:
        if all(v in vert_set for v in f.verts):
            f.material_index = mat_idx


def add_beveled_box(bm, center, size, mat_idx, bevel=0.012, segs=2, rot_euler=None):
    sx, sy, sz = size
    res = bmesh.ops.create_cube(bm, size=1.0)
    verts = res["verts"]
    scale_mat = Matrix.Diagonal((sx, sy, sz, 1.0))
    bmesh.ops.transform(bm, matrix=scale_mat, verts=verts)

    max_bevel = min(sx, sy, sz) * 0.38
    b_amt = min(bevel, max_bevel)
    if b_amt > 0.0005:
        vert_set = set(verts)
        edges = [e for e in bm.edges if e.verts[0] in vert_set and e.verts[1] in vert_set]
        bev = bmesh.ops.bevel(
            bm,
            geom=edges,
            offset=b_amt,
            offset_type="OFFSET",
            segments=segs,
            profile=0.5,
            affect="EDGES",
            clamp_overlap=True,
        )
        verts = list(set(verts) | set(bev["verts"]))

    verts = [v for v in verts if v.is_valid]
    _apply_transform_and_mat(bm, verts, mat_idx, center=center, rot_euler=rot_euler)
    return verts


def add_beveled_cyl(bm, center, r_bot, r_top, height, mat_idx, segs=24, bevel=0.008, bev_segs=2, rot_euler=None):
    res = bmesh.ops.create_cone(
        bm,
        cap_ends=True,
        cap_tris=False,
        segments=segs,
        radius1=r_bot,
        radius2=r_top,
        depth=height,
    )
    verts = res["verts"]
    max_b = min(r_bot, r_top, height * 0.4) * 0.45
    b_amt = min(bevel, max_b)
    if b_amt > 0.0005:
        vert_set = set(verts)
        cap_edges = []
        for e in bm.edges:
            if e.verts[0] in vert_set and e.verts[1] in vert_set:
                if abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-4:
                    cap_edges.append(e)
        if cap_edges:
            bev = bmesh.ops.bevel(
                bm,
                geom=cap_edges,
                offset=b_amt,
                offset_type="OFFSET",
                segments=bev_segs,
                profile=0.5,
                affect="EDGES",
                clamp_overlap=True,
            )
            verts = list(set(verts) | set(bev["verts"]))

    verts = [v for v in verts if v.is_valid]
    _apply_transform_and_mat(bm, verts, mat_idx, center=center, rot_euler=rot_euler)
    return verts


def add_lathe(bm, profile_rz, mat_idx, segs=32, center=(0, 0, 0), rot_euler=None, closed_loop=True):
    """Cria sólido de revolução a partir de pontos (r, z). Suporta objetos ocos com parede real!"""
    rings = []
    all_verts = []
    for r, z in profile_rz:
        if r <= 1e-5:
            v = bm.verts.new((0.0, 0.0, z))
            rings.append([v])
            all_verts.append(v)
        else:
            ring = []
            for s in range(segs):
                ang = (2.0 * math.pi * s) / segs
                v = bm.verts.new((r * math.cos(ang), r * math.sin(ang), z))
                ring.append(v)
                all_verts.append(v)
            rings.append(ring)

    n = len(rings)
    pair_count = n if closed_loop else n - 1
    for i in range(pair_count):
        r0 = rings[i]
        r1 = rings[(i + 1) % n]
        if len(r0) == 1 and len(r1) == 1:
            continue
        elif len(r0) == 1:
            v0 = r0[0]
            for s in range(segs):
                s_next = (s + 1) % segs
                try:
                    f = bm.faces.new((v0, r1[s], r1[s_next]))
                    f.material_index = mat_idx
                except ValueError:
                    pass
        elif len(r1) == 1:
            v1 = r1[0]
            for s in range(segs):
                s_next = (s + 1) % segs
                try:
                    f = bm.faces.new((r0[s], v1, r0[s_next]))
                    f.material_index = mat_idx
                except ValueError:
                    pass
        else:
            for s in range(segs):
                s_next = (s + 1) % segs
                try:
                    f = bm.faces.new((r0[s], r0[s_next], r1[s_next], r1[s]))
                    f.material_index = mat_idx
                except ValueError:
                    pass

    _apply_transform_and_mat(bm, all_verts, mat_idx, center=center, rot_euler=rot_euler)
    return all_verts


def add_ellipsoid(bm, center, radii, mat_idx, u_segs=20, v_segs=14, rot_euler=None):
    res = bmesh.ops.create_uvsphere(bm, u_segments=u_segs, v_segments=v_segs, radius=1.0)
    verts = res["verts"]
    rx, ry, rz = radii
    bmesh.ops.transform(bm, matrix=Matrix.Diagonal((rx, ry, rz, 1.0)), verts=verts)
    _apply_transform_and_mat(bm, verts, mat_idx, center=center, rot_euler=rot_euler)
    return verts


def add_tube_path(bm, points, radius, mat_idx, segs=12, cap_ends=True):
    """Varredura tubular limpa ao longo de uma polilinha 3D (parallel transport)."""
    pts = [Vector(p) for p in points]
    if len(pts) < 2:
        return []

    tangents = []
    for i in range(len(pts)):
        if i == 0:
            t = (pts[1] - pts[0]).normalized()
        elif i == len(pts) - 1:
            t = (pts[-1] - pts[-2]).normalized()
        else:
            t = ((pts[i + 1] - pts[i]).normalized() + (pts[i] - pts[i - 1]).normalized())
            if t.length < 1e-6:
                t = (pts[i + 1] - pts[i]).normalized()
            else:
                t.normalize()
        tangents.append(t)

    ref = Vector((0.0, 0.0, 1.0))
    if abs(tangents[0].dot(ref)) > 0.92:
        ref = Vector((1.0, 0.0, 0.0))
    normal = tangents[0].cross(ref).normalized()
    binormal = tangents[0].cross(normal).normalized()

    rings = []
    all_verts = []
    for i, p in enumerate(pts):
        if i > 0:
            rot_axis = tangents[i - 1].cross(tangents[i])
            if rot_axis.length > 1e-6:
                ang = tangents[i - 1].angle(tangents[i])
                rot_m = Matrix.Rotation(ang, 3, rot_axis.normalized())
                normal = (rot_m @ normal).normalized()
            binormal = tangents[i].cross(normal).normalized()
        ring = []
        for s in range(segs):
            ang = (2.0 * math.pi * s) / segs
            offset = (math.cos(ang) * normal + math.sin(ang) * binormal) * radius
            v = bm.verts.new(p + offset)
            ring.append(v)
            all_verts.append(v)
        rings.append(ring)

    for i in range(len(rings) - 1):
        r0 = rings[i]
        r1 = rings[i + 1]
        for s in range(segs):
            sn = (s + 1) % segs
            f = bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
            f.material_index = mat_idx

    if cap_ends:
        f0 = bm.faces.new(list(reversed(rings[0])))
        f0.material_index = mat_idx
        f1 = bm.faces.new(rings[-1])
        f1.material_index = mat_idx

    return all_verts


def add_capsule_between(bm, p0, p1, r0, r1, mat_idx, segs=18):
    """Cria segmento arredondado/orgânico (tronco, braço, perna, cabo) de p0 até p1."""
    v0 = Vector(p0)
    v1 = Vector(p1)
    vec = v1 - v0
    length = vec.length
    if length < 1e-5:
        return add_ellipsoid(bm, v0, (r0, r0, r0), mat_idx, u_segs=segs, v_segs=10)

    # Perfil de cápsula no eixo Z de 0 até length
    prof = []
    hemi_steps = 5
    for k in range(hemi_steps + 1):
        a = -math.pi * 0.5 + (math.pi * 0.5) * (k / hemi_steps)
        prof.append((r0 * math.cos(a), r0 * math.sin(a)))
    for k in range(hemi_steps + 1):
        a = (math.pi * 0.5) * (k / hemi_steps)
        prof.append((r1 * math.cos(a), length + r1 * math.sin(a)))

    quat = Vector((0, 0, 1)).rotation_difference(vec.normalized())
    return add_lathe(bm, prof, mat_idx, segs=segs, center=v0, rot_euler=quat.to_euler("XYZ"), closed_loop=False)


def add_box_uv(bm, scale=1.0):
    uv_layer = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in f.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                u, v = co.x, co.y
            elif ax >= ay and ax >= az:
                u, v = co.y, co.z
            else:
                u, v = co.x, co.z
            loop[uv_layer].uv = (u * scale, v * scale)


def finalize_mesh_object(name, bm, palette, location=(0, 0, 0), smooth_angle_deg=40.0, weighted_normal=True):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    add_box_uv(bm, scale=1.0)

    angle_rad = math.radians(smooth_angle_deg)
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        if len(e.link_faces) == 2:
            e.smooth = e.calc_face_angle(0.0) <= angle_rad
        else:
            e.smooth = False

    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    for mat in palette.materials():
        mesh.materials.append(mat)

    obj = bpy.data.objects.new(name, mesh)
    obj.location = Vector(location)
    bpy.context.collection.objects.link(obj)

    if weighted_normal:
        mod = obj.modifiers.new(name="WeightedNormal", type="WEIGHTED_NORMAL")
        mod.keep_sharp = True
        mod.weight = 50

    return obj


# =============================================================================
# 1. VASO DE BARRO LO-FI (1x1, ~0.64m larg x 0.48m alt)
# =============================================================================
def build_vaso_barro():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_clay = pal.idx("Mat_Terracotta")
    m_clay_dark = pal.idx("Mat_TerracottaDark")
    m_soil = pal.idx("Mat_RichSoil")
    m_pebble = pal.idx("Mat_SoilPebble")

    # Pratinho de barro com base exata em Z = 0.00 e recuo interno
    saucer_prof = [
        (0.000, 0.000),
        (0.265, 0.000),
        (0.285, 0.008),
        (0.312, 0.048),
        (0.310, 0.056),
        (0.296, 0.058),
        (0.282, 0.052),
        (0.258, 0.024),
        (0.000, 0.024),
    ]
    add_lathe(bm, saucer_prof, m_clay_dark, segs=36, closed_loop=False)

    # Vaso terracota cônico OCO por cima, borda grossa chanfrada + friso decorativo
    pot_prof = [
        (0.000, 0.022),
        (0.195, 0.022),
        (0.205, 0.032),
        (0.245, 0.190),
        (0.275, 0.345),
        (0.288, 0.358),  # anel decorativo inferior
        (0.288, 0.372),
        (0.278, 0.382),
        (0.312, 0.398),  # início do colarinho/borda grossa saliente
        (0.320, 0.412),
        (0.320, 0.468),
        (0.308, 0.480),  # topo chanfrado (Z = 0.480m exato)
        (0.272, 0.480),
        (0.260, 0.468),
        (0.254, 0.415),  # parede interna descendo (OCO!)
        (0.238, 0.365),
        (0.000, 0.365),
    ]
    add_lathe(bm, pot_prof, m_clay, segs=36, closed_loop=False)

    # Terra orgânica escura recuada (topo ~0.432m, 5cm abaixo da borda de 0.48m)
    soil_rings = 7
    soil_segs = 32
    max_r = 0.256
    base_z = 0.386
    ring_verts = []
    center_v = bm.verts.new((0.0, 0.0, 0.434))
    all_soil_verts = [center_v]
    for r_i in range(1, soil_rings + 1):
        t = (r_i / soil_rings) ** 1.15
        rad = max_r * t
        ring = []
        for s in range(soil_segs):
            ang = (2.0 * math.pi * s) / soil_segs
            dome = (1.0 - t * t) * 0.024
            # Leve ondulação orgânica suave (zero pinçamento no centro!)
            ripple = 0.004 * math.sin(ang * 3.0 + t * 3.5) * math.cos(ang * 4.0 - t * 2.0) * t * (1.0 - 0.55 * t)
            z = base_z + 0.022 + dome + ripple
            v = bm.verts.new((rad * math.cos(ang), rad * math.sin(ang), z))
            ring.append(v)
            all_soil_verts.append(v)
        ring_verts.append(ring)

    # Faces da terra
    for s in range(soil_segs):
        sn = (s + 1) % soil_segs
        f = bm.faces.new((center_v, ring_verts[0][s], ring_verts[0][sn]))
        f.material_index = m_soil
    for r_i in range(len(ring_verts) - 1):
        r0 = ring_verts[r_i]
        r1 = ring_verts[r_i + 1]
        for s in range(soil_segs):
            sn = (s + 1) % soil_segs
            f = bm.faces.new((r0[s], r1[s], r1[sn], r0[sn]))
            f.material_index = m_soil

    # 7 torrões/pedrinhas sutis descansando na terra (sem invadir o centro da planta!)
    pebble_coords = [
        (0.14, 0.08, 0.422, (0.024, 0.018, 0.012)),
        (-0.12, 0.13, 0.420, (0.020, 0.025, 0.011)),
        (-0.16, -0.06, 0.421, (0.026, 0.019, 0.013)),
        (0.09, -0.15, 0.420, (0.022, 0.017, 0.010)),
        (0.18, -0.05, 0.416, (0.018, 0.015, 0.010)),
        (-0.04, 0.18, 0.415, (0.021, 0.016, 0.011)),
        (0.03, -0.18, 0.415, (0.017, 0.019, 0.009)),
    ]
    for px, py, pz, pr in pebble_coords:
        add_ellipsoid(bm, (px, py, pz), pr, m_pebble, u_segs=10, v_segs=8, rot_euler=(0.2, -0.15, px * 6.0))

    obj = finalize_mesh_object("VasoBarro_LoFi", bm, pal, smooth_angle_deg=42.0, weighted_normal=False)
    return [obj]


# =============================================================================
# 2. LUMINÁRIA UV DE 4 HASTES (1x1, 0.86x0.86m, 1.54m alt, centro 100% livre!)
# =============================================================================
def build_luminaria_uv():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_steel = pal.idx("Mat_DarkSteel")
    m_brass = pal.idx("Mat_Brass")
    m_hood = pal.idx("Mat_UvHood")
    m_uv = pal.idx("Mat_UvGlow")
    m_cyan = pal.idx("Mat_CyanScreen")

    c = 0.382  # centro das 4 hastes -> sapatas 0.096 => largura total 0.860m!
    corners = [(-c, -c), (c, -c), (-c, c), (c, c)]

    # 4 sapatas no piso + 4 hastes finas subindo até Z = 1.455 + colares de latão
    for cx, cy in corners:
        # Sapata chanfrada no piso (Z = 0.00..0.036)
        add_beveled_box(bm, (cx, cy, 0.018), (0.096, 0.096, 0.036), m_steel, bevel=0.008, segs=2)
        # Colarinho de latão no pé da haste
        add_beveled_cyl(bm, (cx, cy, 0.052), 0.028, 0.024, 0.036, m_brass, segs=18, bevel=0.004)
        # Tubo inferior da haste (Z = 0.06..0.80)
        add_beveled_cyl(bm, (cx, cy, 0.430), 0.019, 0.019, 0.740, m_steel, segs=16, bevel=0.002)
        # Anel de ajuste telescópico em latão (Z = 0.80)
        add_beveled_cyl(bm, (cx, cy, 0.800), 0.025, 0.025, 0.044, m_brass, segs=18, bevel=0.004)
        # Tubo superior da haste (Z = 0.81..1.455)
        add_beveled_cyl(bm, (cx, cy, 1.132), 0.016, 0.016, 0.646, m_steel, segs=16, bevel=0.002)
        # Junção de canto superior (bloco chanfrado)
        add_beveled_box(bm, (cx, cy, 1.460), (0.052, 0.052, 0.052), m_steel, bevel=0.007, segs=2)

    # Moldura superior perimetral em Z = 1.460 (conectando os 4 cantos)
    span = c * 2.0
    add_beveled_box(bm, (0.0, -c, 1.460), (span, 0.034, 0.036), m_steel, bevel=0.006, segs=2)
    add_beveled_box(bm, (0.0,  c, 1.460), (span, 0.034, 0.036), m_steel, bevel=0.006, segs=2)
    add_beveled_box(bm, (-c, 0.0, 1.460), (0.034, span, 0.036), m_steel, bevel=0.006, segs=2)
    add_beveled_box(bm, ( c, 0.0, 1.460), (0.034, span, 0.036), m_steel, bevel=0.006, segs=2)

    # 8 pequenas mãos-francesas nos cantos superiores (sem invadir o vão central!)
    for cx, cy in corners:
        sx = -1.0 if cx > 0 else 1.0
        sy = -1.0 if cy > 0 else 1.0
        add_tube_path(bm, [(cx, cy, 1.32), (cx + sx * 0.13, cy, 1.46)], 0.009, m_steel, segs=10)
        add_tube_path(bm, [(cx, cy, 1.32), (cx, cy + sy * 0.13, 1.46)], 0.009, m_steel, segs=10)

    # 2 travessas superiores de suspensão do refletor (Y = ±0.16)
    for ty in (-0.16, 0.16):
        add_beveled_box(bm, (0.0, ty, 1.468), (span - 0.02, 0.022, 0.024), m_steel, bevel=0.004, segs=2)

    # Refletor central chanfrado (pirâmide truncada estilizada, Z = 1.435..1.525)
    # Corpo trapezoidal real construído com bmesh (base 0.56x0.44, topo 0.42x0.32)
    res_hood = bmesh.ops.create_cube(bm, size=1.0)
    hverts = res_hood["verts"]
    for v in hverts:
        if v.co.z > 0:
            v.co.x *= 0.42
            v.co.y *= 0.32
            v.co.z = 1.520
        else:
            v.co.x *= 0.56
            v.co.y *= 0.44
            v.co.z = 1.436
    hv_set = set(hverts)
    h_edges = [e for e in bm.edges if e.verts[0] in hv_set and e.verts[1] in hv_set]
    bev = bmesh.ops.bevel(bm, geom=h_edges, offset=0.012, segments=2, profile=0.5, affect="EDGES", clamp_overlap=True)
    hverts = [v for v in (hv_set | set(bev["verts"])) if v.is_valid]
    hv_set = set(hverts)
    for f in bm.faces:
        if all(v in hv_set for v in f.verts):
            f.material_index = m_hood

    # Aletas de dissipação de calor no topo do refletor (chegando exatamente a Z = 1.540m!)
    for i in range(-3, 4):
        add_beveled_box(bm, (i * 0.052, 0.0, 1.530), (0.016, 0.28, 0.020), m_steel, bevel=0.003, segs=2)

    # Caixinha do reator/driver no topo com LED indicador ciano voltado para frente (-Y)
    add_beveled_box(bm, (0.0, 0.0, 1.528), (0.16, 0.10, 0.024), m_steel, bevel=0.005, segs=2)
    add_beveled_box(bm, (-0.18, -0.175, 1.482), (0.036, 0.018, 0.014), m_cyan, bevel=0.003, segs=1)

    # 4 suportes de fixação de latão ligando refletor às travessas
    for sx in (-0.19, 0.19):
        for sy in (-0.16, 0.16):
            add_beveled_cyl(bm, (sx, sy, 1.495), 0.012, 0.012, 0.048, m_brass, segs=12, bevel=0.002)

    # 2 tubos LED UV violeta por baixo do refletor (Z = 1.406, Y = ±0.110) + soquetes de latão
    # + friso emissivo UV na borda inferior do refletor para leitura clara em câmera isométrica!
    add_beveled_box(bm, (0.0, 0.0, 1.434), (0.555, 0.435, 0.016), m_uv, bevel=0.004, segs=1)
    for ly in (-0.110, 0.110):
        add_beveled_cyl(
            bm, (0.0, ly, 1.404), 0.022, 0.022, 0.450, m_uv,
            segs=16, bevel=0.004, rot_euler=(0.0, math.pi * 0.5, 0.0),
        )
        for sx in (-0.236, 0.236):
            add_beveled_cyl(
                bm, (sx, ly, 1.410), 0.027, 0.027, 0.036, m_brass,
                segs=16, bevel=0.004, rot_euler=(0.0, math.pi * 0.5, 0.0),
            )

    # Cabo de energia elegante descendo pela haste traseira direita (+c, +c)
    cable_pts = [
        (0.18, 0.10, 1.49),
        (0.32, 0.24, 1.47),
        (c - 0.025, c - 0.015, 1.44),
        (c - 0.025, c - 0.015, 0.82),
        (c - 0.030, c - 0.010, 0.45),
        (c - 0.025, c - 0.015, 0.06),
    ]
    add_tube_path(bm, cable_pts, 0.007, m_steel, segs=8)

    obj = finalize_mesh_object("LuminariaUV_4Hastes", bm, pal, smooth_angle_deg=38.0)
    return [obj]


# =============================================================================
# 3. ESTANTE DE ARMAZENAMENTO LO-FI (1x1, 0.88x0.52m, 1.52m alt)
# =============================================================================
def build_estante_armazenamento():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_steel = pal.idx("Mat_DarkSteel")
    m_wood = pal.idx("Mat_WarmWood")
    m_dwood = pal.idx("Mat_DarkWood")
    m_brass = pal.idx("Mat_Brass")
    m_cream = pal.idx("Mat_CreamCeramic")
    m_amber = pal.idx("Mat_AmberGlass")

    # 4 montantes verticais de aço escuro (largura externa 0.88m, prof 0.52m, alt 1.52m)
    px = 0.415
    py = 0.230
    for sx in (-px, px):
        for sy in (-py, py):
            # Pezinho nivelador de latão tocando Z = 0.00
            add_beveled_cyl(bm, (sx, sy, 0.014), 0.025, 0.022, 0.028, m_brass, segs=16, bevel=0.004)
            # Coluna vertical quadrada chanfrada (Z = 0.025..1.520)
            add_beveled_box(bm, (sx, sy, 0.772), (0.040, 0.040, 1.495), m_steel, bevel=0.006, segs=2)

    # 3 prateleiras grossas de madeira chanfrada + moldura metálica de apoio sob cada uma
    shelf_zs = [0.22, 0.74, 1.24]
    for sz in shelf_zs:
        # Travessas de aço sob a tábua
        add_beveled_box(bm, (0.0, -py, sz - 0.032), (0.82, 0.028, 0.028), m_steel, bevel=0.004, segs=2)
        add_beveled_box(bm, (0.0,  py, sz - 0.032), (0.82, 0.028, 0.028), m_steel, bevel=0.004, segs=2)
        add_beveled_box(bm, (-px, 0.0, sz - 0.032), (0.028, 0.44, 0.028), m_steel, bevel=0.004, segs=2)
        add_beveled_box(bm, ( px, 0.0, sz - 0.032), (0.028, 0.44, 0.028), m_steel, bevel=0.004, segs=2)
        # Tábua grossa de madeira quente chanfrada
        add_beveled_box(bm, (0.0, 0.0, sz), (0.815, 0.465, 0.046), m_wood, bevel=0.009, segs=2)

    # Coroa superior de aço escuro (Z = 1.495)
    add_beveled_box(bm, (0.0, -py, 1.495), (0.84, 0.034, 0.044), m_steel, bevel=0.006, segs=2)
    add_beveled_box(bm, (0.0,  py, 1.495), (0.84, 0.034, 0.044), m_steel, bevel=0.006, segs=2)
    add_beveled_box(bm, (-px, 0.0, 1.495), (0.034, 0.46, 0.044), m_steel, bevel=0.006, segs=2)
    add_beveled_box(bm, ( px, 0.0, 1.495), (0.034, 0.46, 0.044), m_steel, bevel=0.006, segs=2)

    # Travessa traseira em X (+Y = +0.232) com medalhão de latão no centro
    add_tube_path(bm, [(-px + 0.01, py + 0.01, 0.24), (px - 0.01, py + 0.01, 1.46)], 0.010, m_steel, segs=10)
    add_tube_path(bm, [( px - 0.01, py + 0.01, 0.24), (-px + 0.01, py + 0.01, 1.46)], 0.010, m_steel, segs=10)
    add_beveled_cyl(
        bm, (0.0, py + 0.012, 0.850), 0.034, 0.034, 0.016, m_brass,
        segs=18, bevel=0.003, rot_euler=(math.pi * 0.5, 0.0, 0.0),
    )

    # Plaquinha frontal de categoria no topo (-Y = -0.252, Z = 1.465)
    add_beveled_box(bm, (0.0, -py - 0.020, 1.465), (0.40, 0.022, 0.110), m_brass, bevel=0.006, segs=2)
    add_beveled_box(bm, (0.0, -py - 0.027, 1.465), (0.35, 0.014, 0.078), m_cream, bevel=0.003, segs=2)
    # 2 rebites de latão na plaquinha
    for rx in (-0.184, 0.184):
        add_beveled_cyl(
            bm, (rx, -py - 0.031, 1.465), 0.007, 0.007, 0.010, m_brass,
            segs=10, bevel=0.002, rot_euler=(math.pi * 0.5, 0.0, 0.0),
        )

    # Detalhes sutis e acolhedores (mantendo 75% das prateleiras abertas):
    # 1 caixote organizador de madeira na prateleira inferior (esquerda = +X no Blender)
    cx, cz = 0.21, 0.243
    add_beveled_box(bm, (cx, 0.0, cz + 0.014), (0.30, 0.34, 0.028), m_dwood, bevel=0.005, segs=2)
    add_beveled_box(bm, (cx - 0.138, 0.0, cz + 0.085), (0.024, 0.34, 0.130), m_dwood, bevel=0.004, segs=2)
    add_beveled_box(bm, (cx + 0.138, 0.0, cz + 0.085), (0.024, 0.34, 0.130), m_dwood, bevel=0.004, segs=2)
    add_beveled_box(bm, (cx, -0.158, cz + 0.085), (0.28, 0.024, 0.130), m_dwood, bevel=0.004, segs=2)
    add_beveled_box(bm, (cx,  0.158, cz + 0.085), (0.28, 0.024, 0.130), m_dwood, bevel=0.004, segs=2)
    add_beveled_box(bm, (cx, -0.172, cz + 0.095), (0.095, 0.014, 0.024), m_brass, bevel=0.003, segs=2)

    # 2 potes âmbar herméticos com tampa de latão no canto da prateleira do meio
    for jx, jy, jh in [(-0.24, 0.03, 0.16), (-0.11, -0.05, 0.13)]:
        add_beveled_cyl(bm, (jx, jy, 0.763 + jh * 0.5), 0.050, 0.048, jh, m_amber, segs=20, bevel=0.010)
        add_beveled_cyl(bm, (jx, jy, 0.763 + jh + 0.012), 0.044, 0.044, 0.026, m_brass, segs=20, bevel=0.005)

    obj = finalize_mesh_object("EstanteArmazenamento_LoFi", bm, pal, smooth_angle_deg=38.0)
    return [obj]


# =============================================================================
# 4. BANCADA DE EMBALAGEM LO-FI (2x1, 1.80x0.82m, 0.90m alt)
# =============================================================================
def build_bancada_embalagem():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_wood = pal.idx("Mat_WarmWood")
    m_dwood = pal.idx("Mat_DarkWood")
    m_brass = pal.idx("Mat_Brass")
    m_steel = pal.idx("Mat_DarkSteel")
    m_inox = pal.idx("Mat_BrushedSteel")
    m_rubber = pal.idx("Mat_MatRubber")
    m_cyan = pal.idx("Mat_CyanScreen")
    m_kraft = pal.idx("Mat_KraftPouch")

    # 4 pernas robustas chanfradas + sapatas de latão no chão (Z = 0..0.78)
    lx, ly = 0.81, 0.32
    for sx in (-lx, lx):
        for sy in (-ly, ly):
            add_beveled_box(bm, (sx, sy, 0.020), (0.092, 0.092, 0.040), m_brass, bevel=0.006, segs=2)
            add_beveled_box(bm, (sx, sy, 0.410), (0.082, 0.082, 0.745), m_dwood, bevel=0.010, segs=2)

    # Prateleira inferior encaixada nas pernas (Z = 0.22)
    add_beveled_box(bm, (0.0, 0.0, 0.220), (1.64, 0.65, 0.044), m_dwood, bevel=0.008, segs=2)
    # Rolo de papel kraft apoiado na prateleira inferior
    add_beveled_cyl(
        bm, (0.36, 0.0, 0.300), 0.056, 0.056, 0.44, m_kraft,
        segs=20, bevel=0.006, rot_euler=(0.0, math.pi * 0.5, 0.0),
    )
    add_beveled_cyl(
        bm, (0.36, 0.0, 0.300), 0.018, 0.018, 0.48, m_dwood,
        segs=12, bevel=0.003, rot_euler=(0.0, math.pi * 0.5, 0.0),
    )

    # Saia/gaveteiro sob o tampo (Z = 0.66..0.77) com 2 frentes de gaveta e puxadores de latão em -Y
    add_beveled_box(bm, (0.0, 0.0, 0.715), (1.62, 0.64, 0.115), m_dwood, bevel=0.008, segs=2)
    for gx in (-0.40, 0.40):
        add_beveled_box(bm, (gx, -0.326, 0.715), (0.68, 0.024, 0.090), m_wood, bevel=0.006, segs=2)
        # Puxador em arco de latão
        add_tube_path(
            bm,
            [(gx - 0.075, -0.336, 0.715), (gx - 0.065, -0.365, 0.715), (gx + 0.065, -0.365, 0.715), (gx + 0.075, -0.336, 0.715)],
            0.008,
            m_brass,
            segs=10,
        )

    # Tampo grosso chanfrado de madeira quente (1.80 x 0.82 x 0.070, topo em Z = 0.820m)
    add_beveled_box(bm, (0.0, 0.0, 0.785), (1.80, 0.82, 0.070), m_wood, bevel=0.014, segs=2)

    # ---- SOBRE O TAMPO (Blender +X -> Unity -X esquerda; Blender -X -> Unity +X direita) ----
    # 1) Tapete escuro de corte à esquerda (Blender +X = +0.44)
    add_beveled_box(bm, (0.44, -0.02, 0.827), (0.68, 0.56, 0.014), m_rubber, bevel=0.004, segs=2)

    # 2) Balança digital compacta sobre o tapete (Blender +X = +0.48)
    add_beveled_box(bm, (0.48, 0.04, 0.854), (0.28, 0.30, 0.042), m_steel, bevel=0.008, segs=2)
    # Prato de pesagem inox elevado
    add_beveled_box(bm, (0.48, 0.06, 0.884), (0.23, 0.22, 0.016), m_inox, bevel=0.005, segs=2)
    # Painel frontal inclinado com visor digital ciano luminoso
    add_beveled_box(bm, (0.48, -0.105, 0.860), (0.22, 0.065, 0.028), m_steel, bevel=0.005, segs=2, rot_euler=(0.35, 0.0, 0.0))
    add_beveled_box(bm, (0.48, -0.114, 0.869), (0.14, 0.040, 0.010), m_cyan, bevel=0.002, segs=1, rot_euler=(0.35, 0.0, 0.0))
    # 2 botõezinhos de latão ao lado do visor
    for bx in (0.39, 0.57):
        add_beveled_cyl(bm, (bx, -0.112, 0.868), 0.010, 0.010, 0.012, m_brass, segs=12, bevel=0.002)

    # 3) Pilha organizada de saquinhos kraft com fecho dourado no centro (X = -0.02)
    for k in range(4):
        add_beveled_box(bm, (-0.02, 0.06, 0.828 + k * 0.011), (0.24, 0.30, 0.009), m_kraft, bevel=0.003, segs=1, rot_euler=(0.0, 0.0, (k - 1.5) * 0.04))
    add_beveled_box(bm, (-0.02, -0.04, 0.868), (0.22, 0.026, 0.006), m_brass, bevel=0.002, segs=1)

    # 4) Bandeja com borda de latão à direita (Blender -X = -0.52 -> Unity +X direita, topo em Z = 0.896m!)
    tx, ty = -0.52, 0.00
    tw, td = 0.52, 0.56
    # Fundo da bandeja em madeira escura
    add_beveled_box(bm, (tx, ty, 0.832), (tw - 0.02, td - 0.02, 0.024), m_dwood, bevel=0.005, segs=2)
    # 4 paredes/bordas em latão chanfrado
    wall_h = 0.068
    wall_z = 0.820 + wall_h * 0.5
    add_beveled_box(bm, (tx, ty - td * 0.5 + 0.014, wall_z), (tw, 0.028, wall_h), m_brass, bevel=0.006, segs=2)
    add_beveled_box(bm, (tx, ty + td * 0.5 - 0.014, wall_z), (tw, 0.028, wall_h), m_brass, bevel=0.006, segs=2)
    add_beveled_box(bm, (tx - tw * 0.5 + 0.014, ty, wall_z), (0.028, td - 0.02, wall_h), m_brass, bevel=0.006, segs=2)
    add_beveled_box(bm, (tx + tw * 0.5 - 0.014, ty, wall_z), (0.028, td - 0.02, wall_h), m_brass, bevel=0.006, segs=2)
    # 2 alças elevadas de latão nas laterais da bandeja (atingindo 0.90m exato!)
    for side in (-1.0, 1.0):
        hx = tx + side * (tw * 0.5 - 0.014)
        add_tube_path(
            bm,
            [(hx, ty - 0.09, 0.880), (hx, ty - 0.08, 0.898), (hx, ty + 0.08, 0.898), (hx, ty + 0.09, 0.880)],
            0.007,
            m_brass,
            segs=10,
        )

    obj = finalize_mesh_object("BancadaEmbalagem_LoFi", bm, pal, smooth_angle_deg=38.0)
    return [obj]


# =============================================================================
# 5. COZINHA DE COMESTÍVEIS LO-FI (2x1, 1.80x0.82m, 1.04m alt)
# =============================================================================
def build_cozinha_comestiveis():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_wood = pal.idx("Mat_WarmWood")
    m_dwood = pal.idx("Mat_DarkWood")
    m_stone = pal.idx("Mat_SlateStone")
    m_steel = pal.idx("Mat_DarkSteel")
    m_inox = pal.idx("Mat_BrushedSteel")
    m_brass = pal.idx("Mat_Brass")
    m_copper = pal.idx("Mat_Copper")
    m_amber = pal.idx("Mat_AmberGlow")
    m_butter = pal.idx("Mat_ButterGold")
    m_brownie = pal.idx("Mat_Brownie")
    m_lwood = pal.idx("Mat_LightWood")

    # Rodapé recuado (Z = 0.00..0.08)
    add_beveled_box(bm, (0.0, 0.02, 0.040), (1.70, 0.70, 0.080), m_dwood, bevel=0.006, segs=2)

    # Corpo principal do gabinete cozy (Z = 0.08..0.78)
    add_beveled_box(bm, (0.0, 0.00, 0.430), (1.76, 0.76, 0.700), m_wood, bevel=0.010, segs=2)

    # Tampo grosso de pedra ardósia/inox (1.80 x 0.82 x 0.060, topo em Z = 0.840)
    add_beveled_box(bm, (0.0, 0.00, 0.810), (1.80, 0.82, 0.060), m_stone, bevel=0.012, segs=2)

    # Frontão traseiro (backsplash) em +Y = +0.385 (Z = 0.84..0.98) com barra de latão
    add_beveled_box(bm, (0.0, 0.385, 0.910), (1.80, 0.050, 0.140), m_stone, bevel=0.008, segs=2)
    add_beveled_cyl(
        bm, (0.0, 0.345, 0.925), 0.009, 0.009, 1.56, m_brass,
        segs=12, bevel=0.002, rot_euler=(0.0, math.pi * 0.5, 0.0),
    )
    for bx in (-0.74, 0.0, 0.74):
        add_beveled_box(bm, (bx, 0.358, 0.925), (0.022, 0.036, 0.022), m_brass, bevel=0.003, segs=2)

    # ---- FORNO EMBUTIDO (esquerda = Blender +X = +0.34, frente -Y) ----
    ox = 0.34
    # Moldura externa de aço escuro do forno (embutida para profundidade total ~0.82-0.84m)
    add_beveled_box(bm, (ox, -0.364, 0.440), (0.76, 0.040, 0.620), m_steel, bevel=0.009, segs=2)
    # Painel superior de controles (Z = 0.69) com 4 knobs giratórios de latão
    add_beveled_box(bm, (ox, -0.378, 0.688), (0.72, 0.024, 0.090), m_inox, bevel=0.005, segs=2)
    for ki in range(4):
        kx = ox - 0.24 + ki * 0.16
        add_beveled_cyl(
            bm, (kx, -0.398, 0.688), 0.022, 0.018, 0.026, m_brass,
            segs=16, bevel=0.004, rot_euler=(math.pi * 0.5, 0.0, 0.0),
        )
    # Porta do forno (Z = 0.17..0.62) com puxador tubular de latão
    add_beveled_box(bm, (ox, -0.382, 0.390), (0.70, 0.024, 0.460), m_steel, bevel=0.008, segs=2)
    add_tube_path(
        bm,
        [(ox - 0.25, -0.392, 0.568), (ox - 0.25, -0.422, 0.568), (ox + 0.25, -0.422, 0.568), (ox + 0.25, -0.392, 0.568)],
        0.011,
        m_brass,
        segs=12,
    )
    # Janela âmbar luminosa do forno + grade interna visível em relevo!
    add_beveled_box(bm, (ox, -0.390, 0.365), (0.50, 0.018, 0.270), m_amber, bevel=0.006, segs=2)
    # Grade metálica na frente da janela âmbar (3 barras horizontais + 2 verticais)
    for gz in (0.295, 0.365, 0.435):
        add_beveled_box(bm, (ox, -0.400, gz), (0.48, 0.008, 0.010), m_steel, bevel=0.002, segs=1)
    for gx in (ox - 0.14, ox + 0.14):
        add_beveled_box(bm, (gx, -0.400, 0.365), (0.010, 0.008, 0.250), m_steel, bevel=0.002, segs=1)

    # Portas do armário lateral (direita = Blender -X = -0.44)
    for dx in (-0.64, -0.24):
        add_beveled_box(bm, (dx, -0.382, 0.430), (0.37, 0.024, 0.600), m_dwood, bevel=0.008, segs=2)
    # Puxadores verticais de latão
    for hx in (-0.48, -0.40):
        add_beveled_cyl(bm, (hx, -0.408, 0.490), 0.009, 0.009, 0.14, m_brass, segs=12, bevel=0.003)

    # ---- FOGÃO 2 BOCAS NO TAMPO (sobre o forno, ox = +0.34) ----
    add_beveled_box(bm, (ox, -0.02, 0.850), (0.76, 0.58, 0.022), m_steel, bevel=0.006, segs=2)
    for bx in (ox + 0.18, ox - 0.18):
        # Queimador + grelha em cruz
        add_beveled_cyl(bm, (bx, -0.02, 0.866), 0.115, 0.110, 0.016, m_inox, segs=22, bevel=0.003)
        add_beveled_box(bm, (bx, -0.02, 0.874), (0.26, 0.016, 0.016), m_steel, bevel=0.003, segs=1)
        add_beveled_box(bm, (bx, -0.02, 0.874), (0.016, 0.26, 0.016), m_steel, bevel=0.003, segs=1)

    # ---- PANELA DE COBRE DE MANTEIGA (sobre a boca esquerda, bx = +0.52, topo ~1.04m!) ----
    px, py = ox + 0.18, -0.02
    pot_prof = [
        (0.000, 0.880),
        (0.118, 0.880),
        (0.128, 0.892),
        (0.132, 1.008),
        (0.142, 1.020),
        (0.134, 1.028),
        (0.116, 1.020),
        (0.112, 0.910),
        (0.000, 0.910),
    ]
    add_lathe(bm, pot_prof, m_copper, segs=28, center=(px, py, 0.0), closed_loop=False)
    # Manteiga dourada derretida dentro da panela
    add_beveled_cyl(bm, (px, py, 0.968), 0.111, 0.111, 0.028, m_butter, segs=24, bevel=0.005)
    # Cabo longo da panela (saindo para a frente-esquerda, mantendo altura total = 1.04m!)
    add_tube_path(bm, [(px - 0.12, py - 0.04, 0.992), (px - 0.25, py - 0.11, 1.018)], 0.011, m_brass, segs=10)
    add_capsule_between(bm, (px - 0.23, py - 0.10, 1.014), (px - 0.33, py - 0.15, 1.026), 0.016, 0.014, m_dwood, segs=12)
    # Colher de pau apoiada na panela (dá charme Lo-Fi instantâneo!)
    add_capsule_between(bm, (px + 0.03, py + 0.02, 0.945), (px + 0.15, py + 0.09, 1.032), 0.009, 0.007, m_lwood, segs=10)

    # ---- ASSADEIRA DE BROWNIES NA LATERAL DIREITA (Blender -X = -0.46 -> Unity +X) ----
    tx, ty = -0.46, -0.02
    # Gradezinha de resfriamento em latão
    add_beveled_box(bm, (tx, ty, 0.848), (0.50, 0.42, 0.012), m_brass, bevel=0.003, segs=1)
    # Tabuleiro de inox com borda alta chanfrada
    add_beveled_box(bm, (tx, ty, 0.862), (0.46, 0.38, 0.016), m_inox, bevel=0.004, segs=2)
    for sy in (-0.182, 0.182):
        add_beveled_box(bm, (tx, ty + sy, 0.882), (0.46, 0.018, 0.042), m_inox, bevel=0.004, segs=2)
    for sx in (-0.222, 0.222):
        add_beveled_box(bm, (tx + sx, ty, 0.882), (0.018, 0.36, 0.042), m_inox, bevel=0.004, segs=2)
    # 6 quadradinhos de brownie (grade 3x2) com leve variação orgânica de altura!
    for ci in range(3):
        for ri in range(2):
            bx = tx + (ci - 1) * 0.132
            by = ty + (ri - 0.5) * 0.150
            h_var = 0.048 + ((ci * 3 + ri) % 3) * 0.004
            add_beveled_box(bm, (bx, by, 0.870 + h_var * 0.5), (0.116, 0.132, h_var), m_brownie, bevel=0.010, segs=2)

    obj = finalize_mesh_object("CozinhaComestiveis_LoFi", bm, pal, smooth_angle_deg=38.0)
    return [obj]


# =============================================================================
# 6. VARAL DE CURA LO-FI (2x1, 1.76x0.68m, 1.38m alt)
# =============================================================================
def build_varal_cura():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_wood = pal.idx("Mat_WarmWood")
    m_dwood = pal.idx("Mat_DarkWood")
    m_brass = pal.idx("Mat_Brass")
    m_steel = pal.idx("Mat_DarkSteel")
    m_inox = pal.idx("Mat_BrushedSteel")

    # Base/estrado inferior de madeira chanfrada (1.76 x 0.68 x 0.065, Z = 0.00..0.065)
    add_beveled_box(bm, (0.0, 0.0, 0.036), (1.76, 0.68, 0.056), m_wood, bevel=0.010, segs=2)
    # 4 pezinhos de apoio embaixo da base tocando exatamente Z = 0.00
    for sx in (-0.78, 0.78):
        for sy in (-0.26, 0.26):
            add_beveled_box(bm, (sx, sy, 0.010), (0.12, 0.10, 0.020), m_dwood, bevel=0.004, segs=2)

    # 2 cavaletes laterais em "A" REAL (largo na base Y=±0.265, convergindo no topo Y=±0.055!)
    for sx in (-0.76, 0.76):
        # Rotação em X: +ang inclina +Z em direção a -Y; -ang inclina +Z em direção a +Y!
        # Logo, perna frontal (-Y na base) precisa inclinar +Z para +Y (-ang),
        # e perna traseira (+Y na base) precisa inclinar +Z para -Y (+ang)!
        ang = math.atan2(0.21, 1.24)
        add_beveled_box(bm, (sx, -0.160, 0.685), (0.075, 0.068, 1.27), m_wood, bevel=0.009, segs=2, rot_euler=(-ang, 0.0, 0.0))
        add_beveled_box(bm, (sx,  0.160, 0.685), (0.075, 0.068, 1.27), m_wood, bevel=0.009, segs=2, rot_euler=( ang, 0.0, 0.0))
        # Travessa horizontal do meio do "A" (Z = 0.54, exatamente entre as duas pernas!)
        add_beveled_box(bm, (sx, 0.0, 0.540), (0.064, 0.39, 0.058), m_dwood, bevel=0.008, segs=2)
        # Chapa/junção superior em latão unindo o vértice do A
        add_beveled_box(bm, (sx, 0.0, 1.265), (0.088, 0.155, 0.090), m_brass, bevel=0.008, segs=2)
        # Sapatas metálicas de latão abraçando as bases inclinadas do A
        for sy in (-0.262, 0.262):
            add_beveled_box(bm, (sx, sy, 0.082), (0.088, 0.095, 0.040), m_brass, bevel=0.005, segs=2)

    # Viga superior chanfrada unindo os dois cavaletes (topo exato em Z = 1.380m)
    add_beveled_box(bm, (0.0, 0.0, 1.344), (1.76, 0.125, 0.072), m_wood, bevel=0.012, segs=2)

    # Barra superior de latão (Z = 1.20) + 2 flanges nos cavaletes
    add_beveled_cyl(
        bm, (0.0, 0.0, 1.200), 0.020, 0.020, 1.54, m_brass,
        segs=18, bevel=0.003, rot_euler=(0.0, math.pi * 0.5, 0.0),
    )
    # 3 ganchos em "S" + argolas de latão pendendo da barra (X = -0.44, 0.0, +0.44)
    for gx in (-0.44, 0.0, 0.44):
        # Argola abraçando a barra
        add_beveled_cyl(
            bm, (gx, 0.0, 1.200), 0.030, 0.030, 0.018, m_brass,
            segs=16, bevel=0.003, rot_euler=(0.0, math.pi * 0.5, 0.0),
        )
        # Gancho curvado em S descendo até Z = 1.07
        hook_pts = [
            (gx, 0.000, 1.182),
            (gx, 0.000, 1.140),
            (gx, -0.022, 1.112),
            (gx, -0.018, 1.080),
            (gx, 0.012, 1.072),
            (gx, 0.024, 1.092),
        ]
        add_tube_path(bm, hook_pts, 0.0065, m_brass, segs=10)

    # ---- MINI-VENTILADOR METÁLICO RETRÔ NA BASE (Blender -X = -0.46 -> Unity +X, soprando para o centro) ----
    fx, fy, fz = -0.46, 0.00, 0.064
    # Pedestal circular retrô pesado
    add_beveled_cyl(bm, (fx, fy, fz + 0.022), 0.135, 0.110, 0.044, m_steel, segs=24, bevel=0.007)
    # Pescoço articulado de latão
    add_beveled_cyl(bm, (fx, fy, fz + 0.105), 0.025, 0.021, 0.135, m_brass, segs=14, bevel=0.003)
    # Carcaça do motor atrás do rotor (eixo inclinado levemente para cima, apontando para +X / centro do varal!)
    hub_pos = Vector((fx + 0.02, fy, fz + 0.290))
    fan_tilt = Euler((0.0, -0.22, 0.0), "XYZ")  # levemente inclinado para cima mirando os ganchos!
    fan_mat = Matrix.Translation(hub_pos) @ fan_tilt.to_matrix().to_4x4()

    # Carcaça traseira do motor (em -X local do ventilador)
    add_beveled_cyl(
        bm, fan_mat @ Vector((-0.064, 0.0, 0.0)), 0.060, 0.050, 0.110, m_steel,
        segs=20, bevel=0.012, rot_euler=(0.0, math.pi * 0.5 - 0.22, 0.0),
    )
    # Cubo central do rotor em latão
    add_beveled_cyl(
        bm, fan_mat @ Vector((0.018, 0.0, 0.0)), 0.038, 0.033, 0.046, m_brass,
        segs=16, bevel=0.006, rot_euler=(0.0, math.pi * 0.5 - 0.22, 0.0),
    )
    # 4 pás metálicas inclinadas dentro da gaiola
    for bi in range(4):
        ang = bi * (math.pi * 0.5) + 0.35
        blade_local = Matrix.Rotation(ang, 4, "X") @ Matrix.Translation((0.020, 0.086, 0.0)) @ Matrix.Rotation(0.38, 4, "Y")
        blade_world = fan_mat @ blade_local
        res_b = bmesh.ops.create_cube(bm, size=1.0)
        bv = res_b["verts"]
        bmesh.ops.transform(bm, matrix=Matrix.Diagonal((0.010, 0.125, 0.066, 1.0)), verts=bv)
        bmesh.ops.transform(bm, matrix=blade_world, verts=bv)
        bv_set = set(bv)
        for f in bm.faces:
            if all(v in bv_set for v in f.verts):
                f.material_index = m_inox

    # Gaiola retrô do ventilador: 2 aros circulares (frontal e traseiro) + 8 aros radiais finos
    cage_r = 0.185
    ring_segs = 28
    for dx_ring in (-0.030, 0.048):
        ring_pts = []
        for s in range(ring_segs + 1):
            a = (2.0 * math.pi * s) / ring_segs
            ring_pts.append(fan_mat @ Vector((dx_ring, cage_r * math.cos(a), cage_r * math.sin(a))))
        add_tube_path(bm, ring_pts, 0.007, m_steel, segs=8, cap_ends=False)
    for k in range(8):
        a = (2.0 * math.pi * k) / 8.0
        cy, cz = math.cos(a), math.sin(a)
        wire_pts = [
            fan_mat @ Vector((-0.032, 0.052 * cy, 0.052 * cz)),
            fan_mat @ Vector((-0.030, cage_r * cy, cage_r * cz)),
            fan_mat @ Vector((0.048, cage_r * cy, cage_r * cz)),
            fan_mat @ Vector((0.064, 0.038 * cy, 0.038 * cz)),
        ]
        add_tube_path(bm, wire_pts, 0.0045, m_brass, segs=6)

    obj = finalize_mesh_object("VaralCura_LoFi", bm, pal, smooth_angle_deg=38.0)
    return [obj]


# =============================================================================
# 7. INFUSOR DE TERPENOS LO-FI (2x1, 1.76x0.78m, 1.28m alt)
# =============================================================================
def build_infusor_terpenos():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_steel = pal.idx("Mat_DarkSteel")
    m_slate = pal.idx("Mat_SlateStone")
    m_copper = pal.idx("Mat_Copper")
    m_brass = pal.idx("Mat_Brass")
    m_amber = pal.idx("Mat_AmberGlass")
    m_dwood = pal.idx("Mat_DarkWood")
    m_vcyan = pal.idx("Mat_VialCyan")
    m_vvio = pal.idx("Mat_VialViolet")
    m_vgrn = pal.idx("Mat_VialEmerald")
    m_cyan = pal.idx("Mat_CyanScreen")

    # 4 pernas de aço escuro + pés niveladores de latão (Z = 0.00..0.75)
    lx, ly = 0.79, 0.30
    for sx in (-lx, lx):
        for sy in (-ly, ly):
            add_beveled_cyl(bm, (sx, sy, 0.015), 0.032, 0.026, 0.030, m_brass, segs=16, bevel=0.004)
            add_beveled_box(bm, (sx, sy, 0.388), (0.064, 0.064, 0.720), m_steel, bevel=0.008, segs=2)

    # Prateleira inferior de laboratório (Z = 0.24) + travessas laterais
    add_beveled_box(bm, (0.0, 0.0, 0.240), (1.58, 0.62, 0.036), m_steel, bevel=0.006, segs=2)
    # Saia metálica sob o tampo
    add_beveled_box(bm, (0.0, 0.0, 0.715), (1.60, 0.62, 0.056), m_steel, bevel=0.006, segs=2)
    # Pequeno painel digital de temperatura na frente da saia
    add_beveled_box(bm, (0.34, -0.318, 0.715), (0.18, 0.018, 0.036), m_cyan, bevel=0.003, segs=1)

    # Tampo escuro de ardósia chanfrado (1.76 x 0.78 x 0.064, topo em Z = 0.800m)
    add_beveled_box(bm, (0.0, 0.0, 0.768), (1.76, 0.78, 0.064), m_slate, bevel=0.012, segs=2)

    # ---- ALAMBIQUE DE COBRE + CÚPULA DE VIDRO ÂMBAR (esquerda = Blender +X = +0.34 -> Unity -X) ----
    ax, ay = 0.34, 0.00
    # Base aquecedora industrial com anel de latão
    add_beveled_cyl(bm, (ax, ay, 0.822), 0.235, 0.220, 0.044, m_steel, segs=28, bevel=0.006)
    add_beveled_cyl(bm, (ax, ay, 0.848), 0.205, 0.205, 0.016, m_brass, segs=28, bevel=0.003)
    # Manômetro frontal de latão na base aquecedora
    add_beveled_cyl(
        bm, (ax, ay - 0.225, 0.824), 0.026, 0.026, 0.018, m_brass,
        segs=16, bevel=0.003, rot_euler=(math.pi * 0.5, 0.0, 0.0),
    )
    # Caldeira bojuda de cobre torneado (Z = 0.85..1.00)
    boiler_prof = [
        (0.000, 0.854),
        (0.185, 0.854),
        (0.208, 0.905),
        (0.200, 0.960),
        (0.168, 0.992),
        (0.178, 1.004),  # flange superior de cobre
        (0.178, 1.018),
        (0.000, 1.018),
    ]
    add_lathe(bm, boiler_prof, m_copper, segs=32, center=(ax, ay, 0.0), closed_loop=False)

    # Cúpula de vidro âmbar alquímico (Z = 1.01..1.24)
    dome_prof = [
        (0.162, 1.012),
        (0.168, 1.055),
        (0.158, 1.115),
        (0.132, 1.168),
        (0.092, 1.206),
        (0.048, 1.228),
        (0.000, 1.235),
    ]
    add_lathe(bm, dome_prof, m_amber, segs=32, center=(ax, ay, 0.0), closed_loop=False)

    # Colarinho superior + tampa de cobre no ápice (Z = 1.22..1.280m exato!)
    add_beveled_cyl(bm, (ax, ay, 1.252), 0.056, 0.042, 0.056, m_copper, segs=22, bevel=0.007)
    add_beveled_cyl(bm, (ax, ay, 1.224), 0.068, 0.068, 0.016, m_brass, segs=22, bevel=0.003)

    # ---- SERPENTINA FINA DE COBRE + COLUNA CONDENSADORA (centro X = -0.05) ----
    # Suporte metálico da coluna condensadora
    cx, cy = -0.06, 0.02
    add_beveled_cyl(bm, (cx, cy, 0.816), 0.110, 0.100, 0.032, m_steel, segs=22, bevel=0.005)
    # 2 hastes laterais verticais de latão segurando a serpentina
    for sy in (-0.088, 0.088):
        add_beveled_cyl(bm, (cx, cy + sy, 0.995), 0.008, 0.008, 0.350, m_brass, segs=10, bevel=0.002)
    add_beveled_cyl(bm, (cx, cy, 1.168), 0.105, 0.105, 0.016, m_steel, segs=22, bevel=0.003)

    # Tubo de cobre saindo do topo do alambique -> curva superior -> espiral helicoidal 3 voltas -> bico
    coil_pts = [
        (ax, ay, 1.258),
        (ax - 0.08, ay, 1.270),
        (ax - 0.22, ay + 0.01, 1.252),
        (cx + 0.06, cy, 1.195),
        (cx + 0.065, cy, 1.155),
    ]
    turns = 3.25
    helix_steps = 44
    h_top = 1.145
    h_bot = 0.885
    h_rad = 0.064
    for k in range(helix_steps + 1):
        t = k / helix_steps
        ang = t * turns * 2.0 * math.pi
        z = h_top - t * (h_top - h_bot)
        coil_pts.append((cx + h_rad * math.cos(ang), cy + h_rad * math.sin(ang), z))
    # Saída inferior em direção ao suporte dos frascos
    coil_pts.extend([
        (cx - 0.08, cy, 0.872),
        (cx - 0.17, cy, 0.868),
        (cx - 0.20, cy, 0.840),
    ])
    add_tube_path(bm, coil_pts, 0.010, m_copper, segs=10)

    # ---- SUPORTE COM 3 FRASCOS COLORIDOS DE TERPENOS (direita = Blender -X = -0.50 -> Unity +X) ----
    rx, ry = -0.50, 0.00
    # Rack escalonado de madeira escura + barras laterais de latão
    add_beveled_box(bm, (rx, ry, 0.818), (0.44, 0.46, 0.036), m_dwood, bevel=0.007, segs=2)
    add_beveled_box(bm, (rx, ry, 0.905), (0.40, 0.42, 0.018), m_brass, bevel=0.004, segs=2)
    for sx in (-0.18, 0.18):
        for sy in (-0.19, 0.19):
            add_beveled_cyl(bm, (rx + sx, ry + sy, 0.862), 0.010, 0.010, 0.088, m_brass, segs=10, bevel=0.002)

    # 3 frascos alquímicos bojudo + pescoço + rolha de latão/madeira
    vials = [
        (rx + 0.10, ry - 0.10, 1.00, m_vcyan),
        (rx - 0.09, ry + 0.00, 1.12, m_vvio),
        (rx + 0.09, ry + 0.11, 0.96, m_vgrn),
    ]
    for vx, vy, vscale, vmat in vials:
        v_prof = [
            (0.000, 0.836),
            (0.052, 0.836),
            (0.064, 0.866),
            (0.062, 0.916),
            (0.044, 0.955 * vscale + 0.836 * (1.0 - vscale)),
            (0.024, 0.985 * vscale + 0.836 * (1.0 - vscale)),
            (0.024, 1.028 * vscale + 0.836 * (1.0 - vscale)),
            (0.032, 1.036 * vscale + 0.836 * (1.0 - vscale)),
            (0.000, 1.038 * vscale + 0.836 * (1.0 - vscale)),
        ]
        add_lathe(bm, v_prof, vmat, segs=22, center=(vx, vy, 0.0), closed_loop=False)
        top_z = 1.044 * vscale + 0.836 * (1.0 - vscale)
        add_beveled_cyl(bm, (vx, vy, top_z + 0.012), 0.019, 0.022, 0.032, m_dwood, segs=14, bevel=0.004)
        add_beveled_cyl(bm, (vx, vy, top_z - 0.008), 0.028, 0.028, 0.012, m_brass, segs=16, bevel=0.002)

    obj = finalize_mesh_object("InfusorTerpenos_LoFi", bm, pal, smooth_angle_deg=38.0)
    return [obj]


# =============================================================================
# 8. AVATAR ALQUIMISTA LO-FI (~1.28m alt, 6 PARTES SEPARADAS COM PIVÔ LIMPO!)
#    Objetos: Head, Torso, LeftArm, RightArm, LeftLeg, RightLeg
#    Frente = -Y no Blender (+Z na Unity)
#    Esquerda do personagem = +X no Blender (-X na Unity)
# =============================================================================
def build_avatar_alquimista():
    parts = []

    # ---- 1) TORSO (pivô no quadril em (0, 0, 0.44); altura local -0.02 até +0.44 => Z = 0.42..0.88) ----
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_hoodie = pal.idx("Mat_ClothHoodie")
    m_trim = pal.idx("Mat_ClothHoodieTrim")
    m_apron = pal.idx("Mat_LeatherApron")
    m_brass = pal.idx("Mat_Brass")
    m_vcyan = pal.idx("Mat_VialCyan")
    m_amber = pal.idx("Mat_AmberGlass")

    # Corpo do moletom estilizado (levemente afunilado nos ombros, aconchegante na barra)
    torso_prof = [
        (0.000, -0.025),
        (0.145, -0.025),
        (0.175,  0.015),  # barra inferior elástica
        (0.185,  0.075),
        (0.178,  0.195),
        (0.172,  0.315),
        (0.155,  0.388),  # ombros
        (0.095,  0.420),  # base do pescoço
        (0.000,  0.420),
    ]
    v_torso = add_lathe(bm, torso_prof, m_hoodie, segs=28, closed_loop=False)
    # Achata ligeiramente em Y (profundidade um pouco menor que largura em X)
    bmesh.ops.transform(bm, matrix=Matrix.Diagonal((1.05, 0.84, 1.0, 1.0)), verts=v_torso)

    # Barra inferior elástica mostarda do moletom
    v_hem = add_lathe(
        bm,
        [(0.172, -0.005), (0.184, 0.005), (0.186, 0.040), (0.176, 0.050)],
        m_trim,
        segs=28,
        closed_loop=False,
    )
    bmesh.ops.transform(bm, matrix=Matrix.Diagonal((1.06, 0.85, 1.0, 1.0)), verts=v_hem)

    # Capuz dobrado estilizado atrás do pescoço (+Y)
    add_ellipsoid(bm, (0.0, 0.115, 0.375), (0.148, 0.092, 0.072), m_hoodie, u_segs=20, v_segs=12, rot_euler=(0.35, 0.0, 0.0))
    add_ellipsoid(bm, (0.0, 0.088, 0.405), (0.118, 0.075, 0.044), m_trim, u_segs=18, v_segs=10, rot_euler=(0.25, 0.0, 0.0))

    # Cordões do capuz caindo na frente (-Y)
    for sx in (-0.045, 0.045):
        add_tube_path(
            bm,
            [(sx, -0.115, 0.395), (sx * 1.1, -0.156, 0.335), (sx * 1.05, -0.162, 0.255)],
            0.008,
            m_trim,
            segs=8,
        )
        add_beveled_cyl(bm, (sx * 1.05, -0.162, 0.248), 0.010, 0.010, 0.018, m_brass, segs=10, bevel=0.002)

    # Avental de Alquimista em couro caramelo na frente (-Y)
    # Peitoral do avental (bem ajustado ao contorno do moletom)
    add_beveled_box(bm, (0.0, -0.146, 0.225), (0.205, 0.036, 0.225), m_apron, bevel=0.013, segs=2, rot_euler=(-0.04, 0.0, 0.0))
    # Saia inferior do avental
    add_beveled_box(bm, (0.0, -0.146, 0.050), (0.250, 0.038, 0.175), m_apron, bevel=0.013, segs=2, rot_euler=(0.03, 0.0, 0.0))
    # Cinto da cintura ajustado ao contorno elíptico do moletom (zero sobra lateral!)
    v_belt = add_lathe(
        bm,
        [(0.178, 0.118), (0.189, 0.122), (0.189, 0.150), (0.178, 0.154)],
        m_apron,
        segs=28,
        closed_loop=True,
    )
    bmesh.ops.transform(bm, matrix=Matrix.Diagonal((1.05, 0.85, 1.0, 1.0)), verts=v_belt)
    add_beveled_box(bm, (0.0, -0.166, 0.136), (0.052, 0.018, 0.042), m_brass, bevel=0.006, segs=2)
    # Alças sobre os ombros
    for sx in (-0.085, 0.085):
        add_tube_path(
            bm,
            [(sx, -0.144, 0.320), (sx, -0.095, 0.398), (sx, 0.045, 0.402)],
            0.010,
            m_apron,
            segs=8,
        )
    # Bolso frontal do avental + 2 mini frasquinhos alquímicos espiando!
    add_beveled_box(bm, (0.0, -0.170, 0.058), (0.155, 0.028, 0.088), m_apron, bevel=0.008, segs=2)
    add_beveled_cyl(bm, ( 0.038, -0.171, 0.112), 0.016, 0.013, 0.052, m_vcyan, segs=12, bevel=0.004)
    add_beveled_cyl(bm, (-0.034, -0.171, 0.108), 0.015, 0.012, 0.046, m_amber, segs=12, bevel=0.004)

    parts.append(finalize_mesh_object("Torso", bm, pal, location=(0.0, 0.0, 0.44), smooth_angle_deg=45.0, weighted_normal=False))

    # ---- 2) HEAD (pivô na base do pescoço em (0, 0, 0.86); topo do gorro em Z_world = 1.280m!) ----
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_skin = pal.idx("Mat_SkinWarm")
    m_beanie = pal.idx("Mat_BeanieTerracotta")
    m_eyes = pal.idx("Mat_EyesDark")
    m_trim = pal.idx("Mat_ClothHoodieTrim")

    # Pescoço curto estilizado
    add_beveled_cyl(bm, (0.0, 0.0, 0.030), 0.060, 0.056, 0.070, m_skin, segs=18, bevel=0.008)
    # Cabeça estilizada Lo-Fi levemente arredondada/oval (Z_local = 0.05..0.35 => Z_world = 0.91..1.21)
    add_ellipsoid(bm, (0.0, 0.0, 0.198), (0.150, 0.146, 0.150), m_skin, u_segs=26, v_segs=18)
    # Orelhinhas arredondadas
    for sx in (-0.148, 0.148):
        add_ellipsoid(bm, (sx, 0.008, 0.188), (0.024, 0.028, 0.036), m_skin, u_segs=12, v_segs=10)
    # Narizinho suave estilizado na frente (-Y)
    add_ellipsoid(bm, (0.0, -0.148, 0.178), (0.019, 0.023, 0.016), m_skin, u_segs=12, v_segs=8)
    # Olhos simples expressivos bem visíveis abaixo da dobra do gorro!
    for sx in (-0.054, 0.054):
        add_ellipsoid(bm, (sx, -0.136, 0.204), (0.019, 0.015, 0.025), m_eyes, u_segs=14, v_segs=10)
        # Sobrancelha estilizada amigável (bem visível na testa!)
        add_beveled_box(bm, (sx, -0.136, 0.244), (0.044, 0.014, 0.010), m_eyes, bevel=0.004, segs=1, rot_euler=(0.0, 0.0, sx * 1.1))

    # Gorro / Beanie Lo-Fi terracota (subido para liberar testa/sobrancelhas; topo cravado em Z_world = 1.280m!)
    add_ellipsoid(bm, (0.0, 0.026, 0.296), (0.156, 0.162, 0.114), m_beanie, u_segs=26, v_segs=16, rot_euler=(0.24, 0.0, 0.0))
    # Dobra grossa chanfrada ao redor da cabeça (acima das sobrancelhas!)
    cuff_prof = [
        (0.144, -0.024),
        (0.168, -0.018),
        (0.172,  0.005),
        (0.166,  0.030),
        (0.148,  0.034),
        (0.138,  0.005),
    ]
    add_lathe(bm, cuff_prof, m_beanie, segs=28, center=(0.0, 0.012, 0.292), rot_euler=(0.26, 0.0, 0.0), closed_loop=True)
    # Etiqueta mostarda na dobra do gorro + pontinha arredondada no topo (Z_local = 0.420 => Z_world = 1.280m!)
    add_beveled_box(bm, (0.092, -0.132, 0.314), (0.034, 0.016, 0.022), m_trim, bevel=0.004, segs=1, rot_euler=(0.26, 0.0, 0.55))
    add_ellipsoid(bm, (0.0, 0.058, 0.392), (0.038, 0.040, 0.028), m_beanie, u_segs=14, v_segs=10)

    parts.append(finalize_mesh_object("Head", bm, pal, location=(0.0, 0.0, 0.86), smooth_angle_deg=48.0, weighted_normal=False))

    # ---- 3 & 4) LEFT ARM (+X Blender -> -X Unity) e RIGHT ARM (-X Blender -> +X Unity) ----
    # Pivô no ombro mais integrado ao tronco em (±0.188, 0.0, 0.775)!
    for side_name, sx in [("LeftArm", 1.0), ("RightArm", -1.0)]:
        bm = bmesh.new()
        pal = MatPaletteHelper()
        m_hoodie = pal.idx("Mat_ClothHoodie")
        m_trim = pal.idx("Mat_ClothHoodieTrim")
        m_skin = pal.idx("Mat_SkinWarm")

        # Ombro arredondado encaixado suavemente no torso
        add_ellipsoid(bm, (0.0, 0.0, 0.0), (0.062, 0.062, 0.062), m_hoodie, u_segs=16, v_segs=12)
        # Manga fofa descendo com leve ângulo natural
        add_capsule_between(bm, (0.0, 0.0, -0.01), (sx * 0.052, -0.025, -0.220), 0.058, 0.050, m_hoodie, segs=18)
        # Punho elástico mostarda
        add_beveled_cyl(
            bm, (sx * 0.056, -0.028, -0.244), 0.048, 0.050, 0.040, m_trim,
            segs=18, bevel=0.006, rot_euler=(0.08, -sx * 0.18, 0.0),
        )
        # Mão arredondada expressiva + polegar sutil voltado para dentro/frente
        add_ellipsoid(bm, (sx * 0.062, -0.035, -0.300), (0.044, 0.046, 0.050), m_skin, u_segs=16, v_segs=12)
        add_ellipsoid(bm, (sx * 0.026, -0.064, -0.292), (0.019, 0.021, 0.025), m_skin, u_segs=10, v_segs=8)

        parts.append(finalize_mesh_object(side_name, bm, pal, location=(sx * 0.188, 0.0, 0.775), smooth_angle_deg=48.0, weighted_normal=False))

    # ---- 5 & 6) LEFT LEG (+X Blender -> -X Unity) e RIGHT LEG (-X Blender -> +X Unity) ----
    # Pivô no quadril em (±0.095, 0.0, 0.440); sola arredondada toca exatamente Z_local = -0.440 => Z_world = 0.000m!
    for side_name, sx in [("LeftLeg", 1.0), ("RightLeg", -1.0)]:
        bm = bmesh.new()
        pal = MatPaletteHelper()
        m_pants = pal.idx("Mat_ClothPants")
        m_boots = pal.idx("Mat_LeatherBoots")
        m_sole = pal.idx("Mat_BootSole")
        m_brass = pal.idx("Mat_Brass")

        # Perna da calça escura descendo do quadril (0 -> -0.28)
        add_capsule_between(bm, (0.0, 0.0, -0.02), (0.0, 0.0, -0.275), 0.070, 0.060, m_pants, segs=18)
        # Barra dobrada da calça
        add_beveled_cyl(bm, (0.0, 0.0, -0.282), 0.066, 0.064, 0.032, m_pants, segs=18, bevel=0.006)
        # Cano da bota de couro
        add_beveled_cyl(bm, (0.0, 0.0, -0.342), 0.060, 0.058, 0.110, m_boots, segs=18, bevel=0.008)
        # Bico/pé da bota voltado para frente (-Y)
        add_ellipsoid(bm, (0.0, -0.042, -0.384), (0.060, 0.100, 0.046), m_boots, u_segs=18, v_segs=12)
        # Sola estilizada oval/arredondada (acompanha o contorno da bota, tocando exatamente Z_local = -0.440!)
        v_sole = add_beveled_cyl(bm, (0.0, 0.0, -0.422), 0.066, 0.064, 0.036, m_sole, segs=22, bevel=0.007)
        bmesh.ops.transform(bm, matrix=Matrix.Translation((0.0, -0.038, 0.0)) @ Matrix.Diagonal((1.0, 1.52, 1.0, 1.0)), verts=v_sole)
        # Pequena fivela de latão na lateral externa da bota
        add_beveled_box(bm, (sx * 0.060, -0.005, -0.338), (0.012, 0.028, 0.022), m_brass, bevel=0.003, segs=1)

        parts.append(finalize_mesh_object(side_name, bm, pal, location=(sx * 0.095, 0.0, 0.440), smooth_angle_deg=45.0, weighted_normal=False))

    return parts


# =============================================================================
# CENA LIMPA, MEDIÇÃO E EXPORTAÇÃO FBX + VALIDAÇÃO ROUND-TRIP
# =============================================================================
def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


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
        "dims_m": [round(dims.x, 4), round(dims.y, 4), round(dims.z, 4)],  # X (larg), Y (prof), Z (alt)
        "tris": tris,
    }


def export_fbx(objs, filepath):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]

    # bake_space_transform funciona perfeitamente quando objetos não têm parentela aninhada complexa;
    # garantimos rotação/escala limpas e exportamos conforme especificação obrigatória!
    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        object_types={"MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="EDGE",
        axis_forward="-Z",
        axis_up="Y",
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=True,
        add_leaf_bones=False,
        path_mode="AUTO",
    )


def validate_fbx_roundtrip(filepath, expected_part_names=None):
    clear_scene()
    bpy.ops.import_scene.fbx(filepath=filepath)
    imported = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    stats = measure_objects(imported)
    part_info = {}
    for o in imported:
        part_info[o.name] = {
            "loc": [round(o.location.x, 4), round(o.location.y, 4), round(o.location.z, 4)],
            "rot_deg": [round(math.degrees(a), 1) for a in o.rotation_euler],
            "mats": [m.name for m in o.data.materials if m is not None],
        }
    ok_names = True
    if expected_part_names:
        ok_names = all(n in part_info for n in expected_part_names)
    return {
        "imported_count": len(imported),
        "expected_names_ok": ok_names,
        "stats_after_import": stats,
        "parts": part_info,
    }


# =============================================================================
# ESTÚDIO DE PRÉVIA LO-FI (EEVEE NEXT: LUZ QUENTE + FILL FRIO + RIM ROXO)
# =============================================================================
def setup_lofi_studio(scene, width=640, height=540, add_grid_floor=True, floor_size=6.0):
    scene.render.engine = "BLENDER_EEVEE_NEXT"
    scene.eevee.taa_render_samples = 28
    scene.render.resolution_x = width
    scene.render.resolution_y = height
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"

    # Color management AgX / Filmic suave
    scene.view_settings.view_transform = "AgX" if "AgX" in [i.identifier for i in scene.view_settings.bl_rna.properties["view_transform"].enum_items] else "Filmic"
    scene.view_settings.exposure = 0.20

    # Mundo escuro aconchegante Lo-Fi
    world = bpy.data.worlds.new("LoFiPreviewWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = hex_lin("#1C1A26")
    bg.inputs["Strength"].default_value = 0.55

    # Piso com grade de 1,0 m x 1,0 m (usando Checker procedural no shader!)
    if add_grid_floor:
        bm = bmesh.new()
        bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=floor_size * 0.5)
        mesh = bpy.data.meshes.new("StudioFloorMesh")
        bm.to_mesh(mesh)
        bm.free()
        floor = bpy.data.objects.new("StudioFloor", mesh)
        floor.location = (0.0, 0.0, -0.001)
        scene.collection.objects.link(floor)

        fmat = bpy.data.materials.new("StudioFloorMat")
        fmat.use_nodes = True
        nt = fmat.node_tree
        bsdf = nt.nodes.get("Principled BSDF")
        bsdf.inputs["Roughness"].default_value = 0.80
        tex_coord = nt.nodes.new("ShaderNodeTexCoord")
        checker = nt.nodes.new("ShaderNodeTexChecker")
        checker.inputs["Scale"].default_value = 2.0  # cada quadrado = 0.5m (2x2 = 1.0m!)
        checker.inputs["Color1"].default_value = hex_lin("#242130")
        checker.inputs["Color2"].default_value = hex_lin("#2D293B")
        nt.links.new(tex_coord.outputs["Object"], checker.inputs["Vector"])
        nt.links.new(checker.outputs["Color"], bsdf.inputs["Base Color"])
        floor.data.materials.append(fmat)

    # 1) Key Light Quente Dourada (frente-esquerda superior)
    key_data = bpy.data.lights.new("KeyWarm", type="AREA")
    key_data.energy = 260.0
    key_data.color = (1.0, 0.82, 0.58)
    key_data.size = 2.4
    key_obj = bpy.data.objects.new("KeyWarm", key_data)
    key_obj.location = (2.6, -3.2, 3.0)
    key_obj.rotation_euler = (Vector((0, 0, 0.6)) - key_obj.location).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(key_obj)

    # 2) Fill Light Azul-Noturno Suave (frente-direita)
    fill_data = bpy.data.lights.new("FillCool", type="AREA")
    fill_data.energy = 85.0
    fill_data.color = (0.58, 0.68, 1.0)
    fill_data.size = 3.0
    fill_obj = bpy.data.objects.new("FillCool", fill_data)
    fill_obj.location = (-3.0, -2.2, 2.0)
    fill_obj.rotation_euler = (Vector((0, 0, 0.5)) - fill_obj.location).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(fill_obj)

    # 3) Rim Light Roxo-Violeta Lo-Fi (trás-cima, destaca silhueta e chanfros!)
    rim_data = bpy.data.lights.new("RimPurple", type="AREA")
    rim_data.energy = 240.0
    rim_data.color = (0.78, 0.38, 1.0)
    rim_data.size = 2.2
    rim_obj = bpy.data.objects.new("RimPurple", rim_data)
    rim_obj.location = (-1.6, 3.2, 2.6)
    rim_obj.rotation_euler = (Vector((0, 0, 0.7)) - rim_obj.location).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(rim_obj)

    # Câmera
    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.lens = 52.0
    cam_obj = bpy.data.objects.new("PreviewCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj
    return cam_obj


def aim_camera_at_bbox(cam_obj, min_co, max_co, azim_deg=-34.0, elev_deg=24.0, fill_ratio=1.35):
    center = (Vector(min_co) + Vector(max_co)) * 0.5
    size = Vector(max_co) - Vector(min_co)
    radius = max(size.length * 0.5, 0.25)

    fov_rad = cam_obj.data.angle
    dist = (radius / math.sin(fov_rad * 0.5)) * fill_ratio

    az = math.radians(azim_deg)
    el = math.radians(elev_deg)
    # Frente do objeto é -Y -> azim=0 olha de -Y para +Y
    dir_vec = Vector((
        math.sin(az) * math.cos(el),
        -math.cos(az) * math.cos(el),
        math.sin(el),
    ))
    cam_obj.location = center + dir_vec * dist
    cam_obj.rotation_euler = (center - cam_obj.location).to_track_quat("-Z", "Y").to_euler()


def render_to_rgba_array(scene, tmp_path):
    scene.render.filepath = tmp_path
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(tmp_path)
    w, h = img.size[0], img.size[1]
    arr = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(arr)
    bpy.data.images.remove(img)
    return arr.reshape((h, w, 4))


def save_grid_image(tiles_rgba, cols, rows, out_path, gap=8):
    th, tw, _ = tiles_rgba[0].shape
    out_w = cols * tw + (cols + 1) * gap
    out_h = rows * th + (rows + 1) * gap
    canvas = np.zeros((out_h, out_w, 4), dtype=np.float32)
    canvas[:, :, 0] = 0.05
    canvas[:, :, 1] = 0.045
    canvas[:, :, 2] = 0.075
    canvas[:, :, 3] = 1.0

    for idx, tile in enumerate(tiles_rgba):
        r = idx // cols
        c = idx % cols
        # No Blender image pixels são bottom-to-top -> linha 0 fica no topo (maior y)
        y0 = out_h - (r + 1) * (th + gap)
        x0 = gap + c * (tw + gap)
        canvas[y0:y0 + th, x0:x0 + tw, :] = tile

    img = bpy.data.images.new("GridOut", width=out_w, height=out_h, alpha=True)
    img.pixels.foreach_set(canvas.ravel())
    img.filepath_raw = out_path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


# =============================================================================
# PIPELINE PRINCIPAL
# =============================================================================
ASSETS_DEF = [
    ("VasoBarro_LoFi",            build_vaso_barro,            None),
    ("LuminariaUV_4Hastes",       build_luminaria_uv,          None),
    ("EstanteArmazenamento_LoFi", build_estante_armazenamento, None),
    ("BancadaEmbalagem_LoFi",     build_bancada_embalagem,     None),
    ("CozinhaComestiveis_LoFi",   build_cozinha_comestiveis,   None),
    ("VaralCura_LoFi",            build_varal_cura,            None),
    ("InfusorTerpenos_LoFi",      build_infusor_terpenos,      None),
    ("AvatarAlquimista_LoFi",     build_avatar_alquimista,     ["Head", "Torso", "LeftArm", "RightArm", "LeftLeg", "RightLeg"]),
]


def main():
    report = {}
    tile_arrays = []
    tmp_render = os.path.join(OUT_PREVIEWS_DIR, "_tmp_tile.png")

    # 1) Construir, exportar FBX, renderizar tile individual e validar round-trip
    for asset_name, builder_fn, expected_parts in ASSETS_DEF:
        clear_scene()
        objs = builder_fn()
        stats = measure_objects(objs)

        fbx_path = os.path.join(OUT_MODELS_DIR, asset_name + ".fbx")
        export_fbx(objs, fbx_path)

        # Render prévia individual em 3/4 isométrico Lo-Fi
        cam = setup_lofi_studio(bpy.context.scene, width=640, height=540, add_grid_floor=True, floor_size=5.0)
        az = -32.0 if asset_name != "AvatarAlquimista_LoFi" else -26.0
        el = 24.0 if asset_name != "AvatarAlquimista_LoFi" else 14.0
        aim_camera_at_bbox(cam, stats["min_blender"], stats["max_blender"], azim_deg=az, elev_deg=el, fill_ratio=1.22)
        tile_arrays.append(render_to_rgba_array(bpy.context.scene, tmp_render))

        # Se for o Avatar, gerar folha multi-vistas (Frente, 3/4, Perfil, Costas)!
        if asset_name == "AvatarAlquimista_LoFi":
            avatar_tiles = []
            for a_az, a_el in [(0.0, 10.0), (-32.0, 14.0), (-90.0, 10.0), (180.0, 10.0)]:
                aim_camera_at_bbox(cam, stats["min_blender"], stats["max_blender"], azim_deg=a_az, elev_deg=a_el, fill_ratio=1.20)
                avatar_tiles.append(render_to_rgba_array(bpy.context.scene, tmp_render))
            save_grid_image(avatar_tiles, cols=4, rows=1, out_path=os.path.join(OUT_PREVIEWS_DIR, "04_Avatar_Vistas_Multiplas.png"))

        # Validação round-trip reimportando o FBX exportado!
        rt = validate_fbx_roundtrip(fbx_path, expected_part_names=expected_parts)
        report[asset_name] = {
            "fbx": fbx_path,
            "stats_blender": stats,
            "roundtrip": rt,
        }
        print(
            f"[OK] {asset_name}.fbx | Dims (X,Y,Z): {stats['dims_m']} m | "
            f"MinZ: {stats['min_blender'][2]} | Tris: {stats['tris']} | "
            f"RoundTripParts: {rt['imported_count']} (names_ok={rt['expected_names_ok']})"
        )

    # 2) Salvar as 2 grades de contato 2x2 (1304x1104)
    save_grid_image(tile_arrays[0:4], cols=2, rows=2, out_path=os.path.join(OUT_PREVIEWS_DIR, "01_Grade_Estacoes_1_a_4.png"))
    save_grid_image(tile_arrays[4:8], cols=2, rows=2, out_path=os.path.join(OUT_PREVIEWS_DIR, "02_Grade_Estacoes_5_a_8.png"))

    # 3) Renderizar Diorama de Conjunto + Prova de Escala (incluindo Vaso EMBAIXO da Luminária UV!)
    clear_scene()
    diorama_placements = [
        # Fileira traseira (Y = +1.1): móveis 2x1 e estante
        ("EstanteArmazenamento_LoFi", (-2.6,  1.2, 0.0)),
        ("CozinhaComestiveis_LoFi",   (-0.8,  1.2, 0.0)),
        ("InfusorTerpenos_LoFi",      ( 1.3,  1.2, 0.0)),
        ("VaralCura_LoFi",            ( 3.3,  1.2, 0.0)),
        # Fileira frontal (Y = -0.8): Vaso DENTRO da Luminária UV + Bancada + Avatar em frente!
        ("VasoBarro_LoFi",            (-1.8, -0.7, 0.0)),
        ("LuminariaUV_4Hastes",       (-1.8, -0.7, 0.0)),  # EXATAMENTE EM CIMA DO VASO!
        ("BancadaEmbalagem_LoFi",     ( 0.6, -0.7, 0.0)),
        ("AvatarAlquimista_LoFi",     ( 0.6, -1.65, 0.0)),
    ]
    all_diorama_objs = []
    for name, pos in diorama_placements:
        fbx_path = os.path.join(OUT_MODELS_DIR, name + ".fbx")
        before = set(bpy.context.scene.objects)
        bpy.ops.import_scene.fbx(filepath=fbx_path)
        new_objs = [o for o in bpy.context.scene.objects if o not in before]
        # Agrupa via offset de posição mantendo hierarquia
        for o in new_objs:
            if o.parent is None:
                o.location += Vector(pos)
            all_diorama_objs.append(o)

    cam = setup_lofi_studio(bpy.context.scene, width=1600, height=900, add_grid_floor=True, floor_size=12.0)
    cam.data.lens = 45.0
    # Reforça iluminação para a cena larga do diorama
    for obj in bpy.context.scene.objects:
        if obj.type == "LIGHT":
            obj.location *= 1.8
            obj.data.energy *= 2.6
            obj.data.size *= 1.8

    # Luz UV violeta extra sob a luminária no diorama para mostrar o mood!
    uv_pt = bpy.data.lights.new("DioramaUvSpot", type="POINT")
    uv_pt.energy = 38.0
    uv_pt.color = (0.76, 0.34, 1.0)
    uv_pt.shadow_soft_size = 0.25
    uv_obj = bpy.data.objects.new("DioramaUvSpot", uv_pt)
    uv_obj.location = (-1.8, -0.7, 1.25)
    bpy.context.scene.collection.objects.link(uv_obj)

    aim_camera_at_bbox(cam, (-3.1, -2.0, 0.0), (4.2, 1.6, 1.55), azim_deg=-24.0, elev_deg=26.0, fill_ratio=1.08)
    bpy.context.scene.render.filepath = os.path.join(OUT_PREVIEWS_DIR, "03_Diorama_Conjunto_Escala.png")
    bpy.ops.render.render(write_still=True)

    if os.path.exists(tmp_render):
        os.remove(tmp_render)

    report_path = os.path.join(OUT_PREVIEWS_DIR, "relatorio_geracao.json")
    with open(report_path, "w", encoding="utf-8") as f:
        json.dump(report, f, indent=2, ensure_ascii=False)
    print(f"\n[CONCLUIDO] Relatorio salvo em: {report_path}")


if __name__ == "__main__":
    main()
