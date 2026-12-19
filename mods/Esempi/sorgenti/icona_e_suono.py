"""Genera assets/gigante.png (icona 512x512 bianca su trasparente, come quelle del gioco) e assets/corona.wav."""
import math
import os
import struct
import wave
import zlib

assets = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets")
SIZE, SAMPLES = 512, 3


def inside(x, y):
    """Freccia larga verso l'alto con una base staccata: "diventa più grande"."""
    head = 70 <= y <= 250 and abs(x - 256) <= (y - 70) * 1.05
    stem = 250 < y <= 350 and abs(x - 256) <= 78
    base = 385 <= y <= 440 and abs(x - 256) <= 150
    return head or stem or base


rows = bytearray()
for y in range(SIZE):
    rows.append(0)
    for x in range(SIZE):
        hits = sum(inside(x + (i + 0.5) / SAMPLES, y + (j + 0.5) / SAMPLES) for i in range(SAMPLES) for j in range(SAMPLES))
        rows += bytes((255, 255, 255, 255 * hits // (SAMPLES * SAMPLES)))


def chunk(kind, data):
    return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))


with open(os.path.join(assets, "gigante.png"), "wb") as f:
    f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", SIZE, SIZE, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(bytes(rows), 9)) + chunk(b"IEND", b""))

RATE = 44100
notes = [523.25, 659.25, 783.99, 1046.5]
out = [0.0] * int(RATE * 0.75)
for n, freq in enumerate(notes):
    start = int(n * 0.085 * RATE)
    for i in range(start, len(out)):
        t = (i - start) / RATE
        out[i] += 0.22 * math.exp(-7 * t) * (math.sin(2 * math.pi * freq * t) + 0.35 * math.sin(4 * math.pi * freq * t))
with wave.open(os.path.join(assets, "corona.wav"), "wb") as w:
    w.setnchannels(1)
    w.setsampwidth(2)
    w.setframerate(RATE)
    w.writeframes(b"".join(struct.pack("<h", int(max(-1, min(1, s)) * 32767)) for s in out))
