import fs from "node:fs";
import assert from "node:assert/strict";
import {
  eligible,
  eligibleComps,
  options,
  craft,
  economy,
  diagnose,
  skillStats,
  reviewTrend,
  frames,
  frameInfo,
  positioning,
  transitions,
  freshLab,
  cleanLab,
  snapshot,
} from "../App/www/training.js";
import { compRequirements } from "../App/www/comps.js";
const db = JSON.parse(fs.readFileSync(process.env.NHIPCO_OUT || "App/www/data/catalog.json", "utf8"));
function inOrder(list) {
  const tiers = list.map((v) => v.c.tier);
  assert(tiers.every((t) => ["S", "A", "B"].includes(t)));
  assert.deepEqual(
    tiers,
    tiers.toSorted((a, b) => "SAB".indexOf(a) - "SAB".indexOf(b)),
  );
}
const empty = freshLab(db, 4);
for (let i = 0; i < 5; i++) {
  let s = freshLab(db, i);
  for (let aug of ["", ...s.picks]) {
    s.aug = aug;
    const { ready, groups, selected, locked } = options(db, s);
    inOrder(ready);
    inOrder(groups.map((g) => g[0]));
    assert(selected && ready.includes(selected));
    for (let group of groups) {
      inOrder(group);
      assert(group.every((v) => db.units[v.carry].n === db.units[group[0].carry].n));
    }
    assert(locked.every((v) => v.missing.length > 0));
    for (let v of ready) assert(v.missing.length === 0 && (!v.c.hero || v.c.hero === aug));
    inOrder(transitions(db, s, selected, ready).map((t) => t.row));
  }
}
let count = 0;
for (let c of db.comps) {
  assert.equal(eligible(c), ["S", "A", "B"].includes(c.tier));
  if (!eligible(c)) continue;
  const s = freshLab(db, 4),
    needs = compRequirements(db, c);
  if (needs.length) assert(!options(db, s).ready.some((v) => v.c.id === c.id));
  s.aug = c.hero || "";
  s.items = needs.filter((r) => r.action === "item").map((r) => r.id);
  const o = options(db, s),
    row = o.ready.find((r) => r.c.id === c.id);
  assert(row);
  for (let lv = 4; lv <= 9; lv++) {
    const choices = frames(db, row, lv);
    assert(choices.length);
    for (let v of choices) {
      const info = frameInfo(db, row, v);
      assert.equal(info.cells.filter(Boolean).length, v.ids.length);
      assert(
        Array.isArray(
          positioning(
            db,
            info,
            info.cells.map((x) => x?.u || ""),
          ),
        ),
      );
      count++;
    }
  }
  inOrder(transitions(db, s, row, o.ready).map((v) => v.row));
}
const original = options(db, empty).selected.c;
const demoted = { ...db, comps: db.comps.map((v) => (v === original ? { ...v, tier: "D" } : v)) };
const saved = snapshot({ ...empty, focus: original.id });
assert.notEqual(options(demoted, cleanLab(demoted, saved)).selected.c.id, original.id);
assert(!options(demoted, saved).ready.some((r) => r.c.id === original.id));
const target = ["DA_GuinsoosRageblade", "DA_JeweledGauntlet"];
const parts = [...db.items[target[0]].recipe, ...db.items[target[1]].recipe];
const rod = "DA_Component_NeedlesslyLargeRod";
assert.equal(craft(db, target, parts).built.length, 2);
parts.splice(parts.indexOf(rod), 1);
assert.equal(craft(db, target, parts).built.length, 1);
assert.equal(craft(db, [target[0], target[0]], [], [target[0]]).owned.length, 1);
assert.equal(economy({ ...empty, gold: 48, xp: 8, buy: 4, reserve: 30 }).rolls, 3);
assert.equal(economy({ ...empty, gold: 12 }).rolls, 0);
assert.equal(
  diagnose({ ...empty, gold: 5, issue: "stuck", copies: 0 }, options(db, empty).selected).action,
  "So phương án xoay",
);
assert.equal(skillStats([{ skill: "aug", correct: false }])[0].key, "aug");
assert.match(
  reviewTrend([
    { round: "4-2", hp: 52, gold: "", level: "" },
    { round: "3-2", hp: 86, gold: "", level: "" },
  ]),
  /Máu -34/,
);
console.log("Training verified", eligibleComps(db).length, "eligible variants,", count, "boards");
