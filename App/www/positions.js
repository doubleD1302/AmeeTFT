import { activeTraits, beachInstruments, instrumentSettings } from "./core.js";

const beach = "DA_OceanSong19";
const manager = "DA_Manager19";
const boyBand = "DA_Rakan19_UniqueTrait";

export const boardObjects = {
  instrument: { trait: beach },
  spotlight: { trait: manager, icon: manager, label: "Ô hào quang Quản Lý" },
  clone: { trait: boyBand, icon: "DA_Rakan19", label: "Phân thân Rakan" },
};

// Odd rows start half a hex further to the right, as in the board renderer.
export function adjacent(a, b) {
  const rowA = Math.floor(a / 7), rowB = Math.floor(b / 7);
  const colA = a % 7, colB = b % 7;
  if (rowA === rowB) return Math.abs(colA - colB) === 1;
  return Math.abs(rowA - rowB) === 1 && Math.abs((colA * 2 + rowA % 2) - (colB * 2 + rowB % 2)) === 1;
}

export function suggestedObjects(db, cells, carry, preferences) {
  const traits = new Map(activeTraits(db, cells).map(t => [t.id, t]));
  const placed = [];
  const occupied = cells.flatMap((cell, index) => cell ? [{ cell, index }] : []);
  const empty = new Set(cells.flatMap((cell, index) => cell ? [] : [index]));
  const isDamage = cell => !db.units[cell.u].role.includes("Tank");
  const priority = cell => (isDamage(cell) ? 4 : 1) + cell.items.length * 2 + (cell.u === carry ? 6 : 0);

  if (traits.get(manager)?.on) {
    const target = occupied.reduce((best, entry) => priority(entry.cell) > priority(best.cell) ? entry : best);
    placed.push({ type: "spotlight", index: target.index, targets: [target.index], count: traits.get(manager).n });
  }

  const beachCount = traits.get(beach)?.n ?? 0;
  const instruments = beachCount >= 5 ? 2 : beachCount >= 3 ? 1 : 0;
  const covered = new Set();
  const settings = instrumentSettings(preferences, cells).slice(0, instruments);
  const place = (i, index) => {
    const [icon, label] = beachInstruments[i].find(([key]) => key === settings[i].id);
    const targets = occupied.filter(t => adjacent(index, t.index)).map(t => t.index);
    placed.push({ type: "instrument", index, targets, count: beachCount, group: i, icon, label });
    empty.delete(index);
    targets.forEach(target => covered.add(target));
  };
  // Reserve manual positions before scoring any remaining automatic placements.
  settings.forEach(({ index }, i) => {
    if (index !== null) place(i, index);
  });
  for (let i = 0; i < instruments && empty.size; i++) {
    if (settings[i].index !== null) continue;
    const ranked = [...empty].map(index => {
      const targets = occupied.filter(({ index: target }) => adjacent(index, target));
      const score = targets.reduce((sum, { cell, index: target }) => {
        const isBeach = db.units[cell.u].traits.includes(beach) || cell.items.some(id => db.items[id]?.trait === beach);
        return sum + (priority(cell) + (isBeach ? 4 : 0)) * (covered.has(target) ? .2 : 1);
      }, 0);
      return { index, score };
    }).sort((a, b) => b.score - a.score || b.index - a.index);
    place(i, ranked[0].index);
  }

  const rakan = occupied.find(({ cell }) => cell.u === "DA_Rakan19");
  if (rakan) {
    const amount = rakan.cell.stars >= 3 ? 9 : 2;
    for (let i = 0; i < amount && empty.size; i++) {
      const column = (i % 2 === 0) ? 1 : 5;
      const index = [...empty].sort((a, b) => (Math.floor(a / 7) - Math.floor(b / 7)) * 7
        + Math.abs(a % 7 - column) - Math.abs(b % 7 - column))[0];
      placed.push({ type: "clone", index, targets: [], count: 1 });
      empty.delete(index);
    }
  }
  return placed;
}
