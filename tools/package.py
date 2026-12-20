"""Builds the mod folder and the release zip.

Usage: python3 tools/package.py <path to built OutpostServices.dll> [--test]
--test: adds test_mode.txt (cheap research and buildings, see src/Core/TestMode.cs); the zip name ends in _testmode.
Output: dist/OutpostServices/ (the folder to put in Meitou's mods/) and dist/OutpostServices_<version>.zip.
"""
import json, re, shutil, sys, zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
dll = Path(sys.argv[1])
test = '--test' in sys.argv[2:]
manifest_text = (ROOT/'OutpostServices/meitou.json').read_text(encoding='utf-8')
version = re.search(r'"version"\s*:\s*"([^"]+)"', manifest_text).group(1)
code_version = re.search(r'Version = "([^"]+)"', (ROOT/'src/Core/OutpostServicesMod.cs').read_text()).group(1)
out = ROOT/'dist'/'OutpostServices'
shutil.rmtree(out, ignore_errors=True)
(out/'buildings').mkdir(parents=True)
shutil.copy2(ROOT/'OutpostServices/OutpostServices.mod', out)
shutil.copy2(ROOT/'OutpostServices/meitou.json', out)
shutil.copy2(dll, out/'OutpostServices.dll')
for f in sorted((ROOT/'src/Buildings').glob('*/*.json')):
    (out/'buildings'/f.parent.name).mkdir(exist_ok=True)
    shutil.copy2(f, out/'buildings'/f.parent.name/f.name)
shutil.copy2(ROOT/'README.md', out)
if (ROOT/'OutpostServices/character').is_dir():
    shutil.copytree(ROOT/'OutpostServices/character', out/'character')   # test40: Mars's model (KenshiShop 1.1.5)
if test:
    (out/'test_mode.txt').write_text('OutpostServices test mode: research 200-207 level 1, 1 hour, free; buildings 100-107 cost 1 building material, build speed x100.\nDelete this file to play with normal data.\n', encoding='utf-8')
zpath = ROOT/'dist'/(f'OutpostServices_{code_version}' + ('_testmode' if test else '') + '.zip')
with zipfile.ZipFile(zpath, 'w', zipfile.ZIP_DEFLATED) as z:
    for f in sorted(out.rglob('*')):
        if f.is_file(): z.write(f, f.relative_to(out.parent).as_posix())
print(f'manifest {version}, code {code_version}: {zpath} ({sum(1 for _ in out.rglob("*.json"))} json files)')
