"""Build compact alternatives from the same offline Set 19 snapshot."""
from collections import Counter, defaultdict

def options(uid, equipped, units, items, popularity, detail):
    # Keep an exact three-item swap distinct from a popular item on the unit.
    suggestions = {}
    def add(key, source, count=0, old=None):
        if key in equipped or key in suggestions or key == 'DA_ThiefsGloves':
            return
        if items.get(key,{}).get('group') not in ('Trang bị hoàn chỉnh','Tạo tác'):
            return
        suggestions[key] = dict(id=key,source=source)
        if count: suggestions[key]['count'] = count
        if old: suggestions[key]['old'] = old

    for row in sorted(detail.get('builds',[]),key=lambda r:-r['count']):
        if row['unit'] != uid or row['count'] < 10 or len(row['buildName']) != 3: continue
        base, other = Counter(equipped), Counter(row['buildName'])
        removed, added = list((base-other).elements()), list((other-base).elements())
        if len(removed)==len(added)==1 and 'Emblem' not in removed[0]:
            add(added[0], 'build', row['count'], removed[0])
    pairs = [(v['count'],g['itemNames']) for g in detail.get('itemNames',[])
             for v in g.get('units',[]) if v['units']==uid and v['count']>=20]
    for count, key in sorted(pairs,reverse=True): add(key, 'pair', count)
    for row in popularity['units'].get(uid,{}).get('items',[]): add(row['itemName'], 'unit')
    for key,row in popularity['itemNames'].items():
        if any(u['unit']==uid for u in row.get('units',[])): add(key,'unit')

    role = units[uid]['role']
    if 'Tank' in role:
        flex = ['GargoyleStoneplate','WarmogsArmor','DragonsClaw','BrambleVest','SpiritVisage','SteadfastHeart']
        artifacts = ['MogulsMail','AegisOfDawn','AegisOfDusk','VoidGauntlet']
    elif units[uid]['rng'] <= 2:
        flex = ['Bloodthirster','HandOfJustice','TitansResolve','EdgeOfNight','SteraksGage','Quicksilver']
        artifacts = ['DeathsDefiance','SeekersArmguard','Mittens','InfinityForce']
    elif 'Magic' in role:
        flex = ['SpearOfShojin','JeweledGauntlet','RabadonsDeathcap','NashorsTooth','ArchangelsStaff','GiantSlayer']
        artifacts = ['BlightingJewel','LudensTempest','ZhonyasParadox','LichBane']
    else:
        flex = ['InfinityEdge','Deathblade','LastWhisper','GiantSlayer','GuinsoosRageblade','RedBuff']
        artifacts = ['GoldCollector','InfinityForce','RapidFireCannon','GamblersBlade']
    for key in flex: add('DA_'+key,'role')
    for key in artifacts: add('DA_Artifact_'+key,'role')
    return {field:[v for k,v in suggestions.items() if items[k]['group']==group][:limit]
            for field,group,limit in [('normal','Trang bị hoàn chỉnh',4),('artifacts','Tạo tác',3)]}

def swaps(detail, units, base, variants):
    # Repeated rosters can differ by emblems; retain one real sample, never sum overlapping cohorts.
    pools = defaultdict(dict)
    for table,key in [('options','units_list'),('early_options','unit_list')]:
        for lv,rows in detail.get(table,{}).items():
            for row in rows:
                ids=frozenset(row[key].split('&'))
                if len(ids)+('DA_BaronNashor19' in ids)!=int(lv) or not ids.issubset(units) or row['count']<10: continue
                prev=pools[len(ids)].get(ids)
                if not prev or row['count']>prev['count']: pools[len(ids)][ids]=row
    result={}
    for team in [base]+[v['ids'] for v in variants]:
        current=frozenset(team)
        choices=[]
        for other,row in pools[len(team)].items():
            if len(current-other)!=1: continue
            out, add=next(iter(current-other)),next(iter(other-current))
            if units[add]['n'] in {units[u]['n'] for u in team}: continue
            choices.append(dict(out=out,add=add,count=row['count'],avg=round(row['avg'],2)))
        if choices: result['|'.join(sorted(team))]=sorted(choices,key=lambda x:-x['count'])[:18]
    return result
