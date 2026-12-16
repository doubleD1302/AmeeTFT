import { fold, styleName } from "./core.js";
import { compCore } from "./comps.js";

export function normalize(text) {
  return fold(text).replace(/\bk da\b/g, "kda").replace(/\b(fast|reroll|lv|lvl)(\d+)/g, "$1 $2");
}

// Keep word boundaries so short Vietnamese words such as "ấn" do not match "tăng".
export function matchesWords(text, query) {
  const words = query.split(" ");
  const source = " " + text + " ";
  return words.every(word => source.includes(" " + word + (words.length > 1 && word.length <= 2 ? " " : "")));
}

export function compIndex(db, c, required) {
  const { units, traits, items, augs } = db;
  const carry = units[compCore(db, c).carry];
  const fields = {
    carry: [carry.n, carry.en],
    units: c.ids.flatMap(id => [units[id].n, units[id].en]),
    traits: c.ids.flatMap(id => units[id].traits.map(t => traits[t].n)),
    gear: Object.values(c.gear).flat().map(id => items[id]?.n),
    required: required.flatMap(r => [r.label, augs[r.id]?.en]),
    style: [styleName(c.style), c.style, c.tier === "–" ? "chưa xếp hạng" : "hạng " + c.tier],
  };
  const titles = [normalize(c.n), normalize(c.en)];
  const index = Object.fromEntries(Object.entries(fields).map(([key, labels]) => [key, normalize(labels.join(" "))]));
  index.all = [...titles, ...Object.values(index)].join(" ");
  return { titles, ...index };
}

export function compScore(index, query, scope = "all") {
  if (!query) return index[scope] ? 1 : 0;
  if (!matchesWords(index[scope], query)) return 0;
  if (index.titles.includes(query)) return 100;
  if (matchesWords(index.carry, query)) return 90;
  if (index.titles.some(title => matchesWords(title, query))) return 80;
  if (matchesWords(index.required, query)) return 70;
  if (query.split(" ").some(word => word.length >= 3 && matchesWords(index.carry, word))) return 60;
  if (matchesWords(index.units, query)) return 50;
  return 30;
}
