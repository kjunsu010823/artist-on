"""Build the launch splash backgrounds from the ARTIST ON poster.

Unity scales the splash background to cover the screen (no letterbox), so each image keeps its content inside the
area every target aspect ratio still shows.

- Landscape: the poster itself, pixel for pixel, with 159px of extra wall above and 121px below. The screen centre
  falls on the window frame (poster row 452) instead of the poster's middle (471), so 20:9 phones keep about 20px of
  wall above the frame and below the sill instead of cutting the frame's top edge. 16:10 and 4:3 tablets show some
  of the new wall instead of losing the title on the left.
- Portrait 1080x2400: brick wall, the window block (ivy, pipe, window, sill) with the frame centred, the drainpipe
  continued to the top and bottom, and the gold lettering on a dark plaque above it. Title and window stay inside
  y 480..1920, the part a 3:4 tablet still shows. 9:21 phones lose 26px on each side.

The brick is quilted from the poster's own clean wall patches, and the seams follow the minimum-difference path.
The seed is fixed, so a run reproduces the same images.

Usage: python make_splash.py <poster.png> <landscape.png> <portrait.png>
"""
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

POSTER = Image.open(sys.argv[1]).convert('RGB')
SRC = np.asarray(POSTER).astype(np.float32)
PH, PW = SRC.shape[:2]
assert (PW, PH) == (1670, 942), 'coordinates below are for the 1670x942 poster'

POOLS = [(0, 0, 385, 315), (0, 600, 450, 942)]  # brick with rain, no title, ivy or pipe
PIPE_X = (450, 524)                            # pipe and clamp width
PIPE_SEG = (330, 690)                          # one clamp (y 594), plain pipe at both ends
PLATE = np.array([25, 13, 18], np.float32)     # plaque colour behind the poster lettering
TOP, BOTTOM = 159, 121                         # landscape wall added above / below the poster


def smooth(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def resize(arr, size):
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    return np.asarray(img.resize(size, Image.LANCZOS)).astype(np.float32)


def blur(mask, radius):
    img = Image.fromarray((np.clip(mask, 0, 1) * 255).astype(np.uint8))
    return np.asarray(img.filter(ImageFilter.GaussianBlur(radius)), np.float32) / 255


def cut_path(err):
    """Minimum vertical path through err (rows x cols); the mask is 1 right of the path."""
    rows, cols = err.shape
    e = err.copy()
    for r in range(1, rows):
        p = e[r - 1]
        e[r] += np.minimum(np.minimum(np.r_[np.inf, p[:-1]], p), np.r_[p[1:], np.inf])
    path = np.empty(rows, int)
    path[-1] = int(e[-1].argmin())
    for r in range(rows - 2, -1, -1):
        c = path[r + 1]
        lo, hi = max(c - 1, 0), min(c + 2, cols)
        path[r] = lo + int(e[r, lo:hi].argmin())
    mask = np.zeros((rows, cols), np.float32)
    for r in range(rows):
        mask[r, path[r]:] = 1
    return mask


def quilt(out, src, pools, rng, y_from, block=96, overlap=24, candidates=600):
    """Fill out[y_from:] with patches of src. Rows above y_from are kept and the first row of patches matches them."""
    h, w = out.shape[:2]
    step = block - overlap
    seeded = y_from > 0
    start = y_from - overlap if seeded else 0
    nx = int(np.ceil((w - overlap) / step))
    ny = int(np.ceil((h - start - overlap) / step))
    pad = np.zeros((start + ny * step + overlap, nx * step + overlap, 3), np.float32)
    pad[:h, :w] = out
    weights = np.array([(x1 - x0 - block) * (y1 - y0 - block) for x0, y0, x1, y1 in pools], float)
    weights /= weights.sum()
    for j in range(ny):
        for i in range(nx):
            y, x = start + j * step, i * step
            left, up = i > 0, j > 0 or seeded
            spots = []
            for k in rng.choice(len(pools), candidates, p=weights):
                x0, y0, x1, y1 = pools[k]
                spots.append((int(rng.integers(y0, y1 - block)), int(rng.integers(x0, x1 - block))))
            ow, oh = min(block, w - x), min(block, h - y)  # compare only with pixels inside the image
            errs = np.zeros(candidates)
            for c, (sy, sx) in enumerate(spots):
                if left:
                    errs[c] += ((src[sy:sy + oh, sx:sx + overlap] - pad[y:y + oh, x:x + overlap]) ** 2).sum()
                if up:
                    errs[c] += ((src[sy:sy + overlap, sx:sx + ow] - pad[y:y + overlap, x:x + ow]) ** 2).sum()
            pick = rng.choice(np.flatnonzero(errs <= errs.min() * 1.08 + 1e-6))
            sy, sx = spots[pick]
            patch = src[sy:sy + block, sx:sx + block]
            mask = np.ones((block, block), np.float32)
            if left:
                err = ((patch[:, :overlap] - pad[y:y + block, x:x + overlap]) ** 2).sum(-1)
                mask[:, :overlap] = np.minimum(mask[:, :overlap], cut_path(err))
            if up:
                err = ((patch[:overlap] - pad[y:y + overlap, x:x + block]) ** 2).sum(-1)
                mask[:overlap] = np.minimum(mask[:overlap], cut_path(err.T).T)
            soft = blur(mask, 1.6) if (left or up) else mask
            region = pad[y:y + block, x:x + block]
            pad[y:y + block, x:x + block] = region * (1 - soft[..., None]) + patch * soft[..., None]
    out[y_from:] = pad[y_from:h, :w]
    return out


def pipe_column(height, scale, phase):
    """The drainpipe repeated vertically; phase is the canvas y where a segment starts."""
    seg = SRC[PIPE_SEG[0]:PIPE_SEG[1], PIPE_X[0]:PIPE_X[1]]
    if scale != 1:
        seg = resize(seg, (int(round(seg.shape[1] * scale)), int(round(seg.shape[0] * scale))))
    period = seg.shape[0]
    reps = height // period + 3
    column = np.concatenate([seg] * reps, axis=0)
    offset = (-phase) % period
    return column[offset:offset + height], period


def paste_pipe(canvas, column, x, rows):
    pw = column.shape[1]
    a = np.ones(pw, np.float32)
    edge = 5
    a[:edge] = np.linspace(0, 1, edge + 2)[1:-1]
    a[-edge:] = np.linspace(1, 0, edge + 2)[1:-1]
    x0, x1 = max(x, 0), min(x + pw, canvas.shape[1])
    a = a[x0 - x:x1 - x][None, :, None]
    canvas[rows, x0:x1] = canvas[rows, x0:x1] * (1 - a) + column[rows, x0 - x:x1 - x] * a


# ------------------------------------------------------------------ landscape
def landscape(rng, top=TOP, bottom=BOTTOM):
    h = top + PH + bottom
    extra = top
    canvas = np.zeros((h, PW, 3), np.float32)
    canvas[extra:extra + PH] = SRC
    # Below: quilt downwards from the poster's last rows.
    canvas = quilt(canvas, SRC, POOLS, rng, extra + PH)
    # Above: the same in a vertically flipped world, so the seam again sits on rows that already exist.
    flipped = canvas[::-1].copy()
    src_flip = SRC[::-1].copy()
    pools_flip = [(x0, PH - y1, x1, PH - y0) for x0, y0, x1, y1 in POOLS]
    flipped = quilt(flipped, src_flip, pools_flip, rng, bottom + PH)
    canvas = flipped[::-1].copy()

    # The pipe carries on: plain pipe continues below the poster, and a segment ends at the poster's top edge.
    below, _ = pipe_column(h, 1, extra + PH)
    above, period = pipe_column(h, 1, extra - (PIPE_SEG[1] - PIPE_SEG[0]))
    paste_pipe(canvas, below, PIPE_X[0], slice(extra + PH, h))
    paste_pipe(canvas, above, PIPE_X[0], slice(0, extra))

    # Ivy hangs in from above the poster: mirror its first rows upwards and let them fade into the wall.
    reach = 56
    ivy = SRC[:reach][::-1]
    fade = smooth(np.linspace(0, 1, reach)) ** 1.4  # 1 at the poster edge, where the mirror meets the original
    xa = np.zeros(PW, np.float32)
    xa[380:780] = 1
    xa = blur(np.tile(xa, (8, 1)), 12)[4]
    alpha = (fade[:, None] * xa[None, :])[..., None]
    rows = slice(extra - reach, extra)
    canvas[rows] = canvas[rows] * (1 - alpha) + ivy * alpha

    # The new wall darkens slightly away from the poster; the poster rows stay untouched.
    ys = np.arange(h, dtype=np.float32)
    dist = np.where(ys < extra, extra - ys, np.where(ys >= extra + PH, ys - (extra + PH - 1), 0))
    canvas *= (1 - 0.28 * smooth(dist / np.where(ys < extra, top, bottom)))[:, None, None]
    canvas[extra:extra + PH] = SRC
    return canvas


# ------------------------------------------------------------------ portrait
def portrait(rng):
    w, h = 1080, 2400
    s = 0.85                      # wall and window scale
    frame = (545, 1628)           # window frame, poster x
    bx0, by0, bx1, by1 = 395, 0, 1670, 942
    block_y = 1106
    title = (35, 325, 445, 585)
    title_k, title_cy = 1.6, 800

    wall_w, wall_h = int(np.ceil(w / s)) + 2, int(np.ceil(h / s)) + 2
    wall = quilt(np.zeros((wall_h, wall_w, 3), np.float32), SRC, POOLS, rng, 0)
    canvas = resize(wall, (int(round(wall_w * s)), int(round(wall_h * s))))[:h, :w].copy()

    bw, bh = int(round((bx1 - bx0) * s)), int(round((by1 - by0) * s))
    block_x = int(round(w / 2 - ((frame[0] + frame[1]) / 2 - bx0) * s))

    # Drainpipe over the full height; a clamp sits 150px below the block, clear of the block's fades.
    seg_len = int(round((PIPE_SEG[1] - PIPE_SEG[0]) * s))
    clamp = (594 - PIPE_SEG[0]) * s
    column, _ = pipe_column(h, s, int(round(block_y + bh + 150 - clamp)) % seg_len)
    paste_pipe(canvas, column, int(round(block_x + (PIPE_X[0] - bx0) * s)), slice(0, h))

    block = resize(SRC[by0:by1, bx0:bx1], (bw, bh))
    ay = np.ones(bh, np.float32)
    top, bottom, right = 130, 95, 34
    ay[:top] = smooth(np.linspace(0, 1, top))
    ay[-bottom:] = smooth(np.linspace(1, 0, bottom))
    ax = np.ones(bw, np.float32)
    ax[-right:] = smooth(np.linspace(1, 0, right))
    alpha = (ay[:, None] * ax[None, :])[..., None]
    cx0, cx1 = max(block_x, 0), min(block_x + bw, w)
    rows = slice(block_y, block_y + bh)
    sub, al = block[:, cx0 - block_x:cx1 - block_x], alpha[:, cx0 - block_x:cx1 - block_x]
    canvas[rows, cx0:cx1] = canvas[rows, cx0:cx1] * (1 - al) + sub * al

    # The window is the light: the wall falls off above and below.
    ys = np.arange(h, dtype=np.float32)
    band_top, band_bottom = 560, block_y + bh - 40
    dist = np.where(ys < band_top, band_top - ys, np.where(ys > band_bottom, ys - band_bottom, 0))
    xs = np.arange(w, dtype=np.float32)
    canvas *= (1 - 0.5 * smooth(dist / 620))[:, None, None]
    canvas *= (1 - 0.12 * smooth(np.abs(xs - w / 2) / (w / 2)) ** 2)[None, :, None]

    # Title: only the lettering's light (gold minus plaque), enlarged onto a new plaque so no brick is scaled up.
    tx0, ty0, tx1, ty1 = title
    t = SRC[ty0:ty1, tx0:tx1]
    weight = smooth(((t[..., 0] + t[..., 1]) / 2 - t[..., 2] - 6) / 34)
    light = np.clip(t - PLATE, 0, None) * weight[..., None]
    tw, th = int(round((tx1 - tx0) * title_k)), int(round((ty1 - ty0) * title_k))
    light = resize(light, (tw, th))
    lit = np.asarray(Image.fromarray(np.clip(light, 0, 255).astype(np.uint8)).filter(ImageFilter.UnsharpMask(2, 50, 2)),
                     np.float32)
    tx, ty = int(round(w / 2 - tw / 2)), int(round(title_cy - th / 2))
    ink = resize(np.repeat(weight[..., None] * 255, 3, -1), (tw, th))[..., 0]
    iy, ix = np.nonzero(ink > 128)
    pad = 40
    plate = Image.new('L', (w, h), 0)
    ImageDraw.Draw(plate).rounded_rectangle(
        (tx + ix.min() - pad, ty + iy.min() - pad, tx + ix.max() + pad, ty + iy.max() + pad), radius=34, fill=255)
    plate = np.asarray(plate.filter(ImageFilter.GaussianBlur(26)), np.float32)[..., None] / 255 * 0.9
    canvas = canvas * (1 - plate) + PLATE * plate
    canvas[ty:ty + th, tx:tx + tw] += lit
    print(f'portrait {w}x{h}: title y {ty + iy.min()}..{ty + iy.max()}, frame y {block_y + 95 * s:.0f}..'
          f'{block_y + 800 * s:.0f}, frame x {block_x + (frame[0] - bx0) * s:.0f}..{block_x + (frame[1] - bx0) * s:.0f}')
    return canvas


def save(arr, path):
    Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8)).save(path, optimize=True)


if __name__ == '__main__':
    land = landscape(np.random.default_rng(20261223))
    assert np.array_equal(land[TOP:TOP + PH].astype(np.uint8), SRC.astype(np.uint8)), 'poster rows must stay exact'
    save(land, sys.argv[2])
    print(f'landscape {land.shape[1]}x{land.shape[0]}: poster rows {TOP}..{TOP + PH - 1} unchanged')
    save(portrait(np.random.default_rng(20261223)), sys.argv[3])
