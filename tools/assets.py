"""Cache public Riot Data Dragon data and artwork for the Windows client."""
import concurrent.futures as futures, json, re, threading, time
from pathlib import Path
import requests

version = '16.24.1'
base = f'https://ddragon.leagueoflegends.com/cdn/{version}/'
cache = Path('.cache')
cache.mkdir(exist_ok=True)
out = Path('App/www/img')
out.mkdir(parents=True,exist_ok=True)
local = threading.local()
def download(job):
    url,dest = job
    if dest.exists() and dest.stat().st_size > 100: return
    if not hasattr(local,'session'): local.session=requests.Session()
    for n in range(3):
        try:
            r=local.session.get(base+url.replace('+','%2B'),timeout=18)
            if r.status_code in (403,404): break
            r.raise_for_status()
            if dest.suffix=='.png': assert r.content.startswith(b'\x89PNG')
            else: assert 'data' in r.json()
            dest.write_bytes(r.content)
            return
        except (AssertionError,ValueError,requests.RequestException):
            time.sleep(1+n)
    print('missing',url,flush=True)
if __name__=='__main__':
    with futures.ThreadPoolExecutor(6) as pool:
        list(pool.map(download,[(f'data/{lang}/tft-{key}.json',cache/f'{lang}{key}.json') for key in ['champion','augments','item','trait','unlockable'] for lang in ['vi_VN','en_US']]))
        jobs=[]
        for key in ['champion','augments','item','trait']:
            for id,u in json.loads((cache/f'vi_VN{key}.json').read_bytes())['data'].items():
                assert re.fullmatch('[a-zA-Z0-9_+]+',id)
                img=u['image']
                for k in (['icon','full'] if key=='champion' else ['full']):
                    if img.get(k):jobs.append((f"img/{img['group']}/{img[k]}",out/(id+('_wide' if key=='champion' and k=='full' else '')+'.png')))
        list(pool.map(download,jobs))
        print('Cached',len(list(out.glob('*.png'))),'of',len(jobs))

