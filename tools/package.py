"""Builds the mod folder and the release zip.

Usage: python3 tools/package.py <path to built OutpostServices.dll>
Output: dist/OutpostServices/ (the folder to put in Meitou's mods/) and dist/OutpostServices_<version>.zip.
"""
import json, re, shutil, sys, zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
dll = Path(sys.argv[1])
manifest_text = (ROOT/'OutpostServices/meitou.json').read_text(encoding='utf-8')
version = re.search(r'"version"\s*:\s*"([^"]+)"', manifest_text).group(1)
code_version = re.search(r'Version = "([^"]+)"', (ROOT/'src/Core/OutpostServicesMod.cs').read_text()).group(1)
out = ROOT/'dist'/'OutpostServices'
shutil.rmtree(out, ignore_errors=True)
(out/'buildings').mkdir(parents=True)
shutil.copy2(ROOT/'OutpostServices/OutpostServices.mod', out)
shutil.copy2(ROOT/'OutpostServices/meitou.json', out)
shutil.copy2(dll, out/'OutpostServices.dll')
for f in sorted((ROOT/'src/Buildings').glob('*/furniture.json')):
    (out/'buildings'/f.parent.name).mkdir()
    shutil.copy2(f, out/'buildings'/f.parent.name/'furniture.json')
shutil.copy2(ROOT/'README.md', out)
zpath = ROOT/'dist'/f'OutpostServices_{code_version}.zip'
with zipfile.ZipFile(zpath, 'w', zipfile.ZIP_DEFLATED) as z:
    for f in sorted(out.rglob('*')):
        if f.is_file(): z.write(f, f.relative_to(out.parent).as_posix())
print(f'manifest {version}, code {code_version}: {zpath} ({sum(1 for _ in out.rglob("*.json"))} json files)')
