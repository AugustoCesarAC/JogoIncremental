# -*- coding: utf-8 -*-
"""
Gerador da Onda Automacao Tier 1 + Colecionaveis ★5 — Stylized Lo-Fi Diorama (Mid-Poly Chanfrado)
Projeto: Alquimista Urbano Lo-Fi (JogoIncremental)
Blender 4.5 + EEVEE Next + Principled BSDF (compativel com Unity 6000.4 URP)

Escreve EXCLUSIVAMENTE na pasta de staging:
  C:/Users/acsil/.gemini/antigravity/brain/a8254830-7793-4a27-91a8-070323c8c6e4/scratch/onda_automacao_blender/
    - models/*.fbx (13 modelos)
    - icons/icon_*.png (13 icones 256x256 RGBA transparentes, enquadramento ~82%)
    - previas/LoteA_Automacao_Contato.png
    - previas/LoteB_Colecionaveis_Contato.png
    - previas/LoteA_Icones256_Contato.png
    - previas/LoteB_Icones256_Contato.png
    - previas/relatorio_onda_automacao.json

Convencoes tecnicas (identicas as Levas 1 e 2 do projeto):
  - 1 unidade = 1 metro.
  - Pivo no centro da base (0, 0, 0) com MinZ == 0.000 m no Blender (MinY == 0.000 m na Unity).
  - Frente em -Y no Blender (+Z na Unity); Esquerda -X Unity = +X Blender.
  - Exportacao FBX: axis_forward='-Z', axis_up='Y', use_mesh_modifiers=True,
    apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True.
"""

import json
import math
import os

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector

# =============================================================================
# CAMINHOS DE SAIDA (APENAS STAGING)
# =============================================================================
SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
STAGING_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, ".."))
OUT_MODELS_DIR = os.path.join(STAGING_ROOT, "models")
OUT_ICONS_DIR = os.path.join(STAGING_ROOT, "icons")
OUT_PREVIEWS_DIR = os.path.join(STAGING_ROOT, "previas")

os.makedirs(OUT_MODELS_DIR, exist_ok=True)
os.makedirs(OUT_ICONS_DIR, exist_ok=True)
os.makedirs(OUT_PREVIEWS_DIR, exist_ok=True)


# =============================================================================
# PALETA DE MATERIAIS STYLIZED LO-FI (PRINCIPLED BSDF — COMPATIVEL URP)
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
    # Madeiras Lo-Fi
    "Mat_WarmWood":         dict(color="#8A5634", rough=0.50, metal=0.00),
    "Mat_DarkWood":         dict(color="#3E2314", rough=0.54, metal=0.00),
    "Mat_LightWood":        dict(color="#B87E4E", rough=0.46, metal=0.00),
    "Mat_NobleWood":        dict(color="#5A2D18", rough=0.38, metal=0.00, coat=0.32),

    # Metais Industriais e Artesanais
    "Mat_Brass":            dict(color="#DCA94A", rough=0.26, metal=0.88),
    "Mat_AgedBrass":        dict(color="#A47428", rough=0.34, metal=0.86),
    "Mat_GoldVinyl":        dict(color="#F6C84C", rough=0.18, metal=0.92, coat=0.50),
    "Mat_GoldGroove":       dict(color="#B68324", rough=0.34, metal=0.88),
    "Mat_Copper":           dict(color="#D67647", rough=0.26, metal=0.90),
    "Mat_PolishedCopper":   dict(color="#EE8852", rough=0.16, metal=0.94, coat=0.45),
    "Mat_DarkSteel":        dict(color="#2D323E", rough=0.40, metal=0.76),
    "Mat_BrushedSteel":     dict(color="#A4AEB9", rough=0.28, metal=0.86),
    "Mat_Chrome":           dict(color="#DCE3EC", rough=0.14, metal=0.95),
    "Mat_IndustrialGrey":   dict(color="#68727E", rough=0.38, metal=0.42),
    "Mat_IndustrialDark":   dict(color="#434A56", rough=0.42, metal=0.54),
    "Mat_FilterMesh":       dict(color="#555E6B", rough=0.44, metal=0.72),
    "Mat_FilterPleat":      dict(color="#EFE6D2", rough=0.68, metal=0.00),
    "Mat_FilterPleatShade": dict(color="#BEB39C", rough=0.76, metal=0.00),

    # Neutros / Plasticos / Tecidos
    "Mat_MatRubber":        dict(color="#1E2129", rough=0.84, metal=0.00),
    "Mat_CreamCeramic":     dict(color="#EFE5D2", rough=0.36, metal=0.00),
    "Mat_RetroBeige":       dict(color="#D4C9B6", rough=0.38, metal=0.04, coat=0.25),
    "Mat_Terracotta":       dict(color="#C9593B", rough=0.60, metal=0.00),
    "Mat_LeverRed":         dict(color="#D43B34", rough=0.30, metal=0.08, coat=0.45),
    "Mat_FanTeal":          dict(color="#2E7484", rough=0.30, metal=0.14, coat=0.48),
    "Mat_FanBodyBlue":      dict(color="#364A5A", rough=0.34, metal=0.26, coat=0.35),
    "Mat_VelvetBurgundy":   dict(color="#6E1D2E", rough=0.90, metal=0.00),
    "Mat_VelvetTrim":       dict(color="#E2B24E", rough=0.46, metal=0.55),
    "Mat_VinylSleeveBg":    dict(color="#2E234A", rough=0.56, metal=0.00),
    "Mat_VinylSleeveHill":  dict(color="#4C3575", rough=0.58, metal=0.00),
    "Mat_VinylLabelPurple": dict(color="#7A3EB8", rough=0.42, metal=0.00),
    "Mat_SunsetCoral":      dict(color="#F26B4E", rough=0.36, metal=0.00, emit="#DE5238", emit_str=0.45),

    # Organico / Broto / Vidros Translúcidos
    "Mat_SproutStem":       dict(color="#2D963C", rough=0.42, metal=0.00, emit="#1C742A", emit_str=0.40),
    "Mat_SproutLeaf":       dict(color="#7CFF5E", rough=0.36, metal=0.00, emit="#4BE038", emit_str=0.85),
    "Mat_AmberGlass":       dict(color="#C8661A", rough=0.06, metal=0.02, coat=0.95, alpha=0.38, blended=True),
    "Mat_LanternGlass":     dict(color="#FFF2D4", rough=0.08, metal=0.02, coat=0.95, alpha=0.24, blended=True),
    "Mat_VialGlass":        dict(color="#D6F2FF", rough=0.06, metal=0.04, coat=1.00, alpha=0.18, blended=True),
    "Mat_MeterGlass":       dict(color="#DCF0FA", rough=0.06, metal=0.04, coat=0.95, alpha=0.22, blended=True),

    # Emissivos Lo-Fi
    "Mat_AmberGlow":        dict(color="#FFB547", rough=0.20, metal=0.00, emit="#FF9624", emit_str=2.8),
    "Mat_AmberLiquid":      dict(color="#E88820", rough=0.16, metal=0.00, emit="#C86412", emit_str=1.2),
    "Mat_LanternFlame":     dict(color="#FFE484", rough=0.15, metal=0.00, emit="#FFA82B", emit_str=4.5),
    "Mat_LedGreen":         dict(color="#4CF27E", rough=0.18, metal=0.00, emit="#2CE062", emit_str=3.8),
    "Mat_EmeraldLiquid":    dict(color="#12A658", rough=0.12, metal=0.00, emit="#0E8C48", emit_str=0.85, alpha=0.30, blended=True),
    "Mat_EmeraldCore":      dict(color="#48FF96", rough=0.14, metal=0.00, emit="#2CE87A", emit_str=2.4),
    "Mat_DropletGlow":      dict(color="#FFC44D", rough=0.08, metal=0.00, emit="#FFA024", emit_str=2.2, coat=0.95),
    "Mat_Cork":             dict(color="#BA8654", rough=0.82, metal=0.00),
}


def get_material(name):
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    spec = MATERIAL_SPECS[name]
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


class MatPaletteHelper:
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
def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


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
    bmesh.ops.transform(bm, matrix=Matrix.Diagonal((sx, sy, sz, 1.0)), verts=verts)

    max_bevel = min(sx, sy, sz) * 0.42
    b_amt = min(bevel, max_bevel)
    if b_amt > 0.0003:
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
    max_b = min(r_bot, r_top, height * 0.42) * 0.45
    b_amt = min(bevel, max_b)
    if b_amt > 0.0003:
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


def add_lathe(bm, profile_rz, mat_idx, segs=32, center=(0, 0, 0), rot_euler=None, closed_loop=False):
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
                sn = (s + 1) % segs
                try:
                    f = bm.faces.new((v0, r1[s], r1[sn]))
                    f.material_index = mat_idx
                except ValueError:
                    pass
        elif len(r1) == 1:
            v1 = r1[0]
            for s in range(segs):
                sn = (s + 1) % segs
                try:
                    f = bm.faces.new((r0[s], v1, r0[sn]))
                    f.material_index = mat_idx
                except ValueError:
                    pass
        else:
            for s in range(segs):
                sn = (s + 1) % segs
                try:
                    f = bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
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
    pts = [Vector(p) for p in points]
    if len(pts) < 2:
        return []
    if isinstance(radius, (int, float)):
        radii = [float(radius)] * len(pts)
    else:
        radii = [float(r) for r in radius]

    tangents = []
    for i in range(len(pts)):
        if i == 0:
            t = (pts[1] - pts[0]).normalized()
        elif i == len(pts) - 1:
            t = (pts[-1] - pts[-2]).normalized()
        else:
            t = (pts[i + 1] - pts[i]).normalized() + (pts[i] - pts[i - 1]).normalized()
            t = (pts[i + 1] - pts[i]).normalized() if t.length < 1e-6 else t.normalized()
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
        r = radii[i]
        ring = []
        for s in range(segs):
            ang = (2.0 * math.pi * s) / segs
            offset = (math.cos(ang) * normal + math.sin(ang) * binormal) * r
            v = bm.verts.new(p + offset)
            ring.append(v)
            all_verts.append(v)
        rings.append(ring)

    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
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


def add_torus(bm, center, major_r, minor_r, mat_idx, major_segs=32, minor_segs=12, rot_euler=None):
    rings = []
    all_verts = []
    for i in range(major_segs):
        theta = (2.0 * math.pi * i) / major_segs
        ct, st = math.cos(theta), math.sin(theta)
        ring = []
        for j in range(minor_segs):
            phi = (2.0 * math.pi * j) / minor_segs
            cp, sp = math.cos(phi), math.sin(phi)
            r = major_r + minor_r * cp
            v = bm.verts.new((r * ct, r * st, minor_r * sp))
            ring.append(v)
            all_verts.append(v)
        rings.append(ring)

    for i in range(major_segs):
        r0 = rings[i]
        r1 = rings[(i + 1) % major_segs]
        for j in range(minor_segs):
            jn = (j + 1) % minor_segs
            f = bm.faces.new((r0[j], r1[j], r1[jn], r0[jn]))
            f.material_index = mat_idx

    _apply_transform_and_mat(bm, all_verts, mat_idx, center=center, rot_euler=rot_euler)
    return all_verts


def add_arc_beam(bm, pivot_xy, r_inner, r_outer, z_bot, z_top, ang_start, ang_end, mat_idx, segs=18, bevel=0.006):
    """Cria viga curva de secao retangular chanfrada ao longo de um arco circular no plano XY."""
    px, py = pivot_xy
    b = min(bevel, (r_outer - r_inner) * 0.28, (z_top - z_bot) * 0.28)
    # Perfil 2D (r, z) com 8 pontos chanfrados
    profile = [
        (r_inner + b, z_bot),
        (r_outer - b, z_bot),
        (r_outer,     z_bot + b),
        (r_outer,     z_top - b),
        (r_outer - b, z_top),
        (r_inner + b, z_top),
        (r_inner,     z_top - b),
        (r_inner,     z_bot + b),
    ]
    rings = []
    all_verts = []
    for i in range(segs + 1):
        t = i / segs
        ang = ang_start + (ang_end - ang_start) * t
        ca, sa = math.cos(ang), math.sin(ang)
        ring = []
        for r, z in profile:
            v = bm.verts.new((px + r * ca, py + r * sa, z))
            ring.append(v)
            all_verts.append(v)
        rings.append(ring)

    np_ = len(profile)
    for i in range(segs):
        r0, r1 = rings[i], rings[i + 1]
        for j in range(np_):
            jn = (j + 1) % np_
            f = bm.faces.new((r0[j], r0[jn], r1[jn], r1[j]))
            f.material_index = mat_idx

    f0 = bm.faces.new(list(reversed(rings[0])))
    f0.material_index = mat_idx
    f1 = bm.faces.new(rings[-1])
    f1.material_index = mat_idx
    return all_verts


def add_extruded_poly(bm, pts_2d, thickness, mat_idx, center=(0, 0, 0), rot_euler=None, bevel_z=0.0):
    """Extruda um poligono 2D convexo ou estrelado no plano XY de -thickness/2 a +thickness/2."""
    n = len(pts_2d)
    hz = thickness * 0.5
    all_verts = []

    if bevel_z > 1e-4 and bevel_z < hz * 0.9:
        cx = sum(p[0] for p in pts_2d) / n
        cy = sum(p[1] for p in pts_2d) / n
        # Encolhe levemente as tampas para criar chanfro elegante
        scale_in = 0.88
        bot_in = [bm.verts.new((cx + (p[0] - cx) * scale_in, cy + (p[1] - cy) * scale_in, -hz)) for p in pts_2d]
        bot_out = [bm.verts.new((p[0], p[1], -hz + bevel_z)) for p in pts_2d]
        top_out = [bm.verts.new((p[0], p[1],  hz - bevel_z)) for p in pts_2d]
        top_in = [bm.verts.new((cx + (p[0] - cx) * scale_in, cy + (p[1] - cy) * scale_in,  hz)) for p in pts_2d]
        rings = [bot_in, bot_out, top_out, top_in]
        for r in rings:
            all_verts.extend(r)
        for ri in range(len(rings) - 1):
            r0, r1 = rings[ri], rings[ri + 1]
            for i in range(n):
                ni = (i + 1) % n
                f = bm.faces.new((r0[i], r0[ni], r1[ni], r1[i]))
                f.material_index = mat_idx
        vc_b = bm.verts.new((cx, cy, -hz))
        vc_t = bm.verts.new((cx, cy,  hz))
        all_verts.extend([vc_b, vc_t])
        for i in range(n):
            ni = (i + 1) % n
            fb = bm.faces.new((vc_b, bot_in[ni], bot_in[i]))
            fb.material_index = mat_idx
            ft = bm.faces.new((vc_t, top_in[i], top_in[ni]))
            ft.material_index = mat_idx
    else:
        bot = [bm.verts.new((p[0], p[1], -hz)) for p in pts_2d]
        top = [bm.verts.new((p[0], p[1],  hz)) for p in pts_2d]
        all_verts.extend(bot)
        all_verts.extend(top)
        cx = sum(p[0] for p in pts_2d) / n
        cy = sum(p[1] for p in pts_2d) / n
        vc_b = bm.verts.new((cx, cy, -hz))
        vc_t = bm.verts.new((cx, cy,  hz))
        all_verts.extend([vc_b, vc_t])
        for i in range(n):
            ni = (i + 1) % n
            f = bm.faces.new((bot[i], bot[ni], top[ni], top[i]))
            f.material_index = mat_idx
            fb = bm.faces.new((vc_b, bot[ni], bot[i]))
            fb.material_index = mat_idx
            ft = bm.faces.new((vc_t, top[i], top[ni]))
            ft.material_index = mat_idx

    _apply_transform_and_mat(bm, all_verts, mat_idx, center=center, rot_euler=rot_euler)
    return all_verts


def add_star_3d(bm, center, r_outer, r_inner, thickness, mat_idx, rot_euler=None):
    """Estrela de 5 pontas real em 3D com relevo facetado."""
    pts = []
    for i in range(10):
        ang = math.pi * 0.5 + (2.0 * math.pi * i) / 10.0
        r = r_outer if i % 2 == 0 else r_inner
        pts.append((r * math.cos(ang), r * math.sin(ang)))
    return add_extruded_poly(bm, pts, thickness, mat_idx, center=center, rot_euler=rot_euler, bevel_z=thickness * 0.32)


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


def snap_min_z_to_zero(objs):
    """Garante MinZ == 0.0000 exato no conjunto sem alterar pivo XY."""
    deps = bpy.context.evaluated_depsgraph_get()
    min_z = 1e9
    for obj in objs:
        ev = obj.evaluated_get(deps)
        mesh = ev.to_mesh()
        for v in mesh.vertices:
            w = obj.matrix_world @ v.co
            if w.z < min_z:
                min_z = w.z
        ev.to_mesh_clear()

    if abs(min_z) > 1e-6:
        for obj in objs:
            for v in obj.data.vertices:
                v.co.z -= min_z
            obj.data.update()


# =============================================================================
# LOTE A — AUTOMACAO TIER 1 & EQUIPAMENTOS (7 MODELOS)
# =============================================================================

# 1. ESTEIRA DE ROLETES RETA (1.00 x 1.00 x 0.24 m, fluxo para -Y / +Z Unity)
def build_esteira_roletes():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_dwood = pal.idx("Mat_DarkWood")
    m_wood = pal.idx("Mat_WarmWood")
    m_steel = pal.idx("Mat_DarkSteel")
    m_brushed = pal.idx("Mat_BrushedSteel")
    m_brass = pal.idx("Mat_Brass")
    m_rubber = pal.idx("Mat_MatRubber")
    m_amber = pal.idx("Mat_AmberGlow")

    # 4 pes emborrachados baixos + sapatas metalicas (Z = 0.000..0.060)
    for sx in (-0.435, 0.435):
        for sy in (-0.420, 0.420):
            add_beveled_cyl(bm, (sx, sy, 0.012), 0.036, 0.032, 0.024, m_rubber, segs=16, bevel=0.004)
            add_beveled_box(bm, (sx, sy, 0.052), (0.072, 0.072, 0.060), m_steel, bevel=0.006, segs=2)

    # Bandeja/travessas estruturais inferiores (Z = 0.068..0.118)
    add_beveled_box(bm, (0.0, 0.0, 0.092), (0.820, 0.900, 0.036), m_steel, bevel=0.008, segs=2)
    for sy in (-0.36, 0.0, 0.36):
        add_beveled_box(bm, (0.0, sy, 0.115), (0.850, 0.056, 0.034), m_steel, bevel=0.006, segs=2)

    # 2 Longarinas laterais principais: madeira escura + trilho superior aco escovado + guias chanfradas ate Z=0.240
    for sx in (-0.440, 0.440):
        # Corpo principal de madeira escura (Y = -0.498..+0.498 -> 1.00 m exato!)
        add_beveled_box(bm, (sx, 0.0, 0.146), (0.096, 0.996, 0.132), m_dwood, bevel=0.012, segs=2)
        # Friso de madeira quente na face externa
        side_sign = 1.0 if sx > 0 else -1.0
        add_beveled_box(bm, (sx + side_sign * 0.044, 0.0, 0.146), (0.016, 0.860, 0.066), m_wood, bevel=0.005, segs=2)
        # Guia superior chanfrada de aco escovado (topo em Z = 0.236 m!)
        add_beveled_box(bm, (sx + side_sign * 0.010, 0.0, 0.216), (0.076, 0.992, 0.040), m_brushed, bevel=0.009, segs=2)
        # Cantoneiras metalicas de emenda nas pontas (-Y e +Y) + rebites de latao
        for sy in (-0.470, 0.470):
            add_beveled_box(bm, (sx, sy, 0.148), (0.102, 0.050, 0.140), m_steel, bevel=0.007, segs=2)
            add_beveled_cyl(
                bm, (sx + side_sign * 0.052, sy, 0.160), 0.011, 0.011, 0.008, m_brass,
                segs=12, bevel=0.002, rot_euler=(0.0, math.pi * 0.5, 0.0),
            )

    # 6 Roletes metalicos cilindricos ao longo do eixo Y (Z centro = 0.168, raio = 0.040 -> topo em 0.208 m)
    roller_ys = [-0.390, -0.234, -0.078, 0.078, 0.234, 0.390]
    for ry in roller_ys:
        # Corpo do rolete em aco escovado
        add_beveled_cyl(
            bm, (0.0, ry, 0.168), 0.040, 0.040, 0.768, m_brushed,
            segs=24, bevel=0.006, bev_segs=2, rot_euler=(0.0, math.pi * 0.5, 0.0),
        )
        # Anel sutil central escuro de tracao/borracha em cada rolete
        for rx_ring in (-0.22, 0.22):
            add_beveled_cyl(
                bm, (rx_ring, ry, 0.168), 0.0415, 0.0415, 0.022, m_steel,
                segs=24, bevel=0.003, rot_euler=(0.0, math.pi * 0.5, 0.0),
            )
        # Mancais/rolamentos de latao nas extremidades + eixo de aco escuro
        for sx in (-0.392, 0.392):
            add_beveled_cyl(
                bm, (sx, ry, 0.168), 0.024, 0.024, 0.020, m_brass,
                segs=16, bevel=0.003, rot_euler=(0.0, math.pi * 0.5, 0.0),
            )
        add_beveled_cyl(
            bm, (0.0, ry, 0.168), 0.012, 0.012, 0.840, m_steel,
            segs=12, bevel=0.002, rot_euler=(0.0, math.pi * 0.5, 0.0),
        )

    # Seta ambar discreta nos dois trilhos superiores apontando para -Y (frente / +Z Unity)
    arrow_pts = [
        (0.0, -0.090),
        (0.030, -0.025),
        (0.013, -0.025),
        (0.013,  0.075),
        (-0.013, 0.075),
        (-0.013, -0.025),
        (-0.030, -0.025),
    ]
    for sx in (-0.450, 0.450):
        add_extruded_poly(bm, arrow_pts, 0.007, m_amber, center=(sx, -0.02, 0.237), bevel_z=0.0015)

    # Chevron discreto ambar na travessa frontal (-Y) para leitura de frente
    chev_pts = [
        (0.0, -0.052),
        (0.105, 0.022),
        (0.070, 0.042),
        (0.0, -0.010),
        (-0.070, 0.042),
        (-0.105, 0.022),
    ]
    add_extruded_poly(bm, chev_pts, 0.012, m_amber, center=(0.0, -0.440, 0.114), bevel_z=0.003)

    # Pequeno motor/caixa de acionamento embutido sob a borda (sem estourar 1.0x1.0)
    add_beveled_cyl(
        bm, (0.310, 0.340, 0.068), 0.042, 0.042, 0.145, m_steel,
        segs=18, bevel=0.006, rot_euler=(math.pi * 0.5, 0.0, 0.0),
    )
    add_beveled_cyl(
        bm, (0.310, 0.262, 0.068), 0.026, 0.026, 0.020, m_brass,
        segs=16, bevel=0.004, rot_euler=(math.pi * 0.5, 0.0, 0.0),
    )

    obj = finalize_mesh_object("EsteiraRoletes_LoFi", bm, pal, smooth_angle_deg=40.0)
    snap_min_z_to_zero([obj])
    return [obj]


# 2. ESTEIRA CURVA 90° (1.00 x 1.00 x 0.24 m, entrada +Y -> saida -X Blender / +X Unity)
def build_esteira_curva():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_dwood = pal.idx("Mat_DarkWood")
    m_wood = pal.idx("Mat_WarmWood")
    m_steel = pal.idx("Mat_DarkSteel")
    m_brushed = pal.idx("Mat_BrushedSteel")
    m_brass = pal.idx("Mat_Brass")
    m_rubber = pal.idx("Mat_MatRubber")
    m_amber = pal.idx("Mat_AmberGlow")

    # Pivo da curva em C = (-0.50, +0.50): ang=0 -> borda +Y; ang=-pi/2 -> borda -X
    px, py = -0.50, 0.50
    ang_start = 0.0
    ang_end = -math.pi * 0.5

    # 4 pes emborrachados estrategicos sob o trilho externo e poste interno
    foot_coords = [
        ( 0.430,  0.425),
        ( 0.165, -0.165),
        (-0.425, -0.430),
        (-0.415,  0.415),
    ]
    for fx, fy in foot_coords:
        add_beveled_cyl(bm, (fx, fy, 0.012), 0.036, 0.032, 0.024, m_rubber, segs=16, bevel=0.004)
        add_beveled_cyl(bm, (fx, fy, 0.052), 0.034, 0.034, 0.060, m_steel, segs=16, bevel=0.005)

    # Bandeja estrutural curva inferior (Z = 0.072..0.112)
    add_arc_beam(bm, (px, py), 0.115, 0.905, 0.074, 0.112, ang_start, ang_end, m_steel, segs=18, bevel=0.006)

    # Trilho externo curvado: corpo de madeira escura (R=0.895..0.992, Z=0.080..0.212) + guia superior aco escovado ate Z=0.240
    add_arc_beam(bm, (px, py), 0.895, 0.992, 0.080, 0.210, ang_start, ang_end, m_dwood, segs=22, bevel=0.010)
    add_arc_beam(bm, (px, py), 0.968, 0.998, 0.112, 0.180, ang_start, ang_end, m_wood, segs=22, bevel=0.005)
    add_arc_beam(bm, (px, py), 0.910, 0.995, 0.202, 0.240, ang_start, ang_end, m_brushed, segs=22, bevel=0.008)

    # Guia interna curvada + poste de pivo no canto (-0.50, +0.50)
    add_arc_beam(bm, (px, py), 0.018, 0.118, 0.080, 0.210, ang_start, ang_end, m_dwood, segs=12, bevel=0.008)
    add_arc_beam(bm, (px, py), 0.020, 0.105, 0.202, 0.240, ang_start, ang_end, m_brushed, segs=12, bevel=0.007)
    add_beveled_cyl(bm, (-0.435, 0.435, 0.155), 0.056, 0.052, 0.165, m_steel, segs=18, bevel=0.008)
    add_beveled_cyl(bm, (-0.435, 0.435, 0.236), 0.036, 0.032, 0.014, m_brass, segs=18, bevel=0.003)

    # Cantoneiras de emenda nas duas bocas (+Y e -X)
    add_beveled_box(bm, (0.445, 0.472, 0.148), (0.106, 0.052, 0.140), m_steel, bevel=0.007, segs=2)
    add_beveled_box(bm, (-0.472, -0.445, 0.148), (0.052, 0.106, 0.140), m_steel, bevel=0.007, segs=2)

    # 6 Roletes conicos em leque (mais finos no interior, mais grossos no exterior!)
    n_rollers = 6
    for i in range(n_rollers):
        t = (i + 0.5) / n_rollers
        ang = ang_start + (ang_end - ang_start) * t
        r_mid = 0.505
        length = 0.745
        cx = px + r_mid * math.cos(ang)
        cy = py + r_mid * math.sin(ang)
        # Cilindro nativo tem eixo em Z (-height/2 -> r_bot, +height/2 -> r_top).
        # Rotacionando em Y por +pi/2 alinha +Z com +X; depois rot Z por ang alinha +Z com vetor radial para fora!
        rot = (0.0, math.pi * 0.5, ang)
        add_beveled_cyl(
            bm, (cx, cy, 0.168), 0.022, 0.044, length, m_brushed,
            segs=22, bevel=0.005, bev_segs=2, rot_euler=rot,
        )
        # Eixo central e mancais de latao
        add_beveled_cyl(bm, (cx, cy, 0.168), 0.011, 0.011, 0.815, m_steel, segs=12, bevel=0.002, rot_euler=rot)
        for rr, rad_b in [(0.128, 0.020), (0.885, 0.028)]:
            bx = px + rr * math.cos(ang)
            by = py + rr * math.sin(ang)
            add_beveled_cyl(bm, (bx, by, 0.168), rad_b, rad_b, 0.018, m_brass, segs=14, bevel=0.003, rot_euler=rot)

    # Seta ambar curva sobre o trilho externo apontando no sentido do fluxo (+Y -> -X)
    add_arc_beam(bm, (px, py), 0.942, 0.964, 0.238, 0.246, -math.radians(20.0), -math.radians(60.0), m_amber, segs=10, bevel=0.002)
    # Ponta triangular da seta em ang = -66° apontando tangente (-sin(ang), cos(ang)) -> sentido negativo de ang!
    ang_tip = -math.radians(62.0)
    r_tip = 0.953
    tx = px + r_tip * math.cos(ang_tip)
    ty = py + r_tip * math.sin(ang_tip)
    # Tangente no sentido decrescente de angulo: (+sin(ang), -cos(ang))
    tip_pts = [
        (0.0, -0.052),
        (0.032, 0.018),
        (-0.032, 0.018),
    ]
    add_extruded_poly(bm, tip_pts, 0.009, m_amber, center=(tx, ty, 0.242), rot_euler=(0.0, 0.0, ang_tip), bevel_z=0.002)

    # Rebites de latao ao longo da lateral curva externa
    for deg in (-15, -45, -75):
        a = math.radians(deg)
        rx = px + 0.996 * math.cos(a)
        ry = py + 0.996 * math.sin(a)
        add_beveled_cyl(bm, (rx, ry, 0.148), 0.011, 0.011, 0.010, m_brass, segs=12, bevel=0.002, rot_euler=(0.0, math.pi * 0.5, a))

    obj = finalize_mesh_object("EsteiraCurva_LoFi", bm, pal, smooth_angle_deg=40.0)
    snap_min_z_to_zero([obj])
    return [obj]


# 3. FUNIL PUXADOR RETRO (0.85 x 0.85 x 0.58 m)
def build_funil_puxador():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_copper = pal.idx("Mat_Copper")
    m_brass = pal.idx("Mat_Brass")
    m_steel = pal.idx("Mat_DarkSteel")
    m_brushed = pal.idx("Mat_BrushedSteel")
    m_rubber = pal.idx("Mat_MatRubber")
    m_cream = pal.idx("Mat_CreamCeramic")
    m_red = pal.idx("Mat_LeverRed")
    m_amber = pal.idx("Mat_AmberGlow")
    m_led = pal.idx("Mat_LedGreen")

    # 4 pes emborrachados + colunas robustas de ferro escuro (footprint 0.82 x 0.82)
    for sx in (-0.340, 0.340):
        for sy in (-0.330, 0.330):
            add_beveled_cyl(bm, (sx, sy, 0.016), 0.044, 0.038, 0.032, m_rubber, segs=16, bevel=0.005)
            add_beveled_box(bm, (sx, sy, 0.145), (0.072, 0.072, 0.240), m_steel, bevel=0.010, segs=2)
            add_beveled_box(bm, (sx, sy, 0.268), (0.082, 0.082, 0.022), m_brass, bevel=0.005, segs=2)

    # Chassi quadrado intermediario (Z = 0.245..0.310)
    add_beveled_box(bm, (0.0, 0.0, 0.275), (0.760, 0.740, 0.068), m_steel, bevel=0.012, segs=2)
    # Travessas inferiores ligando os pes
    for sx in (-0.340, 0.340):
        add_beveled_box(bm, (sx, 0.0, 0.085), (0.046, 0.620, 0.042), m_steel, bevel=0.007, segs=2)

    # Camara interna / tambor motorizado inferior em ferro escuro sob o funil
    add_beveled_cyl(bm, (0.0, 0.0, 0.190), 0.235, 0.250, 0.165, m_steel, segs=24, bevel=0.012)
    # Cintas de latao no tambor
    for cz in (0.145, 0.235):
        add_torus(bm, (0.0, 0.0, cz), 0.246, 0.010, m_brass, major_segs=28, minor_segs=10)

    # Corpo principal do Funil retro em Cobre (octogonal/conico suave via lathe de 8 lados com chanfro!)
    # Z = 0.280 até 0.580 m!
    funnel_profile = [
        (0.180, 0.275),
        (0.245, 0.320),
        (0.320, 0.420),
        (0.375, 0.530),
        (0.392, 0.556),
        (0.388, 0.580),
        (0.345, 0.580),
        (0.335, 0.535),
        (0.240, 0.370),
        (0.160, 0.310),
        (0.000, 0.310),
    ]
    add_lathe(bm, funnel_profile, m_copper, segs=8, center=(0.0, 0.02, 0.0), rot_euler=(0.0, 0.0, math.pi / 8.0))
    # Aro superior reforçado de latao na boca do funil (Z = 0.562..0.580)
    add_torus(bm, (0.0, 0.02, 0.566), 0.374, 0.018, m_brass, major_segs=8, minor_segs=10, rot_euler=(0.0, 0.0, math.pi / 8.0))
    # Cinta intermediaria de ferro escuro + parafusos de latao ao redor do funil
    add_torus(bm, (0.0, 0.02, 0.435), 0.330, 0.014, m_steel, major_segs=8, minor_segs=10, rot_euler=(0.0, 0.0, math.pi / 8.0))

    # BOCA DE ENTRADA TRASEIRA (+Y = +0.35..+0.445): calha receptora encaixada na borda externa traseira (zero clipping interno!)
    add_beveled_box(bm, (0.0, 0.398, 0.492), (0.360, 0.115, 0.028), m_brushed, bevel=0.006, segs=2, rot_euler=(0.42, 0.0, 0.0))
    for sx in (-0.175, 0.175):
        add_beveled_box(bm, (sx, 0.396, 0.535), (0.026, 0.125, 0.095), m_copper, bevel=0.005, segs=2, rot_euler=(0.42, 0.0, 0.0))
    add_beveled_box(bm, (0.0, 0.438, 0.525), (0.376, 0.024, 0.026), m_brass, bevel=0.005, segs=2)

    # CALHA DE SAIDA FRONTAL (-Y = -0.22..-0.435, bem saliente e legivel para alimentar esteira!)
    add_beveled_box(bm, (0.0, -0.330, 0.186), (0.365, 0.240, 0.034), m_brushed, bevel=0.008, segs=2, rot_euler=(-0.18, 0.0, 0.0))
    for sx in (-0.180, 0.180):
        add_beveled_box(bm, (sx, -0.330, 0.236), (0.032, 0.240, 0.100), m_copper, bevel=0.007, segs=2, rot_euler=(-0.18, 0.0, 0.0))
    # Capota/bocal de latao/aco sobre a calha frontal + seta ambar de saida bem nitida
    add_beveled_box(bm, (0.0, -0.265, 0.292), (0.390, 0.130, 0.044), m_copper, bevel=0.010, segs=2)
    add_beveled_box(bm, (0.0, -0.330, 0.292), (0.396, 0.022, 0.032), m_brass, bevel=0.005, segs=2)
    arrow_pts = [(0.0, -0.062), (0.044, 0.016), (0.017, 0.016), (0.017, 0.054), (-0.017, 0.054), (-0.017, 0.016), (-0.044, 0.016)]
    add_extruded_poly(bm, arrow_pts, 0.010, m_amber, center=(0.0, -0.365, 0.205), rot_euler=(-0.18, 0.0, 0.0), bevel_z=0.002)

    # ALAVANCA LATERAL (-X Blender = lado direito na frente, visivel na 3/4!)
    add_beveled_cyl(bm, (-0.388, -0.04, 0.275), 0.048, 0.044, 0.042, m_brass, segs=18, bevel=0.006, rot_euler=(0.0, math.pi * 0.5, 0.0))
    lever_pts = [
        (-0.405, -0.04, 0.275),
        (-0.415, -0.10, 0.355),
        (-0.415, -0.16, 0.445),
    ]
    add_tube_path(bm, lever_pts, 0.013, m_brushed, segs=12)
    add_beveled_cyl(bm, (-0.415, -0.180, 0.472), 0.025, 0.021, 0.072, m_red, segs=16, bevel=0.008, rot_euler=(0.55, 0.0, 0.0))

    # MINI MANOMETRO + LED VERDE na face frontal-esquerda (+X / -Y, bem visivel!)
    add_beveled_box(bm, (0.245, -0.345, 0.355), (0.115, 0.068, 0.115), m_steel, bevel=0.010, segs=2)
    add_beveled_cyl(bm, (0.245, -0.382, 0.362), 0.046, 0.042, 0.022, m_brass, segs=20, bevel=0.004, rot_euler=(math.pi * 0.5, 0.0, 0.0))
    add_beveled_cyl(bm, (0.245, -0.391, 0.362), 0.036, 0.036, 0.008, m_cream, segs=20, bevel=0.001, rot_euler=(math.pi * 0.5, 0.0, 0.0))
    # Ponteiro do manometro
    add_beveled_box(bm, (0.255, -0.397, 0.370), (0.032, 0.005, 0.007), m_red, bevel=0.001, segs=1, rot_euler=(0.0, 0.55, 0.0))
    add_beveled_cyl(bm, (0.245, -0.397, 0.362), 0.007, 0.007, 0.006, m_steel, segs=12, bevel=0.001, rot_euler=(math.pi * 0.5, 0.0, 0.0))
    # LED verde ao lado
    add_beveled_cyl(bm, (0.160, -0.376, 0.362), 0.014, 0.012, 0.012, m_led, segs=14, bevel=0.003, rot_euler=(math.pi * 0.5, 0.0, 0.0))

    obj = finalize_mesh_object("FunilPuxador_LoFi", bm, pal, smooth_angle_deg=42.0)
    snap_min_z_to_zero([obj])
    return [obj]


# 4. GOTEJADOR DE COBRE ACOPLAVEL (~0.42 m alt) — com vidro separado para BLENDED perfeito!
def build_gotejador_cobre():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_copper = pal.idx("Mat_Copper")
    m_brass = pal.idx("Mat_Brass")
    m_steel = pal.idx("Mat_DarkSteel")
    m_cork = pal.idx("Mat_Cork")
    m_cream = pal.idx("Mat_CreamCeramic")
    m_liq = pal.idx("Mat_AmberLiquid")
    m_drop = pal.idx("Mat_DropletGlow")

    # Base/bracadeira de acoplamento em C (encaixa na borda do vaso/bancada, Z = 0.000..0.075)
    add_beveled_box(bm, (0.0, 0.040, 0.018), (0.120, 0.140, 0.036), m_steel, bevel=0.007, segs=2)
    add_beveled_box(bm, (0.0, 0.095, 0.048), (0.112, 0.036, 0.064), m_steel, bevel=0.006, segs=2)
    # Parafuso borboleta de latao de aperto na traseira (+Y)
    add_beveled_cyl(bm, (0.0, 0.128, 0.048), 0.010, 0.010, 0.036, m_brass, segs=14, bevel=0.002, rot_euler=(math.pi * 0.5, 0.0, 0.0))
    add_beveled_box(bm, (0.0, 0.146, 0.048), (0.048, 0.012, 0.018), m_brass, bevel=0.004, segs=2)

    # Coluna vertical de cobre + bracadeira traseira
    add_beveled_cyl(bm, (0.0, 0.072, 0.175), 0.016, 0.014, 0.270, m_copper, segs=18, bevel=0.004)
    add_beveled_cyl(bm, (0.0, 0.072, 0.046), 0.026, 0.022, 0.026, m_brass, segs=18, bevel=0.004)

    # Aro metalico superior abracando a garrafa invertida (em Z = 0.275, centro da garrafa Y = 0.015)
    add_torus(bm, (0.0, 0.015, 0.278), 0.068, 0.010, m_steel, major_segs=28, minor_segs=10)
    add_beveled_box(bm, (0.0, 0.078, 0.278), (0.032, 0.032, 0.028), m_brass, bevel=0.005, segs=2)
    # Segundo aro menor de latao segurando o gargalo invertido (Z = 0.175)
    add_torus(bm, (0.0, 0.015, 0.180), 0.028, 0.008, m_brass, major_segs=24, minor_segs=10)
    add_beveled_box(bm, (0.0, 0.052, 0.180), (0.024, 0.056, 0.020), m_steel, bevel=0.004, segs=2)

    # Liquido nutritivo ambar dentro da garrafa invertida (Z = 0.185..0.340)
    liq_profile = [
        (0.000, 0.188),
        (0.016, 0.192),
        (0.024, 0.222),
        (0.052, 0.246),
        (0.055, 0.334),
        (0.048, 0.340),
        (0.000, 0.340),
    ]
    add_lathe(bm, liq_profile, m_liq, segs=24, center=(0.0, 0.015, 0.0))

    # Rolha/adaptador de latao + cortica na boca inferior da garrafa (Z = 0.155..0.188)
    add_beveled_cyl(bm, (0.0, 0.015, 0.170), 0.021, 0.023, 0.030, m_cork, segs=18, bevel=0.003)
    add_beveled_cyl(bm, (0.0, 0.015, 0.148), 0.024, 0.020, 0.020, m_brass, segs=18, bevel=0.004)

    # Faixa de rotulo vintage estreita + moldurinhas finas de latao (deixa 75% do vidro ambar e liquido a mostra!)
    label_prof = [
        (0.0652, 0.312),
        (0.0664, 0.312),
        (0.0664, 0.342),
        (0.0652, 0.342),
    ]
    add_lathe(bm, label_prof, m_cream, segs=28, center=(0.0, 0.015, 0.0), closed_loop=True)
    for lz in (0.312, 0.342):
        add_torus(bm, (0.0, 0.015, lz), 0.0662, 0.0026, m_brass, major_segs=28, minor_segs=8)

    # Tubinho de cobre curvado saindo do adaptador em curva elegante ate a frente (-Y)
    tube_pts = [
        (0.0,  0.015, 0.145),
        (0.0,  0.015, 0.105),
        (0.0, -0.015, 0.088),
        (0.0, -0.085, 0.095),
        (0.0, -0.142, 0.120),
        (0.0, -0.165, 0.108),
        (0.0, -0.172, 0.078),
    ]
    add_tube_path(bm, tube_pts, 0.0095, m_copper, segs=14)

    # Registro / valvula de latao no trecho horizontal do tubo (Y = -0.075, Z = 0.095)
    add_beveled_cyl(bm, (0.0, -0.075, 0.095), 0.018, 0.018, 0.036, m_brass, segs=16, bevel=0.003, rot_euler=(math.pi * 0.5, 0.0, 0.0))
    add_beveled_cyl(bm, (0.0, -0.075, 0.122), 0.008, 0.008, 0.034, m_brass, segs=12, bevel=0.002)
    # Volante em cruz + anel do registro
    add_torus(bm, (0.0, -0.075, 0.142), 0.026, 0.0055, m_brass, major_segs=20, minor_segs=8)
    add_beveled_box(bm, (0.0, -0.075, 0.142), (0.050, 0.008, 0.008), m_brass, bevel=0.002, segs=1)
    add_beveled_box(bm, (0.0, -0.075, 0.142), (0.008, 0.050, 0.008), m_brass, bevel=0.002, segs=1)

    # Ponta gotejadora conica de latao + gotinha brilhante prestes a pingar!
    add_beveled_cyl(bm, (0.0, -0.172, 0.066), 0.005, 0.013, 0.026, m_brass, segs=16, bevel=0.002)
    drop_prof = [
        (0.000, 0.026),
        (0.011, 0.034),
        (0.012, 0.042),
        (0.005, 0.053),
        (0.000, 0.058),
    ]
    add_lathe(bm, drop_prof, m_drop, segs=16, center=(0.0, -0.172, 0.0))

    obj_body = finalize_mesh_object("GotejadorCobre_Body", bm, pal, smooth_angle_deg=44.0)

    # Objeto separado de vidro ambar (BLENDED) para transparencia cristalina sem dither
    bm_g = bmesh.new()
    pal_g = MatPaletteHelper()
    m_aglass = pal_g.idx("Mat_AmberGlass")
    bottle_prof = [
        (0.022, 0.176),
        (0.025, 0.186),
        (0.023, 0.215),
        (0.054, 0.245),
        (0.064, 0.268),
        (0.064, 0.392),
        (0.056, 0.412),
        (0.034, 0.420),
        (0.000, 0.416),
    ]
    add_lathe(bm_g, bottle_prof, m_aglass, segs=28, center=(0.0, 0.015, 0.0))
    obj_glass = finalize_mesh_object("GotejadorCobre_Glass", bm_g, pal_g, smooth_angle_deg=48.0, weighted_normal=False)

    snap_min_z_to_zero([obj_body, obj_glass])
    return [obj_body, obj_glass]


# 5. VENTILADOR SIMPLES RETRO ANOS 90 (0.55 x 0.45 x 0.54 m)
def build_ventilador_simples():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_body = pal.idx("Mat_FanBodyBlue")
    m_teal = pal.idx("Mat_FanTeal")
    m_chrome = pal.idx("Mat_Chrome")
    m_brushed = pal.idx("Mat_BrushedSteel")
    m_steel = pal.idx("Mat_DarkSteel")
    m_rubber = pal.idx("Mat_MatRubber")
    m_brass = pal.idx("Mat_Brass")
    m_cream = pal.idx("Mat_CreamCeramic")
    m_amber = pal.idx("Mat_AmberGlow")

    # Base pesada retro anos 90 com sapatas de borracha (Z = 0.000..0.072)
    for sx in (-0.120, 0.120):
        for sy in (-0.115, 0.115):
            add_beveled_cyl(bm, (sx, sy, 0.008), 0.026, 0.024, 0.016, m_rubber, segs=14, bevel=0.003)
    add_beveled_box(bm, (0.0, 0.0, 0.042), (0.310, 0.320, 0.056), m_body, bevel=0.018, segs=3)
    add_beveled_box(bm, (0.0, -0.020, 0.072), (0.255, 0.255, 0.026), m_steel, bevel=0.010, segs=2)

    # Painel inclinado frontal com 3 BOTOES coloridos (off creme, 1 azul-petroleo, 2 ambar)
    add_beveled_box(bm, (0.0, -0.118, 0.074), (0.190, 0.072, 0.026), m_steel, bevel=0.006, segs=2, rot_euler=(0.30, 0.0, 0.0))
    btn_specs = [(-0.052, m_cream, 0.016), (0.0, m_teal, 0.020), (0.052, m_amber, 0.022)]
    for bx, bmat, bh in btn_specs:
        add_beveled_box(bm, (bx, -0.120, 0.088), (0.036, 0.032, bh), bmat, bevel=0.005, segs=2, rot_euler=(0.30, 0.0, 0.0))

    # Pescoço/haste articulada + junta de inclinacao com parafuso de latao
    add_beveled_cyl(bm, (0.0, 0.035, 0.145), 0.042, 0.030, 0.130, m_body, segs=20, bevel=0.008)
    add_beveled_cyl(bm, (0.0, 0.035, 0.228), 0.036, 0.036, 0.068, m_steel, segs=18, bevel=0.006, rot_euler=(0.0, math.pi * 0.5, 0.0))
    add_beveled_cyl(bm, (-0.044, 0.035, 0.228), 0.020, 0.018, 0.022, m_brass, segs=14, bevel=0.004, rot_euler=(0.0, math.pi * 0.5, 0.0))

    # Centro da cabeca do ventilador: Z = 0.332 (raio da grade = 0.208 -> topo exato Z = 0.540 m!)
    hz = 0.332
    # Motor traseiro arredondado retro (+Y = +0.02..+0.215) + pino de oscilacao no topo
    motor_prof = [
        (0.000, 0.025),
        (0.068, 0.025),
        (0.082, 0.055),
        (0.080, 0.145),
        (0.064, 0.188),
        (0.038, 0.206),
        (0.000, 0.210),
    ]
    add_lathe(bm, motor_prof, m_body, segs=24, center=(0.0, 0.0, hz), rot_euler=(-math.pi * 0.5, 0.0, 0.0))
    # Aletas/anéis de refrigeracao no motor
    for my in (0.095, 0.120, 0.145):
        add_torus(bm, (0.0, my, hz), 0.080, 0.005, m_steel, major_segs=24, minor_segs=8, rot_euler=(math.pi * 0.5, 0.0, 0.0))
    # Pino de oscilacao cromado no topo do motor
    add_beveled_cyl(bm, (0.0, 0.125, hz + 0.096), 0.010, 0.012, 0.044, m_chrome, segs=14, bevel=0.003)

    # Cubo central + 4 PAS AZUL-PETROLEO inclinadas e contornadas (em Y = -0.032)
    add_beveled_cyl(bm, (0.0, -0.038, hz), 0.042, 0.034, 0.056, m_chrome, segs=22, bevel=0.008, rot_euler=(math.pi * 0.5, 0.0, 0.0))
    blade_poly = [
        (0.025, -0.018),
        (0.105, -0.052),
        (0.168, -0.046),
        (0.182,  0.006),
        (0.162,  0.054),
        (0.092,  0.050),
        (0.025,  0.020),
    ]
    for bi in range(4):
        ang_b = bi * (math.pi * 0.5) + math.radians(24.0)
        # Cria pa no plano XZ (rot X = pi/2), aplica pitch de inclinacao (0.42 rad) e gira ao redor de Y!
        b_verts = add_extruded_poly(bm, blade_poly, 0.010, m_teal, center=(0.0, 0.0, 0.0), rot_euler=(0.42, 0.0, 0.0), bevel_z=0.003)
        # Agora gira de plano XY para plano XZ (rotação X = pi/2) e rotaciona ao redor do eixo Y (frente)
        rot_m = Matrix.Translation(Vector((0.0, -0.032, hz))) @ Matrix.Rotation(ang_b, 4, "Y") @ Matrix.Rotation(math.pi * 0.5, 4, "X")
        bmesh.ops.transform(bm, matrix=rot_m, verts=b_verts)

    # GRADE METALICA PROTETORA: aro externo robusto + aneis concentricos frontais e traseiros + raios radiais!
    # Aro principal externo (raio 0.205, largura 0.41 -> com aros/clipes ~0.44..0.52m)
    cage_r = 0.206
    add_torus(bm, (0.0, -0.030, hz), cage_r, 0.011, m_chrome, major_segs=36, minor_segs=10, rot_euler=(math.pi * 0.5, 0.0, 0.0))
    # Aneis concentricos frontais formando cupula suave (-Y = -0.030..-0.095)
    front_rings = [
        (0.180, -0.062),
        (0.145, -0.080),
        (0.108, -0.090),
        (0.070, -0.094),
    ]
    for rr, ry in front_rings:
        add_torus(bm, (0.0, ry, hz), rr, 0.0036, m_brushed, major_segs=32, minor_segs=8, rot_euler=(math.pi * 0.5, 0.0, 0.0))
    # Aneis traseiros
    for rr, ry in [(0.172, 0.008), (0.122, 0.022)]:
        add_torus(bm, (0.0, ry, hz), rr, 0.0036, m_steel, major_segs=28, minor_segs=8, rot_euler=(math.pi * 0.5, 0.0, 0.0))

    # 8 raios radiais curvos ligando o medalhao central ao aro externo e voltando ao motor
    for ri in range(8):
        a = (2.0 * math.pi * ri) / 8.0
        ca, sa = math.cos(a), math.sin(a)
        wire_pts = [
            (0.044 * ca, -0.095, hz + 0.044 * sa),
            (0.112 * ca, -0.090, hz + 0.112 * sa),
            (0.180 * ca, -0.062, hz + 0.180 * sa),
            (cage_r * ca, -0.030, hz + cage_r * sa),
            (0.172 * ca,  0.008, hz + 0.172 * sa),
            (0.074 * ca,  0.032, hz + 0.074 * sa),
        ]
        add_tube_path(bm, wire_pts, 0.0036, m_chrome, segs=8)

    # Medalhao central retro de latao na frente da grade
    add_beveled_cyl(bm, (0.0, -0.098, hz), 0.044, 0.040, 0.014, m_brass, segs=22, bevel=0.004, rot_euler=(math.pi * 0.5, 0.0, 0.0))
    add_beveled_cyl(bm, (0.0, -0.105, hz), 0.026, 0.024, 0.006, m_body, segs=20, bevel=0.002, rot_euler=(math.pi * 0.5, 0.0, 0.0))

    # 4 Clipes cromados no aro externo (dando destaque visual e silhueta industrial!)
    for a_deg in (0, 90, 180, 270):
        a = math.radians(a_deg)
        add_beveled_box(
            bm, (cage_r * math.cos(a), -0.030, hz + cage_r * math.sin(a)),
            (0.022, 0.030, 0.024), m_steel, bevel=0.004, segs=2, rot_euler=(0.0, -a, 0.0),
        )

    obj = finalize_mesh_object("VentiladorSimples_LoFi", bm, pal, smooth_angle_deg=42.0)
    snap_min_z_to_zero([obj])
    return [obj]


# 6. EXAUSTOR INDUSTRIAL COM DUTO SANFONADO (0.90 x 0.85 x 1.15 m)
def build_exaustor_industrial():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_igrey = pal.idx("Mat_IndustrialGrey")
    m_idark = pal.idx("Mat_IndustrialDark")
    m_steel = pal.idx("Mat_DarkSteel")
    m_brushed = pal.idx("Mat_BrushedSteel")
    m_pleat = pal.idx("Mat_FilterPleat")
    m_pleat_s = pal.idx("Mat_FilterPleatShade")
    m_brass = pal.idx("Mat_Brass")
    m_rubber = pal.idx("Mat_MatRubber")
    m_led = pal.idx("Mat_LedGreen")
    m_amber = pal.idx("Mat_AmberGlow")
    m_cream = pal.idx("Mat_CreamCeramic")
    m_red = pal.idx("Mat_LeverRed")

    # 4 pes emborrachados + base industrial reforçada (Z = 0.000..0.095)
    for sx in (-0.365, 0.365):
        for sy in (-0.310, 0.310):
            add_beveled_cyl(bm, (sx, sy, 0.018), 0.046, 0.042, 0.036, m_rubber, segs=16, bevel=0.005)
    add_beveled_box(bm, (0.0, 0.0, 0.068), (0.860, 0.740, 0.064), m_steel, bevel=0.012, segs=2)

    # Gabinete metalico principal chanfrado (0.84 x 0.68, Z = 0.096..0.790)
    add_beveled_box(bm, (0.0, 0.020, 0.445), (0.820, 0.650, 0.695), m_igrey, bevel=0.024, segs=3)
    # 4 cantoneiras verticais reforcadas em aco escuro
    for sx in (-0.402, 0.402):
        for sy in (-0.296, 0.336):
            add_beveled_box(bm, (sx, sy, 0.445), (0.056, 0.056, 0.675), m_steel, bevel=0.010, segs=2)
    # Moldura/cinta superior chanfrada do gabinete
    add_beveled_box(bm, (0.0, 0.020, 0.790), (0.860, 0.700, 0.052), m_idark, bevel=0.012, segs=2)

    # ABERTURA FRONTAL (-Y = -0.305) com FILTRO INTERNO SANFONADO BEM VISIVEL + GRADE PROTETORA!
    # Moldura externa da boca de admissao
    add_beveled_box(bm, (0.0, -0.312, 0.445), (0.640, 0.052, 0.500), m_steel, bevel=0.012, segs=2)
    # Fundo escuro interno recuado
    add_beveled_box(bm, (0.0, -0.296, 0.445), (0.560, 0.026, 0.420), m_idark, bevel=0.004, segs=1)
    # 11 pregas verticais do filtro sanfonado interno (em 2 tons creme/bege bem proximas a grade para contraste imediato!)
    for pi in range(11):
        px = -0.250 + pi * 0.050
        pmat = m_pleat if (pi % 2 == 0) else m_pleat_s
        add_beveled_box(bm, (px, -0.324, 0.445), (0.034, 0.028, 0.408), pmat, bevel=0.004, segs=1, rot_euler=(0.0, 0.0, 0.48 if pi % 2 == 0 else -0.48))
    # Grade frontal metalica mais aberta (5 barras horizontais finas + 2 verticais) revelando o filtro sanfonado!
    for gz in [0.285, 0.365, 0.445, 0.525, 0.605]:
        add_beveled_box(bm, (0.0, -0.345, gz), (0.585, 0.010, 0.011), m_brushed, bevel=0.002, segs=1)
    for gx in (-0.190, 0.190):
        add_beveled_box(bm, (gx, -0.343, 0.445), (0.012, 0.014, 0.425), m_brushed, bevel=0.002, segs=1)

    # PAINEL DE SENSOR + LED VERDE + MANOMETRO na lateral direita da frente (-X Blender = frente-direita na 3/4!)
    add_beveled_box(bm, (-0.432, -0.060, 0.510), (0.052, 0.240, 0.280), m_steel, bevel=0.008, segs=2)
    # LED verde grande indicador de sensor (bem brilhante!)
    add_beveled_cyl(bm, (-0.460, -0.115, 0.585), 0.024, 0.022, 0.014, m_chrome := pal.idx("Mat_Chrome"), segs=18, bevel=0.003, rot_euler=(0.0, math.pi * 0.5, 0.0))
    add_beveled_cyl(bm, (-0.468, -0.115, 0.585), 0.018, 0.015, 0.016, m_led, segs=18, bevel=0.005, rot_euler=(0.0, math.pi * 0.5, 0.0))
    # Pequeno indicador ambar abaixo
    add_beveled_cyl(bm, (-0.464, -0.115, 0.525), 0.011, 0.010, 0.012, m_amber, segs=14, bevel=0.003, rot_euler=(0.0, math.pi * 0.5, 0.0))
    # Manometro analogico de pressao/fluxo de ar
    add_beveled_cyl(bm, (-0.460, -0.015, 0.555), 0.044, 0.042, 0.016, m_brass, segs=20, bevel=0.004, rot_euler=(0.0, math.pi * 0.5, 0.0))
    add_beveled_cyl(bm, (-0.468, -0.015, 0.555), 0.035, 0.035, 0.006, m_cream, segs=20, bevel=0.001, rot_euler=(0.0, math.pi * 0.5, 0.0))
    add_beveled_box(bm, (-0.473, -0.024, 0.562), (0.005, 0.028, 0.006), m_red, bevel=0.001, segs=1, rot_euler=(0.45, 0.0, 0.0))
    # Chave alavanca de forca na parte baixa do painel
    add_beveled_box(bm, (-0.462, -0.060, 0.435), (0.022, 0.072, 0.036), m_idark, bevel=0.005, segs=2)
    add_beveled_box(bm, (-0.476, -0.045, 0.435), (0.026, 0.022, 0.024), m_red, bevel=0.004, segs=2)

    # LED verde espelho tambem na moldura frontal superior direita (para ler direto de frente!)
    add_beveled_cyl(bm, (-0.305, -0.326, 0.728), 0.018, 0.016, 0.014, m_led, segs=16, bevel=0.004, rot_euler=(math.pi * 0.5, 0.0, 0.0))
    add_beveled_box(bm, (0.210, -0.322, 0.728), (0.180, 0.016, 0.024), m_amber, bevel=0.004, segs=2)

    # DUTO SANFONADO METALICO CURVO NO TOPO (Z = 0.815 até 1.150 m!)
    # Flange circular com 6 parafusos de latao no topo do gabinete
    add_beveled_cyl(bm, (0.0, 0.020, 0.832), 0.215, 0.215, 0.036, m_steel, segs=28, bevel=0.006)
    for bi in range(6):
        ba = (2.0 * math.pi * bi) / 6.0
        add_beveled_cyl(bm, (0.185 * math.cos(ba), 0.020 + 0.185 * math.sin(ba), 0.854), 0.012, 0.012, 0.012, m_brass, segs=10, bevel=0.002)

    # Caminho curvo do duto sanfonado (sobe e curva suavemente para +Y / tras-topo!)
    n_duct = 25
    duct_pts = []
    duct_radii = []
    for i in range(n_duct):
        t = i / (n_duct - 1)
        # Curva de 90° com raio 0.22 m saindo de (0, 0.02, 0.84) e indo ate (0, 0.34, 1.01) -> topo externo em Z ~ 1.15m!
        ang = t * (math.pi * 0.48)
        dy = 0.020 + 0.230 * (1.0 - math.cos(ang)) + 0.055 * t
        dz = 0.838 + 0.152 * math.sin(ang)
        duct_pts.append((0.0, dy, dz))
        # Efeito sanfonado: alterna raio entre 0.148 e 0.126 -> topo exato em ~1.15m!
        r_wave = 0.146 if (i % 2 == 0) else 0.124
        duct_radii.append(r_wave)

    add_tube_path(bm, duct_pts, duct_radii, m_brushed, segs=24, cap_ends=False)
    # Bocal final do duto (aro reforcado escuro + interior escuro para profundidade)
    end_p = Vector(duct_pts[-1])
    add_torus(bm, end_p, 0.148, 0.016, m_steel, major_segs=26, minor_segs=10, rot_euler=(math.pi * 0.5, 0.0, 0.0))
    add_beveled_cyl(bm, (0.0, end_p.y - 0.015, end_p.z), 0.132, 0.132, 0.024, m_rubber, segs=22, bevel=0.002, rot_euler=(math.pi * 0.5, 0.0, 0.0))

    obj = finalize_mesh_object("ExaustorIndustrial_LoFi", bm, pal, smooth_angle_deg=40.0)
    snap_min_z_to_zero([obj])
    return [obj]


# 7. QUADRO DISJUNTOR DE PAREDE (0.48 x 0.14 x 0.62 m)
def build_quadro_disjuntor():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_igrey = pal.idx("Mat_IndustrialGrey")
    m_idark = pal.idx("Mat_IndustrialDark")
    m_steel = pal.idx("Mat_DarkSteel")
    m_brushed = pal.idx("Mat_BrushedSteel")
    m_brass = pal.idx("Mat_Brass")
    m_copper = pal.idx("Mat_Copper")
    m_red = pal.idx("Mat_LeverRed")
    m_amber = pal.idx("Mat_AmberGlow")
    m_led = pal.idx("Mat_LedGreen")
    m_cream = pal.idx("Mat_CreamCeramic")
    m_teal = pal.idx("Mat_FanTeal")

    # Eletrodutos curtos entrando pelo topo e base (dentro da altura 0.62 m)
    for sx in (-0.110, 0.110):
        add_beveled_cyl(bm, (sx, 0.015, 0.020), 0.024, 0.024, 0.040, m_steel, segs=16, bevel=0.004)
        add_beveled_cyl(bm, (sx, 0.015, 0.044), 0.028, 0.028, 0.012, m_brass, segs=16, bevel=0.002)
        add_beveled_cyl(bm, (sx, 0.015, 0.598), 0.024, 0.024, 0.040, m_steel, segs=16, bevel=0.004)
        add_beveled_cyl(bm, (sx, 0.015, 0.576), 0.028, 0.028, 0.012, m_brass, segs=16, bevel=0.002)

    # 4 abas de fixacao na parede (+Y = +0.062)
    for sx in (-0.195, 0.195):
        for sz in (0.110, 0.510):
            add_beveled_box(bm, (sx, 0.058, sz), (0.044, 0.016, 0.052), m_steel, bevel=0.004, segs=2)

    # Caixa metalica principal cinza-industrial (larg 0.41, prof 0.116, alt 0.536 -> com alavanca ~0.48 m exato!)
    add_beveled_box(bm, (0.0, 0.008, 0.312), (0.410, 0.116, 0.536), m_igrey, bevel=0.016, segs=3)
    # Tampa frontal chanfrada em moldura rebaixada (-Y = -0.056)
    add_beveled_box(bm, (0.0, -0.050, 0.312), (0.382, 0.028, 0.506), m_idark, bevel=0.010, segs=2)

    # TERCO SUPERIOR: MEDIDOR ANALOGICO DE WATTS + LUZ PILOTO VERDE (Z = 0.395..0.525)
    # Moldura do medidor analogico (esquerda/centro)
    add_beveled_box(bm, (-0.055, -0.062, 0.455), (0.210, 0.024, 0.125), m_steel, bevel=0.007, segs=2)
    # Mostrador creme
    add_beveled_box(bm, (-0.055, -0.072, 0.455), (0.178, 0.008, 0.095), m_cream, bevel=0.003, segs=1)
    # Escala em arco (3 segmentos: verde, ambar, vermelho) em relevo sutil
    for deg_s, deg_e, smat in [(145, 95, m_led), (95, 58, m_amber), (58, 35, m_red)]:
        pts_arc = []
        for k in range(7):
            a = math.radians(deg_s + (deg_e - deg_s) * (k / 6.0))
            pts_arc.append((-0.055 + 0.068 * math.cos(a), -0.077, 0.422 + 0.062 * math.sin(a)))
        add_tube_path(bm, pts_arc, 0.0045, smat, segs=8)
    # Ponteiro do medidor apontando para ~70% carga
    add_beveled_box(bm, (-0.036, -0.078, 0.452), (0.007, 0.005, 0.066), m_red, bevel=0.001, segs=1, rot_euler=(0.0, -0.45, 0.0))
    add_beveled_cyl(bm, (-0.055, -0.077, 0.426), 0.011, 0.011, 0.008, m_steel, segs=14, bevel=0.002, rot_euler=(math.pi * 0.5, 0.0, 0.0))

    # Luz piloto verde grande com anel cromado ao lado do medidor (+X = +0.115)
    add_beveled_cyl(bm, (0.115, -0.066, 0.482), 0.030, 0.026, 0.016, m_brushed, segs=20, bevel=0.004, rot_euler=(math.pi * 0.5, 0.0, 0.0))
    add_beveled_cyl(bm, (0.115, -0.074, 0.482), 0.022, 0.018, 0.016, m_led, segs=20, bevel=0.006, rot_euler=(math.pi * 0.5, 0.0, 0.0))
    # Pequeno emblema geometrico de raio (aviso eletrico sem texto!) abaixo da luz piloto
    add_beveled_box(bm, (0.115, -0.066, 0.415), (0.076, 0.010, 0.056), m_amber, bevel=0.003, segs=1)
    bolt_pts = [
        (-0.005,  0.020),
        ( 0.014,  0.020),
        ( 0.002,  0.002),
        ( 0.015,  0.002),
        (-0.012, -0.020),
        (-0.002, -0.002),
        (-0.014, -0.002),
    ]
    add_extruded_poly(bm, bolt_pts, 0.006, m_steel, center=(0.115, -0.073, 0.415), rot_euler=(math.pi * 0.5, 0.0, 0.0))

    # CENTRO-INFERIOR: 4 DISJUNTORES INTERNOS VISIVEIS em nicho tecnico (Z = 0.135..0.340)
    add_beveled_box(bm, (-0.015, -0.058, 0.235), (0.310, 0.026, 0.195), m_steel, bevel=0.008, segs=2)
    # Barramento de cobre superior e inferior
    add_beveled_box(bm, (-0.015, -0.068, 0.308), (0.275, 0.010, 0.016), m_copper, bevel=0.002, segs=1)
    add_beveled_box(bm, (-0.015, -0.068, 0.162), (0.275, 0.010, 0.016), m_copper, bevel=0.002, segs=1)
    # 4 Disjuntores individuais
    for di in range(4):
        dx = -0.118 + di * 0.068
        # Corpo do disjuntor
        add_beveled_box(bm, (dx, -0.072, 0.235), (0.054, 0.032, 0.120), m_idark, bevel=0.005, segs=2)
        # Parafusos de borne de latao em cima e embaixo
        for bz in (0.190, 0.280):
            add_beveled_cyl(bm, (dx, -0.088, bz), 0.008, 0.008, 0.006, m_brass, segs=10, bevel=0.001, rot_euler=(math.pi * 0.5, 0.0, 0.0))
        # Alavanquinha do disjuntor (3 ligados para cima azul-petroleo, 1 de destaque ambar)
        toggle_mat = m_teal if di < 3 else m_amber
        tilt = -0.45 if di < 3 else 0.45
        tz = 0.246 if di < 3 else 0.224
        add_beveled_box(bm, (dx, -0.094, tz), (0.034, 0.028, 0.018), toggle_mat, bevel=0.004, segs=2, rot_euler=(tilt, 0.0, 0.0))

    # ALAVANCA GERAL LATERAL VERMELHA/AMBAR (no lado direito da frente = -X Blender -> bem visivel na 3/4!)
    add_beveled_box(bm, (-0.218, -0.008, 0.320), (0.034, 0.068, 0.110), m_steel, bevel=0.006, segs=2)
    add_beveled_cyl(bm, (-0.232, -0.008, 0.320), 0.020, 0.020, 0.022, m_brass, segs=16, bevel=0.004, rot_euler=(0.0, math.pi * 0.5, 0.0))
    # Haste da alavanca + punho vermelho grande
    add_tube_path(bm, [(-0.240, -0.008, 0.320), (-0.248, -0.042, 0.415)], 0.010, m_brushed, segs=10)
    add_beveled_cyl(bm, (-0.250, -0.048, 0.435), 0.019, 0.016, 0.062, m_red, segs=16, bevel=0.006, rot_euler=(0.32, 0.0, 0.0))
    # Anel ambar decorativo no punho
    add_beveled_cyl(bm, (-0.248, -0.042, 0.412), 0.020, 0.020, 0.012, m_amber, segs=16, bevel=0.002, rot_euler=(0.32, 0.0, 0.0))

    # 2 Dobradicas discretas na lateral oposta (+X)
    for hz in (0.165, 0.460):
        add_beveled_cyl(bm, (0.200, -0.042, hz), 0.011, 0.011, 0.046, m_brushed, segs=12, bevel=0.002)

    obj = finalize_mesh_object("QuadroDisjuntor_LoFi", bm, pal, smooth_angle_deg=40.0)
    snap_min_z_to_zero([obj])
    return [obj]


# =============================================================================
# LOTE B — 6 COLECIONAVEIS 3D PERMANENTES ★5 (escala de estante 0.28–0.38 m)
# =============================================================================

# 8. VINIL DOURADO LO-FI (~0.36 x 0.20 x 0.34 m)
def build_col_vinil_dourado():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_dwood = pal.idx("Mat_DarkWood")
    m_brass = pal.idx("Mat_Brass")
    m_gold = pal.idx("Mat_GoldVinyl")
    m_groove = pal.idx("Mat_GoldGroove")
    m_sleeve = pal.idx("Mat_VinylSleeveBg")
    m_hill = pal.idx("Mat_VinylSleeveHill")
    m_coral = pal.idx("Mat_SunsetCoral")
    m_purple = pal.idx("Mat_VinylLabelPurple")
    m_amber = pal.idx("Mat_AmberGlow")

    # Suporte inclinado de madeira escura + batentes de latao (Z = 0.000..0.032)
    add_beveled_box(bm, (0.0, 0.0, 0.014), (0.340, 0.145, 0.028), m_dwood, bevel=0.006, segs=2)
    # 2 apoios traseiros inclinados do cavalete
    for sx in (-0.105, 0.105):
        add_beveled_box(bm, (sx, 0.048, 0.095), (0.022, 0.022, 0.180), m_dwood, bevel=0.004, segs=2, rot_euler=(-0.22, 0.0, 0.0))
        # Batentes frontais de latao segurando disco e capa
        add_beveled_box(bm, (sx, -0.056, 0.032), (0.024, 0.018, 0.026), m_brass, bevel=0.004, segs=2)

    # CAPA LO-FI ESTILIZADA (0.24 x 0.24 m, deslocada bem para +X para revelar o sol por-do-sol e horizonte!)
    tilt = -0.18
    c_pos = Vector((0.072, 0.016, 0.165))
    add_beveled_box(bm, c_pos, (0.240, 0.016, 0.240), m_sleeve, bevel=0.005, segs=2, rot_euler=(tilt, 0.0, 0.0))
    # Moldura sutil dourada na capa
    add_beveled_box(bm, c_pos + Vector((0.0, -0.009, 0.102)), (0.214, 0.004, 0.008), m_brass, bevel=0.001, segs=1, rot_euler=(tilt, 0.0, 0.0))
    add_beveled_box(bm, c_pos + Vector((0.0, -0.009, -0.102)), (0.214, 0.004, 0.008), m_brass, bevel=0.001, segs=1, rot_euler=(tilt, 0.0, 0.0))
    # Arte Lo-Fi geometrica em relevo na capa (sol por-do-sol coral + montanhas roxas, zero texto!)
    add_beveled_cyl(bm, c_pos + Vector((0.030, -0.010, 0.028)), 0.056, 0.056, 0.006, m_coral, segs=24, bevel=0.001, rot_euler=(math.pi * 0.5 + tilt, 0.0, 0.0))
    # Horizonte/montanha estilizada na parte inferior da capa
    hill_pts = [(-0.104, -0.092), (0.104, -0.092), (0.104, -0.016), (0.048, 0.018), (-0.012, -0.020), (-0.064, 0.008), (-0.104, -0.030)]
    add_extruded_poly(bm, hill_pts, 0.008, m_hill, center=c_pos + Vector((0.0, -0.011, 0.0)), rot_euler=(math.pi * 0.5 + tilt, 0.0, 0.0))

    # DISCO DE VINIL DOURADO COM SULCOS CONCENTRICOS VISIVEIS (deslizado para -X e a frente!)
    v_pos = Vector((-0.068, -0.020, 0.166))
    v_rot = (math.pi * 0.5 + tilt, 0.0, 0.0)
    add_beveled_cyl(bm, v_pos, 0.130, 0.130, 0.009, m_gold, segs=44, bevel=0.002, rot_euler=v_rot)
    # 5 sulcos concentricos nitidos em tom ouro-escuro em relevo sutil na face frontal do vinil!
    normal_front = Euler((tilt, 0.0, 0.0), "XYZ").to_matrix() @ Vector((0.0, -0.0050, 0.0))
    for r_gr in (0.062, 0.076, 0.090, 0.104, 0.118):
        add_torus(bm, v_pos + normal_front, r_gr, 0.0022, m_groove, major_segs=44, minor_segs=8, rot_euler=v_rot)
    # Rotulo central roxo + anel ambar brilhante + furo central
    add_beveled_cyl(bm, v_pos + Vector((0.0, -0.002, 0.0)), 0.048, 0.048, 0.011, m_purple, segs=28, bevel=0.001, rot_euler=v_rot)
    add_torus(bm, v_pos + normal_front * 1.25, 0.032, 0.0044, m_amber, major_segs=28, minor_segs=8, rot_euler=v_rot)
    add_beveled_cyl(bm, v_pos + Vector((0.0, -0.003, 0.0)), 0.011, 0.011, 0.014, m_dwood, segs=16, bevel=0.001, rot_euler=v_rot)

    obj = finalize_mesh_object("Col_VinilDourado_LoFi", bm, pal, smooth_angle_deg=40.0)
    snap_min_z_to_zero([obj])
    return [obj]


# 9. LAMPIAO VINTAGE DE LATAO (~0.23 x 0.23 x 0.36 m) — vidro separado para BLENDED!
def build_col_lampiao_vintage():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_abrass = pal.idx("Mat_AgedBrass")
    m_brass = pal.idx("Mat_Brass")
    m_steel = pal.idx("Mat_DarkSteel")
    m_flame = pal.idx("Mat_LanternFlame")
    m_amber = pal.idx("Mat_AmberGlow")

    # Base reservatorio torneada em latao envelhecido (Z = 0.000..0.098)
    base_prof = [
        (0.000, 0.000),
        (0.095, 0.000),
        (0.104, 0.012),
        (0.102, 0.036),
        (0.092, 0.068),
        (0.068, 0.088),
        (0.074, 0.096),
        (0.056, 0.102),
        (0.000, 0.102),
    ]
    add_lathe(bm, base_prof, m_abrass, segs=28)
    # Aro dourado decorativo na cintura da base + tampa de oleo lateral + regulador de pavio
    add_torus(bm, (0.0, 0.0, 0.048), 0.100, 0.005, m_brass, major_segs=28, minor_segs=8)
    add_beveled_cyl(bm, (0.068, -0.052, 0.072), 0.013, 0.011, 0.020, m_brass, segs=14, bevel=0.003, rot_euler=(0.45, 0.45, 0.0))
    # Regulador lateral (haste + rodinha dentada)
    add_beveled_cyl(bm, (-0.082, -0.020, 0.094), 0.005, 0.005, 0.048, m_brass, segs=10, bevel=0.001, rot_euler=(0.0, math.pi * 0.5, 0.25))
    add_beveled_cyl(bm, (-0.108, -0.026, 0.094), 0.015, 0.015, 0.007, m_brass, segs=16, bevel=0.002, rot_euler=(0.0, math.pi * 0.5, 0.25))

    # Queimador interno + NUCLEO LUMINOSO AMBAR QUENTE (chama em gota!)
    add_beveled_cyl(bm, (0.0, 0.0, 0.112), 0.032, 0.026, 0.022, m_steel, segs=18, bevel=0.003)
    flame_prof = [
        (0.000, 0.122),
        (0.024, 0.136),
        (0.030, 0.162),
        (0.022, 0.194),
        (0.009, 0.214),
        (0.000, 0.224),
    ]
    add_lathe(bm, flame_prof, m_flame, segs=20)
    # Brilho menor na base do pavio
    add_ellipsoid(bm, (0.0, 0.0, 0.148), (0.034, 0.034, 0.030), m_amber, u_segs=18, v_segs=12)

    # Coroa e chamine superior torneada em camadas (Z = 0.224..0.312)
    top_prof = [
        (0.056, 0.224),
        (0.072, 0.232),
        (0.092, 0.244),
        (0.068, 0.258),
        (0.064, 0.278),
        (0.074, 0.286),
        (0.052, 0.302),
        (0.024, 0.312),
        (0.000, 0.312),
    ]
    add_lathe(bm, top_prof, m_abrass, segs=28)
    # 4 hastes protetoras laterais ligando a base ate a coroa superior
    for i in range(4):
        a = math.radians(45 + i * 90)
        ca, sa = math.cos(a), math.sin(a)
        pts = [
            (0.088 * ca, 0.088 * sa, 0.068),
            (0.106 * ca, 0.106 * sa, 0.112),
            (0.108 * ca, 0.108 * sa, 0.195),
            (0.086 * ca, 0.086 * sa, 0.242),
        ]
        add_tube_path(bm, pts, 0.0065, m_brass, segs=10)
    # 2 anéis horizontais finos protetores ao redor do vidro
    add_torus(bm, (0.0, 0.0, 0.165), 0.098, 0.004, m_abrass, major_segs=28, minor_segs=8)

    # Argola de topo + ALCA CURVA DE TRANSPORTE arqueada (topo em Z = 0.360 m!)
    add_torus(bm, (0.0, 0.0, 0.324), 0.018, 0.005, m_brass, major_segs=18, minor_segs=8, rot_euler=(math.pi * 0.5, 0.0, 0.0))
    handle_pts = []
    for k in range(17):
        a = math.radians(-10.0 + 200.0 * (k / 16.0))
        hx = 0.106 * math.cos(a)
        hz = 0.246 + 0.114 * math.sin(a)
        handle_pts.append((hx, 0.0, hz))
    add_tube_path(bm, handle_pts, 0.0065, m_brass, segs=10, cap_ends=True)

    obj_body = finalize_mesh_object("Col_LampiaoVintage_Body", bm, pal, smooth_angle_deg=44.0)

    # Cupula de vidro bojudinha separada (BLENDED)
    bm_g = bmesh.new()
    pal_g = MatPaletteHelper()
    m_lglass = pal_g.idx("Mat_LanternGlass")
    glass_prof = [
        (0.056, 0.100),
        (0.072, 0.120),
        (0.086, 0.158),
        (0.082, 0.196),
        (0.062, 0.224),
        (0.055, 0.228),
    ]
    add_lathe(bm_g, glass_prof, m_lglass, segs=28)
    obj_glass = finalize_mesh_object("Col_LampiaoVintage_Glass", bm_g, pal_g, smooth_angle_deg=48.0, weighted_normal=False)

    snap_min_z_to_zero([obj_body, obj_glass])
    return [obj_body, obj_glass]


# 10. CHAVE MESTRA ORNAMENTADA SOBRE ALMOFADA DE VELUDO BORDO (~0.34 x 0.24 x 0.20 m)
def build_col_chave_mestra():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_dwood = pal.idx("Mat_DarkWood")
    m_velvet = pal.idx("Mat_VelvetBurgundy")
    m_vtrim = pal.idx("Mat_VelvetTrim")
    m_gold = pal.idx("Mat_GoldVinyl")
    m_brass = pal.idx("Mat_Brass")
    m_cream = pal.idx("Mat_CreamCeramic")
    m_wood = pal.idx("Mat_WarmWood")

    # Pedestal inclinado de madeira escura (Z = 0.000..0.055, levemente mais alto atras para exibir a chave!)
    add_beveled_box(bm, (0.0, 0.0, 0.018), (0.330, 0.235, 0.036), m_dwood, bevel=0.008, segs=2)
    add_beveled_box(bm, (0.0, 0.0, 0.038), (0.306, 0.212, 0.012), m_brass, bevel=0.003, segs=2)

    # Almofada fofa de veludo bordo inclinada em X (+0.32 rad para frente -Y -> leitura incrivel!)
    tilt = 0.34
    p_center = Vector((0.0, 0.005, 0.092))
    add_beveled_box(bm, p_center, (0.285, 0.195, 0.072), m_velvet, bevel=0.032, segs=4, rot_euler=(tilt, 0.0, 0.0))
    # Cordao dourado em volta da almofada + 4 borlas douradas nos cantos!
    rot_m = Matrix.Translation(p_center) @ Euler((tilt, 0.0, 0.0), "XYZ").to_matrix().to_4x4()
    cord_pts = [
        (-0.142, -0.096, 0.0),
        ( 0.142, -0.096, 0.0),
        ( 0.142,  0.096, 0.0),
        (-0.142,  0.096, 0.0),
        (-0.142, -0.096, 0.0),
    ]
    add_tube_path(bm, [rot_m @ Vector(p) for p in cord_pts], 0.007, m_vtrim, segs=10, cap_ends=False)
    for sx in (-0.144, 0.144):
        for sy in (-0.098, 0.098):
            wp = rot_m @ Vector((sx, sy, -0.004))
            add_ellipsoid(bm, wp, (0.015, 0.015, 0.014), m_vtrim, u_segs=14, v_segs=10)

    # CHAVE MESTRA ORNAMENTADA DE LATAO/OURO repousando sobre a almofada (em coordenadas locais da almofada!)
    key_verts = []
    # Cabeca ornamentada (trevo de 3 aros entrelaçados + coroa central) em X = -0.088
    key_verts += add_torus(bm, (-0.085, 0.000, 0.048), 0.036, 0.0085, m_gold, major_segs=24, minor_segs=10)
    key_verts += add_torus(bm, (-0.114, 0.022, 0.048), 0.020, 0.0070, m_gold, major_segs=18, minor_segs=8)
    key_verts += add_torus(bm, (-0.114, -0.022, 0.048), 0.020, 0.0070, m_gold, major_segs=18, minor_segs=8)
    key_verts += add_torus(bm, (-0.128, 0.000, 0.048), 0.018, 0.0068, m_gold, major_segs=18, minor_segs=8)
    # Colar torneado entre a cabeca e a haste
    key_verts += add_beveled_cyl(bm, (-0.042, 0.0, 0.048), 0.015, 0.013, 0.024, m_brass, segs=18, bevel=0.004, rot_euler=(0.0, math.pi * 0.5, 0.0))
    # Haste principal cilindrica de latao dourado (X = -0.035..+0.118)
    key_verts += add_beveled_cyl(bm, (0.042, 0.0, 0.048), 0.010, 0.009, 0.158, m_gold, segs=18, bevel=0.003, rot_euler=(0.0, math.pi * 0.5, 0.0))
    # Anéis decorativos na haste
    for kx in (-0.015, 0.040, 0.112):
        key_verts += add_torus(bm, (kx, 0.0, 0.048), 0.012, 0.004, m_brass, major_segs=18, minor_segs=8, rot_euler=(0.0, math.pi * 0.5, 0.0))
    # Palhetao recortado ornamentado (dentes classicos em degraus voltados para -Y!)
    bit_blocks = [
        ((0.088, -0.024, 0.048), (0.052, 0.042, 0.011)),
        ((0.068, -0.040, 0.048), (0.014, 0.026, 0.011)),
        ((0.088, -0.036, 0.048), (0.012, 0.018, 0.011)),
        ((0.106, -0.042, 0.048), (0.015, 0.028, 0.011)),
    ]
    for bpos, bsz in bit_blocks:
        key_verts += add_beveled_box(bm, bpos, bsz, m_gold, bevel=0.0025, segs=2)

    # ETIQUETA DE PORTARIA presa por argolinha na cabeca da chave (caindo para o canto frontal-esquerdo!)
    key_verts += add_torus(bm, (-0.082, -0.044, 0.046), 0.014, 0.0035, m_brass, major_segs=16, minor_segs=8)
    # Tag oval de madeira/latao com miolo creme e micro losango dourado decorativo (zero texto!)
    key_verts += add_beveled_cyl(bm, (-0.045, -0.068, 0.044), 0.034, 0.034, 0.009, m_wood, segs=20, bevel=0.002, rot_euler=(0.0, 0.0, 0.3))
    key_verts += add_beveled_cyl(bm, (-0.045, -0.068, 0.046), 0.026, 0.026, 0.008, m_cream, segs=20, bevel=0.001)
    key_verts += add_torus(bm, (-0.045, -0.068, 0.049), 0.032, 0.0032, m_brass, major_segs=20, minor_segs=8)
    key_verts += add_extruded_poly(bm, [(0.0, 0.012), (0.010, 0.0), (0.0, -0.012), (-0.010, 0.0)], 0.004, m_gold, center=(-0.045, -0.068, 0.051))

    # Aplica transformacao da almofada inclinada + leve giro elegante na chave!
    key_xform = rot_m @ Matrix.Rotation(math.radians(-10.0), 4, "Z")
    bmesh.ops.transform(bm, matrix=key_xform, verts=[v for v in set(key_verts) if v.is_valid])

    obj = finalize_mesh_object("Col_ChaveMestra_LoFi", bm, pal, smooth_angle_deg=42.0)
    snap_min_z_to_zero([obj])
    return [obj]


# 11. ESPATULA DE COBRE ARTESANAL EM MINI-CAVALETE (~0.26 x 0.20 x 0.36 m)
def build_col_espatula_cobre():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_wood = pal.idx("Mat_WarmWood")
    m_dwood = pal.idx("Mat_DarkWood")
    m_noble = pal.idx("Mat_NobleWood")
    m_copper = pal.idx("Mat_PolishedCopper")
    m_brass = pal.idx("Mat_Brass")

    # MINI-CAVALETE DE COZINHA (madeira quente + travessa escura + ganchos de latao, Z = 0.000..0.285)
    # Base estavel em U/A
    add_beveled_box(bm, (0.0, -0.045, 0.014), (0.220, 0.040, 0.028), m_dwood, bevel=0.006, segs=2)
    add_beveled_box(bm, (0.0,  0.055, 0.014), (0.195, 0.036, 0.028), m_dwood, bevel=0.006, segs=2)
    for sx in (-0.088, 0.088):
        add_beveled_box(bm, (sx, 0.005, 0.014), (0.034, 0.130, 0.026), m_dwood, bevel=0.005, segs=2)
    # 2 hastes inclinadas frontais do cavalete + escora traseira
    for sx in (-0.074, 0.074):
        add_beveled_box(bm, (sx, -0.002, 0.138), (0.022, 0.024, 0.256), m_wood, bevel=0.005, segs=2, rot_euler=(-0.18, 0.0, 0.0))
    add_beveled_box(bm, (0.0, 0.048, 0.130), (0.024, 0.024, 0.240), m_dwood, bevel=0.005, segs=2, rot_euler=(0.24, 0.0, 0.0))
    # Travessas horizontais bem atras da lamina + 2 ganchinhos de latao projetados para frente (-Y) segurando a base da lamina!
    add_beveled_box(bm, (0.0, -0.012, 0.056), (0.178, 0.022, 0.024), m_wood, bevel=0.005, segs=2)
    add_beveled_box(bm, (0.0,  0.018, 0.222), (0.172, 0.022, 0.024), m_wood, bevel=0.005, segs=2)
    for sx in (-0.044, 0.044):
        add_beveled_cyl(bm, (sx, -0.038, 0.056), 0.007, 0.007, 0.044, m_brass, segs=12, bevel=0.002, rot_euler=(math.pi * 0.5, 0.0, 0.0))
        add_beveled_cyl(bm, (sx, -0.060, 0.066), 0.007, 0.007, 0.024, m_brass, segs=12, bevel=0.002)

    # ESPATULA ARTESANAL DE COBRE POLIDO (100% na frente do cavalete, zero clipping, altura total ~0.36 m!)
    sp_verts = []
    # Lamina inferior larga chanfrada com 3 FENDAS/RASGOS reais vazados!
    sp_verts += add_beveled_box(bm, (0.0, 0.0, -0.095), (0.112, 0.007, 0.022), m_copper, bevel=0.0025, segs=2)
    sp_verts += add_beveled_box(bm, (0.0, 0.0,  0.002), (0.100, 0.007, 0.026), m_copper, bevel=0.0025, segs=2)
    # 4 tiras verticais formando 3 fendas vazadas nitidas na lamina!
    for tx, tw in [(-0.046, 0.018), (-0.015, 0.014), (0.015, 0.014), (0.046, 0.018)]:
        sp_verts += add_beveled_box(bm, (tx, 0.0, -0.046), (tw, 0.007, 0.088), m_copper, bevel=0.002, segs=2)
    # Pescoço curvado em S elegante de cobre ligando a lamina ao cabo
    neck_pts = [
        (0.0,  0.000, 0.008),
        (0.0, -0.002, 0.030),
        (0.0, -0.014, 0.054),
        (0.0, -0.018, 0.080),
    ]
    sp_verts += add_tube_path(bm, neck_pts, 0.0085, m_copper, segs=14)
    # 2 rebites de latao na juncao lamina-pescoco
    for rx in (-0.014, 0.014):
        sp_verts += add_beveled_cyl(bm, (rx, -0.004, 0.004), 0.005, 0.005, 0.008, m_brass, segs=12, bevel=0.001, rot_euler=(math.pi * 0.5, 0.0, 0.0))
    # Virola de latao na base do cabo
    sp_verts += add_beveled_cyl(bm, (0.0, -0.018, 0.088), 0.015, 0.017, 0.022, m_brass, segs=18, bevel=0.003)
    # Cabo ergonomico torneado em madeira nobre (Z local = 0.096..0.198)
    handle_prof = [
        (0.016, 0.096),
        (0.019, 0.120),
        (0.022, 0.152),
        (0.020, 0.184),
        (0.014, 0.198),
        (0.000, 0.202),
    ]
    sp_verts += add_lathe(bm, handle_prof, m_noble, segs=22, center=(0.0, -0.018, 0.0))
    # Argola de latao na ponta superior do cabo para pendurar!
    sp_verts += add_torus(bm, (0.0, -0.018, 0.214), 0.015, 0.004, m_brass, major_segs=18, minor_segs=8, rot_euler=(math.pi * 0.5, 0.0, 0.0))

    # Posiciona espatula apoiada NA FRENTE das hastes e sobre os ganchinhos de latao (zero clipping, topo ~0.36 m!)
    sp_xform = Matrix.Translation(Vector((0.0, -0.036, 0.142))) @ Euler((-0.18, 0.0, 0.0), "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=sp_xform, verts=[v for v in set(sp_verts) if v.is_valid])

    obj = finalize_mesh_object("Col_EspatulaCobre_LoFi", bm, pal, smooth_angle_deg=42.0)
    snap_min_z_to_zero([obj])
    return [obj]


# 12. AMPOLA GENETICA COM LIQUIDO ESMERALDA E MINI BROTO (~0.22 x 0.22 x 0.36 m) — vidro separado!
def build_col_ampola_genetica():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_steel = pal.idx("Mat_DarkSteel")
    m_brushed = pal.idx("Mat_BrushedSteel")
    m_brass = pal.idx("Mat_Brass")
    m_copper = pal.idx("Mat_Copper")
    m_stem = pal.idx("Mat_SproutStem")
    m_leaf = pal.idx("Mat_SproutLeaf")
    m_ecore = pal.idx("Mat_EmeraldCore")
    m_led = pal.idx("Mat_LedGreen")

    # PEDESTAL METALICO HEXAGONAL (girado 30° para ter face plana frontal -Y, recebendo o LED limpo!)
    add_beveled_cyl(bm, (0.0, 0.0, 0.022), 0.106, 0.098, 0.044, m_steel, segs=6, bevel=0.008, bev_segs=2, rot_euler=(0.0, 0.0, math.pi / 6.0))
    add_beveled_cyl(bm, (0.0, 0.0, 0.056), 0.086, 0.078, 0.028, m_brushed, segs=6, bevel=0.005, bev_segs=2, rot_euler=(0.0, 0.0, math.pi / 6.0))
    add_beveled_cyl(bm, (0.0, 0.0, 0.078), 0.074, 0.068, 0.020, m_brass, segs=6, bevel=0.004, bev_segs=2, rot_euler=(0.0, 0.0, math.pi / 6.0))
    # Mini LED esmeralda frontal com anel metalico limpo na face plana do hexagono!
    add_beveled_cyl(bm, (0.0, -0.090, 0.024), 0.014, 0.013, 0.010, m_brass, segs=16, bevel=0.002, rot_euler=(math.pi * 0.5, 0.0, 0.0))
    add_beveled_cyl(bm, (0.0, -0.094, 0.024), 0.009, 0.008, 0.008, m_led, segs=14, bevel=0.003, rot_euler=(math.pi * 0.5, 0.0, 0.0))

    # 3 garras/colunas metalicas curvas protegendo a ampola (120° entre si, deixando a frente livre!)
    for i in range(3):
        a = math.radians(90.0 + i * 120.0)
        ca, sa = math.cos(a), math.sin(a)
        pts = [
            (0.082 * ca, 0.082 * sa, 0.045),
            (0.090 * ca, 0.090 * sa, 0.095),
            (0.090 * ca, 0.090 * sa, 0.275),
            (0.070 * ca, 0.070 * sa, 0.305),
        ]
        add_tube_path(bm, pts, 0.0075, m_steel, segs=10)
        add_beveled_cyl(bm, (0.088 * ca, 0.088 * sa, 0.185), 0.011, 0.011, 0.018, m_brass, segs=12, bevel=0.002)

    # Tampa/selo superior hexagonal + anel de cobre + cristal/valvula no topo (Z = 0.292..0.360)
    add_beveled_cyl(bm, (0.0, 0.0, 0.305), 0.072, 0.068, 0.026, m_steel, segs=6, bevel=0.005)
    add_beveled_cyl(bm, (0.0, 0.0, 0.326), 0.052, 0.046, 0.018, m_copper, segs=18, bevel=0.004)
    add_beveled_cyl(bm, (0.0, 0.0, 0.348), 0.024, 0.016, 0.026, m_brass, segs=6, bevel=0.004)

    # Nucleo brilhante base + bolhinhas esmeralda subindo
    add_beveled_cyl(bm, (0.0, 0.0, 0.095), 0.050, 0.046, 0.016, m_ecore, segs=22, bevel=0.004)
    for bx, by, bz, br in [(-0.026, -0.022, 0.140, 0.009), (0.028, -0.015, 0.188, 0.007), (-0.018, 0.020, 0.232, 0.008), (0.016, -0.026, 0.252, 0.006)]:
        add_ellipsoid(bm, (bx, by, bz), (br, br, br), m_ecore, u_segs=12, v_segs=10)

    # MINI BROTO ESTILIZADO NO INTERIOR (bem legivel e vibrante!)
    stem_pts = [
        (0.000,  0.000, 0.098),
        (-0.006, -0.003, 0.145),
        ( 0.004, -0.004, 0.195),
        ( 0.000,  0.000, 0.236),
    ]
    add_tube_path(bm, stem_pts, [0.010, 0.0085, 0.0075, 0.0055], m_stem, segs=12)
    # 4 folhinhas estilizadas saindo do caule em alturas e angulos variados
    leaf_poly = [
        (0.000,  0.000),
        (0.018,  0.016),
        (0.046,  0.014),
        (0.064,  0.000),
        (0.046, -0.014),
        (0.018, -0.016),
    ]
    leaf_specs = [
        (( 0.000, -0.003, 0.155), (0.20, -0.45,  0.25), 0.88),
        ((-0.004, -0.002, 0.165), (0.20, -0.45,  2.85), 0.85),
        (( 0.003, -0.002, 0.215), (0.25, -0.58, -0.35), 1.00),
        (( 0.000,  0.000, 0.224), (0.25, -0.58,  2.35), 0.96),
    ]
    for lpos, lrot, lsc in leaf_specs:
        scaled_poly = [(p[0] * lsc, p[1] * lsc) for p in leaf_poly]
        add_extruded_poly(bm, scaled_poly, 0.007, m_leaf, center=lpos, rot_euler=lrot, bevel_z=0.0025)

    obj_body = finalize_mesh_object("Col_AmpolaGenetica_Body", bm, pal, smooth_angle_deg=44.0)

    # Camada 1 transparente: Liquido verde-esmeralda brilhante (Z = 0.095..0.278)
    bm_l = bmesh.new()
    pal_l = MatPaletteHelper()
    m_eliq = pal_l.idx("Mat_EmeraldLiquid")
    liq_prof = [
        (0.000, 0.095),
        (0.056, 0.095),
        (0.058, 0.185),
        (0.056, 0.272),
        (0.048, 0.276),
        (0.000, 0.276),
    ]
    add_lathe(bm_l, liq_prof, m_eliq, segs=26)
    obj_liq = finalize_mesh_object("Col_AmpolaGenetica_Liquid", bm_l, pal_l, smooth_angle_deg=48.0, weighted_normal=False)

    # Camada 2 transparente: Cilindro de vidro da ampola (Z = 0.085..0.296)
    bm_g = bmesh.new()
    pal_g = MatPaletteHelper()
    m_vglass = pal_g.idx("Mat_VialGlass")
    vial_prof = [
        (0.066, 0.086),
        (0.072, 0.110),
        (0.074, 0.190),
        (0.072, 0.274),
        (0.064, 0.296),
    ]
    add_lathe(bm_g, vial_prof, m_vglass, segs=28)
    obj_glass = finalize_mesh_object("Col_AmpolaGenetica_Glass", bm_g, pal_g, smooth_angle_deg=48.0, weighted_normal=False)

    snap_min_z_to_zero([obj_body, obj_liq, obj_glass])
    return [obj_body, obj_liq, obj_glass]


# 13. PLACA / TROFEU LENDA ★5 (~0.32 x 0.16 x 0.36 m)
def build_col_placa_lenda():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_dwood = pal.idx("Mat_DarkWood")
    m_noble = pal.idx("Mat_NobleWood")
    m_gold = pal.idx("Mat_GoldVinyl")
    m_brass = pal.idx("Mat_Brass")
    m_velvet = pal.idx("Mat_VelvetBurgundy")
    m_amber = pal.idx("Mat_AmberGlow")

    # Base pedestal escalonada em madeira escura + friso de latao (Z = 0.000..0.052)
    add_beveled_box(bm, (0.0, 0.0, 0.016), (0.310, 0.155, 0.032), m_dwood, bevel=0.008, segs=2)
    add_beveled_box(bm, (0.0, 0.0, 0.038), (0.265, 0.118, 0.018), m_noble, bevel=0.005, segs=2)
    add_beveled_box(bm, (0.0, -0.056, 0.038), (0.195, 0.010, 0.014), m_brass, bevel=0.002, segs=1)
    # Apoio traseiro inclinado mantendo a placa elegante
    add_beveled_box(bm, (0.0, 0.044, 0.125), (0.064, 0.026, 0.170), m_dwood, bevel=0.006, segs=2, rot_euler=(0.28, 0.0, 0.0))

    # PLACA PRINCIPAL DE MADEIRA ESCURA CHANFRADA (inclinada -0.16 rad para tras -> leitura perfeita!)
    tilt = -0.16
    p_verts = []
    # Silhueta elegante de placa escudo/trofeu (largura 0.28 m, altura 0.30 m)
    plaque_pts = [
        (-0.115,  0.145),
        ( 0.000,  0.158),
        ( 0.115,  0.145),
        ( 0.138,  0.112),
        ( 0.132, -0.115),
        ( 0.105, -0.142),
        (-0.105, -0.142),
        (-0.132, -0.115),
        (-0.138,  0.112),
    ]
    p_verts += add_extruded_poly(bm, plaque_pts, 0.028, m_dwood, center=(0.0, 0.0, 0.0), rot_euler=(math.pi * 0.5, 0.0, 0.0), bevel_z=0.008)
    # Painel interno rebaixado em madeira nobre + moldura dourada fina + friso
    mid_pts = [(p[0] * 0.89, p[1] * 0.89) for p in plaque_pts]
    p_verts += add_extruded_poly(bm, mid_pts, 0.010, m_brass, center=(0.0, -0.012, 0.0), rot_euler=(math.pi * 0.5, 0.0, 0.0), bevel_z=0.003)
    inner_pts = [(p[0] * 0.84, p[1] * 0.84) for p in plaque_pts]
    p_verts += add_extruded_poly(bm, inner_pts, 0.012, m_noble, center=(0.0, -0.015, 0.0), rot_euler=(math.pi * 0.5, 0.0, 0.0), bevel_z=0.004)

    # BRASAO METALICO DOURADO EM ALTO-RELEVO NO CENTRO (escudo heraldico + anel laurel + gema ambar!)
    shield_pts = [
        (-0.068,  0.078),
        ( 0.000,  0.094),
        ( 0.068,  0.078),
        ( 0.064,  0.002),
        ( 0.044, -0.052),
        ( 0.000, -0.084),
        (-0.044, -0.052),
        (-0.064,  0.002),
    ]
    p_verts += add_extruded_poly(bm, shield_pts, 0.018, m_gold, center=(0.0, -0.022, 0.026), rot_euler=(math.pi * 0.5, 0.0, 0.0), bevel_z=0.005)
    # Miolo veludo bordo no escudo + coroa/emblema dourado central
    shield_in = [(p[0] * 0.72, p[1] * 0.72) for p in shield_pts]
    p_verts += add_extruded_poly(bm, shield_in, 0.010, m_velvet, center=(0.0, -0.030, 0.026), rot_euler=(math.pi * 0.5, 0.0, 0.0), bevel_z=0.002)
    # Emblema de diamante/frasco alquimico luminoso no centro do brasao
    gem_pts = [(0.0, 0.034), (0.026, 0.0), (0.0, -0.034), (-0.026, 0.0)]
    p_verts += add_extruded_poly(bm, gem_pts, 0.010, m_amber, center=(0.0, -0.036, 0.026), rot_euler=(math.pi * 0.5, 0.0, 0.0), bevel_z=0.003)

    # 5 ESTRELINHAS DOURADAS EM RELEVO em arco elegante na parte inferior da placa!
    star_coords = [
        (-0.088, -0.086),
        (-0.045, -0.098),
        ( 0.000, -0.104),
        ( 0.045, -0.098),
        ( 0.088, -0.086),
    ]
    for sx, sz in star_coords:
        p_verts += add_star_3d(
            bm, (sx, -0.026, sz), r_outer=0.020, r_inner=0.009, thickness=0.012,
            mat_idx=m_gold, rot_euler=(math.pi * 0.5, 0.0, 0.0),
        )

    # 4 tachinhas douradas nos cantos da placa
    for sx in (-0.100, 0.100):
        for sz in (-0.112, 0.112):
            p_verts += add_ellipsoid(bm, (sx, -0.022, sz), (0.008, 0.006, 0.008), m_brass, u_segs=12, v_segs=8)

    plaque_xform = Matrix.Translation(Vector((0.0, 0.004, 0.198))) @ Euler((tilt, 0.0, 0.0), "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=plaque_xform, verts=[v for v in set(p_verts) if v.is_valid])

    obj = finalize_mesh_object("Col_PlacaLenda_LoFi", bm, pal, smooth_angle_deg=40.0)
    snap_min_z_to_zero([obj])
    return [obj]


# =============================================================================
# MEDICAO, EXPORTACAO FBX E VALIDACAO ROUND-TRIP
# =============================================================================
def measure_objects(objs):
    deps = bpy.context.evaluated_depsgraph_get()
    min_co = Vector((1e9, 1e9, 1e9))
    max_co = Vector((-1e9, -1e9, -1e9))
    tris = 0
    for obj in objs:
        ev = obj.evaluated_get(deps)
        mesh = ev.to_mesh()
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
        ev.to_mesh_clear()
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


# =============================================================================
# ESTUDIO LO-FI + RENDER DE ICONES TRANSPARENTES 256x256 + FOLHAS DE CONTATO
# =============================================================================
def setup_icon_studio(scene, width=256, height=256, transparent=True):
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
    scene.view_settings.exposure = 0.42

    world = bpy.data.worlds.new("LoFiIconWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = hex_lin("#262235")
    bg.inputs["Strength"].default_value = 0.90

    lights = [
        ("KeyWarm",   (1.00, 0.88, 0.72), 2.2),
        ("FillCool",  (0.72, 0.84, 1.00), 2.8),
        ("RimPurple", (0.86, 0.56, 1.00), 2.0),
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


def frame_and_light(cam_o, mesh_objs, azim_deg=-38.0, elev_deg=33.0, fill_fraction=0.82):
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
    xs = []
    ys = []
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
                obj.data.energy = 280.0 * (sc ** 2)
                obj.data.size = 1.6 * sc
            elif obj.name == "FillCool":
                obj.location = center + Vector((-2.4, -1.8, 1.4)) * sc
                obj.data.energy = 155.0 * (sc ** 2)
                obj.data.size = 2.0 * sc
            elif obj.name == "RimPurple":
                obj.location = center + Vector((-1.2, 2.5, 2.1)) * sc
                obj.data.energy = 240.0 * (sc ** 2)
                obj.data.size = 1.5 * sc
            obj.rotation_euler = (center - obj.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.view_layer.update()


def render_to_rgba(scene, filepath):
    scene.render.filepath = filepath
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(filepath)
    w, h = img.size[0], img.size[1]
    arr = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(arr)
    bpy.data.images.remove(img)
    return arr.reshape((h, w, 4))


def save_contact_grid(tiles, cols, rows, out_path, gap=12, checker_bg=True):
    th, tw, _ = tiles[0].shape
    out_w = cols * tw + (cols + 1) * gap
    out_h = rows * th + (rows + 1) * gap
    canvas = np.zeros((out_h, out_w, 4), dtype=np.float32)
    canvas[:, :, 0] = 0.055
    canvas[:, :, 1] = 0.048
    canvas[:, :, 2] = 0.082
    canvas[:, :, 3] = 1.0

    if checker_bg:
        cell = max(16, tw // 16)
        yy, xx = np.mgrid[0:th, 0:tw]
        chk = ((xx // cell) + (yy // cell)) % 2
        bg_tile = np.zeros((th, tw, 3), dtype=np.float32)
        bg_tile[:, :, 0] = np.where(chk == 0, 0.14, 0.20)
        bg_tile[:, :, 1] = np.where(chk == 0, 0.13, 0.18)
        bg_tile[:, :, 2] = np.where(chk == 0, 0.19, 0.26)

    for idx, tile in enumerate(tiles):
        if idx >= cols * rows:
            break
        r = idx // cols
        c = idx % cols
        y0 = out_h - (r + 1) * (th + gap)
        x0 = gap + c * (tw + gap)
        if checker_bg:
            alpha = tile[:, :, 3:4]
            comp = tile[:, :, :3] * alpha + bg_tile * (1.0 - alpha)
            canvas[y0:y0 + th, x0:x0 + tw, :3] = comp
            canvas[y0:y0 + th, x0:x0 + tw, 3] = 1.0
        else:
            canvas[y0:y0 + th, x0:x0 + tw, :] = tile

    img = bpy.data.images.new("ContactGrid", width=out_w, height=out_h, alpha=True)
    img.pixels.foreach_set(canvas.ravel())
    img.filepath_raw = out_path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


# =============================================================================
# PIPELINE PRINCIPAL
# =============================================================================
LOTE_A = [
    ("EsteiraRoletes_LoFi",      "icon_conveyor_straight.png",  build_esteira_roletes,      -36.0, 34.0, 0.82),
    ("EsteiraCurva_LoFi",        "icon_conveyor_corner.png",    build_esteira_curva,        -38.0, 36.0, 0.82),
    ("FunilPuxador_LoFi",        "icon_hopper_puller.png",      build_funil_puxador,        -36.0, 30.0, 0.82),
    ("GotejadorCobre_LoFi",      "icon_copper_dripper.png",     build_gotejador_cobre,      -44.0, 24.0, 0.82),
    ("VentiladorSimples_LoFi",   "icon_basic_fan.png",          build_ventilador_simples,   -34.0, 24.0, 0.82),
    ("ExaustorIndustrial_LoFi",  "icon_industrial_exhaust.png", build_exaustor_industrial,  -38.0, 26.0, 0.82),
    ("QuadroDisjuntor_LoFi",     "icon_breaker_box.png",        build_quadro_disjuntor,     -30.0, 20.0, 0.82),
]

LOTE_B = [
    ("Col_VinilDourado_LoFi",    "icon_col_vinyl.png",          build_col_vinil_dourado,    -26.0, 22.0, 0.82),
    ("Col_LampiaoVintage_LoFi",  "icon_col_lantern.png",        build_col_lampiao_vintage,  -34.0, 22.0, 0.82),
    ("Col_ChaveMestra_LoFi",     "icon_col_masterkey.png",      build_col_chave_mestra,     -24.0, 38.0, 0.83),
    ("Col_EspatulaCobre_LoFi",   "icon_col_spatula.png",        build_col_espatula_cobre,   -28.0, 22.0, 0.82),
    ("Col_AmpolaGenetica_LoFi",  "icon_col_vial.png",           build_col_ampola_genetica,  -34.0, 22.0, 0.82),
    ("Col_PlacaLenda_LoFi",      "icon_col_legend_plaque.png",  build_col_placa_lenda,      -24.0, 20.0, 0.82),
]


def run_batch(batch_list, batch_label, cols, rows, hi_contact_name, icon_contact_name):
    report_items = []
    hi_tiles = []
    icon_tiles = []
    tmp_hi = os.path.join(OUT_PREVIEWS_DIR, f"_tmp_{batch_label}_hi.png")

    for model_name, icon_name, builder_fn, az, el, fill in batch_list:
        clear_scene()
        objs = builder_fn()
        stats = measure_objects(objs)

        # 1) Exportar FBX
        fbx_path = os.path.join(OUT_MODELS_DIR, model_name + ".fbx")
        export_fbx(objs, fbx_path)

        # 2) Renderizar icone 256x256 RGBA transparente
        cam = setup_icon_studio(bpy.context.scene, width=256, height=256, transparent=True)
        frame_and_light(cam, objs, azim_deg=az, elev_deg=el, fill_fraction=fill)
        icon_path = os.path.join(OUT_ICONS_DIR, icon_name)
        rgba_256 = render_to_rgba(bpy.context.scene, icon_path)
        icon_tiles.append(rgba_256)

        alpha = rgba_256[:, :, 3]
        bmax = float(max(alpha[0, :].max(), alpha[-1, :].max(), alpha[:, 0].max(), alpha[:, -1].max()))
        ys_nz, xs_nz = np.where(alpha > 0.05)
        cov_w = float((xs_nz.max() - xs_nz.min() + 1) / 256.0) if len(xs_nz) else 0.0
        cov_h = float((ys_nz.max() - ys_nz.min() + 1) / 256.0) if len(ys_nz) else 0.0

        # 3) Renderizar previa 512x512 no mesmo angulo para folha de contato detalhada
        bpy.context.scene.render.resolution_x = 512
        bpy.context.scene.render.resolution_y = 512
        rgba_512 = render_to_rgba(bpy.context.scene, tmp_hi)
        hi_tiles.append(rgba_512)

        fbx_size = os.path.getsize(fbx_path) if os.path.exists(fbx_path) else 0
        icon_size = os.path.getsize(icon_path) if os.path.exists(icon_path) else 0

        report_items.append({
            "model": model_name + ".fbx",
            "fbx_bytes": fbx_size,
            "icon": icon_name,
            "icon_bytes": icon_size,
            "dims_m": stats["dims_m"],
            "min_blender": stats["min_blender"],
            "tris": stats["tris"],
            "icon_coverage_wh": [round(cov_w, 3), round(cov_h, 3)],
            "icon_border_alpha": round(bmax, 4),
            "clipped": bmax > 0.05,
        })
        print(
            f"[{batch_label}] {model_name}.fbx ({fbx_size} B, tris={stats['tris']}, dims={stats['dims_m']}, minZ={stats['min_blender'][2]}) "
            f"| {icon_name} ({icon_size} B, cov=({cov_w:.2f},{cov_h:.2f}), borderA={bmax:.3f})"
        )

    if os.path.exists(tmp_hi):
        os.remove(tmp_hi)

    # Preenche slot vazio se houver
    empty_512 = np.zeros((512, 512, 4), dtype=np.float32)
    empty_256 = np.zeros((256, 256, 4), dtype=np.float32)
    while len(hi_tiles) < cols * rows:
        hi_tiles.append(empty_512)
        icon_tiles.append(empty_256)

    hi_path = os.path.join(OUT_PREVIEWS_DIR, hi_contact_name)
    save_contact_grid(hi_tiles, cols=cols, rows=rows, out_path=hi_path, gap=14, checker_bg=True)

    ic_path = os.path.join(OUT_PREVIEWS_DIR, icon_contact_name)
    save_contact_grid(icon_tiles, cols=cols, rows=rows, out_path=ic_path, gap=10, checker_bg=True)
    return report_items


def main():
    rep_a = run_batch(
        LOTE_A, "LoteA", cols=4, rows=2,
        hi_contact_name="LoteA_Automacao_Contato.png",
        icon_contact_name="LoteA_Icones256_Contato.png",
    )
    rep_b = run_batch(
        LOTE_B, "LoteB", cols=3, rows=2,
        hi_contact_name="LoteB_Colecionaveis_Contato.png",
        icon_contact_name="LoteB_Icones256_Contato.png",
    )

    report = {
        "staging_root": STAGING_ROOT,
        "lote_a": rep_a,
        "lote_b": rep_b,
    }
    rep_path = os.path.join(OUT_PREVIEWS_DIR, "relatorio_onda_automacao.json")
    with open(rep_path, "w", encoding="utf-8") as f:
        json.dump(report, f, indent=2, ensure_ascii=False)
    print(f"\n[CONCLUIDO] 13 FBX + 13 icones 256x256 + folhas de contato gerados! Relatorio: {rep_path}")


if __name__ == "__main__":
    main()
