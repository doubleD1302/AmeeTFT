"""Publish verified game data only. Never copy raw responses or user state."""
import hashlib
import json
from pathlib import Path
import re
import sys
from datetime import datetime

folder = Path(sys.argv[1])
folder.mkdir(parents=True, exist_ok=True)
manifest = folder / 'meta.json'
previous = json.loads(manifest.read_bytes()) if manifest.exists() else {}
patch_notice = Path('.cache/new-patch.txt')
if patch_notice.exists():
    patch = patch_notice.read_text(encoding='utf-8').strip()
    if not re.fullmatch(r'\d+\.\d+[a-z]?', patch):
        raise ValueError('Unexpected patch')
    info = {**previous, 'availablePatch': patch}
else:
    payload = Path('App/www/data/catalog.json').read_bytes()
    data = json.loads(payload)
    meta = data['meta']
    if previous and datetime.fromisoformat(meta['date']) < datetime.fromisoformat(previous['date']):
        raise ValueError('Source snapshot is older than published data')
    if not (10 <= meta['publicRows'] <= len(data['comps']) == meta['total']):
        raise ValueError('Incomplete catalog')
    info = dict(schema=1, patch=meta['patch'], date=meta['date'], version=meta['version'],
                sha256=hashlib.sha256(payload).hexdigest(), size=len(payload))
    (folder/'catalog.json').write_bytes(payload)
manifest.write_text(json.dumps(info, sort_keys=True, indent=2) + '\n', encoding='utf-8', newline='\n')
print(info)
