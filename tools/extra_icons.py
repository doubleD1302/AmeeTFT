from assets import cache,out
import json,re,requests,os
from pathlib import Path
lookup=json.loads((Path(os.getenv('NHIPCO_STAGE',cache/'public'))/'TFTSet19_latest_en_us.json').read_bytes())
for aug in lookup['augments']:
    key=aug['apiName']
    if not re.fullmatch('[a-zA-Z0-9_+]+',key):continue
    file=out/(key+'.png')
    if file.exists() or not aug.get('icon'): continue
    icon=aug['icon'].lower()
    if not re.fullmatch('[a-z0-9_-]+',icon):continue
    r=requests.get('https://cdn.metatft.com/file/metatft/augments/'+icon+'.png',timeout=15)
    if r.status_code==429:break
    if r.ok and r.content.startswith(b'\x89PNG'): file.write_bytes(r.content)
