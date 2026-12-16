export const fold = (s) =>
  String(s ?? "")
    .toLowerCase()
    .normalize("NFD")
    .replace(/\p{Diacritic}/gu, "")
    .replaceAll("đ", "d")
    .replace(/[^a-z0-9+]+/g, " ")
    .trim();
export const esc = (s) =>
  String(s ?? "").replace(
    /[&<>"']/g,
    (t) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[t],
  );
export const styleName = (s) =>
  s.startsWith("lvl") ? "Reroll " + s.slice(-1) : s == "Standard" ? "Tiêu chuẩn" : s;
export const tierOrder = tier => "SABCD–".indexOf(tier);

export function suggestedAugments(db, comp) {
  const carryTraits = new Set(db.units[comp.ids[0]].traits.map(id => "Tộc hệ · " + db.traits[id].n));
  const weight = id => {
    if (id === comp.hero) return 0;
    if (comp.links[id] === "MetaTFT") return 1;
    if (carryTraits.has(comp.links[id])) return 2;
    if (comp.links[id].startsWith("Tộc hệ")) return 3;
    return 4;
  };
  const priority = id => weight(id) < 2 ? weight(id) : 2 + tierOrder(db.augs[id].tier);
  const ids = Object.keys(comp.links).sort((a,b) => priority(a) - priority(b) || weight(a) - weight(b));
  // Keep a high-rated carry synergy visible even when generic upgrades top the overall list.
  const synergy = ids.findIndex(id => weight(id) === 2 && tierOrder(db.augs[id].tier) <= 1);
  if (synergy >= 5 && weight(ids[4]) >= 2) ids.splice(4, 0, ...ids.splice(synergy, 1));
  return ids;
}
export function teamLevel(ids) {
  return ids.reduce((slots, id) => slots + (id === "DA_BaronNashor19" ? 2 : 1), 0);
}
export function makeTeam(db, c, ids = c.ids) {
  const cells = Array(28).fill(null);
  const order = [...ids].sort((a,b) => Number(c.board?.[b] != null) - Number(c.board?.[a] != null));
  for (const u of order) {
    const front = db.units[u].rng <= 2;
    const fallback = front ? [3, 2, 4, 1, 5, 0, 6, 10, 9, 11] : [27, 21, 26, 22, 25, 23, 24, 20, 14];
    const index = [c.board?.[u], ...(c.pos[u] || []), ...fallback, cells.indexOf(null)].find(
      (i) => i >= 0 && i < 28 && !cells[i],
    );
    if (index === undefined) throw Error("Bàn cờ đã đầy");
    cells[index] = {
      u,
      items: [...(c.gear[u] || [])],
      stars: c.stars.includes(u) ? 3 : 2,
    };
  }
  return cells;
}
export function activeTraits(db, cells) {
  const champions = new Map();
  for (const slot of cells.filter(Boolean)) {
    const traits = champions.get(slot.u) ?? new Map();
    const equipped = (slot.items ?? []).map(id => db.items[id]?.trait).filter(Boolean);
    for (const id of new Set([...db.units[slot.u].traits, ...equipped])) {
      const value = db.traits[id].count === "stars" ? (slot.stars ?? 1) : 1;
      traits.set(id, Math.max(value, traits.get(id) ?? 0));
    }
    champions.set(slot.u, traits);
  }
  const counts = new Map();
  for (const traits of champions.values()) {
    for (const [id, value] of traits) counts.set(id, (counts.get(id) ?? 0) + value);
  }
  return [...counts]
    .map(([id, n]) => {
      const { steps, rewards } = db.traits[id];
      const milestone = steps.findLast(step => step <= n) ?? 0;
      const rewardStep = steps.findLast(step => step <= n && rewards?.[step]);
      return { id, n, milestone, on: milestone > 0, reward: rewards?.[rewardStep] ?? "" };
    })
    .sort((a, b) => Number(b.on) - Number(a.on) || b.n - a.n);
}
export const beachInstruments = [
  [["maracas", "Lục Lạc"], ["rainstick", "Gậy Mưa"], ["bongos", "Bongos"]],
  [["ukulele", "Đàn Ukulele"], ["pan-flute", "Sáo Pan"], ["steel-drums", "Trống Thép"]],
];
export function instrumentSettings(saved, cells = []) {
  const used = new Set();
  return beachInstruments.map((options, i) => {
    const { id, index } = saved?.[i] ?? {};
    const free = Number.isInteger(index) && index >= 0 && index < 28 && !cells[index] && !used.has(index);
    if (free) used.add(index);
    return { id: options.some(([key]) => key === id) ? id : options[0][0], index: free ? index : null };
  });
}
export function validate(db, obj) {
  if (
    !obj ||
    typeof obj.name !== "string" ||
    !obj.name.trim() ||
    obj.name.length > 80 ||
    obj.set !== 19 ||
    !Array.isArray(obj.cells) ||
    obj.cells.length !== 28
  )
    throw Error("Tệp đội hình không đúng mùa 19 hoặc thiếu 28 ô.");
  for (const s of obj.cells) {
    if (s === null) continue;
    if (
      !s ||
      typeof s.u !== "string" ||
      !Object.hasOwn(db.units, s.u) ||
      ![1, 2, 3, 4].includes(s.stars) ||
      !Array.isArray(s.items) ||
      s.items.length > 3 ||
      s.items.some((i) => typeof i !== "string" || !Object.hasOwn(db.items, i))
    )
      throw Error("Tướng, sao hoặc trang bị không hợp lệ.");
  }
  return {
    name: obj.name,
    set: 19,
    cells: obj.cells.map((s) => s && { u: s.u, stars: s.stars, items: s.items }),
    instruments: instrumentSettings(obj.instruments, obj.cells),
    notes: String(obj.notes ?? "").slice(0, 1600),
    code: String(obj.code ?? "").slice(0, 240),
    base: db.comps.find((x) => x.id === obj.base)?.id || "",
  };
}
export function guide(c) {
  const slow = c.style.startsWith("lvl"),
    fast = c.style.startsWith("Fast");
  return [
    [
      "Đầu trận",
      slow
        ? "Giữ các cặp chủ lực giá thấp. So sánh lợi tức với chi phí giữ tướng trên hàng chờ."
        : "Ưu tiên khung hai sao và tướng giữ đồ tạm. Ghép đồ dùng được ở cả hai hướng trước khi chốt bài.",
    ],
    [
      "Giữa trận",
      slow
        ? "Mốc tham khảo là cấp " +
          c.style.slice(-1) +
          ". So sánh roll chậm để giữ lãi với chi thêm vàng để ổn định tuyến trước. Đặt giới hạn vàng trước khi roll."
        : fast
          ? "Dành riêng ngân sách tìm tướng sau khi lên cấp. Cân nhắc giữa giữ vàng lên " +
            c.style.slice(-1) +
            " và củng cố dàn chắn sớm để giữ máu."
          : "Cân bằng nâng cấp tuyến trước và tìm chủ lực. So sánh chi phí đổi cả khung với thay từng vị trí.",
    ],
    [
      "Cuối trận",
      slow
        ? "Khi đã có chủ lực ba sao, so sánh lên cấp để thêm khống chế với tìm thêm một tướng ba sao."
        : "So sánh thêm khống chế hoặc bảo kê chủ lực với việc kích mốc tộc hệ tiếp theo. Kiểm tra lại vị trí và trang bị.",
    ],
  ];
}

export function teamCode(db, ids) {
  const codes = [...new Set(ids.map((u) => db.units[u]?.code))];
  if (codes.length < 1 || codes.length > 10 || codes.some((k) => !k || !/^[0-9a-f]{3}$/i.test(k))) return "";
  return "02" + codes.join("").padEnd(30, "0") + "TFTSet19";
}
