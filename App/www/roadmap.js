import { progression, lineup } from "./levels.js";
import { activeTraits, suggestedAugments } from "./core.js";
import { compCore } from "./comps.js";

const cache = new WeakMap();
const fallback = {
  "lvl 5": ["2-2","3-1","3-5","4-2","5-1","6-1"],
  "lvl 6": ["2-1","3-1","3-2","4-5","5-5","6-2"],
  "lvl 7": ["2-1","2-5","3-2","3-6","5-2","6-1"],
  "Fast 8": ["2-1","2-5","3-2","3-5","4-2","5-5"],
  "Fast 9": ["2-1","2-5","3-2","3-5","4-2","5-2"],
  Standard: ["2-1","2-5","3-2","3-6","4-5","5-5"],
};
export function roadmap(db, c) {
  if (cache.has(c)) return cache.get(c);
  const U = db.units, I = db.items, A = db.augs;
  const slow = c.style.startsWith("lvl");
  const target = Number(c.style.slice(-1)) || 8;
  const boards = progression(db,c);
  const { damage:carry } = compCore(db,c);
  const tank = id => id !== carry && U[id].role.includes("Tank");
  const name = id => U[id].n;
  const names = ids => ids.map(name).join(", ");
  const anchor = c.ids.find(u => tank(u) && c.gear[u]?.length) || c.ids.find(tank);
  const targets = slow ? c.stars.filter(u => c.ids.includes(u)) : [];
  const compLinks = suggestedAugments(db,c);
  const used = new Set();
  const rounds = new Map();
  for (const [lv,r] of c.levels) if (r >= "2-1" && lv >= 4) rounds.set(r,lv);
  // Timings and unit lists have independent provenance. Preserve late level 4 starts.
  if (!rounds.size) (fallback[c.style] || fallback.Standard).forEach((r,i) => rounds.set(r,i+4));
  if (![...rounds.values()].includes(4)) rounds.set(slow && target === 5 ? "2-2" : "2-1",4);
  const checkpoints = [...new Set(["2-1","2-5","3-2","4-2",...rounds.keys()])].sort();
  let lv = 3, prior = [];
  const plan = checkpoints.map((round,i) => {
    const lastLevel = lv;
    lv = Math.max(lv,rounds.get(round) || lv);
    const board = boards.find(b => b.lv === lv);
    const ids = board.ids;
    const adds = i ? ids.filter(u => !prior.includes(u)) : [];
    const drops = prior.filter(u => !ids.includes(u));
    const {cells, temporary} = lineup(db, c, board);
    const equipped = cells.filter(s => s?.items.length);
    const front = ids.includes(anchor) ? anchor : ids.find(tank) || ids.find(u => u !== carry && U[u].rng <= 2);
    const trait = activeTraits(db, cells).find(t=>t.on && t.n>1);
    const synergy = trait ? `${trait.milestone}${db.traits[trait.id].count === "stars" ? "★" : ""} ${db.traits[trait.id].n}` : "";
    const stars = targets.filter(u=>ids.includes(u));
    const isAug = ["2-1","3-2","4-2"].includes(round);
    const aug = isAug ? compLinks.find(k => !used.has(k) && A[k].rounds.includes(round)) : null;
    if (aug) used.add(aug);
    const focus = names((stars.length ? stars : targets.length ? targets : [carry]).slice(0, 3));
    let title, text;
    if (!i) {
      title = slow ? `Giữ bản sao cho bài reroll cấp ${target}` : `Dựng khung cho ${name(carry)}`;
      text = front ? `Để ${name(front)} chịu sát thương đầu tiên.` : `Ưu tiên ghép một cặp hai sao để giữ máu.`;
      if (synergy) text += ` Mốc đầu tiên là ${synergy}.`;
      if (lv === 3) text += " Chưa cần mua kinh nghiệm nếu đội hình đang ổn.";
      if (c.hero) text = `Bài dùng lõi ${A[c.hero].n} cho ${name(carry)}. ` + text;
    } else if (slow && lv === target && lv === lastLevel) {
      title = "Kiểm tra tiến độ 3 sao";
      text = `Đếm số bản sao của ${focus}. Nếu còn thiếu nhiều và bị tranh, dừng ở 2 sao để dành tiền lên cấp. Nếu chỉ thiếu một hoặc hai bản sao chủ lực, cân nhắc roll tiếp.`;
    } else if (slow && lv === target) {
      title = `Reroll cấp ${target}`;
      text = `Giữ cấp để tìm ${focus} 3 sao. Khi đủ sức giữ máu, chỉ roll bằng phần vàng vượt 50. Nếu thua đậm, ưu tiên nâng tuyến trước lên 2 sao trước khi tích lại.`;
    } else if (lv < target && lv === lastLevel) {
      title = "Giữ lợi tức và củng cố tuyến trước";
      text = `Chỉ mua những cặp giúp nâng sao ngay hoặc dùng được lâu dài như ${name(ids.find(u => c.ids.includes(u)) || ids[0])}. Nếu ${name(front || ids[0])} đã đứng đủ lâu, giữ vàng cho cấp ${target}.`;
    } else if (lv < target) {
      title = lv === lastLevel ? "Giữ lợi tức" : `Chuyển khung cấp ${lv}`;
      text = slow
        ? `Giữ các cặp ${focus} nếu gặp. Tránh tiêu nhiều vàng trước cấp ${target}.`
        : `Dành ngân sách lên cấp ${target} và tìm ${name(carry)}. Nếu mất máu nhanh, nâng ${name(front || ids[0])} lên 2 sao trước khi mua thêm kinh nghiệm.`;
    } else if (!slow && lv === target && lastLevel !== lv) {
      title = `Tìm chủ lực ở cấp ${target}`;
      text = `Ưu tiên ${name(carry)} 2 sao${anchor ? " cùng " + name(anchor) + " ở tuyến trước" : ""}. Chỉ thay tướng giữ đồ khi đã có người nhận và vẫn giữ được mốc tộc hệ quan trọng.`;
    } else if (lv > target + 1 || i === checkpoints.length - 1 && lv > target) {
      const extra = adds[0] || ids.at(-1);
      title = `Hoàn thiện với ${name(extra)}`;
      const shared = U[extra].traits.find(t => ids.some(u => u !== extra && U[u].traits.includes(t)));
      text = shared ? `${name(extra)} bổ sung ${db.traits[shared].n}. ` : "";
      text += U[carry].rng > 2 ? `Đổi góc đứng của ${name(carry)} nếu bị áp sát. Tách chủ lực phụ khỏi cùng vùng sát thương.`
        : `Cho ${name(carry)} tiếp cận từ cánh, tránh để chủ lực cận chiến nhận toàn bộ sát thương mở màn.`;
    } else {
      title = slow ? "Hoàn thiện sau reroll" : "Nâng trần đội hình";
      text = slow
        ? `Sau khi ${name(targets[0] || carry)} đạt 3 sao, cân nhắc lên cấp thay vì cố nâng mọi tướng phụ.`
        : `Nếu ${name(carry)} chưa đủ sát thương, ưu tiên nâng chủ lực trước khi mua thêm kinh nghiệm.`;
      if (synergy) text += ` Giữ mốc ${synergy} khi thay quân.`;
    }
    const useTank = round === "2-5" || (lv === lastLevel && lv >= target) || lv === target + 1;
    const holder = equipped.find(s => s.u === (useTank ? front : carry)) ||
      equipped.find(s => tank(s.u) === useTank) || equipped[0];
    const owner = holder?.u;
    const items = holder?.items ?? [];
    let gear = "";
    if (owner && items.length) {
      gear = temporary.includes(owner) ? `${name(owner)} có thể giữ tạm ${I[items[0]].n}.`
        : `${name(owner)} ưu tiên ${items.slice(0,lv >= target ? 2 : 1).map(k => I[k].n).join(" và ")}.`;
    }
    const change = adds.length ? `Thêm ${names(adds)}${drops.length ? ". Rút " + names(drops) : ""}.` : "";
    prior = ids;
    return {round,lv,title,text,gear,items:items.slice(0,3),owner,front,ids,adds,drops,aug:aug || null,
      idx:board.idx,source:board.source,count:board.count,avg:board.avg,
      measured:c.levels.some(([l,r]) => l === lv && r === round),
      summary:[text,change,gear,aug ? `Lõi tham khảo · ${A[aug].n}.` : ""].filter(Boolean).join(" ")};
  });
  cache.set(c,plan);
  return plan;
}
export function guideSteps(db,c) {
  return roadmap(db,c).map(s => [`${s.round} · Cấp ${s.lv}`, s.summary]);
}

export function overlaySteps(db, c, trials = null) {
  const route = roadmap(db, c);
  const name = id => db.units[id].n;
  const {damage:carry} = compCore(db,c);
  const targets = c.style.startsWith("lvl") ? c.stars.filter(id => c.ids.includes(id)) : [];
  const actions = r => {
    const front = r.front;
    const lineup = r.adds.length ? `Thêm ${r.adds.map(name).join(", ")}${r.drops.length ? " · Rút " + r.drops.map(name).join(", ") : ""}`
      : targets.length && r.lv >= Number(c.style.slice(-1)) - 1 ? targets.map(name).join(", ") + " → 3 sao"
      : `Chuẩn bị ${name(carry)}${front && front !== carry ? " · Tuyến trước " + name(front) : ""}`;
    return [
      ["Tướng", lineup],
      ...(r.gear ? [["Đồ", r.gear]] : []),
      ...(front ? [["Vị trí", `${name(front)} đón sát thương${front !== carry && r.ids.includes(carry) ? " · che cho " + name(carry) : ""}.`]] : []),
    ];
  };
  if (!trials) return route.map(r => [r.round, r.summary, r.lv, r.title, r.measured, actions(r)]);
  const points = [4, 6, 8].map(lv => route.find(r => r.lv >= lv) || route.at(-1));
  return trials.map(([label], i) => {
    const r = points[i], rows = actions(r);
    return [label, rows.map(([, value]) => value).join(" "), r.lv, r.title, false, rows];
  });
}
