#!/usr/bin/env python3
"""
Mirror of Runtime/UI/UiLayout.cs + RiderTouchLayout.Compute, run over the same devices as Tests/EditMode/UiLayoutTests.cs.
It checks the same rules (no overlaps, inside the safe area, thumb sized, cards fit) and draws every device to ui_layouts.png.
No Unity or C# compiler was available when Part 3 was written, so this is how the layout numbers were verified.
Keep the constants in step with UiLayout.cs by hand.   Usage: python3 ui_layout_check.py [--no-plot]
"""
import sys

MARGIN, PAUSE, SCORE_W, MIN_TOUCH = 12.0, 48.0, 196.0, 44.0
PAD_W, PAD_H, PAD_GAP, PAD_MARGIN = 70.0, 62.0, 10.0, 16.0
CARDS = {"menu": (440, 292), "menu+resume": (440, 352), "pause": (560, 328), "gameover": (440, 298)}

DEVICES = [
    ("small phone 640x360 @160", 640, 360, 160, 0, 0, 0, 0),
    ("phone 1280x720 @320", 1280, 720, 320, 0, 0, 0, 0),
    ("notch phone 2400x1080 @400", 2400, 1080, 400, 132, 66, 0, 63),
    ("tablet 1280x800 @213", 1280, 800, 213, 0, 0, 0, 0),
    ("big tablet 2560x1600 @280", 2560, 1600, 280, 0, 0, 0, 0),
    ("iPad 2048x1536 @264", 2048, 1536, 264, 0, 0, 0, 40),
    ("editor 1920x1080 @96", 1920, 1080, 96, 0, 0, 0, 0),
    ("tiny old phone 568x320 @160", 568, 320, 160, 0, 0, 0, 0),
]

clamp = lambda v, a, b: max(a, min(b, v))

def canvas_scale(dpi, h):
    d = dpi if dpi > 1 else 160.0
    s = clamp(d / 160.0, 1.0, 4.0)
    hu = h / s
    boost = min(1.5, hu / 600.0) if hu > 600 else 1.0
    return s * boost

def fit_scale(cw, ch, aw, ah):
    return min(1.0, min(aw / cw, ah / ch))

def hud(w, h):
    r = {}
    m = MARGIN
    r["score"] = (m, 8, SCORE_W, 64); r["lives"] = (m, 74, SCORE_W, 26); r["combo"] = (m, 102, SCORE_W, 36)
    r["rideTime"] = (m, 8, 150, 28); r["pause"] = (w - m - PAUSE, 8, PAUSE, PAUSE)
    x0 = m + SCORE_W + 12; x1 = w - m - PAUSE - 12
    pad_col_top = h - (PAD_MARGIN + 3 * PAD_H + 2 * PAD_GAP)
    if pad_col_top < 76 + 28 + 4: x1 = min(x1, w - PAD_MARGIN - PAD_W - 10)
    span = max(80, x1 - x0); width = min(560, span)
    cx = clamp(w * 0.5, x0 + width * 0.5, x1 - width * 0.5); left = cx - width * 0.5
    r["popup"] = (left, 8, width, 40); r["goal"] = (left, 50, width, 24); r["status"] = (left, 76, width, 28)
    lp = PAD_MARGIN + PAD_W + PAD_GAP + PAD_W + 10; rc = w - PAD_MARGIN - PAD_W - 10
    tspan = max(80, rc - lp); tw = min(520, tspan)
    tx = clamp(w * 0.5 - tw * 0.5, lp, rc - tw)
    r["tip"] = (tx, h - PAD_MARGIN - 54, tw, 54)
    return r

def pads_ui(w, h, scale):
    # RiderTouchLayout.Compute in pixels (bottom-left origin) then PadToUi; at dpi = scale*160 one px/dp == scale
    ppd = scale
    pw, ph, gap, mg = PAD_W * ppd, PAD_H * ppd, PAD_GAP * ppd, PAD_MARGIN * ppd
    sw, sh = w * scale, h * scale                  # safe area size in px, origin (0,0) after removing the insets
    xl, y0, xr = mg, mg, sw - mg - pw
    px = [(xl, y0), (xl + pw + gap, y0), (xr, y0 + 2 * (ph + gap)), (xr, y0 + (ph + gap)), (xr, y0)]
    out = []
    for x, y in px:
        out.append((x / scale, (sh - (y + ph)) / scale, pw / scale, ph / scale))
    return out

def overlaps(a, b):
    return a[0] < b[0] + b[2] and b[0] < a[0] + a[2] and a[1] < b[1] + b[3] and b[1] < a[1] + a[3]

def check(dev):
    name, W, H, dpi, l, r, t, b = dev
    scale = canvas_scale(dpi, H)
    sw, sh = (W - l - r) / scale, (H - t - b) / scale
    R = hud(sw, sh); pads = pads_ui(sw, sh, scale)
    errs = []
    groups = {
        "score": ["score", "lives", "combo", "popup", "goal", "status", "pause", "tip"],
        "chill": ["rideTime", "popup", "status", "pause", "tip"],
    }
    for gname, names in groups.items():
        for i, a in enumerate(names):
            ra = R[a]
            if ra[0] < 0 or ra[1] < 0 or ra[0] + ra[2] > sw + 0.01 or ra[1] + ra[3] > sh + 0.01:
                errs.append(f"{gname}: {a} outside the safe area {ra} vs {sw:.0f}x{sh:.0f}")
            for bn in names[i + 1:]:
                if overlaps(ra, R[bn]): errs.append(f"{gname}: {a} overlaps {bn}")
            for k, p in enumerate(pads):
                if overlaps(ra, p): errs.append(f"{gname}: {a} overlaps pad {k}")
    for k, p in enumerate(pads):
        if p[2] < MIN_TOUCH or p[3] < MIN_TOUCH: errs.append(f"pad {k} too small {p[2]:.0f}x{p[3]:.0f}")
        if p[0] < -0.01 or p[0] + p[2] > sw + 0.01 or p[1] + p[3] > sh + 0.01: errs.append(f"pad {k} outside safe area")
    d = dpi if dpi > 1 else 160.0
    mm = R["pause"][2] * scale / d * 25.4
    if mm < 6.5: errs.append(f"pause button only {mm:.1f} mm")
    fits = {}
    tiny = name.startswith("tiny")
    for cn, (cw, ch) in CARDS.items():
        f = fit_scale(cw, ch, sw - 16, sh - 16); fits[cn] = f
        if f < (0.75 if tiny else 0.9): errs.append(f"card {cn} shrinks to {f:.2f}")
        if 44 * f < 33: errs.append(f"card {cn}: controls shrink below 33 units")
    return dict(name=name, scale=scale, sw=sw, sh=sh, hud=R, pads=pads, errs=errs, mm=mm, fits=fits)

def plot(results, path):
    import matplotlib; matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    from matplotlib.patches import Rectangle
    n = len(results); cols = 2; rows = (n + 1) // 2
    fig, axes = plt.subplots(rows, cols, figsize=(15, 4.2 * rows)); axes = axes.ravel()
    col = {"score": "#e0b030", "lives": "#e0b030", "combo": "#e0b030", "rideTime": "#6fb7e8", "pause": "#d65a5a",
           "popup": "#4aa86a", "goal": "#4aa86a", "status": "#4aa86a", "tip": "#9a7ad0"}
    for ax, res in zip(axes, results):
        sw, sh = res["sw"], res["sh"]
        ax.add_patch(Rectangle((0, 0), sw, sh, fill=True, fc="#10202e", ec="#888", lw=1.2))
        for k, v in res["hud"].items():
            ax.add_patch(Rectangle((v[0], v[1]), v[2], v[3], fill=True, fc=col[k], alpha=0.5, ec=col[k], lw=1))
            ax.text(v[0] + 3, v[1] + v[3] / 2, k, color="white", fontsize=6, va="center")
        for k, v in enumerate(res["pads"]):
            ax.add_patch(Rectangle((v[0], v[1]), v[2], v[3], fill=True, fc="#ffffff", alpha=0.3, ec="white", lw=1))
            ax.text(v[0] + v[2] / 2, v[1] + v[3] / 2, ["L", "R", "TALON", "PUMP", "STALL"][k], color="white", fontsize=6, ha="center", va="center")
        for cn, (cw, ch) in (("pause", CARDS["pause"]),):
            f = res["fits"][cn]
            ax.add_patch(Rectangle((sw / 2 - cw * f / 2, sh / 2 - ch * f / 2), cw * f, ch * f, fill=False, ec="#ff9f43", ls="--", lw=1))
        ax.set_xlim(-10, sw + 10); ax.set_ylim(sh + 10, -10); ax.set_aspect("equal")
        ax.set_title(f'{res["name"]}  ->  {sw:.0f}x{sh:.0f} units, scale {res["scale"]:.2f}' + ("   FAIL" if res["errs"] else "   ok"), fontsize=9)
        ax.tick_params(labelsize=6)
    for ax in axes[n:]: ax.axis("off")
    fig.suptitle("Part 3 layouts (safe area, UI units). Gold = Score HUD, blue = Chill ride time, green = messages, red = pause, white = touch pads, dashed = pause card", fontsize=10)
    fig.tight_layout(rect=(0, 0, 1, 0.96)); fig.savefig(path, dpi=110)

if __name__ == "__main__":
    results = [check(d) for d in DEVICES]
    bad = 0
    for r in results:
        print(f'{r["name"]:34s} scale {r["scale"]:.3f}  safe {r["sw"]:.0f}x{r["sh"]:.0f}  pause {r["mm"]:.1f} mm  fit pause-card {r["fits"]["pause"]:.2f} menu+resume {r["fits"]["menu+resume"]:.2f}  ' + ("OK" if not r["errs"] else "FAIL"))
        for e in r["errs"]: print("    ", e); bad += 1
    if "--no-plot" not in sys.argv:
        plot(results, "ui_layouts.png"); print("wrote ui_layouts.png")
    print("LAYOUT OK" if not bad else f"LAYOUT FAILED ({bad})")
    sys.exit(1 if bad else 0)
