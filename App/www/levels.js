import { makeTeam, teamLevel } from "./core.js";

// Use one real board per level where possible. Keep the alternatives selectable.
const cache = new WeakMap();
export function progression(db, c) {
  if (cache.has(c)) return cache.get(c);
  const U = db.units,
    T = db.traits;
  const mainTraits = new Set(c.ids.flatMap((u) => U[u].traits));
  const candidates = Object.keys(U).filter((u) => !U[u].unlock);
  const levels = [];
  const full = teamLevel(c.ids);
  const max = Math.max(10, full, ...c.variants.map((v) => v.lv));
  for (let lv = 1; lv <= max; lv++) {
    if (lv === full) {
      levels.push({ lv, ids: c.ids, source: "Bài chính", idx: -1 });
      continue;
    }
    // MetaTFT lists its preferred opener first. Endgame samples use a different population.
    const direct = c.variants.find(v => v.lv === lv);
    if (direct) {
      levels.push(chosen(db, c, c.variants.indexOf(direct)));
      continue;
    }
    const next = c.variants.find((v) => v.lv > lv);
    const prior = levels.at(-1)?.ids || [];
    const maxCost = [0, 1, 1, 2, 2, 3, 3, 4, 5, 5, 7, 7][lv];
    const roster = lv <= 3 ? [] : prior.slice();
    while (teamLevel(roster) < lv) {
      const freq = {};
      for (const u of roster) for (const t of U[u].traits) freq[t] = (freq[t] || 0) + 1;
      const score = (u) => {
        const unit = U[u],
          front = unit.rng <= 2;
        const synergy = unit.traits.reduce(
          (sum, t) =>
            sum + (mainTraits.has(t) ? 1.4 : 0) + (freq[t] && T[t].steps.includes(freq[t] + 1) ? 3 : 0),
          0,
        );
        return (
          (c.ids.includes(u) ? 8 : 0) +
          (c.ids[0] === u ? 2 : 0) +
          (next?.ids.includes(u) ? 5 : 0) +
          (prior.includes(u) ? 4 : 0) +
          synergy +
          (roster.length && !roster.some((k) => U[k].rng <= 2 === front) ? 3 : 0) +
          (lv < 5 ? -unit.cost * 0.3 : unit.cost * 0.2)
        );
      };
      const eligible = candidates.filter((u) => !roster.includes(u) && U[u].cost <= maxCost && u !== "DA_BaronNashor19");
      const best = eligible.sort((a, b) => score(b) - score(a))[0];
      if (!best) break;
      roster.push(best);
    }
    levels.push({ lv, ids: roster, source: "Gợi ý AmeeTFT", idx: -lv - 1 });
  }
  cache.set(c, levels);
  return levels;
}
export function chosen(db, c, idx = -1) {
  if (idx >= 0 && c.variants[idx]) {
    const row = c.variants[idx];
    return { ...row, idx, source: row.early ? "MetaTFT · Đầu trận" : "MetaTFT · Cuối trận" };
  }
  if (idx < -1) {
    const generated = progression(db, c).find((v) => v.idx === idx);
    if (generated) return generated;
  }
  return { lv: teamLevel(c.ids), idx: -1, ids: c.ids, source: "Bài chính" };
}
export function lineup(db, c, choice) {
  const cells = makeTeam(db, c, choice.ids);
  const temporary = [];
  if (choice.idx !== -1) {
    // Supplement the actual core builds only when an early board lacks a carry or tank.
    const roles = new Set();
    const role = (u) => (db.units[u].role.includes("Tank") && !(c.hero && u === c.ids[0]) ? "tank" : "damage");
    for (const s of cells) if (s?.items.length) roles.add(role(s.u));
    const filled = cells.filter(Boolean).sort((a, b) => db.units[b.u].cost - db.units[a.u].cost);
    for (const s of filled) {
      if (choice.lv <= 3) s.stars = 1;
      else if (choice.lv < Number(c.style.slice(-1))) s.stars = Math.min(2, s.stars);
      const type = role(s.u);
      if (roles.has(type) || s.items.length) continue;
      const items = db.units[s.u].popular || [];
      if (!items.length) continue;
      s.items = [...items];
      temporary.push(s.u);
      roles.add(type);
    }
  }
  return { lv: choice.lv, source: choice.source, cells, temporary };
}
export function pinBoards(db, c, idx = -1, custom = null) {
  const selected = custom
    ? { lv: teamLevel(custom.filter(Boolean).map(s => s.u)), cells: custom, source: "Bản nháp", temporary: [] }
    : lineup(db, c, chosen(db, c, idx));
  const boards = c ? progression(db, c).map((l) => (l.lv === selected.lv ? selected : lineup(db, c, l))) : [];
  if (!boards.some((l) => l.lv === selected.lv)) boards.push(selected);
  boards.sort((a, b) => a.lv - b.lv);
  return { boards, page: boards.findIndex((l) => l.lv === selected.lv) };
}
