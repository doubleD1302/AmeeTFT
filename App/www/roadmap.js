import { progression, lineup, chosen } from "./levels.js";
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
      title = slow ? `Giữ bản sao cho bài reroll cấp ${target}` : `Giữ máu trước khi hoàn thiện đội hình ${name(carry)}`;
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
      gear = temporary.includes(owner) ? `Nếu đã ghép ${I[items[0]].n}, hãy để ${name(owner)} cầm trong lúc chờ chủ lực.`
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
  const points = trials ? [4, 6, 8].map(lv => route.find(r => r.lv >= lv) || route.at(-1)) : route;
  return points.map((r, i) => {
    const board = lineup(db, c, chosen(db, c, r.idx));
    const { title, rows } = boardAdvice(db, c, board, Boolean(trials), r);
    return [trials ? trials[i][0] : r.round, rows.map(row => row[1]).join(" "), r.lv,
      title, !trials && r.measured, rows];
  });
}

// Rows carry catalog IDs so the desktop guide and the native HUD use the same illustrations.
export function boardAdvice(db, c, board, trial = false, checkpoint = null) {
  const { units: U, items: I } = db;
  const { cells, lv, temporary } = board;
  const { damage: carry } = compCore(db, c);
  const occupied = cells.filter(Boolean);
  const has = id => occupied.some(s => s.u === id);
  const name = id => U[id].n;
  const tank = id => id !== carry && U[id].role.includes("Tank");
  const front = occupied.find(s => tank(s.u) && s.items.length) || occupied.find(s => tank(s.u))
    || occupied.find(s => U[s.u].rng <= 2 && s.u !== carry);
  const dealer = occupied.find(s => s.u === carry) ||
    occupied.find(s => s.items.length && !tank(s.u)) || occupied.find(s => U[s.u].rng > 2) || occupied.at(-1);
  const lead = dealer.u;
  const slow = c.style.startsWith("lvl");
  const target = Number(c.style.at(-1)) || 8;
  const priority = [carry, ...c.stars].find(id => has(id) && c.stars.includes(id));
  const rows = [];
  let title, move, brief, focus = lead;
  if (trial) {
    const ranged = U[lead].rng > 2;
    title = lv <= 5 ? "Chuẩn bị cho đợt quái tiếp theo" : lv <= 7 ? "Kiểm tra sức mạnh đội hình" : "Chuẩn bị đối đầu với trùm";
    move = ranged
      ? `Xem hướng quái tiến vào trước khi bắt đầu. Đặt ${name(lead)} ở phía sau, lệch khỏi đường quái áp sát.`
      : `Đặt ${name(lead)} ở cánh để tiếp cận quái sau khi hàng trước đã vào giao tranh.`;
    if (lv >= 8) move = `Quan sát vùng tấn công của trùm. Tách ${name(lead)} khỏi các tướng gây sát thương khác để tránh bị trúng cùng một đòn.`;
    brief = lv >= 8 ? `Tách ${name(lead)} khỏi các chủ lực khác để tránh đòn diện rộng.` :
      ranged ? `Đặt ${name(lead)} ở hàng sau, tránh hướng quái lao vào.` : `Đặt ${name(lead)} ở cánh để vào giao tranh sau tuyến trước.`;
  } else if (slow && priority && lv === target) {
    focus = priority;
    title = `Nâng ${name(priority)} lên 3 sao`;
    brief = `Nếu giữ được máu, chỉ roll phần vàng trên 50. Đủ 3 sao thì lên cấp.`;
    move = `Nếu đội hình vẫn giữ được máu, hãy dùng phần vàng trên 50 để đổi cửa hàng. Khi đã có ${name(priority)} 3 sao, dành vàng lên cấp.`;
  } else if (lv < target) {
    title = slow ? `Tích vàng đến cấp ${target}` : `Giữ máu với ${name(lead)}`;
    move = slow && priority
      ? `Giữ các bản sao của ${name(priority)} khi gặp trong cửa hàng. Chờ đến cấp ${target} mới tập trung tìm thêm để nâng sao.`
      : `Ưu tiên nâng ${name(lead)} lên 2 sao nếu đã có một cặp. Khi thắng ổn định, dành vàng mua kinh nghiệm để lên cấp ${target}.`;
    if (slow && priority) focus = priority;
    brief = slow && priority ? `Giữ các bản sao ${name(priority)}. Đến cấp ${target} mới roll để nâng sao.` :
      `Nếu đã có một cặp, nâng ${name(lead)} lên 2 sao rồi tích vàng lên cấp ${target}.`;
    if (c.hero && lv <= 4) brief = `Cần lõi ${db.augs[c.hero].n}. Nếu chưa có, ưu tiên giữ các cặp tướng.`;
    if (c.hero && lv <= 4) move = `Hướng này cần lõi ${db.augs[c.hero].n} cho ${name(carry)}. Nếu chưa có lõi, hãy giữ các cặp tướng dễ nâng sao trước.`;
  } else if (has(carry)) {
    title = `Hoàn thiện đội hình ${name(carry)}`;
    brief = slow && priority ? `Khi ${name(priority)} đạt 3 sao, ưu tiên bổ sung tướng hỗ trợ.` :
      `Tìm ${name(carry)} 2 sao trước khi lên cấp. Giữ tướng cầm đồ đến khi có người thay.`;
    move = slow && priority
      ? `Khi ${name(priority)} đã đạt 3 sao, ưu tiên bổ sung tướng hỗ trợ. Chỉ tìm thêm bản sao của tướng phụ nếu còn đủ vàng.`
      : `Ưu tiên tìm ${name(carry)} 2 sao trước khi lên cấp tiếp. Chỉ đổi người giữ đồ khi đã có tướng thay thế trên bàn.`;
    if (checkpoint?.adds.length && lv > target) {
      focus = checkpoint.adds[0];
      brief = `Thêm ${name(focus)} nếu vẫn giữ được các mốc tộc hệ quan trọng.`;
      move = `Có thể bổ sung ${name(focus)} ở cấp ${lv}. Trước khi thay tướng, hãy kiểm tra những mốc tộc hệ đang giúp đội hình giữ máu.`;
    }
  } else {
    title = `Duy trì sát thương với ${name(lead)}`;
    brief = `Giữ ${name(lead)} trên sân đến khi có ${name(carry)} nhận trang bị.`;
    move = `Nếu chưa tìm được ${name(carry)}, hãy giữ ${name(lead)} trên bàn. Đợi đến khi có người nhận trang bị rồi mới đổi tướng.`;
  }
  if (!trial && checkpoint?.round === "2-5" && front && lv < target) {
    title = "Củng cố hàng trước";
    focus = front.u;
    brief = `Nếu ${name(front.u)} gục sớm, nâng lên 2 sao trước khi tích vàng lên cấp ${target}.`;
    move = `Nếu ${name(front.u)} thường gục sớm, hãy tìm thêm bản sao để nâng lên 2 sao. Khi hàng trước đã trụ đủ lâu, tiếp tục tích vàng lên cấp ${target}.`;
  }
  if (!trial && checkpoint?.round === "4-2" && slow && lv === target && priority) {
    title = `Kiểm tra tiến độ của ${name(priority)}`;
    brief = `Roll thêm nếu chỉ thiếu 1–2 bản sao. Nếu bị tranh và còn thiếu nhiều, hãy lên cấp.`;
    move = `Nếu chỉ còn thiếu một hoặc hai bản sao của ${name(priority)}, có thể đổi cửa hàng thêm vài lượt. Nếu còn thiếu nhiều và có người chơi cùng bài, hãy dành vàng lên cấp.`;
  }
  rows.push([trial ? "Đợt quái" : "Mục tiêu", move, focus, null, {brief}]);

  // Only propose a transfer if that specific item is in the eventual build.
  const holder = occupied.find(s => s.u === checkpoint?.owner && s.items.length) ||
    (dealer.items.length ? dealer : occupied.find(s => s.items.length));
  if (holder) {
    const shared = holder.items.find(key => c.gear[carry]?.includes(key));
    const key = shared || holder.items[0];
    const item = I[key];
    const recipe = item.recipe?.map(id => I[id]?.n).filter(Boolean);
    const parts = recipe?.length === 2 && recipe[0] === recipe[1] ? "hai " + recipe[0] : recipe?.join(" với ");
    const text = temporary.includes(holder.u) && shared && holder.u !== carry && !has(carry)
      ? `Để ${name(holder.u)} cầm ${item.n} trong lúc chờ ${name(carry)}. Chuyển món này khi ${name(carry)} sẵn sàng vào sân.`
      : recipe?.length === 2
        ? `Ghép ${parts} thành ${item.n} cho ${name(holder.u)}.`
        : `Nếu có ${item.n}, hãy ưu tiên cho ${name(holder.u)} sử dụng trong đội hình này.`;
    rows.push(["Trang bị", text, key, holder.u, {transfer: temporary.includes(holder.u) && shared && holder.u !== carry && !has(carry) ? carry : null}]);
  }
  if (front && front.u !== lead) {
    const guard = name(front.u);
    const place = s => {
      const i = cells.indexOf(s);
      const row = ["hàng đầu", "hàng thứ hai", "hàng thứ ba", "hàng cuối"][Math.floor(i / 7)];
      const column = i % 7;
      return (column < 2 ? "bên trái " : column > 4 ? "bên phải " : "ở giữa ") + row;
    };
    const position = `Xếp ${guard} ${place(front)} và ${name(lead)} ${place(dealer)}. ` +
      (U[lead].rng > 2 ? "Nếu đối thủ áp sát từ cánh, hãy đưa chủ lực vào trong một ô."
        : `Tránh để ${name(lead)} phải nhận toàn bộ sát thương đầu trận.`);
    rows.push([trial ? "Chống chịu" : "Vị trí", trial
      ? `Để ${guard} chặn hướng quái tiến vào. Nếu ${guard} gục trước khi ${name(lead)} kịp tung chiêu, hãy bổ sung trang bị phòng thủ.`
      : position, front.u, null, trial
        ? {brief: `Để ${guard} chặn quái. Nếu gục sớm, ưu tiên ghép đồ chống chịu.`}
        : {guard:cells.indexOf(front), dealer:cells.indexOf(dealer), lead}]);
  }
  return { title, rows };
}
