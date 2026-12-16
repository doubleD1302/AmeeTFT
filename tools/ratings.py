"""Relative placement bands, not a publisher's editorial tier list."""
from collections import defaultdict

def item_group(key, item):
    if 'Emblem' in key: return 'Ấn'
    if 'Radiant' in key: return 'Ánh sáng'
    if 'Artifact_' in key: return 'Tạo tác'
    if 'Component_' in key: return 'Mảnh trang bị'
    if key.startswith('DA_Tacticians'): return 'Chiến thuật'
    if len(item['recipe']) == 2: return 'Trang bị hoàn chỉnh'
    if key in ('DA_ZekesHerald','DA_ChaliceOfPower','DA_RanduinsOmen','DA_ZZRotPortal'): return 'Hỗ trợ'
    return 'Đặc biệt'

def assign(entries, stats, group_of):
    groups = defaultdict(list)
    for key, value in entries.items():
        group = group_of(key, value)
        row = stats.get(key, {})
        n, avg = row.get('count', 0), row.get('avg')
        value.update(tier='–', group=group, samples=n, avg=avg)
        if n >= 1000 and avg is not None and group != 'Đặc biệt':
            groups[group].append(value)
    for group in groups.values():
        if len(group) < 4: continue
        # Shrink noisy means toward their group's pooled mean with 1,000 prior samples.
        mean = sum(x['samples'] * x['avg'] for x in group) / sum(x['samples'] for x in group)
        def score(x):
            return (x['avg']*x['samples'] + mean*1000) / (x['samples']+1000)
        ordered = sorted(group, key=score)
        for i, x in enumerate(ordered):
            pct = i / (len(ordered) - 1)
            x['tier'] = 'S' if pct < .10 else 'A' if pct < .35 else 'B' if pct < .70 else 'C' if pct < .90 else 'D'

def rate(units, items, popularity, patch):
    actual = popularity['region_patch_adjustment']['selected_patch']['external_patch']
    if actual != patch: raise ValueError(f'Rating patch {actual} does not match {patch}')
    assign(units, popularity['units'], lambda _, x: f"{x['cost']} vàng")
    assign(items, popularity['itemNames'], item_group)
