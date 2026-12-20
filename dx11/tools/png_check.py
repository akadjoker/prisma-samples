import pathlib
import random
import struct
import subprocess
import sys
import zlib

from PIL import Image


def chunk(kind, body):
    return struct.pack(">I", len(body)) + kind + body + struct.pack(">I", zlib.crc32(kind + body) & 0xFFFFFFFF)


def pack_row(values, depth):
    if depth == 8:
        return bytes(values)
    if depth == 16:
        return b"".join(struct.pack(">H", v) for v in values)
    out = bytearray()
    per = 8 // depth
    for i in range(0, len(values), per):
        byte = 0
        for k in range(per):
            v = values[i + k] if i + k < len(values) else 0
            byte |= v << (8 - depth * (k + 1))
        out.append(byte)
    return bytes(out)


def paeth(a, b, c):
    p = a + b - c
    pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
    if pa <= pb and pa <= pc:
        return a
    if pb <= pc:
        return b
    return c


def filter_row(kind, row, prior, bpp):
    out = bytearray(len(row))
    for i in range(len(row)):
        a = row[i - bpp] if i >= bpp else 0
        b = prior[i]
        c = prior[i - bpp] if i >= bpp else 0
        pred = (0, a, b, (a + b) // 2, paeth(a, b, c))[kind]
        out[i] = (row[i] - pred) & 255
    return bytes(out)


def scanlines(rows, depth, channels, rng):
    bpp = max(1, channels * depth // 8)
    packed = [pack_row(r, depth) for r in rows]
    prior = bytes(len(packed[0]))
    out = bytearray()
    for n, row in enumerate(packed):
        kind = (n + rng.randrange(5)) % 5
        out.append(kind)
        out += filter_row(kind, row, prior, bpp)
        prior = row
    return bytes(out)


PASSES = [(0, 0, 8, 8), (4, 0, 8, 8), (0, 4, 4, 8), (2, 0, 4, 4), (0, 2, 2, 4), (1, 0, 2, 2), (0, 1, 1, 2)]


def make(path, w, h, depth, ctype, interlace, plte, trns, rng):
    channels = {0: 1, 2: 3, 3: 1, 4: 2, 6: 4}[ctype]
    top = (1 << depth) - 1
    if ctype == 3:
        top = len(plte) // 3 - 1
    pixels = [[rng.randint(0, top) for _ in range(channels)] for _ in range(w * h)]
    if trns is not None and ctype in (0, 2):
        for k in range(0, len(pixels), 5):
            pixels[k] = list(trns)
    if interlace:
        data = b""
        for (x0, y0, dx, dy) in PASSES:
            xs = range(x0, w, dx)
            ys = range(y0, h, dy)
            if len(xs) and len(ys):
                rows = [[v for x in xs for v in pixels[y * w + x]] for y in ys]
                data += scanlines(rows, depth, channels, rng)
    else:
        rows = [[v for x in range(w) for v in pixels[y * w + x]] for y in range(h)]
        data = scanlines(rows, depth, channels, rng)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, depth, ctype, 0, 0, interlace))
    if plte:
        png += chunk(b"PLTE", bytes(plte))
    if trns is not None:
        if ctype == 3:
            png += chunk(b"tRNS", bytes(trns))
        else:
            png += chunk(b"tRNS", b"".join(struct.pack(">H", v) for v in trns))
    packed = zlib.compress(data)
    cut = len(packed) // 2
    png += chunk(b"IDAT", packed[:cut]) + chunk(b"IDAT", packed[cut:]) + chunk(b"IEND", b"")
    pathlib.Path(path).write_bytes(png)
    return model(pixels, depth, ctype, plte, trns)


def model(pixels, depth, ctype, plte, trns):
    out = bytearray()
    scale = 255 // ((1 << depth) - 1) if depth < 8 else 1
    shift = 8 if depth == 16 else 0
    for p in pixels:
        if ctype == 3:
            rgb = plte[p[0] * 3:p[0] * 3 + 3]
            alpha = trns[p[0]] if trns is not None and p[0] < len(trns) else 255
            out += bytes(rgb) + bytes((alpha,))
            continue
        v = [(x * scale) >> shift for x in p]
        if ctype in (0, 2):
            alpha = 0 if trns is not None and list(p) == list(trns) else 255
            out += bytes(v * (3 if ctype == 0 else 1)) + bytes((alpha,))
        elif ctype == 4:
            out += bytes((v[0], v[0], v[0], v[1]))
        else:
            out += bytes(v)
    return bytes(out)


def cases(rng):
    for interlace in (0, 1):
        for depth in (1, 2, 4, 8, 16):
            yield ("grey%d" % depth, 13, 11, depth, 0, interlace, None, None)
        yield ("rgb8", 13, 11, 8, 2, interlace, None, None)
        yield ("rgb16", 13, 11, 16, 2, interlace, None, None)
        yield ("greya8", 13, 11, 8, 4, interlace, None, None)
        yield ("greya16", 13, 11, 16, 4, interlace, None, None)
        yield ("rgba8", 13, 11, 8, 6, interlace, None, None)
        yield ("rgba16", 13, 11, 16, 6, interlace, None, None)
        for depth in (1, 2, 4, 8):
            colours = 1 << depth if depth < 8 else 200
            plte = [rng.randrange(256) for _ in range(colours * 3)]
            yield ("pal%d" % depth, 13, 11, depth, 3, interlace, plte, None)
            yield ("pal%d_trns" % depth, 13, 11, depth, 3, interlace, plte, [rng.randrange(256) for _ in range(max(1, colours // 2))])
        yield ("grey8_trns", 13, 11, 8, 0, interlace, None, [77])
        yield ("grey4_trns", 13, 11, 4, 0, interlace, None, [5])
        yield ("grey16_trns", 13, 11, 16, 0, interlace, None, [4660])
        yield ("rgb8_trns", 13, 11, 8, 2, interlace, None, [10, 20, 30])
        yield ("rgb16_trns", 13, 11, 16, 2, interlace, None, [1000, 2000, 3000])
        yield ("big_rgba8", 131, 97, 8, 6, interlace, None, None)
        yield ("big_rgb8", 131, 97, 8, 2, interlace, None, None)
        yield ("one_pixel", 1, 1, 8, 6, interlace, None, None)
        yield ("one_wide_grey2", 1, 9, 2, 0, interlace, None, None)
        yield ("one_tall_grey1", 17, 1, 1, 0, interlace, None, None)
        yield ("one_wide_pal4", 1, 5, 4, 3, interlace, [1, 2, 3] * 16, None)


def reference(path):
    im = Image.open(path)
    if im.mode == "I":
        raw = im.tobytes()
        out = bytearray()
        for i in range(0, len(raw), 4):
            g = raw[i + 1]
            out += bytes((g, g, g, 255))
        return im.size, bytes(out)
    return im.size, im.convert("RGBA").tobytes()


def main():
    folder = pathlib.Path(sys.argv[1])
    real = pathlib.Path(sys.argv[2])
    host = sys.argv[3:]
    folder.mkdir(parents=True, exist_ok=True)
    rng = random.Random(1234)
    files = []
    models = {}
    for name, w, h, depth, ctype, interlace, plte, trns in cases(rng):
        path = folder / ("%s_i%d.png" % (name, interlace))
        models[path] = make(path, w, h, depth, ctype, interlace, plte, trns, rng)
        files.append(path)
    for source in sorted(real.glob("*.png"))[::7][:6]:
        path = folder / ("real_" + source.name.replace(" ", "_"))
        path.write_bytes(source.read_bytes())
        files.append(path)
    subprocess.run(host + [str(f) for f in files], check=True)
    bad = 0
    for f in files:
        size, want = reference(f)
        out = pathlib.Path(str(f) + ".rgba")
        got = out.read_bytes() if out.exists() else b""
        pil = "identical" if got == want else "DIFFERENT"
        own = "-" if f not in models else ("identical" if got == models[f] else "DIFFERENT")
        if own == "DIFFERENT" or (pil == "DIFFERENT" and own != "identical"):
            bad += 1
        print("%-36s %4dx%-4d PIL %-9s model %s" % (f.name, size[0], size[1], pil, own))
    print("%d files, %d not explained" % (len(files), bad))
    return 1 if bad else 0


sys.exit(main())
