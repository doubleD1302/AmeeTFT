import { boardAdvice, overlaySteps, roadmap } from "./roadmap.js";
import { augmentFits } from "./augment-fit.js";
import { esc as h, styleName, tierOrder, validate, makeTeam, activeTraits, teamLevel, suggestedAugments, beachInstruments, instrumentSettings } from "./core.js";
import { coachPage, coachEvent, coachInput, coachTab } from "./coach.js";
import { setReports } from "./match-review.js";
import { beginGuide } from "./studio.js";
import { eligible } from "./training.js";
import { progression, chosen, lineup, pinBoards } from "./levels.js";
import { boardFlexView, swapsFor } from "./flex.js";
import { compCore, compRequirements, groupComps } from "./comps.js";
import { boardObjects, suggestedObjects } from "./positions.js";
import { createCommands } from "./commands.js";
import { compIndex, compScore, matchesWords, normalize } from "./search.js";
const $ = (s) => document.querySelector(s),
  bridge = window.chrome?.webview;
const icons = {
  panel: "M5 4h14a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2ZM9 4v16",
  arrow: "M6 18 18 6M8 6h10v10",
  rows: "M3 4h18v6H3zM3 14h18v6H3z",
  home: "M4 4h6v6H4zM14 4h6v6h-6zM4 14h6v6H4zM14 14h6v6h-6z",
  board: "M12 2l9 5v10l-9 5-9-5V7zM3 7l9 5 9-5M12 12v10",
  items: "M2 8l5-5h10l5 5-10 13zM2 8h20M7 3l5 18 5-18",
  aug: "M10 4q1 8 8 9-7 1-8 9-1-8-8-9 7-1 8-9ZM18 2v6m-3-3h6",
  coach: "M3 5h18v13H9l-6 4zM7 10h10M7 14h6",
  star: "M12 2l3 6.5L22 10l-5 5 1 7-6-3.4L6 22l1-7-5-5 7-1.5z",
  setting: "M3 7h6m4 0h8M3 17h10m4 0h4M9 5h4v4H9zM13 15h4v4h-4z",
  pin: "M7 3h10l-1 8 4 4H4l4-4zM12 15v7",
  search: "M16 16l5 5M18 10a8 8 0 1 1-16 0 8 8 0 1 1 16 0",
  screen: "M2 4h20v14H2zM8 22h8M12 18v4",
  close: "M6 6l12 12M18 6L6 18",
  minimize: "M5 14h14",
  book: "M16 7a4 4 0 1 1-8 0 4 4 0 1 1 8 0ZM4 21v-1a7 6 0 0 1 7-6h2a7 6 0 0 1 7 6v1Z",
  copy: "M9 9h12v12H9zM5 15H3V3h12v2",
  plus: "M12 4v16M4 12h16",
  chart: "M4 4v16h17M8 15l4-5 4 2 5-7",
};
const ico = (k) =>
  icons[k]
    ? '<svg aria-hidden="true" class="icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><path d="' +
      icons[k] +
      '"/></svg>'
    : "";
const btn = (a, t, k = "", cl = "", title = "") =>
  '<button type="button" data-a="' +
  h(a) +
  '" class="' +
  cl +
  '" title="' +
  h(title || t) +
  '">' +
  ico(k) +
  t +
  "</button>";
const selectLabels = {
  variant: "Sơ đồ theo cấp", style: "Lối chơi", sort: "Sắp xếp", stage: "Vòng nâng cấp",
  rarity: "Độ hiếm", itemGroup: "Loại trang bị", itemTier: "Hạng trang bị",
  costFilter: "Giá tướng", tier: "Hạng nâng cấp", stars: "Số sao", coachComp: "Đội hình tập luyện",
  opacity: "Độ trong suốt bổ sung của nền",
  searchScope: "Phạm vi tìm kiếm",
};
const sel = (id, opts, val, attrs = "") =>
  '<select aria-label="' +
  h(selectLabels[id] ?? id) +
  '" id="' +
  id +
  '" ' +
  attrs +
  ">" +
  opts
    .map(
      ([v, t]) => '<option value="' + h(v) + '" ' + (v == val ? "selected" : "") + ">" + h(t) + "</option>",
    )
    .join("") +
  "</select>";
const search = (hint, val = "") =>
  '<label class="search">' +
  ico("search") +
  '<input id="search" type="search" aria-label="' + h(hint) + '" placeholder="' +
  hint +
  '" value="' +
  h(val) +
  '"></label>';
const rank = (t) => '<span class="rank r' + h(t) + '">' + h(t) + "</span>";
const empty = (t) => '<div class="empty">' + h(t) + "</div>";
const pic = (id, cl = "") => '<img draggable="false" class="' + cl + '" src="img/' + id + '.png" alt="">';
let db,
  U,
  I,
  T,
  A,
  C,
  compGroups,
  groupByComp,
  requirements,
  searchIndex,
  searchScope = "all",
  commands,
  S,
  view = "home",
  q = "",
  sort = "tier",
  collapsed = true,
  trialPreview = false,
  trialSteps,
  filter = "",
  group = "",
  stage = "",
  rarity = "",
  tab = 0,
  variation = -1,
  book = "units",
  slot = -1,
  drag = -1,
  draft,
  undo = [],
  toastId,
  pinnedName = "",
  selectedAug = null;
const send = (type, data = {}) => bridge?.postMessage({ type, ...data });
function toast(t) {
  const e = $("#toast");
  e.textContent = t;
  e.className = "show";
  clearTimeout(toastId);
  toastId = setTimeout(() => (e.className = ""), 3400);
}
const cur = () => C.find((c) => c.id === S.current) || C[0];
const save = () => {
  if (bridge) send("save", { state: S });
  else localStorage.setItem("nhipco", JSON.stringify(S));
};
const persist = () => {
  S.draft = draft;
  save();
};
const cost = ["", "#9ba4b2", "#57c696", "#50a8ff", "#bc7af2", "#f4bd58", "#fa896f", "#ff7960"];
const tierColors = ["S","A","B","C","D","–"];
const ratingInfo = (x) => x.tier === "–" ? "Chưa đủ dữ liệu so sánh" :
  `Hạng ${x.tier} · ${x.group} · TB ${x.avg.toFixed(2)} · ${count(x.samples)} mẫu`;
const portrait = (u, dim = 42) =>
  `<span class="portrait" style="--dim:${dim}px;--cost:${cost[U[u].cost]}" title="${h(U[u].n)} · ${U[u].cost} vàng">${pic(u)}</span>`;
const item = i => {
  const gear = I[i];
  const recipe = gear.recipe.map(k => I[k]?.n).filter(Boolean).join(" + ");
  const title = [gear.n, recipe, gear.desc].filter(Boolean).join("\n");
  return `<span class="item" title="${h(title)}">${pic(i)}</span>`;
};
const augimg = i => `<span class="augimg">${A[i].icon ? pic(i) : ico("aug")}</span>`;
function tierSections(ids, data, gridClass, draw) {
  return tierColors.map(t => {
    const members = ids.filter(i => data[i].tier === t);
    if (!members.length) return "";
    return `<section class="tier-section"><header>${rank(t)}<b>${t === "–" ? "Chưa xếp hạng" : "Hạng " + t}</b><small>${members.length}</small></header>
      <div class="grid ${gridClass}">${members.map(draw).join("")}</div></section>`;
  }).join("") || empty("Không có kết quả.");
}
function priorities(c) {
  const keys = c.ids.filter(id=>c.gear[id]?.length);
  const {damage:carry} = compCore(db,c);
  const tank = keys.find(id => id !== carry && U[id].role.includes("Tank"));
  if (c.priority?.length) return { carry, tank, parts:c.priority.slice(0,4) };
  const counts = new Map();
  for (const k of [carry,tank].filter(Boolean)) {
    for (const gear of c.gear[k] || []) {
      if (gear.includes("Emblem")) continue;
      for (const part of I[gear].recipe) if (I[part]) counts.set(part,(counts.get(part)||0)+1);
    }
  }
  const parts = [...counts].sort((a,b)=>b[1]-a[1]).slice(0,4);
  return { carry, tank, parts };
}
function conditions(c) {
  const {carry, tank, parts} = priorities(c);
  return `<div><small>Chủ lực</small><b>${h(U[carry].n)}</b></div>
    ${tank ? "<div><small>Chống chịu</small><b>"+h(U[tank].n)+"</b></div>" : ""}
    ${parts.length ? '<div><small>Mảnh ưu tiên</small><div class="flex">' +
      parts.map(([id,n])=>btn("item:"+id,item(id)+" ×"+n,"","mini",I[id].n)).join("") + "</div></div>" : ""}
    ${c.stars.length ? "<div><small>Mục tiêu 3 sao</small><b>"+h(c.stars.map(u=>U[u].n).join(", "))+"</b></div>" : ""}
    `;
}
function opening(c, plans) {
  const start = plans.find(plan => plan.lv === 4 && plan.early);
  const {parts} = priorities(c);
  if (!start && !parts.length) return "";
  return `<div class="opener">
    ${start ? `<div><h4>Khởi đầu cấp 4</h4><div class="row">
      ${start.ids.map(id => btn("unit:" + id, portrait(id, 34), "", "mini", U[id].n)).join("")}
    </div></div>` : ""}
    ${parts.length ? `<div><h4>Mảnh ưu tiên</h4><div class="row">
      ${parts.map(([id, n]) => btn("item:" + id, item(id) + (n > 1 ? " ×" + n : ""), "", "mini", I[id].n)).join("")}
    </div></div>` : ""}
  </div>`;
}
function stageNotes(steps) {
  const points = ["2-1", "3-2", "4-2"].map(round => steps.find(s => s.round === round)).filter(Boolean);
  return `<div class="stage-notes">${points.map(s => {
    const changes = s.adds.length ? "Thêm " + s.adds.map(id => U[id].n).join(", ") + ". " : "";
    const text = s.round === "2-1" ? s.text : changes + s.gear;
    return `<button type="button" data-a="route:${s.idx}" title="Xem sơ đồ cấp ${s.lv}">
      <b>Giai đoạn ${s.round[0]}</b><small>${s.round} · Cấp ${s.lv}</small>
      <span>${h(text)}</span></button>`;
  }).join("")}</div>`;
}
function timeline(c) {
  const steps = roadmap(db,c);
  const link = (s, cls) => btn("route:"+s.idx, `${s.round} <span>Lv.${s.lv}</span>`, "", cls, "Xem sơ đồ cấp "+s.lv);
  const names = ids => ids.map(u => U[u].n).join(", ");
  return `<div class="path-intro"><div><h3>${h(c.n)} · ${h(styleName(c.style))}</h3>
    <small>Mốc tham khảo từ 2-1. Chọn mốc để mở sơ đồ. Điều chỉnh theo máu, vàng và số bản sao.</small></div>
    <div class="conditions">${conditions(c)}</div>
    <div class="checkpoints">${steps.map(s => link(s,"checkpoint")).join("")}</div></div>` +
    steps.map(s => `<article class="steps path-step">
      <div>${link(s,"point")}<small>${s.measured ? "Mốc MetaTFT" : "Mốc gợi ý"}</small></div>
      <div class="stepdata"><h4>${h(s.title)}</h4><p>${h(s.text)}</p>
        <div class="stepteam">${s.ids.map(u => btn("unit:"+u, portrait(u,38),"","mini",U[u].n)).join("")}
        <small>${h(s.source)}${s.count ? " · "+count(s.count)+" mẫu · TB "+s.avg.toFixed(2) : ""}</small></div>
        ${s.adds.length ? `<div class="changes"><b>+ ${h(names(s.adds))}</b>${s.drops.length ? "<span>− "+h(names(s.drops))+"</span>" : ""}</div>` : ""}
        <div class="path-gear">${s.items.map(k => btn("item:"+k,item(k),"","mini",I[k].n)).join("")}<span>${h(s.gear)}</span></div>
        ${s.aug ? btn("auginfo:"+s.aug,augimg(s.aug)+"<b>"+h(A[s.aug].n)+"</b><small>"+h(c.links[s.aug])+"</small>","","aug-choice",A[s.aug].n) : ""}
      </div></article>`).join("") +
      "<small>AmeeTFT tổng hợp cách chơi và gợi ý lõi. Mốc lên cấp và đội hình từng cấp có thể đến từ các mẫu khác nhau.</small>" +
      btn("coach","Phân tích với huấn luyện viên","coach");
}

const tags = (t) => '<span class="tag">' + h(t) + "</span>";
const team = (ids) => '<div class="team">' + ids.map((u) => portrait(u)).join("") + "</div>";
const count = (n) => n.toLocaleString("vi-VN");
const tabs = (a, labels, index) =>
  '<div class="tabs">' +
  labels.map((t, i) => btn(a + ":" + i, t, "", index == i ? "active" : "")).join("") +
  "</div>";
const blank = () => ({
  set: 19,
  name: "Đội hình mới",
  cells: Array(28).fill(null),
  instruments: instrumentSettings(),
  notes: "",
  code: "",
  base: "",
});
const pages = {
  home: "Đội hình",
  board: "Xây đội hình",
  aug: "Nâng cấp",
  book: "Tướng",
  items: "Trang bị",
  coach: "Huấn luyện",
  star: "Đã lưu",
  setting: "Thiết lập",
};
const workspaces = [
  ["Thư viện", ["home", "items", "aug", "book"]],
  ["Cá nhân", ["board", "star", "coach"]],
];
const navPages = [...workspaces.flatMap(([, ids]) => ids), "setting"];
const opts = (ls, all) => [["", all], ...ls.map((x) => [x, x])];
const selected = () => chosen(db, cur(), variation).ids;
const ctx = () => ({ db, S, btn, h, sel, send, save, toast, cur, augimg, rank, show, go, bridge, openGuide: id => selectComp(id,true) });
function show(body) {
  const d = $("#modal");
  d.innerHTML =
    '<div class="modal-bar">' +
    btn("close", "", "close", "quiet", "Đóng") +
    '</div>' +
    body;
  if (!d.open) d.showModal();
  d.scrollTop = 0;
}
function go(to, query = "") {
  view = to;
  sort = "tier";
  collapsed = false;
  q = query;
  filter = stage = rarity = group = "";
  searchScope = "all";
  slot = -1;
  $("#page").scrollTop = 0;
  render();
}
function nav() {
  const link = (id) =>
    `<button type="button" data-a="go:${id}" class="rail-link" aria-label="${pages[id]}"
       title="${pages[id]} · Ctrl + ${navPages.indexOf(id) + 1}"${id === view ? ' aria-current="page"' : ""}>
      ${ico(id)}<span class="navtxt">${pages[id]}</span>
    </button>`;
  $("#rail").innerHTML =
    '<div class="brand"><img class="emblem" src="brand/amee.png" alt=""><strong class="wordmark">Amee<b>TFT</b></strong></div>' +
    workspaces.map(([name, ids]) => `<nav class="rail-group" aria-label="${name}">
      <span class="rail-heading">${name}</span>${ids.map(link).join("")}</nav>`).join("") +
    `<div class="grow"></div>
    <button type="button" class="rail-overlay" data-a="toggle" title="Cách mở bảng trong trận · Alt + Q" aria-label="Bảng trong trận">
      ${ico("screen")}<b>Bảng trong trận</b>${ico("arrow")}
      <small>${pinnedName ? "Đã ghim · " + h(pinnedName) : "Ẩn hoặc hiện với <kbd>Alt Q</kbd>"}</small>
    </button>
    <div class="rail-foot">${link("setting")}</div>`;
  const collapsedRail = document.body.classList.contains("compact-nav");
  $("#top").innerHTML =
    `<div class="app-frame page-heading">
      <button type="button" class="panel-toggle" data-a="sidebar" aria-controls="rail" aria-expanded="${!collapsedRail}"
        title="${collapsedRail ? "Mở rộng" : "Thu gọn"} thanh bên">${ico("panel")}</button>
      <h1>${pages[view]}</h1>
      <span class="app-patch">Mùa 19 <b>${h(db.meta.patch)}</b></span>
      <div class="app-actions">${pageActions()}</div>
      <button type="button" data-a="commands" class="command-trigger" aria-label="Tìm hoặc chuyển nhanh" aria-keyshortcuts="Control+K">
        ${ico("search")}<span>Tìm nhanh</span><kbd>Ctrl K</kbd>
      </button>
      ${bridge ? `<div class="window-controls">
        ${btn("window:minimize", "", "minimize", "window-minimize", "Thu xuống thanh tác vụ")}
        ${btn("window:close", "", "close", "window-close", "Thoát AmeeTFT")}
      </div>` : ""}
    </div>`;
}

function render() {
  nav();
  $("#page").dataset.view = view;
  $("#page").innerHTML = {
    home: home,
    star: saved,
    board: builder,
    aug: augments,
    items: equipment,
    book: library,
    coach: () => '<div id="coach-content">' + coachPage(ctx()) + "</div>",
    setting: settings,
  }[view]();
}
function pageActions() {
  return (pinnedName ? btn("unpin", "Bỏ ghim", "close", "unpin", "Bỏ ghim " + pinnedName) : "") +
    (view === "board" ? btn("pin", "Ghim bản nháp", "pin", "primary") : "");
}
function requirementLabel(c) {
  const names = requirements.get(c).map(r => r.label);
  return names.length ? "Cần " + names.join(" · ") : c.situational ? "Bài tình huống" : "";
}
function requirementIcons(c) {
  return requirements.get(c).filter(r => r.icon).map(r =>
    `<span class="requirement-icon" title="Cần ${h(r.label)}">${pic(r.id)}</span>`).join("");
}
function rankSource(c) {
  const tier = c.tier === "–" ? "Chưa xếp hạng" : "Hạng " + c.tier + " theo MetaTFT";
  return `${tier} · Bản ${db.meta.patch}${c.situational ? " · Bài tình huống" : ""}`;
}
function viewGroups() {
  return view === "star" ? groupComps(db, C.filter(c => S.fav.includes(c.id))) : compGroups;
}
function compSearch() {
  return `<div class="comp-search">
    ${sel("searchScope", [["all", "Tất cả"], ["carry", "Chủ lực"], ["units", "Tướng"], ["traits", "Tộc hệ"],
      ["gear", "Trang bị"], ["required", "Lõi và ấn cần có"]], searchScope)}
    <label class="search">${ico("search")}
      <input id="search" type="search" aria-label="Tìm đội hình" autocomplete="off" spellcheck="false"
        placeholder="Tìm tướng, tộc hệ, lõi, trang bị…" value="${h(q)}" aria-keyshortcuts="Control+F">
      <kbd>Ctrl F</kbd>
    </label>
    <button type="button" data-a="clearSearch" aria-label="Xóa tìm kiếm" title="Xóa tìm kiếm (Esc)">${ico("close")}</button>
  </div>`;
}
function suggestions(matches) {
  return `<div class="search-summary"><b role="status">${matches.length} bài phù hợp</b>
    <small>↑ ↓ chọn bài · Enter mở · Esc xóa</small></div>
    <div class="search-picks" aria-label="Gợi ý đội hình" role="group">
      ${matches.slice(0, 6).map(({c}) =>
        `<button type="button" data-a="pickComp:${c.id}" title="${h([c.n, rankSource(c), requirementLabel(c)].filter(Boolean).join(" · "))}">
          ${portrait(compCore(db, c).carry, 34)}
          <span><b>${h(c.n)}</b><small>${h(styleName(c.style))} · Top 4 ${c.top}%</small></span>
          ${rank(c.tier)}
        </button>`).join("")}
    </div>`;
}
function list() {
  const query = normalize(q);
  let matches = C.filter(c => (view !== "star" || S.fav.includes(c.id)) && (!filter || c.style === filter))
    .map(c => ({ c, score: compScore(searchIndex.get(c), query, searchScope) }))
    .filter(hit => hit.score).sort((a, b) => b.score - a.score);
  if (matches[0]?.score === 100) matches = matches.filter(hit => hit.score === 100);
  const scores = new Map(matches.map(({ c, score }) => [c, score]));
  const arr = viewGroups().flatMap(entry => {
    const shown = [entry.main, ...entry.variants].filter(c => scores.has(c))
      .sort((a,b) => scores.get(b) - scores.get(a))[0];
    return shown ? [{ ...entry, shown }] : [];
  });
  const current = cur();
  const includesCurrent = ({ main, variants }) => main === current || variants.includes(current);
  if (sort === "default") arr.sort((a,b)=>Number(includesCurrent(b))-Number(includesCurrent(a)));
  else if (sort === "tier") arr.sort(({ shown: a }, { shown: b }) => tierOrder(a.tier) - tierOrder(b.tier) || scores.get(b) - scores.get(a));
  else arr.sort(({ shown: a }, { shown: b }) => (sort == "avg" ? a.avg - b.avg : b[sort] - a[sort]));
  if (!arr.length) return empty("Không có bài phù hợp. Thử đổi từ khóa hoặc bộ lọc.");
  const picks = query ? suggestions(matches) : "";
  const expanded = (entry) => !collapsed && includesCurrent(entry) && scores.has(current);
  const variantCount = n => n ? `<small class="variant-count">${n} biến thể</small>` : "";
  const drawer = () => '<div id="detail">' + detail() + '</div>';
  if (sort === "tier") {
    const groups = new Map();
    for (const entry of arr) {
      const { tier } = entry.shown;
      if (!groups.has(tier)) groups.set(tier, []);
      groups.get(tier).push(entry);
    }
    return picks + Array.from(groups, ([tier, comps]) => {
      const tone = "tier-" + (tier === "–" ? "other" : tier);
      const caption = tier === "–" ? "Chưa xếp hạng" : "Hạng " + tier;
      const tiles = comps.map(entry => {
        const { main, variants, shown: c } = entry;
        const { carry } = compCore(db, c);
        const info = [c.n, rankSource(c), styleName(c.style), `Top 4 ${c.top}%`, requirementLabel(c),
          variants.length ? variants.length + " biến thể" : ""].filter(Boolean).join(" · ");
        return `<button class="listrow token ${expanded(entry) ? "selected" : ""}" data-a="select:${c.id}"
            data-comp="${main.id}" aria-expanded="${expanded(entry)}" aria-label="${h(info)}">
            <span class="duo">${portrait(carry)}<span class="requirements">${requirementIcons(c)}</span></span>
            ${[main, ...variants].some(v => S.fav.includes(v.id)) ? '<span class="pickStar" title="Có bài yêu thích">★</span>' : ""}
            ${variantCount(variants.length)}
          </button>`;
      }).join("");
      return `<section class="tierband ${tone}" aria-label="${caption}">
        <header class="tier-heading"><span class="tier-letter" aria-hidden="true">${h(tier)}</span>
          <small>${tier === "–" ? "Chưa xếp hạng" : comps.length + " nhóm"}</small></header>
        <div class="roster">${tiles}</div></section>` + (comps.some(expanded) ? drawer() : "");
    }).join("");
  }
  return picks + arr.map(entry => {
    const { variants, shown: c } = entry;
    return `<article tabindex="0" role="button" data-a="select:${c.id}" class="card listrow statrow ${expanded(entry) ? 'selected' : ''}">
      ${rank(c.tier)}
      <div class="statname"><h3>${h(c.n)}</h3>${tags(styleName(c.style))}${requirementIcons(c)}${variantCount(variants.length)}</div>
      ${team(c.ids)}${metrics(c)}${favorite(c)}</article>` + (expanded(entry) ? drawer() : "");
  }).join("");
}
// Place the tooltip in viewport coordinates so the scrolling tier list cannot clip it.
const preview = document.createElement("aside");
preview.id = "quickview";
preview.setAttribute("aria-hidden", "true");
let pendingPreview;
function dismissPreview() {
  clearTimeout(pendingPreview);
  preview.remove();
}
function previewComp(event) {
  const token = event.target.closest(".token");
  if (!token || token.contains(event.relatedTarget)) return;
  dismissPreview();
  pendingPreview = setTimeout(() => {
    if (!token.isConnected || !(token.matches(":hover") || token.matches(":focus-visible"))) return;
    const id = token.dataset.a.slice("select:".length);
    const c = C.find(entry => entry.id === id);
    if (!c) return;
    preview.innerHTML = `<div class="flex">${rank(c.tier)}<h3 class="grow">${h(c.n)}</h3>${tags(styleName(c.style))}</div>
      ${requirementLabel(c) ? `<small class="preview-condition">${requirementIcons(c)}${h(requirementLabel(c))}</small>` : ""}
      ${team(c.ids)}${metrics(c)}
      <small class="rank-source">${h(rankSource(c))} · ${new Date(db.meta.date).toLocaleDateString("vi-VN")}</small>`;
    document.body.append(preview);
    const r = token.getBoundingClientRect();
    preview.style.left = Math.max(10,Math.min(innerWidth - preview.offsetWidth - 14,r.left + (r.width - preview.offsetWidth)/2)) + "px";
    preview.style.top = (r.bottom + preview.offsetHeight + 16 <= innerHeight ? r.bottom + 8 : r.top - preview.offsetHeight - 8) + "px";
  }, 180);
}
document.addEventListener("pointerover", previewComp);
document.addEventListener("focusin", previewComp);
document.addEventListener("pointerout", (e) => {
  const token = e.target.closest(".token");
  if (token && !token.contains(e.relatedTarget)) dismissPreview();
});
document.addEventListener("focusout", dismissPreview);
document.addEventListener("pointerdown", dismissPreview);
document.addEventListener("keydown", dismissPreview);
$("#page").addEventListener("scroll", dismissPreview);
window.addEventListener("resize", dismissPreview);
function favorite(c) {
  return btn("fav:" + c.id, "", "star", "quiet star " + (S.fav.includes(c.id) ? "saved" : ""), "Yêu thích");
}
function metrics(c) {
  return `<div class="metrics"><span>Hạng TB <b>${c.avg.toFixed(2)}</b></span><span>Top 4 <b>${c.top}%</b></span>
    <span>Top 1 <b>${c.win}%</b></span><span>Số mẫu <b>${count(c.count)}</b></span></div>`;
}
function modes() {
  const rows = sort !== "tier";
  return btn("layout:rows", "", "rows", rows ? "active" : "", "Danh sách số liệu") +
    btn("layout:grid", "", "home", !rows ? "active" : "", "Bảng xếp hạng");
}

function home() {
  return (
    '<div class="academy"><div class="filters">' +
    compSearch() +
    sel(
      "style",
      [["", "Lối chơi"], ...[...new Set(C.map((c) => c.style))].map((v) => [v, styleName(v)])],
      filter,
    ) +
    sel(
      "sort",
      [
        ["default", "Mặc định"],
        ["tier", "Xếp hạng"],
        ["avg", "Hạng TB"],
        ["top", "Top 4"],
        ["win", "Top 1"],
        ["count", "Số mẫu"],
      ],
      sort,
    ) +
    '<div id="modes">' + modes() + '</div></div><div id="results">' + list() + '</div></div>'
  );
}
function saved() {
  return (
    '<div class="row between"><h3>Bản dựng cá nhân</h3>' +
    btn("import", "Nhập JSON") +
    '</div><div class="gap"></div><div class="grid">' +
    S.teams
      .map(
        (t, i) =>
          '<div class="card col"><b>' +
          h(t.name) +
          "</b><small>" +
          t.cells.filter(Boolean).length +
          ' tướng</small><div class="row">' +
          btn("load:" + i, "Mở") +
          btn("delete:" + i, "Xóa", "", "quiet small") +
          "</div></div>",
      )
      .join("") +
    "</div>" +
    (S.teams.length ? "" : empty("Lưu một bản dựng trong Xây đội hình để xem tại đây.")) +
    '<div class="gap"></div><h3>Đội hình yêu thích</h3><div class="gap"></div>' +
    home()
  );
}
const instrumentPic = id => `<img src="img/beach-${id}.webp" draggable="false" alt="">`;
function objectLegend(objects, edit) {
  const instruments = objects.filter(o => o.type === "instrument").sort((a, b) => a.group - b.group);
  const labels = [...new Set(objects.map(o => o.type))].filter(t => t !== "instrument").map(type => {
    const { icon, label } = boardObjects[type];
    return `<span>${pic(icon)}${h(label)}</span>`;
  });
  if (!edit) labels.push(...instruments.map(o => `<span>${instrumentPic(o.icon)}${o.label}</span>`));
  const legend = labels.length ? `<div class="board-object-legend"><small>Vị trí gợi ý</small>${labels.join("")}</div>` : "";
  if (!edit || !instruments.length) return legend;
  return `<div class="instrument-panel"><div class="instrument-groups">
    ${instruments.map(({group, icon}) => `<div class="instrument-options" role="group" aria-label="Beach Pop mốc ${3 + group * 2}">
      <b>Mốc ${3 + group * 2}</b>
      ${beachInstruments[group].map(([id, name]) =>
        `<button type="button" data-a="instrument:${id}" aria-pressed="${id === icon}" title="${name}">${instrumentPic(id)}${name}</button>`).join("")}
    </div>`).join("")}
    </div>${instruments.some(o => draft.instruments[o.group].index !== null) ? btn("autoInstruments", "Đặt lại vị trí", "", "quiet small") : ""}
  </div>` + legend;
}
function board(cells, edit = false, carry) {
  const objects = suggestedObjects(db, cells, carry, edit ? draft.instruments : undefined);
  const byIndex = new Map(objects.map(object => [object.index, object]));
  const instrumentTargets = new Set(objects.filter(object => object.type === "instrument").flatMap(object => object.targets));
  const row = (r) =>
    cells
      .slice(r * 7, r * 7 + 7)
      .map((s, j) => {
        const i = r * 7 + j;
        const object = byIndex.get(i);
        const config = object && boardObjects[object.type];
        const instrument = object?.type === "instrument";
        const graphic = instrument ? instrumentPic(object.icon) : config && pic(config.icon);
        const targetNames = object?.targets.map(index => U[cells[index].u].n).join(", ");
        const markerTitle = instrument && edit ? object.label + " · Kéo hoặc chọn rồi bấm ô đích"
          : config && `${object.label ?? config.label} · ${targetNames || "Vị trí gợi ý"}`;
        const marker = object ? (edit || s
          ? `<span class="board-object">${graphic}</span>`
          : `<button type="button" class="board-object" data-a="traitInfo:${config.trait}" data-count="${object.count}"
              title="${h(markerTitle)}" aria-label="${h(markerTitle)}">${graphic}</button>`) : "";
        return (
          "<" +
          (edit ? "button" : "div") +
          ' class="hex ' +
          (s ? "has " : "") +
          (object ? `object-hex object-${object.type} ` : "") +
          (instrumentTargets.has(i) ? "instrument-target " : "") +
          (edit ? "hand " : "") +
          (edit && i == slot ? "chosen" : "") +
          '" ' +
          (edit ? `data-slot="${i}" data-a="slot:${i}" draggable="${!!s || instrument}"` : "") +
          (instrument ? ` data-instrument="${object.group}"` : "") +
          ' style="--cost:' +
          (s ? cost[U[s.u].cost] : "") +
          '" title="' +
          h([s ? [U[s.u].n, ...s.items.map(k => I[k].n)].join(" · ") : `Ô ${i + 1}`, markerTitle].filter(Boolean).join(" · ")) +
          '">' +
          (s
            ? pic(s.u, "face") +
              (s.stars >= 3 ? '<span class="stars">' + "★".repeat(s.stars) + "</span>" : "") +
              '<span class="gears">' +
              s.items.map(item).join("") +
              "</span>"
            : "") +
          marker + (instrumentTargets.has(i) ? '<span class="instrument-dot" aria-hidden="true"></span>' : "") +
          "</" +
          (edit ? "button" : "div") +
          ">"
        );
      })
      .join("");
  return (
    '<div class="board">' +
    [0, 1, 2, 3].map((i) => '<div class="hexrow">' + row(i) + "</div>").join("") +
    "</div>" + objectLegend(objects, edit)
  );
}
function traits(cells, all = false) {
  const effects = activeTraits(db, cells).filter(({ id, on }) => on || all || T[id].rewards);
  return `<div class="trait-strip" aria-label="Tộc hệ">${effects.map(({ id, n, on, reward }) => {
    const t = T[id];
    const progress = n + (t.count === "stars" ? "★" : "");
    const label = t.n + " · " + progress + " · Mốc " + t.steps.join(" / ");
    return `<button type="button" class="trait ${on ? "active" : ""}" data-a="traitInfo:${id}" data-count="${n}"
        title="${h(label)}">${pic(id)}<b>${progress}</b> ${h(t.n)}${reward && !Object.values(boardObjects).some(object => object.trait === id) ? `<small>${h(reward)}</small>` : ""}</button>`;
  }).join("")}</div>`;
}
function traitInfo(id, count) {
  const t = T[id];
  const milestone = t.steps.findLast(step => step <= count);
  const unit = t.count === "stars" ? " sao" : t.count === "collection" ? " nhạc cụ" : "";
  show(`<div class="col trait-info">
    <h2>${pic(id)} ${h(t.n)}</h2>
    ${t.desc ? `<p>${h(t.desc)}</p>` : ""}
    ${t.count === "match" ? "<small>Thành viên Collab thay đổi theo từng trận.</small>" : ""}
    ${t.steps.length ? `<ol>${t.steps.map(step => `<li${step === milestone ? ' aria-current="step"' : ""}>
      <b>${step}${unit}</b><div>${t.rewards?.[step] ? `<strong>${h(t.rewards[step])}</strong>` : ""}
      ${(t.effects?.[step] ?? []).map(line => `<p>${h(line)}</p>`).join("")}</div></li>`).join("")}</ol>` : ""}
    ${id === "DA_Malzahar19_UniqueTrait" ? btn("traitInfo:DA_MysticInstrument19", pic("DA_MysticInstrument19") + " Bộ sưu tập nhạc cụ", "", "trait") : ""}
  </div>`);
}
function augrow(i, c = cur()) {
  let a = A[i];
  return (
    '<button class="auglink" data-a="auginfo:' +
    i +
    '">' +
    augimg(i) +
    '<span class="grow">' +
    h(a.n) +
    "<small>" +
    h(c.links[i] || "Chưa có liên kết") +
    " · " +
    (a.rounds.join(" / ") || "Chưa rõ vòng") +
    "</small></span>" +
    "</button>"
  );
}
function recommendedAugments(c, ids) {
  if (!ids.length) return "";
  return `<div class="recommended-augs"><h4>Nâng cấp đề xuất</h4><div class="aug-shortlist">
    ${ids.slice(0, 6).map(id => {
      const a = A[id];
      const label = `${a.n} · Hạng ${a.tier} · ${c.links[id]}`;
      return `<button type="button" data-a="auginfo:${id}" title="${h(label)}" aria-label="${h(label)}">
        ${augimg(id)}${rank(a.tier)}<span>${h(a.n)}</span>
      </button>`;
    }).join("")}
    </div>${btn("tab:1", "Xem tất cả ›", "", "aug-all")}</div>`;
}
function variantChoices(entry, selected) {
  if (!entry?.variants.length) return "";
  const { main, carry, variants } = entry;
  const mainRoster = new Set(main.ids.map(id => U[id].n));
  return `<div class="comp-variants" role="group" aria-label="Biến thể ${h(U[carry].n)}">
    <span class="comp-variant-caption">Biến thể</span>
    ${[main, ...variants].map(c => {
      const isMain = c === main;
      const added = c.ids.filter(id => !mainRoster.has(U[id].n));
      const icon = isMain ? carry : compCore(db, c).companion ?? added[0] ?? carry;
      const names = added.map(id => U[id].n).join(", ");
      const description = [c.n, isMain ? "Bài chính" : "", "Hạng " + c.tier,
        names ? "Thêm " + names : "", requirementLabel(c)].filter(Boolean).join(" · ");
      return `<button type="button" data-a="compVariant:${c.id}" class="comp-variant tier-${c.tier === "–" ? "other" : h(c.tier)}"
          aria-pressed="${c === selected}" aria-label="${h(description)}" title="${h(description)}">
        ${rank(c.tier)}${portrait(icon, 22)}<span>${h(c.n)}</span>${requirementIcons(c)}
      </button>`;
    }).join("")}
  </div>`;
}

function detail() {
  const c = cur(),
    pick = chosen(db, c, variation),
    { cells, temporary } = lineup(db, c, pick),
    plans = progression(db, c),
    fullLevel = teamLevel(c.ids);
  const equipped = Object.fromEntries(cells.filter((s) => s?.items.length).map((s) => [s.u, s.items]));
  const { carry } = compCore(db, c);
  const flex = { db, c, pick, equipped, btn, item, portrait };
  const augments = suggestedAugments(db, c);
  const compGroup = view === "star" ? viewGroups().find(g => g.main === c || g.variants.includes(c)) : groupByComp.get(c.id);
  const routes = roadmap(db,c);
  const target = variation === -1 ? Number(c.style.slice(-1)) || fullLevel : pick.lv;
  const tip = routes.find(step => step.lv >= target) || routes.at(-1);
  const body = [
    '<div class="layoutBoard module"><div class="row between"><div class="board-caption"><b>Đội hình cấp ' +
      pick.lv +
      '</b><small class="origin">' +
      h(pick.source) +
      (pick.count ? " · " + count(pick.count) + " mẫu" : "") +
      (pick.idx < -1 ? " · Suy ra từ giá tướng và tộc hệ" : "") +
      "</small></div>" +
      sel(
        "variant",
        [
          [-1, "Cấp " + fullLevel + " · Đội hình chuẩn"],
          ...plans.filter((l) => l.idx < -1).map((l) => [l.idx, "Cấp " + l.lv + " · AmeeTFT"]),
          ...c.variants.map((v, i) => [
            i,
            "Cấp " + v.lv + (v.early ? " · Đầu trận" : " · Cuối trận") + " · " + count(v.count) + " mẫu · TB " + v.avg.toFixed(2),
          ]),
        ],
        variation,
      ) +
      "</div>" +
      '<div class="levelrow" role="group" aria-label="Đội hình theo cấp"><span class="level-caption">Cấp</span>' +
      plans.map(l => {
        const full = l.lv === fullLevel;
        const active = l.lv === pick.lv;
        const label = `Cấp ${l.lv} · ${full ? "Tròn form" : l.source}`;
        return `<button type="button" data-a="level:${full ? -1 : l.idx}" aria-pressed="${active}"
            class="${full ? "full-level" : ""}" title="${h(label)}" aria-label="${h(label)}">
          <span class="level-number">${l.lv}</span>${full ? "<small>Tròn form</small>" : ""}
        </button>`;
      }).join("") +
      "</div>" +
      '<div class="board-layout"><div class="board-position">' +
      opening(c, plans) +
      board(cells, false, carry) +
      (temporary.length
        ? "<small>Giữ đồ tạm · " + temporary.map(u=>h(U[u].n)).join(", ") + "</small>"
        : "") +
      "</div><aside class=\"guide-board-side\">" +
      boardFlexView(flex) + "</aside></div>" + stageNotes(routes) + "</div>",
    '<div class="guide-aug-list">' +
      augments
        .map((i) => augrow(i))
        .join("") + "</div>",
    '<div class="routes playmode">' +
      btn("trial:0", "Đấu thường", "", !trialPreview ? "active" : "") +
      btn("trial:1", "Gà Máy", "", trialPreview ? "active" : "") +
      "</div>" +
      (trialPreview
        ? "<small>Thử Thách Của Gà Máy · Hướng dẫn PvE theo giai đoạn.</small>" +
          overlaySteps(db, c, trialSteps).map(([t, , lv, title, , hints]) =>
            `<article class="steps"><small>${h(t)} · Cấp ${lv}</small><h4>${h(title)}</h4>${hints.map(([label, text, key]) =>
              `<div class="trial-hint">${U[key] ? portrait(key, 34) : item(key)}<p><b>${h(label)}</b> ${h(text)}</p></div>`).join("")}</article>`).join("") +
          "<small>Hạng và chỉ số trên trang thuộc chế độ đối kháng.</small>"
        : timeline(c)),
  ][tab];
  return `<div class="guideview tier-${c.tier === "–" ? "other" : h(c.tier)}">
    <aside class="leftguide">
    <section class="spotlight">
      <span class="watermark" aria-hidden="true">${h(c.tier)}</span>
      ${portrait(carry, 132)}
      <div class="guide-intro">
        <div class="guide-identity"><div>
          <h2>${h(c.n)}</h2>
          <small class="rank-source">${h(rankSource(c))} · ${count(c.count)} mẫu</small>
          <div class="guide-meta">${rank(c.tier)}<b class="strategy">${h(styleName(c.style))}</b>
            ${requirements.get(c).length ? requirements.get(c).map(r =>
              btn(r.action+":"+r.id, (r.icon ? pic(r.id) : "")+h("Cần " + r.label), "", "hero-requirement", r.label)).join("") :
              c.situational ? '<small class="situational">Bài tình huống</small>' : ""}</div>
        </div></div>
        ${traits(cells)}
      </div>
    </section>
    ${tab === 1 ? "" : recommendedAugments(c, augments)}
    ${tab === 0 ? `<section class="guide-tip"><h4>${h(tip.title)}</h4><p>${h(tip.text)}</p></section>` : ""}
    ${metrics(c)}
    </aside>
    <div class="guidebody">
      <div class="guidebar">${tabs("tab", ["Sơ đồ", "Nâng cấp", "Lộ trình"], tab)}
        ${variantChoices(compGroup, c)}
      <div class="actions guide-tools">
        ${eligible(c)?btn("practiceGuide", "", "coach", "icon-button", "Luyện khung giữ máu"):""}
        ${btn("build", "", "board", "icon-button", "Chỉnh đội hình")}
        ${btn("code", "", "copy", "icon-button", "Mã đội")}
        ${favorite(c)}
        ${btn("pin", "Ghim bài", "pin", "primary")}
        ${btn("fold", "", "close", "fold", "Thu giáo án")}
      </div>
      </div>
      <div class="sheet ${tab === 0 ? 'positioning' : ''}">${body}</div>
      <small class="credit">MetaTFT · ${count(c.count)} mẫu · ${pick.idx === -1 && c.ids.every(id => c.board?.[id] != null) ? "Sơ đồ MetaTFT" : "Vị trí gợi ý"}${c.pick ? " · Tần suất " + c.pick : ""} · Lõi và chỉ dẫn do AmeeTFT gợi ý</small>
    </div></div>`;
}

function augments() {
  return (
    '<div class="filters">' +
    search("Tìm nâng cấp…", q) +
    sel("stage", opts(["2-1", "3-2", "4-2"], "Mọi vòng"), stage) +
    sel(
      "rarity",
      [
        ["", "Độ hiếm"],
        ["Silver", "Bạc"],
        ["Gold", "Vàng"],
        ["Prismatic", "Kim Cương"],
      ],
      rarity,
    ) +
    sel("tier", opts(["S", "A", "B", "C", "D"], "Mọi hạng"), filter) +
    '</div><div class="flex between"><small>Hạng chung · MetaTFT &nbsp; / &nbsp; Vòng lọc thời điểm có thể xuất hiện</small>' +
    btn("coach", "So sánh 3 lõi", "coach", "small") +
    '</div><div class="gap"></div><div id="results">' +
    auglist() +
    "</div>"
  );
}
const viRare = { Gold: "Vàng", Silver: "Bạc", Prismatic: "Kim Cương" };
function auglist() {
  const ids = Object.keys(A).filter(
    (k) =>
      (!stage || A[k].rounds.includes(stage)) &&
      (!rarity || A[k].rarity === rarity) &&
      (!filter || A[k].tier === filter) &&
      matchesWords(normalize(A[k].n + " " + A[k].en), normalize(q)),
  );
  return tierSections(ids, A, "rankgrid", (i) => {
        let a = A[i];
        return (
          '<button data-a="auginfo:' +
          i +
          '" class="tile" title="' +
          h(a.desc) +
          '">' +
          augimg(i) +
          "<h4>" +
          h(a.n) +
          "</h4><small>" +
          h(viRare[a.rarity] || a.rarity) +
          " · " +
          (a.rounds.join(" / ") || "–") +
          "</small></button>"
        );
      });
}
function auginfo(i) {
  const a = A[i],
    matches = augmentFits(db).byAug[i].slice(0,8);
  selectedAug = i;
  show(
    '<div class="col"><div class="flex">' +
      augimg(i) +
      '<div class="grow"><h2>' +
      h(a.n) +
      "</h2><small>" +
      h(a.en) +
      " · " +
      (viRare[a.rarity] || "") +
      " · " +
      a.rounds.join(" / ") +
      "</small></div>" +
      rank(a.tier) +
      "</div><p>" +
      h(a.desc) +
      "</p>" + (view === "aug" ? "<small>Hạng chung từ MetaTFT · Mùa 19</small>" : "") +
      btn("compare:" + i, "Đưa vào phần so sánh", "coach") +
      "<h3>Đội hình liên quan · " +
      matches.length +
      "</h3><small>AmeeTFT gợi ý theo hiệu ứng lõi, trang bị và cách xây dựng đội hình.</small>" +
      matches
        .map(({c, carry, reason}) =>
          btn(
            "select:" + c.id,
            portrait(carry, 36) +
              '<span class="grow">' +
              h(c.n) +
              "</span><small>" +
              h(reason) +
              "</small>",
            "",
            "auglink",
          ),
        )
        .join("") +
      (matches.length ? "" : empty("Chưa có liên kết được xác minh.")) +
      "</div>",
  );
}
function equipment() {
  const groups = [...new Set(Object.values(I).map(x => x.group))].sort((a,b)=>a.localeCompare(b,"vi"));
  return '<div class="filters">' +
    search("Tìm trang bị hoặc mảnh ghép…",q) +
    sel("itemGroup",opts(groups,"Mọi loại"),group) +
    sel("itemTier",opts(tierColors,"Mọi hạng"),filter) +
    '</div><div class="rating-note"><small>AmeeTFT xếp hạng theo vị trí trung bình trong từng loại trang bị. Chọn món để xem công thức và cỡ mẫu.</small></div>' +
    '<div id="results">' + equipmentList() + '</div>';
}
function equipmentList() {
  const ids = Object.keys(I).filter(id => {
    const x = I[id];
    return (!group || x.group === group) && (!filter || x.tier === filter) &&
      matchesWords(normalize([x.n,...x.recipe.map(k=>I[k]?.n)].join(" ")), normalize(q));
  }).sort((a,b)=>I[a].group.localeCompare(I[b].group,"vi") || I[a].n.localeCompare(I[b].n,"vi"));
  return tierSections(ids,I,"rankgrid", id => {
    const x = I[id];
    const recipe = x.recipe.filter(k=>I[k]).map(k=>pic(k)).join("<span>+</span>");
    return btn("item:"+id,`${item(id)}<div><h4>${h(x.n)}</h4>
      <small>${h(x.group)}</small></div>${recipe ? '<div class="ingredients">'+recipe+'</div>' : ""}`,
      "","tile equipment-card", x.n+" · "+ratingInfo(x));
  });
}
function library() {
  const costs = [...new Set(Object.values(U).map(u=>u.cost))].sort((a,b)=>a-b);
  return '<div class="filters">' + search("Tìm tướng hoặc tộc hệ…", q) +
    sel("costFilter",[["","Mọi mức giá"],...costs.map(v=>[v,v+" vàng"])],filter) +
    '</div><div id="results">' + catalog(false) + '</div>';
}
function catalog(build) {
  const units = !build || book === "units";
  const data = units ? U : I;
  const ids = Object.keys(data).filter(i =>
    (build || !filter || String(U[i].cost) === filter) &&
    matchesWords(normalize([data[i].n, data[i].en, ...(units ? U[i].traits.map(t => T[t].n) : [])].join(" ")), normalize(q))
  ).sort((a,b) => (units ? U[a].cost - U[b].cost : 0) || data[a].n.localeCompare(data[b].n,"vi"));
  if (!ids.length) return empty("Không có kết quả.");
  const draw = i => btn((units ? (build ? "add:" : "unit:") : "equip:") + i,
    (units ? portrait(i, 44) : item(i)) + "<span>" + h(data[i].n) + "</span>" +
    (units && build ? "<small>" + U[i].cost + " vàng</small>" : ""), "", "tile",
    units ? U[i].traits.map(t=>T[t].n).join(", ") : data[i].desc);
  if (build) return '<div class="grid compact">' + ids.map(draw).join("") + '</div>';
  return [...new Set(ids.map(i=>U[i].cost))].map(v =>
    `<section class="tier-section"><header><b style="color:${cost[v]}">${v} vàng</b></header>
    <div class="grid compact">${ids.filter(i=>U[i].cost===v).map(draw).join("")}</div></section>`
  ).join("");
}
function results() {
  return view === "items" ? equipmentList() : view === "aug" ? auglist() :
    ["book","board"].includes(view) ? catalog(view === "board") : list();
}

function unit(i) {
  const u = U[i];
  show(
    '<div class="col"><div class="hero" style="--splash:url(img/' +
      i +
      '_wide.png)"><h2>' +
      h(u.n) +
      '</h2></div><div class="row">' +
      tags(u.cost + " vàng") +
      tags("Tầm đánh " + u.rng) +
      u.traits.map(t => btn("traitInfo:" + t, pic(t) + h(T[t].n), "", "trait")).join("") +
      "</div>" +
      (u.unlock ? "<p>Mở khóa · " + h(u.unlock) + "</p>" : "") +
      "<h3>Đội hình có tướng này</h3>" +
      C.filter((c) => c.ids.includes(i))
        .map((c) => btn("select:" + c.id, h(c.n) + " · " + styleName(c.style)))
        .join("") +
      "</div>",
  );
}
function itemInfo(i) {
  const x = I[i];
  show(
    '<div class="col"><div class="row">' +
      item(i) +
      "<h2>" +
      h(x.n) +
      "</h2>" + (view === "items" ? tags(ratingInfo(x)) : "") + "</div><p>" +
      h(x.desc) +
      '</p><div class="row">' +
      x.recipe
        .filter((k) => I[k])
        .map((k) => btn("item:" + k, item(k) + h(I[k].n)))
        .join("") +
      '</div><div class="row">' +
      Object.keys(I)
        .filter((k) => I[k].recipe.includes(i))
        .map((k) => btn("item:" + k, item(k) + h(I[k].n)))
        .join("") +
      "</div></div>",
  );
}

function builder() {
  const s = draft.cells[slot];
  return (
    '<div class="split workbench"><div class="col card build-stage"><div class="flex build-heading"><input id="teamName" aria-label="Tên bản dựng" maxlength="80" class="grow" value="' +
    h(draft.name) +
    '">' +
    btn("saveTeam", "Lưu bài", "star", "primary") +
    "</div>" +
    board(draft.cells, true, draft.base && groupByComp.has(draft.base) ? compCore(db, C.find(c => c.id === draft.base)).carry : undefined) +
    '<div class="actions">' +
    btn("new", "Tạo mới", "plus", "small") +
    btn("undo", "Hoàn tác", "", "small") +
    btn("code", "Mã Đội", "copy", "small") +
    btn("export", "Xuất JSON", "", "small") +
    btn("import", "Nhập JSON", "", "small") +
    "</div>" +
    traits(draft.cells, true) +
    "<small>" +
    draft.cells.filter(Boolean).length +
    " tướng</small>" +
    (s
      ? '<div class="sub col"><div class="flex">' +
        portrait(s.u) +
        '<b class="grow">' +
        h(U[s.u].n) +
        "</b>" +
        sel(
          "stars",
          [1, 2, 3, 4].map((n) => [n, n + " sao"]),
          s.stars,
        ) +
        btn("remove", "Gỡ tướng", "", "danger small") +
        '</div><div class="row">' +
        s.items.map((id, i) => btn("unequip:" + i, item(id) + h(I[id].n) + " ×", "", "small")).join("") +
        btn("book:items", "Gắn đồ", "plus", "small") +
        "</div></div>"
      : "<small>Chọn tướng từ danh sách, kéo thả để đổi vị trí hoặc bấm vào hai ô. Chọn ô đang có tướng để gắn đồ.</small>") +
    '<textarea id="notes" maxlength="1600" placeholder="Ghi chú và lời nhắc cá nhân…">' +
    h(draft.notes) +
    '</textarea></div><div class="card sticky build-library"><div class="filters">' +
    search("Tìm nhanh…", q) +
    btn("book:units", "Tướng", "", book == "units" ? "on" : "") +
    btn("book:items", "Đồ", "", book == "items" ? "on" : "") +
    '</div><div id="results">' +
    catalog(true) +
    "</div></div></div>"
  );
}
function checkpoint() {
  undo.push(structuredClone(draft));
  if (undo.length > 30) undo.shift();
}
function change(fn) {
  checkpoint();
  fn();
  draft.instruments = instrumentSettings(draft.instruments, draft.cells);
  draft.code = "";
  persist();
  const old = $(".sticky")?.scrollTop;
  render();
  if (old && $(".sticky")) $(".sticky").scrollTop = old;
}
const instrumentAt = index => $(`.build-stage [data-slot="${index}"][data-instrument]`)?.dataset.instrument;
function move(a, b) {
  if (a === b) return;
  const from = instrumentAt(a), to = instrumentAt(b);
  change(() => {
    if (from !== undefined || to !== undefined) {
      for (const { dataset } of document.querySelectorAll(".build-stage [data-instrument]")) {
        draft.instruments[dataset.instrument].index = Number(dataset.slot);
      }
    }
    if (from !== undefined) draft.instruments[from].index = b;
    if (to !== undefined) draft.instruments[to].index = a;
    [draft.cells[a], draft.cells[b]] = [draft.cells[b], draft.cells[a]];
    slot = from === undefined ? b : -1;
  });
}
function useTeam(t) {
  checkpoint();
  draft = validate(db, t);
  persist();
  book = "units";
  go("board");
}
function exportTeam() {
  const blob = new Blob([JSON.stringify(draft, null, 2)], { type: "application/json" });
  const link = document.createElement("a");
  link.href = URL.createObjectURL(blob);
  link.download = draft.name.replace(/[^\p{L}\p{N} _-]/gu, "") + ".json";
  link.click();
  setTimeout(() => URL.revokeObjectURL(link.href), 3000);
}
function importTeam() {
  let el = document.createElement("input");
  el.type = "file";
  el.accept = ".json";
  el.onchange = async () => {
    try {
      const file = el.files[0];
      if (!file) return;
      if (file.size > 60000) throw Error("Tệp quá lớn");
      useTeam(JSON.parse(await file.text()));
    } catch (e) {
      toast(e.message);
    }
  };
  el.click();
}
let updates;
function updatePanel() {
  if (!bridge || !updates) return "";
  const u = updates;
  const row = (key, name, status, checked) => `
    <div class="update-row">
      <label class="row between"><b>${name}</b>
        <input type="checkbox" role="switch" aria-label="Tự cập nhật ${name}" data-update="${key}" ${u[key] ? "checked" : ""}>
      </label>
      <span>${h(status)}</span>
      <small>${checked ? "Lần kiểm tra gần nhất · " + new Date(checked).toLocaleString("vi-VN") : "Chưa có lần kiểm tra thành công"}</small>
    </div>`;
  return `<section class="card col" id="update-panel">
    <h2>Tự động cập nhật</h2>
    <small>Kiểm tra khi mở ứng dụng và mỗi 3 giờ.</small>
    ${row("autoCatalog", "Giáo án MetaTFT", u.catalogStatus, u.catalogChecked)}
    ${row("autoRelease", "AmeeTFT " + h(u.version), u.releaseStatus, u.releaseChecked)}
    <small>${!u.installed ? "Bản chạy trực tiếp. Bạn có thể cài bản mới vào Windows khi tải xong." :
      u.autoRelease ? "Bản mới sẽ được cài khi bạn đóng ứng dụng ngoài trận." : "Bạn có thể kiểm tra và cài bản mới thủ công."}</small>
    <div class="row">
      <button class="primary" data-a="sync" ${u.checking ? "disabled" : ""}>${u.checking ? "Đang kiểm tra…" : "Đồng bộ ngay"}</button>
      ${u.pending && !u.checking ? btn("installUpdate", "Đóng và cài " + h(u.pending)) : ""}
    </div>
  </section>`;
}
document.addEventListener("change", e => {
  const key = e.target.dataset.update;
  if (key) send("autoUpdate", { key, enabled: e.target.checked });
});
function settings() {
  let m = db.meta;
  return (
    '<div class="half"><div class="card col"><h2>Overlay</h2><p>Trước khi ghim, các thẻ gợi ý được giữ lại và chấm lại theo sân, hàng chờ và shop. Rê vào thẻ để xem mức khớp. Dùng Quân để sửa sao hoặc báo đã bán. Đội hình đã ghim tự hiện ở góc trên trái khi vào trận. Bấm Thư viện trên bảng đã ghim để xem, đổi bài hoặc bỏ ghim. Nên chơi ở chế độ cửa sổ không viền.</p><p>Windows OCR đọc vùng cấp ở góc dưới trái khi bảng ghim đang hiện. Nếu chưa khớp, trỏ vào số cấp của bạn trong game và nhấn Alt + L. Đặt lại vị trí để bỏ điểm đã căn.</p><p>Bấm Đồ để xem kho và trang bị trên từng tướng. Dấu ? là tên dự đoán từ lượt mua, shop hoặc ngoại hình. Trỏ vào thanh máu xanh và nhấn Alt + D để gán hoặc sửa tên. Chuột phải vào tướng trên sơ đồ gợi ý để chỉnh sao hoặc báo đã bán.</p><p>Thử Thách Của Gà Máy được nhận diện tự động. Chọn Lộ trình → Gà Máy để xem trước gợi ý PvE.</p>' +
    [
      ["Q", "Ẩn / hiện bảng ghim"],
      ["M", "Thu gọn / mở rộng"],
      ["← / →", "Xem cấp khác"],
      ["T", "Bật / tắt tự đổi đội hình theo cấp"],
      ["L", "Căn OCR tại số cấp dưới con trỏ"],
      ["D", "Gán tướng cho thanh máu xanh dưới con trỏ"],
      ["W", "Khóa chuột / kéo bảng"],
      ["E", "Chuyển mốc lộ trình"],
      ["R", "Thu / mở gợi ý bằng bóng đèn"],
      ["G", "Xem gợi ý đi chợ trong trận thường"],
      ["A", "Hiện / đóng ba nhãn lõi"],
      ["C", "Căn vị trí khi đang mở nhãn"],
      ["1 · 2 · 3", "Tra cứu ô trái / giữa / phải"],
    ]
      .map(([k, t]) => '<div class="row between"><span>' + t + "</span>" + tags("Alt + " + k) + "</div>")
      .join("") +
    '<hr><div class="flex between">Độ trong suốt bổ sung của nền ' +
    sel(
      "opacity",
      [
        [1, "0%"],
        [0.9, "10%"],
        [0.8, "20%"],
        [0.7, "30%"],
      ],
      S.opacity,
    ) +
    '</div><div class="row">' +
    btn("reset", "Đặt lại vị trí") +
    '</div><small>Dùng Alt + 1 / 2 / 3 để chọn vòng và tra cứu lõi. Khi đổi lõi, mở lại đúng ô để thay nhãn. Tắt nhãn bằng Alt + A sau khi chọn xong.</small><div class="row">' +
    btn("hide", "Ẩn bảng ghim và nhãn") +
    btn("speak", "Thử giọng đọc") +
    '</div><small id="keys">' +
    h(S.keyStatus || "Phím tắt hoạt động khi ứng dụng Windows đang mở.") +
    '</small></div><div class="col"><div id="updates">' + updatePanel() + '</div><section class="card col"><h2>Lối tắt ứng dụng</h2>' +
    '<div class="row between"><span>Tìm hoặc mở thao tác</span><kbd>Ctrl K</kbd></div>' +
    '<div class="row between"><span>Tìm trong màn đang xem</span><kbd>Ctrl F</kbd></div>' +
    '<div class="row between"><span>Chuyển màn theo thứ tự bảng lệnh</span><kbd>Ctrl 1–8</kbd></div>' +
    '</section><div class="card col"><h2>Dữ liệu mùa 19</h2><div class="row">' +
    tags("TFT " + m.patch) +
    tags("Data Dragon " + m.version) +
    "</div><p>" +
    new Date(m.date).toLocaleString("vi-VN") +
    " · Bạch Kim trở lên · Xếp hạng</p><p>" +
    C.length +
    "/" +
    m.total +
    " bài · " + compGroups.length + " nhóm · " +
    m.publicRows +
    " bài có hạng · " +
    m.details +
    " bài có chi tiết · " +
    m.variants +
    " sơ đồ theo cấp</p><p>" +
    Object.keys(U).length +
    " tướng · " +
    Object.keys(I).length +
    " vật phẩm · " +
    Object.keys(A).length +
    " nâng cấp</p><p>Hạng nâng cấp S–D từ MetaTFT. AmeeTFT xếp trang bị theo loại, dựa trên vị trí trung bình đã hiệu chỉnh cỡ mẫu. Hạng mang tính tham khảo, không đo sức mạnh độc lập. Bộ lọc vòng hiển thị thời điểm lõi có thể xuất hiện. Liên kết với bài do ứng dụng tổng hợp theo tộc hệ và lối chơi. Có " +
    m.sourceLinks +
    ' liên kết lõi trực tiếp từ nguồn.</p><small>Ảnh chụp dữ liệu ngoại tuyến. Bài không có hạng hiển thị dấu –. Tần suất chọn là số lượt trung bình trong một trận. Cỡ mẫu giữa bài chính và biến thể có thể khác do bộ lọc nguồn.</small><div class="row">' +
    btn("source:comps", "MetaTFT") +
    btn("source:augments", "Tier list") +
    btn("source:riot", "Riot Games") +
    '</div></div><div class="card"><small>AmeeTFT isn’t endorsed by Riot Games and doesn’t reflect the views or opinions of Riot Games or anyone officially involved in producing or managing Riot Games properties. Riot Games, and all associated properties are trademarks or registered trademarks of Riot Games, Inc.</small></div></div></div>'
  );
}
function overlayLibrary() {
  const { byComp } = augmentFits(db);
  return C.map(c => ({ ...pinPayload(c, -1), affinity: byComp[c.id] }));
}
function pinPayload(c, idx, custom = false) {
  const base = custom ? C.find(v => v.id === draft.base) : c;
  const cells = custom ? draft.cells : lineup(db,c,chosen(db,c,idx)).cells;
  if (!cells.some(Boolean)) return null;
  const bundle = pinBoards(db,base,idx,custom ? cells : null);
  const carry = base ? compCore(db, base).carry : undefined;
  for (const b of bundle.boards) {
    b.objects = suggestedObjects(db, b.cells, carry);
    if (base && b.source !== "Bản nháp") {
      b.advice = boardAdvice(db, base, b);
      b.trialAdvice = boardAdvice(db, base, b, true);
    }
    if (base && !custom) b.swaps = swapsFor(db,base,b.cells.filter(Boolean).map(s=>s.u));
  }
  return {
    name: custom ? draft.name : c.n, cells, comp: base?.id || "", carry, damage: base ? compCore(db, base).damage : undefined,
    targets: custom ? cells.filter(s=>s?.stars >= 3).map(s=>s.u) : base.stars,
    ...bundle,
    patch: db.meta.patch, notes: custom ? draft.notes : "",
    steps: base ? overlaySteps(db, base) :
      [["Bản nháp",draft.notes || "Kiểm tra vị trí và trang bị."]],
    ...(base ? { trialSteps: overlaySteps(db, base, trialSteps) } : {}),
    levels: base?.levels || [], opacity: S.opacity,
  };
}
function pin() {
  const obj = pinPayload(cur(),variation,view === "board");
  if (!obj) return toast("Hãy thêm tướng trước khi ghim.");
  if (!bridge) return show("<h2>"+h(obj.name)+"</h2>"+board(obj.cells)+"<small>Chạy ứng dụng Windows để ghim lên game.</small>");
  send("pin",{pin:obj});
  toast("Đã ghim "+obj.name+" · Bảng tự mở khi vào trận");
}

import { teamCode } from "./core.js";
function openCode() {
  const ids = view === "board" ? draft.cells.filter(Boolean).map((s) => s.u) : selected();
  const code = teamCode(db, ids);
  if (!code) return toast("Cần từ 1 đến 10 tướng khác nhau để tạo Mã Đội.");
  show(
    '<div class="col"><h2>Mã Đội · Mùa 19</h2>' +
      team([...new Set(ids)]) +
      '<input readonly id="copyVal" value="' +
      code +
      '">' +
      btn("copy", "Sao chép Mã Đội", "copy", "primary") +
      "<p>Dán mã vào Chuẩn Bị Đội Hình trong TFT và bật Nhắc nhở để đánh dấu tướng trong cửa hàng. Kiểm tra lại danh sách trước khi chơi.</p><small>Mã chứa danh sách tướng. Vị trí và đồ được lưu trong ứng dụng.</small></div>",
  );
}
function selectComp(id, fromSearch = false) {
  $("#modal").close();
  collapsed = false;
  S.current = id;
  variation = -1;
  tab = 0;
  save();
  if (fromSearch || (view !== "home" && view !== "star")) {
    const selected = cur();
    go("home", groupByComp.get(id)?.main === selected ? "" : selected.n);
  }
  else $("#results").innerHTML = list();

  const tile = $(".listrow.selected");
  const drawer = $("#detail");
  if (!tile || !drawer) return;
  const panel = $("#page");
  const top = tile.getBoundingClientRect().top - panel.getBoundingClientRect().top;
  if (top < 0 || drawer.getBoundingClientRect().bottom > panel.getBoundingClientRect().bottom) {
    const detailTop = drawer.getBoundingClientRect().top - panel.getBoundingClientRect().top;
    panel.scrollTop += Math.max(top - 12, detailTop - Math.max(8, panel.clientHeight - drawer.offsetHeight));
  }
  tile.focus({ preventScroll: true });
}

function initCommands() {
  const actions = navPages.map((id, i) => ({
    label: pages[id], type: "Chuyển màn", shortcut: "Ctrl " + (i + 1),
    image: ico(id), run: () => go(id),
  }));
  const shortcuts = new Map(actions.map(({ run }, i) => [String(i + 1), run]));
  actions.push(
    { label: "Ghim đội hình đang xem", type: "Thao tác", image: ico("pin"), run: pin },
    { label: "Mã đội đang xem", type: "Thao tác", image: ico("copy"), run: openCode },
    { label: "Bật hoặc tắt nhãn lõi", type: "Trong trận", alias: "nâng cấp overlay", image: ico("aug"),
      run: () => bridge ? send("labels", { comp: cur().id }) : toast("Mở ứng dụng Windows để dùng nhãn lõi.") },
  );
  const records = (data, type, image, run) => Object.entries(data).map(([id, value]) => ({
    label: value.n, alias: value.en, type, image: image(id), run: () => run(id),
  }));
  const entries = [
    ...C.map(c => ({
      label: c.n, comp: searchIndex.get(c), type: "Đội hình · " + c.tier, image: portrait(compCore(db, c).carry, 24),
      run: () => selectComp(c.id, true),
    })),
    ...records(U, "Tướng", id => portrait(id, 24), unit),
    ...records(I, "Trang bị", item, itemInfo),
    ...records(A, "Nâng cấp", augimg, auginfo),
  ];
  if (commands) { commands.replace(entries); return commands; }
  return createCommands(actions, entries, shortcuts, () => {
    const input = $("#search");
    if (!input) return false;
    input.focus();
    input.select();
    return true;
  });
}

document.addEventListener("click", async (e) => {
  const el = e.target.closest("[data-a]");
  if (!el) return;
  const [a, b] = el.dataset.a.split(":"),
    n = Number(b);
  if (a === "close") return $("#modal").close();
  if (a === "sync" || a === "installUpdate") return send(a);
  if (a === "commands") return commands?.open();
  if (a === "clearSearch") {
    const input = $("#search");
    input.value = "";
    input.dispatchEvent(new Event("input", { bubbles: true }));
    input.focus();
    return;
  }
  if (a === "pickComp") {
    q = C.find(c => c.id === b).n;
    $("#search").value = q;
    $("#searchScope").value = searchScope = "all";
    return selectComp(b);
  }
  if (a === "sidebar") {
    S.compactNav = document.body.classList.toggle("compact-nav");
    save();
    nav();
    $(".panel-toggle").focus();
    return;
  }
  if (a === "window") return send(b === "minimize" ? "minimizeWindow" : "closeWindow");
  if (a === "go") { if (b === "coach") coachTab(3); return go(b); }
  if (a === "coach") { coachTab(0); return go("coach"); }
  if (a === "practiceGuide") { beginGuide(db,S,cur()); save(); coachTab(3); return go("coach"); }
  if (a === "fold") {
    collapsed = true;
    $("#detail").remove();
    const tile = $(".listrow.selected");
    tile?.classList.remove("selected");
    tile?.setAttribute("aria-expanded", "false");
    tile?.focus({preventScroll:true});
    return;
  }
  if (a === "layout") {
    sort = b === "rows" ? "default" : "tier";
    $("#sort").value = sort;
    $("#modes").innerHTML = modes();
    $("#results").innerHTML = list();
    return;
  }
  if (a === "select") return selectComp(b);
  if (a === "compVariant") {
    if (b === S.current) return;
    S.current = b;
    variation = -1;
    save();
    $("#detail").innerHTML = detail();
    $('.comp-variant[aria-pressed="true"]').focus({ preventScroll: true });
    return;
  }
  if (a === "level" || a === "route") {
    if (a === "route") tab = 0;
    variation = n;
    $("#detail").innerHTML = detail();
    if (a === "route") $(".guidebar").scrollIntoView({block:"start"});
    else if (e.detail === 0) $('.levelrow button[aria-pressed="true"]').focus({ preventScroll: true });
    return;
  }
  if (a === "trial") {
    trialPreview = n === 1;
    $("#detail").innerHTML = detail();
    return;
  }
  if (a === "tryFlex" || a === "editFlex") {
    const c=cur(), pick=chosen(db,c,variation);
    const {out,add}=swapsFor(db,c,pick.ids)[n];
    const ids=pick.ids.map(u=>u===out?add:u);
    const {cells}=lineup(db,c,{...pick,ids});
    const name=U[add].n+" thay "+U[out].n;
    if (a==="editFlex") {
      $("#modal").close();
      return useTeam({...blank(),name:c.n+" · "+name,base:c.id,cells});
    }
    return show("<h2>"+h(name)+"</h2>"+`<div class="flex swap-preview">
      ${portrait(out)}<span aria-hidden="true">→</span>${portrait(add)}</div>`+board(cells)+traits(cells)+
      btn("editFlex:"+n,"Chỉnh đội hình này","board","primary"));
  }
  if (a === "tab") {
    tab = n;
    $("#detail").innerHTML = detail();
    return;
  }
  if (a === "fav") {
    S.fav = S.fav.includes(b) ? S.fav.filter((x) => x !== b) : [...S.fav, b];
    save();
    $("#results").innerHTML = list();
    return;
  }
  if (a === "unit") return unit(b);
  if (a === "traitInfo") return traitInfo(b, Number(el.dataset.count ?? 0));
  if (a === "item") return itemInfo(b);
  if (a === "auginfo") return auginfo(b);
  if (a === "book") {
    book = b;
    filter = q = "";
    render();
    return;
  }
  if (a === "code") return openCode();
  if (a === "copy") {
    const code = $("#copyVal").value;
    if (bridge) send("copy", { code });
    else await navigator.clipboard.writeText(code);
    $("#modal").close();
    return;
  }
  if (a === "unpin") return send("unpin");
  if (a === "pin") return pin();
  if (a === "toggle")
    return show("<h2>Overlay trong trận</h2><p>Trước khi ghim, điểm khả thi gồm 70% khung cấp hiện tại và 30% bài hoàn chỉnh. Trỏ vào thanh máu rồi nhấn Alt + D để gán tên tướng. Bài đã ghim tự mở thu gọn khi vào trận. Dùng <b>Thư viện</b> ở góc trên phải để tham khảo, ghim hoặc đổi bài. Alt + Q ẩn hoặc mở lại bảng.</p><p>Alt + M mở bàn cờ. Đội hình tự đổi theo cấp đọc được. Alt + ← / → xem cấp khác trong 12 giây. Alt + T bật hoặc tắt tự động. Nếu cấp hiển thị sai, trỏ vào số cấp của bạn trong game rồi nhấn Alt + L. Ba vị trí sao đánh dấu mục tiêu 3 sao. Sao vàng cho biết số sao đã ghi nhận.</p><p>Gợi ý tự mở khi vào trận và khi nhận ra mốc mới. Dùng mũi tên hoặc Alt + E để xem mốc khác, Alt + R để thu gọn.</p><p>Alt + G mở gợi ý đi chợ theo bài đã ghim. Bảng xét mảnh trong kho và trên từng tướng. Bấm Đồ ở mốc hiện tại để xem người cầm. Trỏ thanh máu xanh và nhấn Alt + D để sửa tên. Rê lên trang bị để xem công thức. Sơ đồ mở rộng có hàng tạo tác theo tướng. AmeeTFT đánh dấu tướng thuộc bài khi đọc được tên trong cửa hàng.</p>");
  if (a === "labels")
    return show("<h2>Nhãn nâng cấp</h2><p>Trong trận TFT, nhấn <b>Alt + A</b> để bật ba nhãn. Dùng Alt + 1 / 2 / 3 để tra lõi từng ô và Alt + C để căn nhãn.</p>");
  if (["reset", "hide", "source"].includes(a)) {
    send(a, { id: b || "", comp: cur().id });
    return;
  }
  if (a === "build")
    return useTeam({
      ...blank(),
      name: cur().n,
      base: cur().id,
      cells: lineup(db, cur(), chosen(db, cur(), variation)).cells,
    });
  if (a === "new") return useTeam(blank());
  if (a === "undo") {
    if (!undo.length) return toast("Chưa có thay đổi");
    draft = undo.pop();
    slot = -1;
    persist();
    render();
    return;
  }
  if (a === "instrument") {
    const i = beachInstruments.findIndex(options => options.some(([id]) => id === b));
    if (i >= 0 && draft.instruments[i].id !== b) change(() => { draft.instruments[i].id = b; });
    return;
  }
  if (a === "autoInstruments") return change(() => {
    draft.instruments.forEach(setting => { setting.index = null; });
    slot = -1;
  });
  if (a === "slot") {
    if (slot !== -1 && slot !== n && (instrumentAt(slot) !== undefined ||
        (draft.cells[slot] && !draft.cells[n] && instrumentAt(n) === undefined))) return move(slot, n);
    slot = n === slot ? -1 : n;
    render();
    return;
  }
  if (a === "add") {
    const available = i => !draft.cells[i] && instrumentAt(i) === undefined;
    const i = slot >= 0 && available(slot) ? slot : draft.cells.findIndex((_, i) => available(i));
    if (i < 0) return toast("Bàn đã đầy");
    change(() => {
      draft.cells[i] = { u: b, items: [], stars: 1 };
      slot = i;
    });
    return;
  }
  if (a === "remove") return change(() => (draft.cells[slot] = null));
  if (a === "equip") {
    const s = draft.cells[slot];
    if (!s) return toast("Chọn một tướng trên bàn trước.");
    if (s.items.length >= 3) return toast("Mỗi tướng có tối đa 3 ô trang bị.");
    return change(() => s.items.push(b));
  }
  if (a === "unequip") return change(() => draft.cells[slot].items.splice(n, 1));
  if (a === "saveTeam") {
    if (!draft.name.trim()) return toast("Đặt tên cho đội hình.");
    const old = S.teams.findIndex((t) => t.name === draft.name);
    if (old >= 0 && !confirm("Ghi đè bản đã lưu cùng tên?")) return;
    if (old >= 0) S.teams[old] = structuredClone(draft);
    else S.teams.unshift(structuredClone(draft));
    save();
    toast("Đã lưu vào thư viện cá nhân.");
    return;
  }
  if (a === "load") return useTeam(S.teams[n]);
  if (a === "delete") {
    if (confirm("Xóa bản đã lưu này?")) {
      S.teams.splice(n, 1);
      save();
      render();
    }
    return;
  }
  if (a === "import") return importTeam();
  if (a === "export") return exportTeam();
  if (a === "compare") {
    coachTab(0);
    S.compare = [b, ...S.compare.filter((i) => i !== b)].slice(0, 3);
    save();
    $("#modal").close();
    return go("coach");
  }
  if (a === "speak") {
    say("AmeeTFT. Kiểm tra lại vị trí chủ lực và trang bị.");
    return;
  }
  await coachEvent(a, b, ctx());
});
function say(s) {
  let v = speechSynthesis.getVoices().find((v) => v.lang.startsWith("vi"));
  if (!v) return toast("Máy chưa có giọng đọc tiếng Việt.");
  speechSynthesis.cancel();
  let u = new SpeechSynthesisUtterance(s);
  u.voice = v;
  speechSynthesis.speak(u);
}
document.addEventListener("input", (e) => {
  const t = e.target;
  if (t.id === "search") {
    q = t.value;
    dismissPreview();
    $("#results").innerHTML = results();
  }
  if (t.id === "teamName" || t.id === "notes") {
    draft[t.id === "teamName" ? "name" : "notes"] = t.value;
    persist();
  }
});
document.addEventListener("change", (e) => {
  const { id, value: v } = e.target;
  if (["searchScope", "tier", "style", "stage", "rarity", "sort", "costFilter", "itemGroup", "itemTier"].includes(id)) {
    if (id === "searchScope") { searchScope = v; $("#search").focus(); }
    else if (id === "itemGroup") group = v;
    else if (id === "stage") stage = v;
    else if (id === "rarity") rarity = v;
    else if (id === "sort") { sort = v; $("#modes").innerHTML = modes(); }
    else filter = v;
    $("#results").innerHTML = results();
  }
  if (id === "coachComp") variation = -1;
  if (id === "variant") {
    variation = Number(v);
    $("#detail").innerHTML = detail();
  }
  if (id === "stars") change(() => (draft.cells[slot].stars = Number(v)));
  if (id === "opacity") {
    S.opacity = Number(v);
    save();
    send("opacity", { value: S.opacity });
  }
  if (view === "coach") coachInput(e.target, ctx());
});
document.addEventListener("keydown", (e) => {
  if (e.isComposing || !(e.target instanceof Element)) return;
  if (e.target.matches(".comp-search input,.search-picks button")) {
    const options = [...document.querySelectorAll(".search-picks button")];
    const index = options.indexOf(e.target);
    if (e.key === "Escape" && q) {
      e.preventDefault();
      $('[data-a="clearSearch"]').click();
    } else if (options.length && (e.key === "ArrowDown" || e.key === "ArrowUp")) {
      e.preventDefault();
      const next = index + (e.key === "ArrowDown" ? 1 : -1);
      (options[next] ?? $("#search")).focus();
    } else if (e.key === "Enter" && index < 0 && options.length) {
      e.preventDefault();
      options[0].click();
    }
  }
  if (e.key === "Enter" && e.target.matches("article[data-a]")) e.target.click();
});
document.addEventListener("dragstart", (e) => {
  const el = e.target.closest("[data-slot]");
  drag = el ? Number(el.dataset.slot) : -1;
  if (drag >= 0) e.dataTransfer.setData("text/plain", String(drag));
});
document.addEventListener("dragover", (e) => {
  if (drag >= 0 && e.target.closest("[data-slot]")) e.preventDefault();
});
document.addEventListener("drop", (e) => {
  const el = e.target.closest("[data-slot]");
  if (el && drag >= 0) {
    e.preventDefault();
    move(drag, Number(el.dataset.slot));
  }
  drag = -1;
});
document.addEventListener("dragend", () => (drag = -1));
let resolve;
const initial = new Promise((r) => (resolve = r));
bridge?.addEventListener("message", (e) => {
  const m = e.data;
  if (m.type === "init") resolve(m);
  if(m.type==="matchFinished"){
    setReports(m.history,m.gameId);
    if(m.open && S){
      dismissPreview();
      for(const dialog of document.querySelectorAll("dialog[open]"))dialog.close();
      coachTab(5);
      go("coach");
    }else if(S)toast("Đã lưu ván đấu trong Huấn luyện → Tổng kết trận.");
  }
  if(m.type==="reviewSaved")setReports(m.history);
  if (m.type === "updateStatus") {
    updates = m;
    if ($("#updates")) $("#updates").innerHTML = updatePanel();
  }
  if (m.type === "catalog") applyCatalog(m.catalog);
  if (m.type === "showCompositions" && S) {
    dismissPreview();
    $("#modal").close();
    tab = 0;
    go("home");
  }
  if (m.type === "overlayStatus" && S) {
    S.keyStatus = m.message;
    if ($("#keys")) $("#keys").textContent = m.message;
  }
  if (m.type === "pinState" && S) {
    pinnedName = m.name || "";
    if (m.fromGame && m.comp && C.some(c => c.id === m.comp)) {
      S.current = m.comp;
      variation = -1;
      collapsed = false;
      save();
      if (view === "home") {
        q = filter = "";
        render();
      }
    }
    nav();
  }
  if (m.type === "toast") toast(m.message);
  if (m.type === "voice") say(m.message);
  if (m.type === "ocr") coachEvent("ocr", m, ctx());
});
function indexCatalog(data) {
  db = data;
  ({ units: U, items: I, traits: T, augs: A, comps: C } = db);
  compGroups = groupComps(db);
  requirements = new Map(C.map(c => [c, compRequirements(db, c)]));
  searchIndex = new Map(C.map(c => [c, compIndex(db, c, requirements.get(c))]));
  groupByComp = new Map(compGroups.flatMap(entry =>
    [entry.main, ...entry.variants].map(c => [c.id, entry])));
}
let pendingCatalog;
function applyCatalog(data) {
  clearTimeout(pendingCatalog);
  if (!["home", "setting", "star"].includes(view) || document.querySelector("dialog[open]") ||
      document.activeElement?.matches("input,textarea,select,[contenteditable]")) {
    pendingCatalog = setTimeout(() => applyCatalog(data), 3000);
    return;
  }
  indexCatalog(data);
  S.current = cur().id;
  variation = -1;
  initCommands();
  render();
  send("preparePin", {library: overlayLibrary()});
}
async function boot() {
  send("ready");
  const [data, trials, info] = await Promise.all([
    bridge ? initial.then(i => i.catalog) : fetch("data/catalog.json").then((r) => r.json()),
    fetch("data/tockers.json").then((r) => r.json()),
    bridge ? initial : { state: JSON.parse(localStorage.getItem("nhipco") || "{}") },
  ]);
  trialSteps = trials;
  setReports(bridge?info.history:JSON.parse(localStorage.getItem("ameeReports")||"[]"));
  indexCatalog(data);
  S = {
    current: C[0].id,
    teams: [],
    fav: [],
    compare: [],
    sessions: [],
    opacity: 1,
    ...info.state,
    keyStatus: info.status,
  };
  S.compare = S.compare.filter((i) => A[i]);
  S.teams = S.teams.flatMap((t) => {
    try {
      return [validate(db, t)];
    } catch {
      return [];
    }
  });
  try {
    draft = validate(db, S.draft);
  } catch {
    draft = blank();
  }
  commands = initCommands();
  document.body.classList.toggle("compact-nav", !!S.compactNav);
  render();
  if (bridge) send("preparePin",{library:overlayLibrary()});
  send("loaded");
}
boot().catch((e) => ($("#page").textContent = "Không mở được dữ liệu. " + e.message));
