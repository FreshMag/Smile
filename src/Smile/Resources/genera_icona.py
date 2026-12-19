"""Genera modalita.png: tessera di puzzle bianca, usata per la scelta "Modalità mod"."""
import os
import struct
import zlib

SIZE, SAMPLES = 256, 3


def circle(x, y, cx, cy, r):
    return (x - cx) ** 2 + (y - cy) ** 2 <= r * r


def inside(x, y):
    left, top, right, bottom, r = 34, 78, 178, 222, 14
    cx, cy = min(max(x, left + r), right - r), min(max(y, top + r), bottom - r)
    body = circle(x, y, cx, cy, r)
    knobs = circle(x, y, 106, 56, 27) or circle(x, y, 200, 150, 27) or (90 <= x <= 122 and 56 <= y <= 90) or (166 <= x <= 200 and 134 <= y <= 166)
    holes = circle(x, y, 52, 150, 25) or (30 <= x <= 52 and 136 <= y <= 164) or circle(x, y, 106, 204, 25) or (92 <= x <= 120 and 204 <= y <= 226)
    return (body or knobs) and not holes


rows = bytearray()
for y in range(SIZE):
    rows.append(0)
    for x in range(SIZE):
        hits = sum(inside(x + (i + 0.5) / SAMPLES, y + (j + 0.5) / SAMPLES) for i in range(SAMPLES) for j in range(SAMPLES))
        rows += bytes((255, 255, 255, 255 * hits // SAMPLES ** 2))


def chunk(kind, data):
    return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))


with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "modalita.png"), "wb") as f:
    f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", SIZE, SIZE, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(bytes(rows), 9)) + chunk(b"IEND", b""))
