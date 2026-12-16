import { activeTraits, fold, tierOrder } from "./core.js";

// A suggested build can contain optional emblems. Only flag one when the
// named trait on a situational board loses a breakpoint without that emblem.
export function compRequirements(db, c) {
  const required = [];
  const hero = db.augs[c.hero];
  if (hero) required.push({ id: c.hero, action: "auginfo", label: "Lõi " + hero.n, icon: hero.icon });
  if (!c.situational) return required;
  const cells = c.ids.map(u => ({ u, stars: c.stars.includes(u) ? 3 : 2, items: c.gear[u] ?? [] }));
  for (const id of new Set(cells.flatMap(cell => cell.items))) {
    const item = db.items[id];
    const trait = item?.trait;
    if (!trait || !c.n.startsWith(db.traits[trait].n + " ")) continue;
    const milestone = board => activeTraits(db, board).find(t => t.id === trait)?.milestone ?? 0;
    const target = milestone(cells);
    const without = cells.map(cell => ({ ...cell, items: cell.items.filter(i => i !== id) }));
    if (target > milestone(without)) {
      required.push({ id, action: "item", label: item.n + " để đạt mốc " + target, icon: true });
    }
  }
  return required;
}

export function compCore({ units }, c) {
  const title = ` ${fold(c.n)} `;
  const named = c.ids
    .map(id => ({ id, index: title.indexOf(` ${fold(units[id].n)} `) }))
    .filter(({ index }) => index >= 0)
    .sort((a, b) => a.index - b.index);
  // The first champion in the comp name takes priority over the first recorded build.
  const geared = c.ids.filter(id => c.gear[id]?.length);
  const carry = named[0]?.id
    ?? (c.style.startsWith("lvl") ? geared.find(id => c.stars.includes(id)) : undefined)
    ?? geared[0]
    ?? c.ids[0];
  const isDamage = id => !units[id].role.includes("Tank");
  const damage = isDamage(carry) || c.hero ? carry :
    named.find(({ id }) => geared.includes(id) && isDamage(id))?.id ?? geared.find(isDamage) ?? carry;
  return { carry, damage, companion: named[1]?.id };
}

export function groupComps(db, comps = db.comps) {
  const order = new Map(comps.map((c, i) => [c.id, i]));
  const ranked = [...comps].sort((a, b) => tierOrder(a.tier) - tierOrder(b.tier) || b.count - a.count);
  const groups = new Map();
  for (const c of ranked) {
    const { carry } = compCore(db, c);
    // Alternate champion forms share one displayed carry. Each board keeps its own stats.
    const name = db.units[carry].n;
    if (!groups.has(name)) groups.set(name, { main: c, carry, variants: [] });
    else groups.get(name).variants.push(c);
  }
  return [...groups.values()].sort((a, b) => order.get(a.main.id) - order.get(b.main.id));
}
