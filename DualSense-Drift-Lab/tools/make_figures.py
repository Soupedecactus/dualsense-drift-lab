"""Builds the README figures from the real HID captures (captures/ is local, not published).

Usage: python tools/make_figures.py <output dir>
Only standard library. Every number drawn comes from a capture or from reports/private summaries.
"""
import csv, glob, math, os, statistics, sys

OUT = sys.argv[1] if len(sys.argv) > 1 else "assets"
os.makedirs(OUT, exist_ok=True)

STYLE = """<style>
  .bg{fill:#ffffff}.t1{fill:#191919}.t2{fill:#666666}.grid{stroke:#e4e4e4}.ring{stroke:#c9ced6;fill:none}
  .before{fill:#f47230}.after{fill:#257de0}.sb{stroke:#f47230}.sa{stroke:#257de0}
  @media (prefers-color-scheme: dark){
    .bg{fill:#0d1117}.t1{fill:#efefef}.t2{fill:#9c9c9c}.grid{stroke:#2a2f37}.ring{stroke:#3a4250}
    .before{fill:#e76624}.after{fill:#338ced}.sb{stroke:#e76624}.sa{stroke:#338ced}
  }
  text{font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Helvetica,Arial,sans-serif}
</style>"""


def load(pattern):
    path = glob.glob(os.path.join("captures", pattern))[0]
    with open(path) as f:
        return [list(map(int, r)) for r in list(csv.reader(f))[1:] if len(r) == 8]


def summary(kind):
    with open(os.path.join("reports", "private", kind, "summary.csv")) as f:
        return {(r["stick"], r["group"]): float(r["rms"]) for r in csv.DictReader(f) if r["model"] == "Raw"}


def releases(capture, events, keep=lambda e: True):
    rows = load(capture)
    out = []
    with open(glob.glob(os.path.join("captures", events))[0]) as f:
        for e in csv.DictReader(f):
            if not e["kind"].startswith("release") or not keep(e):
                continue
            b = int(e["to_us"])
            g = [p for p in rows if b - 750000 <= p[0] < b]
            if g:
                out.append((statistics.median(p[1] for p in g), statistics.median(p[2] for p in g)))
    return out


def pct(x, y):
    return math.hypot(x - 127.5, y - 127.5) / 1.275


# ---------- Figure 1: left-stick deviation before / after ----------
base, temp = summary("baseline"), summary("temporary")
rest_before = statistics.mean(pct(r[1], r[2]) for r in load("*_rest_300s.csv"))
rest_after = statistics.mean(pct(r[1], r[2]) for r in load("*_rest_temp_60s.csv"))
rows = [
    ("Controller resting on the desk", rest_before, rest_after),
    ("30 s rest after a 3-min workout", base[("L", "post")], temp[("L", "post")]),
    ("16 thumb-off returns (RMS)", base[("L", "confirmed")], temp[("L", "confirmed")]),
]
W, H, L, R, T = 820, 330, 250, 70, 92
scale = (W - L - R) / 25.0
s = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {H}" width="{W}" height="{H}" role="img" '
     f'aria-label="Left stick deviation from centre, before and after re-centring">', STYLE,
     f'<rect class="bg" width="{W}" height="{H}" rx="12"/>',
     '<text class="t1" x="28" y="40" font-size="19" font-weight="600">Left stick: distance from centre (% of full tilt)</text>',
     '<rect class="before" x="28" y="58" width="12" height="12" rx="3"/><text class="t2" x="46" y="69" font-size="13">Before (old stored centre)</text>',
     '<rect class="after" x="230" y="58" width="12" height="12" rx="3"/><text class="t2" x="248" y="69" font-size="13">After re-centring</text>']
for v in range(0, 26, 5):
    x = L + v * scale
    s.append(f'<line class="grid" x1="{x:.1f}" y1="{T}" x2="{x:.1f}" y2="{H-40}" stroke-width="1"/>')
    s.append(f'<text class="t2" x="{x:.1f}" y="{H-20}" font-size="12" text-anchor="middle">{v}%</text>')
y = T + 12
for label, b, a in rows:
    s.append(f'<text class="t1" x="{L-14}" y="{y+22}" font-size="13.5" text-anchor="end">{label}</text>')
    for k, (cls, v) in enumerate((("before", b), ("after", a))):
        yy = y + k * 20
        w = max(v * scale, 3)
        s.append(f'<rect class="{cls}" x="{L}" y="{yy}" width="{w:.1f}" height="16" rx="4"/>')
        s.append(f'<text class="t1" x="{L+w+8:.1f}" y="{yy+13}" font-size="12.5" font-weight="600">{v:.1f}%</text>')
    y += 66
s.append("</svg>")
open(os.path.join(OUT, "drift-before-after.svg"), "w", encoding="utf-8").write("\n".join(s))

# ---------- Figure 2: stick maps ----------
before_rel = releases("*_confirm_left.csv", "*_confirm_left.events.csv", lambda e: e["kind"] == "release_quick") + \
             releases("*_slow_left.csv", "*_slow_left.events.csv")
after_rel = releases("*_confirm_both.csv", "*_confirm_both.events.csv")
before_rest = load("*_rest_300s.csv")
after_rest = load("*_rest_temp_60s.csv")

W, H, RAD = 820, 420, 140
ZOOM = 30.0  # the map shows the inner 30 % of stick travel
s = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {H}" width="{W}" height="{H}" role="img" '
     f'aria-label="Where the left stick settles, before and after">', STYLE,
     f'<rect class="bg" width="{W}" height="{H}" rx="12"/>',
     '<text class="t1" x="28" y="40" font-size="19" font-weight="600">Where the left stick settles when released</text>',
     '<text class="t2" x="28" y="62" font-size="13">Zoom on the inner 30 % of travel. Big dot: at rest. Small dots: where it settled after each of 16 releases.</text>']
for i, (title, cls, rest, rel) in enumerate((("BEFORE", "before", before_rest, before_rel), ("AFTER", "after", after_rest, after_rel))):
    cx, cy = 215 + i * 390, 250
    s.append(f'<circle class="ring" cx="{cx}" cy="{cy}" r="{RAD}" stroke-width="1.5"/>')
    for v in (10, 20):
        s.append(f'<circle class="ring" cx="{cx}" cy="{cy}" r="{RAD*v/ZOOM:.1f}" stroke-width="1" opacity="0.6"/>')
        s.append(f'<text class="t2" x="{cx+3}" y="{cy-RAD*v/ZOOM-4:.1f}" font-size="10.5">{v}%</text>')
    s.append(f'<text class="t2" x="{cx+3}" y="{cy-RAD-4}" font-size="10.5">30%</text>')
    s.append(f'<line class="grid" x1="{cx-RAD}" y1="{cy}" x2="{cx+RAD}" y2="{cy}" stroke-width="1"/>')
    s.append(f'<line class="grid" x1="{cx}" y1="{cy-RAD}" x2="{cx}" y2="{cy+RAD}" stroke-width="1"/>')
    for x, yv in rel:
        px, py = cx + (x - 127.5) / 1.275 / ZOOM * RAD, cy + (yv - 127.5) / 1.275 / ZOOM * RAD
        s.append(f'<circle class="{cls}" cx="{px:.1f}" cy="{py:.1f}" r="4" opacity="0.75"/>')
    mx = statistics.mean(r[1] for r in rest); my = statistics.mean(r[2] for r in rest)
    px, py = cx + (mx - 127.5) / 1.275 / ZOOM * RAD, cy + (my - 127.5) / 1.275 / ZOOM * RAD
    s.append(f'<circle class="bg" cx="{px:.1f}" cy="{py:.1f}" r="11"/><circle class="{cls}" cx="{px:.1f}" cy="{py:.1f}" r="9"/>')
    dev = statistics.mean(pct(r[1], r[2]) for r in rest)
    s.append(f'<text class="t1" x="{cx}" y="{cy-RAD-22}" font-size="14" font-weight="700" text-anchor="middle" letter-spacing="1.5">{title}</text>')
    s.append(f'<text class="t2" x="{cx+RAD+14}" y="{cy-40}" font-size="13">at rest</text>')
    s.append(f'<text class="t1" x="{cx+RAD+14}" y="{cy-20}" font-size="20" font-weight="700">{dev:.1f}%</text>')
    s.append(f'<text class="t2" x="{cx+RAD+14}" y="{cy+2}" font-size="12.5">LX = {mx:.0f}</text>')
s.append("</svg>")
open(os.path.join(OUT, "stick-map.svg"), "w", encoding="utf-8").write("\n".join(s))
print("before releases", len(before_rel), "after releases", len(after_rel), "rest", round(rest_before, 2), round(rest_after, 2))
