#!/usr/bin/env python3
"""
Sinh file Assets/rig.json (hình vector của bé + các tư thế) và render ảnh xem trước.

Cách dùng:  python3 tools/rig_build.py  [--preview out.png]
Toạ độ: gốc (0,0) là điểm giữa hai chân trên mặt đất, bé quay mặt sang phải (+x), y hướng xuống.
Phép biến đổi giống hệt C# (System.Windows.Media.Matrix): scaleAt -> rotateAt -> translate -> parent.
"""
import json, math, os, subprocess, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

# ---------- Bảng màu theo ảnh của bé ----------
FUR = "#E8B67C"        # vàng kem
FUR_DARK = "#D59A5E"   # lưng đậm hơn
FUR_FAR = "#CF9A62"    # chân phía xa
WHITE = "#FBF4E8"
WHITE_FAR = "#E9DDCB"
LINE = "#9A6A3E"
EAR_IN = "#EDB0A6"
NOSE = "#1D1918"
EYE = "#3A2414"
RED = "#C8352B"
GOLD = "#F2C230"
WING = "#FFFFFF"
WING_FAR = "#E4ECF7"
WING_LINE = "#B9C8DD"
SLEEVE = "#1F2A44"

def ellipse(cx, cy, rx, ry):
    return (f"M {cx-rx:.2f},{cy:.2f} A {rx},{ry} 0 1 1 {cx+rx:.2f},{cy:.2f} "
            f"A {rx},{ry} 0 1 1 {cx-rx:.2f},{cy:.2f} Z")

def leg(x, top, w_top, w_bot, length):
    """Chân dạng ống bo tròn, đỉnh tại (x, top)."""
    b = top + length
    t = top - 6
    return (f"M {x-w_top/2:.2f},{top:.2f} Q {x-w_top/2:.2f},{t:.2f} {x:.2f},{t:.2f} "
            f"Q {x+w_top/2:.2f},{t:.2f} {x+w_top/2:.2f},{top:.2f} "
            f"L {x+w_bot/2:.2f},{b-4:.2f} Q {x+w_bot/2:.2f},{b:.2f} {x:.2f},{b:.2f} "
            f"Q {x-w_bot/2:.2f},{b:.2f} {x-w_bot/2:.2f},{b-4:.2f} Z")

def sock(x, top, w, length, h):
    b = top + length
    s = b - h
    return (f"M {x-w/2:.2f},{s:.2f} L {x+w/2:.2f},{s:.2f} L {x+w/2:.2f},{b-4:.2f} "
            f"Q {x+w/2:.2f},{b:.2f} {x:.2f},{b:.2f} Q {x-w/2:.2f},{b:.2f} {x-w/2:.2f},{b-4:.2f} Z")

groups = {
    # name: parent, pivot
    "root":  {"parent": None,   "pivot": [0, -30]},
    "body":  {"parent": "root", "pivot": [-22, -30]},     # khớp hông
    "tail":  {"parent": "body", "pivot": [-33, -47]},
    "legBF": {"parent": "body", "pivot": [-30, -30]},
    "legBN": {"parent": "body", "pivot": [-22, -30]},
    "wingF": {"parent": "body", "pivot": [-2, -55]},
    "wingN": {"parent": "body", "pivot": [-6, -54]},
    "legFF": {"parent": "root", "pivot": [12, -30]},
    "legFN": {"parent": "root", "pivot": [20, -30]},
    "head":  {"parent": "root", "pivot": [24, -52], "scale": 1.18},
    "earF":  {"parent": "head", "pivot": [22, -74]},
    "earN":  {"parent": "head", "pivot": [32, -77]},
    "halo":  {"parent": None,   "pivot": [33, -124], "anchor": [35, -84]},  # dời theo điểm đỉnh đầu
}

parts = []
def P(group, d, fill=None, stroke=None, sw=0.0, when=None, name=None, glow=False):
    parts.append({"group": group, "d": d, "fill": fill, "stroke": stroke, "sw": sw,
                  "when": when, "name": name, "glow": glow})

LEN = 30
# --- phía xa (vẽ trước) ---
P("wingF", "M -2,-55 C -6,-70 -18,-84 -34,-88 C -30,-81 -31,-77 -36,-74 C -30,-70 -30,-66 -35,-62 "
           "C -28,-58 -14,-54 -2,-55 Z", WING_FAR, WING_LINE, 1.2)
P("legBF", leg(-30, -30, 15, 10, LEN), FUR_FAR, LINE, 1.2)
P("legBF", sock(-30, -30, 10, LEN, 9), WHITE_FAR)
P("legFF", leg(12, -30, 11, 10, LEN), FUR_FAR, LINE, 1.2)
P("legFF", sock(12, -30, 10, LEN, 12), WHITE_FAR)
P("legFF", leg(12, -30, 11, 10, 14), SLEEVE, None, 0, when="coat")
P("earF", "M 16,-71 Q 13,-90 18,-100 Q 27,-91 29,-76 Z", FUR_DARK, LINE, 1.2)
# --- đuôi ---
P("tail", "M -30,-44 C -42,-46 -52,-58 -53,-72 C -54,-84 -44,-90 -37,-84 "
          "C -41,-76 -38,-62 -28,-52 Z", FUR, LINE, 1.4)
P("tail", "M -53,-72 C -54,-84 -44,-90 -37,-84 C -42,-82 -46,-78 -47,-72 Z", "#B98A5C")
P("tail", "M -33,-48 C -40,-52 -46,-60 -47,-68 C -43,-60 -38,-54 -30,-50 Z", WHITE)
# --- chân sau gần ---
P("legBN", leg(-22, -30, 16, 11, LEN), FUR, LINE, 1.4)
P("legBN", sock(-22, -30, 11, LEN, 9), WHITE)
P("legBN", ellipse(-21, -1.5, 6.5, 2.4), "#E7D9C4")
# --- chân trước gần ---
P("legFN", leg(20, -30, 11, 10, LEN), FUR, LINE, 1.4)
P("legFN", sock(20, -30, 10.5, LEN, 13), WHITE)
P("legFN", ellipse(21, -1.5, 6.5, 2.4), "#E7D9C4")
P("legFN", leg(20, -30, 12, 11.5, 14), SLEEVE, None, 0, when="coat")
# --- thân ---
P("body", ellipse(-4, -42, 35, 18), FUR, LINE, 1.6)
P("body", "M -34,-48 C -24,-62 12,-62 26,-52 C 10,-56 -18,-56 -34,-48 Z", FUR_DARK)
P("body", ellipse(-2, -31, 24, 6.5), WHITE)
# áo khoác kẻ caro (mùa lạnh) – fill "houndstooth" được C# thay bằng brush hoa văn
P("body", "M -38,-44 C -38,-62 22,-64 30,-48 C 30,-36 18,-27 4,-26 L -28,-27 C -36,-30 -38,-36 -38,-44 Z",
  "houndstooth", "#333333", 1.4, when="coat")
P("body", "M 30,-48 L 20,-30 L 15,-31 L 24,-50 Z", "#2B2B2B", None, 0, when="coat")
P("body", ellipse(22, -42, 11, 14), WHITE)
# --- cánh gần ---
P("wingN", "M -6,-54 C -10,-70 -22,-86 -40,-92 C -35,-84 -36,-80 -42,-76 C -35,-72 -35,-67 -41,-63 "
           "C -34,-58 -18,-52 -6,-54 Z", WING, WING_LINE, 1.4)
P("wingN", "M -14,-58 C -20,-66 -26,-72 -34,-76", None, WING_LINE, 1.0)
P("wingN", "M -14,-56 C -22,-60 -28,-63 -35,-65", None, WING_LINE, 1.0)
# --- đầu ---
P("head", ellipse(35, -66, 18, 15.5), FUR, LINE, 1.6)
P("head", ellipse(39, -57, 12, 7), WHITE)
P("head", "M 40,-68 Q 56,-70 62,-62 Q 61,-55 46,-54 Q 40,-57 40,-68 Z", WHITE, LINE, 1.2)
P("head", ellipse(61, -63, 4.4, 3.6), NOSE)
P("head", ellipse(62, -64.3, 1.3, 0.8), "#6B6260")
P("head", "M 60,-57 Q 54,-55 48,-57.5", None, "#5A3A26", 1.3, when="mouth:closed")
P("head", "M 47,-57.5 Q 54,-49 61,-57 Q 54,-54 47,-57.5 Z", "#5A2A22", None, 0, when="mouth:open")
P("head", "M 48,-56.5 Q 54,-50 61,-56.5 Q 54,-53.5 48,-56.5 Z", "#5A2A22", None, 0, when="mouth:tongue")
P("head", "M 50,-54 Q 50,-45 55,-45 Q 59,-46 58,-54 Z", "#F07F8C", "#C85566", 1.0, when="mouth:tongue")
P("head", ellipse(40, -75.5, 2.6, 1.6), "#F8E9D2")
P("head", ellipse(43, -70, 3.3, 3.9), EYE, when="eyes:open")
P("head", ellipse(44.2, -71.4, 1.15, 1.15), "#FFFFFF", when="eyes:open")
P("head", "M 39.5,-69 Q 43,-66.5 46.5,-69", None, EYE, 1.6, when="eyes:closed")
P("head", "M 39.5,-68 Q 43,-72.5 46.5,-68", None, EYE, 1.6, when="eyes:happy")
# vòng cổ đỏ + chuông
P("head", "M 18,-58 Q 27,-48 37,-53 L 36,-48.5 Q 26,-43.5 16.5,-54 Z", RED, "#8E2219", 1.0)
P("head", ellipse(28, -44.5, 3.3, 3.3), GOLD, "#A77F10", 1.0, name="bell")
# --- tai gần ---
P("earN", "M 25,-74 Q 24,-93 31,-103 Q 40,-92 41,-77 Z", FUR, LINE, 1.4)
P("earN", "M 28.5,-77 Q 28.5,-90 31.5,-97 Q 37,-89 37.5,-79 Z", EAR_IN)
# --- mũ sinh nhật ---
P("head", "M 31,-80 L 40,-108 L 49,-80 Q 40,-76 31,-80 Z", "#5BC0EB", "#2E86AB", 1.2, when="hat")
P("head", "M 33.5,-87 L 46.5,-87 L 45.2,-91 L 34.8,-91 Z M 36.6,-97 L 43.4,-97 L 42.3,-100.5 L 37.7,-100.5 Z",
  "#FDE74C", None, 0, when="hat")
P("head", ellipse(40, -109, 3.8, 3.8), "#FF5E78", None, 0, when="hat")
# --- halo ---
P("halo", ellipse(33, -124, 14, 4.2), None, "#FFD84D", 3.2, glow=True)

# ---------- Tư thế ----------
def T(rot=0, dx=0, dy=0, sy=1, sx=1):
    return {"rot": rot, "dx": dx, "dy": dy, "sx": sx, "sy": sy}

poses = {
    "stand": {},
    "sit": {
        "body": T(-32, 0, -2), "tail": T(55),
        "legBN": T(-70, 0, 0, 0.62), "legBF": T(-70, 0, 0, 0.62),
        "legFN": T(0, -9, -15, 1.5), "legFF": T(0, -9, -15, 1.5),
        "head": T(-4, -11, -24), "wingN": T(30), "wingF": T(30),
    },
    "lie": {
        "body": T(0, 0, 19), "tail": T(70),
        "legBN": T(-88, 2, 0, 0.62), "legBF": T(-88, 2, 0, 0.62),
        "legFN": T(-90, 2, 21), "legFF": T(-90, -6, 21),
        "head": T(0, 6, 19), "wingN": T(14), "wingF": T(14),
    },
    "sleep": {
        "body": T(0, 0, 19), "tail": T(100),
        "legBN": T(-88, 2, 0, 0.62), "legBF": T(-88, 2, 0, 0.62),
        "legFN": T(-90, 2, 21), "legFF": T(-90, -6, 21),
        "head": T(20, 4, 24), "earN": T(-22), "earF": T(-22),
        "wingN": T(18), "wingF": T(18), "eyes": "closed",
    },
    "bellyup": {
        "root": T(0, 0, -4, -1),
        "legFN": T(35), "legFF": T(55), "legBN": T(-30), "legBF": T(-50),
        "head": T(110, 4, 4), "tail": T(150), "wingN": T(160), "wingF": T(170),
        "eyes": "happy", "mouth": "tongue", "haloFixed": [10, 60],
    },
    "jump": {
        "body": T(-12), "legFN": T(-55), "legFF": T(-45), "legBN": T(45), "legBF": T(35),
        "head": T(-8, 0, -4), "earN": T(-18), "earF": T(-18), "tail": T(-10),
    },
    "held": {
        "legFN": T(12, 0, 0, 1.1), "legFF": T(8, 0, 0, 1.1),
        "legBN": T(10, 0, 0, 1.1), "legBF": T(6, 0, 0, 1.1),
        "tail": T(50), "earN": T(-10), "earF": T(-10), "head": T(6, 0, 2),
    },
    "eat": {
        "body": T(10, 0, 2), "head": T(42, 8, 20), "legFN": T(-6, 0, 4, 0.9), "legFF": T(-6, 0, 4, 0.9),
        "tail": T(-15),
    },
    "bow": {  # chó úp mặt / mời chơi
        "body": T(22, 0, 0), "legFN": T(-82, 6, 22), "legFF": T(-82, -2, 22),
        "head": T(-6, 6, 22), "tail": T(-30), "mouth": "tongue",
    },
    "scratch": {
        "body": T(-32, 0, -2), "tail": T(55),
        "legBN": T(-150, 4, -4, 0.9), "legBF": T(-70, 0, 0, 0.62),
        "legFN": T(0, -9, -15, 1.5), "legFF": T(0, -9, -15, 1.5),
        "head": T(18, -11, -20), "eyes": "happy", "wingN": T(30), "wingF": T(30),
    },
    "dig": {
        "body": T(14, 0, 2), "head": T(30, 6, 16), "legFN": T(-30, 0, 2, 0.9), "tail": T(-25),
    },
    "beg": {  # ngồi nhìn bạn chờ đợi
        "body": T(-32, 0, -2), "tail": T(55),
        "legBN": T(-70, 0, 0, 0.62), "legBF": T(-70, 0, 0, 0.62),
        "legFN": T(-20, -9, -15, 1.5), "legFF": T(0, -9, -15, 1.5),
        "head": T(-14, -11, -25), "mouth": "tongue",
    },
}

# Thêm sẵn các tư thế dùng chung khung với 'stand'
for alias in ["walk", "run", "bark", "shake", "sniff", "spin", "pounce", "peek", "stretch", "fall"]:
    poses.setdefault(alias, {})
poses["run"] = {"body": T(-3), "earN": T(-22), "earF": T(-22), "mouth": "tongue", "tail": T(-20)}
poses["bark"] = {"head": T(-12, 0, -2), "mouth": "open", "tail": T(-15)}
poses["sniff"] = {"body": T(6, 0, 1), "head": T(30, 6, 14)}
poses["pounce"] = {"body": T(16, 0, 2), "legFN": T(-40, 0, 6, 0.8), "legFF": T(-40, 0, 6, 0.8),
                   "head": T(-4, 4, 12), "tail": T(-35), "mouth": "tongue"}
poses["fall"] = {"legFN": T(-40), "legFF": T(-30), "legBN": T(30), "legBF": T(20),
                 "earN": T(-30), "earF": T(-30), "tail": T(-30), "mouth": "open"}
poses["stretch"] = poses["bow"]

rig = {"groups": groups, "parts": parts, "poses": poses}

# ---------- Biến đổi (giống C#) ----------
def mul(a, b):  # a rồi b (quy ước vector hàng của WPF)
    return [a[0]*b[0] + a[1]*b[2], a[0]*b[1] + a[1]*b[3],
            a[2]*b[0] + a[3]*b[2], a[2]*b[1] + a[3]*b[3],
            a[4]*b[0] + a[5]*b[2] + b[4], a[4]*b[1] + a[5]*b[3] + b[5]]

def scale_at(sx, sy, cx, cy): return [sx, 0, 0, sy, cx - sx*cx, cy - sy*cy]
def rot_at(deg, cx, cy):
    r = math.radians(deg); c, s = math.cos(r), math.sin(r)
    return [c, s, -s, c, cx - c*cx + s*cy, cy - s*cx - c*cy]
def tr(dx, dy): return [1, 0, 0, 1, dx, dy]
I = [1, 0, 0, 1, 0, 0]

def group_mats(pose):
    mats = {}
    def get(name):
        if name in mats: return mats[name]
        g = groups[name]; p = pose.get(name, {}) if isinstance(pose.get(name, {}), dict) else {}
        cx, cy = g["pivot"]
        m = I
        gs = g.get("scale", 1)
        m = mul(m, scale_at(p.get("sx", 1) * gs, p.get("sy", 1) * gs, cx, cy))
        m = mul(m, rot_at(p.get("rot", 0), cx, cy))
        m = mul(m, tr(p.get("dx", 0), p.get("dy", 0)))
        if g["parent"]: m = mul(m, get(g["parent"]))
        mats[name] = m
        return m
    for n in groups: get(n)
    # halo bám theo đầu (chỉ dời, không xoay)
    if "haloFixed" in pose:
        mats["halo"] = tr(*pose["haloFixed"])
    else:
        hm = mats["head"]; x, y = groups["halo"]["anchor"]
        nx, ny = x*hm[0] + y*hm[2] + hm[4], x*hm[1] + y*hm[3] + hm[5]
        mats["halo"] = tr(nx - x, ny - y)
    return mats

def svg_for(pose_name, flags, ox, oy):
    pose = poses[pose_name]
    eyes = pose.get("eyes", "open"); mouth = pose.get("mouth", "closed")
    active = {f"eyes:{eyes}", f"mouth:{mouth}"} | flags
    mats = group_mats(pose)
    out = [f'<g transform="translate({ox},{oy})">']
    for p in parts:
        if p["when"] and p["when"] not in active: continue
        m = mats[p["group"]]
        fill = p["fill"] or "none"
        if fill == "houndstooth": fill = "url(#hound)"
        st = f'stroke="{p["stroke"]}" stroke-width="{p["sw"]}"' if p["stroke"] else ""
        filt = 'filter="url(#glow)"' if p["glow"] else ""
        out.append(f'<path d="{p["d"]}" fill="{fill}" {st} stroke-linejoin="round" stroke-linecap="round" {filt} '
                   f'transform="matrix({",".join(f"{v:.4f}" for v in m)})"/>')
    out.append(f'<line x1="-70" y1="0" x2="80" y2="0" stroke="#bbb" stroke-width="1"/>')
    out.append(f'<text x="-70" y="22" font-size="12" font-family="sans-serif">{pose_name} {" ".join(sorted(flags))}</text>')
    out.append('</g>')
    return "\n".join(out)

def preview(path, items, scale=2):
    cols = 4; cw, ch = 190, 190
    rows = math.ceil(len(items) / cols)
    W, H = cols*cw, rows*ch
    body = [svg_for(n, f, (i % cols)*cw + 95, (i // cols)*ch + 150) for i, (n, f) in enumerate(items)]
    svg = f'''<svg xmlns="http://www.w3.org/2000/svg" width="{W*scale}" height="{H*scale}" viewBox="0 0 {W} {H}">
<defs>
 <pattern id="hound" width="6" height="6" patternUnits="userSpaceOnUse">
  <rect width="6" height="6" fill="#F4F1EA"/><path d="M0,0 h3 v3 h-3 Z M3,3 h3 v3 h-3 Z M3,0 l3,-1 v2 Z" fill="#26242A"/>
 </pattern>
 <filter id="glow"><feGaussianBlur stdDeviation="1.6" result="b"/><feMerge><feMergeNode in="b"/><feMergeNode in="SourceGraphic"/></feMerge></filter>
</defs>
<rect width="100%" height="100%" fill="#ffffff"/>
{chr(10).join(body)}
</svg>'''
    svg_path = path.replace(".png", ".svg")
    open(svg_path, "w").write(svg)
    subprocess.run(["rsvg-convert", svg_path, "-o", path], check=True)

if __name__ == "__main__":
    out = os.path.join(ROOT, "AngelPet", "Assets", "rig.json")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    with open(out, "w", encoding="utf-8") as f:
        json.dump(rig, f, ensure_ascii=False, indent=1)
    print("wrote", out, len(parts), "parts", len(poses), "poses")
    if "--preview" in sys.argv:
        dest = sys.argv[sys.argv.index("--preview") + 1]
        items = [(n, set()) for n in ["stand", "sit", "lie", "sleep", "bellyup", "jump", "held", "eat",
                                      "bow", "scratch", "dig", "beg", "run", "bark", "sniff", "pounce"]]
        items += [("stand", {"coat"}), ("sit", {"hat"}), ("sit", {"coat", "hat"}), ("fall", set())]
        preview(dest, items)
        print("preview", dest)
