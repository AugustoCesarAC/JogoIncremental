# -*- coding: utf-8 -*-
"""
Recortador de folhas 2K geradas pelo Google Flow em icones PNG 256x256 RGBA transparentes.
Usa floodfill a partir das bordas de cada celula, anti-aliasing suave na borda,
descontaminacao de cor de fundo (zero halo escuro) e redimensionamento com alfa pre-multiplicado.

Uso:
  python Tools/Blender/recortar_icones_flow.py
"""

import os
from collections import deque
import numpy as np
from PIL import Image

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
OUT_ICONS_DIR = os.path.join(PROJECT_ROOT, "Assets", "_Game", "Resources", "UI", "Icons")
OUT_PREVIEWS_DIR = os.path.join(SCRIPT_DIR, "Previas")
DOWNLOADS_DIR = r"C:\Users\acsil\Downloads"

PHONE_APPS_SHEET = os.path.join(DOWNLOADS_DIR, "Flow_Icons_PhoneApps_535bec5f_2K.jpg")
PHONE_APPS_GRID = (4, 3)
PHONE_APPS_NAMES = [
    # Row 0
    "icon_app_orders.png",
    "icon_app_products.png",
    "icon_app_shops.png",
    "icon_app_underground.png",
    # Row 1
    "icon_app_crew.png",
    "icon_app_map.png",
    "icon_app_grimoire.png",
    "icon_app_radio.png",
    # Row 2
    "icon_app_chat.png",
    "icon_app_reputation.png",
    "icon_app_catalog.png",
    "icon_app_mail.png",
]

CATEGORIES_SHEET = os.path.join(DOWNLOADS_DIR, "Flow_Icons_CategoriesAndInputs_9423a63d_2K.jpg")
CATEGORIES_GRID = (3, 2)
CATEGORIES_NAMES = [
    # Row 0
    "icon_cat_inputs.png",
    "icon_cat_in_progress.png",
    "icon_cat_ready.png",
    # Row 1
    "icon_cat_general_shelf.png",
    "icon_product_brownie.png",
    "icon_seed_vial.png",
]


def find_gutters(arr_rgb, cols, rows):
    h, w, _ = arr_rgb.shape
    bg = np.median(np.concatenate([arr_rgb[0:10].reshape(-1, 3), arr_rgb[-10:].reshape(-1, 3)]), axis=0)
    dist = np.linalg.norm(arr_rgb - bg, axis=2)

    xs = [0]
    for c in range(1, cols):
        nom = int(round(c * w / cols))
        win = 40
        lo, hi = max(1, nom - win), min(w - 1, nom + win)
        col_energy = dist[:, lo:hi].max(axis=0)
        best = lo + int(np.argmin(col_energy))
        xs.append(best)
    xs.append(w)

    ys = [0]
    for r in range(1, rows):
        nom = int(round(r * h / rows))
        win = 40
        lo, hi = max(1, nom - win), min(h - 1, nom + win)
        row_energy = dist[lo:hi, :].max(axis=1)
        best = lo + int(np.argmin(row_energy))
        ys.append(best)
    ys.append(h)
    return xs, ys


def distance_to_mask(mask_bool, max_dist=4):
    """Calcula distancia em pixels (BFS) ate qualquer pixel True em mask_bool (limitado a max_dist)."""
    h, w = mask_bool.shape
    dmap = np.full((h, w), max_dist + 1, dtype=np.int32)
    q = deque()
    ys, xs = np.where(mask_bool)
    for y, x in zip(ys, xs):
        dmap[y, x] = 0
        q.append((y, x))
    while q:
        cy, cx = q.popleft()
        nd = dmap[cy, cx] + 1
        if nd > max_dist:
            continue
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and dmap[ny, nx] > nd:
                dmap[ny, nx] = nd
                q.append((ny, nx))
    return dmap


def extract_cell_rgba(cell_rgb, fill_thresh=16.0, opaque_thresh=42.0, edge_band_px=3):
    h, w, _ = cell_rgb.shape
    border = np.concatenate(
        [
            cell_rgb[0:8].reshape(-1, 3),
            cell_rgb[-8:].reshape(-1, 3),
            cell_rgb[:, 0:8].reshape(-1, 3),
            cell_rgb[:, -8:].reshape(-1, 3),
        ],
        axis=0,
    )
    bg = np.median(border, axis=0)
    dist = np.linalg.norm(cell_rgb - bg, axis=2)

    # 1) Floodfill 4-conectado a partir das 4 bordas da celula
    bg_mask = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        for y in (0, h - 1):
            if dist[y, x] <= fill_thresh and not bg_mask[y, x]:
                bg_mask[y, x] = True
                q.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if dist[y, x] <= fill_thresh and not bg_mask[y, x]:
                bg_mask[y, x] = True
                q.append((y, x))

    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not bg_mask[ny, nx] and dist[ny, nx] <= fill_thresh:
                bg_mask[ny, nx] = True
                q.append((ny, nx))

    # 2) Remove micro-ilhas de ruido JPG (< 10 px) preservando migalhas reais
    fg_mask = ~bg_mask
    visited_fg = np.zeros((h, w), dtype=bool)
    for y0, x0 in zip(*np.where(fg_mask)):
        if visited_fg[y0, x0]:
            continue
        comp = []
        cq = deque([(y0, x0)])
        visited_fg[y0, x0] = True
        while cq:
            cy, cx = cq.popleft()
            comp.append((cy, cx))
            for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
                if 0 <= ny < h and 0 <= nx < w and fg_mask[ny, nx] and not visited_fg[ny, nx]:
                    visited_fg[ny, nx] = True
                    cq.append((ny, nx))
        if len(comp) < 10:
            for cy, cx in comp:
                bg_mask[cy, cx] = True

    fg_mask = ~bg_mask

    # 3) Anti-aliasing suave na fronteira + brilho externo sem halo escuro
    dist_to_bg = distance_to_mask(bg_mask, max_dist=edge_band_px)
    dist_to_fg = distance_to_mask(fg_mask, max_dist=2)

    alpha = np.where(fg_mask, 1.0, 0.0).astype(np.float32)

    # Franja externa imediata (glow suave logo fora da borda)
    outer_fringe = bg_mask & (dist_to_fg <= 2) & (dist > fill_thresh * 0.45)
    t_out = np.clip((dist - fill_thresh * 0.45) / max(opaque_thresh - fill_thresh * 0.45, 1.0), 0.0, 0.65)
    alpha = np.where(outer_fringe, t_out * (1.0 - (dist_to_fg - 1) * 0.35), alpha)

    # Franja interna imediata (pixels de borda anti-aliased)
    inner_fringe = fg_mask & (dist_to_bg <= edge_band_px) & (dist < opaque_thresh)
    t_in = np.clip((dist - fill_thresh * 0.55) / max(opaque_thresh - fill_thresh * 0.55, 1.0), 0.0, 1.0)
    # Suaviza conforme distancia ate a borda (mais perto do interior = mais opaco)
    blend_w = np.clip((dist_to_bg - 1) / float(max(edge_band_px, 1)), 0.0, 1.0)
    t_in = t_in * (1.0 - blend_w) + 1.0 * blend_w
    alpha = np.where(inner_fringe, np.maximum(alpha * 0.0, t_in), alpha)
    alpha = np.clip(alpha, 0.0, 1.0)

    # 4) Descontaminacao de cor de fundo nos pixels semitransparentes (C = a*F + (1-a)*BG)
    rgb_clean = cell_rgb.copy()
    semi = (alpha > 0.03) & (alpha < 0.99)
    a_safe = np.maximum(alpha[:, :, None], 0.08)
    unmixed = (cell_rgb - (1.0 - alpha[:, :, None]) * bg[None, None, :]) / a_safe
    unmixed = np.clip(unmixed, 0.0, 255.0)
    rgb_clean = np.where(semi[:, :, None], unmixed, rgb_clean)
    rgb_clean = np.where(alpha[:, :, None] <= 0.01, 0.0, rgb_clean)

    rgba = np.dstack([rgb_clean, alpha * 255.0])
    return np.clip(rgba, 0.0, 255.0).astype(np.uint8)


def fit_square_256(rgba_arr, fill_fraction=0.86):
    alpha = rgba_arr[:, :, 3]
    ys, xs = np.where(alpha > 10)
    if len(xs) == 0:
        return Image.fromarray(np.zeros((256, 256, 4), dtype=np.uint8), "RGBA")

    x0, x1 = int(xs.min()), int(xs.max()) + 1
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    crop = rgba_arr[y0:y1, x0:x1].astype(np.float32)

    ch, cw, _ = crop.shape
    max_dim = max(cw, ch)
    target_inner = max(16, int(round(256.0 * fill_fraction)))
    scale = target_inner / float(max_dim)
    new_w = max(1, int(round(cw * scale)))
    new_h = max(1, int(round(ch * scale)))

    # Premultiplied alpha resize para evitar qualquer halo escuro no downsampling Lanczos
    a = crop[:, :, 3:4] / 255.0
    prem = np.dstack([crop[:, :, :3] * a, crop[:, :, 3:4]])
    prem_u8 = np.clip(prem, 0, 255).astype(np.uint8)
    resized_prem = np.array(
        Image.fromarray(prem_u8, "RGBA").resize((new_w, new_h), Image.Resampling.LANCZOS),
        dtype=np.float32,
    )

    ra = resized_prem[:, :, 3:4] / 255.0
    rgb_out = np.where(ra > 0.005, resized_prem[:, :, :3] / np.maximum(ra, 0.005), 0.0)
    rgb_out = np.clip(rgb_out, 0.0, 255.0)
    alpha_out = np.clip(resized_prem[:, :, 3:4], 0.0, 255.0)
    final_tile = np.dstack([rgb_out, alpha_out]).astype(np.uint8)

    canvas = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    px = (256 - new_w) // 2
    py = (256 - new_h) // 2
    canvas.paste(Image.fromarray(final_tile, "RGBA"), (px, py))
    return canvas


def build_contact_sheet(icon_images, cols, rows, out_path, gap=10):
    tw, th = 256, 256
    ow = cols * tw + (cols + 1) * gap
    oh = rows * th + (rows + 1) * gap
    canvas = Image.new("RGBA", (ow, oh), (14, 12, 22, 255))

    yy, xx = np.mgrid[0:th, 0:tw]
    chk = ((xx // 16) + (yy // 16)) % 2
    bg_arr = np.zeros((th, tw, 3), dtype=np.float32)
    bg_arr[:, :, 0] = np.where(chk == 0, 36, 52)
    bg_arr[:, :, 1] = np.where(chk == 0, 34, 48)
    bg_arr[:, :, 2] = np.where(chk == 0, 48, 68)

    for idx, im in enumerate(icon_images):
        r = idx // cols
        c = idx % cols
        arr = np.array(im, dtype=np.float32)
        a = arr[:, :, 3:4] / 255.0
        comp = np.clip(arr[:, :, :3] * a + bg_arr * (1.0 - a), 0, 255).astype(np.uint8)
        tile = Image.fromarray(comp, "RGB").convert("RGBA")
        canvas.paste(tile, (gap + c * (tw + gap), gap + r * (th + gap)))

    canvas.save(out_path, "PNG")


def slice_sheet(sheet_path, cols, rows, names, fill_thresh, opaque_thresh, fill_fraction, per_icon_overrides=None):
    if not os.path.exists(sheet_path):
        raise FileNotFoundError(f"Folha nao encontrada: {sheet_path}")
    arr = np.array(Image.open(sheet_path).convert("RGB"), dtype=np.float32)
    xs, ys = find_gutters(arr, cols, rows)
    overrides = per_icon_overrides or {}

    results = []
    idx = 0
    for r in range(rows):
        for c in range(cols):
            name = names[idx]
            ft, ot, eb = overrides.get(name, (fill_thresh, opaque_thresh, 3))
            cell = arr[ys[r]:ys[r + 1], xs[c]:xs[c + 1]]
            rgba = extract_cell_rgba(cell, fill_thresh=ft, opaque_thresh=ot, edge_band_px=eb)
            icon_im = fit_square_256(rgba, fill_fraction=fill_fraction)
            out_file = os.path.join(OUT_ICONS_DIR, name)
            icon_im.save(out_file, "PNG")

            a = np.array(icon_im)[:, :, 3]
            bmax = int(max(a[0, :].max(), a[-1, :].max(), a[:, 0].max(), a[:, -1].max()))
            print(f"[SLICE] {name} | border_max_a={bmax} | fg_pct={(a > 12).mean()*100:.1f}%")
            results.append(icon_im)
            idx += 1
    return results


def main():
    os.makedirs(OUT_ICONS_DIR, exist_ok=True)
    os.makedirs(OUT_PREVIEWS_DIR, exist_ok=True)

    phone_imgs = slice_sheet(
        PHONE_APPS_SHEET,
        PHONE_APPS_GRID[0],
        PHONE_APPS_GRID[1],
        PHONE_APPS_NAMES,
        fill_thresh=18.0,
        opaque_thresh=42.0,
        fill_fraction=0.88,
    )
    cat_imgs = slice_sheet(
        CATEGORIES_SHEET,
        CATEGORIES_GRID[0],
        CATEGORIES_GRID[1],
        CATEGORIES_NAMES,
        fill_thresh=15.0,
        opaque_thresh=38.0,
        fill_fraction=0.84,
        per_icon_overrides={
            "icon_seed_vial.png": (74.0, 112.0, 3),
        },
    )

    all_imgs = phone_imgs + cat_imgs
    preview_path = os.path.join(OUT_PREVIEWS_DIR, "Icones_Flow_18_Contato.png")
    build_contact_sheet(all_imgs, cols=6, rows=3, out_path=preview_path, gap=10)
    print(f"[OK] {len(all_imgs)} icones recortados e previa salva em: {preview_path}")


if __name__ == "__main__":
    main()
