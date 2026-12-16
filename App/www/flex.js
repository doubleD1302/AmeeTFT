import { esc as h, activeTraits, teamLevel } from "./core.js";

function thresholds(db, c, ids) {
  const cells = ids.map(u => ({u, stars:c.stars.includes(u) ? 3 : 2, items:c.gear[u]}));
  return Object.fromEntries(activeTraits(db,cells).map(t => [t.id,t.milestone]));
}

export function swapsFor(db,c,ids) {
  const U = db.units, names = new Set(ids.map(u=>U[u].n));
  const core = new Set([c.ids[0], ...(c.style.startsWith("lvl") ? c.stars : [])]);
  const before = thresholds(db,c,ids);
  const safe = ids.filter(u=>!core.has(u));
  const choices = [], used = new Set();
  const eligible = safe.length ? safe : ids.length < 4 ? ids : [];
  function add(row) {
    if (!eligible.includes(row.out) || names.has(U[row.add].n) || used.has(row.add)) return;
    const swapped = ids.map(u=>u===row.out?row.add:u);
    if (teamLevel(swapped) !== teamLevel(ids)) return;
    const after = thresholds(db,c,swapped);
    const changes = [...new Set([...Object.keys(before),...Object.keys(after)])]
      .filter(t=>(before[t]||0)!==(after[t]||0))
      .map(t=>({name:db.traits[t].n,from:before[t]||0,to:after[t]||0}));
    used.add(row.add);
    choices.push({...row,changes});
  }
  const measured = c.swaps?.[ids.slice().sort().join("|")] || [];
  for (const diverse of [true,false]) {
    for (const row of measured) {
      if (diverse && choices.some(s=>s.out===row.out)) continue;
      add(row);
      if (choices.length===5) return choices;
    }
  }
  if (choices.length>=3) return choices;
  const family = u => u.role.includes("Tank") ? "tank" : (u.rng<=2?"melee":"range")+(u.role.includes("Magic")?"AP":"AD");
  const candidates = [];
  const max = [0,1,1,2,2,3,3,4,5,5,7,7][teamLevel(ids)] || 7;
  for (const out of eligible) {
    const a=U[out];
    for (const [id,b] of Object.entries(U)) {
      if (names.has(b.n) || b.unlock || b.cost>max || family(a)!==family(b)) continue;
      const shared=b.traits.filter(t=>a.traits.includes(t)).length;
      const diff=Math.abs(a.cost-b.cost);
      if (!shared && diff>1) continue;
      const score=shared*5+(a.role===b.role?2:0)+(c.ids.includes(id)?4:0)-diff-(c.gear[out]?4:0);
      candidates.push({out,add:id,score,shared});
    }
  }
  for (const row of candidates.sort((a,b)=>b.score-a.score)) {
    add(row);
    if (choices.length>=3) break;
  }
  return choices;
}

function gearFor(db, c, pick, equipped) {
  return pick.ids.filter(u => equipped[u]).map(u => {
    const opts = c.flex[u] || db.units[u].flex;
    const available = list => list.filter(({id, old}) =>
      !equipped[u].includes(id) && (!old || equipped[u].includes(old))).slice(0, 3);
    return { u, normal: available(opts.normal), artifacts: available(opts.artifacts) };
  }).filter(({normal, artifacts}) => normal.length || artifacts.length);
}

function gearLabel(I, {old, source}) {
  return old ? "Thay " + I[old].n : source === "pair" ? "Theo bài" :
    source === "unit" ? "Theo tướng" : "Theo vai trò";
}

const arrow = '<span class="flex-arrow" aria-hidden="true">→</span>';

export function boardFlexView({db, c, pick, equipped, btn, item, portrait}) {
  const {units: U, items: I} = db;
  const gear = gearFor(db, c, pick, equipped);
  const swaps = swapsFor(db, c, pick.ids).map((swap, i) => ({ ...swap, i }));
  const icons = list => [...Map.groupBy(list, v => v.old)].map(([old, choices]) =>
    `<div class="gear-options">
      ${old ? `<span class="gear-source">${item(old)}${arrow}</span>` : ""}
      <div class="board-flex-choices">${choices.map(v =>
        btn("item:" + v.id, item(v.id), "", "gear-option",
          I[v.id].n + " · " + gearLabel(I, v))).join("")}</div>
    </div>`).join("");
  const unitImage = id => `${portrait(id, 30)}<span>${h(U[id].n)}</span>`;

  return `<div class="board-flex">
    ${gear.length ? `<section class="board-flex-gear">
      <h4>Tướng</h4><h4>Đồ flex</h4><h4>Tạo tác</h4>
      ${gear.map(({u, normal, artifacts}) => `<div class="board-flex-loadout">
        <div class="board-flex-owner">${unitImage(u)}</div>
        <div class="board-flex-options">${icons(normal)}</div>
        <div class="board-flex-options">${icons(artifacts)}</div>
      </div>`).join("")}
    </section>` : ""}
    <section class="board-flex-swaps">
      <h4>Tướng thay thế</h4>
      ${[...Map.groupBy(swaps, s => s.out)].map(([out, choices]) => `<div class="board-flex-swap">
        <span class="unit-source">${unitImage(out)}</span>${arrow}
        <div class="board-flex-choices">${choices.map(({add, i, count}) =>
          btn("tryFlex:" + i, unitImage(add), "", "unit-option",
            "Thử " + U[add].n + " thay " + U[out].n + (count ? " · MetaTFT · " + count + " mẫu" : " · Gợi ý AmeeTFT"))).join("")}</div>
      </div>`).join("") || "<small>Chưa có phương án phù hợp ở cấp này.</small>"}
    </section>
  </div>`;
}

