import { boardAdvice, overlaySteps, roadmap } from "../App/www/roadmap.js";
import { augmentFits } from "../App/www/augment-fit.js";
import { swapsFor } from "../App/www/flex.js";
import { compCore, compRequirements, groupComps } from "../App/www/comps.js";
import fs from "node:fs";
import assert from "node:assert/strict";
import { validate, makeTeam, activeTraits, teamCode, fold, teamLevel, suggestedAugments } from "../App/www/core.js";
import { suggestedObjects, adjacent } from "../App/www/positions.js";
import { classify, explain } from "../App/www/coach.js";
import { pinBoards, progression, chosen, lineup } from "../App/www/levels.js";
const d = JSON.parse(fs.readFileSync(process.env.NHIPCO_OUT || "App/www/data/catalog.json", "utf8"));
const {byAug, byComp} = augmentFits(d);
for (const [id,a] of Object.entries(d.augs)) {
  assert.match(a.tier,/^[SABCD]$/,id);
  assert(byAug[id].length, "Missing team recommendations for "+id);
  for (const {c,carry,reason,score} of byAug[id]) {
    assert.equal(byComp[c.id][id], score);
    assert(score>0 && reason && !reason.includes("undefined") && c.ids.includes(carry));
    if (c.hero || id.endsWith("_HeroAugment")) assert.equal(c.hero,id);
    if (id.endsWith("Heartsteel_SmallSquad")) {
      const n=c.ids.filter(u=>d.units[u].traits.includes("DA_Heartsteel19")).length;
      assert(n>0 && n<3);
    }
    if (id==="DA_DuplicatorDeal") assert(!c.stars.length);
    if (id==="DA_19_HundredPercentChanceOfSlay") assert(c.ids.includes("DA_Kaisa19") && c.ids.includes("DA_Evelynn19"));
  }
}
console.log("Augments with tier and teams",Object.keys(byAug).length);
const beach = "DA_OceanSong19";
const beachUnits = Object.keys(d.units).filter(id => d.units[id].traits.includes(beach));
const cell = (u, stars = 2, items = []) => ({ u, stars, items });
const beachRank = (count) => activeTraits(d, beachUnits.slice(0, count).map(id => cell(id))).find(t => t.id === beach);
assert.deepEqual(d.traits[beach].steps, [3, 5, 7]);
assert.equal(beachRank(2).on, false);
assert.match(beachRank(3).reward, /^1 nhạc cụ/);
assert.match(beachRank(5).reward, /^2 nhạc cụ/);
assert.equal(beachRank(7).milestone, 7);
const beachEmblem = "DA_Oceansong19_Emblem";
const beachWithEmblem = activeTraits(d, [cell("DA_Jax19", 2, [beachEmblem]), cell(beachUnits[0]),
  cell(beachUnits[1], 2, [beachEmblem]), cell(beachUnits[1])]).find(t => t.id === beach);
assert.equal(beachWithEmblem.n, 3);
const savedBeach = { set:19, name:"Beach Pop", cells: Array(28).fill(null) };
savedBeach.cells[0] = cell(beachUnits[0]);
const settings = instruments => validate(d, {...savedBeach, instruments}).instruments;
assert.deepEqual(settings([{id:"bongos",index:22}, {id:"pan-flute",index:22}]),
  [{id:"bongos",index:22}, {id:"pan-flute",index:null}]);
assert.deepEqual(settings([{id:"ukulele",index:0}, {id:"invalid",index:28}]), settings(undefined));
const kda = activeTraits(d, [cell("DA_Gragas19", 3), cell("DA_Evelynn19", 2)]).find(t => t.id === "DA_KDA19");
assert.equal(kda.milestone, 5);
let variants = 0,
  links = 0;
let levels = 0,
  derived = 0;
for (const [k, v] of Object.entries({ ...d.units, ...d.augs, ...d.items, ...d.traits })) {
  assert(v.n);
  if (v.icon !== false) assert(fs.existsSync("App/www/img/" + k + ".png"), k);
}
assert(d.comps.length >= d.meta.publicRows);
const groups = groupComps(d);
assert.equal(new Set(groups.map(g => d.units[g.carry].n)).size, groups.length);
const grouped = groups.flatMap(({main, variants}) => [main, ...variants].map(c => c.id));
assert.deepEqual(grouped.sort(), d.comps.map(c => c.id).sort());
for (const {main, carry, variants} of groups) {
  const primary = compCore(d, main);
  assert.equal(carry, primary.carry);
  for (const v of variants) {
    assert("SABCD–".indexOf(main.tier) <= "SABCD–".indexOf(v.tier));
    const core = compCore(d, v);
    assert.equal(d.units[core.carry].n, d.units[carry].n);
  }
}
const groupOf = id => groups.find(({main, variants}) => main.id === id || variants.some(c => c.id === id));
// Identity, tiers and exact lineups are assertions about this historical sample only.
const initialSnapshot = d.meta.date === "2026-12-16T11:52:56.575000+00:00";
if (initialSnapshot) {
  const required = id => compRequirements(d, d.comps.find(c => c.id === id)).map(r => r.id);
  assert.deepEqual(required("431003"), ["DA_Kennen19_HeroAugment"]);
  assert.deepEqual(required("431006"), [beachEmblem]);
  assert.deepEqual(required("431036"), []); // Already 7 Beach Pop without the emblem.
  assert.deepEqual(required("431001"), []);
  assert.equal(d.units[groupOf("431040").carry].n, "Renata Glasc");
  assert.notEqual(groupOf("431040"), groupOf("431005"));
  assert.notEqual(groupOf("431003"), groupOf("431005"));
  assert.equal(groupOf("431050"), groupOf("431006"));
  assert.equal(groupOf("431053"), groupOf("431006"));
  assert.equal(groupOf("431014"), groupOf("431025"));
  assert.equal(groupOf("431039"), groupOf("431051"));
  assert.equal(groupOf("431003").main.tier, "S");
  assert.equal(groupOf("431003").variants.find(c => c.id === "431043").tier, "–");
  assert.deepEqual(groupOf("431032").variants.map(c => c.id), ["431041", "431044"]);
}
const scripts = new Set();
let checkpoints = 0;
for (const entry of [...Object.values(d.units), ...Object.values(d.items), ...Object.values(d.augs)]) {
  assert(["S","A","B","C","D","–"].includes(entry.tier));
  if (entry.group && entry.tier !== "–") assert(entry.samples >= 1000 && entry.avg >= 1 && entry.avg <= 8);
}
for (const c of d.comps) {
  const main = makeTeam(d,c);
  for (const [id,pos] of Object.entries(c.board)) assert.equal(main[pos]?.u,id);
  assert.equal(teamLevel(c.ids), chosen(d,c).lv);
  assert.equal(progression(d,c).find(v => v.lv === teamLevel(c.ids)).idx,-1);
  assert.deepEqual(main.filter(s=>s?.stars===3).map(s=>s.u).sort(),[...c.stars].sort());
  if (c.hero) assert.equal(suggestedAugments(d,c)[0],c.hero);
  for (const s of main.filter(Boolean)) assert.deepEqual(s.items,c.gear[s.u] || []);
  for (const [u,gear] of Object.entries(c.flex)) {
    for (const [group,kind] of [["normal","Trang bị hoàn chỉnh"],["artifacts","Tạo tác"]]) {
      assert(gear[group].length>0);
      const used=new Set(c.gear[u]);
      for(const v of gear[group]) {
        assert.equal(d.items[v.id].group,kind);
        assert(!used.has(v.id));
        used.add(v.id);
        if(v.source==="build") assert(c.gear[u].includes(v.old) && v.count>=10);
      }
    }
  }
  for(const ids of [c.ids,...progression(d,c).map(l=>l.ids),...c.variants.map(l=>l.ids)]) {
    const swaps=swapsFor(d,c,ids);
    if(ids===c.ids) assert(swaps.length,c.n);
    for(const s of swaps) {
      assert(ids.includes(s.out) && !ids.includes(s.add) && d.units[s.add]);
      if(ids===c.ids) assert.notEqual(s.out,c.ids[0]);
    }
  }
  const plan = roadmap(d,c);
  assert.equal(plan[0].round,"2-1");
  const hints = overlaySteps(d,c);
  assert.equal(hints.length, plan.length);
  for (const [index, [round, text, level, , , rows]] of hints.entries()) {
    assert.equal(round, plan[index].round);
    assert.equal(level, plan[index].lv);
    assert(!/undefined|null|NaN|Dựng khung|đón sát thương/.test(text));
    assert(rows.every(([,copy,key]) => copy.length > 20 && (d.units[key] || d.items[key])));
  }
  scripts.add(plan.map(s=>s.summary).join(" "));
  for (const [i,s] of plan.entries()) {
    checkpoints++;
    assert(!i || (s.round > plan[i-1].round && s.lv >= plan[i-1].lv));
    assert.equal(teamLevel(s.ids),s.lv);
    assert.deepEqual(s.ids,chosen(d,c,s.idx).ids);
    assert(s.ids.includes(s.owner));
    assert(s.items.length && s.items.every(k=>d.items[k]));
    assert.deepEqual(s.items,lineup(d,c,chosen(d,c,s.idx)).cells.find(slot=>slot?.u===s.owner).items);
    assert(!s.aug || (c.links[s.aug] && d.augs[s.aug].rounds.includes(s.round)));
    assert(!s.measured || c.levels.some(([level,round])=>level===s.lv&&round===s.round));
    assert(!/undefined|null|NaN/.test(s.summary));
  }
  const track = progression(d, c);
  const bundle = pinBoards(d, c);
  assert.deepEqual(
    track.slice(0, 10).map((l) => l.lv),
    [1, 2, 3, 4, 5, 6, 7, 8, 9, 10],
  );
  assert.equal(bundle.boards[bundle.page].source, "Bài chính");
  for (const p of track) {
    const result = lineup(d, c, chosen(d, c, p.idx));
    assert.equal(result.lv, p.lv);
    for (const trial of [true, false]) {
      const { title, rows } = boardAdvice(d, c, result, trial);
      assert(title && rows.length >= 2);
      assert(rows[0][4].brief.length > 10);
      for (const [, , key, owner, detail] of rows) {
        if (detail.brief) assert(!/undefined|null|NaN/.test(detail.brief));
        if (detail.guard != null) {
          assert.equal(result.cells[detail.guard].u, key);
          assert.equal(result.cells[detail.dealer].u, detail.lead);
        }
        if (detail.transfer) assert(owner && d.units[detail.transfer] && c.gear[detail.transfer].includes(key));
      }
      for (const [, text, key, owner] of rows) {
        assert(!/undefined|null|NaN/.test(text));
        assert(result.cells.some(s => s && (owner ? s.u === owner && s.items.includes(key) : s.u === key)));
        assert(fs.existsSync("App/www/img/" + key + ".png"));
      }
    }
    assert.equal(teamLevel([...new Set(result.cells.filter(Boolean).map((s) => s.u))]), p.lv);
    const objects = suggestedObjects(d,result.cells,compCore(d,c).carry);
    const count = activeTraits(d,result.cells).find(t=>t.id===beach)?.n || 0;
    assert.equal(objects.filter(o=>o.type==="instrument").length,count>=5?2:count>=3?1:0);
    assert.equal(new Set(objects.map(o=>o.index)).size,objects.length);
    for (const o of objects) {
      assert(o.index>=0 && o.index<28);
      if(o.type!=="spotlight") assert.equal(result.cells[o.index],null);
      if(o.type==="instrument") assert(o.targets.length && o.targets.every(i=>result.cells[i] && adjacent(i,o.index)));
    }
    assert(
      result.cells.some((s) => s?.items.length),
      "Missing items " + c.id + " level " + p.lv,
    );
    validate(d, { cells: result.cells, set: 19, name: c.n });
    if (p.idx < -1) derived++;
    levels++;
  }
  assert(c.avg >= 1 && c.avg <= 8 && c.win <= c.top && c.top <= 100 && c.count > 0);
  for (const id of Object.keys(c.links)) {
    assert(d.augs[id]);
    links++;
  }
  for (const v of c.variants) assert.equal(teamLevel([...new Set(v.ids)]), v.lv);
  for (const ids of [c.ids, ...c.variants.map((t) => t.ids)]) {
    const cells = makeTeam(d, c, ids);
    assert.equal(ids.length, cells.filter(Boolean).length);
    validate(d, { cells, set: 19, name: c.n });
    activeTraits(d, cells);
    if (ids.length <= 10) assert.match(teamCode(d, ids), /^02[0-9a-f]{30}TFTSet19$/);
    variants++;
  }
}
assert.equal(scripts.size,d.comps.length);
console.log({ levels, derived, checkpoints, scripts: scripts.size });
assert.throws(() => validate(d, { name: "x", set: 19, cells: [{ u: "unknown" }] }));
assert.throws(() =>
  validate(d, { name: "x", set: 19, cells: Array(28).fill({ u: "__proto__", items: [], stars: 1 }) }),
);
assert.equal(teamCode(d, []), "");
assert.equal(fold("Đội Hình NÂNG CẤP"), "doi hinh nang cap");
const sample = {
  431010: "024213fe4033fc44941140f000000000TFTSet19",
  431000: "023f23f041643043f44242e444000000TFTSet19",
  431005: "0240742744a40f438412411413000000TFTSet19",
  431022: "023fa3f640a40543742d447000000000TFTSet19",
  431008: "024393ef3f743d43e3f840e000000000TFTSet19",
};
const chunks = (s) => s.slice(2, 32).match(/.../g).sort();
for (const [k, code] of Object.entries(sample)) {
  const c = d.comps.find((c) => c.id === k);
  if (c && initialSnapshot) assert.deepEqual(chunks(teamCode(d, c.ids)), chunks(code));
}
const queries = {
  econ: ["tích lãi", "Quản lý vàng", "giữ tiền ra sao", "giữ kinh tế đầu trận"],
  level: ["mốc lên cấp", "khi nào mua xp", "lên level lúc nào", "có nên fast 8"],
  gear: ["chủ lực cầm trang bị nào", "đồ gì cho tank", "ghép đồ sớm", "trang bị ưu tiên cho bài"],
  roll: ["nên roll ở cấp nào", "slow roll", "dừng roll lúc nào", "chơi reroll thế nào"],
  aug: ["so sánh ba nâng cấp", "nên lấy lõi nào", "lõi cho bài", "xếp hạng augment"],
  position: ["đặt tank ở đâu", "đổi bên", "vị trí xếp cờ", "bảo vệ tuyến sau"],
  plan: ["hướng dẫn chơi bài", "phân tích giáo án", "cách chơi đội hình"],
  other: ["thời tiết", "đường đi hà nội", ""],
};
let wrong = [],
  n = 0;
for (const [label, tests] of Object.entries(queries))
  for (const q of tests) {
    n++;
    if (classify(q) !== label) wrong.push([q, label, classify(q)]);
  }
console.log({ comps: d.comps.length, boards: variants, links, intents: n, wrong });
assert.equal(wrong.length, 0);
for (const c of d.comps)
  for (const id in c.links) {
    const result = explain(d, c, "so sánh nâng cấp", [id]);
    assert(result.body.includes(d.augs[id].n));
    assert(result.body.includes(c.links[id]));
  }
