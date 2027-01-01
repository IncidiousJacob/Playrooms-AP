from typing import Dict, List

PALETTES: Dict[str, List[str]] = {
    "pastel":     ["#FFB3BA", "#FFDFBA", "#FFFFBA", "#BAFFC9", "#BAE1FF", "#D7BAFF", "#FFC8E8", "#C8F0EF"],
    "neon":       ["#FF073A", "#FF6EC7", "#FFF01F", "#39FF14", "#04D9FF", "#BC13FE", "#FF5F1F", "#00FFC6"],
    "sunset":     ["#FF4E50", "#FC913A", "#F9D423", "#EDE574", "#E1F5C4", "#FF6F91", "#C34A36", "#845EC2"],
    "ocean":      ["#03045E", "#0077B6", "#00B4D8", "#90E0EF", "#CAF0F8", "#2A9D8F", "#48CAE4", "#023E8A"],
    "forest":     ["#1B4332", "#2D6A4F", "#40916C", "#74C69D", "#B7E4C7", "#6B4226", "#A47148", "#D8F3DC"],
    "candy":      ["#FF5DA2", "#FF9CEE", "#B28DFF", "#6EB5FF", "#85E3FF", "#AFF8DB", "#FFF5BA", "#FFABAB"],
    "monochrome": ["#111111", "#333333", "#555555", "#777777", "#999999", "#BBBBBB", "#DDDDDD", "#F5F5F5"],
    "autumn":     ["#7F2704", "#A63603", "#D94801", "#F16913", "#FD8D3C", "#FDAE6B", "#8C6D31", "#E6B800"],
    "galaxy":     ["#0B0C2A", "#2E1A47", "#5B2A86", "#9A4DCC", "#E0AAFF", "#3A86FF", "#8ECAE6", "#FFFFFF"],
    "retro":      ["#F72585", "#7209B7", "#3A0CA3", "#4361EE", "#4CC9F0", "#FFBE0B", "#FB5607", "#06D6A0"],
    "rainbow":    ["#E40303", "#FF8C00", "#FFED00", "#008026", "#24408E", "#732982", "#FF69B4", "#00CED1"],
    "ice":        ["#E0FBFC", "#C2DFE3", "#9DB4C0", "#5C6B73", "#A8DADC", "#F1FAEE", "#BDE0FE", "#CDB4DB"],
    "fire":       ["#370617", "#6A040F", "#9D0208", "#D00000", "#DC2F02", "#E85D04", "#F48C06", "#FFBA08"],
    "halloween":  ["#FF7518", "#1A1A1A", "#6A0DAD", "#39FF14", "#FFFFFF", "#8B0000", "#FFB347", "#4B0082"],
    "festive":    ["#C1121F", "#2D6A4F", "#FFFFFF", "#FFD700", "#780000", "#40916C", "#E9C46A", "#A8DADC"],
    "earth":      ["#5C4033", "#8B5A2B", "#C19A6B", "#D2B48C", "#6B8E23", "#556B2F", "#A0522D", "#EEDC82"],
    "royal":      ["#4B0082", "#1E1E7A", "#FFD700", "#C0C0C0", "#800020", "#0F52BA", "#B8860B", "#F8F8FF"],
    "bubblegum":  ["#FFC0CB", "#FF69B4", "#FFB6C1", "#DB7093", "#FFE4E1", "#F08080", "#E6E6FA", "#FFDAB9"],
    "toxic":      ["#ADFF2F", "#7FFF00", "#32CD32", "#9ACD32", "#556B2F", "#DFFF00", "#00FF7F", "#2E8B57"],
    "vaporwave":  ["#FF71CE", "#01CDFE", "#05FFA1", "#B967FF", "#FFFB96", "#F2A3FF", "#7DF9FF", "#FFD1F7"],
}


def _hsv(h: float, s: float, v: float) -> str:
    h %= 1.0
    i = int(h * 6)
    f = h * 6 - i
    p, q, t = v * (1 - s), v * (1 - f * s), v * (1 - (1 - f) * s)
    r, g, b = [(v, t, p), (q, v, p), (p, v, t), (p, q, v), (t, p, v), (v, p, q)][i % 6]
    return "#%02X%02X%02X" % (round(r * 255), round(g * 255), round(b * 255))


_TOY_HUES = [0, 30, 55, 120, 215]

_STYLES = {
    "pastel": ((0.25, 0.45), (0.92, 1.00)),
    "deep":   ((0.75, 1.00), (0.35, 0.55)),
    "muted":  ((0.30, 0.55), (0.50, 0.70)),
    "neon":   ((0.90, 1.00), (0.95, 1.00)),
    "light":  ((0.45, 0.65), (0.85, 1.00)),
}


def _hue_dist(a: float, b: float) -> float:
    d = abs(a - b) % 360
    return min(d, 360 - d)


def random_colors(random, count: int = 8) -> List[str]:
    hues: List[float] = []
    for _ in range(count):
        best, best_score = 0.0, -1.0
        for _try in range(200):
            h = random.uniform(0, 360)
            toy = min(_hue_dist(h, t) for t in _TOY_HUES)
            sep = min((_hue_dist(h, o) for o in hues[:5]), default=180.0)
            if toy >= 12 and sep >= 50:
                best = h
                break
            score = min(toy * 1.6, sep)
            if score > best_score:
                best, best_score = h, score
        hues.append(best)
    styles = list(_STYLES)
    random.shuffle(styles)
    out = []
    for i, h in enumerate(hues):
        (s_lo, s_hi), (v_lo, v_hi) = _STYLES[styles[i % len(styles)]]
        out.append(_hsv(h / 360, random.uniform(s_lo, s_hi), random.uniform(v_lo, v_hi)))
    return out


def equipment_colors(random, count: int = 40) -> List[str]:
    return [_hsv(random.random(), random.uniform(0.45, 0.9), random.uniform(0.7, 1.0)) for _ in range(count)]
