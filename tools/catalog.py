"""Build a verified offline snapshot. No credentials, player IDs or raw pages enter the app."""
import json, re, datetime, collections, os
from pathlib import Path
from ratings import rate
from flex import options as gear_options, swaps
from assets import cache, out, version
public=Path(os.getenv('NHIPCO_STAGE',cache/'public'))
def read(f): return json.loads(f.read_bytes())
def riot(key,lang='vi_VN'):return read(cache/(lang+key+'.json'))['data']
def get(key):return read(public/(key+'.json'))
def idx(data):return {x['apiName']:x for x in data}
def clean(s):
    return re.sub(r'\s+',' ',re.sub(r'<[^>]+>',' ',s or '')).strip()
def render(x):
    def rep(m):
        val=(x.get('curveValues') or {}).get(m[1],[])
        if not val:return '…'
        v=val[0][-1]
        return f'{v*100:g}%' if 'format="percent"' in m[0] else str(v)
    return clean(re.sub(r'<TFTCurveTable row="([^"]+)"[^>]*>',rep,x.get('desc') or ''))

def trait_catalog(names, localized, english):
    traits={}
    for key, name in names.items():
        raw=localized.get(key) or english[key]
        effects=collections.defaultdict(list)
        curves=raw.get('curveTable') or raw.get('curveValues') or {}

        def description(value, tier=1):
            def replace_curve(match):
                attrs=dict(re.findall(r'([\w]+)="([^"]*)"',match[0]))
                values=curves.get(attrs.get('row'),[])
                if not values:return '…'
                column=int(attrs.get('column',tier))
                num=next((v for k,v in reversed(values) if k<=column),values[0][1])
                fmt=attrs.get('format')
                if fmt=='minus1':return f'{(num-1)*100:g}%'
                if fmt in ('percent','p'):return f'{num*100:g}%'
                return f'{num:g}'

            symbols={'AS':'Tốc Độ Đánh','AP':'SMPT','AD':'SMCK','Health':'Máu','Armor':'Giáp','MR':'Kháng Phép','Star':'★'}
            value=re.sub(r'<TFTCurveTable\b[^>]*>',replace_curve,value or '')
            value=re.sub(r'<img id="icon\.(\w+)"\s*/>',lambda m:' '+symbols.get(m[1],'')+' ',value)
            value=re.sub(r'<TFTAttribute\b[^>]*>','…',value)
            return clean(value)

        steps=sorted({e['minUnits'] for e in raw['effects'] if e['minUnits']>0})
        for e in raw['effects']:
            step=e['minUnits']
            if step<=0 or not e.get('desc'):continue
            content=re.sub(r'^\(\s*[\d…]+\s*(?:★\s*)?\)\s*','',description(e['desc'],steps.index(step)+1))
            if content and content not in effects[step]:effects[step].append(content)
        info=dict(n=name['name'],steps=steps,desc=description(raw.get('desc')))
        if effects:info['effects']=dict(effects)
        if raw.get('type')=='unique':info['unique']=True
        traits[key]=info

    # Riot's Set 19 overview and the in-game reward table. The feed only includes a zero-unit placeholder.
    traits['DA_OceanSong19'].update(steps=[3,5,7], rewards={3:'1 nhạc cụ đặt trên bàn',5:'2 nhạc cụ đặt trên bàn'}, effects={
        3:['Nhận 1 nhạc cụ. Đặt cạnh đồng minh cần cường hóa.'],
        5:['Có tổng cộng 2 nhạc cụ. Đồng minh Beach Pop được cường hóa nhận thêm Tốc Độ Đánh và hồi Năng Lượng.'],
        7:['Gió biển định kỳ hồi Máu và Năng Lượng cho tướng Beach Pop.'],
    })
    traits['DA_KDA19']['count']='stars'
    traits['DA_MysticInstrument19']['steps']=[5]
    traits['DA_MysticInstrument19']['count']='collection'
    traits['DA_Collab19']['count']='match'
    for key, rewards in {
        'DA_Heavenscale19':{4:'Chọn 1 Cuộn Thư'},
        'DA_Heartsteel19':{3:'Chọn 1 Bias',5:'Chọn Bias thứ 2'},
        'DA_Manager19':{2:'1 ô hào quang'},
        'DA_DemonVision19':{3:'Triệu hồi Tượng Ma Quỷ'},
        'DA_IonicSpark19':{7:'Vàng và vật phẩm tiêu thụ theo chu kỳ'},
        'DA_DrMundo19_UniqueTrait':{1:'Hợp Đồng Thu Âm'},
        'DA_Rakan19_UniqueTrait':{1:'Bản sao có thể đặt trên bàn'},
    }.items():traits[key]['rewards']=rewards
    return traits


def add_emblem_traits(items, traits):
    by_name={v['n'].casefold():key for key,v in traits.items() if not v.get('unique')}
    for key, item in items.items():
        if 'emblem' in key.casefold() and item['n'].startswith('Ấn '):
            trait=by_name.get(item['n'].removeprefix('Ấn ').casefold())
            if trait:item['trait']=trait

def champion_ability(unit):
    ability=unit.get('ability') or {}
    numbers=ability.get('attributeValues') or {}
    curves={}
    for row in ability.get('footer') or []:
        if row.get('row') and row.get('values'):
            curves[row['row']]=[v[-1] for v in row['values'][:3]]
    for calc in (ability.get('attributeCalcs') or {}).values():
        for term in calc.get('terms') or []:
            values=term.get('coefficient') or term.get('values')
            if term.get('row') and isinstance(values,list):
                curves.setdefault(term['row'],values[:3])
    def format_value(values, percent=False):
        if not isinstance(values,list) or not all(isinstance(v,(int,float)) for v in values) or not values:
            return ''
        return '/'.join(dict.fromkeys(f'{v*100:g}%' if percent else f'{v:g}' for v in values[:3]))
    desc=re.sub(r'<TFTCurveTable row="([^"]+)"[^>]*>',
        lambda m:format_value(curves.get(m[1]),'format="percent"' in m[0]) or '…',ability.get('desc') or '')
    desc=re.sub(r'<TFTAttribute [^>]*attributeID="([^"]+)"[^>]*>',
        lambda m:format_value(numbers.get(m[1])) or '…',desc)
    return dict(n=ability.get('name') or '',desc=clean(desc),mana=unit.get('stats',{}).get('mana') or 0)
def stamp(n):return datetime.datetime.fromtimestamp(int(n)/1000,datetime.timezone.utc).isoformat()

def slots(ids):
    return len(ids) + ids.count('DA_BaronNashor19')

def level_boards(detail, units):
    # Keep early round statistics and final placements separate. The same board can occur in both.
    variants=[]
    for table,field in [('early_options','unit_list'),('options','units_list')]:
        for level,options in detail.get(table,{}).items():
            seen=set()
            for option in options:
                ids=list(dict.fromkeys(option[field].split('&')))
                roster=frozenset(ids)
                if roster in seen or not roster.issubset(units) or slots(ids)!=int(level) or not 1<=int(level)<=11:
                    continue
                seen.add(roster)
                variant=dict(lv=int(level),ids=ids,count=option['count'],avg=option['avg'])
                if table=='early_options':
                    variant['early']=True
                    variant['roundWin']=round(option['win']*100,1)
                variants.append(variant)
                if len(seen)==2:break
    return sorted(variants,key=lambda v:v['lv'])

def published_board(row, cluster, unit_ids, item_ids):
    if row.get('lineup'):
        units=[unit_ids[unit['id']] for unit in row['lineup']]
        stars=[unit_ids[unit['id']] for unit in row['lineup'] if unit['stars']]
        gear={unit_ids[unit['id']]:[item_ids[k] for k in unit['items']]
              for unit in row['lineup'] if unit['items']}
        board={unit_ids[k.casefold()]:pos for k,pos in row['positions'].items() if k.casefold() in unit_ids}
        priority=[[item_ids[item],n] for item,n in row['priority'] if item in item_ids]
        if set(units)!=set(cluster['units_string'].split(', ')) or not set(board).issubset(units):
            raise ValueError(f"Roster mismatch for {row['name']}")
        if not board or len(set(board.values()))!=len(board) or any(not 0<=n<28 for n in board.values()):
            raise ValueError(f"Invalid positions for {row['name']}")
        return list(dict.fromkeys(units)),list(dict.fromkeys(stars)),gear,board,priority
    units=cluster['units_string'].split(', ')
    gear={b['unit']:b['buildName'][:3] for b in reversed(cluster['builds']) if b['unit'] in units}
    order=list(dict.fromkeys([b['unit'] for b in cluster['builds'] if b['unit'] in units]+units))
    return order,[u for u in cluster['stars'] if u in order],gear,{},[]

def build():
    lookup=get('TFTSet19_latest_en_us')
    vi=get('vi') if (public/'vi.json').exists() else lookup
    tier=get('augments_tiers')
    raw,stats,rows=get('comps_data'),get('comps_stats'),get('rows')
    assert tier['tier_list_set']==stats['tft_set']==raw['tft_set']=='TFTSet19'
    assert str(stats['cluster_id'])==str(raw['cluster_id'])
    patch=stats['resolved_patch']['patch']+(stats['resolved_patch']['b_patch_version'] or '')
    assert patch.startswith('19.')
    units,items,traits,augs={},{},{},{}
    eu=idx(lookup['units']);vu=idx(vi['units']);ei=idx(vi['items']);et=idx(vi['traits']);ea=idx(lookup['augments']);va=idx(vi['augments'])
    unlock=riot('unlockable')
    for k,v in riot('champion').items():
        x=eu[k]; conditions=unlock.get(k,{}).get('conditions',[])
        units[k]=dict(n=v['name'],en=x['name'],cost=v['cost'],traits=x['traitApiNames'],role=x['role'].replace('DA_Role_',''),rng=x['stats'].get('range') or 1,code=x.get('code'),unlock=' · '.join(clean(y['description']) for y in conditions),ability=champion_ability(vu.get(k,x)))
    for k,v in riot('item').items():
        x=ei.get(k,{})
        items[k]=dict(n=v['name'],recipe=x.get('composition') or [],desc=render(x))
    # This non-craftable emblem appears on MetaTFT boards but is missing in Data Dragon 16.24.1.
    k='DA_Manager19_Emblem'
    if k not in items:
        items[k]=dict(n=ei[k]['name'],recipe=[],desc=render(ei[k]))
    # Fallback for early units without a comp-specific build.
    popularity=get('unit_items_processed')
    assert popularity['tft_set']==raw['tft_set']
    rate(units,items,popularity,patch)
    for k,unit in units.items():
        choices=(item['itemName'] for item in popularity['units'].get(k,{}).get('items',[]))
        unit['popular']=[v for v in choices if v in items and len(items[v]['recipe'])==2
                         and 'Emblem' not in v and v!='DA_ThiefsGloves'][:3]
        unit['flex']=gear_options(k,unit['popular'],units,items,popularity,{})
    traits=trait_catalog(riot('trait'),et,idx(lookup['traits']))
    add_emblem_traits(items,traits)
    augvi=riot('augments')
    for row in tier['content']['content']['tierList']:
        for entry in row['content']:
            k=entry['id'];x=ea.get(k);v=augvi.get(k)
            if not x:continue
            augs[k]=dict(n=v['name'] if v else va[k]['name'],en=x['name'],desc=clean(v['description']) if v else render(va[k]),tier=row['label'],rarity=x['rarity'],rounds=x['rounds'],tags=x.get('manual_tags') or [],icon=(out/(k+'.png')).exists())
    # Exclude internal upgrade stages, which never appear as independent choices.
    selectable = {k for k, v in ea.items() if v.get('rounds')} | set(augvi)
    missing = selectable - augs.keys()
    invalid = [k for k, v in augs.items() if v['tier'] not in ('S','A','B','C','D')]
    if missing or invalid:
        raise ValueError(f"Missing or invalid augment tiers: {sorted(missing)}, {invalid}")
    statmap={x['cluster']:x for x in stats['results'] if x['cluster']}
    unit_ids={k.casefold():k for k in units}
    item_ids={k.casefold():k for k in items}
    comps=[]
    clusters=raw['results']['data']['cluster_details']
    for key,x in clusters.items():
        st=statmap.get(key); row=rows.get(key,{})
        if not st or not st.get('count'):continue
        p=st['places'][:8];count=sum(p)
        assert count==st['count']
        detail=public/f'info{key}.json'
        doc=read(detail) if detail.exists() else {}
        d=doc.get('results',{})
        if d and (str(d['cluster'])!=key or doc['tft_set']!=raw['tft_set'] or str(doc['cluster_id'])!=str(raw['cluster_id'])):
            raise ValueError(f'Wrong detail snapshot for {key}')
        order,stars,builds,board,priority=published_board(row,x,unit_ids,item_ids)
        if not set(order).issubset(units) or not order:raise ValueError(order)
        freq=collections.Counter()
        for uid in order:
            active_ids=set(units[uid]['traits'])
            active_ids.update(items[k]['trait'] for k in builds.get(uid,[]) if 'trait' in items[k])
            for trait in active_ids:
                freq[trait]+=(3 if uid in stars else 2) if traits[trait].get('count')=='stars' else 1
        active=[t for t,n in freq.most_common() if t in traits and traits[t]['steps'] and n>=traits[t]['steps'][0] and n>=2]
        name=' '.join((units.get(a['name']) or traits.get(a['name']) or {}).get('n','') for a in x['name']).strip()
        if not name:name=row.get('name') or units[order[0]]['n']
        rawpos=d.get('positioning',{}).get('units',{})
        choices={}
        for uid,info in rawpos.items():
            if uid not in units:continue
            # Numbering starts at the bottom left. Only the row order is reversed.
            indices=[int(i['cell'].split('_')[1])-1 for i in info['positions']]
            choices[uid]=[(3-i//7)*7+i%7 for i in indices if 0<=i<28]
        variants=level_boards(d,units)
        lvls=[(int(l['level']),l['stage']+'-'+l['round']) for l in d.get('levels',[]) if l['stage'] and l['round']]
        actual=[a['aug'] for a in d.get('augments',[]) if a['aug'] in augs]
        hero=next((k for k in x.get('name_string','').split(', ') if k.endswith('_HeroAugment') and k in augs),None)
        links={hero:'Lõi tướng của bài'} if hero else {}
        for aid,aug in augs.items():
            if aid in actual:links[aid]='MetaTFT'
            for t in active:
                label=t[3:].replace('19','')
                if re.match(r'^DA_(19_'+label+r'(Circlet|Crown|PrismaticTour)|'+label+r'19_)',aid,re.I):
                    links.setdefault(aid,'Tộc hệ · '+traits[t]['n'])
        style=x['levelling']
        suggestions=(['RollingForDays','TradeSector','PrismaticTicket','PandorasBench'] if 'lvl' in style else ['BirthdayPresent','ExplosiveGrowth','ExplosiveGrowthPlus','LevelUp','KnowledgeDownload','PatientStudy','EpicRolldown'] if 'Fast' in style else ['PandorasItemsI','BigGrabBag','BoxingLessons','TradeSector'])
        for suffix in suggestions:
            if 'DA_'+suffix in augs:links.setdefault('DA_'+suffix,'Giáo án · '+style)
        def associate(label,*names):
            for suffix in names:
                if 'DA_'+suffix in augs:links.setdefault('DA_'+suffix,label)
        if sum(units[u]['cost']==3 for u in order)>=3:
            associate('Khung nhiều tướng 3 vàng','LegionOfThrees')
        if len(active)>=4:
            associate('Nhiều tộc hệ cùng kích hoạt','StandUnited')
        if units[order[0]]['rng']>2 and sum(units[u]['rng']<3 for u in order)>=4:
            associate('Chủ lực tầm xa · nhiều tướng hàng trước','HoldTheLine')
        ingredients=collections.Counter(i for u in order[:3] for g in builds.get(u,[]) for i in items[g]['recipe'])
        for component,ids in [('NeedlesslyLargeRod',['Staffsmith','StaffSmith1','WandOverflow']),('BFSword',['Swordsmith','SwordSmith1','SwordOverflow']),('GiantsBelt',['BeltSmith1','BeltOverflow']),('RecurveBow',['BackupBows'])]:
            keypart='DA_Component_'+component
            if ingredients[keypart]>=2:
                associate('Nhu cầu đồ · '+items[keypart]['n'],*ids)
        for one,two,aid in [('BFSword','RecurveBow','MarksmanApprentice'),('GiantsBelt','NegatronCloak','TankApprentice'),('TearOfTheGoddess','NeedlesslyLargeRod','CasterApprentice')]:
            if all(ingredients['DA_Component_'+v] for v in (one,two)):
                associate('Có cả hai mảnh trong bộ đồ mẫu',aid)
        pick=re.search(r'Pick Rate\s*([\d.]+)',row.get('stats') or '')
        comps.append(dict(id=key,n=name,en=row.get('name') or name,tier=row.get('tier') or '–',
            style=style,ids=order,stars=stars,gear=builds,links=links,pos=choices,board=board,
            priority=priority,hero=hero,situational=row.get('situational',bool(hero)),variants=variants,
            levels=lvls,details=bool(d),count=count,avg=round(sum((i+1)*n for i,n in enumerate(p))/count,2),
            top=round(sum(p[:4])*100/count,1),win=round(p[0]*100/count,1),pick=pick[1] if pick else None))
        comps[-1]['flex']={u:gear_options(u,g,units,items,popularity,d) for u,g in builds.items() if g}
        comps[-1]['swaps']=swaps(d,units,order,variants)
    comporder='SABCD–'
    comps.sort(key=lambda c:(comporder.find(c['tier']),c['situational'],c['avg'],-c['count']))
    assert len(comps)>10 and len(augs)>250 and all(c['ids'] for c in comps)
    meta=dict(patch=patch,version=version,date=stamp(stats['updated']),tierDate=stamp(tier['updated']),total=len(clusters),rank=stats['filter_adjustment']['rank_filter'],publicRows=len(rows),details=sum(c['details'] for c in comps),variants=sum(len(c['variants']) for c in comps),sourceLinks=sum(v=='MetaTFT' for c in comps for v in c['links'].values()),icons=sum(a['icon'] for a in augs.values()))
    print(meta,len(augs),len(comps))
    if set(rows)-set(clusters) or len(rows)<10 or any(not c['details'] for c in comps if c['id'] in rows):
        raise ValueError('Incomplete detail records, keeping previous catalog')
    if not all(re.fullmatch('[a-zA-Z0-9_+]+',k) for lst in (augs,items,units,traits) for k in lst):
        raise ValueError('Unexpected identifier')
    dest=Path(os.getenv('NHIPCO_OUT','App/www/data/catalog.json'))
    temp=dest.with_suffix('.tmp')
    temp.write_text(json.dumps(dict(meta=meta,units=units,items=items,traits=traits,augs=augs,comps=comps),ensure_ascii=False,separators=(',',':')),encoding='utf8')
    temp.replace(dest)
if __name__=='__main__':build()
