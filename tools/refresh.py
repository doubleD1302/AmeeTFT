"""Rebuild the local catalog for the supported Set 19 release, failing closed."""
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile

import requests

os.chdir(Path(__file__).resolve().parents[1])
cache=Path('.cache')
cache.mkdir(exist_ok=True)
dest=Path('App/www/data/catalog.json')
archive=cache/'previous.json'
with tempfile.TemporaryDirectory(prefix='update-',dir=cache) as tmp:
    stage=Path(tmp)
    if '--offline' not in sys.argv:
        os.environ['NHIPCO_STAGE']=stage.as_posix()+'/'
        subprocess.run(['node','tools/collect.cjs'],check=True,timeout=900)
        stats = json.loads((stage/'comps_stats.json').read_bytes())
        patch = stats['resolved_patch']
        actual = patch['patch'] + (patch['b_patch_version'] or '')
        if actual != json.loads(dest.read_bytes())['meta']['patch']:
            if os.getenv('GITHUB_ACTIONS') == 'true':
                (cache/'new-patch.txt').write_text(actual, encoding='utf-8')
                sys.exit(0)
            raise ValueError(f'Patch {actual} requires a compatible app release')
        vi=requests.get('https://data.metatft.com/lookups/TFTSet19_latest_vi_vn.json',timeout=30)
        vi.raise_for_status()
        (stage/'vi.json').write_bytes(vi.content)
        for tool in ['assets','extra_icons']:
            subprocess.run([sys.executable,'tools/'+tool+'.py'],check=True)
    result=stage/'candidate.json'
    os.environ['NHIPCO_OUT']=str(result)
    subprocess.run([sys.executable,'tools/catalog.py'],check=True)
    candidate=json.loads(result.read_bytes())
    if dest.exists():
        current=json.loads(dest.read_bytes())
        if candidate['meta']['date']<current['meta']['date']:
            raise ValueError('Older than the installed snapshot')
        if current['meta']['patch']!=candidate['meta']['patch']:
            raise ValueError('New patch detected. Check the Riot release and mappings first.')
    subprocess.run(['node','Tests/verify.mjs'],check=True)
    if dest.exists():archive.write_bytes(dest.read_bytes())
    result.replace(dest)
    print('Catalog verified. Run tools/build.ps1 to update the Windows release.')
