"""Writes the chief's look (OutpostServices.mod record 11920, CHARACTER_APPEARANCE) as a body file:
OutpostServices/character/bodies/gorn.bod2 (an FCS file, format 16, with that one record). Usage: python3 tools/export_body.py
"""
import struct
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
data = (ROOT/'OutpostServices/OutpostServices.mod').read_bytes()
pos = 0
def i32():
    global pos
    v = struct.unpack_from('<i', data, pos)[0]; pos += 4; return v
def text():
    global pos
    n = i32(); v = data[pos:pos+n]; pos += n; return v.decode('utf-8')
def skip(n):
    global pos
    pos += n

kind = i32()
if kind == 17:
    n = i32(); skip(n)
else:
    assert kind == 16, kind
    i32(); [text() for _ in range(4)]
i32()
found = None
for _ in range(i32()):
    start = pos
    i32(); i32(); i32(); text(); sid = text(); i32()
    for size in (1, 4, 4, 12, 16):
        for _ in range(i32()): text(); skip(size)
    for _ in range(2):
        for _ in range(i32()): text(); text()
    for _ in range(i32()):
        text()
        for _ in range(i32()): text(); skip(12)
    for _ in range(i32()):
        text(); text(); skip(28)
        for _ in range(i32()): text()
    if sid == '11920-KenshiShop.mod': found = data[start:pos]
assert found, 'record 11920 not found'
s = lambda t: struct.pack('<i', len(t.encode())) + t.encode()
out = ROOT/'OutpostServices/character/bodies/gorn.bod2'
out.parent.mkdir(parents=True, exist_ok=True)
out.write_bytes(struct.pack('<ii', 16, 1) + s('') * 4 + struct.pack('<ii', 1, 1) + found)
print(out, out.stat().st_size)
