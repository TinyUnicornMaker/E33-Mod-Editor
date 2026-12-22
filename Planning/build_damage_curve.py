#!/usr/bin/env python3
"""Build the clean 1.5.0 Damage Multiplier vs AP graph.

Maelle's current standard curve (0.75 * clamp(AP)) is the base line.  The
graph keeps the original layout (smooth curves + a handful of highlighted
moves) and updates the curves/callouts to the current 1.5.0 values.
"""
import csv
import json
import math
import re
from pathlib import Path

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.lines import Line2D
import numpy as np

ROOT = Path(__file__).resolve().parent.parent
OUT_PNG = ROOT / "Planning" / "damage_multiplier_vs_ap_1.5.0.png"
OUT_CSV = ROOT / "Planning" / "damage_multiplier_vs_ap_1.5.0.csv"


def clamp(ap):
    return 0.33 * ap if ap <= 9 else 3.0 * math.exp(0.24 * (ap - 9))


def maelle_base(ap):
    return 0.75 * clamp(ap)


# ── export the current move table (handy for future graph updates) ─────────
rows = json.load(open(ROOT / "work/skill_curve_current.json"))
bal_raw = json.load(open(ROOT / "work/balancing_rows_current.json"))
bal = {k.lower(): v["FloatValue"] for k, v in bal_raw.items()
       if isinstance(v, dict) and "FloatValue" in v}
alias = {
    ("Gustave", "HellStorm_Gustave"): "HellStorm_BaseDamage",
    ("Gustave", "CinderSwarm_Gustave"): "CinderSwarm_BaseDamage",
    ("Gustave", "ExplodingShot_Gustave"): "ExplodingShot_BaseDamage",
    ("Lune", "RockSlide"): "EarthSpike_BaseDamage",
    ("Lune", "GravityMill"): "GravityMill_InitialDamage",
    ("Sciel", "Foretelling2"): "FocusedForetell_BaseDamage",
    ("Verso", "FromFire"): "FromFire_Verso_BaseDamage",
    ("Verso", "MarkingShot"): "MarkingShot_Verso_BaseDamage",
    ("Verso", "StrikeStorm"): "StrikeStorm_Verso_BaseDamage",
    ("Monoco", "StormBlood"): "DuallistStormBlood_BaseDamage",
    ("Monoco", "HammerSmash"): "BraseleurHammerSmash_BaseDamage",
    ("Monoco", "FlyingSlashes"): "CultistFlyingSlashes_BaseDamage",
    ("Monoco", "GlaiseEarthquakes"): "GlaiseEarthquake_BaseDamage",
    ("Monoco", "PortierCrashingDown"): "PortierSmash_BaseDamage",
    ("Monoco", "ThunderThrows"): "PotatobagMageThunderThrows_BaseDamage",
    ("Monoco", "ThunderEstoc"): "PotatobagRangerThunderEstoc_BaseDamage",
    ("Monoco", "PotatobagSlam"): "PotatobagTankSlam_BaseDamage",
    ("Monoco", "ChevaliereCAOECombo"): "ChevaliereFrozenCombo_BaseDamage",
    ("Monoco", "HeavyCultistBloodSword"): "CultistBloodSword_BaseDamage",
}
desc_authoritative = {
    "Mayhem", "FireRage", "InfernalRage", "SanguinaryFlames",
    "BlitzOvercharge", "RainOfFire",
}


def parse_hits(d, name):
    if name == "Mayhem":
        return 1.0
    for pat in (r"(\d+)\s*[-–]\s*(\d+)\s*hits?", r"(\d+)\s*to\s*(\d+)\s*hits?"):
        m = re.search(pat, d)
        if m:
            return (int(m.group(1)) + int(m.group(2))) / 2
    m = re.search(r"(\d+)\s*hits?", d)
    if m:
        return float(int(m.group(1)))
    m = re.search(r"(\d+)\s*strikes?", d)
    if m:
        return float(int(m.group(1)))
    return 1.0


def exact_base_per_hit(r, desc_vals):
    name = r["nameId"]
    if name in desc_authoritative:
        return desc_vals[0]
    key = alias.get((r["character"], name))
    if not key:
        cand = name + "_BaseDamage"
        if cand.lower() in bal:
            key = cand
    if key:
        return bal[key.lower()]
    pref = name.lower()
    for k, v in bal.items():
        if k.startswith(pref) and "basedamage" in k:
            return v
    return desc_vals[0]


def conditional_multiplier(r, d, vals):
    ch, name = r["character"], r["nameId"]
    if ch == "Lune":
        if name in ("Mayhem", "BlitzOvercharge"):
            return None
        if name in ("FireRage", "InfernalRage", "SanguinaryFlames"):
            return vals[1] * vals[-1] / vals[0]
    if ch == "Gustave" and name == "UnleashCharge":
        return vals[-1] / vals[0]
    if ch in ("Lune", "Maelle"):
        more = [float(x) for x in re.findall(
            r'deal <keyword id="DamageMultiplier">([0-9.]+)x</> more damage', d)]
        return max(more) if more else None
    if ch == "Monoco":
        m = re.search(
            r'MonocoMask_[^>]*>.*?deal <keyword id="DamageMultiplier">([0-9.]+)x</>',
            d, re.S)
        return float(m.group(1)) if m else None
    return None


normal, gradients = [], []
for r in rows:
    d = r["desc"] or ""
    vals = [float(x) for x in re.findall(
        r'<keyword id="DamageMultiplier">([0-9.]+)x</>', d)]
    if not vals or r["apCost"] <= 0:
        continue
    ap = r["apCost"]
    hits = parse_hits(d, r["nameId"])
    per_hit = exact_base_per_hit(r, vals)
    if r["nameId"] in ("Mayhem", "BlitzOvercharge"):
        base_total, max_total = vals[0], vals[-1]
    else:
        base_total = per_hit * hits
        cm = conditional_multiplier(r, d, vals)
        max_total = base_total * cm if cm else base_total
    rec = {
        "character": r["character"], "name": r["displayName"],
        "nameId": r["nameId"], "ap": ap, "hits": hits,
        "base_total": base_total, "max_total": max_total,
        "base_ratio": base_total / maelle_base(ap),
        "max_ratio": max_total / maelle_base(ap),
        "kind": "gradient" if r["skillType"] == "NewEnumerator2" else "normal",
    }
    (gradients if rec["kind"] == "gradient" else normal).append(rec)

with open(OUT_CSV, "w", newline="") as f:
    fields = ["character", "name", "nameId", "kind", "ap", "hits",
              "base_total", "max_total", "base_ratio", "max_ratio"]
    w = csv.DictWriter(f, fieldnames=fields)
    w.writeheader()
    for rec in sorted(normal + gradients,
                      key=lambda x: (x["kind"], x["character"], x["ap"], x["name"])):
        w.writerow({k: rec[k] for k in fields})

# ── plot ───────────────────────────────────────────────────────────────────
BG = "#0f1117"
PANEL = "#151821"
GRID = "#2b303c"
TXT = "#e8e8e8"
MUTED = "#aab0bd"
YELLOW = "#e8c34a"
ORANGE = "#e8783a"
GREEN = "#74c66b"

plt.rcParams.update({
    "font.family": "DejaVu Sans",
    "text.color": TXT,
    "axes.labelcolor": TXT,
    "xtick.color": MUTED,
    "ytick.color": MUTED,
    "axes.edgecolor": GRID,
    "figure.facecolor": BG,
    "axes.facecolor": PANEL,
    "savefig.facecolor": BG,
})

fig = plt.figure(figsize=(17.6, 10.0), dpi=150)
ax = fig.add_axes([0.06, 0.12, 0.91, 0.77])

fig.text(0.06, 0.95, "Damage Multiplier vs AP", fontsize=27,
         fontfamily="DejaVu Serif", color=TXT, weight="bold")
fig.text(0.06, 0.92,
         "1.5.0 · Maelle's current standard curve is the base line (0.75 × clamp(AP))",
         fontsize=12.5, color=MUTED)

ax.set_xlim(0, 21.35)
ax.set_ylim(0, 172)
ax.set_xticks(range(0, 22))
ax.set_yticks(range(0, 181, 20))
ax.grid(True, color=GRID, linewidth=0.8, alpha=0.65)
ax.set_axisbelow(True)
ax.set_xlabel("AP cost", fontsize=14, labelpad=10)
ax.set_ylabel("Damage multiplier", fontsize=14, labelpad=10)
ax.tick_params(labelsize=10.5)
for s in ax.spines.values():
    s.set_color("#3a4050")

xs = np.linspace(0, 21, 500)
maelle_curve = np.array([maelle_base(x) for x in xs])
full_curve = np.array([clamp(x) for x in xs])
monoco_almighty_curve = 1.65 * full_curve  # Monoco 0.33 x clamp x5 Almighty mask

# curves (Maelle base line primary; full rate and Monoco mask as new reference curves)
ax.plot(xs, full_curve, color=YELLOW, lw=3.0, alpha=0.95,
        label="Lune & Gustave — full rate (clamp, 1.33× Maelle)")
ax.plot(xs, maelle_curve, color=ORANGE, lw=3.4,
        label="Maelle baseline — 0.75 × clamp (all Maelle moves; Sciel & Verso follow this)")
ax.plot(xs, monoco_almighty_curve, color=GREEN, lw=2.0, ls=(0, (4, 3)),
        alpha=0.8, label="Monoco Almighty mask — 1.65 × clamp (matching mask ×3 = 0.99 × clamp)")

# knee line
ax.axvline(9, color=YELLOW, linewidth=1.3, linestyle=(0, (3, 4)), alpha=0.75)
ax.text(9.18, 165, "knee: 9 AP", color=YELLOW, fontsize=11)

# highlighted moves only
def point(x, y, color, filled=True, size=58):
    ax.scatter([x], [y], s=size,
               facecolors=color if filled else "none",
               edgecolors=color, linewidths=1.8, zorder=8)

def callout(x, y, tx, ty, text, color, ha="left"):
    ax.annotate(text, xy=(x, y), xytext=(tx, ty), fontsize=10.5, color=TXT,
                ha=ha, va="center",
                bbox=dict(boxstyle="round,pad=0.4", facecolor="#1b1f2a",
                          edgecolor=color, linewidth=1.1, alpha=0.97),
                arrowprops=dict(arrowstyle="-", color=color, lw=1.2,
                                shrinkA=4, shrinkB=4, alpha=0.95),
                zorder=12)

# Elemental Genesis (Lune) — 9 AP, 8 hits x 0.6125 = 4.90
point(9, 4.90, YELLOW)
callout(9, 4.90, 4.25, 21.5,
        "Elemental Genesis (Lune)\n9 AP · 8 hits × 0.61 = ×4.90", YELLOW)

# Stendhal (Maelle) — 15 AP, 9.50 (on Maelle baseline)
point(15, 9.50, ORANGE)
callout(15, 9.50, 15.55, 24.0,
        "Stendhal (Maelle)\n15 AP · ×9.50 · on baseline", ORANGE)

# Overcharge (Gustave) — 8 AP, 0.99 → 3.96
ax.plot([8, 8], [0.99, 3.96], color=YELLOW, lw=2.0, alpha=0.9, zorder=7)
point(8, 0.99, YELLOW, filled=False, size=46)
point(8, 3.96, YELLOW, filled=True)
callout(8, 3.96, 3.65, 53.0,
        "Overcharge (Gustave)\n8 AP · ×0.99 → ×3.96", YELLOW)

# Ultima Noir (Lune) — 21 AP, 16.03 → 160.32
ax.plot([21, 21], [16.03, 160.32], color=YELLOW, lw=2.0, alpha=0.9, zorder=7)
point(21, 16.03, YELLOW, filled=False, size=46)
point(21, 160.32, YELLOW, filled=True, size=68)
callout(21, 160.32, 14.6, 153.0,
        "Ultima Noir (Lune)\n21 AP · ×16.03 → ×160.3\n4.0× Maelle baseline", YELLOW)

# Gommage (Maelle gradient) — 10 charges, ×100 (charge cost, not AP)
point(21, 100.0, ORANGE, filled=False, size=64)
callout(21, 100.0, 15.0, 108.0,
        "Gommage (Maelle, gradient)\n10 charges · ×100 (not AP cost)", ORANGE)

# Maybe note Sciel/Verso? Already in legend. Keep clean.

leg = ax.legend(loc="upper left", bbox_to_anchor=(0.008, 0.985),
                fontsize=9.8, frameon=True, facecolor="#141824",
                edgecolor="#343b4b", borderpad=0.8, labelspacing=0.5)
leg.set_zorder(20)

fig.text(0.06, 0.052,
         "Curves: clamp(AP) = 0.33·AP for AP ≤ 9, then 3·e^(0.24·(AP−9)); Maelle baseline = 0.75 × clamp(AP).  "
         "Points are current 1.5.0 move totals; arrows/ranges show the listed overcharge ceiling where applicable.",
         color=MUTED, fontsize=9.2)
fig.text(0.06, 0.026,
         "Gradient moves use charge costs, not AP, so Gommage is shown separately at the right edge.  "
         "Source: staged 1.5.0 pack (work/mod).",
         color=MUTED, fontsize=9.2)

fig.savefig(OUT_PNG, dpi=150)
print("wrote", OUT_PNG)
print("wrote", OUT_CSV)
