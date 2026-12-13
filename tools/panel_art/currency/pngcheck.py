"""Checks icon PNGs from their bytes (standard library only): python -I pngcheck.py <png> [<png> ...]
For each 8-bit RGBA PNG: size, the letter box (alpha >= .5) as a share of the picture and its padding, how close any alpha comes to the
edge, the border alpha, the halo's peak alpha 2-4 px outside the letter, solid pixel counts, the share of the outer 1-4 px of the letter
below 1.5:1 contrast against the panel plate #0f1c2b, dark fringes (edge pixels much darker than the letter beside them, the mark of
a premultiply slip) and edge pixels lighter than the letter beside them (the halo's colour), the U's arm tops / arms / counter, the C's bowl stroke and opening, and the mean hue of the letter.
The kind (U or C) is taken from the file name (uridium / credits / u_ / c_)."""
import colorsys, math, os, struct, sys, zlib


def load(path):
    data = open(path, 'rb').read()
    assert data[:8] == b'\x89PNG\r\n\x1a\n', 'not a PNG'
    pos, idat, w = 8, b'', None
    while pos < len(data):
        n, = struct.unpack('>I', data[pos:pos + 4]); t = data[pos + 4:pos + 8]; body = data[pos + 8:pos + 8 + n]; pos += 12 + n
        if t == b'IHDR':
            w, h, bd, ct = struct.unpack('>IIBB', body[:10]); assert bd == 8 and ct == 6, (bd, ct)
        elif t == b'IDAT':
            idat += body
    raw, st = zlib.decompress(idat), w * 4
    out, prev = bytearray(), bytearray(st)
    for y in range(h):
        f, line = raw[y * (st + 1)], bytearray(raw[y * (st + 1) + 1:(y + 1) * (st + 1)])
        for i in range(st):
            a = line[i - 4] if i >= 4 else 0; b = prev[i]; c = prev[i - 4] if i >= 4 else 0
            if f == 1: line[i] = (line[i] + a) & 255
            elif f == 2: line[i] = (line[i] + b) & 255
            elif f == 3: line[i] = (line[i] + (a + b) // 2) & 255
            elif f == 4:
                p = a + b - c; pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                line[i] = (line[i] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
        out += line; prev = line
    return w, h, out


def lin(v):
    v /= 255
    return v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4


def lum(c):
    return .2126 * lin(c[0]) + .7152 * lin(c[1]) + .0722 * lin(c[2])


def bfs(S, seeds, ok):
    INF = 10 ** 9
    d = [INF] * (S * S)
    q = list(seeds)
    for i in q:
        d[i] = 0
    k = 0
    while k < len(q):
        i = q[k]; k += 1
        x, y = i % S, i // S
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                xx, yy = x + dx, y + dy
                if 0 <= xx < S and 0 <= yy < S:
                    j = yy * S + xx
                    if d[j] > d[i] + 1 and ok(j):
                        d[j] = d[i] + 1; q.append(j)
    return d


def check(path):
    S, h, px = load(path)
    name = os.path.basename(path).lower()
    kind = 'C' if ('credit' in name or name.startswith('c_') or name.startswith('b_c')) else 'U'
    A = [px[i * 4 + 3] for i in range(S * S)]
    sol = [a >= 128 for a in A]
    xs = [i % S for i in range(S * S) if sol[i]]; ys = [i // S for i in range(S * S) if sol[i]]
    x0, x1, y0, y1 = min(xs), max(xs) + 1, min(ys), max(ys) + 1
    anyx = [i % S for i in range(S * S) if A[i]]; anyy = [i // S for i in range(S * S) if A[i]]
    gap = min(min(anyx), min(anyy), S - 1 - max(anyx), S - 1 - max(anyy))
    border = max(A[i] for i in range(S * S) if i % S in (0, S - 1) or i // S in (0, S - 1))
    din = bfs(S, [i for i in range(S * S) if not sol[i]], lambda j: True)
    dout = bfs(S, [i for i in range(S * S) if sol[i]], lambda j: True)
    bg = (15, 28, 43); lbg = lum(bg)
    rim = low = 0
    for i in range(S * S):
        if 1 <= din[i] <= 4:
            a = A[i] / 255
            c = [px[i * 4 + k] * a + bg[k] * (1 - a) for k in range(3)]
            l = lum(c); rim += 1
            if (max(l, lbg) + .05) / (min(l, lbg) + .05) < 1.5:
                low += 1
    halo = max([A[i] / 255 for i in range(S * S) if 2 <= dout[i] <= 4] or [0])
    # fringes: a part-covered edge pixel (alpha .1-.9 on the letter's border) whose colour is far darker or lighter than the solid
    # letter pixels next to it (within 2 px) -> shows as a dark or light outline on white or on black
    fr = lfr = nfr = 0
    for i in range(S * S):
        if 26 <= A[i] <= 230 and dout[i] == 1:
            x, y = i % S, i // S
            nb = [lum(px[j * 4:j * 4 + 3]) for j in (yy * S + xx for yy in range(y - 2, y + 3) for xx in range(x - 2, x + 3)
                                                     if 0 <= xx < S and 0 <= yy < S) if sol[j]]
            if not nb:
                continue
            nfr += 1
            l = lum(px[i * 4:i * 4 + 3])
            if l < min(nb) * .35 - .002:
                fr += 1                             # dark fringe (a premultiply slip: colour times alpha twice)
            elif l > max(nb) * 2.5 + .02:
                lfr += 1                            # lighter than the letter beside it (here: the halo's own colour, by design)
    hs = []
    for i in range(S * S):
        if A[i] >= 250:
            r, g, b = (px[i * 4 + k] / 255 for k in range(3))
            hh, ll, ss = colorsys.rgb_to_hls(r, g, b)
            if ss > .25 and .15 < ll < .9:
                hs.append(hh)
    hue = None
    if hs:
        sx = sum(math.cos(2 * math.pi * v) for v in hs); sy = sum(math.sin(2 * math.pi * v) for v in hs)
        hue = round((math.degrees(math.atan2(sy, sx)) + 360) % 360, 1)
    info = {'file': os.path.basename(path), 'S': S, 'kind': kind, 'h': round((y1 - y0) / S, 4), 'w': round((x1 - x0) / S, 4),
            'pad_lrtb': (x0, S - x1, y0, S - y1), 'alphaGapToEdge': gap, 'borderAlpha': border, 'haloPeak': round(halo, 3),
            'solid50': sum(sol), 'solid75': sum(1 for a in A if a >= 191), 'rimLow': round(low / max(rim, 1), 4),
            'darkFringe': '%d/%d' % (fr, nfr), 'lighterEdge': lfr, 'hue': hue}
    cy = (y0 + y1) // 2

    def runs(y):
        r, st = [], -1
        for x in range(S + 1):
            on = x < S and sol[y * S + x]
            if on and st < 0: st = x
            if not on and st >= 0: r.append((st, x - st)); st = -1
        return r
    if kind == 'U':
        mid = (x0 + x1) // 2
        def top(a, b):
            for y in range(S):
                if any(sol[y * S + x] for x in range(a, b)): return y
        info['armTops'] = (top(0, mid), top(mid, S))
        r = runs(y0 + round(.40 * (y1 - y0)))
        if len(r) == 2: info['arms'] = (r[0][1], r[1][1]); info['counter'] = r[1][0] - r[0][0] - r[0][1]
    else:
        r = runs(cy)
        if r: info['bowl'] = r[0][1]
        gaps = {}
        for x in range(x0, x1):                     # the gap between the arms in each column (where both are there)
            ya = next((y for y in range(cy, -1, -1) if sol[y * S + x]), None)
            yb = next((y for y in range(cy, S) if sol[y * S + x]), None)
            if ya is not None and yb is not None and not sol[cy * S + x]: gaps[x] = yb - ya - 1
        xm = x0 + (y1 - y0) // 2                    # the bowl's centre (its outer radius is half the height); the mouth is the narrowest gap right of it
        op = min([g for x, g in gaps.items() if x >= xm] or [-1])
        info['open'] = op
    return info


if __name__ == '__main__':
    for p in sys.argv[1:]:
        print(check(p))
