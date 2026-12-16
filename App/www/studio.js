import { esc as h, styleName } from "./core.js";
import { compCore, compRequirements } from "./comps.js";
import {
  eligibleComps,
  skills,
  lesson,
  freshLab,
  cleanLab,
  options,
  frames,
  frameInfo,
  economy,
  diagnose,
  issues,
  transitions,
  positioning,
  skillStats,
  snapshot,
  reviewTrend,
} from "./training.js";
const $ = (id) => document.getElementById(id);
const names = ["Đọc bài", "Chọn lõi", "Giữ máu & xếp bàn", "Vàng & trang bị", "Xoay bài"];
const rounds = ["1-1 → 1-4", "2-1", "2-5", "3-2", "4-2"];
const exercises = ["Cặp Taric", "Yunara giữ đồ", "Đồ phép", "Kennen", "Tự dựng"];
const steps = { open: 0, aug: 1, board: 2, pos: 2, econ: 3, gear: 3, pivot: 4 };
const b = (action, text, cl = "", title = "") =>
  `<button type="button" data-a="lab:${h(action)}" class="${cl}" title="${h(title)}">${text}</button>`;
const tip = (text) => `<div class="lab-tip">${text}</div>`;
const sub = (text) => `<small>${text}</small>`;
const card = (name, body, cl = "") => `<section class="lab-card ${cl}"><h3>${name}</h3>${body}</section>`;
const select = (key, items, value, label) =>
  `<label class="lab-field">${label ? sub(label) : ""}<select aria-label="${h(label || key)}" data-learn="${key}">${items.map(([k, t]) => `<option value="${h(k)}" ${String(value) === String(k) ? "selected" : ""}>${h(t)}</option>`).join("")}</select></label>`;
const num = (key, label, value, max = 999) =>
  `<label class="lab-field">${sub(label)}<input data-amount="${key}" type="number" min="0" max="${max}" step="1" value="${value}"></label>`;
const tier = (t) => `<strong class="lab-rank lab-${t}">${h(t)}</strong>`;
const image = (db, id, cl = "") => {
  const x = db.units[id] || db.items[id] || db.augs[id];
  if (!x) return "";
  return x.icon === false
    ? `<span title="${h(x.n)}">◆</span>`
    : `<img class="${cl}" alt="${h(x.n)}" title="${h(x.n)}" src="img/${h(id)}.png">`;
};
const group = (db, ids, showNames = false) =>
  `<span class="lab-faces">${ids.map((id) => `<span>${image(db, id)}${showNames ? sub(h((db.units[id] || db.items[id]).n)) : ""}</span>`).join("")}</span>`;
const list = (db, ids) => ids.map((id) => h((db.units[id] || db.items[id]).n)).join(", ");
const title = (db, r) =>
  tier(r.c.tier) + image(db, r.damage) + "<b>" + h(db.units[r.damage].n) + "</b> " + sub(styleName(r.c.style));
const stages = (db, s) => {
  const row = options(db, s).selected;
  const variants = frames(db, row, s.level);
  const v = variants[s.index] || variants[0];
  const info = frameInfo(db, row, v);
  const key = [row.c.id, s.level, s.index, ...v.ids].join("-");
  const expected = info.cells.map((x) => x?.u || "");
  const valid =
    s.position?.key === key &&
    s.position.board?.length === 28 &&
    s.position.board.slice().sort().join("|") === expected.slice().sort().join("|");
  const board = valid ? s.position.board : expected;
  return { row, variants, v, info, key, board };
};
let cell = -1,
  answer = null;
export function labState({ db, S }) {
  if (!S.training) S.training = freshLab(db);
  return S.training;
}
export function resetTraining() {
  cell = -1;
  answer = null;
}
const step = (s) => s.stage || 0;
function routeText(db, r) {
  let facts = [];
  if (r.required) facts.push(...r.needs.map((x) => h(x.label)));
  if (r.opener.length) facts.push("Khung đầu có " + list(db, r.opener));
  if (r.copies > 1) facts.push(r.copies + " bản sao " + h(db.units[r.damage].n));
  if (r.match.built.length) facts.push("Ghép được " + list(db, r.match.built));
  if (r.match.owned.length) facts.push("Có " + list(db, r.match.owned));
  if (!facts.length && r.core.length) facts.push("Giữ lại " + list(db, r.core));
  if (r.linked) facts.push("Lõi liên quan · " + h(r.linked));
  return facts.join(" · ") || "Chưa đủ dấu hiệu riêng. Xem theo hạng chung.";
}
export function beginGuide(db, S, c) {
  if (!eligibleComps(db).includes(c)) return;
  const state = freshLab(db, 4),
    sample = c.variants.find((v) => v.early && v.lv === 4);
  state.units = sample?.ids.slice() || [];
  if (c.hero && db.augs[c.hero].rounds.includes("2-1")) {
    state.picks = [c.hero];
    state.aug = c.hero;
  }
  state.items = compRequirements(db, c)
    .filter((r) => r.action === "item")
    .map((r) => r.id);
  state.stage = 2;
  state.focus = c.id;
  const needs = compRequirements(db, c).map((r) => r.label);
  if (needs.length) state.replayNote = "Bài tập giả định đã có " + needs.join(", ") + ". ";
  S.training = state;
  resetTraining();
}
function routeCard(db, r, focus) {
  const lock = db.units[r.damage].unlock;
  return b(
    "focus," + r.c.id,
    `<span class="lab-flex">${title(db, r)}<em>${focus === r.c.id ? "Đang tập" : "Chọn"}</em></span>
 <span class="lab-route-copy">${routeText(db, r)}</span>${group(db, r.wanted)}${lock ? sub("Mở khóa · " + h(lock)) : ""}`,
    "lab-route" + (focus === r.c.id ? " picked" : ""),
  );
}
function openView(db, s, o) {
  const parts = Object.keys(db.items).filter((k) => k.startsWith("DA_Component_"));
  const byName = (source) => (a, b) => source[a].n.localeCompare(source[b].n, "vi");
  function tray(key, ids) {
    return `<div class="lab-tray">${ids.map((id, i) => b("remove," + key + "," + i, image(db, id) + "<sup>×</sup>", "", "Bỏ " + (db.units[id] || db.items[id]).n)).join("") || sub("Chưa chọn")}</div>`;
  }
  const pairs = [...new Set(s.units)].filter((x) => s.units.filter((y) => x === y).length > 1);
  const unitList = Object.keys(db.units)
    .sort(byName(db.units))
    .map((i) => [i, db.units[i].n + " · " + db.units[i].cost + " vàng"]);
  const itemList = Object.keys(db.items)
    .filter((i) => !parts.includes(i))
    .sort(byName(db.items))
    .map((i) => [i, db.items[i].n]);
  const form = `<div class="lab-flex">${exercises.map((x, i) => b("sample," + i, x, i === s.sample ? "on" : "")).join("")}${b("random", "⇄  Bốc đề")}</div>
 <h4>1-1 → 1-3 · Tướng nhặt được</h4>
 ${select("units", [["", "Thêm tướng, có thể chọn trùng"], ...unitList], "", "Tướng trên bàn và hàng chờ")}
 ${tray("units", s.units)}
 ${sub(pairs.length ? "Có nhiều bản sao · " + list(db, pairs) + ". Ưu tiên kiểm tra khả năng lên sao." : "Có thể giữ một cặp để nâng sao mà vẫn để ngỏ hướng carry.")}
 <h4>1-4 · Linh kiện sau vòng quái</h4>
 <div class="lab-tray parts">${parts.map((i) => b("part," + i, image(db, i), "", db.items[i].n)).join("")}</div>
 ${tray("parts", s.parts)}
 ${select("items", [["", "Thêm trang bị hoặc ấn"], ...itemList], "", "Đồ đã ghép và ấn sở hữu")}
 ${tray("items", s.items)}${sub("Nhập riêng linh kiện còn dư. Bấm vào ảnh đã chọn để bỏ.")}
 ${s.aug ? tip("Lõi đã chọn · " + h(db.augs[s.aug].n) + " " + b("pick,", "Bỏ lõi")) : ""}`;
  const show = (g) =>
    routeCard(db, g[0], o.selected.c.id) +
    (g.length > 1
      ? `<details><summary>+ ${g.length - 1} biến thể cùng carry</summary>${g
          .slice(1)
          .map((r) => routeCard(db, r, o.selected.c.id))
          .join("")}</details>`
      : "");
  const result = `${sub(o.hits.length ? "Lọc theo tướng, đồ hoặc điều kiện phù hợp. Ưu tiên S → A → B, sau đó xét độ khớp." : "Chưa đủ tín hiệu. Các hướng dưới đây chỉ xếp theo hạng chung.")}
 ${o.groups.slice(0, 3).map(show).join("")}
 ${o.groups.length > 3 ? `<details><summary>Thêm ${o.groups.length - 3} nhóm có thể tập</summary>${o.groups.slice(3).map(show).join("")}</details>` : ""}
 ${o.locked.length ? `<details><summary>${o.locked.length} biến thể thiếu điều kiện</summary>${o.locked.map((r) => `<div class="lab-flex">${title(db, r)}${sub(r.missing.map((v) => h(v.label)).join(" · "))}</div>`).join("")}</details>` : ""}
 ${tip("Tên tướng trên thẻ là người gây sát thương. Yêu cầu mở tướng vẫn cần kiểm tra. Cùng một khung có thể dẫn đến nhiều bài.")}`;
  return card("Khởi đầu của bạn", form) + card("Hướng nên tìm hiểu", result);
}
function augmentView(db, s, o) {
  const augs = Object.keys(db.augs)
    .filter((i) => db.augs[i].rounds.includes("2-1"))
    .sort((a, b) => db.augs[a].n.localeCompare(db.augs[b].n, "vi"));
  const baseline = options(db, { ...s, aug: "", focus: "" });
  const choices = [0, 1, 2]
    .map((n) => {
      const id = s.picks[n],
        a = db.augs[id];
      const picker = select(
        "aug" + n,
        [["", "Chọn lõi…"], ...augs.map((i) => [i, db.augs[i].n])],
        id,
        "Lựa chọn " + (n + 1),
      );
      if (!a) return card("Ô " + (n + 1), picker);
      const next = options(db, { ...s, aug: id, focus: "" });
      const newRows = next.ready.filter((r) => baseline.locked.some((x) => x.c.id === r.c.id));
      const linked = [
        ...Map.groupBy(
          next.ready.filter((r) => r.linked && !r.required),
          (r) => db.units[r.carry].n,
        ).values(),
      ].map((group) => group[0]);
      const active = next.ready.find((r) => r.c.id === o.selected.c.id);
      const direct = {
        DA_KickStart:
          "Tướng 2 sao ngẫu nhiên giúp nâng sức mạnh ngay. Kiểm tra vai trò trước khi thay tuyến trước.",
        DA_CapitalGainsI: "Vàng trả ở 3-3. Nếu cần roll sớm để giữ máu, lợi tức tích được cũng sẽ giảm.",
        DA_BackupBows:
          "Có ngay một Cung. Phần thưởng tiếp theo cần thời gian. Hãy tìm người dùng được món ghép đầu tiên.",
        DA_TeamBuilding:
          "Máy sao chép nhỏ dùng được cho tướng tối đa 3 vàng. Kiểm tra giá chủ lực trước khi giữ máy.",
        DA_FlowingTears:
          "Kiểm tra ai còn cần Nước Mắt sau món đầu. Nhận thêm linh kiện muộn có thể chưa cứu được bàn yếu.",
      }[id];
      const tags = a.tags || [];
      const reason = newRows.length
        ? "Mở biến thể đặc thù. So số bản sao và đồ trước khi cam kết."
        : tags.includes("econ")
          ? "Kinh tế · So thời điểm nhận vàng với lúc cần lên cấp. Bàn yếu có thể không chờ được phần thưởng."
          : tags.includes("items")
            ? "Trang bị · Xác định người nhận đồ và phần linh kiện dư sau khi ghép."
            : "Đối chiếu thời điểm có hiệu lực, số tướng hưởng lợi và điểm yếu của bàn.";
      const selected = s.aug === id;
      const impact = active
        ? active.linked
          ? "Có liên hệ với đích đã chọn · " + h(active.linked)
          : "Chưa ghi nhận liên hệ trực tiếp với " + h(db.units[active.damage].n)
        : "Mất điều kiện của đích đang tập nếu đổi sang lõi này.";
      return card(
        `<span class="lab-flex">${image(db, id)}${h(a.n)}</span>`,
        picker +
          sub("Lõi " + h(a.rarity) + " · Hạng chung " + h(a.tier)) +
          "<p>" +
          h(a.desc) +
          "</p>" +
          tip(direct || reason) +
          p(impact) +
          (newRows.length
            ? h4("Mở thêm") + newRows.map((r) => `<div class="lab-flex">${title(db, r)}</div>`).join("")
            : "") +
          h4("Liên hệ với giáo án") +
          (linked
            .slice(0, 3)
            .map((r) => `<div class="lab-flex">${title(db, r)}</div>`)
            .join("") || sub("Chưa có liên hệ cụ thể được ghi nhận.")) +
          b(
            "pick," + (selected ? "" : id),
            selected ? "Bỏ lựa chọn" : "Thử lõi này",
            selected ? "on" : "primary",
          ),
        selected ? "picked" : "",
      );
    })
    .join("");
  return `<div class="lab-three">${choices}</div><div class="lab-wide">${tip("Lõi đầu chỉ lấy từ danh mục 2-1. Liên hệ với bài do AmeeTFT tổng hợp. Ba ô là lựa chọn để luyện, có thể khác nhóm độ hiếm. Đổi lõi sẽ tính lại danh sách đủ điều kiện.")}${b("step,0", "Xem lại hướng bài")}</div>`;
}
const h4 = (t) => "<h4>" + t + "</h4>";

function boardView(db, s) {
  const { row, variants, v, info, key, board } = stages(db, s);
  const warnings = positioning(db, info, board);
  const arena = `<div class="lab-flex">${[4, 5, 6, 7, 8, 9].map((n) => b("level," + n, "Cấp " + n, s.level === n ? "on" : "")).join("")}</div>
 <div class="lab-flex">${variants.map((x, i) => b("frame," + i, "Mẫu " + (i + 1) + (x.count ? " · " + x.count.toLocaleString("vi-VN") : ""), s.index === i ? "on" : "")).join("")}</div>
 ${sub(h(v.source) + " · Ô đứng do AmeeTFT bố trí tham khảo. Các mẫu ở từng cấp độc lập.")}
 <div class="lab-board">${board.map((u, i) => b("cell," + i, u ? image(db, u) : "·", "hexagon " + (cell === i ? "chosen " : "") + (u && u === info.holder ? "holder" : ""), "Ô " + (i + 1) + (u ? " · " + db.units[u].n : ""))).join("")}</div>
 ${sub("Chọn tướng rồi chọn ô để di chuyển hoặc đổi chỗ. Viền xanh đánh dấu người giữ đồ.")}
 <div class="lab-flex">${b("testPos", "Kiểm tra vị trí", "primary")}${b("resetPos", "Xếp lại")}</div>
 ${s.tested ? tip(warnings.length ? warnings.map(h).join("<br>") : "Không thấy lỗi cơ bản về hàng trước và khoảng cách. Hãy thử đổi phía chịu áp lực.") : ""}
 ${group(db, v.ids, true)}`;
  const previous = s.level > 4 ? frames(db, row, s.level - 1)[0] : null;
  const kept = previous?.ids.filter((id) => v.ids.includes(id)) || [];
  const added = previous ? v.ids.filter((id) => !previous.ids.includes(id)) : [];
  const delta = previous
    ? tip(
        "So với mẫu đầu cấp " +
          (s.level - 1) +
          " · Giữ " +
          (list(db, kept) || "không có tướng chung") +
          ". Thêm " +
          list(db, added) +
          (added.length >= 3 ? ". Hai mẫu khác khung. Đừng bán cả bàn để chuyển ngay." : "."),
      )
    : "";
  const tips =
    delta +
    h4("Tuyến trước") +
    (info.tanks.length
      ? group(db, info.tanks, true)
      : p("Khung chưa có tank thuần. So thêm một tướng chống chịu.")) +
    h4("Người giữ đồ") +
    (info.holder
      ? `<div class="lab-flex">${image(db, info.holder)}<b>${h(db.units[info.holder].n)}</b>${info.holder === row.damage ? "" : ` → ${image(db, row.damage)} ${h(db.units[row.damage].n)}`}</div>`
      : "") +
    p(
      info.holder === row.damage
        ? "Chủ lực đã có trong mẫu. Kiểm tra số sao trước khi chuyển đồ."
        : info.matches.length
          ? "Dùng chung " +
            list(db, info.matches) +
            ". Giữ tướng đang mạnh cho đến khi có người thay và cách chuyển đồ."
          : "Chưa có món phổ biến trùng bộ đích. So lại tầm đánh và cách gây sát thương trước khi giao đồ.",
    ) +
    sub(
      "Tộc hệ ở 1 sao, chưa tính ấn · " +
        (info.traits.map((t) => t.milestone + " " + h(db.traits[t.id].n)).join(" · ") || "Chưa kích hoạt"),
    ) +
    info.unlock.map((u) => tip(h(db.units[u].n) + " · " + h(db.units[u].unlock))).join("") +
    h4("Diễn biến giả định") +
    issueButtons(s) +
    p(diagnose(s, row).body);
  return card("Luyện xếp bàn", arena) + card("Khung giữ máu", tips);
}
const p = (text) => "<p>" + text + "</p>";
const issueButtons = (s) =>
  `<div class="lab-flex">${Object.entries(issues)
    .map(([key, [t]]) => b("issue," + key, t, s.issue === key ? "on" : ""))
    .join("")}</div>`;
function moneyView(db, s, o) {
  const e = economy(s),
    r = o.selected;
  const money = `<div class="lab-fields">${num("gold", "Vàng ban đầu", s.gold)}${num("reserve", "Mức giữ lại", s.reserve)}${num("xp", "Tiền lên cấp", s.xp)}${num("buy", "Tiền mua tướng", s.buy)}${num("spent", "Chi khác", s.spent)}</div>
 ${b("recalc", "Tính lại ngân sách", "primary")}
 <div class="lab-metrics">${metric(e.available, "Sau chi phí")}${metric(e.budget, "Có thể roll")}${metric(e.rolls, "Lượt đổi")}</div>
 ${tip(e.short ? "Thiếu " + e.short + " vàng để giữ mốc dự kiến. Thử hạ chi phí hoặc thay mức dự trữ." : "Nếu đổi " + e.rolls + " lần, còn " + e.after + " vàng. Giữ riêng tiền mua khi thấy tướng.")}
 ${p("Giả định mỗi lần đổi tốn 2 vàng. Chưa tính lượt miễn phí, lõi đổi giá hay thu nhập vòng sau.")}
 ${sub(r.c.style.startsWith("lvl") ? "Mốc tham khảo của bài là cấp " + r.c.style.slice(-1) + ". Giữ ngân sách ở cấp mục tiêu nếu vẫn đủ máu." : "Bài ưu tiên lên cấp. So chi phí nâng bàn ngay với thời gian chờ cấp tiếp theo.")}`;
  const { match } = r;
  const combos = Object.entries(db.items)
    .filter(([id, x]) => {
      if (x.recipe?.length !== 2) return false;
      const [a, c] = x.recipe;
      return s.parts.includes(a) && s.parts.filter((k) => k === c).length >= (a === c ? 2 : 1);
    })
    .sort(([a], [z]) => Number(r.wanted.includes(z)) - Number(r.wanted.includes(a)));
  const gear =
    h4("Đồ đích · " + h(db.units[r.damage].n)) +
    group(db, r.wanted, true) +
    h4("Linh kiện còn trên tay") +
    group(db, s.parts) +
    sub("Đã có · " + (list(db, s.items) || "Chưa có món hoàn chỉnh")) +
    tip(
      "Trùng bộ đích · " +
        (list(db, match.owned) || "Chưa có") +
        "<br>Ghép cùng lúc · " +
        (list(db, match.built) || "Chưa đủ linh kiện") +
        "<br>Còn thiếu · " +
        (list(db, match.missing) || "Đủ bộ"),
    ) +
    h4("Thử ghép một món") +
    (combos
      .map(([id, x]) =>
        b(
          "craft," + id,
          image(db, x.recipe[0]) + " + " + image(db, x.recipe[1]) + " → " + image(db, id) + h(x.n),
          "lab-craft",
        ),
      )
      .join("") || p("Thêm linh kiện ở phần Đọc bài để thử công thức.")) +
    `<div class="lab-flex">${s.items.map((id, i) => (db.items[id].recipe?.length === 2 ? b("undoCraft," + i, "Tách " + image(db, id), "", db.items[id].n) : "")).join("")}${b("step,0", "Chỉnh đồ")}</div>` +
    sub("Tách đồ chỉ hoàn tác trong phòng tập. Xem lại người giữ đồ trước khi quyết định ghép sớm.");
  return card("Tính ngân sách", money) + card("Thử ghép đồ", gear);
}
const metric = (value, label) => `<div><strong>${h(value)}</strong>${sub(label)}</div>`;
function pivotView(db, s, o) {
  const row = o.selected,
    d = diagnose(s, row),
    pivots = transitions(db, s, row, o.ready);
  const risk =
    h4("Trạng thái giả định") +
    `<div class="lab-fields">${num("hp", "Máu còn lại", s.hp, 200)}${num("loss", "Mất sau 2 trận", s.loss, 200)}${num("copies", "Bản sao chủ lực", s.copies, 9)}${num("gold", "Vàng đầu mốc", s.gold)}</div>` +
    issueButtons(s) +
    b("recalc", "Đánh giá lại", "primary") +
    tip("<b>" + d.action + "</b><br>" + d.body + (d.signals.length ? "<br>" + d.signals.join(" ") : "")) +
    sub(
      "Đây là bài tập theo giả định. Mốc mất ⅓ máu còn lại là tín hiệu luyện tập, chưa phải ngưỡng dự đoán.",
    ) +
    h4("Kiểm tra trước khi bán") +
    p(
      "Ai chịu đòn sau khi đổi? Ai nhận được đồ? Vàng còn đủ để mua và nâng sao không? Nếu chưa có câu trả lời, thử thay từng quân trước.",
    ) +
    b("step,3", "Xem ngân sách");
  const alternate = (
    t,
    i,
  ) => `<details ${i === 0 ? "open" : ""}><summary>${title(db, t.row)} · ${t.sameCarry ? "Đổi biến thể" : "Đổi hướng"}</summary>
 ${p((t.actual ? "Đồ bạn có dùng lại" : "Đồ hai carry dùng chung") + " · " + (list(db, t.same) || "Không trùng"))}
 ${sub("Giữ lại " + t.keep.length + " tướng")}${group(db, t.keep)}
 ${sub("Mua thêm " + t.add.length + " tướng · " + t.cost + " vàng cho một bản mỗi tướng")}${group(db, t.add, true)}
 ${p("Mốc bị giảm · " + (t.lost.map((t) => h(db.traits[t.id].n) + " " + t.milestone).join(", ") || "Không có"))}
 ${db.units[t.row.damage].unlock ? tip("Mở khóa · " + h(db.units[t.row.damage].unlock)) : ""}
 ${b("switch," + t.row.c.id, "Thử phương án này", "primary")}</details>`;
  const grouped = [...Map.groupBy(pivots, (t) => db.units[t.row.carry].n).values()];
  const show = (group, i) =>
    alternate(group[0], i) +
    (group.length > 1
      ? `<details><summary>+ ${group.length - 1} biến thể cùng carry</summary>${group
          .slice(1)
          .map((t) => alternate(t, 1))
          .join("")}</details>`
      : "");
  return (
    card("Bài đang gặp vấn đề gì?", risk) +
    card(
      "Các đường chuyển",
      sub(
        "So hai khung hoàn thiện, giả định 1 sao và chưa tính ấn. Chi phí chưa trừ tiền bán, chưa gồm roll hay lên cấp.",
      ) +
        (grouped.length
          ? grouped.map(show).join("")
          : p("Chưa tìm thấy hướng B trở lên có đồ hoặc khung phù hợp. Giữ khung hiện tại để so lại.")),
    )
  );
}

const questions = {
  open: [
    "Có một cặp tướng và hai linh kiện nhưng chưa có lõi. Điều gì đáng kiểm tra trước?",
    "Khung giữ máu và hai hướng dùng chung đồ",
    "Cố định một bài 3 sao ngay",
    "Một cặp tạo cơ hội nâng sao, chưa đảm bảo đủ bản sao để reroll.",
  ],
  aug: [
    "Biến thể hạng S cần lõi tướng ở 2-1. Nếu đã chọn một lõi khác?",
    "Loại biến thể cần lõi, giữ tướng nếu còn mạnh",
    "Vẫn xem đây là bài S có thể theo",
    "Hạng của đội hình được ghi nhận cùng điều kiện kích hoạt của biến thể đó.",
  ],
  board: [
    "Tank gục trước khi carry tung chiêu. Nên thử thay đổi nào trước?",
    "Gia cố tuyến trước và xem lại vị trí",
    "Bán carry để đổi hẳn bài",
    "Bảo vệ thêm một lần tung chiêu thường ít tốn kém hơn thay toàn bộ khung.",
  ],
  gear: [
    "Có một Gậy, một Cung và một Găng. Có thể ghép cùng lúc Cuồng Đao và Găng Bảo Thạch?",
    "Chưa đủ, cần thêm một Gậy",
    "Có thể ghép cả hai",
    "Cả hai công thức cùng cần một Gậy. Một linh kiện chỉ dùng được một lần.",
  ],
  pos: [
    "Carry bị áp sát trong khi tank vẫn còn sống. Thử gì trước?",
    "Đổi góc, thêm tướng che và tách carry",
    "Roll thêm chỉ để nâng tank",
    "Xem lại đường tiếp cận và góc đứng trước khi đổ thêm tiền.",
  ],
  pivot: [
    "Đã thấy carry mới 1 sao, người giữ đồ 2 sao vẫn thắng. Có nên đổi ngay?",
    "So cả bàn sau đổi và cách chuyển đồ",
    "Bán ngay tướng giữ đồ",
    "Thêm đúng tướng đích có thể làm yếu bàn nếu mất chống chịu hoặc mốc hệ.",
  ],
};
function quiz(s, db) {
  const e = economy(s);
  const key = s.practice || ["open", "aug", "board", "econ", "pivot"][step(s)];
  const selected = options(db, s).selected,
    unit = db.units[selected.damage];
  const item = selected.wanted.map((id) => db.items[id]).find((x) => x.recipe?.length === 2);
  const hero = eligibleComps(db).find((c) => c.hero);
  const recipe = item?.recipe.map((id) => db.items[id].n).join(" + ");
  const alternatives = {
    open: unit.unlock
      ? [
          "Mở " + unit.n + " cần kiểm tra điều gì?",
          unit.unlock,
          "Chỉ cần lên cấp cao hơn",
          "Mở khóa và tìm thấy tướng là hai bước riêng.",
        ]
      : [
          "Hướng " + unit.n + " hợp đồ nhưng chưa có chống chịu. Ưu tiên gì?",
          "Giữ tuyến trước đủ mạnh để chờ chủ lực",
          "Bán tank để tích bản sao carry",
          "Bàn cần đủ thời gian cho chủ lực tung chiêu.",
        ],
    board: [
      "Thua sát nút một vòng dù còn nhiều vàng. Có cần thay cả khung ngay?",
      "Thử nâng một cặp hoặc đổi vị trí",
      "Đổi hết sang bài cao hơn",
      "So thêm một trận trước khi chi cả ngân sách.",
    ],
    pos: [
      "Hai chủ lực kề nhau cùng trúng sát thương diện rộng. Cách thử nào ít tốn kém?",
      "Tách hai góc nhưng vẫn có tướng che",
      "Dồn cả hai vào một góc",
      "Khoảng cách làm giảm nguy cơ hai nguồn sát thương cùng bị khóa.",
    ],
    pivot: [
      "Muốn chuyển sang " + unit.n + " nhưng phải thay nhiều quân. Tính gì trước?",
      "Tổng tiền mua tướng và mốc hệ bị mất",
      "Chỉ cần so hạng chữ",
      "Hạng chung chưa tính giá chuyển từ bàn bạn đang có.",
    ],
  };
  if (hero)
    alternatives.aug = [
      "Lõi nào mở nhánh " + db.units[compCore(db, hero).damage].n + " chuyên biệt trong giáo án này?",
      db.augs[hero.hero].n,
      "Một lõi kinh tế bất kỳ",
      "Biến thể này có điều kiện lõi bắt buộc.",
    ];
  if (item)
    alternatives.gear = [
      "Linh kiện nào ghép thành " + item.n + "?",
      recipe,
      "Một linh kiện bất kỳ cùng bậc",
      "Cần đúng cả hai thành phần · " + recipe,
    ];
  const qa = ((s.turn || 0) % 3 !== 0 && alternatives[key]) || questions[key];
  const [q, yes, no, why] =
    key === "econ"
      ? [
          "Giữ " + s.reserve + " vàng sau mọi chi phí đã nhập. Có thể đổi tối đa bao nhiêu lần?",
          e.rolls + " lần",
          e.rolls + 2 + " lần",
          "Trừ chi phí và dự trữ khỏi vàng ban đầu, lấy phần không âm chia 2 rồi làm tròn xuống.",
        ]
      : qa;
  const correct = (s.turn || 0) % 2;
  return { key, q, yes, no, why, correct };
}
function quizView(s, db) {
  const { key, q, yes, no, why, correct } = quiz(s, db);
  const opts = correct ? [no, yes] : [yes, no];
  return card(
    "Tự kiểm tra · " + skills[key],
    p(h(q)) +
      `<div class="lab-flex">${opts.map((t, i) => b("answer," + i, h(t), answer === i ? "on" : "")).join("")}</div>` +
      (answer !== null
        ? tip((answer === correct ? "Đúng. " : "Xem lại. ") + why + " " + b("nextQuiz", "Luyện tiếp"))
        : ""),
    "lab-wide",
  );
}
function logView(db, S) {
  const records = S.trainingLog || [],
    stats = skillStats(records);
  const focus = stats[0],
    graded = records.filter((x) => typeof x.correct === "boolean");
  const intro = `<div class="lab-metrics">${metric(graded.length, "Câu đã làm")}${metric(graded.filter((r) => r.correct).length, "Trả lời đúng")}${metric(records.filter((x) => x.review).length, "Mốc xem lại")}</div>`;
  const next = card(
    records.length ? "Bài tập tiếp theo" : "Bắt đầu hồ sơ",
    intro +
      tip((focus.priority ? "Ưu tiên ôn " : "Tiếp tục học ") + skills[focus.key] + " · " + lesson[focus.key]) +
      b("practice," + focus.key, "Luyện ngay", "primary") +
      sub(
        "Ưu tiên theo câu trả lời sai và vấn đề bạn tự ghi nhận trong 100 lượt gần nhất. Kết quả chỉ phản ánh bài tập đã làm.",
      ) +
      stats
        .map(
          (t) =>
            `<div class="lab-flex lab-stat"><b>${skills[t.key]}</b>${sub(t.total ? t.total - t.errors + "/" + t.total + " đúng" : "Chưa làm")}${t.notes ? sub(t.notes + " mốc cần xem") : ""}${b("practice," + t.key, "Luyện")}</div>`,
        )
        .join(""),
  );
  const history = records
    .map(
      (r, i) => `<details><summary>${h(r.title)} · ${h(r.date)}</summary>
 <p class="log">${h(r.text)}</p>${r.state?.patch === db.meta.patch ? b("replay," + i, "Chơi lại mốc này") : ""} ${b("discard," + i, "Xóa")}</details>`,
    )
    .join("");
  return (
    '<div class="lab lab-grid">' +
    next +
    card("Quyết định đã lưu", history || p("Làm một câu hỏi hoặc lưu một quyết định để luyện lại.")) +
    "</div>"
  );
}
export function studio(ctx, profile) {
  const { db, S } = ctx;
  if (profile) return logView(db, S);
  S.training = cleanLab(db, labState(ctx));
  const s = S.training,
    o = options(db, s),
    r = o.selected;
  if (!r) return tip("Chưa có giáo án S, A hoặc B đủ điều kiện trong phiên bản này.");
  const turn = step(s);
  const catalog = o.ready.map((v) => [
    v.c.id,
    v.c.tier + " · " + db.units[v.damage].n + " · " + styleName(v.c.style) + " · " + v.c.n,
  ]);
  const header = `<div class="lab-head">
 <div><small>PHÒNG TẬP &nbsp; / &nbsp; TFT ${h(db.meta.patch)}</small><h2>${["Chưa biết đánh bài gì?", "Lõi nào thay đổi kế hoạch?", "Dựng khung giữ máu", "Chi vàng và ghép đồ", "Giữ khung hay đổi hướng?"][turn]}</h2></div>
 <div class="lab-target">${image(db, r.damage)}${select("focus", [["", "Tự chọn theo tín hiệu"], ...catalog], r.c.id, "Đích luyện tập · S → A → B")}</div>
 </div>
 <div class="lab-steps">${names.map((t, i) => b("step," + i, "<small>" + rounds[i] + "</small><b>" + t + "</b>", i === turn ? "on" : "")).join("")}</div>`;
  const view = [openView, augmentView, boardView, moneyView, pivotView][turn];
  return `<div class="lab">${header}${s.replayNote ? tip(h(s.replayNote) + b("clearNote", "Đã hiểu")) : ""}<div class="lab-grid">${view(db, s, o)}
 <div class="lab-wide lab-actions">${b("save", "Lưu quyết định")}${b("guide", "Xem giáo án")}${b("step," + ((turn + 1) % 5), turn === 4 ? "Về đầu bài tập" : "Tiếp · " + names[turn + 1], "primary")}</div>
 ${quizView(s, db)}</div>${sub("Luyện trước trận và xem lại tình huống giả định. Xếp hạng lấy từ MetaTFT. Gợi ý ghép đồ và chuyển bài do AmeeTFT suy luận.")}</div>`;
}
function storeEntry(ctx, s, entry) {
  const logs = (ctx.S.trainingLog ??= []);
  logs.unshift({ ...entry, state: snapshot(s), date: new Date().toLocaleString("vi-VN") });
  logs.length = Math.min(logs.length, 100);
}
const readNumbers = (s) => {
  for (const input of document.querySelectorAll("[data-amount]")) {
    s[input.dataset.amount] = Math.min(Number(input.max), Math.max(0, Math.floor(Number(input.value) || 0)));
    input.value = s[input.dataset.amount];
  }
};
function clearSelection(s) {
  cell = -1;
  answer = null;
  s.tested = false;
  s.position = null;
  s.index = 0;
  s.focus = "";
  s.practice = "";
}
export function studioInput(t, ctx, refresh) {
  const s = labState(ctx),
    k = t.dataset.learn,
    v = t.value;
  if (t.dataset.amount) {
    readNumbers(s);
    answer = null;
    ctx.save();
    return;
  }
  if (!k) return;
  if (k === "focus") {
    clearSelection(s);
    s.focus = v;
  } else if (k === "units" || k === "items") {
    if (!v) return;
    if (s[k].length >= (k === "units" ? 12 : 9)) {
      t.value = "";
      return ctx.toast("Bỏ một lựa chọn trước khi thêm.");
    }
    s[k].push(v);
    clearSelection(s);
  } else if (k.startsWith("aug")) {
    const i = Number(k.at(-1));
    if (s.picks[i] === s.aug) s.aug = "";
    s.picks[i] = v;
    if (v) s.picks = s.picks.map((x, j) => (j !== i && x === v ? "" : x));
    clearSelection(s);
  }
  ctx.save();
  refresh(ctx);
}
export function studioAct(payload, ctx, refresh, setMode) {
  const { db, S, toast, save } = ctx,
    s = labState(ctx);
  const [k, v, z] = payload.split(","),
    i = Number(v);
  readNumbers(s);
  const target = () => options(db, s).selected;
  let scroll = false;
  if (k === "step") {
    s.stage = i;
    s.practice = "";
    resetTraining();
    scroll = true;
  }
  if (k === "clearNote") s.replayNote = "";
  if (k === "sample" || k === "random") {
    S.training = freshLab(db, k === "sample" ? i : 4);
    if (k === "random") {
      const t = S.training;
      const pool = eligibleComps(db).filter((c) => c.variants.some((x) => x.lv === 4 && x.early));
      const random = (a) => a[Math.floor(Math.random() * a.length)];
      const comp = random(pool),
        frame = comp?.variants.find((x) => x.lv === 4 && x.early);
      if (frame) t.units = frame.ids.slice();
      const choices = Object.keys(db.items).filter(
        (id) => id.startsWith("DA_Component_") && !/Spatula|FryingPan/.test(id),
      );
      t.parts = Array.from({ length: 3 }, () => random(choices));
      const initial = Object.keys(db.augs).filter((id) => db.augs[id].rounds.includes("2-1"));
      const rarity = db.augs[random(initial)]?.rarity;
      const picks = initial.filter((id) => db.augs[id].rarity === rarity);
      while (picks.length && t.picks.length < 3)
        t.picks.push(picks.splice(Math.floor(Math.random() * picks.length), 1)[0]);
      t.sample = -1;
    }
    resetTraining();
  }
  if (k === "focus" || k === "switch") {
    clearSelection(s);
    s.focus = v;
    if (k === "switch") {
      s.stage = 2;
      scroll = true;
    }
  }
  if (k === "remove") {
    s[v].splice(Number(z), 1);
    clearSelection(s);
  }
  if (k === "part") {
    if (s.parts.length >= 10) return toast("Tối đa 10 linh kiện.");
    s.parts.push(v);
    clearSelection(s);
  }
  if (k === "pick") {
    s.aug = v;
    clearSelection(s);
    if (v) {
      const next = options(db, s);
      s.focus = next.ready.find((r) => r.c.hero === v)?.c.id || "";
    }
  }
  if (k === "level" || k === "frame" || k === "resetPos") {
    if (k === "level") s.level = i;
    s.index = k === "frame" ? i : k === "level" ? 0 : s.index;
    s.position = null;
    s.tested = false;
    cell = -1;
  }
  if (k === "cell") {
    const { board, key } = stages(db, s);
    if (cell < 0) {
      if (board[i]) cell = i;
    } else {
      [board[i], board[cell]] = [board[cell], board[i]];
      s.position = { board, key };
      s.tested = false;
      cell = -1;
    }
  }
  if (k === "testPos") s.tested = true;
  if (k === "issue") s.issue = v;
  if (k === "craft" || k === "undoCraft") {
    if (k === "craft" && s.items.length >= 9) return toast("Tối đa 9 trang bị.");
    if (k === "undoCraft" && s.parts.length > 8) return toast("Cần trống hai ô linh kiện.");
    const focus = target().c.id;
    if (k === "craft") {
      const parts = s.parts.slice();
      for (const id of db.items[v].recipe) {
        const index = parts.indexOf(id);
        if (index < 0) return;
        parts.splice(index, 1);
      }
      s.parts = parts;
      s.items.push(v);
    } else {
      s.parts.push(...db.items[s.items[i]].recipe);
      s.items.splice(i, 1);
    }
    s.focus = focus;
    answer = null;
  }
  if (k === "guide") {
    S.current = target().c.id;
    save();
    ctx.openGuide(S.current);
    return;
  }
  if (k === "save") {
    const row = target(),
      d = diagnose(s, row),
      e = economy(s);
    storeEntry(
      ctx,
      { ...s, focus: row.c.id },
      {
        title: names[step(s)] + " · " + db.units[row.damage].n + " · " + row.c.tier,
        text:
          routeText(db, row) +
          "\n" +
          d.action +
          " · " +
          d.body +
          "\nVàng có thể roll · " +
          e.budget +
          "\n" +
          (db.augs[s.aug]?.n || "Chưa chọn lõi"),
      },
    );
    toast("Đã lưu trong Hồ sơ.");
  }
  if (k === "answer") {
    if (answer !== null) return toast("Chọn Luyện tiếp để làm câu khác.");
    const q = quiz(s, db);
    answer = i;
    storeEntry(ctx, s, {
      skill: q.key,
      correct: i === q.correct,
      title: skills[q.key] + (i === q.correct ? " · Đúng" : " · Cần ôn"),
      text: q.q + "\n" + q.why,
    });
  }
  if (k === "nextQuiz" || k === "practice") {
    s.turn = (s.turn || 0) + 1;
    s.practice =
      k === "practice" ? v : Object.keys(skills)[(Object.keys(skills).indexOf(quiz(s, db).key) + 1) % 7];
    s.stage = steps[s.practice];
    resetTraining();
    setMode(3);
  }
  if (k === "replay") {
    const entry = S.trainingLog[i];
    S.training = cleanLab(db, structuredClone(entry.state));
    resetTraining();
    setMode(3);
    scroll = true;
    if (entry.state.focus && options(db, S.training).selected?.c.id !== entry.state.focus)
      S.training.replayNote =
        "Đích cũ thiếu điều kiện hoặc đã xuống dưới B. Đã chọn lại hướng phù hợp dữ liệu hiện tại.";
  }
  if (k === "discard") S.trainingLog.splice(i, 1);
  save();
  refresh(ctx);
  if (scroll) $("page").scrollTop = 0;
  if (k === "practice" || k === "nextQuiz")
    document.querySelector(".lab-grid > section:last-child")?.scrollIntoView({ block: "nearest" });
}

export function replaySummary(S) {
  const events = S.reviewPoints || [];
  return `<div id="timeline" class="lab">${
    events.length
      ? card(
          "Dòng thời gian",
          p(h(reviewTrend(events))) +
            events
              .slice()
              .sort((a, b) => a.round.localeCompare(b.round))
              .map(
                (e) =>
                  `<div class="lab-flex lab-stat"><b>${h(e.round)}</b>${h(issues[e.issue]?.[0] || "Chưa rõ")} ${sub((e.hp || "–") + " máu · " + (e.gold || "–") + " vàng")}${b("point," + e.round, "Thử lại")}</div>`,
              )
              .join("") +
            b("newReview", "Kết thúc trận này"),
        )
      : sub("Lưu từ hai vòng trong cùng trận để so máu, vàng, cấp và mốc cần xem lại.")
  }</div>`;
}
export function reviewExtras(S) {
  return (
    select(
      "incident",
      [["", "Chưa rõ"], ...Object.entries(issues).map(([k, [t]]) => [k, t])],
      "",
      "Diễn biến quan sát được",
    ) +
    b("capture", "Ghi mốc vào hồ sơ") +
    replaySummary(S)
  );
}
export function reviewAct(payload, ctx, c, setMode, refresh) {
  const { db, S, save, toast } = ctx;
  const [k, v] = payload.split(",");
  const rows = (S.reviewPoints ??= []);
  if (k === "newReview") {
    if (!confirm("Kết thúc dòng thời gian này? Các mốc vẫn còn trong Hồ sơ.")) return;
    S.reviewPoints = [];
    save();
    refresh(ctx);
    return;
  }
  if (k === "point") {
    const point = rows.find((x) => x.round === v);
    if (!point) return;
    S.training = cleanLab(db, structuredClone(point.state));
    setMode(3);
    resetTraining();
    save();
    refresh(ctx);
    $("page").scrollTop = 0;
    return;
  }
  const [round, gold, level, hp] = ["round", "gold", "level", "hp"].map((id) => $(id).value.trim());
  if (
    !$("confirmed").checked ||
    !/^[1-9]-[1-7]$/.test(round) ||
    [gold, level, hp].some((n, i) => n && (!/^\d+$/.test(n) || +n > [999, 11, 200][i] || (i === 1 && +n === 0)))
  )
    return toast("Xác nhận dữ kiện và kiểm tra vòng, vàng, cấp, máu.");
  if (rows.some((x) => x.round === round))
    return toast("Đã lưu vòng này. Chọn một vòng khác hoặc kết thúc trận.");
  const issue = document.querySelector("[data-learn=incident]").value;
  const state = freshLab(db, 4),
    aug = $("picked").value;
  if (aug && db.augs[aug]?.rounds.includes("2-1")) {
    state.aug = aug;
    state.picks = [aug];
  }
  state.issue = issue;
  state.stage = 4;
  state.focus = c.id;
  state.replayNote =
    "Xem lại vòng " +
    round +
    ". Các ô chưa ghi nhận dùng giá trị giả định. Điều chỉnh chi phí trong Vàng & trang bị. ";
  if ((c.hero && state.aug !== c.hero) || !options(db, state).ready.some((r) => r.c.id === c.id))
    state.replayNote += "Thiếu lõi hoặc ấn của bài cũ, đã chọn hướng khác. ";
  if (gold !== "") state.gold = +gold;
  if (hp !== "") state.hp = +hp;
  if (level) state.level = Math.min(9, Math.max(4, +level));
  const row = { round, gold, level, hp, issue, state };
  rows.push(row);
  const label = issues[issue];
  storeEntry(ctx, state, {
    title: "Sau trận · " + round + " · " + (label?.[0] || "Tự xem lại"),
    text: [
      c.n,
      "Cấp " + (level || "–") + " · " + (hp || "–") + " máu · " + (gold || "–") + " vàng",
      db.augs[aug]?.n || "",
      label?.[1],
      $("remark").value,
    ]
      .filter(Boolean)
      .join("\n"),
    review: true,
    skill: issue !== "stable" ? label?.[2] : null,
  });
  save();
  $("timeline").outerHTML = replaySummary(S);
  $("confirmed").checked = false;
  toast("Đã ghi mốc. Giữ nguyên video để xem vòng tiếp theo.");
}
