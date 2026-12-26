"""Data checks for OutpostServices (no game, no .NET needed).

Usage: python3 tests/data_check.py [KenshiShop/scripts]
- furniture.json of every building: counts, floors and roofs as KenshiShop but for 5 ceiling lamps of the bar and engineering, on the floor they light (460 pieces, 75 roof; police 65 from KenshiShop 1.1.5-test12).
- the C# transform (System.Numerics: Vector3.Transform, q1*q2) matches KenshiShop Transform.world (run with texlua) on every piece.
"""
import json, math, subprocess, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
EXPECTED = {'Bar': ('100-KenshiShop.mod', 98), 'Engineering': ('101-KenshiShop.mod', 44), 'Armour': ('102-KenshiShop.mod', 61),
            'Weapons': ('103-KenshiShop.mod', 68), 'Robotics': ('104-KenshiShop.mod', 17), 'Police': ('105-KenshiShop.mod', 65),
            'Waystation': ('107-KenshiShop.mod', 107)}

def qmul(a, b):  # (w,x,y,z) Hamilton product, as System.Numerics operator*
    aw, ax, ay, az = a; bw, bx, by, bz = b
    return (aw*bw-ax*bx-ay*by-az*bz, aw*bx+ax*bw+ay*bz-az*by, aw*by-ax*bz+ay*bw+az*bx, aw*bz+ax*by-ay*bx+az*bw)

def to_world(origin, rot, p, q):  # FurnitureLayout.ToWorld
    n = math.sqrt(sum(c*c for c in rot)); r = tuple(c/n for c in rot)
    v = qmul(qmul(r, (0.0, *p)), (r[0], -r[1], -r[2], -r[3]))
    return tuple(origin[i]+v[i+1] for i in range(3)), qmul(r, tuple(q))

def main():
    total = roofs = 0
    pieces = {}
    for name, (record, count) in EXPECTED.items():
        data = json.loads((ROOT/'src/Buildings'/name/'furniture.json').read_text())
        objs = data['objects']
        assert data['building'] == record, (name, data['building'])
        assert len(objs) == count, (name, len(objs))
        assert [o['index'] for o in objs] == list(range(1, count+1)), name
        for o in objs:
            assert o['floor'] >= 0 and len(o['p']) == 3 and len(o['q']) == 4, (name, o['index'])
            if o['id'] in ('5418-lights_otto.mod', '45551-changes_otto.mod'):  # hangs under the slab above: hidden with that floor otherwise
                assert o['floor'] == 0 and not o['roof'], (name, o['index'])
        total += count; roofs += sum(o['roof'] for o in objs)
        pieces[record] = objs
        print(f'{name}: {count} pieces, outside={sum(o["outside"] for o in objs)}, roof={sum(o["roof"] for o in objs)}')
    assert total == 460 and roofs == 75, (total, roofs)
    print('furniture totals OK: 460 pieces, 75 roof')

    if len(sys.argv) > 1:
        origin, rot = (1234.5, 67.25, -890.75), (0.8660254, 0.0, 0.5, 0.0)
        lua = ['package.path=arg[1].."/?.lua;"..package.path', "local T=require('Transform')",
               f'local o={{x={origin[0]},y={origin[1]},z={origin[2]}}} local r={{w={rot[0]},x={rot[1]},y={rot[2]},z={rot[3]}}}']
        for rec, objs in pieces.items():
            for o in objs:
                p, q = o['p'], o['q']
                lua.append(f'do local a,b=T.world(o,r,1,{{p={{{p[0]},{p[1]},{p[2]}}},q={{{q[0]},{q[1]},{q[2]},{q[3]}}}}}) '
                           f'print(string.format("%.6f %.6f %.6f %.6f %.6f %.6f %.6f",a.x,a.y,a.z,b.w,b.x,b.y,b.z)) end')
        script = ROOT/'tests/.transform_check.lua'; script.write_text('\n'.join(lua))
        out = subprocess.run(['texlua', str(script), sys.argv[1]], capture_output=True, text=True, check=True).stdout.split('\n')
        script.unlink()
        worst = 0.0; i = 0
        for rec, objs in pieces.items():
            for o in objs:
                ref = [float(x) for x in out[i].split()]; i += 1
                pos, q = to_world(origin, rot, o['p'], o['q'])
                worst = max(worst, max(abs(a-b) for a, b in zip(list(pos)+list(q), ref)))
        assert worst < 1e-3, worst
        print(f'transform OK vs KenshiShop Transform.world: {i} pieces, worst diff {worst:.2e}')

main()
