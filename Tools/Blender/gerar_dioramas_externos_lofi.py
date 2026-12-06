# -*- coding: utf-8 -*-
"""
Gerador dos 5 Dioramas Completos das Telas Externas — Stylized Lo-Fi Diorama (Mid-Poly Chanfrado)
Projeto: Alquimista Urbano Lo-Fi (JogoIncremental)
Engine destino: Unity 6000.4 URP (Assets/_Game/Resources/Art/Models/*.fbx)

Os 5 Dioramas (.fbx), todos com pivô no chão (MinY = 0.000 m na Unity / MinZ = 0.000 m no Blender),
centro horizontal em (0, 0) para encaixar em (3.0, 0, 3.0) local da Unity, parede de fundo em +Z Unity
e frente -Z Unity 100% aberta para a câmera isométrica (que olha de (-X, +Y, -Z) para (+X, 0, +Z)):

  1. BecoChuvoso_Diorama.fbx      (7.0 x 6.4 x 3.2 m)
  2. PracaNoturna_Diorama.fbx     (7.6 x 6.8 x 3.0 m) — fundo central livre p/ FoodTruck_LoFi.fbx
  3. Conveniencia24h_Diorama.fbx  (6.8 x 6.2 x 3.1 m) — espaço livre p/ atendente em (-1.0, 0, +0.55)
  4. LojaMoveis_Diorama.fbx       (7.0 x 6.2 x 3.1 m) — espaço livre p/ lojista em (-0.8, 0, +0.50)
  5. PontoUnderground_Diorama.fbx (7.0 x 6.2 x 3.1 m) — espaço livre p/ contato em (0.0, 0, +0.80)

Mapeamento exato Blender <-> Unity validado na Leva 1 e 2 com:
  export_scene.fbx(axis_forward='-Z', axis_up='Y', use_mesh_modifiers=True,
                   apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True)
  -> Unity_X = -Blender_X
  -> Unity_Y = +Blender_Z
  -> Unity_Z = -Blender_Y
Portanto todo o posicionamento neste script é escrito em coordenadas Unity locais (ux, uy, uz)
e convertido via u2b(ux, uy, uz) = (-ux, -uz, +uy), com yaw horizontal rot_z_blender = -yaw_unity.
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
# CONVERSÃO EXATA DE COORDENADAS UNITY LOCAL -> BLENDER
# =============================================================================
def u2b(ux, uy, uz):
    """Converte ponto Unity local (X dir, Y alt, Z fundo) -> Blender (X, Y, Z)."""
    return Vector((-ux, -uz, uy))


def u2b_size(sx, sy, sz):
    """Converte dimensões Unity (larg X, alt Y, prof Z) -> Blender (sx, sy, sz)."""
    return (sx, sz, sy)


def u_yaw_to_b_euler(yaw_deg=0.0, pitch_x_deg=0.0, roll_z_deg=0.0):
    """Converte rotação Unity (principalmente yaw horário em Y) para Euler XYZ Blender."""
    return (math.radians(-pitch_x_deg), math.radians(-roll_z_deg), math.radians(-yaw_deg))


# =============================================================================
# PALETA DE MATERIAIS STYLIZED LO-FI (PRINCIPLED BSDF — COESA COM LEVAS 1 E 2)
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
    # Madeiras Lo-Fi (mesma família da Leva 1 & 2)
    "Mat_WarmWood":          dict(color="#8A5634", rough=0.52, metal=0.00),
    "Mat_DarkWood":          dict(color="#4F301D", rough=0.58, metal=0.00),
    "Mat_LightWood":         dict(color="#C6915E", rough=0.46, metal=0.00),
    "Mat_PlankWarmA":        dict(color="#BA8454", rough=0.48, metal=0.00),
    "Mat_PlankWarmB":        dict(color="#A56E42", rough=0.52, metal=0.00),
    "Mat_RadioWalnut":       dict(color="#6D3A24", rough=0.44, metal=0.00),

    # Metais
    "Mat_Brass":             dict(color="#D9A74A", rough=0.28, metal=0.88),
    "Mat_Copper":            dict(color="#D67647", rough=0.26, metal=0.90),
    "Mat_DarkSteel":         dict(color="#2A2F3A", rough=0.40, metal=0.76),
    "Mat_ArmorSteel":        dict(color="#3A424E", rough=0.38, metal=0.82),
    "Mat_BrushedSteel":      dict(color="#9DA6B2", rough=0.30, metal=0.86),
    "Mat_Chrome":            dict(color="#D5DCE4", rough=0.16, metal=0.94),
    "Mat_CastIron":          dict(color="#1E222A", rough=0.48, metal=0.72),

    # Asfalto, Pedras, Tijolos e Concreto
    "Mat_WetAsphalt":        dict(color="#191C24", rough=0.24, metal=0.08, coat=0.72),
    "Mat_PuddleMirror":      dict(color="#111622", rough=0.05, metal=0.22, coat=1.00),
    "Mat_CurbStone":         dict(color="#464A56", rough=0.68, metal=0.00),
    "Mat_SidewalkDark":      dict(color="#343844", rough=0.56, metal=0.02),
    "Mat_AlleyBrick":        dict(color="#4A2E2B", rough=0.74, metal=0.00),
    "Mat_AlleyBrickDark":    dict(color="#372221", rough=0.78, metal=0.00),
    "Mat_AlleyBrickAccent":  dict(color="#5E3934", rough=0.72, metal=0.00),
    "Mat_PlazaCobbleA":      dict(color="#282B36", rough=0.54, metal=0.02),
    "Mat_PlazaCobbleB":      dict(color="#323644", rough=0.50, metal=0.02),
    "Mat_PlanterStone":      dict(color="#525563", rough=0.68, metal=0.00),
    "Mat_SoilDark":          dict(color="#2B211A", rough=0.90, metal=0.00),
    "Mat_LightBrick":        dict(color="#C9A88E", rough=0.70, metal=0.00),
    "Mat_LightBrickAccent":  dict(color="#B68F74", rough=0.72, metal=0.00),
    "Mat_PolishedConcrete":  dict(color="#2B2F37", rough=0.26, metal=0.06, coat=0.52),
    "Mat_PolishedConcreteB": dict(color="#242830", rough=0.30, metal=0.06, coat=0.46),
    "Mat_DarkConcrete":      dict(color="#23262E", rough=0.72, metal=0.04),
    "Mat_DarkConcreteTrim":  dict(color="#323742", rough=0.64, metal=0.08),

    # Pisos e Paredes de Loja
    "Mat_MartTileA":         dict(color="#474E5A", rough=0.34, metal=0.02, coat=0.35),
    "Mat_MartTileB":         dict(color="#252A34", rough=0.36, metal=0.02, coat=0.35),
    "Mat_MartWall":          dict(color="#29363B", rough=0.64, metal=0.00),
    "Mat_MartWallStripe":    dict(color="#4A7A72", rough=0.52, metal=0.00),
    "Mat_MartCounter":       dict(color="#383E4A", rough=0.42, metal=0.10),
    "Mat_CreamCeramic":      dict(color="#E6DAC5", rough=0.36, metal=0.00),

    # Props, Vegetação, Embalagens e Tecidos
    "Mat_DumpsterGreen":     dict(color="#254C3B", rough=0.52, metal=0.24),
    "Mat_TrashBag":          dict(color="#1B1F26", rough=0.36, metal=0.04, coat=0.42),
    "Mat_FoliageDeep":       dict(color="#28593E", rough=0.74, metal=0.00),
    "Mat_FoliageMint":       dict(color="#3F7E55", rough=0.68, metal=0.00),
    "Mat_FlowerCoral":       dict(color="#E26F56", rough=0.62, metal=0.00),
    "Mat_FlowerAmber":       dict(color="#ECA83E", rough=0.62, metal=0.00),
    "Mat_MatRubber":         dict(color="#1E2128", rough=0.84, metal=0.00),
    "Mat_KraftCardboard":    dict(color="#B38354", rough=0.80, metal=0.00),
    "Mat_TapeCream":         dict(color="#E4D2B4", rough=0.62, metal=0.00),
    "Mat_ToolRed":           dict(color="#C8463C", rough=0.42, metal=0.12),
    "Mat_RugTeal":           dict(color="#2F6674", rough=0.86, metal=0.00),
    "Mat_RugTerracotta":     dict(color="#BE5B40", rough=0.86, metal=0.00),
    "Mat_SnackCoral":        dict(color="#E86A4A", rough=0.48, metal=0.00),
    "Mat_SnackMustard":      dict(color="#E6AF3C", rough=0.48, metal=0.00),
    "Mat_SnackMint":         dict(color="#54B596", rough=0.48, metal=0.00),
    "Mat_SnackBlue":         dict(color="#4C85C9", rough=0.48, metal=0.00),
    "Mat_SnackCream":        dict(color="#EFE5D1", rough=0.52, metal=0.00),
    "Mat_GlassDark":         dict(color="#1E2F42", rough=0.10, metal=0.14, coat=0.95),
    "Mat_CrateDark":         dict(color="#313936", rough=0.56, metal=0.18),

    # Emissivos Lo-Fi
    "Mat_NeonViolet":        dict(color="#C25CFF", rough=0.18, metal=0.00, emit="#A838FF", emit_str=4.4),
    "Mat_SodiumGlow":        dict(color="#FFC45E", rough=0.16, metal=0.00, emit="#FF9B26", emit_str=4.6),
    "Mat_AmberGlow":         dict(color="#FFB44A", rough=0.18, metal=0.00, emit="#FF9624", emit_str=3.8),
    "Mat_StringLightGlow":   dict(color="#FFE09A", rough=0.16, metal=0.00, emit="#FFB84A", emit_str=4.8),
    "Mat_CoolerCyan":        dict(color="#7AE8FF", rough=0.16, metal=0.00, emit="#44D2FF", emit_str=3.2),
    "Mat_NeonEmerald":       dict(color="#44F298", rough=0.18, metal=0.00, emit="#22E078", emit_str=4.4),
    "Mat_WindowWarmGlow":    dict(color="#FFD48A", rough=0.22, metal=0.00, emit="#FFAD42", emit_str=2.6),
    "Mat_LedRed":            dict(color="#F24444", rough=0.18, metal=0.00, emit="#E02424", emit_str=3.4),

    # 3 Cepas Underground (Verde-Esmeralda, Roxo-Névoa, Âmbar-Dourado)
    "Mat_StrainEmerald":     dict(color="#42F58D", rough=0.16, metal=0.00, emit="#22E672", emit_str=4.5),
    "Mat_StrainPurple":      dict(color="#C96EFF", rough=0.16, metal=0.00, emit="#A842FF", emit_str=4.5),
    "Mat_StrainAmber":       dict(color="#FFC84A", rough=0.16, metal=0.00, emit="#FFA21E", emit_str=4.5),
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
# HELPERS DE MODELAGEM MID-POLY CHANFRADA EM COORDENADAS UNITY LOCAIS
# =============================================================================
def _apply_transform_and_mat(bm, geom_verts, mat_idx, center_b=(0, 0, 0), rot_euler_b=None):
    valid_verts = [v for v in geom_verts if v.is_valid]
    mat = Matrix.Translation(Vector(center_b))
    if rot_euler_b is not None:
        mat = mat @ Euler(rot_euler_b, "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=mat, verts=valid_verts)
    vert_set = set(valid_verts)
    for f in bm.faces:
        if all(v in vert_set for v in f.verts):
            f.material_index = mat_idx


def add_box_u(bm, center_u, size_u, mat_idx, bevel=0.012, segs=2, yaw_deg=0.0, pitch_x_deg=0.0, roll_z_deg=0.0):
    """Cria caixa chanfrada diretamente em coordenadas Unity (cx, cy, cz) e (sx, sy, sz)."""
    sx, sy, sz = u2b_size(*size_u)
    res = bmesh.ops.create_cube(bm, size=1.0)
    verts = res["verts"]
    bmesh.ops.transform(bm, matrix=Matrix.Diagonal((sx, sy, sz, 1.0)), verts=verts)

    max_b = min(sx, sy, sz) * 0.42
    b_amt = min(bevel, max_b)
    if b_amt > 0.0005:
        vert_set = set(verts)
        edges = [e for e in bm.edges if e.verts[0] in vert_set and e.verts[1] in vert_set]
        bev = bmesh.ops.bevel(
            bm, geom=edges, offset=b_amt, offset_type="OFFSET",
            segments=segs, profile=0.5, affect="EDGES", clamp_overlap=True,
        )
        verts = list(set(verts) | set(bev["verts"]))

    verts = [v for v in verts if v.is_valid]
    rot_b = u_yaw_to_b_euler(yaw_deg, pitch_x_deg, roll_z_deg) if (yaw_deg or pitch_x_deg or roll_z_deg) else None
    _apply_transform_and_mat(bm, verts, mat_idx, center_b=u2b(*center_u), rot_euler_b=rot_b)
    return verts


def add_cyl_u(bm, center_u, r_bot, r_top, height, mat_idx, segs=18, bevel=0.006, bev_segs=2,
              yaw_deg=0.0, pitch_x_deg=0.0, roll_z_deg=0.0):
    """Cria cilindro chanfrado vertical (eixo Y Unity = eixo Z Blender) em coordenadas Unity."""
    res = bmesh.ops.create_cone(
        bm, cap_ends=True, cap_tris=False, segments=segs,
        radius1=r_bot, radius2=r_top, depth=height,
    )
    verts = res["verts"]
    max_b = min(r_bot, r_top, height * 0.42) * 0.42
    b_amt = min(bevel, max_b)
    if b_amt > 0.0005:
        vert_set = set(verts)
        cap_edges = [
            e for e in bm.edges
            if e.verts[0] in vert_set and e.verts[1] in vert_set
            and abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-4
        ]
        if cap_edges:
            bev = bmesh.ops.bevel(
                bm, geom=cap_edges, offset=b_amt, offset_type="OFFSET",
                segments=bev_segs, profile=0.5, affect="EDGES", clamp_overlap=True,
            )
            verts = list(set(verts) | set(bev["verts"]))

    verts = [v for v in verts if v.is_valid]
    rot_b = u_yaw_to_b_euler(yaw_deg, pitch_x_deg, roll_z_deg) if (yaw_deg or pitch_x_deg or roll_z_deg) else None
    _apply_transform_and_mat(bm, verts, mat_idx, center_b=u2b(*center_u), rot_euler_b=rot_b)
    return verts


def add_ellipsoid_u(bm, center_u, radii_u, mat_idx, u_segs=14, v_segs=10, yaw_deg=0.0, pitch_x_deg=0.0, roll_z_deg=0.0):
    """Cria elipsoide em coordenadas Unity (rx, ry_alt, rz)."""
    res = bmesh.ops.create_uvsphere(bm, u_segments=u_segs, v_segments=v_segs, radius=1.0)
    verts = res["verts"]
    rx, ry, rz = u2b_size(*radii_u)
    bmesh.ops.transform(bm, matrix=Matrix.Diagonal((rx, ry, rz, 1.0)), verts=verts)
    rot_b = u_yaw_to_b_euler(yaw_deg, pitch_x_deg, roll_z_deg) if (yaw_deg or pitch_x_deg or roll_z_deg) else None
    _apply_transform_and_mat(bm, verts, mat_idx, center_b=u2b(*center_u), rot_euler_b=rot_b)
    return verts


def add_tube_u(bm, points_u, radius, mat_idx, segs=10, cap_ends=True):
    """Cria tubo contínuo passando por pontos Unity [(ux, uy, uz), ...]."""
    pts = [u2b(*p) for p in points_u]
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
        ring = []
        for s in range(segs):
            ang = (2.0 * math.pi * s) / segs
            offset = (math.cos(ang) * normal + math.sin(ang) * binormal) * radius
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


def finalize_mesh_object(name, bm, palette, location=(0, 0, 0), smooth_angle_deg=38.0, weighted_normal=True):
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
    """Garante MinZ == 0.0000 exato no Blender (= MinY == 0.0000 na Unity)."""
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
            for v in obj.data.vertices:
                v.co.z -= min_z
            obj.data.update()


def add_organic_puddle_u(bm, cx, base_y, cz, rx, rz, height, mat_idx, segs=28, seed=0.0):
    """Cria poça orgânica contínua sem sobreposição de discos (zero z-fighting!)."""
    bot_verts = []
    top_verts = []
    for i in range(segs):
        ang = (2.0 * math.pi * i) / segs
        wobble = 1.0 + 0.18 * math.sin(2.0 * ang + seed) + 0.11 * math.cos(3.0 * ang - seed * 1.3) + 0.06 * math.sin(5.0 * ang + seed * 0.7)
        px = cx + math.cos(ang) * rx * wobble
        pz = cz + math.sin(ang) * rz * wobble
        bot_verts.append(bm.verts.new(u2b(px, base_y, pz)))
        top_verts.append(bm.verts.new(u2b(px, base_y + height, pz)))

    # Faces laterais + topo (usando fã com centro para garantir convexidade limpa no shading!)
    top_center = bm.verts.new(u2b(cx, base_y + height, cz))
    bot_center = bm.verts.new(u2b(cx, base_y, cz))
    for i in range(segs):
        inext = (i + 1) % segs
        for verts_face in (
            (bot_verts[i], bot_verts[inext], top_verts[inext], top_verts[i]),
            (top_center, top_verts[i], top_verts[inext]),
            (bot_center, bot_verts[inext], bot_verts[i]),
        ):
            try:
                f = bm.faces.new(verts_face)
                f.material_index = mat_idx
            except ValueError:
                pass
    return bot_verts + top_verts + [top_center, bot_center]


def add_cash_register_u(bm, cx, base_y, cz, yaw_deg, m_body, m_steel, m_cream, m_glow):
    """Caixa registradora retrô estilizada sobre balcão em coordenadas Unity."""
    # Gaveta inferior metálica
    add_box_u(bm, (cx, base_y + 0.045, cz), (0.38, 0.09, 0.34), m_steel, bevel=0.008, segs=2, yaw_deg=yaw_deg)
    # Puxador da gaveta voltado para o operador (+Z relativo)
    dy = 0.172
    rad = math.radians(yaw_deg)
    add_box_u(bm, (cx + math.sin(rad) * dy, base_y + 0.045, cz + math.cos(rad) * dy),
              (0.14, 0.02, 0.02), m_cream, bevel=0.004, segs=1, yaw_deg=yaw_deg)
    # Corpo principal inclinado retrô
    add_box_u(bm, (cx, base_y + 0.16, cz), (0.34, 0.16, 0.28), m_body, bevel=0.016, segs=2, yaw_deg=yaw_deg)
    # Teclado inclinado para o atendente
    add_box_u(bm, (cx + math.sin(rad) * 0.04, base_y + 0.22, cz + math.cos(rad) * 0.04),
              (0.28, 0.05, 0.16), m_cream, bevel=0.008, segs=2, yaw_deg=yaw_deg)
    # Torrezinha do visor digital
    add_box_u(bm, (cx - math.sin(rad) * 0.07, base_y + 0.285, cz - math.cos(rad) * 0.07),
              (0.22, 0.11, 0.08), m_steel, bevel=0.010, segs=2, yaw_deg=yaw_deg)
    add_box_u(bm, (cx - math.sin(rad) * 0.07, base_y + 0.295, cz - math.cos(rad) * 0.07),
              (0.17, 0.055, 0.088), m_glow, bevel=0.004, segs=1, yaw_deg=yaw_deg)


# =============================================================================
# 1. BECO CHUVOSO — BecoChuvoso_Diorama.fbx (7.0 x 6.4 x 3.2 m)
#    Piso asfalto molhado + calçada + meio-fio + 2 poças espelhadas
#    Muro tijolinhos +Z (porta serviço, janela quente, canos, AC, neon violeta)
#    Caçamba verde-escuro à esquerda (-X), poste curvo sódio à direita (+X)
#    Centro LIVRE em (+0.4, 0, +0.8) para o cliente esperando!
# =============================================================================
def build_beco_chuvoso():
    bm = bmesh.new()
    pal = MatPaletteHelper()

    m_asphalt = pal.idx("Mat_WetAsphalt")
    m_puddle = pal.idx("Mat_PuddleMirror")
    m_curb = pal.idx("Mat_CurbStone")
    m_sidewalk = pal.idx("Mat_SidewalkDark")
    m_brick = pal.idx("Mat_AlleyBrick")
    m_brick_d = pal.idx("Mat_AlleyBrickDark")
    m_brick_a = pal.idx("Mat_AlleyBrickAccent")
    m_steel = pal.idx("Mat_DarkSteel")
    m_brushed = pal.idx("Mat_BrushedSteel")
    m_brass = pal.idx("Mat_Brass")
    m_copper = pal.idx("Mat_Copper")
    m_dump = pal.idx("Mat_DumpsterGreen")
    m_trash = pal.idx("Mat_TrashBag")
    m_wood = pal.idx("Mat_WarmWood")
    m_dwood = pal.idx("Mat_DarkWood")
    m_rubber = pal.idx("Mat_MatRubber")
    m_neon_v = pal.idx("Mat_NeonViolet")
    m_sodium = pal.idx("Mat_SodiumGlow")
    m_win_glow = pal.idx("Mat_WindowWarmGlow")
    m_amber = pal.idx("Mat_AmberGlow")
    m_red = pal.idx("Mat_ToolRed")

    # 1) Base de asfalto molhado escuro (7.0 x 6.4 m, Y = 0.000..0.022 m)
    add_box_u(bm, (0.0, 0.011, 0.0), (7.00, 0.022, 6.40), m_asphalt, bevel=0.008, segs=2)

    # Faixa sutil de bueiro/tampa de ferro na frente-esquerda + junta do asfalto
    add_cyl_u(bm, (-0.85, 0.023, -1.95), 0.34, 0.34, 0.008, m_steel, segs=20, bevel=0.003)
    add_cyl_u(bm, (-0.85, 0.027, -1.95), 0.28, 0.28, 0.006, m_brushed, segs=16, bevel=0.002)

    # 2 Poças espelhadas escuras orgânicas contínuas sobre o asfalto (zero z-fighting!)
    add_organic_puddle_u(bm, -1.08, 0.0225, -0.92, rx=0.92, rz=0.58, height=0.004, mat_idx=m_puddle, segs=28, seed=0.6)
    add_organic_puddle_u(bm,  1.62, 0.0225, -0.72, rx=0.84, rz=0.56, height=0.004, mat_idx=m_puddle, segs=28, seed=2.4)

    # 2) Calçada elevada chanfrada ao fundo (Z = +1.72..+3.20) + meio-fio segmentado
    # Mantém Z = +0.80 (onde fica o cliente em +0.4, 0, +0.8) 100% no asfalto livre!
    add_box_u(bm, (0.0, 0.062, 2.48), (7.00, 0.088, 1.44), m_sidewalk, bevel=0.012, segs=2)
    for i in range(10):
        kx = -3.15 + i * 0.70
        add_box_u(bm, (kx, 0.068, 1.72), (0.682, 0.100, 0.145), m_curb, bevel=0.016, segs=2)
    # Ranhuras sutis de blocos de calçada
    for i in range(7):
        sx = -3.0 + i * 1.0
        add_box_u(bm, (sx, 0.108, 2.38), (0.96, 0.008, 1.08), m_sidewalk, bevel=0.004, segs=1)

    # 3) Muro de tijolinhos escuros ao fundo (+Z = +2.92..+3.20, altura = 3.12 m)
    add_box_u(bm, (0.0, 1.56, 3.06), (7.00, 3.12, 0.28), m_brick, bevel=0.020, segs=2)
    # Rodapé de concreto escuro + rufo/pingadeira de pedra no topo
    add_box_u(bm, (0.0, 0.26, 2.91), (7.00, 0.34, 0.05), m_brick_d, bevel=0.010, segs=2)
    add_box_u(bm, (0.0, 3.14, 3.04), (7.00, 0.11, 0.34), m_curb, bevel=0.018, segs=2)
    # Pilastras estruturais nas pontas do muro
    for px in (-3.36, 3.36):
        add_box_u(bm, (px, 1.56, 2.95), (0.28, 3.10, 0.34), m_brick_d, bevel=0.018, segs=2)

    # Tijolinhos chanfrados em relevo (charme artesanal Lo-Fi!)
    brick_spots = [
        (-2.85, 0.88), (-2.60, 0.88), (-2.72, 1.02),
        (-2.82, 1.78), (-2.56, 1.78), (-2.68, 1.92),
        (-0.35, 0.72), (-0.10, 0.72), (-0.22, 0.86),
        (-0.32, 1.54), (-0.08, 1.54), (-0.20, 1.68),
        (0.45, 0.92), (0.72, 0.92), (0.58, 1.06),
        (1.48, 0.68), (1.74, 0.68), (1.60, 0.82),
        (1.52, 1.62), (1.78, 1.62), (1.65, 1.76),
        (2.65, 1.04), (2.90, 1.04), (2.78, 1.18),
        (0.20, 2.74), (0.48, 2.74), (1.42, 2.66), (1.68, 2.66),
    ]
    for bi, (bx, by) in enumerate(brick_spots):
        bm_mat = m_brick_a if (bi % 2 == 0) else m_brick_d
        add_box_u(bm, (bx, by, 2.912), (0.21, 0.085, 0.026), bm_mat, bevel=0.008, segs=1)

    # 4) Porta metálica de serviço à esquerda-fundo (X = -1.42, Z = +2.90)
    dx = -1.42
    # Batente de aço escuro + soleira
    add_box_u(bm, (dx, 1.16, 2.89), (1.10, 2.12, 0.10), m_steel, bevel=0.012, segs=2)
    add_box_u(bm, (dx, 0.13, 2.84), (1.16, 0.06, 0.16), m_curb, bevel=0.010, segs=2)
    # Folha da porta + painéis em relevo + grade de ventilação inferior
    add_box_u(bm, (dx, 1.14, 2.87), (0.96, 2.02, 0.07), m_brushed, bevel=0.010, segs=2)
    add_box_u(bm, (dx, 1.52, 2.83), (0.76, 0.84, 0.03), m_steel, bevel=0.008, segs=2)
    for gi in range(5):
        add_box_u(bm, (dx, 0.42 + gi * 0.075, 2.83), (0.68, 0.032, 0.03), m_steel, bevel=0.005, segs=1)
    # Maçaneta / barra antipânico de latão
    add_box_u(bm, (dx + 0.34, 1.04, 2.81), (0.06, 0.18, 0.04), m_brass, bevel=0.006, segs=2)
    add_box_u(bm, (dx + 0.27, 1.04, 2.78), (0.14, 0.03, 0.03), m_brass, bevel=0.006, segs=2)
    # Luminária de antepara industrial acima da porta
    add_box_u(bm, (dx, 2.34, 2.86), (0.24, 0.14, 0.10), m_steel, bevel=0.012, segs=2)
    add_ellipsoid_u(bm, (dx, 2.34, 2.80), (0.08, 0.05, 0.04), m_amber, u_segs=12, v_segs=8)

    # 5) Janelinha/fresta alta com peitoril iluminado (X = +0.58, Y = 2.05)
    wx, wy = 0.58, 2.08
    add_box_u(bm, (wx, wy, 2.89), (1.18, 0.54, 0.11), m_steel, bevel=0.012, segs=2)
    add_box_u(bm, (wx, wy - 0.28, 2.84), (1.30, 0.075, 0.20), m_curb, bevel=0.012, segs=2)
    add_box_u(bm, (wx, wy, 2.86), (1.02, 0.40, 0.06), m_win_glow, bevel=0.008, segs=1)
    # 4 barras de grade fina na janelinha
    for bx in (-0.34, -0.11, 0.11, 0.34):
        add_cyl_u(bm, (wx + bx, wy, 2.815), 0.012, 0.012, 0.44, m_steel, segs=8, bevel=0.002)

    # 6) Barra Neon Violeta emissiva (Mat_NeonViolet) no muro (X = -1.30, Y = 2.68)
    nx, ny = -1.30, 2.70
    add_box_u(bm, (nx, ny, 2.87), (1.92, 0.24, 0.08), m_steel, bevel=0.012, segs=2)
    add_box_u(bm, (nx, ny + 0.042, 2.82), (1.76, 0.044, 0.044), m_neon_v, bevel=0.012, segs=2)
    add_box_u(bm, (nx, ny - 0.042, 2.82), (1.42, 0.036, 0.038), m_neon_v, bevel=0.010, segs=2)
    for sx in (-0.75, 0.75):
        add_box_u(bm, (nx + sx, ny, 2.85), (0.04, 0.18, 0.06), m_brushed, bevel=0.005, segs=1)

    # 7) Tubulação industrial + Unidade de ar-condicionado no muro
    # Cano vertical principal à esquerda + curva horizontal no alto + válvula vermelha
    add_tube_u(bm, [(-2.98, 0.10, 2.84), (-2.98, 2.86, 2.84), (-2.75, 2.94, 2.84), (3.12, 2.94, 2.84)],
               0.052, m_steel, segs=12)
    add_tube_u(bm, [(-2.78, 0.10, 2.85), (-2.78, 2.48, 2.85), (-2.55, 2.48, 2.85)],
               0.032, m_copper, segs=10)
    # Braçadeiras no cano
    for by in (0.65, 1.45, 2.25):
        add_box_u(bm, (-2.98, by, 2.87), (0.14, 0.045, 0.10), m_brushed, bevel=0.006, segs=1)
    # Volante de válvula industrial coral-vermelho
    add_cyl_u(bm, (-2.78, 1.32, 2.75), 0.09, 0.09, 0.025, m_red, segs=16, bevel=0.005, pitch_x_deg=90.0)

    # Unidade de Ar-Condicionado externa à direita-fundo (X = +2.15, Y = 1.98)
    acx, acy = 2.15, 1.98
    add_box_u(bm, (acx, acy, 2.68), (0.86, 0.56, 0.42), m_brushed, bevel=0.022, segs=2)
    # Suportes em L fixando na parede
    for sx in (-0.30, 0.30):
        add_box_u(bm, (acx + sx, acy - 0.30, 2.70), (0.05, 0.05, 0.44), m_steel, bevel=0.005, segs=1)
        add_box_u(bm, (acx + sx, acy - 0.42, 2.88), (0.05, 0.28, 0.05), m_steel, bevel=0.005, segs=1)
    # Grade circular do ventilador voltada para -Z
    add_cyl_u(bm, (acx - 0.12, acy, 2.465), 0.21, 0.21, 0.03, m_steel, segs=20, bevel=0.004, pitch_x_deg=90.0)
    for fi in range(4):
        add_box_u(bm, (acx - 0.12, acy, 2.455), (0.34, 0.022, 0.016), m_brushed, bevel=0.003, segs=1, roll_z_deg=fi * 45.0)
    # Venezianas laterais do AC + mangueira de dreno descendo
    for vi in range(4):
        add_box_u(bm, (acx + 0.24, acy - 0.12 + vi * 0.08, 2.465), (0.20, 0.032, 0.02), m_steel, bevel=0.004, segs=1)
    add_tube_u(bm, [(acx + 0.34, acy - 0.28, 2.74), (acx + 0.42, 1.15, 2.84), (acx + 0.42, 0.12, 2.84)],
               0.022, m_rubber, segs=8)

    # 8) Caçamba verde-escuro de beco chanfrada com tampa à esquerda (-X)
    # Posição: X = -2.42, Z = +0.58 (folga enorme para o cliente em +0.4, 0, +0.8!)
    dx_c, dz_c = -2.42, 0.58
    # 4 rodízios de borracha apoiados no asfalto (Y = 0.022..0.142)
    for rx in (-0.42, 0.42):
        for rz in (-0.34, 0.34):
            add_cyl_u(bm, (dx_c + rx, 0.082, dz_c + rz), 0.060, 0.060, 0.055, m_rubber, segs=14, bevel=0.008, roll_z_deg=90.0)
    # Corpo principal verde-escuro chanfrado
    add_box_u(bm, (dx_c, 0.62, dz_c), (1.06, 0.96, 1.38), m_dump, bevel=0.032, segs=3)
    # Borda superior reforçada + nervuras horizontais laterais + alças de içamento
    add_box_u(bm, (dx_c, 1.07, dz_c), (1.14, 0.09, 1.46), m_dump, bevel=0.018, segs=2)
    for ry in (0.42, 0.76):
        add_box_u(bm, (dx_c, ry, dz_c), (1.10, 0.055, 1.42), m_dump, bevel=0.010, segs=2)
    for sz in (-0.72, 0.72):
        add_box_u(bm, (dx_c, 0.64, dz_c + sz), (0.28, 0.12, 0.10), m_steel, bevel=0.012, segs=2)
    # Duas tampas pretas articuladas: traseira fechada, dianteira levemente entreaberta apoiada na dobradiça direita!
    add_box_u(bm, (dx_c, 1.14, dz_c + 0.34), (1.08, 0.065, 0.66), m_rubber, bevel=0.016, segs=2)
    add_box_u(bm, (dx_c + 0.02, 1.24, dz_c - 0.34), (1.06, 0.065, 0.66), m_rubber, bevel=0.016, segs=2, roll_z_deg=-15.0)
    # Sacos de lixo estilizados aparecendo sob a tampa e um caído ao lado da caçamba
    add_ellipsoid_u(bm, (dx_c + 0.14, 1.04, dz_c - 0.28), (0.24, 0.18, 0.22), m_trash, u_segs=12, v_segs=8)
    add_ellipsoid_u(bm, (dx_c + 0.64, 0.22, dz_c - 0.42), (0.22, 0.20, 0.20), m_trash, u_segs=12, v_segs=8)
    add_cyl_u(bm, (dx_c + 0.64, 0.41, dz_c - 0.42), 0.05, 0.08, 0.08, m_trash, segs=10, bevel=0.005)
    # Caixotes de madeira empilhados no canto esquerdo da calçada
    add_box_u(bm, (-2.82, 0.32, 2.22), (0.56, 0.44, 0.48), m_wood, bevel=0.016, segs=2, yaw_deg=8.0)
    add_box_u(bm, (-2.82, 0.32, 2.22), (0.58, 0.08, 0.50), m_dwood, bevel=0.008, segs=1, yaw_deg=8.0)
    add_box_u(bm, (-2.75, 0.69, 2.26), (0.44, 0.32, 0.38), m_wood, bevel=0.014, segs=2, yaw_deg=-14.0)

    # 9) Poste curvo de luz sódio âmbar à direita (+X = +2.38, Z = +1.45, topo exato 3.20 m!)
    px, pz = 2.38, 1.45
    # Pedestal + fuste escalonado em aço escuro
    add_cyl_u(bm, (px, 0.20, pz), 0.16, 0.13, 0.36, m_steel, segs=12, bevel=0.012)
    add_cyl_u(bm, (px, 0.54, pz), 0.11, 0.09, 0.36, m_steel, segs=14, bevel=0.010)
    add_cyl_u(bm, (px, 1.62, pz), 0.068, 0.054, 1.88, m_steel, segs=16, bevel=0.006)
    # Pescoço curvo elegante avançando para o beco (-X, -Z) até a luminária sódio
    neck_pts = [
        (px, 2.52, pz),
        (px - 0.06, 2.86, pz - 0.04),
        (px - 0.24, 3.07, pz - 0.14),
        (px - 0.52, 3.13, pz - 0.28),
        (px - 0.78, 3.06, pz - 0.42),
    ]
    add_tube_u(bm, neck_pts, 0.036, m_steel, segs=12)
    # Cúpula chanfrada da luminária + difusor luminoso sódio âmbar (Mat_SodiumGlow)
    lx, ly, lz = px - 0.86, 3.02, pz - 0.46
    add_box_u(bm, (lx, ly + 0.04, lz), (0.42, 0.11, 0.24), m_steel, bevel=0.024, segs=2, yaw_deg=26.0)
    add_ellipsoid_u(bm, (lx, ly - 0.025, lz), (0.15, 0.065, 0.10), m_sodium, u_segs=16, v_segs=10, yaw_deg=26.0)
    # Caixinha elétrica presa no fuste do poste
    add_box_u(bm, (px - 0.08, 1.45, pz), (0.14, 0.26, 0.18), m_brushed, bevel=0.010, segs=2)

    obj = finalize_mesh_object("BecoChuvoso_Diorama", bm, pal, smooth_angle_deg=38.0)
    snap_min_z_to_zero([obj])
    return [obj]


# =============================================================================
# 2. PRAÇA NOTURNA — PracaNoturna_Diorama.fbx (7.6 x 6.8 x 3.0 m)
#    Piso pedras de praça + canteiros com arbustos nas bordas
#    Fundo central (X = -1.9..+2.1, Z = +1.0..+3.1) 100% LIVRE p/ FoodTruck_LoFi!
#    À esquerda/frente (-X, -Z): 2 bancos de praça chanfrados
#    À direita (+X): 2 mesinhas bistrô redondas com cadeirinhas + lanterninhas âmbar
#    2 postes em (-3.1, +2.6) e (+3.1, -2.2) com cordão de luzinhas quentes em arco!
# =============================================================================
def add_park_bench_u(bm, cx, base_y, cz, yaw_deg, m_iron, m_wood, m_brass):
    """Banco de praça Lo-Fi chanfrado (pés ferro fundido + ripas madeira quente)."""
    rad = math.radians(yaw_deg)
    fwd_x, fwd_z = math.sin(rad), math.cos(rad)
    right_x, right_z = math.cos(rad), -math.sin(rad)

    def pt(lx, ly, lz):
        return (cx + right_x * lx + fwd_x * lz, base_y + ly, cz + right_z * lx + fwd_z * lz)

    # 2 pés laterais em ferro fundido + apoios de braço + travessa inferior
    for sx in (-0.64, 0.64):
        add_box_u(bm, pt(sx, 0.21, 0.18), (0.065, 0.42, 0.075), m_iron, bevel=0.010, segs=2, yaw_deg=yaw_deg)
        add_box_u(bm, pt(sx, 0.21, -0.18), (0.065, 0.42, 0.075), m_iron, bevel=0.010, segs=2, yaw_deg=yaw_deg)
        add_box_u(bm, pt(sx, 0.40, 0.0), (0.070, 0.065, 0.46), m_iron, bevel=0.010, segs=2, yaw_deg=yaw_deg)
        # Haste do encosto inclinada para trás (-Z local)
        add_box_u(bm, pt(sx, 0.63, -0.22), (0.060, 0.48, 0.065), m_iron, bevel=0.010, segs=2,
                  yaw_deg=yaw_deg, pitch_x_deg=-14.0)
        # Apoio de braço curvo/chanfrado
        add_box_u(bm, pt(sx, 0.56, 0.02), (0.068, 0.048, 0.40), m_iron, bevel=0.010, segs=2, yaw_deg=yaw_deg)
    add_box_u(bm, pt(0.0, 0.18, 0.0), (1.28, 0.045, 0.045), m_iron, bevel=0.008, segs=1, yaw_deg=yaw_deg)

    # 4 ripas do assento
    for ri in range(4):
        rz = -0.15 + ri * 0.105
        add_box_u(bm, pt(0.0, 0.445, rz), (1.52, 0.042, 0.086), m_wood, bevel=0.010, segs=2, yaw_deg=yaw_deg)
    # 3 ripas do encosto
    for ri in range(3):
        ry = 0.57 + ri * 0.115
        rz = -0.205 - ri * 0.028
        add_box_u(bm, pt(0.0, ry, rz), (1.52, 0.088, 0.038), m_wood, bevel=0.010, segs=2,
                  yaw_deg=yaw_deg, pitch_x_deg=-14.0)
    # Rebites de latão nas pontas das ripas
    for sx in (-0.64, 0.64):
        add_cyl_u(bm, pt(sx, 0.468, 0.0), 0.012, 0.012, 0.012, m_brass, segs=8, bevel=0.002)


def add_bistro_set_u(bm, cx, base_y, cz, chair_angle_deg, m_iron, m_wood, m_brass, m_amber, m_cream):
    """Mesinha bistrô redonda + 2 cadeirinhas + lanterninha âmbar quente."""
    # Mesa: base redonda + pedestal + tampo madeira com aro latão
    add_cyl_u(bm, (cx, base_y + 0.022, cz), 0.24, 0.20, 0.044, m_iron, segs=18, bevel=0.008)
    add_cyl_u(bm, (cx, base_y + 0.37, cz), 0.038, 0.032, 0.68, m_iron, segs=14, bevel=0.004)
    add_cyl_u(bm, (cx, base_y + 0.72, cz), 0.41, 0.41, 0.046, m_brass, segs=24, bevel=0.008)
    add_cyl_u(bm, (cx, base_y + 0.732, cz), 0.385, 0.385, 0.034, m_wood, segs=24, bevel=0.006)

    # Lanterninha âmbar quente no centro da mesa!
    add_cyl_u(bm, (cx, base_y + 0.768, cz), 0.068, 0.062, 0.036, m_brass, segs=14, bevel=0.004)
    add_cyl_u(bm, (cx, base_y + 0.855, cz), 0.056, 0.052, 0.140, m_amber, segs=14, bevel=0.006)
    add_cyl_u(bm, (cx, base_y + 0.940, cz), 0.072, 0.028, 0.044, m_brass, segs=14, bevel=0.005)
    # Canequinha de cerâmica ao lado da lanterna
    add_cyl_u(bm, (cx + 0.16, base_y + 0.79, cz - 0.10), 0.038, 0.042, 0.086, m_cream, segs=14, bevel=0.005)

    # 2 Cadeirinhas bistrô opostas ao redor da mesa
    for side in (0.0, 180.0):
        ang = math.radians(chair_angle_deg + side)
        dist = 0.56
        chx = cx + math.cos(ang) * dist
        chz = cz + math.sin(ang) * dist
        # 4 perninhas finas de ferro
        for lx in (-0.13, 0.13):
            for lz in (-0.13, 0.13):
                add_cyl_u(bm, (chx + lx, base_y + 0.22, chz + lz), 0.015, 0.013, 0.44, m_iron, segs=8, bevel=0.002)
        # Assento redondo chanfrado em madeira quente
        add_cyl_u(bm, (chx, base_y + 0.45, chz), 0.195, 0.195, 0.038, m_wood, segs=18, bevel=0.008)
        # Encosto curvo voltado para fora da mesa
        bx = chx + math.cos(ang) * 0.165
        bz = chz + math.sin(ang) * 0.165
        yaw_chair = math.degrees(math.atan2(-math.cos(ang), -math.sin(ang)))
        for sx in (-0.12, 0.12):
            perp_x = -math.sin(ang) * sx
            perp_z = math.cos(ang) * sx
            add_cyl_u(bm, (bx + perp_x, base_y + 0.64, bz + perp_z), 0.014, 0.014, 0.38, m_iron, segs=8, bevel=0.002)
        add_box_u(bm, (bx, base_y + 0.78, bz), (0.32, 0.11, 0.032), m_wood, bevel=0.010, segs=2, yaw_deg=yaw_chair)


def add_bush_cluster_u(bm, cx, base_y, cz, scale, m_deep, m_mint, m_flower=None):
    """Arbusto estilizado Lo-Fi em camadas de tufos fofinhos."""
    add_ellipsoid_u(bm, (cx, base_y + 0.22 * scale, cz), (0.34 * scale, 0.24 * scale, 0.30 * scale), m_deep, u_segs=12, v_segs=8)
    add_ellipsoid_u(bm, (cx - 0.18 * scale, base_y + 0.18 * scale, cz + 0.12 * scale),
                    (0.24 * scale, 0.19 * scale, 0.22 * scale), m_mint, u_segs=10, v_segs=8)
    add_ellipsoid_u(bm, (cx + 0.19 * scale, base_y + 0.20 * scale, cz - 0.10 * scale),
                    (0.23 * scale, 0.18 * scale, 0.22 * scale), m_mint, u_segs=10, v_segs=8)
    add_ellipsoid_u(bm, (cx + 0.02 * scale, base_y + 0.35 * scale, cz + 0.02 * scale),
                    (0.22 * scale, 0.17 * scale, 0.20 * scale), m_mint, u_segs=10, v_segs=8)
    if m_flower is not None:
        for fx, fy, fz in [(-0.14, 0.32, 0.16), (0.16, 0.31, -0.06), (0.02, 0.44, 0.08)]:
            add_ellipsoid_u(bm, (cx + fx * scale, base_y + fy * scale, cz + fz * scale),
                            (0.055 * scale, 0.045 * scale, 0.055 * scale), m_flower, u_segs=8, v_segs=6)


def build_praca_noturna():
    bm = bmesh.new()
    pal = MatPaletteHelper()

    m_cobA = pal.idx("Mat_PlazaCobbleA")
    m_cobB = pal.idx("Mat_PlazaCobbleB")
    m_curb = pal.idx("Mat_CurbStone")
    m_planter = pal.idx("Mat_PlanterStone")
    m_soil = pal.idx("Mat_SoilDark")
    m_deep = pal.idx("Mat_FoliageDeep")
    m_mint = pal.idx("Mat_FoliageMint")
    m_fcoral = pal.idx("Mat_FlowerCoral")
    m_famber = pal.idx("Mat_FlowerAmber")
    m_iron = pal.idx("Mat_CastIron")
    m_wood = pal.idx("Mat_WarmWood")
    m_dwood = pal.idx("Mat_DarkWood")
    m_brass = pal.idx("Mat_Brass")
    m_amber = pal.idx("Mat_AmberGlow")
    m_slight = pal.idx("Mat_StringLightGlow")
    m_cream = pal.idx("Mat_CreamCeramic")

    # 1) Base de pedras de praça noturna (7.6 x 6.8 m, Y = 0.000..0.020 m)
    add_box_u(bm, (0.0, 0.010, 0.0), (7.60, 0.020, 6.80), m_cobA, bevel=0.008, segs=2)

    # Lajotas chanfradas em padrão calçadão (mantendo topo plano em Y = 0.024 m, ótimo p/ Food-Truck e avatares!)
    cols, rows = 8, 7
    tile_w = 7.20 / cols
    tile_d = 6.40 / rows
    for ix in range(cols):
        for iz in range(rows):
            tx = -3.60 + (ix + 0.5) * tile_w
            tz = -3.20 + (iz + 0.5) * tile_d
            tmat = m_cobA if ((ix + iz) % 2 == 0) else m_cobB
            add_box_u(bm, (tx, 0.020, tz), (tile_w - 0.035, 0.008, tile_d - 0.035), tmat, bevel=0.003, segs=1)

    # Moldura de meio-fio elegante ao longo das bordas externas da praça
    add_box_u(bm, (0.0, 0.036, 3.31), (7.60, 0.052, 0.18), m_curb, bevel=0.012, segs=2)
    add_box_u(bm, (0.0, 0.036, -3.31), (7.60, 0.052, 0.18), m_curb, bevel=0.012, segs=2)
    add_box_u(bm, (-3.71, 0.036, 0.0), (0.18, 0.052, 6.44), m_curb, bevel=0.012, segs=2)
    add_box_u(bm, (3.71, 0.036, 0.0), (0.18, 0.052, 6.44), m_curb, bevel=0.012, segs=2)

    # 2) Canteiros elevados nas bordas (RESPEITANDO X = -1.9..+2.1, Z = +1.0..+3.1 100% LIVRE p/ FoodTruck!)
    # Canteiro traseiro-esquerdo (X = -3.05, Z = +2.10, largura 1.24 -> vai até X = -2.43!)
    for cx, cz, sw, sd, flw in [
        (-3.04, 2.08, 1.24, 2.10, m_fcoral),
        (3.04, 2.12, 1.24, 2.02, m_famber),
        (-3.08, -2.56, 1.16, 1.12, m_famber),
    ]:
        add_box_u(bm, (cx, 0.145, cz), (sw, 0.25, sd), m_planter, bevel=0.018, segs=2)
        add_box_u(bm, (cx, 0.285, cz), (sw + 0.06, 0.05, sd + 0.06), m_curb, bevel=0.012, segs=2)
        add_box_u(bm, (cx, 0.245, cz), (sw - 0.16, 0.06, sd - 0.16), m_soil, bevel=0.008, segs=1)
        if sd > 1.5:
            add_bush_cluster_u(bm, cx - 0.06, 0.26, cz - 0.45, 1.05, m_deep, m_mint, flw)
            add_bush_cluster_u(bm, cx + 0.08, 0.26, cz + 0.42, 0.95, m_deep, m_mint, None)
            # Mini-árvore ornamental estilizada no canto de fundo do canteiro
            tx, tz = cx + (0.06 if cx < 0 else -0.06), cz + 0.12
            add_cyl_u(bm, (tx, 0.72, tz), 0.075, 0.055, 0.92, m_dwood, segs=10, bevel=0.006)
            add_ellipsoid_u(bm, (tx, 1.34, tz), (0.44, 0.34, 0.42), m_deep, u_segs=14, v_segs=10)
            add_ellipsoid_u(bm, (tx - 0.18, 1.48, tz + 0.12), (0.30, 0.24, 0.28), m_mint, u_segs=12, v_segs=8)
            add_ellipsoid_u(bm, (tx + 0.18, 1.42, tz - 0.10), (0.28, 0.22, 0.26), m_mint, u_segs=12, v_segs=8)
        else:
            add_bush_cluster_u(bm, cx, 0.26, cz, 0.96, m_deep, m_mint, flw)

    # 3) À esquerda/frente (-X, -Z): 2 bancos de praça chanfrados!
    # Banco 1 virado para a praça/Food-Truck; Banco 2 no canto frontal-esquerdo
    add_park_bench_u(bm, -2.35, 0.024, -0.30, yaw_deg=72.0, m_iron=m_iron, m_wood=m_wood, m_brass=m_brass)
    add_park_bench_u(bm, -1.25, 0.024, -2.18, yaw_deg=14.0, m_iron=m_iron, m_wood=m_wood, m_brass=m_brass)

    # 4) À direita (+X): 2 mesinhas bistrô redondas com cadeirinhas + lanterninhas âmbar quentes!
    add_bistro_set_u(bm, 2.28, 0.024, -0.05, chair_angle_deg=22.0,
                     m_iron=m_iron, m_wood=m_wood, m_brass=m_brass, m_amber=m_amber, m_cream=m_cream)
    add_bistro_set_u(bm, 1.65, 0.024, -1.95, chair_angle_deg=-35.0,
                     m_iron=m_iron, m_wood=m_wood, m_brass=m_brass, m_amber=m_amber, m_cream=m_cream)

    # 5) 2 Postes nos cantos EXATOS (-3.1, +2.6) e (+3.1, -2.2) + Cordão de luzinhas quentes (string lights)!
    pA = (-3.10, 2.60)
    pB = (3.10, -2.20)
    for px, pz in (pA, pB):
        # Base ornamentada de ferro fundido + fuste + capitel + globo luminoso quente (topo exato Y = 3.00 m!)
        add_cyl_u(bm, (px, 0.18, pz), 0.15, 0.11, 0.32, m_iron, segs=12, bevel=0.012)
        add_cyl_u(bm, (px, 0.44, pz), 0.095, 0.075, 0.24, m_iron, segs=12, bevel=0.008)
        add_cyl_u(bm, (px, 1.64, pz), 0.052, 0.042, 2.18, m_iron, segs=14, bevel=0.005)
        add_cyl_u(bm, (px, 2.76, pz), 0.085, 0.065, 0.07, m_brass, segs=14, bevel=0.006)
        add_ellipsoid_u(bm, (px, 2.89, pz), (0.115, 0.110, 0.115), m_slight, u_segs=14, v_segs=10)

    # Cordão de luzinhas quentes em arco suave (catenária) cruzando a praça acima do Food-Truck!
    # Ponto de ancoragem em Y = 2.80 m, flecha de 0.26 m -> ponto mais baixo em Y = 2.54 m (acima do topo 2.35 m do Food-Truck!)
    num_segs = 18
    cable_pts = []
    for i in range(num_segs + 1):
        t = i / num_segs
        cx = pA[0] + (pB[0] - pA[0]) * t
        cz = pA[1] + (pB[1] - pA[1]) * t
        sag = 4.0 * t * (1.0 - t) * 0.26
        cy = 2.80 - sag
        cable_pts.append((cx, cy, cz))
    add_tube_u(bm, cable_pts, 0.014, m_iron, segs=8)

    # 11 lâmpadinhas bulbo pendentes ao longo do cordão!
    bulb_count = 11
    for bi in range(bulb_count):
        t = (bi + 1) / (bulb_count + 1)
        bx = pA[0] + (pB[0] - pA[0]) * t
        bz = pA[1] + (pB[1] - pA[1]) * t
        by = 2.80 - 4.0 * t * (1.0 - t) * 0.26
        # Fiozinho vertical + soquete latão + bulbo luminoso quente
        add_cyl_u(bm, (bx, by - 0.035, bz), 0.006, 0.006, 0.05, m_iron, segs=6, bevel=0.001)
        add_cyl_u(bm, (bx, by - 0.072, bz), 0.022, 0.018, 0.028, m_brass, segs=10, bevel=0.003)
        add_ellipsoid_u(bm, (bx, by - 0.118, bz), (0.044, 0.048, 0.044), m_slight, u_segs=10, v_segs=8)

    # 2º cordão auxiliar curto de charme (de pA para o fundo-esquerdo da praça? Não — um arco paralelo suave com +0.25m de abertura!)
    # Um arco gêmeo sutilmente afastado cria efeito de praça festiva Lo-Fi instantâneo!
    cable_pts2 = []
    for i in range(num_segs + 1):
        t = i / num_segs
        cx = pA[0] + (pB[0] - pA[0]) * t
        cz = pA[1] + (pB[1] - pA[1]) * t
        # Leve curvatura lateral no plano XZ para parecerem dois fios suspensos
        bulge = 4.0 * t * (1.0 - t) * 0.45
        cx -= bulge * 0.55
        cz -= bulge * 0.72
        cy = 2.78 - 4.0 * t * (1.0 - t) * 0.34
        cable_pts2.append((cx, cy, cz))
    add_tube_u(bm, cable_pts2, 0.012, m_iron, segs=8)
    for bi in range(9):
        t = (bi + 1) / 10.0
        bulge = 4.0 * t * (1.0 - t) * 0.45
        bx = pA[0] + (pB[0] - pA[0]) * t - bulge * 0.55
        bz = pA[1] + (pB[1] - pA[1]) * t - bulge * 0.72
        by = 2.78 - 4.0 * t * (1.0 - t) * 0.34
        add_cyl_u(bm, (bx, by - 0.05, bz), 0.018, 0.016, 0.03, m_brass, segs=8, bevel=0.002)
        add_ellipsoid_u(bm, (bx, by - 0.092, bz), (0.038, 0.042, 0.038), m_amber, u_segs=10, v_segs=8)

    obj = finalize_mesh_object("PracaNoturna_Diorama", bm, pal, smooth_angle_deg=38.0)
    snap_min_z_to_zero([obj])
    return [obj]


# =============================================================================
# 3. CONVENIÊNCIA 24H — Conveniencia24h_Diorama.fbx (6.8 x 6.2 x 3.1 m)
#    Piso quadriculado + parede fundo (+Z) + parede esquerda (-X) cutaway com rodapé
#    2 geladeiras verticais iluminadas (Mat_CoolerCyan) com garrafinhas/latinhas
#    Gôndola de lanches e lámens à direita (+X)
#    Balcão frente-esquerda com registradora + café (espaço livre atrás em -1.0, 0, +0.55!)
#    Barra neon verde-esmeralda no topo da parede!
# =============================================================================
def add_drink_cooler_u(bm, cx, base_y, cz, m_steel, m_brushed, m_chrome, m_cyan, bottle_mats):
    """Geladeira vertical de conveniência iluminada (1.12 x 2.08 x 0.66 m) com bebidas dentro."""
    # Gabinete externo escuro chanfrado (laterais, costas, base, teto -> VÃO REAL NA FRENTE -Z!)
    add_box_u(bm, (cx, base_y + 0.14, cz), (1.12, 0.28, 0.66), m_steel, bevel=0.016, segs=2)  # base motor
    add_box_u(bm, (cx, base_y + 1.94, cz), (1.12, 0.28, 0.66), m_steel, bevel=0.016, segs=2)  # testeira
    add_box_u(bm, (cx, base_y + 1.04, cz + 0.26), (1.12, 1.56, 0.14), m_steel, bevel=0.012, segs=2)  # fundo
    add_box_u(bm, (cx - 0.51, base_y + 1.04, cz), (0.10, 1.56, 0.64), m_steel, bevel=0.012, segs=2)  # lat E
    add_box_u(bm, (cx + 0.51, base_y + 1.04, cz), (0.10, 1.56, 0.64), m_steel, bevel=0.012, segs=2)  # lat D

    # Painel traseiro interno iluminado (Mat_CoolerCyan) + faixa luminosa na testeira!
    add_box_u(bm, (cx, base_y + 1.04, cz + 0.175), (0.90, 1.48, 0.03), m_cyan, bevel=0.006, segs=1)
    add_box_u(bm, (cx, base_y + 1.94, cz - 0.325), (0.94, 0.16, 0.03), m_cyan, bevel=0.008, segs=1)

    # 4 prateleiras internas + fileiras de garrafinhas/latinhas coloridas bem visíveis!
    shelf_ys = (0.42, 0.78, 1.14, 1.50)
    for si, sy in enumerate(shelf_ys):
        add_box_u(bm, (cx, base_y + sy, cz - 0.03), (0.90, 0.028, 0.44), m_brushed, bevel=0.005, segs=1)
        bmat_a = bottle_mats[si % len(bottle_mats)]
        bmat_b = bottle_mats[(si + 2) % len(bottle_mats)]
        for bi in range(6):
            bx = cx - 0.36 + bi * 0.144
            bmat = bmat_a if bi < 3 else bmat_b
            # Garrafa estilizada (corpo + gargalo) ou lata
            if si % 2 == 0:
                add_cyl_u(bm, (bx, base_y + sy + 0.095, cz - 0.07), 0.042, 0.042, 0.16, bmat, segs=10, bevel=0.006)
                add_cyl_u(bm, (bx, base_y + sy + 0.195, cz - 0.07), 0.018, 0.016, 0.05, m_chrome, segs=8, bevel=0.003)
            else:
                add_cyl_u(bm, (bx, base_y + sy + 0.075, cz - 0.07), 0.044, 0.044, 0.125, bmat, segs=10, bevel=0.006)

    # Moldura frontal de porta dupla de vidro (sem bloquear a visão das bebidas!) + puxadores cromados
    add_box_u(bm, (cx, base_y + 1.04, cz - 0.315), (0.055, 1.54, 0.045), m_brushed, bevel=0.008, segs=2)  # montante central
    add_box_u(bm, (cx - 0.46, base_y + 1.04, cz - 0.315), (0.05, 1.54, 0.04), m_brushed, bevel=0.008, segs=2)
    add_box_u(bm, (cx + 0.46, base_y + 1.04, cz - 0.315), (0.05, 1.54, 0.04), m_brushed, bevel=0.008, segs=2)
    add_box_u(bm, (cx, base_y + 1.78, cz - 0.315), (0.98, 0.05, 0.04), m_brushed, bevel=0.008, segs=2)
    add_box_u(bm, (cx, base_y + 0.30, cz - 0.315), (0.98, 0.05, 0.04), m_brushed, bevel=0.008, segs=2)
    # 2 puxadores verticais cromados no centro
    for hx in (-0.065, 0.065):
        add_cyl_u(bm, (cx + hx, base_y + 1.08, cz - 0.365), 0.015, 0.015, 0.42, m_chrome, segs=10, bevel=0.004)
        for hy in (-0.17, 0.17):
            add_box_u(bm, (cx + hx, base_y + 1.08 + hy, cz - 0.34), (0.025, 0.025, 0.05), m_chrome, bevel=0.004, segs=1)


def build_conveniencia_24h():
    bm = bmesh.new()
    pal = MatPaletteHelper()

    m_tileA = pal.idx("Mat_MartTileA")
    m_tileB = pal.idx("Mat_MartTileB")
    m_wall = pal.idx("Mat_MartWall")
    m_stripe = pal.idx("Mat_MartWallStripe")
    m_counter = pal.idx("Mat_MartCounter")
    m_wood = pal.idx("Mat_WarmWood")
    m_dwood = pal.idx("Mat_DarkWood")
    m_steel = pal.idx("Mat_DarkSteel")
    m_brushed = pal.idx("Mat_BrushedSteel")
    m_chrome = pal.idx("Mat_Chrome")
    m_cream = pal.idx("Mat_CreamCeramic")
    m_copper = pal.idx("Mat_Copper")
    m_rubber = pal.idx("Mat_MatRubber")
    m_cyan = pal.idx("Mat_CoolerCyan")
    m_emerald = pal.idx("Mat_NeonEmerald")
    m_amber = pal.idx("Mat_AmberGlow")
    m_s_coral = pal.idx("Mat_SnackCoral")
    m_s_must = pal.idx("Mat_SnackMustard")
    m_s_mint = pal.idx("Mat_SnackMint")
    m_s_blue = pal.idx("Mat_SnackBlue")
    m_s_cream = pal.idx("Mat_SnackCream")

    # 1) Piso quadriculado de loja de conveniência noturna (6.8 x 6.2 m, Y = 0.000..0.022 m)
    add_box_u(bm, (0.0, 0.010, 0.0), (6.80, 0.020, 6.20), m_tileB, bevel=0.008, segs=2)
    cols, rows = 10, 9
    tw = 6.56 / cols
    td = 5.96 / rows
    for ix in range(cols):
        for iz in range(rows):
            tx = -3.28 + (ix + 0.5) * tw
            tz = -2.98 + (iz + 0.5) * td
            tmat = m_tileA if ((ix + iz) % 2 == 0) else m_tileB
            add_box_u(bm, (tx, 0.020, tz), (tw - 0.018, 0.006, td - 0.018), tmat, bevel=0.002, segs=1)
    # Tapete de entrada na frente-centro (-Z)
    add_box_u(bm, (0.25, 0.028, -2.55), (1.35, 0.014, 0.72), m_rubber, bevel=0.006, segs=1)

    # 2) Parede de fundo (+Z = +2.98, alt 3.10 m) + Parede lateral esquerda (-X) com rodapé cutaway!
    add_box_u(bm, (0.0, 1.55, 2.98), (6.80, 3.10, 0.24), m_wall, bevel=0.018, segs=2)
    # Rodapé + faixa horizontal estilizada verde-menta + cornija superior na parede de fundo
    add_box_u(bm, (0.0, 0.14, 2.85), (6.72, 0.24, 0.05), m_steel, bevel=0.008, segs=1)
    add_box_u(bm, (0.0, 2.28, 2.85), (6.72, 0.18, 0.04), m_stripe, bevel=0.008, segs=1)
    add_box_u(bm, (0.0, 3.04, 2.94), (6.80, 0.12, 0.30), m_steel, bevel=0.012, segs=2)

    # Parede lateral esquerda (-X = -3.28) em corte cutaway de diorama (alta no canto de fundo, mureta-rodapé 0.44m na frente
    # para JAMAIS obstruir a câmera isométrica 45° de (-X, +Y, -Z)!)
    add_box_u(bm, (-3.28, 1.55, 2.58), (0.24, 3.10, 1.04), m_wall, bevel=0.018, segs=2)
    add_box_u(bm, (-3.15, 2.28, 2.54), (0.04, 0.18, 0.88), m_stripe, bevel=0.008, segs=1)
    add_box_u(bm, (-3.28, 0.22, -0.52), (0.24, 0.44, 5.16), m_wall, bevel=0.016, segs=2)
    add_box_u(bm, (-3.28, 0.45, -0.52), (0.26, 0.045, 5.18), m_steel, bevel=0.008, segs=2)
    # Rodapé contínuo ao longo de toda a parede esquerda!
    add_box_u(bm, (-3.14, 0.14, 0.0), (0.05, 0.24, 5.96), m_steel, bevel=0.008, segs=1)

    # Barra neon verde-esmeralda no topo da parede de fundo (+Z)!
    add_box_u(bm, (0.0, 2.66, 2.83), (2.75, 0.30, 0.08), m_steel, bevel=0.014, segs=2)
    add_box_u(bm, (0.0, 2.69, 2.78), (2.52, 0.065, 0.046), m_emerald, bevel=0.014, segs=2)
    add_box_u(bm, (0.0, 2.60, 2.78), (1.85, 0.036, 0.038), m_emerald, bevel=0.010, segs=2)
    # Luminária retangular fluorescente discreta no topo-direito
    add_box_u(bm, (2.25, 2.72, 2.83), (1.15, 0.10, 0.08), m_steel, bevel=0.008, segs=1)
    add_box_u(bm, (2.25, 2.69, 2.80), (1.02, 0.04, 0.06), m_cyan, bevel=0.006, segs=1)

    # 3) 2 Grandes Geladeiras Verticais de Vidro Iluminadas (Mat_CoolerCyan) encostadas no fundo (-X, +Z)
    bottle_mats = [m_s_coral, m_s_mint, m_s_must, m_s_blue]
    add_drink_cooler_u(bm, -2.02, 0.022, 2.48, m_steel, m_brushed, m_chrome, m_cyan, bottle_mats)
    add_drink_cooler_u(bm, -0.74, 0.022, 2.48, m_steel, m_brushed, m_chrome, m_cyan, list(reversed(bottle_mats)))

    # 4) Gôndola de madeira/metal de lanches e lámens à direita (+X)
    # Gôndola principal encostada no fundo-direita (X = +1.70, Z = +2.45) + Gôndola ilha à direita (X = +2.05, Z = +0.10)
    def add_snack_gondola(gx, gz, width, depth, height, yaw_deg=0.0):
        rad = math.radians(yaw_deg)
        rx, rz = math.cos(rad), -math.sin(rad)
        fx, fz = math.sin(rad), math.cos(rad)

        def p(lx, ly, lz):
            return (gx + rx * lx + fx * lz, 0.022 + ly, gz + rz * lx + fz * lz)

        # Base + painel traseiro + 2 montantes laterais de metal
        add_box_u(bm, p(0, 0.10, 0), (width, 0.20, depth), m_steel, bevel=0.012, segs=2, yaw_deg=yaw_deg)
        add_box_u(bm, p(0, height * 0.5, depth * 0.42), (width, height, 0.06), m_steel, bevel=0.010, segs=2, yaw_deg=yaw_deg)
        for sx in (-width * 0.47, width * 0.47):
            add_box_u(bm, p(sx, height * 0.5, 0), (0.06, height, depth * 0.92), m_steel, bevel=0.010, segs=2, yaw_deg=yaw_deg)
        # 4 prateleiras de madeira quente com copinhos de lámen e pacotes coloridos de salgadinho!
        s_mats = [m_s_coral, m_s_must, m_s_mint, m_s_blue, m_s_cream]
        num_shelves = 4 if height > 1.4 else 3
        for si in range(num_shelves):
            sy = 0.24 + si * ((height - 0.34) / max(1, num_shelves - 1))
            add_box_u(bm, p(0, sy, -0.02), (width - 0.08, 0.042, depth - 0.08), m_wood, bevel=0.008, segs=2, yaw_deg=yaw_deg)
            # Itens em fileira sobre a prateleira
            n_items = max(4, int(width / 0.26))
            for ii in range(n_items):
                ix = -width * 0.38 + (ii / max(1, n_items - 1)) * (width * 0.76)
                imat = s_mats[(si * 2 + ii) % len(s_mats)]
                if si % 2 == 0:
                    # Copinho de lámen cônico estilizado!
                    add_cyl_u(bm, p(ix, sy + 0.09, -0.05), 0.052, 0.068, 0.135, imat, segs=12, bevel=0.005)
                    add_cyl_u(bm, p(ix, sy + 0.162, -0.05), 0.070, 0.070, 0.014, m_cream, segs=12, bevel=0.003)
                else:
                    # Pacotinho de lanche / caixa de cereal
                    add_box_u(bm, p(ix, sy + 0.115, -0.04), (0.145, 0.185, 0.085), imat, bevel=0.014, segs=2, yaw_deg=yaw_deg)

    add_snack_gondola(1.78, 2.46, width=2.25, depth=0.64, height=1.78, yaw_deg=0.0)
    add_snack_gondola(2.58, -0.25, width=2.20, depth=0.64, height=1.42, yaw_deg=90.0)

    # 5) Balcão de atendimento na frente-esquerda (X = -1.05, Z = -0.35)
    #    Deixa espaço atrás do balcão em (-1.0, 0, +0.55) 100% LIVRE (Z = +0.05..+2.05)!
    cx_b, cz_b = -1.05, -0.35
    add_box_u(bm, (cx_b, 0.49, cz_b), (2.28, 0.94, 0.74), m_counter, bevel=0.018, segs=2)
    # Painel frontal ripado em madeira quente (charme Lo-Fi)
    for ri in range(11):
        rx = cx_b - 0.98 + ri * 0.196
        add_box_u(bm, (rx, 0.48, cz_b - 0.375), (0.11, 0.78, 0.03), m_wood, bevel=0.006, segs=1)
    # Tampo chanfrado claro do balcão (topo em Y = 1.00 m)
    add_box_u(bm, (cx_b, 0.98, cz_b), (2.36, 0.065, 0.82), m_cream, bevel=0.014, segs=2)
    # Retorno curto lateral do balcão à esquerda (-X = -2.18) fechando o cantinho sem bloquear o atendente
    add_box_u(bm, (-2.18, 0.49, 0.38), (0.52, 0.94, 0.82), m_counter, bevel=0.016, segs=2)
    add_box_u(bm, (-2.18, 0.98, 0.38), (0.58, 0.065, 0.88), m_cream, bevel=0.012, segs=2)

    # Caixa registradora retrô sobre o balcão (à esquerda)
    add_cash_register_u(bm, -1.58, 1.012, -0.32, yaw_deg=12.0,
                        m_body=m_steel, m_steel=m_brushed, m_cream=m_cream, m_glow=m_emerald)

    # Máquina de café quente estilizada sobre o balcão (à direita do balcão!)
    cfx, cfz = -0.32, -0.30
    add_box_u(bm, (cfx, 1.045, cfz), (0.48, 0.065, 0.36), m_steel, bevel=0.010, segs=2)
    add_box_u(bm, (cfx, 1.24, cfz + 0.08), (0.46, 0.38, 0.18), m_brushed, bevel=0.018, segs=2)
    add_box_u(bm, (cfx, 1.40, cfz - 0.04), (0.46, 0.11, 0.30), m_steel, bevel=0.014, segs=2)
    # Faixa de cobre + LED âmbar quente + 2 copinhos/jarras de café
    add_box_u(bm, (cfx, 1.40, cfz - 0.195), (0.38, 0.035, 0.018), m_copper, bevel=0.005, segs=1)
    add_box_u(bm, (cfx + 0.14, 1.43, cfz - 0.195), (0.04, 0.025, 0.02), m_amber, bevel=0.004, segs=1)
    for jx in (-0.11, 0.11):
        add_cyl_u(bm, (cfx + jx, 1.155, cfz - 0.07), 0.058, 0.048, 0.145, m_dwood, segs=14, bevel=0.006)
        add_cyl_u(bm, (cfx + jx, 1.235, cfz - 0.07), 0.052, 0.052, 0.024, m_cream, segs=12, bevel=0.004)
    # Pequeno expositor de doces/chocolates na frente do balcão
    add_box_u(bm, (-0.98, 1.07, -0.52), (0.44, 0.11, 0.18), m_dwood, bevel=0.010, segs=2)
    for di, dmat in enumerate((m_s_coral, m_s_must, m_s_mint)):
        add_box_u(bm, (-1.12 + di * 0.14, 1.13, -0.52), (0.10, 0.06, 0.12), dmat, bevel=0.006, segs=1)

    obj = finalize_mesh_object("Conveniencia24h_Diorama", bm, pal, smooth_angle_deg=38.0)
    snap_min_z_to_zero([obj])
    return [obj]


# =============================================================================
# 4. LOJA DE MÓVEIS & EQUIPAMENTOS — LojaMoveis_Diorama.fbx (7.0 x 6.2 x 3.1 m)
#    Piso tábuas madeira clara/quente + parede tijolo claro/madeira fundo (+Z) e esquerda (-X cutaway)
#    Prateleiras com caixas kraft, ferramentas estilizadas, mini-luminária de mesa, tapete enrolado
#    Balcão madeira + tampo latão + registradora (espaço atrás p/ lojista em -0.8, 0, +0.5!)
#    2 luminárias pendentes quentes + letreiro âmbar!
# =============================================================================
def build_loja_moveis():
    bm = bmesh.new()
    pal = MatPaletteHelper()

    m_plankA = pal.idx("Mat_PlankWarmA")
    m_plankB = pal.idx("Mat_PlankWarmB")
    m_lightw = pal.idx("Mat_LightWood")
    m_wood = pal.idx("Mat_WarmWood")
    m_dwood = pal.idx("Mat_DarkWood")
    m_lbrick = pal.idx("Mat_LightBrick")
    m_lbrick_a = pal.idx("Mat_LightBrickAccent")
    m_brass = pal.idx("Mat_Brass")
    m_copper = pal.idx("Mat_Copper")
    m_steel = pal.idx("Mat_DarkSteel")
    m_brushed = pal.idx("Mat_BrushedSteel")
    m_kraft = pal.idx("Mat_KraftCardboard")
    m_tape = pal.idx("Mat_TapeCream")
    m_tred = pal.idx("Mat_ToolRed")
    m_rug_teal = pal.idx("Mat_RugTeal")
    m_rug_ter = pal.idx("Mat_RugTerracotta")
    m_cream = pal.idx("Mat_CreamCeramic")
    m_amber = pal.idx("Mat_AmberGlow")
    m_slight = pal.idx("Mat_StringLightGlow")

    # 1) Piso de tábuas de madeira clara/quente (7.0 x 6.2 m, Y = 0.000..0.022 m)
    add_box_u(bm, (0.0, 0.010, 0.0), (7.00, 0.020, 6.20), m_dwood, bevel=0.008, segs=2)
    num_planks = 14
    pw = 6.76 / num_planks
    for i in range(num_planks):
        px = -3.38 + (i + 0.5) * pw
        pmat = m_plankA if (i % 2 == 0) else m_plankB
        add_box_u(bm, (px, 0.020, 0.0), (pw - 0.014, 0.007, 5.96), pmat, bevel=0.002, segs=1)
    # Tapete aconchegante no chão diante do balcão
    add_box_u(bm, (-0.35, 0.028, -1.78), (2.25, 0.014, 1.35), m_rug_teal, bevel=0.008, segs=2)
    add_box_u(bm, (-0.35, 0.030, -1.78), (1.92, 0.012, 1.04), m_cream, bevel=0.006, segs=1)
    add_box_u(bm, (-0.35, 0.032, -1.78), (1.68, 0.012, 0.82), m_rug_teal, bevel=0.006, segs=1)

    # 2) Parede de tijolo claro/madeira ao fundo (+Z) + parede esquerda (-X cutaway)
    # Fundo (+Z = +2.98, altura 3.10 m)
    add_box_u(bm, (0.0, 1.55, 2.98), (7.00, 3.10, 0.24), m_lbrick, bevel=0.018, segs=2)
    # Lambril de madeira quente na metade inferior + friso de madeira escura + rodapé
    add_box_u(bm, (0.0, 0.54, 2.845), (6.88, 1.04, 0.045), m_wood, bevel=0.010, segs=2)
    add_box_u(bm, (0.0, 1.08, 2.835), (6.92, 0.075, 0.065), m_dwood, bevel=0.010, segs=2)
    add_box_u(bm, (0.0, 0.10, 2.835), (6.92, 0.16, 0.06), m_dwood, bevel=0.008, segs=1)
    # Tijolinhos claros em relevo na parte superior da parede
    for bi, (bx, by) in enumerate([
        (-2.60, 1.58), (-2.34, 1.58), (-2.46, 1.72),
        (-1.45, 1.90), (-1.18, 1.90), (-1.32, 2.04),
        (0.25, 1.66), (0.52, 1.66), (0.38, 1.80),
        (2.45, 2.38), (2.72, 2.38), (2.58, 2.52),
    ]):
        add_box_u(bm, (bx, by, 2.855), (0.21, 0.085, 0.025), m_lbrick_a, bevel=0.007, segs=1)

    # Parede lateral esquerda (-X = -3.38) em recorte cutaway (canto alto no fundo + mureta-rodapé 0.44m na frente)
    add_box_u(bm, (-3.38, 1.55, 2.58), (0.24, 3.10, 1.04), m_lbrick, bevel=0.018, segs=2)
    add_box_u(bm, (-3.245, 0.54, 2.54), (0.045, 1.04, 0.90), m_wood, bevel=0.008, segs=1)
    add_box_u(bm, (-3.38, 0.22, -0.52), (0.24, 0.44, 5.16), m_wood, bevel=0.016, segs=2)
    add_box_u(bm, (-3.38, 0.45, -0.52), (0.26, 0.05, 5.18), m_dwood, bevel=0.010, segs=2)
    add_box_u(bm, (-3.24, 0.10, 0.0), (0.05, 0.16, 5.96), m_dwood, bevel=0.008, segs=1)

    # Letreiro âmbar acolhedor no topo da parede de fundo (+Z)
    add_box_u(bm, (-0.15, 2.56, 2.83), (2.40, 0.40, 0.09), m_dwood, bevel=0.016, segs=2)
    add_box_u(bm, (-0.15, 2.56, 2.785), (2.24, 0.28, 0.04), m_brass, bevel=0.010, segs=2)
    add_box_u(bm, (-0.15, 2.56, 2.765), (2.06, 0.20, 0.03), m_amber, bevel=0.008, segs=1)
    # Ícone geométrico de casinha em madeira escura no centro do letreiro (zero texto!)
    add_box_u(bm, (-0.15, 2.53, 2.742), (0.14, 0.10, 0.022), m_dwood, bevel=0.004, segs=1)
    add_box_u(bm, (-0.15, 2.60, 2.742), (0.13, 0.13, 0.022), m_dwood, bevel=0.004, segs=1, roll_z_deg=45.0)

    # Quadro pegboard de ferramentas na parede ao fundo-esquerda (X = -2.25, Y = 1.65)
    add_box_u(bm, (-2.25, 1.68, 2.83), (1.28, 0.88, 0.045), m_lightw, bevel=0.012, segs=2)
    add_box_u(bm, (-2.25, 1.68, 2.835), (1.34, 0.94, 0.03), m_dwood, bevel=0.010, segs=2)
    # Martelo, chave inglesa e serrote estilizados pendurados no pegboard!
    # Martelo
    add_box_u(bm, (-2.62, 1.60, 2.79), (0.045, 0.34, 0.032), m_wood, bevel=0.006, segs=1)
    add_box_u(bm, (-2.62, 1.78, 2.79), (0.18, 0.065, 0.045), m_steel, bevel=0.008, segs=2)
    # Chave inglesa
    add_box_u(bm, (-2.25, 1.66, 2.79), (0.055, 0.36, 0.025), m_brushed, bevel=0.006, segs=1)
    add_cyl_u(bm, (-2.25, 1.86, 2.79), 0.068, 0.068, 0.026, m_brushed, segs=12, bevel=0.004, pitch_x_deg=90.0)
    # Serrote
    add_box_u(bm, (-1.86, 1.68, 2.79), (0.13, 0.42, 0.016), m_brushed, bevel=0.004, segs=1)
    add_box_u(bm, (-1.86, 1.92, 2.785), (0.15, 0.11, 0.036), m_tred, bevel=0.008, segs=2)

    # 3) Prateleiras de exposição (ao fundo-direita + lateral direita +X!)
    def add_display_shelf(sx, sz, width, depth, height, yaw_deg=0.0, variant=0):
        rad = math.radians(yaw_deg)
        rx, rz = math.cos(rad), -math.sin(rad)
        fx, fz = math.sin(rad), math.cos(rad)

        def p(lx, ly, lz):
            return (sx + rx * lx + fx * lz, 0.022 + ly, sz + rz * lx + fz * lz)

        # 4 postes de aço escuro + 4 prateleiras de madeira clara
        for px_l in (-width * 0.46, width * 0.46):
            for pz_l in (-depth * 0.42, depth * 0.42):
                add_box_u(bm, p(px_l, height * 0.5, pz_l), (0.055, height, 0.055), m_steel, bevel=0.008, segs=2, yaw_deg=yaw_deg)
        ys = (0.18, 0.72, 1.26, 1.80)
        for sy in ys:
            add_box_u(bm, p(0, sy, 0), (width, 0.048, depth), m_lightw, bevel=0.009, segs=2, yaw_deg=yaw_deg)

        if variant == 0:
            # Caixas de papelão kraft com fita adesiva clara
            for bx, by, bw, bh, bd in [
                (-0.62, 0.36, 0.48, 0.32, 0.38),
                (-0.08, 0.33, 0.42, 0.26, 0.36),
                (0.55, 0.38, 0.52, 0.36, 0.40),
                (0.55, 0.89, 0.44, 0.30, 0.36),
                (-0.56, 1.44, 0.46, 0.32, 0.36),
            ]:
                add_box_u(bm, p(bx, by, 0.0), (bw, bh, bd), m_kraft, bevel=0.012, segs=2, yaw_deg=yaw_deg)
                add_box_u(bm, p(bx, by + bh * 0.5 + 0.004, 0.0), (bw + 0.008, 0.012, 0.075), m_tape, bevel=0.002, segs=1, yaw_deg=yaw_deg)
            # Caixa de ferramentas vermelha estilizada na prateleira do meio!
            add_box_u(bm, p(-0.52, 0.87, 0.0), (0.48, 0.24, 0.28), m_tred, bevel=0.016, segs=2, yaw_deg=yaw_deg)
            add_box_u(bm, p(-0.52, 1.02, 0.0), (0.24, 0.035, 0.035), m_brushed, bevel=0.006, segs=1, yaw_deg=yaw_deg)
            # Mini-luminária de mesa acesa em destaque na prateleira do meio!
            add_cyl_u(bm, p(0.06, 0.77, 0.0), 0.085, 0.075, 0.045, m_brass, segs=14, bevel=0.005)
            add_cyl_u(bm, p(0.06, 0.92, 0.0), 0.018, 0.016, 0.26, m_brass, segs=10, bevel=0.003)
            add_cyl_u(bm, p(0.06, 1.07, 0.0), 0.145, 0.095, 0.16, m_amber, segs=16, bevel=0.008)
            # Potes de cerâmica + latas de tinta no topo
            for ci, cmat in enumerate((m_cream, m_rug_teal, m_rug_ter)):
                add_cyl_u(bm, p(0.05 + ci * 0.24, 1.40, 0.0), 0.082, 0.082, 0.22, cmat, segs=14, bevel=0.006)
        else:
            # Prateleira lateral direita: mais caixas kraft, baldes/latas e blocos de madeira
            for bx, by, bw, bh, bd in [
                (-0.55, 0.36, 0.46, 0.32, 0.38),
                (0.08, 0.34, 0.44, 0.28, 0.38),
                (0.62, 0.36, 0.42, 0.32, 0.36),
                (-0.45, 0.89, 0.42, 0.28, 0.34),
                (0.45, 1.43, 0.46, 0.30, 0.36),
            ]:
                add_box_u(bm, p(bx, by, 0.0), (bw, bh, bd), m_kraft, bevel=0.012, segs=2, yaw_deg=yaw_deg)
                add_box_u(bm, p(bx, by + bh * 0.5 + 0.004, 0.0), (bw + 0.008, 0.012, 0.07), m_tape, bevel=0.002, segs=1, yaw_deg=yaw_deg)
            for li, lmat in enumerate((m_brushed, m_tred, m_brass)):
                add_cyl_u(bm, p(0.18 + li * 0.22, 0.86, 0.0), 0.085, 0.085, 0.22, lmat, segs=14, bevel=0.006)
            # Mini-luminária extra no topo
            add_cyl_u(bm, p(-0.36, 1.32, 0.0), 0.075, 0.065, 0.04, m_copper, segs=12, bevel=0.004)
            add_cyl_u(bm, p(-0.36, 1.48, 0.0), 0.13, 0.08, 0.16, m_slight, segs=14, bevel=0.008)

    add_display_shelf(1.70, 2.50, width=2.25, depth=0.58, height=1.95, yaw_deg=0.0, variant=0)
    add_display_shelf(2.96, 0.55, width=2.05, depth=0.58, height=1.95, yaw_deg=90.0, variant=1)

    # 4) Tapetes enrolados em pé num cesto/expositor de madeira (à direita-frente, X = +2.55, Z = -1.45)!
    rx_t, rz_t = 2.55, -1.45
    add_box_u(bm, (rx_t, 0.32, rz_t), (0.68, 0.58, 0.62), m_wood, bevel=0.016, segs=2, yaw_deg=-12.0)
    add_box_u(bm, (rx_t, 0.59, rz_t), (0.72, 0.055, 0.66), m_dwood, bevel=0.010, segs=2, yaw_deg=-12.0)
    # 3 rolos de tapete (terracota, azul-petróleo e creme) saindo do expositor com leve inclinação!
    add_cyl_u(bm, (rx_t - 0.14, 0.78, rz_t + 0.08), 0.12, 0.12, 1.32, m_rug_ter, segs=18, bevel=0.012, roll_z_deg=6.0)
    add_cyl_u(bm, (rx_t + 0.12, 0.74, rz_t - 0.06), 0.115, 0.115, 1.24, m_rug_teal, segs=18, bevel=0.012, pitch_x_deg=-7.0)
    add_cyl_u(bm, (rx_t - 0.02, 0.68, rz_t - 0.14), 0.095, 0.095, 1.12, m_cream, segs=16, bevel=0.010, roll_z_deg=-5.0)

    # Banquinho de exposição / peça de mobília à venda na frente-direita (X = +1.45, Z = -1.75)
    add_cyl_u(bm, (1.45, 0.54, -1.75), 0.24, 0.24, 0.05, m_lightw, segs=18, bevel=0.008)
    for lx in (-0.14, 0.14):
        for lz in (-0.14, 0.14):
            add_cyl_u(bm, (1.45 + lx, 0.27, -1.75 + lz), 0.024, 0.020, 0.52, m_dwood, segs=10, bevel=0.004)

    # 5) Balcão de madeira com tampo de latão e registradora retrô
    #    Espaço atrás do balcão em (-0.8, 0, +0.5) 100% LIVRE para o lojista!
    bx, bz = -0.82, -0.34
    add_box_u(bm, (bx, 0.48, bz), (2.22, 0.92, 0.76), m_wood, bevel=0.018, segs=2)
    # Moldura frontal com 3 painéis rebaixados em madeira clara
    for pi in (-1, 0, 1):
        add_box_u(bm, (bx + pi * 0.68, 0.48, bz - 0.382), (0.54, 0.68, 0.032), m_lightw, bevel=0.010, segs=2)
    # Tampo espesso de latão escovado chanfrado! (topo em Y = 1.00 m)
    add_box_u(bm, (bx, 0.97, bz), (2.34, 0.068, 0.84), m_brass, bevel=0.016, segs=2)

    # Caixa registradora retrô em cima do balcão
    add_cash_register_u(bm, -1.35, 1.004, -0.32, yaw_deg=10.0,
                        m_body=m_dwood, m_steel=m_brass, m_cream=m_cream, m_glow=m_amber)
    # Catálogo/bloco de amostras + abajur de balcão aconchegante no lado direito do balcão
    add_box_u(bm, (-0.36, 1.028, -0.36), (0.34, 0.042, 0.26), m_cream, bevel=0.006, segs=1, yaw_deg=-12.0)
    add_cyl_u(bm, (0.04, 1.028, -0.26), 0.075, 0.068, 0.04, m_copper, segs=14, bevel=0.004)
    add_cyl_u(bm, (0.04, 1.17, -0.26), 0.015, 0.015, 0.26, m_brass, segs=10, bevel=0.002)
    add_cyl_u(bm, (0.04, 1.32, -0.26), 0.135, 0.085, 0.15, m_slight, segs=16, bevel=0.008)

    # 6) 2 Luminárias pendentes quentes (em braços industriais acima do letreiro saindo da parede de fundo +Z!)
    for lx in (-0.95, 0.95):
        # Braço horizontal saindo do alto da parede de fundo em Y = 2.98 até Z = +0.05 (sobre o balcão e corredor!)
        add_tube_u(bm, [(lx, 2.98, 2.86), (lx, 2.98, 0.05), (lx, 2.66, 0.05)], 0.022, m_steel, segs=10)
        add_box_u(bm, (lx, 2.98, 2.85), (0.14, 0.14, 0.04), m_brass, bevel=0.006, segs=1)
        # Cúpula cônica de cobre + bulbo luminoso quente (Y = 2.48 m)
        add_cyl_u(bm, (lx, 2.58, 0.05), 0.24, 0.065, 0.18, m_copper, segs=20, bevel=0.008)
        add_ellipsoid_u(bm, (lx, 2.48, 0.05), (0.085, 0.075, 0.085), m_slight, u_segs=14, v_segs=10)

    obj = finalize_mesh_object("LojaMoveis_Diorama", bm, pal, smooth_angle_deg=38.0)
    snap_min_z_to_zero([obj])
    return [obj]


# =============================================================================
# 5. PONTO UNDERGROUND — PontoUnderground_Diorama.fbx (7.0 x 6.2 x 3.1 m)
#    Piso concreto polido + paredes concreto escuro com canos de cobre + porta blindada c/ grade (+Z)
#    Vitrine/balcão iluminado com 3 tubos/potes luminosos das 3 Cepas (esmeralda, roxo, âmbar)
#    Prateleira escura com caixas seladas e frascos botânicos
#    Lâmpada pendente verde-esmeralda industrial + faixa neon violeta discreta
#    Espaço atrás do balcão em (0.0, 0, +0.8) 100% LIVRE para o contato underground!
# =============================================================================
def build_ponto_underground():
    bm = bmesh.new()
    pal = MatPaletteHelper()

    m_concA = pal.idx("Mat_PolishedConcrete")
    m_concB = pal.idx("Mat_PolishedConcreteB")
    m_dconc = pal.idx("Mat_DarkConcrete")
    m_dconc_t = pal.idx("Mat_DarkConcreteTrim")
    m_steel = pal.idx("Mat_DarkSteel")
    m_armor = pal.idx("Mat_ArmorSteel")
    m_brushed = pal.idx("Mat_BrushedSteel")
    m_copper = pal.idx("Mat_Copper")
    m_brass = pal.idx("Mat_Brass")
    m_rubber = pal.idx("Mat_MatRubber")
    m_crate = pal.idx("Mat_CrateDark")
    m_glass = pal.idx("Mat_GlassDark")
    m_neon_v = pal.idx("Mat_NeonViolet")
    m_emerald = pal.idx("Mat_NeonEmerald")
    m_s_em = pal.idx("Mat_StrainEmerald")
    m_s_pu = pal.idx("Mat_StrainPurple")
    m_s_am = pal.idx("Mat_StrainAmber")
    m_lred = pal.idx("Mat_LedRed")

    # 1) Piso de concreto polido (7.0 x 6.2 m, Y = 0.000..0.022 m) em lajes grandes chanfradas
    add_box_u(bm, (0.0, 0.010, 0.0), (7.00, 0.020, 6.20), m_concB, bevel=0.008, segs=2)
    for ix in range(4):
        for iz in range(4):
            tx = -2.55 + ix * 1.70
            tz = -2.25 + iz * 1.50
            cmat = m_concA if ((ix + iz) % 2 == 0) else m_concB
            add_box_u(bm, (tx, 0.020, tz), (1.66, 0.006, 1.46), cmat, bevel=0.003, segs=1)
    # Grelha metálica de dreno no chão (frente direita)
    add_box_u(bm, (1.55, 0.024, -2.05), (1.20, 0.008, 0.28), m_steel, bevel=0.004, segs=1)
    for gi in range(9):
        add_box_u(bm, (1.03 + gi * 0.13, 0.028, -2.05), (0.04, 0.006, 0.22), m_brushed, bevel=0.002, segs=1)
    # Tapete emborrachado escuro no chão da área do contato (0.0, 0, +0.8)
    add_box_u(bm, (0.0, 0.026, 0.90), (1.85, 0.008, 0.95), m_rubber, bevel=0.004, segs=1)

    # 2) Paredes de concreto escuro: Fundo (+Z = +2.98) + Lateral Direita (+X = +3.38, fundo da câmera 45°!)
    #    + Mureta-rodapé cutaway baixa à esquerda (-X = -3.38)
    add_box_u(bm, (0.0, 1.55, 2.98), (7.00, 3.10, 0.24), m_dconc, bevel=0.018, segs=2)
    add_box_u(bm, (3.38, 1.55, 0.0), (0.24, 3.10, 6.20), m_dconc, bevel=0.018, segs=2)
    # Rodapé + colunas estruturais de bunker industrial
    add_box_u(bm, (0.0, 0.14, 2.84), (6.92, 0.24, 0.06), m_dconc_t, bevel=0.010, segs=1)
    add_box_u(bm, (3.24, 0.14, 0.0), (0.06, 0.24, 6.08), m_dconc_t, bevel=0.010, segs=1)
    for px in (-3.32, -0.45, 3.30):
        add_box_u(bm, (px, 1.55, 2.88), (0.30, 3.08, 0.30), m_dconc_t, bevel=0.016, segs=2)
    add_box_u(bm, (3.30, 1.55, -2.96), (0.30, 3.08, 0.28), m_dconc_t, bevel=0.016, segs=2)
    # Rodapé cutaway baixo na lateral esquerda (-X)
    add_box_u(bm, (-3.38, 0.20, -0.10), (0.24, 0.40, 5.96), m_dconc, bevel=0.014, segs=2)
    add_box_u(bm, (-3.38, 0.41, -0.10), (0.26, 0.045, 5.98), m_steel, bevel=0.008, segs=1)

    # 3) Porta blindada de aço com grade ao fundo (X = -1.90, Z = +2.84)
    dx = -1.90
    # Marco pesado de aço com rebites de latão
    add_box_u(bm, (dx, 1.18, 2.86), (1.30, 2.32, 0.16), m_steel, bevel=0.016, segs=2)
    # Folha blindada principal + reforços horizontais
    add_box_u(bm, (dx, 1.16, 2.83), (1.10, 2.18, 0.09), m_armor, bevel=0.014, segs=2)
    for hy in (0.45, 1.12, 1.98):
        add_box_u(bm, (dx, hy, 2.775), (1.02, 0.09, 0.035), m_steel, bevel=0.008, segs=2)
    # Janelinha superior da porta blindada com 4 barras de grade metálica!
    add_box_u(bm, (dx, 1.58, 2.78), (0.62, 0.44, 0.05), m_steel, bevel=0.010, segs=2)
    add_box_u(bm, (dx, 1.58, 2.795), (0.52, 0.34, 0.03), m_glass, bevel=0.005, segs=1)
    for gx in (-0.18, -0.06, 0.06, 0.18):
        add_cyl_u(bm, (dx + gx, 1.58, 2.755), 0.014, 0.014, 0.38, m_brushed, segs=8, bevel=0.002)
    # Volante/trava circular de porta blindada + luz vermelha de tranca acima
    add_cyl_u(bm, (dx + 0.30, 1.08, 2.74), 0.135, 0.135, 0.032, m_brushed, segs=16, bevel=0.006, pitch_x_deg=90.0)
    add_cyl_u(bm, (dx + 0.30, 1.08, 2.725), 0.045, 0.045, 0.045, m_brass, segs=12, bevel=0.005, pitch_x_deg=90.0)
    add_box_u(bm, (dx, 2.46, 2.82), (0.18, 0.10, 0.09), m_steel, bevel=0.008, segs=1)
    add_ellipsoid_u(bm, (dx, 2.46, 2.77), (0.045, 0.035, 0.035), m_lred, u_segs=10, v_segs=8)

    # 4) Canos de cobre industriais correndo pelas paredes de fundo e direita (+X)
    add_tube_u(bm, [(-3.08, 0.10, 2.80), (-3.08, 2.76, 2.80), (-2.90, 2.84, 2.80), (3.18, 2.84, 2.80), (3.18, 2.84, -2.75)],
               0.042, m_copper, segs=10)
    add_tube_u(bm, [(-0.22, 0.10, 2.81), (-0.22, 2.50, 2.81), (3.18, 2.50, 2.81), (3.18, 2.50, -2.75)],
               0.032, m_copper, segs=10)
    # Válvula/manômetro de latão nos canos
    add_cyl_u(bm, (-0.22, 1.56, 2.74), 0.072, 0.072, 0.04, m_brass, segs=14, bevel=0.005, pitch_x_deg=90.0)

    # Faixa neon violeta discreta na parede de fundo (+Z), afastada da haste da luminária central
    add_box_u(bm, (1.45, 2.66, 2.82), (2.15, 0.12, 0.06), m_steel, bevel=0.008, segs=1)
    add_box_u(bm, (1.45, 2.66, 2.785), (1.96, 0.042, 0.036), m_neon_v, bevel=0.010, segs=2)

    # 5) Vitrine/balcão iluminado com 3 tubos/potes luminosos das 3 Cepas!
    #    Posicionado em X = 0.0, Z = -0.18 -> deixa (0.0, 0, +0.8) 100% LIVRE atrás do balcão!
    vx, vz = 0.0, -0.18
    # Base pesada de aço escuro + concreto com frisos de cobre
    add_box_u(bm, (vx, 0.44, vz), (2.46, 0.84, 0.84), m_steel, bevel=0.020, segs=2)
    add_box_u(bm, (vx, 0.44, vz - 0.422), (2.18, 0.56, 0.03), m_armor, bevel=0.012, segs=2)
    add_box_u(bm, (vx, 0.84, vz), (2.54, 0.065, 0.90), m_dconc_t, bevel=0.014, segs=2)
    add_box_u(bm, (vx, 0.76, vz - 0.435), (2.26, 0.026, 0.026), m_copper, bevel=0.005, segs=1)

    # Moldura metálica aberta da vitrine superior (para os 3 tubos brilharem 100% visíveis!)
    vit_y0, vit_y1 = 0.87, 1.48
    for px_l in (-1.08, 1.08):
        for pz_l in (-0.34, 0.34):
            add_cyl_u(bm, (vx + px_l, (vit_y0 + vit_y1) * 0.5, vz + pz_l), 0.022, 0.022, vit_y1 - vit_y0, m_brass, segs=10, bevel=0.003)
    # Aro superior fino da vitrine
    add_box_u(bm, (vx, vit_y1, vz - 0.34), (2.22, 0.036, 0.036), m_brass, bevel=0.006, segs=1)
    add_box_u(bm, (vx, vit_y1, vz + 0.34), (2.22, 0.036, 0.036), m_brass, bevel=0.006, segs=1)
    add_box_u(bm, (vx - 1.08, vit_y1, vz), (0.036, 0.036, 0.72), m_brass, bevel=0.006, segs=1)
    add_box_u(bm, (vx + 1.08, vit_y1, vz), (0.036, 0.036, 0.72), m_brass, bevel=0.006, segs=1)

    # OS 3 TUBOS / POTES LUMINOSOS DAS 3 CEPAS (Verde-Esmeralda, Roxo-Névoa, Âmbar-Dourado)!
    strains = [
        (-0.68, m_s_em),  # Cepa 1: Verde-Esmeralda
        (0.00,  m_s_pu),  # Cepa 2: Roxo-Névoa
        (0.68,  m_s_am),  # Cepa 3: Âmbar-Dourado
    ]
    for sx, smat in strains:
        # Pedestal de cobre/latão + tubo luminoso central + tampa superior + anéis de contenção!
        add_cyl_u(bm, (vx + sx, 0.915, vz), 0.165, 0.150, 0.075, m_brass, segs=18, bevel=0.008)
        add_cyl_u(bm, (vx + sx, 1.16, vz), 0.125, 0.125, 0.42, smat, segs=18, bevel=0.010)
        # Anéis metálicos externos de cápsula científica
        for ry in (1.03, 1.29):
            add_cyl_u(bm, (vx + sx, ry, vz), 0.142, 0.142, 0.022, m_copper, segs=18, bevel=0.004)
        # Tampa superior de latão com válvula
        add_cyl_u(bm, (vx + sx, 1.395, vz), 0.155, 0.135, 0.055, m_brass, segs=18, bevel=0.008)
        add_cyl_u(bm, (vx + sx, 1.44, vz), 0.045, 0.035, 0.04, m_copper, segs=12, bevel=0.004)

    # 6) Prateleira escura à direita (+X) e fundo-direita com caixas seladas e frascos botânicos!
    def add_underground_rack(rx, rz, width, depth, height, yaw_deg=0.0):
        rad = math.radians(yaw_deg)
        r_x, r_z = math.cos(rad), -math.sin(rad)
        f_x, f_z = math.sin(rad), math.cos(rad)

        def p(lx, ly, lz):
            return (rx + r_x * lx + f_x * lz, 0.022 + ly, rz + r_z * lx + f_z * lz)

        for px_l in (-width * 0.46, width * 0.46):
            for pz_l in (-depth * 0.42, depth * 0.42):
                add_box_u(bm, p(px_l, height * 0.5, pz_l), (0.055, height, 0.055), m_steel, bevel=0.008, segs=2, yaw_deg=yaw_deg)
        for sy in (0.18, 0.72, 1.26, 1.80):
            add_box_u(bm, p(0, sy, 0), (width, 0.044, depth), m_armor, bevel=0.008, segs=2, yaw_deg=yaw_deg)

        # Caixas seladas herméticas com travas de latão
        for bx, by, bw, bh, bd in [
            (-0.48, 0.35, 0.48, 0.28, 0.38),
            (0.16, 0.37, 0.54, 0.32, 0.40),
            (-0.42, 0.87, 0.44, 0.25, 0.34),
            (0.38, 1.42, 0.48, 0.28, 0.36),
        ]:
            add_box_u(bm, p(bx, by, 0.0), (bw, bh, bd), m_crate, bevel=0.014, segs=2, yaw_deg=yaw_deg)
            add_box_u(bm, p(bx, by + bh * 0.34, 0.0), (bw + 0.02, 0.045, bd + 0.02), m_steel, bevel=0.006, segs=1, yaw_deg=yaw_deg)
            for cl in (-bw * 0.28, bw * 0.28):
                add_box_u(bm, p(bx + cl, by + bh * 0.22, -bd * 0.51), (0.045, 0.08, 0.025), m_brass, bevel=0.004, segs=1, yaw_deg=yaw_deg)

        # Frascos botânicos brilhantes das 3 cepas nas prateleiras
        for fi, fmat in enumerate((m_s_em, m_s_pu, m_s_am, m_s_em)):
            fx = 0.02 + fi * 0.20
            add_cyl_u(bm, p(fx, 0.84, -0.02), 0.055, 0.052, 0.18, fmat, segs=12, bevel=0.006)
            add_cyl_u(bm, p(fx, 0.945, -0.02), 0.040, 0.040, 0.032, m_copper, segs=10, bevel=0.004)
        for fi, fmat in enumerate((m_s_am, m_s_em, m_s_pu)):
            fx = -0.58 + fi * 0.24
            add_cyl_u(bm, p(fx, 1.39, 0.0), 0.062, 0.058, 0.21, fmat, segs=12, bevel=0.006)
            add_cyl_u(bm, p(fx, 1.51, 0.0), 0.046, 0.046, 0.034, m_brass, segs=10, bevel=0.004)

    add_underground_rack(1.75, 2.50, width=1.95, depth=0.58, height=1.96, yaw_deg=0.0)
    add_underground_rack(2.90, 0.25, width=2.15, depth=0.58, height=1.96, yaw_deg=90.0)

    # Caixa de transporte selada no chão à esquerda-frente (X = -2.45, Z = -1.25) dando peso de esconderijo clandestino
    add_box_u(bm, (-2.45, 0.26, -1.25), (0.86, 0.46, 0.56), m_crate, bevel=0.018, segs=2, yaw_deg=16.0)
    add_box_u(bm, (-2.45, 0.46, -1.25), (0.90, 0.08, 0.60), m_steel, bevel=0.012, segs=2, yaw_deg=16.0)
    add_box_u(bm, (-2.42, 0.62, -1.28), (0.56, 0.24, 0.38), m_armor, bevel=0.014, segs=2, yaw_deg=-8.0)

    # 7) Lâmpada pendente verde-esmeralda industrial (em braço metálico saindo da parede de fundo +Z sobre a vitrine!)
    add_tube_u(bm, [(0.0, 2.98, 2.86), (0.0, 2.98, -0.18), (0.0, 2.68, -0.18)], 0.026, m_steel, segs=10)
    add_box_u(bm, (0.0, 2.98, 2.85), (0.18, 0.18, 0.05), m_armor, bevel=0.008, segs=1)
    # Cúpula industrial chanfrada verde-escura/aço + difusor luminoso verde-esmeralda (Mat_NeonEmerald)
    add_cyl_u(bm, (0.0, 2.58, -0.18), 0.34, 0.095, 0.22, m_steel, segs=20, bevel=0.010)
    add_cyl_u(bm, (0.0, 2.64, -0.18), 0.22, 0.12, 0.06, m_copper, segs=18, bevel=0.006)
    add_ellipsoid_u(bm, (0.0, 2.46, -0.18), (0.145, 0.085, 0.145), m_emerald, u_segs=16, v_segs=10)

    obj = finalize_mesh_object("PontoUnderground_Diorama", bm, pal, smooth_angle_deg=38.0)
    snap_min_z_to_zero([obj])
    return [obj]


# =============================================================================
# EXPORTAÇÃO FBX, MEDIÇÃO E VALIDAÇÃO ROUND-TRIP (IDÊNTICA ÀS LEVAS 1 E 2)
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
    # Dimensões convertidas para Unity (X = larg, Y = alt, Z = prof)
    return {
        "min_blender": [round(min_co.x, 4), round(min_co.y, 4), round(min_co.z, 4)],
        "max_blender": [round(max_co.x, 4), round(max_co.y, 4), round(max_co.z, 4)],
        "min_unity":   [round(-max_co.x, 4), round(min_co.z, 4), round(-max_co.y, 4)],
        "max_unity":   [round(-min_co.x, 4), round(max_co.z, 4), round(-min_co.y, 4)],
        "dims_unity_xyz_m": [round(dims.x, 4), round(dims.z, 4), round(dims.y, 4)],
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


def validate_fbx_roundtrip(filepath):
    clear_scene()
    bpy.ops.import_scene.fbx(filepath=filepath)
    imported = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    stats = measure_objects(imported)
    return {
        "imported_count": len(imported),
        "stats_after_import": stats,
        "materials_count": len({m.name for o in imported for m in o.data.materials if m is not None}),
    }


# =============================================================================
# ESTÚDIO DE PRÉVIA LO-FI (EEVEE NEXT) + CÂMERA EM COORDENADAS UNITY EXATAS!
# =============================================================================
def setup_diorama_studio(scene, width=760, height=560, accent_lights=None):
    scene.render.engine = "BLENDER_EEVEE_NEXT"
    scene.eevee.taa_render_samples = 24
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
    scene.view_settings.exposure = 0.25

    world = bpy.data.worlds.new("LoFiExtPreviewWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = hex_lin("#141320")
    bg.inputs["Strength"].default_value = 0.45

    # 1) Key Light suave vinda do lado da câmera isométrica (-X, +Y, -Z Unity)
    def add_area_u(name, pos_u, target_u, energy, color, size):
        ld = bpy.data.lights.new(name, type="AREA")
        ld.energy = energy
        ld.color = color
        ld.size = size
        lo = bpy.data.objects.new(name, ld)
        lo.location = u2b(*pos_u)
        lo.rotation_euler = (u2b(*target_u) - lo.location).to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(lo)

    add_area_u("KeyWarm", (-6.0, 7.5, -6.5), (0.0, 0.8, 0.5), 1150.0, (1.0, 0.84, 0.64), 5.5)
    add_area_u("FillCool", (6.5, 5.5, -5.5), (0.0, 0.7, 0.4), 520.0, (0.58, 0.72, 1.0), 6.0)
    add_area_u("RimViolet", (-2.0, 6.2, 6.5), (0.0, 1.0, 0.0), 650.0, (0.76, 0.46, 1.0), 5.0)

    # Luzes pontuais temáticas do próprio cenário (para mostrar o mood real!)
    if accent_lights:
        for i, (pos_u, energy, color) in enumerate(accent_lights):
            pd = bpy.data.lights.new(f"Accent_{i}", type="POINT")
            pd.energy = energy
            pd.color = color
            pd.shadow_soft_size = 0.35
            po = bpy.data.objects.new(f"Accent_{i}", pd)
            po.location = u2b(*pos_u)
            scene.collection.objects.link(po)

    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.lens = 52.0
    cam_obj = bpy.data.objects.new("PreviewCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj
    return cam_obj


def aim_camera_unity(cam_obj, cam_pos_u, target_u, lens=52.0):
    cam_obj.data.lens = lens
    cam_obj.location = u2b(*cam_pos_u)
    cam_obj.rotation_euler = (u2b(*target_u) - cam_obj.location).to_track_quat("-Z", "Y").to_euler()


def import_ref_fbx_at_unity(fbx_name, pos_u, yaw_deg=0.0):
    """Importa um FBX já pronto (FoodTruck ou Avatar) apenas na prévia para validar escala/encaixe!"""
    path = os.path.join(OUT_MODELS_DIR, fbx_name + ".fbx")
    if not os.path.exists(path):
        return []
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new_objs = [o for o in bpy.context.scene.objects if o not in before]
    pos_b = u2b(*pos_u)
    for o in new_objs:
        if o.parent is None:
            o.location += pos_b
            o.rotation_euler.z += math.radians(-yaw_deg)
    return new_objs


def render_to_rgba_array(scene, tmp_path):
    scene.render.filepath = tmp_path
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(tmp_path)
    w, h = img.size[0], img.size[1]
    arr = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(arr)
    bpy.data.images.remove(img)
    return arr.reshape((h, w, 4))


def save_grid_image(tiles_rgba, cols, rows, out_path, gap=10):
    th, tw, _ = tiles_rgba[0].shape
    out_w = cols * tw + (cols + 1) * gap
    out_h = rows * th + (rows + 1) * gap
    canvas = np.zeros((out_h, out_w, 4), dtype=np.float32)
    canvas[:, :, 0] = 0.045
    canvas[:, :, 1] = 0.040
    canvas[:, :, 2] = 0.068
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
# PIPELINE PRINCIPAL
# =============================================================================
DIORAMAS_DEF = [
    (
        "BecoChuvoso_Diorama",
        build_beco_chuvoso,
        [
            ((1.50, 2.70, 0.95), 420.0, (1.0, 0.68, 0.28)),    # Poste sódio âmbar
            ((-1.30, 2.40, 2.10), 260.0, (0.76, 0.28, 1.0)),   # Neon violeta
        ],
        [("AvatarAlquimista_LoFi", (0.40, 0.022, 0.80), 205.0)],
    ),
    (
        "PracaNoturna_Diorama",
        build_praca_noturna,
        [
            ((0.0, 2.65, 0.40), 460.0, (1.0, 0.78, 0.42)),     # Cordão de luzinhas quentes
            ((2.10, 1.40, -0.80), 180.0, (1.0, 0.72, 0.34)),   # Lanterninhas bistrô
        ],
        [
            ("FoodTruck_LoFi", (0.20, 0.022, 2.10), 180.0),
            ("AvatarAlquimista_LoFi", (0.20, 0.022, -0.20), 185.0),
        ],
    ),
    (
        "Conveniencia24h_Diorama",
        build_conveniencia_24h,
        [
            ((-1.40, 1.75, 1.75), 340.0, (0.45, 0.88, 1.0)),   # Brilho das geladeiras ciano
            ((0.20, 2.55, 1.40), 320.0, (0.58, 1.0, 0.76)),    # Neon verde-esmeralda
        ],
        [("AvatarAlquimista_LoFi", (-1.00, 0.022, 0.55), 180.0)],
    ),
    (
        "LojaMoveis_Diorama",
        build_loja_moveis,
        [
            ((-0.95, 2.25, 0.05), 360.0, (1.0, 0.78, 0.46)),   # Pendente quente E
            ((0.95, 2.25, 0.05), 360.0, (1.0, 0.78, 0.46)),    # Pendente quente D
        ],
        [("AvatarAlquimista_LoFi", (-0.80, 0.022, 0.50), 180.0)],
    ),
    (
        "PontoUnderground_Diorama",
        build_ponto_underground,
        [
            ((0.00, 2.25, -0.18), 380.0, (0.32, 1.0, 0.62)),   # Pendente verde-esmeralda sobre vitrine
            ((1.45, 2.40, 2.10), 220.0, (0.76, 0.32, 1.0)),    # Neon violeta discreto
        ],
        [("AvatarAlquimista_LoFi", (0.00, 0.022, 0.80), 180.0)],
    ),
]


def main():
    report = {}
    tiles_iso_with_refs = {}
    tiles_front_clean = {}
    tmp_render = os.path.join(OUT_PREVIEWS_DIR, "_tmp_ext_tile.png")

    for name, builder_fn, accent_lights, ref_props in DIORAMAS_DEF:
        clear_scene()
        objs = builder_fn()
        stats = measure_objects(objs)

        fbx_path = os.path.join(OUT_MODELS_DIR, name + ".fbx")
        export_fbx(objs, fbx_path)

        # Render 1: Vista Limpa 3/4 Frontal-Direita (sem réguas, para validar áreas livres e detalhes internos!)
        is_grid2 = name in ("LojaMoveis_Diorama", "PontoUnderground_Diorama")
        rw, rh = (860, 600) if is_grid2 else (740, 540)
        cam = setup_diorama_studio(bpy.context.scene, width=rw, height=rh, accent_lights=accent_lights)
        aim_camera_unity(cam, cam_pos_u=(3.8, 6.2, -10.8), target_u=(0.0, 0.85, 0.35), lens=44.0)
        tiles_front_clean[name] = render_to_rgba_array(bpy.context.scene, tmp_render)

        # Render 2: Câmera Isométrica EXATA da Unity (Yaw 45° de (-X, +Y, -Z) -> (+X, 0, +Z)) COM réguas vivas (Avatares / FoodTruck)!
        for ref_name, pos_u, yaw_deg in ref_props:
            import_ref_fbx_at_unity(ref_name, pos_u, yaw_deg=yaw_deg)
        aim_camera_unity(cam, cam_pos_u=(-9.8, 9.4, -9.8), target_u=(0.0, 0.85, 0.25), lens=50.0)
        tiles_iso_with_refs[name] = render_to_rgba_array(bpy.context.scene, tmp_render)

        # Validação round-trip reimportando o FBX exportado
        rt = validate_fbx_roundtrip(fbx_path)
        report[name] = {
            "fbx": fbx_path,
            "stats": stats,
            "roundtrip": rt,
        }
        print(
            f"[OK] {name}.fbx | Unity Dims (X,Y,Z): {stats['dims_unity_xyz_m']} m | "
            f"Unity MinY: {stats['min_unity'][1]} | Tris: {stats['tris']} | "
            f"RoundTrip: {rt['imported_count']} obj, {rt['materials_count']} mats"
        )

    # Grade 1: Ext_01_Beco_Praca_Conv.png (3 colunas x 2 linhas)
    #   Linha 1: Câmera Isométrica Unity (COM Food-Truck e Avatares para provar encaixe/folga!)
    #   Linha 2: Vista Frontal 3/4 limpa (SEM réguas, destacando detalhes e áreas abertas!)
    save_grid_image(
        [
            tiles_iso_with_refs["BecoChuvoso_Diorama"],
            tiles_iso_with_refs["PracaNoturna_Diorama"],
            tiles_iso_with_refs["Conveniencia24h_Diorama"],
            tiles_front_clean["BecoChuvoso_Diorama"],
            tiles_front_clean["PracaNoturna_Diorama"],
            tiles_front_clean["Conveniencia24h_Diorama"],
        ],
        cols=3,
        rows=2,
        out_path=os.path.join(OUT_PREVIEWS_DIR, "Ext_01_Beco_Praca_Conv.png"),
    )

    # Grade 2: Ext_02_LojaMoveis_Underground.png (2 colunas x 2 linhas)
    save_grid_image(
        [
            tiles_iso_with_refs["LojaMoveis_Diorama"],
            tiles_iso_with_refs["PontoUnderground_Diorama"],
            tiles_front_clean["LojaMoveis_Diorama"],
            tiles_front_clean["PontoUnderground_Diorama"],
        ],
        cols=2,
        rows=2,
        out_path=os.path.join(OUT_PREVIEWS_DIR, "Ext_02_LojaMoveis_Underground.png"),
    )

    if os.path.exists(tmp_render):
        os.remove(tmp_render)

    report_path = os.path.join(OUT_PREVIEWS_DIR, "relatorio_dioramas_externos.json")
    with open(report_path, "w", encoding="utf-8") as f:
        json.dump(report, f, indent=2, ensure_ascii=False)
    print(f"\n[CONCLUIDO] 5 Dioramas Externos + 2 Grades PNG gerados! Relatorio: {report_path}")


if __name__ == "__main__":
    main()
