import { activeTraits, makeTeam, tierOrder } from "./core.js";
import { compCore, compRequirements } from "./comps.js";
import { progression } from "./levels.js";

export const eligible = (c) => ["S", "A", "B"].includes(c?.tier);
export const eligibleComps = (db) =>
  db.comps.filter(eligible).sort((a, b) => tierOrder(a.tier) - tierOrder(b.tier) || b.count - a.count);
export const skills = {
  open: "Đọc bài",
  aug: "Chọn lõi",
  board: "Giữ máu",
  econ: "Kinh tế",
  gear: "Ghép đồ",
  pos: "Xếp bàn",
  pivot: "Xoay bài",
};
export const lesson = {
  open: "So hai hướng dùng chung một món trước khi chốt carry.",
  aug: "Phân biệt lõi mở bài với lõi chỉ bổ sung sức mạnh.",
  board: "Xem tuyến nào gục trước, rồi thay đúng một yếu tố.",
  econ: "Đặt mức vàng giữ lại và trừ tiền mua tướng trước khi roll.",
  gear: "Ghép hai món không dùng trùng linh kiện, giữ một đường chuyển đồ.",
  pos: "Che người cầm đồ và tách các nguồn sát thương ở hàng sau.",
  pivot: "So đồ dùng lại, tuyến trước và tiền mua quân trước khi bán.",
};
export function freshLab(db, sample = 0) {
  const scenarios = [
    [
      ["Annie", "Taric", "Ziggs", "Taric"],
      ["BFSword", "SparringGloves", "RecurveBow"],
      ["BackupBows", "CapitalGainsI", "TeamBuilding"],
    ],
    [
      ["Annie", "Elise", "Yunara", "Ziggs"],
      ["RecurveBow", "NeedlesslyLargeRod", "BFSword"],
      ["BackupBows", "CapitalGainsI", "TeamBuilding"],
    ],
    [
      ["Annie", "Gnar", "Karthus", "Olaf"],
      ["BFSword", "TearOfTheGoddess", "NeedlesslyLargeRod"],
      ["FlowingTears", "KickStart", "CapitalGainsI"],
    ],
    [
      ["Kennen", "Lillia", "Nasus"],
      ["SparringGloves", "NeedlesslyLargeRod", "BFSword"],
      ["Kennen19_HeroAugment", "KickStart", "ItemGrabBag"],
    ],
    [[], [], []],
  ];
  const [units, parts, picks] = scenarios[sample] || scenarios[4];
  return {
    patch: db.meta.patch,
    sample,
    units: units.map((u) => "DA_" + u + "19").filter((u) => db.units[u]),
    parts: parts.map((p) => "DA_Component_" + p).filter((i) => db.items[i]),
    picks: picks.map((i) => "DA_" + i).filter((i) => db.augs[i]?.rounds.includes("2-1")),
    items: [],
    aug: "",
    focus: "",
    level: 4,
    index: 0,
    issue: "",
    gold: 48,
    reserve: 30,
    xp: 8,
    buy: 4,
    spent: 0,
    copies: 3,
    hp: 74,
    loss: 0,
    position: null,
  };
}
export function cleanLab(db, lab) {
  if (!lab || lab.patch !== db.meta.patch) return freshLab(db);
  const next = { ...freshLab(db, 4), ...lab };
  for (const [key, list, max] of [
    ["units", db.units, 12],
    ["parts", db.items, 10],
    ["items", db.items, 9],
  ])
    next[key] = (Array.isArray(lab[key]) ? lab[key] : []).filter((id) => Object.hasOwn(list, id)).slice(0, max);
  next.picks = [0, 1, 2].map((i) => (db.augs[lab.picks?.[i]]?.rounds?.includes("2-1") ? lab.picks[i] : ""));
  if (!next.picks.includes(next.aug)) next.aug = "";
  if (!Number.isInteger(next.level) || next.level < 4 || next.level > 9) next.level = 4;
  if (!db.comps.some((c) => c.id === next.focus && eligible(c))) next.focus = "";
  return next;
}
const subtract = (stock, used) => {
  const rest = stock.slice();
  for (const id of used) {
    const i = rest.indexOf(id);
    if (i < 0) return null;
    rest.splice(i, 1);
  }
  return rest;
};
// Search at most three carry slots. A component or completed item can only fill one slot.
export function craft(db, wanted, parts, items = []) {
  let best = { owned: [], built: [], left: parts, missing: wanted };
  function visit(i, left, stock, owned, built, missing) {
    if (i === wanted.length) {
      if (
        missing.length < best.missing.length ||
        (missing.length === best.missing.length && owned.length > best.owned.length)
      )
        best = { owned, built, left, missing };
      return;
    }
    const id = wanted[i],
      recipe = db.items[id]?.recipe || [],
      have = subtract(stock, [id]);
    if (have) visit(i + 1, left, have, [...owned, id], built, missing);
    const spare = recipe.length === 2 && subtract(left, recipe);
    if (spare) visit(i + 1, spare, stock, owned, [...built, id], missing);
    visit(i + 1, left, stock, owned, built, [...missing, id]);
  }
  visit(0, parts, items, [], [], []);
  return best;
}
const unique = (ids) => [...new Set(ids)];
const shared = (a, b) => unique(a).filter((id) => b.includes(id));
const metaCache = new WeakMap();
function describe(db, c) {
  if (metaCache.has(c)) return metaCache.get(c);
  const { carry, damage } = compCore(db, c);
  const meta = {
    c,
    carry,
    damage,
    wanted: c.gear[damage] || [],
    needs: compRequirements(db, c),
    early: c.variants.filter((v) => v.early && v.lv <= 6),
  };
  metaCache.set(c, meta);
  return meta;
}
export function options(db, lab) {
  const owned = unique(lab.units);
  const rows = eligibleComps(db).map((c) => {
    const m = describe(db, c),
      { damage, wanted, needs } = m;
    const missing = needs.filter((r) =>
      r.action === "auginfo" ? r.id !== lab.aug : !lab.items.includes(r.id),
    );
    const match = craft(db, wanted, lab.parts, lab.items);
    const core = shared(owned, c.ids);
    const opener = m.early.map((v) => shared(owned, v.ids)).sort((a, b) => b.length - a.length)[0] || [];
    const copies = lab.units.filter((u) => u === damage).length;
    const pairs = unique([...core, ...opener]).filter((u) => lab.units.filter((x) => x === u).length >= 2);
    const linked = lab.aug && c.links[lab.aug];
    const required = needs.length > 0 && !missing.length;
    const overlap = match.owned.length + match.built.length;
    const fit = required || copies > 0 || opener.length >= 2 || core.length >= 2 || overlap > 0;
    const partial = match.left.some((id) => match.missing.some((x) => db.items[x].recipe?.includes(id)));
    const score =
      Number(required) * 20 +
      Math.min(3, copies) * 4 +
      opener.length * 3 +
      core.length * 2 +
      pairs.length +
      overlap * 5 +
      Number(!!linked) +
      Number(partial);
    return { ...m, missing, match, core, opener, copies, pairs, linked, required, fit, score };
  });
  const sort = (a, b) =>
    tierOrder(a.c.tier) - tierOrder(b.c.tier) || b.score - a.score || b.c.count - a.c.count;
  const ready = rows.filter((v) => !v.missing.length).sort(sort);
  const related = ready.filter((v) => v.fit);
  // Ignore incidental matches when several opening units and equipment point elsewhere.
  const robust = related.filter(
    (v) =>
      v.required ||
      v.copies >= 2 ||
      v.opener.length >= 3 ||
      (v.match.built.length + v.match.owned.length > 0 &&
        (v.opener.length >= 2 || v.copies || v.core.length >= 2)),
  );
  const hits = robust.length ? robust : related;
  const pool = hits.length ? hits : ready;
  const groups = new Map();
  for (const row of pool) {
    const key = db.units[row.carry].n;
    if (!groups.has(key)) groups.set(key, []);
    groups.get(key).push(row);
  }
  return {
    ready,
    groups: [...groups.values()],
    locked: rows.filter((v) => v.missing.length).sort(sort),
    hits,
    selected: ready.find((v) => v.c.id === lab.focus) || pool[0],
  };
}
export function frames(db, row, lv) {
  const samples = row.c.variants
    .filter((v) => v.lv === lv && v.early)
    .map((v) => ({ ...v, source: "MetaTFT · Đầu trận" }));
  const fallback = progression(db, row.c).find((v) => v.lv === lv);
  return samples.length ? samples : fallback ? [fallback] : [];
}
export function frameInfo(db, row, frame) {
  const { ids } = frame;
  const tanks = ids.filter((u) => db.units[u].role.includes("Tank") && !(row.c.hero && row.damage === u));
  const canHold = ids.filter((u) => !tanks.includes(u));
  const use = (u) => shared(db.units[u].popular || [], row.wanted);
  const holder = ids.includes(row.damage)
    ? row.damage
    : canHold.sort((a, b) => use(b).length - use(a).length)[0];
  const unlock = unique([...ids, row.damage]).filter((u) => db.units[u].unlock);
  const cells = makeTeam(db, row.c, ids).map((x) => x && { ...x, stars: 1, items: [] });
  return {
    cells,
    tanks,
    holder,
    matches: holder ? use(holder) : [],
    unlock,
    traits: activeTraits(db, cells).filter((t) => t.on),
  };
}
export function economy(lab) {
  const available = lab.gold - lab.xp - lab.buy - lab.spent;
  const budget = Math.max(0, available - lab.reserve),
    rolls = Math.floor(budget / 2);
  return {
    available,
    budget,
    rolls,
    short: Math.max(0, lab.reserve - available),
    after: available - rolls * 2,
  };
}
export const issues = {
  close: [
    "Thua sát nút",
    "Đối thủ chỉ còn một quân yếu. Xem lại cặp có thể nâng sao và vị trí trước khi tiêu thêm vàng.",
    "econ",
  ],
  tank: [
    "Tank gục sớm",
    "Nếu hàng sau chưa kịp tung chiêu, so một tank 2 sao với việc cố kích thêm hệ. Thử ghép một món thủ rồi xem lại hai giao tranh.",
    "board",
  ],
  damage: [
    "Không hạ được địch",
    "Tuyến trước đã câu đủ thời gian. Kiểm tra người cầm đồ, tốc độ tung chiêu và mục tiêu đầu tiên trước khi đổi dàn chắn.",
    "gear",
  ],
  dive: [
    "Carry bị bắt",
    "Nếu tank vẫn sống khi carry ngã, đổi góc carry, thêm người che và tách hai nguồn sát thương.",
    "pos",
  ],
  stuck: [
    "Roll nhiều, ít bản sao",
    "Đếm số bản sao còn thiếu. So chi phí nâng cấp với ngân sách còn lại trước khi tiếp tục tìm tướng.",
    "pivot",
  ],
  stable: [
    "Bàn đang ổn",
    "Giữ người cầm đồ khi họ còn hiệu quả. Đừng hạ chất lượng bàn chỉ để giống sơ đồ mẫu.",
    "open",
  ],
};
export function diagnose(lab, row) {
  const result = issues[lab.issue];
  const { short, rolls } = economy(lab),
    reroll = row.c.style.startsWith("lvl");
  const stuck = lab.issue === "stuck" && lab.copies < (reroll ? 9 : 3);
  const decline = lab.loss > 0 && lab.hp > 0 && lab.loss * 3 >= lab.hp;
  const risk = decline || short > 0 || (stuck && rolls === 0);
  const action =
    stuck && risk
      ? "So phương án xoay"
      : lab.issue === "stable" && !risk
        ? "Giữ kế hoạch"
        : ["tank", "damage", "dive"].includes(lab.issue)
          ? "Sửa khung trước"
          : risk
            ? "Kiểm tra ngân sách"
            : "So lại sau hai giao tranh";
  const signals = [
    decline && "Máu mất trong hai giao tranh ít nhất bằng ⅓ máu còn lại.",
    short > 0 && "Thiếu " + short + " vàng so với mức giữ lại.",
    stuck && "Còn thiếu " + ((reroll ? 9 : 3) - lab.copies) + " bản sao cho mốc " + (reroll ? 3 : 2) + " sao.",
  ].filter(Boolean);
  return {
    action,
    signals,
    body: result?.[1] || "Chọn diễn biến để phân tích nguyên nhân. Chỉ số máu riêng lẻ chưa đủ để kết luận.",
    skill: result?.[2] || "board",
  };
}
export function transitions(db, lab, from, rows) {
  const current = from.c;
  const active = (ids) =>
    activeTraits(
      db,
      ids.map((u) => ({ u, stars: 1, items: [] })),
    ).filter((t) => t.on);
  const before = active(current.ids);
  return rows
    .filter((r) => r.c.id !== current.id)
    .map((r) => {
      const keep = shared(current.ids, r.c.ids),
        add = r.c.ids.filter((u) => !keep.includes(u));
      const held = lab.items.filter((i) => !db.items[i].trait);
      const same = craft(db, r.wanted, [], held.length ? held : from.wanted).owned;
      const after = active(r.c.ids);
      const lost = before.filter((t) => !after.some((a) => a.id === t.id && a.milestone >= t.milestone));
      const sameCarry = db.units[r.carry].n === db.units[from.carry].n;
      const cost = add.reduce((n, u) => n + db.units[u].cost, 0);
      return {
        row: r,
        keep,
        add,
        same,
        lost,
        cost,
        sameCarry,
        actual: !!held.length,
        score: keep.length + same.length * 3 + Number(sameCarry) * 2,
      };
    })
    .filter((t) => t.sameCarry || t.same.length || t.keep.length >= 3)
    .sort((a, b) => tierOrder(a.row.c.tier) - tierOrder(b.row.c.tier) || b.score - a.score || a.cost - b.cost);
}

export function positioning(db, info, board) {
  const places = board.map((u, i) => ({ u, r: Math.floor(i / 7), c: i % 7 })).filter((x) => x.u);
  const back = places.find((x) => x.u === info.holder);
  const warnings = [];
  if (info.tanks.length && !places.some((x) => info.tanks.includes(x.u) && x.r < 2))
    warnings.push("Tuyến trước trống. Thử đưa một tank lên hai hàng đầu.");
  if (back && db.units[back.u].rng > 2) {
    if (back.r < 2) warnings.push("Người giữ đồ đánh xa đang ở hai hàng đầu.");
    if (!places.some((x) => x.r < back.r && Math.abs(x.c - back.c) <= 2))
      warnings.push("Thiếu đồng minh che phía trước người giữ đồ.");
    if (
      places.some(
        (x) => x.u !== back.u && x.r === back.r && Math.abs(x.c - back.c) === 1 && db.units[x.u].rng > 2,
      )
    )
      warnings.push("Hai tướng đánh xa đứng sát nhau. Thử tách ra để tránh sát thương diện rộng.");
  }
  return warnings;
}
export function skillStats(records) {
  return Object.keys(skills)
    .map((key) => {
      const entries = records.filter((r) => r.skill === key);
      const errors = entries.filter((r) => r.correct === false).length;
      const total = entries.filter((r) => typeof r.correct === "boolean").length;
      const notes = entries.filter((r) => r.review).length;
      return { key, errors, total, notes, priority: (errors + notes) / (total + notes + 2) };
    })
    .sort((a, b) => b.priority - a.priority || a.total - b.total);
}
export function snapshot(lab) {
  return structuredClone(lab);
}
export function reviewTrend(entries) {
  const sorted = entries.slice().sort((a, b) => a.round.localeCompare(b.round));
  const first = sorted[0],
    last = sorted.at(-1);
  if (!first || first === last) return "Thêm một mốc khác trong cùng trận để so diễn biến.";
  const measured = [
    ["hp", "Máu"],
    ["gold", "Vàng"],
    ["level", "Cấp"],
  ].flatMap(([key, name]) => {
    if (first[key] === "" || last[key] === "") return [];
    const delta = Number(last[key]) - Number(first[key]);
    return [name + " " + (delta > 0 ? "+" : "") + delta];
  });
  const trouble = sorted.find((x) => ["stuck", "dive", "tank", "damage"].includes(x.issue));
  return (
    first.round +
    " → " +
    last.round +
    " · " +
    (measured.join(" · ") || "Thiếu chỉ số chung") +
    (trouble ? "\nMốc cần xem lại đầu tiên " + trouble.round + " · " + issues[trouble.issue][1] : "") +
    "\nChênh lệch vàng gồm cả thu nhập và chi tiêu. Không thể suy ra số lần roll từ hai mốc."
  );
}
