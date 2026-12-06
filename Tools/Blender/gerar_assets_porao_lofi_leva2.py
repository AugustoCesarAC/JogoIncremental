# -*- coding: utf-8 -*-
"""
Gerador da 2ª Leva de Arte 3D — Stylized Lo-Fi Diorama (Mid-Poly Chanfrado)
Projeto: Alquimista Urbano Lo-Fi (JogoIncremental)
Engine destino: Unity 6000.4 URP (Assets/_Game/Resources/Art/Models/*.fbx)

Completa 100% dos móveis do Porão (6 móveis restantes) + Food-Truck da Praça Noturna:
  1. Cama_LoFi.fbx          (1.86 x 0.88 x 0.86 m) — cabeceira/travesseiro em -X Unity (+X Blender), manta em +X Unity (-X Blender)
  2. Geladeira_LoFi.fbx     (0.76 x 0.72 x 1.48 m) — retrô verde-menta, 2 portas, puxadores cromados em +Z Unity (-Y Blender), 2 post-its
  3. Sofa_LoFi.fbx          (1.78 x 0.80 x 0.86 m) — 2 lugares azul-petróleo, encosto em -Z Unity (+Y Blender), almofada mostarda
  4. TvRetro_LoFi.fbx       (0.84 x 0.54 x 1.12 m) — rack com 3 fitas/livros + TV CRT + objeto separado TvScreenFace em +Z Unity (-Y Blender)
  5. FiltroCarvao_LoFi.fbx  (0.66 x 0.66 x 1.22 m) — pedestal, cilindro aço escovado, 2 cintas, exaustor com hélices, manômetro/LED verde
  6. RadioLoFi_LoFi.fbx     (0.64 x 0.48 x 1.06 m) — mesinha com fitas cassete + boombox nogueira, 2 falantes, visor Mat_AmberGlow, antena
  7. FoodTruck_LoFi.fbx     (3.80 x 1.85 x 2.35 m) — Praça Noturna, balcão/janela/toldo em +Z Unity (-Y Blender), letreiro luminoso no teto

Convenções técnicas (idênticas à 1ª Leva):
- 1 unidade = 1 metro.
- Pivô na base (0, 0, 0) com MinZ = 0.000 m no Blender (MinY = 0.000 m na Unity).
- Frente em -Y no Blender (+Z na Unity); Esquerda -X na Unity = +X no Blender.
- Exportação FBX: axis_forward='-Z', axis_up='Y', use_mesh_modifiers=True,
  apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True.
- Materiais Principled BSDF puros (Mat_*), sem texturas com texto.
"""

import json
import math
import os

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
# PALETA DE MATERIAIS STYLIZED LO-FI (PRINCIPLED BSDF — COMPATÍVEL COM LEVA 1)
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
    # Madeiras Lo-Fi quentes (mesmos códigos da Leva 1)
    "Mat_WarmWood":         dict(color="#8A5634", rough=0.52, metal=0.00),
    "Mat_DarkWood":         dict(color="#4F301D", rough=0.58, metal=0.00),
    "Mat_LightWood":        dict(color="#B87E4E", rough=0.48, metal=0.00),
    "Mat_RadioWalnut":      dict(color="#6D3A24", rough=0.44, metal=0.00),

    # Metais (Latão, Cobre, Aço Escuro, Inox, Cromado)
    "Mat_Brass":            dict(color="#D9A74A", rough=0.28, metal=0.88),
    "Mat_Copper":           dict(color="#D67647", rough=0.26, metal=0.90),
    "Mat_DarkSteel":        dict(color="#2D323E", rough=0.40, metal=0.76),
    "Mat_BrushedSteel":     dict(color="#9DA6B2", rough=0.30, metal=0.86),
    "Mat_FilterMesh":       dict(color="#555E6B", rough=0.44, metal=0.72),
    "Mat_Chrome":           dict(color="#D5DCE4", rough=0.16, metal=0.94),

    # Neutros, Borracha, Cerâmica
    "Mat_SlateStone":       dict(color="#343844", rough=0.45, metal=0.10),
    "Mat_MatRubber":        dict(color="#20232B", rough=0.84, metal=0.00),
    "Mat_CreamCeramic":     dict(color="#DFD2BC", rough=0.38, metal=0.00),
    "Mat_Terracotta":       dict(color="#C96442", rough=0.66, metal=0.00),

    # Cama Cozy
    "Mat_BedMattress":      dict(color="#EDE5D6", rough=0.86, metal=0.00),
    "Mat_BedPillow":        dict(color="#F7F2E8", rough=0.84, metal=0.00),
    "Mat_BedBlanket":       dict(color="#8F343A", rough=0.88, metal=0.00),
    "Mat_BedBlanketTrim":   dict(color="#C95E44", rough=0.84, metal=0.00),

    # Geladeira Retrô Verde-Menta
    "Mat_FridgeMint":       dict(color="#8AC4B2", rough=0.26, metal=0.08, coat=0.68),
    "Mat_FridgeGasket":     dict(color="#252B31", rough=0.78, metal=0.00),
    "Mat_StickyYellow":     dict(color="#F5D354", rough=0.72, metal=0.00),
    "Mat_StickyCoral":      dict(color="#EC755D", rough=0.72, metal=0.00),

    # Sofá Azul-Petróleo + Almofada Mostarda
    "Mat_SofaTeal":         dict(color="#2C5A6A", rough=0.86, metal=0.00),
    "Mat_SofaTealLight":    dict(color="#3C7082", rough=0.84, metal=0.00),
    "Mat_CushionMustard":   dict(color="#E2A038", rough=0.84, metal=0.00),

    # TV Retrô + Fitas/Livros + Tela Separada
    "Mat_TvCasing":         dict(color="#2B2E38", rough=0.42, metal=0.18),
    "Mat_TvBezel":          dict(color="#1A1D24", rough=0.36, metal=0.10),
    "Mat_TvScreenOff":      dict(color="#1A2434", rough=0.15, metal=0.08, coat=0.85),
    "Mat_BookTeal":         dict(color="#35747E", rough=0.74, metal=0.00),
    "Mat_BookTerracotta":   dict(color="#C55C3E", rough=0.74, metal=0.00),
    "Mat_BookMustard":      dict(color="#DDA43E", rough=0.74, metal=0.00),

    # Rádio Lo-Fi
    "Mat_SpeakerCloth":     dict(color="#1C1E24", rough=0.88, metal=0.00),
    "Mat_CassetteShell":    dict(color="#D7D0C3", rough=0.46, metal=0.00),

    # Food-Truck Praça Noturna
    "Mat_TruckTeal":        dict(color="#2A6D78", rough=0.30, metal=0.22, coat=0.58),
    "Mat_TruckCream":       dict(color="#F0E5CF", rough=0.34, metal=0.06, coat=0.38),
    "Mat_AwningOrange":     dict(color="#E8752E", rough=0.76, metal=0.00),
    "Mat_GlassNight":       dict(color="#22344A", rough=0.12, metal=0.12, coat=0.92),

    # Emissivos Lo-Fi
    "Mat_AmberGlow":        dict(color="#FFB042", rough=0.20, metal=0.00, emit="#FF9624", emit_str=3.2),
    "Mat_LedGreen":         dict(color="#4CF27E", rough=0.18, metal=0.00, emit="#2CE062", emit_str=4.0),
    "Mat_HeadlightGlow":    dict(color="#FFF2BE", rough=0.15, metal=0.00, emit="#FFE496", emit_str=3.8),
    "Mat_TaillightGlow":    dict(color="#EB3D3D", rough=0.18, metal=0.00, emit="#DB2B2B", emit_str=3.0),
    "Mat_NeonSignCoral":    dict(color="#FF724E", rough=0.20, metal=0.00, emit="#FF5A34", emit_str=3.6),
    "Mat_InteriorWall":     dict(color="#7A5236", rough=0.62, metal=0.00),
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
# HELPERS DE MODELAGEM MID-POLY CHANFRADA (BMESH — IDÊNTICOS À LEVA 1)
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

    max_bevel = min(sx, sy, sz) * 0.42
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
    max_b = min(r_bot, r_top, height * 0.42) * 0.45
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

    tangents = []
    for i in range(len(pts)):
        if i == 0:
            t = (pts[1] - pts[0]).normalized()
        elif i == len(pts) - 1:
            t = (pts[-1] - pts[-2]).normalized()
        else:
            t = (pts[i + 1] - pts[i]).normalized() + (pts[i] - pts[i - 1]).normalized()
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
    """Garante MinZ == 0.0000 exato no conjunto de objetos sem alterar pivô XY."""
    deps = bpy.context.evaluated_depsgraph_get()
    min_z = 1e9
    for obj in objs:
        eval_obj = obj.evaluated_get(deps)
        mesh = eval_obj.to_mesh()
        for v in mesh.vertices:
            w = obj.matrix_world @ v.co
            if w.z < min_z:
                min_z = w.z
        eval_obj.to_mesh_clear()

    if abs(min_z) > 1e-6:
        for obj in objs:
            if obj.location.length < 1e-6:
                for v in obj.data.vertices:
                    v.co.z -= min_z
                obj.data.update()
            else:
                obj.location.z -= min_z


# =============================================================================
# 1. CAMA LO-FI (2x1, 1.86 x 0.88 x 0.86 m)
#    Cabeceira e travesseiro em -X Unity (+X Blender)
#    Manta dobrada sobre os pés em +X Unity (-X Blender)
# =============================================================================
def build_cama_lofi():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_wood = pal.idx("Mat_WarmWood")
    m_dwood = pal.idx("Mat_DarkWood")
    m_brass = pal.idx("Mat_Brass")
    m_matt = pal.idx("Mat_BedMattress")
    m_pillow = pal.idx("Mat_BedPillow")
    m_blanket = pal.idx("Mat_BedBlanket")
    m_trim = pal.idx("Mat_BedBlanketTrim")

    # 4 pés chanfrados de madeira escura + sapatas de latão tocando Z = 0.000
    for sx in (-0.865, 0.865):
        for sy in (-0.375, 0.375):
            add_beveled_box(bm, (sx, sy, 0.015), (0.088, 0.088, 0.030), m_brass, bevel=0.005, segs=2)
            add_beveled_box(bm, (sx, sy, 0.085), (0.080, 0.080, 0.120), m_dwood, bevel=0.010, segs=2)

    # Estrutura principal de madeira quente chanfrada (1.86 x 0.88 m, Z = 0.14..0.32)
    add_beveled_box(bm, (0.0, 0.0, 0.228), (1.84, 0.86, 0.175), m_wood, bevel=0.014, segs=2)
    # Moldura lateral reforçada externa (cravando exatamente 1.86 x 0.88 m!)
    add_beveled_box(bm, (0.0, -0.422, 0.255), (1.84, 0.036, 0.150), m_wood, bevel=0.009, segs=2)
    add_beveled_box(bm, (0.0,  0.422, 0.255), (1.84, 0.036, 0.150), m_wood, bevel=0.009, segs=2)

    # Peseira baixa chanfrada nos pés (-X Blender = +X Unity, X = -0.895)
    add_beveled_box(bm, (-0.892, 0.0, 0.290), (0.070, 0.880, 0.310), m_wood, bevel=0.014, segs=2)
    add_beveled_box(bm, (-0.892, 0.0, 0.445), (0.076, 0.880, 0.044), m_dwood, bevel=0.010, segs=2)

    # Cabeceira estilizada em +X Blender (-X Unity, X = +0.888, topo cravado em Z = 0.860 m!)
    # 2 pilares verticais laterais + travessa superior chanfrada + painel com ripas verticais
    for sy in (-0.393, 0.393):
        add_beveled_box(bm, (0.888, sy, 0.495), (0.080, 0.090, 0.720), m_wood, bevel=0.012, segs=2)
        # Detalhe sutil de latão no topo de cada pilar
        add_beveled_box(bm, (0.888, sy, 0.848), (0.084, 0.094, 0.024), m_brass, bevel=0.005, segs=2)
    # Barra superior da cabeceira (topo exato Z = 0.860 m)
    add_beveled_box(bm, (0.888, 0.0, 0.818), (0.078, 0.860, 0.084), m_wood, bevel=0.016, segs=3)
    # Painel traseiro escuro da cabeceira
    add_beveled_box(bm, (0.896, 0.0, 0.560), (0.044, 0.730, 0.460), m_dwood, bevel=0.008, segs=2)
    # 5 ripas verticais estilizadas em madeira quente na face da cabeceira
    for ri in range(-2, 3):
        add_beveled_box(bm, (0.874, ri * 0.135, 0.575), (0.032, 0.088, 0.430), m_wood, bevel=0.008, segs=2)

    # Colchão fofo creme chanfrado (Z = 0.31..0.525, macio com bevel generoso!)
    add_beveled_box(bm, (-0.005, 0.0, 0.418), (1.710, 0.806, 0.215), m_matt, bevel=0.056, segs=4)
    # Friso/costura discreta contornando o colchão
    add_beveled_box(bm, (-0.005, 0.0, 0.498), (1.718, 0.812, 0.014), m_pillow, bevel=0.005, segs=2)

    # Travesseiro fofo inclinado em +X Blender (-X Unity) apoiado na cabeceira!
    # Rotação -0.30 em Y ergue o lado +X contra a cabeceira
    add_beveled_box(
        bm, (0.640, 0.0, 0.592), (0.340, 0.580, 0.125), m_pillow,
        bevel=0.052, segs=4, rot_euler=(0.0, -0.32, 0.0),
    )

    # Manta vinho/terracota dobrada sobre os pés (-X Blender = +X Unity)
    # Corpo principal da manta cobrindo de X = +0.16 até X = -0.845 e caindo pelas laterais
    add_beveled_box(bm, (-0.345, 0.0, 0.462), (1.020, 0.858, 0.175), m_blanket, bevel=0.042, segs=3)
    # Abas laterais caindo suavemente sobre a borda do colchão
    for sy in (-0.418, 0.418):
        add_beveled_box(bm, (-0.345, sy, 0.398), (0.990, 0.036, 0.185), m_blanket, bevel=0.014, segs=2)
    # Dobra superior aconchegante (virada da manta) em tom terracota quente!
    add_beveled_box(bm, (0.125, 0.0, 0.525), (0.200, 0.866, 0.082), m_trim, bevel=0.030, segs=3)
    for sy in (-0.422, 0.422):
        add_beveled_box(bm, (0.125, sy, 0.440), (0.185, 0.038, 0.175), m_trim, bevel=0.014, segs=2)
    # Segunda faixa/dobra dobrada na extremidade dos pés para dar textura cozy de cama arrumada
    add_beveled_box(bm, (-0.700, 0.0, 0.532), (0.260, 0.862, 0.055), m_trim, bevel=0.022, segs=3)

    obj = finalize_mesh_object("Cama_LoFi", bm, pal, smooth_angle_deg=42.0)
    snap_min_z_to_zero([obj])
    return [obj]


# =============================================================================
# 2. GELADEIRA RETRÔ LO-FI (1x1, 0.76 x 0.72 x 1.48 m)
#    Verde-menta suave, 2 portas, puxadores cromados na frente (-Y Blender = +Z Unity),
#    pezinhos escuros e 2 post-its/ímãs coloridos na porta superior!
# =============================================================================
def build_geladeira_lofi():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_mint = pal.idx("Mat_FridgeMint")
    m_gasket = pal.idx("Mat_FridgeGasket")
    m_chrome = pal.idx("Mat_Chrome")
    m_steel = pal.idx("Mat_DarkSteel")
    m_rubber = pal.idx("Mat_MatRubber")
    m_brass = pal.idx("Mat_Brass")
    m_yellow = pal.idx("Mat_StickyYellow")
    m_coral = pal.idx("Mat_StickyCoral")

    # 4 pezinhos escuros arredondados tocando exatamente Z = 0.000..0.055
    for sx in (-0.285, 0.285):
        for sy in (-0.205, 0.275):
            add_beveled_cyl(bm, (sx, sy, 0.028), 0.044, 0.036, 0.056, m_rubber, segs=18, bevel=0.008)
            add_beveled_cyl(bm, (sx, sy, 0.058), 0.040, 0.040, 0.014, m_steel, segs=18, bevel=0.003)

    # Corpo principal retrô arredondado verde-menta (largura 0.76, Y = -0.24..+0.36 -> prof 0.60, Z = 0.055..1.480)
    add_beveled_box(bm, (0.0, 0.060, 0.768), (0.760, 0.600, 1.425), m_mint, bevel=0.072, segs=4)

    # Junta/borracha escura recuada entre corpo e portas frontais (-Y)
    add_beveled_box(bm, (0.0, -0.242, 0.768), (0.705, 0.032, 1.350), m_gasket, bevel=0.012, segs=2)

    # Porta Superior (Freezer): Z = 1.035..1.452, frente em Y = -0.25..-0.32
    add_beveled_box(bm, (0.0, -0.282, 1.242), (0.734, 0.072, 0.415), m_mint, bevel=0.032, segs=4)

    # Porta Inferior (Geladeira): Z = 0.088..1.008, frente em Y = -0.25..-0.32
    add_beveled_box(bm, (0.0, -0.282, 0.548), (0.734, 0.072, 0.920), m_mint, bevel=0.032, segs=4)

    # Friso cromado horizontal discreto + emblema retrô no topo da porta superior
    add_beveled_box(bm, (0.0, -0.320, 1.365), (0.210, 0.016, 0.028), m_chrome, bevel=0.006, segs=2)
    add_beveled_box(bm, (0.0, -0.314, 1.022), (0.680, 0.014, 0.014), m_steel, bevel=0.003, segs=1)

    # 2 Puxadores cromados curvos retrô na frente (-Y) no lado direito Unity (-X Blender = -0.255)
    # Chegam exatamente a Y = -0.360 -> profundidade total (-0.360 até +0.360) = 0.720 m!
    for z_bot, z_top in [(1.125, 1.335), (0.630, 0.920)]:
        hx = -0.255
        handle_pts = [
            (hx, -0.314, z_bot),
            (hx, -0.344, z_bot + 0.012),
            (hx, -0.348, (z_bot + z_top) * 0.5),
            (hx, -0.344, z_top - 0.012),
            (hx, -0.314, z_top),
        ]
        add_tube_path(bm, handle_pts, 0.013, m_chrome, segs=14)
        for hz in (z_bot, z_top):
            add_beveled_cyl(
                bm, (hx, -0.318, hz), 0.022, 0.019, 0.018, m_chrome,
                segs=16, bevel=0.004, rot_euler=(math.pi * 0.5, 0.0, 0.0),
            )

    # 2 dobradiças cromadas discretas na lateral oposta (+X Blender = -X Unity)
    for hz in (1.42, 1.02, 0.14):
        add_beveled_box(bm, (0.358, -0.252, hz), (0.024, 0.032, 0.028), m_chrome, bevel=0.005, segs=2)

    # 2 Post-its / ímãs coloridos na porta superior (+X Blender = esquerda da porta na frente!)
    # Post-it amarelo levemente inclinado + ímã coral
    add_beveled_box(
        bm, (0.120, -0.320, 1.255), (0.128, 0.008, 0.128), m_yellow,
        bevel=0.002, segs=1, rot_euler=(0.0, 0.08, 0.0),
    )
    add_beveled_cyl(
        bm, (0.118, -0.327, 1.304), 0.016, 0.015, 0.010, m_coral,
        segs=14, bevel=0.003, rot_euler=(math.pi * 0.5, 0.0, 0.0),
    )
    # Post-it coral menor + ímã de latão
    add_beveled_box(
        bm, (0.235, -0.320, 1.135), (0.105, 0.008, 0.095), m_coral,
        bevel=0.002, segs=1, rot_euler=(0.0, -0.11, 0.0),
    )
    add_beveled_cyl(
        bm, (0.238, -0.327, 1.170), 0.015, 0.014, 0.010, m_brass,
        segs=14, bevel=0.003, rot_euler=(math.pi * 0.5, 0.0, 0.0),
    )

    # Grade condensadora discreta nas costas (+Y = +0.355) para ficar bonito ao girar a câmera
    for gz in (0.34, 0.54, 0.74, 0.94, 1.14):
        add_beveled_cyl(
            bm, (0.0, 0.354, gz), 0.006, 0.006, 0.52, m_steel,
            segs=10, bevel=0.002, rot_euler=(0.0, math.pi * 0.5, 0.0),
        )

    obj = finalize_mesh_object("Geladeira_LoFi", bm, pal, smooth_angle_deg=44.0)
    snap_min_z_to_zero([obj])
    return [obj]


# =============================================================================
# 3. SOFÁ COZY 2 LUGARES LO-FI (2x1, 1.78 x 0.80 x 0.86 m)
#    Azul-petróleo, base de madeira + pés chanfrados, encosto em -Z Unity (+Y Blender),
#    2 almofadas de assento fofas, braços arredondados e 1 almofadinha mostarda no canto!
# =============================================================================
def build_sofa_lofi():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_wood = pal.idx("Mat_WarmWood")
    m_dwood = pal.idx("Mat_DarkWood")
    m_brass = pal.idx("Mat_Brass")
    m_teal = pal.idx("Mat_SofaTeal")
    m_teal_l = pal.idx("Mat_SofaTealLight")
    m_mustard = pal.idx("Mat_CushionMustard")

    # 4 pés chanfrados cônicos estilo Mid-Century Lo-Fi (tocando Z = 0.000..0.145)
    for sx in (-0.755, 0.755):
        for sy in (-0.285, 0.285):
            # Leve abertura elegante nos pés
            tilt_x = 0.12 if sy > 0 else -0.12
            tilt_y = -0.12 if sx > 0 else 0.12
            add_beveled_cyl(
                bm, (sx, sy, 0.075), 0.024, 0.036, 0.150, m_dwood,
                segs=16, bevel=0.005, rot_euler=(tilt_x, tilt_y, 0.0),
            )
            add_beveled_cyl(bm, (sx * 1.01, sy * 1.02, 0.014), 0.025, 0.024, 0.028, m_brass, segs=16, bevel=0.003)

    # Base de madeira quente chanfrada (1.74 x 0.76 x 0.095, Z = 0.135..0.230)
    add_beveled_box(bm, (0.0, 0.0, 0.182), (1.740, 0.760, 0.096), m_wood, bevel=0.014, segs=2)

    # Plataforma estofada inferior (sob as almofadas)
    add_beveled_box(bm, (0.0, 0.02, 0.245), (1.460, 0.720, 0.070), m_teal, bevel=0.022, segs=3)

    # Encosto traseiro estrutural em +Y Blender (-Z Unity, Y = +0.295, Z = 0.22..0.81)
    add_beveled_box(bm, (0.0, 0.295, 0.515), (1.740, 0.210, 0.590), m_teal, bevel=0.052, segs=3)

    # 2 Braços arredondados laterais (largura externa total = 1.780 m, prof = 0.800 m)
    for sx in (-0.795, 0.795):
        add_beveled_box(bm, (sx, 0.00, 0.405), (0.190, 0.790, 0.370), m_teal, bevel=0.056, segs=4)
        # Rolo arredondado fofo no topo do braço
        add_beveled_cyl(
            bm, (sx, 0.00, 0.548), 0.088, 0.088, 0.785, m_teal,
            segs=20, bevel=0.032, bev_segs=3, rot_euler=(math.pi * 0.5, 0.0, 0.0),
        )

    # 2 Almofadas de assento fofas (X = ±0.355, Y = -0.055, Z = 0.27..0.445)
    for sx in (-0.358, 0.358):
        add_beveled_box(bm, (sx, -0.055, 0.358), (0.706, 0.650, 0.178), m_teal_l, bevel=0.054, segs=4)

    # 2 Almofadas fofas de encosto (encostadas em +Y, topo cravado em Z = 0.860 m!)
    for sx in (-0.358, 0.358):
        add_beveled_box(
            bm, (sx, 0.175, 0.625), (0.695, 0.195, 0.460), m_teal_l,
            bevel=0.056, segs=4, rot_euler=(0.14, 0.0, 0.0),
        )
        # 2 botõezinhos capitonê discretos em cada almofada de encosto
        for bx in (-0.16, 0.16):
            add_beveled_cyl(
                bm, (sx + bx, 0.082, 0.630), 0.018, 0.015, 0.012, m_teal,
                segs=12, bevel=0.004, rot_euler=(math.pi * 0.5 + 0.14, 0.0, 0.0),
            )

    # 1 Almofadinha decorativa mostarda/âmbar no canto esquerdo (+X Blender = -X Unity)
    add_beveled_box(
        bm, (0.555, 0.030, 0.540), (0.310, 0.145, 0.310), m_mustard,
        bevel=0.054, segs=4, rot_euler=(0.24, -0.22, -0.52),
    )
    add_beveled_cyl(
        bm, (0.510, -0.032, 0.538), 0.018, 0.016, 0.014, m_brass,
        segs=12, bevel=0.004, rot_euler=(math.pi * 0.5 + 0.22, -0.20, -0.52),
    )

    obj = finalize_mesh_object("Sofa_LoFi", bm, pal, smooth_angle_deg=44.0)
    snap_min_z_to_zero([obj])
    return [obj]


# =============================================================================
# 4. TV RETRÔ CRT + RACK LO-FI (1x1, 0.84 x 0.54 x 1.12 m)
#    Retorna 2 objetos: TvRetro_Body + objeto separado EXATO chamado "TvScreenFace"!
#    Frente da TV e da tela em -Y Blender (+Z Unity).
# =============================================================================
def build_tv_retro_lofi():
    # ---- OBJETO 1: RACK + CARCAÇA CRT + BOTÕES + GRADE + ANTENA EM V ----
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_wood = pal.idx("Mat_WarmWood")
    m_dwood = pal.idx("Mat_DarkWood")
    m_brass = pal.idx("Mat_Brass")
    m_casing = pal.idx("Mat_TvCasing")
    m_bezel = pal.idx("Mat_TvBezel")
    m_chrome = pal.idx("Mat_Chrome")
    m_rubber = pal.idx("Mat_MatRubber")
    m_amber = pal.idx("Mat_AmberGlow")
    m_bteal = pal.idx("Mat_BookTeal")
    m_bterra = pal.idx("Mat_BookTerracotta")
    m_bmust = pal.idx("Mat_BookMustard")
    m_cream = pal.idx("Mat_CreamCeramic")

    # 4 pés chanfrados do rack + ponteiras de latão (Z = 0.000..0.095)
    for sx in (-0.360, 0.360):
        for sy in (-0.200, 0.200):
            add_beveled_cyl(bm, (sx, sy, 0.014), 0.024, 0.022, 0.028, m_brass, segs=16, bevel=0.004)
            add_beveled_box(bm, (sx, sy, 0.062), (0.056, 0.056, 0.080), m_dwood, bevel=0.008, segs=2)

    # Rack de madeira quente (0.84 x 0.54 m, Z = 0.095..0.505) com nicho aberto real na frente (-Y)!
    # Prateleira base + tampo superior + laterais + painel traseiro (+Y)
    add_beveled_box(bm, (0.0, 0.0, 0.122), (0.820, 0.510, 0.054), m_wood, bevel=0.010, segs=2)
    add_beveled_box(bm, (0.0, 0.0, 0.478), (0.840, 0.540, 0.054), m_wood, bevel=0.012, segs=2)
    add_beveled_box(bm, (-0.386, 0.0, 0.300), (0.048, 0.500, 0.316), m_wood, bevel=0.009, segs=2)
    add_beveled_box(bm, ( 0.386, 0.0, 0.300), (0.048, 0.500, 0.316), m_wood, bevel=0.009, segs=2)
    add_beveled_box(bm, (0.0, 0.232, 0.300), (0.760, 0.036, 0.316), m_dwood, bevel=0.006, segs=2)
    # Divisória interna vertical assimétrica no nicho (separa fitas VHS deitadas dos livros em pé)
    add_beveled_box(bm, (-0.060, 0.010, 0.300), (0.032, 0.460, 0.310), m_dwood, bevel=0.006, segs=2)

    # 3 Fitas VHS / Livros dentro do nicho aberto (bem visíveis pela frente -Y!)
    # 3 livros verticais no compartimento esquerdo (+X Blender)
    add_beveled_box(bm, (0.295, -0.020, 0.268), (0.048, 0.300, 0.236), m_bteal, bevel=0.006, segs=2)
    add_beveled_box(bm, (0.242, -0.010, 0.258), (0.046, 0.285, 0.216), m_bterra, bevel=0.006, segs=2)
    add_beveled_box(
        bm, (0.170, -0.015, 0.252), (0.044, 0.290, 0.212), m_bmust,
        bevel=0.006, segs=2, rot_euler=(0.0, 0.16, 0.0),
    )
    # 2 fitas VHS empilhadas deitadas no compartimento direito (-X Blender) com lombada creme
    for vi, (vz, vmat) in enumerate([(0.168, m_casing), (0.208, m_bterra)]):
        add_beveled_box(bm, (-0.220, -0.040, vz), (0.225, 0.310, 0.034), vmat, bevel=0.005, segs=2, rot_euler=(0.0, 0.0, (vi - 0.5) * 0.07))
        add_beveled_box(bm, (-0.220, -0.194, vz), (0.165, 0.008, 0.022), m_cream, bevel=0.002, segs=1, rot_euler=(0.0, 0.0, (vi - 0.5) * 0.07))

    # ---- TV CRT RETRÔ CHANFRADA EM CIMA DO RACK (Z = 0.505..0.975) ----
    # 4 pezinhos de borracha sob a TV
    for sx in (-0.27, 0.27):
        for sy in (-0.14, 0.10):
            add_beveled_cyl(bm, (sx, sy, 0.516), 0.028, 0.028, 0.022, m_rubber, segs=14, bevel=0.004)

    # Caixa frontal da TV CRT (0.74 x 0.28 x 0.45 m, Y = -0.21..+0.07, Z = 0.525..0.975)
    add_beveled_box(bm, (0.0, -0.070, 0.750), (0.740, 0.280, 0.450), m_casing, bevel=0.034, segs=3)
    # Bojo traseiro afunilado clássico de tubo CRT (+Y = +0.06..+0.23)
    res_back = bmesh.ops.create_cube(bm, size=1.0)
    bverts = res_back["verts"]
    for v in bverts:
        if v.co.y > 0:
            v.co.x *= 0.460
            v.co.z *= 0.290
            v.co.y = 0.225
        else:
            v.co.x *= 0.660
            v.co.z *= 0.400
            v.co.y = 0.040
        v.co.z += 0.750
    bv_set = set(bverts)
    b_edges = [e for e in bm.edges if e.verts[0] in bv_set and e.verts[1] in bv_set]
    bev = bmesh.ops.bevel(bm, geom=b_edges, offset=0.026, segments=3, profile=0.5, affect="EDGES", clamp_overlap=True)
    bverts = [v for v in (bv_set | set(bev["verts"])) if v.is_valid]
    bv_set = set(bverts)
    for f in bm.faces:
        if all(v in bv_set for v in f.verts):
            f.material_index = m_casing

    # Moldura frontal saliente/bezel escuro ao redor da tela (deslocada para +X Blender para deixar o painel de botões em -X!)
    add_beveled_box(bm, (0.072, -0.202, 0.752), (0.524, 0.034, 0.376), m_bezel, bevel=0.016, segs=3)

    # Painel lateral de controles na frente (-X Blender = +X Unity, X = -0.268)
    add_beveled_box(bm, (-0.268, -0.205, 0.752), (0.128, 0.022, 0.372), m_dwood, bevel=0.008, segs=2)
    # 2 Botões giratórios de latão (UHF / VHF)
    for bz in (0.865, 0.780):
        add_beveled_cyl(
            bm, (-0.268, -0.226, bz), 0.032, 0.028, 0.032, m_brass,
            segs=20, bevel=0.005, rot_euler=(math.pi * 0.5, 0.0, 0.0),
        )
        # Ponteiro/aleta giratória no knob
        add_beveled_box(bm, (-0.268, -0.242, bz), (0.010, 0.012, 0.044), m_bezel, bevel=0.002, segs=1, rot_euler=(0.0, 0.45 if bz > 0.82 else -0.35, 0.0))

    # Grade de alto-falante (5 frisos horizontais abaixo dos botões)
    add_beveled_box(bm, (-0.268, -0.214, 0.652), (0.098, 0.014, 0.124), m_bezel, bevel=0.004, segs=2)
    for gi in range(5):
        gz = 0.608 + gi * 0.022
        add_beveled_box(bm, (-0.268, -0.222, gz), (0.086, 0.006, 0.008), m_brass, bevel=0.002, segs=1)

    # Pequeno botão power/LED âmbar no canto inferior direito do painel
    add_beveled_cyl(
        bm, (-0.268, -0.220, 0.576), 0.010, 0.010, 0.012, m_amber,
        segs=12, bevel=0.002, rot_euler=(math.pi * 0.5, 0.0, 0.0),
    )

    # Anteninha retrô em "V" (orelha de coelho) no topo da TV -> topo exato em Z = 1.120 m!
    add_beveled_cyl(bm, (0.0, -0.020, 0.985), 0.058, 0.044, 0.028, m_bezel, segs=20, bevel=0.006)
    add_beveled_cyl(bm, (0.0, -0.020, 1.002), 0.022, 0.022, 0.018, m_chrome, segs=14, bevel=0.003)
    for side in (-1.0, 1.0):
        # Haste saindo em V aberto e ligeiramente inclinado para trás (+Y)
        tip = (side * 0.165, 0.035, 1.112)
        add_tube_path(bm, [(side * 0.014, -0.020, 1.002), tip], 0.0055, m_chrome, segs=10)
        add_ellipsoid(bm, tip, (0.011, 0.011, 0.011), m_chrome, u_segs=12, v_segs=8)

    body_obj = finalize_mesh_object("TvRetro_Body", bm, pal, smooth_angle_deg=40.0)

    # ---- OBJETO 2 SEPARADO: "TvScreenFace" (TELA FRONTAL CRT EM -Y BLENDER = +Z UNITY!) ----
    bm_scr = bmesh.new()
    pal_scr = MatPaletteHelper()
    m_screen = pal_scr.idx("Mat_TvScreenOff")

    # Tela CRT ligeiramente convexa/chanfrada centrada na origem local do objeto TvScreenFace
    # Dimensão: 0.464 larg x 0.028 espessura x 0.324 alt
    add_beveled_box(bm_scr, (0.0, 0.0, 0.0), (0.464, 0.028, 0.324), m_screen, bevel=0.012, segs=3)
    # Leve abaulamento orgânico na face frontal (-Y) para brilho especular de tubo CRT real!
    for v in bm_scr.verts:
        if v.co.y < -0.005:
            nx = v.co.x / 0.232
            nz = v.co.z / 0.162
            bulge = max(0.0, 1.0 - 0.55 * (nx * nx + nz * nz)) * 0.012
            v.co.y -= bulge

    screen_obj = finalize_mesh_object(
        "TvScreenFace",
        bm_scr,
        pal_scr,
        location=(0.072, -0.214, 0.752),
        smooth_angle_deg=45.0,
        weighted_normal=False,
    )

    objs = [body_obj, screen_obj]
    snap_min_z_to_zero(objs)
    return objs


# =============================================================================
# 5. FILTRO DE CARVÃO LO-FI (1x1, 0.66 x 0.66 x 1.22 m)
#    Pedestal escuro, grande cilindro de aço escovado, 2 cintas de reforço,
#    grade/duto superior com hélices internas e manômetro/LED verde frontal (-Y)!
# =============================================================================
def build_filtro_carvao_lofi():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_steel = pal.idx("Mat_DarkSteel")
    m_inox = pal.idx("Mat_BrushedSteel")
    m_mesh = pal.idx("Mat_FilterMesh")
    m_brass = pal.idx("Mat_Brass")
    m_rubber = pal.idx("Mat_MatRubber")
    m_cream = pal.idx("Mat_CreamCeramic")
    m_led = pal.idx("Mat_LedGreen")

    # 4 pezinhos de borracha anti-vibração (Z = 0.000..0.032)
    for sx in (-0.265, 0.265):
        for sy in (-0.265, 0.265):
            add_beveled_cyl(bm, (sx, sy, 0.016), 0.044, 0.040, 0.032, m_rubber, segs=16, bevel=0.005)

    # Pedestal metálico escuro quadrado chanfrado (0.66 x 0.66 m, Z = 0.030..0.145)
    add_beveled_box(bm, (0.0, 0.0, 0.088), (0.660, 0.660, 0.116), m_steel, bevel=0.016, segs=2)
    # 4 parafusos de latão nos cantos superiores do pedestal
    for sx in (-0.270, 0.270):
        for sy in (-0.270, 0.270):
            add_beveled_cyl(bm, (sx, sy, 0.152), 0.016, 0.016, 0.016, m_brass, segs=6, bevel=0.003)

    # Colarinho inferior de aço escuro recebendo o cilindro (Z = 0.145..0.205)
    add_beveled_cyl(bm, (0.0, 0.0, 0.175), 0.282, 0.266, 0.062, m_steel, segs=32, bevel=0.010)

    # Grande cilindro de aço escovado (Z = 0.20..1.02, raio 0.254 m)
    add_beveled_cyl(bm, (0.0, 0.0, 0.610), 0.254, 0.254, 0.820, m_inox, segs=36, bevel=0.010)
    # Camisa central com textura geométrica de malha/aletas verticais (16 nervuras suaves de filtro industrial)
    for k in range(16):
        ang = (2.0 * math.pi * k) / 16.0
        rx = 0.255 * math.cos(ang)
        ry = 0.255 * math.sin(ang)
        # Deixa a zona frontal do painel livre de nervura bem no meio (-pi/2)
        if abs(ang - 1.5 * math.pi) < 0.24:
            continue
        add_beveled_box(
            bm, (rx, ry, 0.610), (0.012, 0.022, 0.720), m_mesh,
            bevel=0.003, segs=1, rot_euler=(0.0, 0.0, ang),
        )

    # 2 Cintas/braçadeiras de reforço em aço escuro + travas laterais de latão (Z = 0.36 e Z = 0.85)
    for cz in (0.365, 0.855):
        add_beveled_cyl(bm, (0.0, 0.0, cz), 0.274, 0.274, 0.056, m_steel, segs=36, bevel=0.008)
        for side in (-1.0, 1.0):
            add_beveled_box(bm, (side * 0.284, 0.0, cz), (0.036, 0.068, 0.044), m_steel, bevel=0.006, segs=2)
            add_beveled_cyl(
                bm, (side * 0.290, 0.0, cz), 0.010, 0.010, 0.088, m_brass,
                segs=12, bevel=0.002, rot_euler=(math.pi * 0.5, 0.0, 0.0),
            )

    # Tampa superior cônica chanfrada + Duto de exaustão OCO com hélices internas (Z = 1.01..1.220 m!)
    add_beveled_cyl(bm, (0.0, 0.0, 1.032), 0.270, 0.245, 0.052, m_steel, segs=36, bevel=0.012)
    duct_prof = [
        (0.215, 1.055),
        (0.182, 1.095),
        (0.182, 1.210),
        (0.174, 1.220),  # topo exato em Z = 1.220 m!
        (0.156, 1.220),
        (0.148, 1.210),
        (0.148, 1.090),  # parede interna OCO!
        (0.000, 1.090),
    ]
    add_lathe(bm, duct_prof, m_steel, segs=32, closed_loop=False)

    # Hélices internas do exaustor (cubo de latão + 5 pás inclinadas de aço escovado em Z = 1.145)
    add_beveled_cyl(bm, (0.0, 0.0, 1.145), 0.040, 0.034, 0.058, m_brass, segs=18, bevel=0.006)
    for bi in range(5):
        ang = (2.0 * math.pi * bi) / 5.0
        bx = 0.086 * math.cos(ang)
        by = 0.086 * math.sin(ang)
        add_beveled_box(
            bm, (bx, by, 1.148), (0.106, 0.048, 0.010), m_inox,
            bevel=0.003, segs=1, rot_euler=(0.36, 0.0, ang),
        )

    # Grade protetora superior na boca do duto (Z = 1.206)
    for ring_r in (0.068, 0.125):
        ring_pts = []
        for s in range(25):
            a = (2.0 * math.pi * s) / 24.0
            ring_pts.append((ring_r * math.cos(a), ring_r * math.sin(a), 1.206))
        add_tube_path(bm, ring_pts, 0.005, m_brass, segs=8, cap_ends=False)
    for k in range(4):
        a = (math.pi * k) / 4.0
        ca, sa = math.cos(a), math.sin(a)
        add_tube_path(bm, [(-0.158 * ca, -0.158 * sa, 1.208), (0.158 * ca, 0.158 * sa, 1.208)], 0.0055, m_steel, segs=8)

    # Caixinha frontal de telemetria + Manômetro + LED Verde frontal (-Y Blender = +Z Unity!)
    add_beveled_box(bm, (0.0, -0.258, 0.610), (0.210, 0.056, 0.126), m_steel, bevel=0.010, segs=2)
    # Manômetro circular de latão + mostrador creme + ponteiro (esquerda = +X Blender)
    add_beveled_cyl(
        bm, (0.042, -0.292, 0.610), 0.044, 0.042, 0.028, m_brass,
        segs=22, bevel=0.005, rot_euler=(math.pi * 0.5, 0.0, 0.0),
    )
    add_beveled_cyl(
        bm, (0.042, -0.303, 0.610), 0.034, 0.034, 0.008, m_cream,
        segs=22, bevel=0.002, rot_euler=(math.pi * 0.5, 0.0, 0.0),
    )
    add_beveled_box(
        bm, (0.046, -0.308, 0.614), (0.006, 0.005, 0.026), m_steel,
        bevel=0.001, segs=1, rot_euler=(0.0, -0.55, 0.0),
    )
    # LED verde emissivo + aro de latão (direita = -X Blender)
    add_beveled_cyl(
        bm, (-0.052, -0.288, 0.625), 0.022, 0.020, 0.018, m_brass,
        segs=16, bevel=0.003, rot_euler=(math.pi * 0.5, 0.0, 0.0),
    )
    add_ellipsoid(bm, (-0.052, -0.299, 0.625), (0.015, 0.012, 0.015), m_led, u_segs=14, v_segs=10)
    # Pequeno interruptor abaixo do LED
    add_beveled_box(bm, (-0.052, -0.290, 0.580), (0.026, 0.016, 0.018), m_inox, bevel=0.003, segs=1)

    obj = finalize_mesh_object("FiltroCarvao_LoFi", bm, pal, smooth_angle_deg=40.0)
    snap_min_z_to_zero([obj])
    return [obj]


# =============================================================================
# 6. RÁDIO LO-FI + MESINHA (1x1, 0.64 x 0.48 x 1.06 m)
#    Mesinha de madeira quente (4 pernas + prateleira com pilha de fitas cassete)
#    + boombox retrô nogueira em cima com 2 falantes circulares frontais (-Y),
#    janela de fita cassete, visor âmbar emissivo (Mat_AmberGlow) e antena inclinada!
# =============================================================================
def build_radio_lofi():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_wood = pal.idx("Mat_WarmWood")
    m_dwood = pal.idx("Mat_DarkWood")
    m_walnut = pal.idx("Mat_RadioWalnut")
    m_brass = pal.idx("Mat_Brass")
    m_chrome = pal.idx("Mat_Chrome")
    m_steel = pal.idx("Mat_DarkSteel")
    m_cloth = pal.idx("Mat_SpeakerCloth")
    m_amber = pal.idx("Mat_AmberGlow")
    m_cass = pal.idx("Mat_CassetteShell")
    m_terra = pal.idx("Mat_Terracotta")
    m_bteal = pal.idx("Mat_BookTeal")
    m_must = pal.idx("Mat_CushionMustard")
    m_rubber = pal.idx("Mat_MatRubber")

    # ---- MESINHA DE MADEIRA QUENTE CHANFRADA (0.64 x 0.48 x 0.56 m) ----
    # 4 pernas chanfradas + sapatas de latão (Z = 0.000..0.530)
    lx, ly = 0.262, 0.184
    for sx in (-lx, lx):
        for sy in (-ly, ly):
            add_beveled_cyl(bm, (sx, sy, 0.014), 0.022, 0.020, 0.028, m_brass, segs=14, bevel=0.004)
            add_beveled_box(bm, (sx, sy, 0.278), (0.048, 0.048, 0.510), m_dwood, bevel=0.008, segs=2)

    # Prateleira inferior (Z = 0.185) + tampo chanfrado superior (0.64 x 0.48 m, topo em Z = 0.560)
    add_beveled_box(bm, (0.0, 0.0, 0.185), (0.560, 0.400, 0.032), m_wood, bevel=0.007, segs=2)
    add_beveled_box(bm, (0.0, 0.0, 0.538), (0.640, 0.480, 0.044), m_wood, bevel=0.011, segs=2)
    # Saia sutil sob o tampo
    add_beveled_box(bm, (0.0, 0.0, 0.500), (0.540, 0.380, 0.040), m_dwood, bevel=0.006, segs=2)

    # Pilha charmosa de 5 fitas cassete na prateleira inferior (com etiquetas coloridas!)
    tape_colors = [m_terra, m_bteal, m_must, m_terra, m_bteal]
    for ti, tmat in enumerate(tape_colors):
        tz = 0.212 + ti * 0.022
        rot_z = (ti - 2.0) * 0.11 + (0.05 if ti % 2 == 0 else -0.04)
        ox = -0.06 + (ti % 2) * 0.018
        add_beveled_box(bm, (ox, -0.01, tz), (0.145, 0.095, 0.019), m_cass, bevel=0.003, segs=1, rot_euler=(0.0, 0.0, rot_z))
        add_beveled_box(bm, (ox, -0.01, tz + 0.008), (0.118, 0.068, 0.006), tmat, bevel=0.001, segs=1, rot_euler=(0.0, 0.0, rot_z))
    # 2 fitinhas cassete apoiadas em pé ao lado da pilha
    for si, (sx, smat) in enumerate([(0.135, m_must), (0.165, m_bteal)]):
        add_beveled_box(bm, (sx, 0.02, 0.252), (0.022, 0.100, 0.100), m_cass, bevel=0.003, segs=1, rot_euler=(0.0, 0.08 * (si + 1), 0.05))
        add_beveled_box(bm, (sx, -0.030, 0.252), (0.018, 0.006, 0.074), smat, bevel=0.001, segs=1, rot_euler=(0.0, 0.08 * (si + 1), 0.05))

    # ---- BOOMBOX / RÁDIO RETRÔ NOGUEIRA EM CIMA DA MESINHA (Z = 0.560..0.920) ----
    # 4 pezinhos de borracha do boombox
    for sx in (-0.23, 0.23):
        for sy in (-0.08, 0.08):
            add_beveled_cyl(bm, (sx, sy, 0.568), 0.018, 0.018, 0.016, m_rubber, segs=12, bevel=0.003)

    # Carcaça principal de nogueira chanfrada (0.580 x 0.236 x 0.284 m, Z = 0.576..0.860)
    add_beveled_box(bm, (0.0, 0.0, 0.718), (0.580, 0.236, 0.284), m_walnut, bevel=0.022, segs=3)
    # Face frontal recuada em aço escuro/cromado (-Y = -0.118)
    add_beveled_box(bm, (0.0, -0.114, 0.718), (0.538, 0.018, 0.244), m_steel, bevel=0.008, segs=2)

    # 2 Alto-falantes circulares frontais (-Y Blender = +Z Unity)
    for sx in (-0.175, 0.175):
        # Aro externo de latão
        add_beveled_cyl(
            bm, (sx, -0.123, 0.715), 0.086, 0.084, 0.018, m_brass,
            segs=28, bevel=0.004, rot_euler=(math.pi * 0.5, 0.0, 0.0),
        )
        # Tela escura do falante
        add_beveled_cyl(
            bm, (sx, -0.128, 0.715), 0.074, 0.074, 0.012, m_cloth,
            segs=28, bevel=0.003, rot_euler=(math.pi * 0.5, 0.0, 0.0),
        )
        # Calota central cromada/latão
        add_ellipsoid(bm, (sx, -0.133, 0.715), (0.024, 0.011, 0.024), m_brass, u_segs=16, v_segs=10)

    # Visor âmbar emissivo de sintonia (Mat_AmberGlow) no centro-topo!
    add_beveled_box(bm, (0.0, -0.123, 0.786), (0.168, 0.014, 0.058), m_chrome, bevel=0.004, segs=2)
    add_beveled_box(bm, (0.0, -0.128, 0.786), (0.152, 0.010, 0.044), m_amber, bevel=0.003, segs=1)
    # Ponteiro fino de estação no visor
    add_beveled_box(bm, (0.026, -0.134, 0.786), (0.006, 0.004, 0.040), m_terra, bevel=0.001, segs=1)

    # Janela de fita cassete (deck central-baixo) com 2 bobinas visíveis!
    add_beveled_box(bm, (0.0, -0.124, 0.674), (0.150, 0.014, 0.098), m_dwood, bevel=0.005, segs=2)
    add_beveled_box(bm, (0.0, -0.130, 0.678), (0.118, 0.008, 0.054), m_cloth, bevel=0.003, segs=1)
    for rx in (-0.030, 0.030):
        add_beveled_cyl(
            bm, (rx, -0.134, 0.678), 0.015, 0.015, 0.006, m_cass,
            segs=14, bevel=0.002, rot_euler=(math.pi * 0.5, 0.0, 0.0),
        )
    # 2 botõezinhos giratórios de volume/sintonia de latão ao lado do deck
    for kx in (-0.056, 0.056):
        add_beveled_cyl(
            bm, (kx, -0.128, 0.608), 0.012, 0.011, 0.016, m_brass,
            segs=14, bevel=0.003, rot_euler=(math.pi * 0.5, 0.0, 0.0),
        )

    # 4 teclas de controle cromadas no topo do rádio (Play/Pause/Rew/Stop)
    for bi in range(4):
        bx = -0.054 + bi * 0.036
        add_beveled_box(bm, (bx, -0.025, 0.866), (0.026, 0.034, 0.018), m_chrome, bevel=0.004, segs=2)

    # Alça de transporte retrô cromada sobre o boombox (Z = 0.86..0.922)
    handle_pts = [
        (-0.220, 0.010, 0.855),
        (-0.220, 0.010, 0.916),
        (-0.200, 0.010, 0.924),
        ( 0.200, 0.010, 0.924),
        ( 0.220, 0.010, 0.916),
        ( 0.220, 0.010, 0.855),
    ]
    add_tube_path(bm, handle_pts, 0.010, m_chrome, segs=12)

    # Antena telescópica inclinada cromada -> topo cravado em Z = 1.060 m!
    add_beveled_cyl(bm, (-0.215, 0.072, 0.866), 0.016, 0.014, 0.018, m_chrome, segs=14, bevel=0.003)
    ant_tip = (-0.295, 0.095, 1.050)
    add_tube_path(bm, [(-0.215, 0.072, 0.870), (-0.255, 0.084, 0.960)], 0.007, m_chrome, segs=10)
    add_tube_path(bm, [(-0.255, 0.084, 0.960), ant_tip], 0.0048, m_chrome, segs=10)
    add_ellipsoid(bm, ant_tip, (0.010, 0.010, 0.010), m_chrome, u_segs=12, v_segs=8)

    obj = finalize_mesh_object("RadioLoFi_LoFi", bm, pal, smooth_angle_deg=40.0)
    snap_min_z_to_zero([obj])
    return [obj]


# =============================================================================
# 7. FOOD-TRUCK NOTURNO COZY LO-FI (3.80 x 1.85 x 2.35 m)
#    +Z Unity (-Y Blender) = lado do balcão/janela de atendimento + toldo listrado!
#    4 rodas, carroceria turquesa-petróleo + faixa creme, balcão retrátil de madeira,
#    janela aberta com iluminação quente (Mat_AmberGlow), toldo laranja/creme
#    e letreiro luminoso retrô no teto!
# =============================================================================
def build_foodtruck_lofi():
    bm = bmesh.new()
    pal = MatPaletteHelper()
    m_teal = pal.idx("Mat_TruckTeal")
    m_cream = pal.idx("Mat_TruckCream")
    m_orange = pal.idx("Mat_AwningOrange")
    m_wood = pal.idx("Mat_WarmWood")
    m_dwood = pal.idx("Mat_DarkWood")
    m_steel = pal.idx("Mat_DarkSteel")
    m_chrome = pal.idx("Mat_Chrome")
    m_brass = pal.idx("Mat_Brass")
    m_rubber = pal.idx("Mat_MatRubber")
    m_glass = pal.idx("Mat_GlassNight")
    m_amber = pal.idx("Mat_AmberGlow")
    m_head = pal.idx("Mat_HeadlightGlow")
    m_tail = pal.idx("Mat_TaillightGlow")
    m_coral = pal.idx("Mat_NeonSignCoral")
    m_inwall = pal.idx("Mat_InteriorWall")

    # Eixo Y da carroceria deslocado levemente para +Y (+0.145) para o corpo ter 1.38 m
    # (Y = -0.545..+0.835), retrovisor traseiro até +0.925 e toldo frontal até -0.925 -> total exato = 1.850 m!
    body_cy = 0.145
    body_w = 1.380  # largura transversal do corpo em Y (Y_min = -0.545, Y_max = +0.835)
    front_y = body_cy - body_w * 0.5  # -0.545 (lado de atendimento -> +Z Unity!)
    back_y = body_cy + body_w * 0.5   # +0.835 (costas do caminhão -> -Z Unity)

    # ---- 1) CHASSI + 4 RODAS/PNEUS RETRÔ (base dos pneus exatamente em Z = 0.000!) ----
    add_beveled_box(bm, (0.0, body_cy, 0.340), (3.580, 1.240, 0.140), m_steel, bevel=0.016, segs=2)

    wheel_r = 0.305
    wheel_xs = [-1.10, 1.06]
    wheel_ys = [front_y + 0.095, back_y - 0.095]
    for wx in wheel_xs:
        for wy in wheel_ys:
            # Pneu gordinho de borracha (centro em Z = wheel_r -> toca Z = 0.000!)
            add_beveled_cyl(
                bm, (wx, wy, wheel_r), wheel_r, wheel_r, 0.210, m_rubber,
                segs=28, bevel=0.042, bev_segs=3, rot_euler=(math.pi * 0.5, 0.0, 0.0),
            )
            # Anel branco/creme retrô (banda branca!)
            side_sign = -1.0 if wy < body_cy else 1.0
            add_beveled_cyl(
                bm, (wx, wy + side_sign * 0.088, wheel_r), 0.195, 0.195, 0.042, m_cream,
                segs=24, bevel=0.010, rot_euler=(math.pi * 0.5, 0.0, 0.0),
            )
            # Calota cromada abaulada
            add_ellipsoid(bm, (wx, wy + side_sign * 0.105, wheel_r), (0.128, 0.036, 0.128), m_chrome, u_segs=20, v_segs=10)
        # Eixo ligando par de rodas
        add_beveled_cyl(
            bm, (wx, body_cy, wheel_r), 0.042, 0.042, body_w - 0.28, m_steel,
            segs=12, bevel=0.004, rot_euler=(math.pi * 0.5, 0.0, 0.0),
        )

    # Para-lamas (arcos de roda) em aço escuro nas 4 rodas
    for wx in wheel_xs:
        for side_sign, fy in [(-1.0, front_y), (1.0, back_y)]:
            add_beveled_box(bm, (wx, fy + side_sign * 0.016, 0.585), (0.760, 0.055, 0.090), m_steel, bevel=0.018, segs=2)

    # Para-choques cromados arredondados (dianteira +X = +1.855, traseira -X = -1.855 -> X total = 3.800 m!)
    add_beveled_box(bm, ( 1.845, body_cy, 0.390), (0.110, 1.370, 0.115), m_chrome, bevel=0.028, segs=3)
    add_beveled_box(bm, (-1.845, body_cy, 0.390), (0.110, 1.370, 0.115), m_chrome, bevel=0.028, segs=3)

    # ---- 2) CARROCERIA TURQUESA-PETRÓLEO CHANFRADA + FAIXA CREME ----
    # Baú principal da cozinha (X = -1.80..+1.06, largura X = 2.86, Z = 0.38..1.98)
    # Construído em seções para a janela de atendimento (-Y) ter VÃO REAL ABERTO!
    # Parte inferior abaixo da janela (toda a extensão do baú, Z = 0.38..0.98)
    add_beveled_box(bm, (-0.370, body_cy, 0.680), (2.860, body_w, 0.600), m_teal, bevel=0.046, segs=3)
    # Parte traseira superior (parede +Y, toda fechada, Z = 0.94..1.98)
    add_beveled_box(bm, (-0.370, back_y - 0.120, 1.460), (2.860, 0.240, 1.040), m_teal, bevel=0.040, segs=3)
    # Parede lateral traseira do baú (-X = -1.80, fechando o fundo da cozinha)
    add_beveled_box(bm, (-1.690, body_cy, 1.460), (0.220, body_w, 1.040), m_teal, bevel=0.042, segs=3)
    # Coluna entre janela de atendimento e cabine (+X = +0.86..+1.06)
    add_beveled_box(bm, (0.940, body_cy, 1.460), (0.240, body_w, 1.040), m_teal, bevel=0.036, segs=3)
    # Faixa superior acima da janela (Z = 1.66..1.98) + Teto arredondado creme
    add_beveled_box(bm, (-0.370, body_cy, 1.820), (2.860, body_w, 0.320), m_teal, bevel=0.042, segs=3)
    add_beveled_box(bm, (-0.180, body_cy, 1.975), (3.180, body_w - 0.10, 0.085), m_cream, bevel=0.038, segs=3)

    # Cabine do motorista na dianteira (+X = +1.02..+1.82) — estilo van retrô cozy!
    # Base inferior da cabine (capô curto arredondado, Z = 0.38..1.18)
    add_beveled_box(bm, (1.420, body_cy, 0.780), (0.800, body_w - 0.04, 0.800), m_teal, bevel=0.064, segs=3)
    # Parte superior da cabine com para-brisa ligeiramente inclinado (Z = 1.14..1.94)
    res_cab = bmesh.ops.create_cube(bm, size=1.0)
    cverts = res_cab["verts"]
    for v in cverts:
        if v.co.z > 0:
            v.co.x = 1.62 if v.co.x > 0 else 1.02
            v.co.y = body_cy + v.co.y * (body_w - 0.14)
            v.co.z = 1.94
        else:
            v.co.x = 1.80 if v.co.x > 0 else 1.02
            v.co.y = body_cy + v.co.y * (body_w - 0.04)
            v.co.z = 1.14
    cv_set = set(cverts)
    c_edges = [e for e in bm.edges if e.verts[0] in cv_set and e.verts[1] in cv_set]
    bev = bmesh.ops.bevel(bm, geom=c_edges, offset=0.052, segments=3, profile=0.5, affect="EDGES", clamp_overlap=True)
    cverts = [v for v in (cv_set | set(bev["verts"])) if v.is_valid]
    cv_set = set(cverts)
    for f in bm.faces:
        if all(v in cv_set for v in f.verts):
            f.material_index = m_teal

    # Faixa creme retrô contornando a cintura do Food-Truck (Z = 0.82..0.94)
    add_beveled_box(bm, (0.010, body_cy, 0.880), (3.635, body_w + 0.024, 0.115), m_cream, bevel=0.016, segs=2)

    # Para-brisa dianteiro inclinado (+X) + 2 janelas laterais da cabine (-Y e +Y) + maçanetas
    add_beveled_box(
        bm, (1.715, body_cy, 1.505), (0.040, 1.180, 0.540), m_glass,
        bevel=0.014, segs=2, rot_euler=(0.0, -0.22, 0.0),
    )
    for side_sign, fy in [(-1.0, front_y + 0.025), (1.0, back_y - 0.025)]:
        add_beveled_box(bm, (1.345, fy, 1.495), (0.500, 0.042, 0.480), m_glass, bevel=0.014, segs=2)
        # Maçaneta cromada da porta da cabine
        add_beveled_box(bm, (1.160, fy + side_sign * 0.024, 1.030), (0.110, 0.028, 0.026), m_chrome, bevel=0.006, segs=2)
        # Retrovisor retrô cromado compacto (mantendo profundidade total exata em 1.85 m!)
        add_tube_path(
            bm,
            [(1.58, fy + side_sign * 0.005, 1.24), (1.63, fy + side_sign * 0.072, 1.32), (1.61, fy + side_sign * 0.078, 1.41)],
            0.0085, m_chrome, segs=8,
        )
        add_beveled_box(bm, (1.60, fy + side_sign * 0.078, 1.42), (0.040, 0.024, 0.118), m_chrome, bevel=0.007, segs=2)

    # Faróis dianteiros redondos luminosos + grade frontal cromada (+X = +1.81)
    for sy in (body_cy - 0.48, body_cy + 0.48):
        add_beveled_cyl(
            bm, (1.812, sy, 0.720), 0.105, 0.098, 0.056, m_chrome,
            segs=22, bevel=0.010, rot_euler=(0.0, math.pi * 0.5, 0.0),
        )
        add_ellipsoid(bm, (1.835, sy, 0.720), (0.022, 0.082, 0.082), m_head, u_segs=18, v_segs=10)
    # Grade dianteira retrô (4 barras cromadas)
    add_beveled_box(bm, (1.815, body_cy, 0.680), (0.036, 0.680, 0.240), m_steel, bevel=0.010, segs=2)
    for gi in range(4):
        gz = 0.605 + gi * 0.050
        add_beveled_box(bm, (1.832, body_cy, gz), (0.016, 0.620, 0.016), m_chrome, bevel=0.004, segs=1)

    # Lanternas traseiras vermelhas (-X = -1.80) + janela traseira pequena
    for sy in (body_cy - 0.52, body_cy + 0.52):
        add_beveled_box(bm, (-1.806, sy, 0.700), (0.036, 0.120, 0.160), m_chrome, bevel=0.008, segs=2)
        add_beveled_box(bm, (-1.820, sy, 0.700), (0.020, 0.086, 0.124), m_tail, bevel=0.005, segs=1)
    add_beveled_box(bm, (-1.804, body_cy, 1.460), (0.036, 0.680, 0.440), m_glass, bevel=0.014, segs=2)

    # ---- 3) JANELA ABERTA DE ATENDIMENTO + INTERIOR ILUMINADO QUENTE (-Y = +Z UNITY!) ----
    win_cx = -0.370
    win_w = 2.260
    win_z0, win_z1 = 0.980, 1.660
    win_cz = (win_z0 + win_z1) * 0.5
    win_h = win_z1 - win_z0

    # Moldura chanfrada escura ao redor da janela de atendimento
    add_beveled_box(bm, (win_cx, front_y - 0.010, win_z1 + 0.015), (win_w + 0.10, 0.055, 0.044), m_steel, bevel=0.008, segs=2)
    add_beveled_box(bm, (win_cx - win_w * 0.5 - 0.025, front_y - 0.010, win_cz), (0.050, 0.055, win_h + 0.06), m_steel, bevel=0.008, segs=2)
    add_beveled_box(bm, (win_cx + win_w * 0.5 + 0.025, front_y - 0.010, win_cz), (0.050, 0.055, win_h + 0.06), m_steel, bevel=0.008, segs=2)

    # Fundo interno iluminado quente (Mat_AmberGlow) recuado dentro do Food-Truck!
    add_beveled_box(bm, (win_cx, front_y + 0.420, win_cz), (win_w - 0.04, 0.040, win_h - 0.02), m_amber, bevel=0.008, segs=1)
    # Balcão interno + 2 luminárias pendentes de latão + 3 potinhos/frascos em silhueta dentro da janela!
    add_beveled_box(bm, (win_cx, front_y + 0.220, win_z0 + 0.025), (win_w - 0.02, 0.360, 0.050), m_inwall, bevel=0.008, segs=2)
    for lx in (-0.90, -0.37, 0.16):
        add_beveled_cyl(bm, (lx, front_y + 0.22, 1.620), 0.006, 0.006, 0.090, m_steel, segs=8, bevel=0.001)
        add_beveled_cyl(bm, (lx, front_y + 0.22, 1.548), 0.088, 0.028, 0.072, m_brass, segs=18, bevel=0.006)
        add_ellipsoid(bm, (lx, front_y + 0.22, 1.515), (0.036, 0.036, 0.030), m_amber, u_segs=12, v_segs=8)
    # Pequenos props aconchegantes no balcão interno (máquina de café/potes em silhueta)
    add_beveled_box(bm, (-1.15, front_y + 0.24, 1.150), (0.28, 0.24, 0.26), m_chrome, bevel=0.014, segs=2)
    add_beveled_cyl(bm, (0.42, front_y + 0.22, 1.115), 0.058, 0.052, 0.140, m_orange, segs=16, bevel=0.008)
    add_beveled_cyl(bm, (0.56, front_y + 0.24, 1.100), 0.048, 0.044, 0.110, m_brass, segs=16, bevel=0.006)

    # ---- 4) BALCÃO RETRÁTIL DE MADEIRA QUENTE NA FRENTE (-Y = +Z UNITY!) ----
    counter_y = front_y - 0.170  # projeta 0.34 m para fora da carroceria (-0.575 -> -0.915!)
    add_beveled_box(bm, (win_cx, counter_y, 0.948), (win_w + 0.14, 0.340, 0.056), m_wood, bevel=0.012, segs=2)
    # 3 mãos-francesas metálicas sustentando o balcão retrátil
    for sx in (-1.30, -0.37, 0.56):
        add_tube_path(
            bm,
            [(sx, front_y - 0.01, 0.68), (sx, front_y - 0.27, 0.93)],
            0.013, m_steel, segs=10,
        )
        add_beveled_box(bm, (sx, front_y - 0.015, 0.70), (0.042, 0.022, 0.065), m_brass, bevel=0.004, segs=1)
    # 2 potinhos de condimento sobre o balcão retrátil (charme instantâneo!)
    add_beveled_cyl(bm, (-1.22, counter_y - 0.03, 1.022), 0.028, 0.022, 0.095, m_coral, segs=14, bevel=0.005)
    add_beveled_cyl(bm, (-1.14, counter_y - 0.01, 1.018), 0.026, 0.020, 0.088, m_amber, segs=14, bevel=0.005)

    # ---- 5) TOLDO LISTRADO LARANJA/CREME INCLINADO SOBRE O BALCÃO (-Y!) ----
    # 11 faixas alternadas de laranja quente e creme, projetando até Y = -0.945 (total Y = 1.850 m!)
    stripe_count = 11
    awning_w = win_w + 0.28  # 2.54 m
    sw = awning_w / stripe_count
    awning_tilt = 0.44  # inclinado para baixo em direção a -Y!
    # Centro da prancha do toldo em Y = -0.745, Z = 1.755
    for i in range(stripe_count):
        sx = win_cx - awning_w * 0.5 + (i + 0.5) * sw
        smat = m_orange if (i % 2 == 0) else m_cream
        add_beveled_box(
            bm, (sx, front_y - 0.185, 1.768), (sw - 0.004, 0.420, 0.044), smat,
            bevel=0.010, segs=2, rot_euler=(awning_tilt, 0.0, 0.0),
        )
        # Aba frontal pendente (valance) listrada na ponta do toldo (-Y = -0.935)
        add_beveled_box(
            bm, (sx, front_y - 0.358, 1.638), (sw - 0.004, 0.024, 0.105), smat,
            bevel=0.008, segs=2,
        )
    # 2 hastes laterais de apoio do toldo + barra traseira de fixação
    add_beveled_cyl(
        bm, (win_cx, front_y - 0.015, 1.855), 0.018, 0.018, awning_w + 0.04, m_steel,
        segs=14, bevel=0.003, rot_euler=(0.0, math.pi * 0.5, 0.0),
    )
    for sx in (win_cx - awning_w * 0.5 + 0.04, win_cx + awning_w * 0.5 - 0.04):
        add_tube_path(bm, [(sx, front_y - 0.01, 1.68), (sx, front_y - 0.34, 1.68)], 0.011, m_brass, segs=10)

    # ---- 6) LETREIRO LUMINOSO RETRÔ NO TETO (TOPO EXATO EM Z = 2.350 m!) ----
    # 2 suportes metálicos no teto
    for sx in (-1.02, 0.28):
        add_beveled_box(bm, (sx, body_cy - 0.30, 2.045), (0.065, 0.070, 0.100), m_steel, bevel=0.008, segs=2)
    # Caixa arredondada retrô do letreiro (Z = 2.085..2.325)
    add_beveled_box(bm, (win_cx, body_cy - 0.30, 2.205), (1.760, 0.145, 0.240), m_steel, bevel=0.028, segs=3)
    # Moldura de latão + painel luminoso quente frente e verso (sem texto!)
    add_beveled_box(bm, (win_cx, body_cy - 0.30, 2.205), (1.680, 0.156, 0.184), m_brass, bevel=0.016, segs=2)
    add_beveled_box(bm, (win_cx, body_cy - 0.30, 2.205), (1.600, 0.164, 0.142), m_amber, bevel=0.010, segs=2)
    # 2 faixas geométricas decorativas em neon coral retrô no painel frontal (-Y)
    add_beveled_box(bm, (win_cx, body_cy - 0.384, 2.248), (1.360, 0.012, 0.018), m_coral, bevel=0.004, segs=1)
    add_beveled_box(bm, (win_cx, body_cy - 0.384, 2.162), (1.360, 0.012, 0.018), m_coral, bevel=0.004, segs=1)
    # Ícone geométrico central (losango/estrela retrô sem texto)
    add_beveled_box(
        bm, (win_cx, body_cy - 0.386, 2.205), (0.068, 0.014, 0.068), m_coral,
        bevel=0.005, segs=1, rot_euler=(0.0, math.pi * 0.25, 0.0),
    )
    # 7 lâmpadinhas bulbo retrô ao longo do topo do letreiro (cravando topo em Z = 2.350 m!)
    for bi in range(-3, 4):
        bx = win_cx + bi * 0.240
        add_beveled_cyl(bm, (bx, body_cy - 0.30, 2.326), 0.016, 0.016, 0.014, m_brass, segs=10, bevel=0.002)
        add_ellipsoid(bm, (bx, body_cy - 0.30, 2.338), (0.016, 0.016, 0.012), m_head, u_segs=10, v_segs=8)

    # Pequena chaminé/exaustor da cozinha no teto traseiro (-X = -1.42)
    add_beveled_cyl(bm, (-1.42, body_cy + 0.18, 2.090), 0.095, 0.090, 0.190, m_steel, segs=18, bevel=0.008)
    add_beveled_cyl(bm, (-1.42, body_cy + 0.18, 2.215), 0.145, 0.045, 0.068, m_steel, segs=18, bevel=0.008)

    obj = finalize_mesh_object("FoodTruck_LoFi", bm, pal, smooth_angle_deg=42.0)
    snap_min_z_to_zero([obj])
    return [obj]


# =============================================================================
# CENA LIMPA, MEDIÇÃO, EXPORTAÇÃO FBX E VALIDAÇÃO ROUND-TRIP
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
# ESTÚDIO DE PRÉVIA LO-FI (EEVEE NEXT — MESMA LUZ E MOOD DA LEVA 1)
# =============================================================================
def setup_lofi_studio(scene, width=640, height=540, add_grid_floor=True, floor_size=6.0, light_scale=1.0):
    scene.render.engine = "BLENDER_EEVEE_NEXT"
    scene.eevee.taa_render_samples = 28
    scene.render.resolution_x = width
    scene.render.resolution_y = height
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"

    scene.view_settings.view_transform = (
        "AgX"
        if "AgX" in [i.identifier for i in scene.view_settings.bl_rna.properties["view_transform"].enum_items]
        else "Filmic"
    )
    scene.view_settings.exposure = 0.20

    world = bpy.data.worlds.new("LoFiPreviewWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = hex_lin("#1C1A26")
    bg.inputs["Strength"].default_value = 0.55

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
        checker.inputs["Scale"].default_value = 2.0
        checker.inputs["Color1"].default_value = hex_lin("#242130")
        checker.inputs["Color2"].default_value = hex_lin("#2D293B")
        nt.links.new(tex_coord.outputs["Object"], checker.inputs["Vector"])
        nt.links.new(checker.outputs["Color"], bsdf.inputs["Base Color"])
        floor.data.materials.append(fmat)

    # 1) Key Light Quente Dourada
    key_data = bpy.data.lights.new("KeyWarm", type="AREA")
    key_data.energy = 260.0 * (light_scale ** 2)
    key_data.color = (1.0, 0.82, 0.58)
    key_data.size = 2.4 * light_scale
    key_obj = bpy.data.objects.new("KeyWarm", key_data)
    key_obj.location = Vector((2.6, -3.2, 3.0)) * light_scale
    key_obj.rotation_euler = (Vector((0, 0, 0.6)) - key_obj.location).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(key_obj)

    # 2) Fill Light Azul-Noturno Suave
    fill_data = bpy.data.lights.new("FillCool", type="AREA")
    fill_data.energy = 85.0 * (light_scale ** 2)
    fill_data.color = (0.58, 0.68, 1.0)
    fill_data.size = 3.0 * light_scale
    fill_obj = bpy.data.objects.new("FillCool", fill_data)
    fill_obj.location = Vector((-3.0, -2.2, 2.0)) * light_scale
    fill_obj.rotation_euler = (Vector((0, 0, 0.5)) - fill_obj.location).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(fill_obj)

    # 3) Rim Light Roxo-Violeta Lo-Fi
    rim_data = bpy.data.lights.new("RimPurple", type="AREA")
    rim_data.energy = 240.0 * (light_scale ** 2)
    rim_data.color = (0.78, 0.38, 1.0)
    rim_data.size = 2.2 * light_scale
    rim_obj = bpy.data.objects.new("RimPurple", rim_data)
    rim_obj.location = Vector((-1.6, 3.2, 2.6)) * light_scale
    rim_obj.rotation_euler = (Vector((0, 0, 0.7)) - rim_obj.location).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(rim_obj)

    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.lens = 52.0
    cam_obj = bpy.data.objects.new("PreviewCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj
    return cam_obj


def aim_camera_at_bbox(cam_obj, min_co, max_co, azim_deg=-34.0, elev_deg=24.0, fill_ratio=1.28):
    center = (Vector(min_co) + Vector(max_co)) * 0.5
    size = Vector(max_co) - Vector(min_co)
    radius = max(size.length * 0.5, 0.25)

    fov_rad = cam_obj.data.angle
    dist = (radius / math.sin(fov_rad * 0.5)) * fill_ratio

    az = math.radians(azim_deg)
    el = math.radians(elev_deg)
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
# PIPELINE PRINCIPAL DA 2ª LEVA
# =============================================================================
ASSETS_DEF = [
    ("Cama_LoFi",         build_cama_lofi,          None),
    ("Geladeira_LoFi",    build_geladeira_lofi,     None),
    ("Sofa_LoFi",         build_sofa_lofi,          None),
    ("TvRetro_LoFi",      build_tv_retro_lofi,      ["TvRetro_Body", "TvScreenFace"]),
    ("FiltroCarvao_LoFi", build_filtro_carvao_lofi, None),
    ("RadioLoFi_LoFi",    build_radio_lofi,         None),
    ("FoodTruck_LoFi",    build_foodtruck_lofi,     None),
]


def main():
    report = {}
    tiles_by_name = {}
    extra_tiles = {}
    tmp_render = os.path.join(OUT_PREVIEWS_DIR, "_tmp_leva2_tile.png")

    for asset_name, builder_fn, expected_parts in ASSETS_DEF:
        clear_scene()
        objs = builder_fn()
        stats = measure_objects(objs)

        fbx_path = os.path.join(OUT_MODELS_DIR, asset_name + ".fbx")
        export_fbx(objs, fbx_path)

        # Render prévia individual em 3/4 isométrico Lo-Fi
        is_truck = asset_name == "FoodTruck_LoFi"
        cam = setup_lofi_studio(
            bpy.context.scene,
            width=640,
            height=540,
            add_grid_floor=True,
            floor_size=10.0 if is_truck else 5.0,
            light_scale=1.65 if is_truck else 1.0,
        )
        az = -32.0 if asset_name != "Cama_LoFi" else 34.0
        el = 23.0
        aim_camera_at_bbox(cam, stats["min_blender"], stats["max_blender"], azim_deg=az, elev_deg=el, fill_ratio=1.22)
        tiles_by_name[asset_name] = render_to_rgba_array(bpy.context.scene, tmp_render)

        # Vistas extras estratégicas para inspeção rigorosa!
        if asset_name == "TvRetro_LoFi":
            # Close frontal destacando TvScreenFace + botões + grade + nicho com fitas/livros
            aim_camera_at_bbox(cam, stats["min_blender"], stats["max_blender"], azim_deg=-12.0, elev_deg=12.0, fill_ratio=1.16)
            extra_tiles["TvRetro_Frente"] = render_to_rgba_array(bpy.context.scene, tmp_render)
        elif asset_name == "Geladeira_LoFi":
            # Vista frontal destacando portas, puxadores cromados e 2 post-its
            aim_camera_at_bbox(cam, stats["min_blender"], stats["max_blender"], azim_deg=16.0, elev_deg=14.0, fill_ratio=1.18)
            extra_tiles["Geladeira_Frente"] = render_to_rgba_array(bpy.context.scene, tmp_render)
        elif asset_name == "FoodTruck_LoFi":
            # 4 vistas completas do Food-Truck (3/4 frente-balcão, frente direta balcão, 3/4 cabine-costas, topo isométrico)
            truck_tiles = []
            for t_az, t_el, t_fill in [(-28.0, 20.0, 1.18), (0.0, 10.0, 1.14), (146.0, 22.0, 1.18), (-36.0, 44.0, 1.16)]:
                aim_camera_at_bbox(cam, stats["min_blender"], stats["max_blender"], azim_deg=t_az, elev_deg=t_el, fill_ratio=t_fill)
                truck_tiles.append(render_to_rgba_array(bpy.context.scene, tmp_render))
            save_grid_image(truck_tiles, cols=2, rows=2, out_path=os.path.join(OUT_PREVIEWS_DIR, "Leva2_03_FoodTruck_Vistas.png"))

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

    # 1) Grade 1 a 4 (Cama, Geladeira, Sofá, TV Retrô)
    save_grid_image(
        [
            tiles_by_name["Cama_LoFi"],
            tiles_by_name["Geladeira_LoFi"],
            tiles_by_name["Sofa_LoFi"],
            tiles_by_name["TvRetro_LoFi"],
        ],
        cols=2,
        rows=2,
        out_path=os.path.join(OUT_PREVIEWS_DIR, "Leva2_01_Grade_Moveis_1_a_4.png"),
    )

    # 2) Grade 5 a 6 + Closes da TV (TvScreenFace) e Geladeira
    save_grid_image(
        [
            tiles_by_name["FiltroCarvao_LoFi"],
            tiles_by_name["RadioLoFi_LoFi"],
            extra_tiles["TvRetro_Frente"],
            extra_tiles["Geladeira_Frente"],
        ],
        cols=2,
        rows=2,
        out_path=os.path.join(OUT_PREVIEWS_DIR, "Leva2_02_Grade_Moveis_5_a_6_e_Closes.png"),
    )

    # 3) Diorama de Conjunto + Prova de Escala da 2ª Leva (incluindo AvatarAlquimista_LoFi da 1ª Leva como régua!)
    clear_scene()
    diorama_placements = [
        ("Cama_LoFi",         (-2.1,  1.2, 0.0), 0.0),
        ("Sofa_LoFi",         ( 0.2,  1.2, 0.0), 0.0),
        ("Geladeira_LoFi",    ( 2.0,  1.2, 0.0), 0.0),
        ("FiltroCarvao_LoFi", (-2.2, -0.8, 0.0), 0.0),
        ("TvRetro_LoFi",      ( 0.2, -0.8, 0.0), 0.0),
        ("RadioLoFi_LoFi",    ( 1.9, -0.8, 0.0), 0.0),
    ]
    avatar_fbx = os.path.join(OUT_MODELS_DIR, "AvatarAlquimista_LoFi.fbx")
    if os.path.exists(avatar_fbx):
        diorama_placements.append(("AvatarAlquimista_LoFi", (-0.9, -1.25, 0.0), 0.0))

    for name, pos, rot_z in diorama_placements:
        fbx_path = os.path.join(OUT_MODELS_DIR, name + ".fbx")
        before = set(bpy.context.scene.objects)
        bpy.ops.import_scene.fbx(filepath=fbx_path)
        new_objs = [o for o in bpy.context.scene.objects if o not in before]
        for o in new_objs:
            if o.parent is None:
                o.location += Vector(pos)
                if abs(rot_z) > 1e-4:
                    o.rotation_euler.z += rot_z

    cam = setup_lofi_studio(bpy.context.scene, width=1600, height=900, add_grid_floor=True, floor_size=12.0, light_scale=1.8)
    cam.data.lens = 45.0
    aim_camera_at_bbox(cam, (-3.2, -1.7, 0.0), (2.7, 1.8, 1.50), azim_deg=-24.0, elev_deg=25.0, fill_ratio=1.10)
    bpy.context.scene.render.filepath = os.path.join(OUT_PREVIEWS_DIR, "Leva2_04_Diorama_Conjunto_Escala.png")
    bpy.ops.render.render(write_still=True)

    if os.path.exists(tmp_render):
        os.remove(tmp_render)

    report_path = os.path.join(OUT_PREVIEWS_DIR, "relatorio_geracao_leva2.json")
    with open(report_path, "w", encoding="utf-8") as f:
        json.dump(report, f, indent=2, ensure_ascii=False)
    print(f"\n[CONCLUIDO] Relatorio Leva 2 salvo em: {report_path}")


if __name__ == "__main__":
    main()
