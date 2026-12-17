import { guideSteps, roadmap } from "./roadmap.js";
import { reportView, reportInput, reportEvent } from "./match-review.js";
import { fold, styleName, suggestedAugments, makeTeam } from "./core.js";
import { compCore } from "./comps.js";
import { eligible,eligibleComps } from "./training.js";
import { studio,studioInput,studioAct,reviewExtras,reviewAct,resetTraining } from "./studio.js";

// Local Vietnamese intent recognition. TF-IDF over word unigrams and bigrams,
// five nearest labelled examples, with abstention for unsupported questions.
const examples = {
  econ: [
    "tích vàng giữ lợi tức",
    "vàng kinh tế tiền",
    "nên giữ lãi hay chi tiền",
    "cách quản lý kinh tế",
    "mất máu khi tiết kiệm",
    "hết tiền không đủ vàng",
    "giữ chuỗi thắng thua",
    "nên giữ vàng hay nâng cấp",
    "đặt ngân sách bao nhiêu",
  ],
  level: [
    "lên cấp lúc nào",
    "khi nào lên cấp 8",
    "mốc cấp độ vòng đấu",
    "khi nào nên lên level",
    "tempo nhịp độ fast 8 fast 9",
    "ưu tiên kinh nghiệm hay roll",
    "lên cấp sớm hay muộn",
    "xp mua kinh nghiệm",
    "lộ trình lên cấp",
  ],
  roll: [
    "roll ở cấp nào",
    "tìm chủ lực 3 sao",
    "nên dừng roll khi nào",
    "lúc nào xả tiền roll",
    "reroll slow roll đổi cửa hàng",
    "nâng ba sao tướng nào",
    "bị tranh bài",
    "đổi bài chuyển hướng",
    "bị thiếu tướng",
    "chơi reroll như thế nào",
  ],
  gear: [
    "ghép trang bị gì",
    "món đồ ưu tiên",
    "trang bị cho chủ lực",
    "ai cầm đồ",
    "đồ chống chịu tank",
    "ghép đồ sớm hay chờ",
    "trang bị thay thế",
    "sát thương và trang bị",
    "lắp đồ thế nào",
  ],
  position: [
    "xếp cờ như thế nào",
    "vị trí trên bàn",
    "đặt tướng ở đâu",
    "bảo vệ chủ lực tuyến sau",
    "đứng góc hay giữa",
    "đặt tank dàn chắn tuyến trước",
    "đổi bên né khống chế",
    "xếp đội hình",
    "bố trí bàn đấu",
  ],
  aug: [
    "chọn lõi nâng cấp",
    "so sánh ba nâng cấp",
    "lõi nào phù hợp",
    "vì sao lõi này hợp",
    "lõi kinh tế hay giao tranh",
    "nâng cấp nào tốt",
    "hạng lõi augment tier",
    "lõi cho bài này",
    "nên lấy lõi gì",
  ],
  plan: [
    "cách chơi đội hình",
    "phân tích giáo án",
    "hướng dẫn chơi bài",
    "phân tích trận đấu",
    "đầu trận giữa trận cuối trận",
    "kế hoạch trận sau",
    "điều kiện chơi bài này",
  ],
};
const words = (s) => {
  const a = fold(s)
    .split(" ")
    .filter(
      (x) =>
        x &&
        ![
          "toi",
          "hay",
          "la",
          "nen",
          "gi",
          "va",
          "cua",
          "co",
          "khi",
          "the",
          "nao",
          "nay",
          "minh",
          "cho",
          "o",
          "duoc",
          "khong",
        ].includes(x),
    );
  return [...new Set([...a, ...a.slice(1).map((w, i) => a[i] + " " + w)])];
};
const train = Object.entries(examples).flatMap(([tag, list]) => list.map((s) => ({ tag, terms: words(s) })));
const df = new Map();
for (const { terms } of train) for (const token of terms) df.set(token, (df.get(token) || 0) + 1);
function vector(terms) {
  const v = new Map(
    terms.filter((t) => df.has(t)).map((t) => [t, 1 + Math.log((1 + train.length) / (1 + df.get(t)))]),
  );
  const norm = Math.hypot(...v.values()) || 1;
  for (const [k, val] of v) v.set(k, val / norm);
  return v;
}
for (const x of train) x.v = vector(x.terms);
export function classify(text) {
  const tokens = words(text).filter((t) => !t.includes(" ") && df.has(t));
  if (
    tokens.length < 2 &&
    !tokens.some((t) =>
      ["roll", "reroll", "xp", "level", "tank", "augment", "tempo", "loi", "vang", "lai"].includes(t),
    )
  )
    return "other";
  const v = vector(words(text)),
    hits = train
      .map((x) => [x.tag, [...v].reduce((s, [k, w]) => s + w * (x.v.get(k) || 0), 0)])
      .sort((a, b) => b[1] - a[1])
      .slice(0, 5);
  const scores = {};
  for (const [tag, n] of hits) scores[tag] = (scores[tag] || 0) + n * n;
  return hits[0][1] < 0.26 ? "other" : Object.keys(scores).sort((a, b) => scores[b] - scores[a])[0];
}
const labels = {
  econ: "Kinh tế",
  level: "Lên cấp",
  roll: "Roll tướng",
  gear: "Trang bị",
  position: "Xếp cờ",
  aug: "Nâng cấp",
  plan: "Lộ trình",
  other: "Cần thêm thông tin",
};
const advice = {
  econ: [
    "Giữ lợi tức giúp có nhiều lượt tìm tướng hơn về sau. Chi vàng để nâng sức mạnh sớm có thể giữ máu nhưng làm chậm mốc cấp kế tiếp.",
    "Ghi lại ngân sách trước và sau hai lần dùng vàng trong trận tới.",
  ],
  level: [
    "Lên cấp mở thêm một vị trí. Roll ở cấp hiện tại giữ được nhiều lượt tìm tướng hơn. So sánh hai phương án theo giá của chủ lực và số cặp đang giữ.",
    "Trước khi mua kinh nghiệm, ghi lại số vàng còn lại cho việc tìm tướng.",
  ],
  roll: [
    "Roll chậm giữ lãi nhưng kéo dài thời gian chờ. Roll tập trung giúp hoàn thiện nhiều cặp cùng lúc, đổi lại có thể thiếu tiền lên cấp.",
    "Đặt mốc dừng trước mỗi lần roll và kiểm tra lại sau trận.",
  ],
  gear: [
    "Ghép đồ linh hoạt sớm giúp giữ máu. Giữ linh kiện cho bộ đồ tối ưu đánh đổi sức mạnh hiện tại. Đồ phòng thủ kéo dài thời gian cho chủ lực gây sát thương.",
    "Đánh dấu một món có thể ghép sớm và ghi lại số vòng đã chờ.",
  ],
  position: [
    "Tách hai nguồn sát thương giúp giảm rủi ro cùng trúng khống chế. Xếp gần nhau có thể dễ bảo kê hơn. Sơ đồ trong giáo án chỉ là vị trí tham khảo.",
    "Lưu hai ảnh xếp cờ rồi so sánh thời gian chủ lực được gây sát thương.",
  ],
  aug: [
    "Lõi kinh tế có giá trị khi còn đủ thời gian để chuyển tài nguyên thành sức mạnh. Lõi giao tranh tác động trực tiếp hơn nhưng thường ít linh hoạt khi đổi bài.",
    "Chọn một lõi, ghi rõ điều kiện kích hoạt và mốc dự kiến nhận giá trị.",
  ],
  plan: [
    "Đặt trước hai phương án phát triển đội hình và một điều kiện để chuyển giữa chúng.",
    "Xem lại một mốc mà bạn đã đổi kế hoạch và ghi lý do.",
  ],
};
export function explain(db, c, question, picks = []) {
  const topic = classify(question);
  if (topic === "other")
    return {
      topic,
      body: "Chưa đủ căn cứ cho câu hỏi này. Thử hỏi về kinh tế, lên cấp, roll, trang bị, vị trí hoặc nâng cấp.",
      practice: "",
    };
  const { damage:u } = compCore(db,c);
  const unit = db.units[u];
  let facts = [];
  if (c.hero) facts.push("Lõi tướng của bài · " + db.augs[c.hero].n);
  if (["level", "econ", "roll"].includes(topic)) {
    facts.push(styleName(c.style) + " · " + unit.n + " có giá " + unit.cost + " vàng.");
    const path = roadmap(db,c);
    facts.push("Mốc tham khảo · " + path.map(s => s.round + " → cấp " + s.lv).join(", ") + ".");
    const target = Number(c.style.slice(-1)) || 8;
    facts.push((path.find(s=>s.lv === target) || path.at(-1)).text);
  }
  if (topic === "roll" && c.style.startsWith("lvl"))
    facts.push(
      "Mục tiêu ba sao tham khảo: " +
        c.stars
          .filter((k) => c.ids.includes(k))
          .map((k) => db.units[k].n)
          .join(", ") +
        ".",
    );
  if (topic === "gear")
    facts.push(
      ...c.ids
        .filter((k) => c.gear[k]?.length)
        .slice(0, 3)
        .map((k) => db.units[k].n + " · " + c.gear[k].map((i) => db.items[i].n).join(" / ")),
    );
  if (topic === "position") {
    const index = makeTeam(db,c).findIndex(cell => cell?.u === u);
    facts.push(`${unit.n} · Hàng ${Math.floor(index/7)+1} từ trước, ô ${index%7+1} từ trái.`);
    facts.push(
      "Tầm đánh của " +
        unit.n +
        " là " +
        unit.rng +
        ". " +
        (unit.rng > 2
          ? "Ưu tiên giữ khoảng cách với tuyến đầu."
          : "Cân nhắc đặt cạnh một tướng chống chịu để tránh bị tập trung sát thương."),
    );
  }
  if (topic === "aug") {
    const linked = suggestedAugments(db,c);
    for (const id of picks.length ? picks : linked.slice(0, 3)) {
      const a = db.augs[id];
      if (!a) continue;
      const tag = c.links[id] || "Chưa có liên kết với bài này";
      const reason = tag.startsWith("Tộc hệ")
        ? "Đối chiếu mốc tộc hệ đang hướng đến với điều kiện ghi trên lõi."
        : a.tags.includes("econ")
          ? c.style.startsWith("lvl")
            ? "Xem tài nguyên nhận được có dùng được ở cấp roll mục tiêu không."
            : "So thời điểm nhận tài nguyên với mốc lên cấp dự kiến."
          : a.tags.includes("items")
            ? "Đối chiếu trang bị với bộ đồ của " + unit.n + "."
            : "Kiểm tra điều kiện tác dụng và số tướng thực sự hưởng lợi.";
      facts.push(a.n + " · " + a.tier + " · " + tag + "\n" + a.desc + " " + reason);
    }
  }
  if (topic === "plan") facts = guideSteps(db,c).map(([k, s]) => k + " · " + s);
  return {
    topic,
    body: [...facts, advice[topic][0]].join("\n\n"),
    practice: advice[topic][1],
    source: c.n + " · " + db.meta.patch + " · MetaTFT, Data Dragon và giáo án nội bộ",
  };
}
let mode = 3,
  url = null,
  frameId = 0,
  question = "Nên roll ở cấp nào?",
  sessionDraft = null;
const $ = (s) => document.querySelector(s);
function revoke() {
  if (url) URL.revokeObjectURL(url);
  url = null;
  frameId++;
  sessionDraft = null;
}
export function coachTab(next){mode=next;resetTraining();}
function selected(ctx){
  return eligible(ctx.cur())?ctx.cur():eligibleComps(ctx.db)[0];
}
export function coachPage(ctx) {
  const { db, btn, h, sel, S, augimg, rank }=ctx;
  revoke();
  const nav='<div class="lab-nav">'+[[3,"Phòng tập"],[5,"Tổng kết trận"],[0,"Hỏi đáp & lõi"],[1,"Ảnh và video"],[4,"Hồ sơ"],[2,"Nhật ký"]]
    .map(([i,t])=>btn("mode:"+i,t,"",i===mode?"on":"")).join("")+"</div>";
  if(mode===5)return nav+reportView(ctx);
  if(mode===3||mode===4)return nav+studio(ctx,mode===4);
  const c = selected(ctx);
  if(!c)return nav+"<p>Chưa có giáo án từ hạng B trở lên.</p>";
  const options = [
    ["", "Chọn lõi…"],
    ...Object.keys(db.augs)
      .sort((a, b) => db.augs[a].n.localeCompare(db.augs[b].n, "vi"))
      .map((i) => [i, db.augs[i].n]),
  ];
  const pickCards = [0, 1, 2]
    .map((j) => {
      const i = S.compare[j],
        a = db.augs[i];
      return (
        '<div class="sub col">' +
        sel("choose" + j, options, i || "") +
        (a
          ? '<div class="row">' +
            augimg(i) +
            rank(a.tier) +
            "<small>" +
            a.rounds.join(" / ") +
            "</small></div><b>" +
            h(c.links[i] || "Chưa có liên kết") +
            "</b><small>" +
            h(a.desc) +
            "</small>"
          : "<small>Ô " + (j + 1) + "</small>") +
        "</div>"
      );
    })
    .join("");
  const before =
    '<div class="card col"><h2>So sánh nâng cấp</h2><div style="display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:8px">' +
    pickCards +
    '</div><div class="row">' +
    btn("analyse", "So sánh với bài này", "aug", "primary") +
    btn("clearCompare", "Xóa lựa chọn", "", "quiet") +
    "</div><small>Hạng chung từ MetaTFT. Độ phù hợp theo tộc hệ và giáo án nội bộ. Dùng để chuẩn bị trước trận.</small></div>";
  const after =
    '<div class="card col"><h2>Xem lại trận đã kết thúc</h2><small>Chọn ảnh hoặc dừng video ở mốc muốn đọc HUD.</small><div class="media-picker"><label class="media-button">Chọn ảnh hoặc video<input type="file" id="media" accept="image/png,image/jpeg,image/webp,video/mp4,video/webm"></label><small id="mediaName" aria-live="polite">Chưa chọn tệp</small></div><div id="preview"></div><div class="row">' +
    btn("scan", "Đọc chữ trên ảnh", "search") +
    btn("clearMedia", "Bỏ tệp", "", "quiet") +
    '</div><div id="ocrText" class="log muted"></div><div class="row">' +
    [
      ["round", "Vòng", "4-1"],
      ["gold", "Vàng", ""],
      ["level", "Cấp", ""],
      ["hp", "Máu", ""],
    ]
      .map(
        ([id, l, p]) =>
          '<label class="field grow"><span>' +
          l +
          '</span><input id="' +
          id +
          '" class="short" placeholder="' +
          p +
          '" maxlength="5"></label>',
      )
      .join("") +
    '</div><label class="field"><span>Lõi đã chọn nếu biết</span>' +
    sel("picked", options, "") +
    '</label><textarea id="remark" placeholder="Điều bạn muốn xem lại, ví dụ đã roll từ 50 xuống 10 vàng…" maxlength="600"></textarea><label><input type="checkbox" id="confirmed"> Tôi đã xác nhận dữ kiện trên từ trận đã kết thúc</label>' +
    btn("review", "Phân tích mốc này", "coach", "primary") + reviewExtras(S) +
    "<small>OCR hiển thị chữ thô để đối chiếu. Bạn xác nhận vàng, máu, cấp và nâng cấp thủ công. Không suy đoán lựa chọn ngoài ảnh.</small></div>";
  const history =
    '<div class="card col"><h2>Nhật ký luyện tập · ' +
    S.sessions.length +
    "</h2>" +
    S.sessions
      .map(
        (t, i) =>
          '<div class="sub col"><small>' +
          h(t.date) +
          "</small><b>" +
          h(t.title) +
          '</b><p class="log">' +
          h(t.record) +
          "</p><p>" +
          h(t.practice) +
          "</p>" +
          btn("discard:" + i, "Xóa buổi này", "", "quiet danger") +
          "</div>",
      )
      .join("") +
    (S.sessions.length ? "" : "<p>Chưa có buổi nào được lưu.</p>") +
    "</div>";
  return (
    nav + '<div class="filters"><b>Giáo án S → A → B</b>' +
    '<div class="grow"></div>' +
    sel(
      "coachComp",
      eligibleComps(db).map((x) => [x.id, x.tier+" · "+x.n]),
      c.id,
    ) +
    '</div><div class="half">' +
    [before, after, history][mode] +
    '<div class="card col"><small class="coach-comp">' +
    h(c.n) +
    '</small><h2>Luyện theo tình huống</h2><textarea id="question" aria-label="Câu hỏi luyện tập" maxlength="350">' +
    h(question) +
    '</textarea><div class="row">' +
    Object.keys(advice)
      .map((k) => btn("hint:" + k, labels[k], "", "small"))
      .join("") +
    "</div>" +
    btn("ask", "Giải thích theo giáo án", "coach", "primary") +
    '<div id="answer" class="col"></div></div></div>'
  );
}
function refresh(ctx) {
  $("#coach-content").innerHTML = coachPage(ctx);
}
export function coachInput(t, ctx) {
  if(mode===5 && reportInput(t,ctx,refresh))return;
  if(t.dataset.learn==="incident")return;
  if(t.dataset.learn||t.dataset.amount)return studioInput(t,ctx,refresh);
  if (t.id === "coachComp") {
    ctx.S.current = t.value;
    ctx.save();
    refresh(ctx);
  }
  if (t.id.startsWith("choose")) {
    const pos = Number(t.id.slice(-1));
    ctx.S.compare[pos] = t.value;
    if (t.value) ctx.S.compare = ctx.S.compare.map((k, i) => (k === t.value && i !== pos ? "" : k));
    ctx.save();
    refresh(ctx);
  }
  if (t.id === "media" && t.files[0]) {
    revoke();
    let f = t.files[0];
    $("#mediaName").textContent = f.name;
    url = URL.createObjectURL(f);
    $("#preview").innerHTML = f.type.startsWith("video")
      ? '<video controls class="game"></video>'
      : '<img class="game" alt="Ảnh trận đã kết thúc">';
    $(".game").src = url;
    $("#ocrText").textContent = "";
    $("#confirmed").checked = false;
  }
}
export async function coachEvent(action, b, ctx) {
  if(action==="match")return reportEvent(b,ctx,refresh,coachTab);
  const { db, S, btn, h, save, toast, send, bridge } = ctx;
  const cur=()=>selected(ctx);
  if(action==="lab"){
    if(mode===1)return reviewAct(b,ctx,cur(),coachTab,refresh);
    return studioAct(b,ctx,refresh,coachTab);
  }
  if (action === "mode") {
    coachTab(Number(b));
    return refresh(ctx);
  }
  if (action === "clearCompare") {
    S.compare = [];
    save();
    return refresh(ctx);
  }
  if (action === "discard") {
    if (confirm("Xóa buổi luyện tập này?")) {
      S.sessions.splice(Number(b), 1);
      save();
      refresh(ctx);
    }
    return;
  }
  if (action === "clearMedia") {
    refresh(ctx);
    return;
  }
  if (action === "scan") {
    let img = $(".game");
    if (!img || !bridge) return toast("Chọn ảnh hoặc video trong ứng dụng Windows.");
    if (img.pause) img.pause();
    let w = img.videoWidth || img.naturalWidth,
      ht = img.videoHeight || img.naturalHeight;
    if (!w || !ht) return toast("Chờ khung hình tải xong hoặc chọn định dạng khác.");
    const cv = document.createElement("canvas"),
      scale = Math.min(1, 2400 / Math.max(w, ht));
    cv.width = w * scale;
    cv.height = ht * scale;
    cv.getContext("2d").drawImage(img, 0, 0, cv.width, cv.height);
    $("#ocrText").textContent = "Đang đọc trên máy…";
    send("ocr", { image: cv.toDataURL("image/jpeg", 0.94).split(",")[1], request: ++frameId });
    return;
  }
  if (action === "ocr") {
    if (b.request !== frameId || !$("#ocrText")) return;
    $("#ocrText").textContent = b.text || "Chưa đọc được chữ. Hãy nhập dữ kiện thủ công.";
    const round = b.text.match(/\b[1-9]-[1-7]\b/);
    if (round) $("#round").value = round[0];
    $("#confirmed").checked = false;
    return;
  }
  if (action === "saveSession" && sessionDraft) {
    S.sessions.unshift(sessionDraft);
    save();
    sessionDraft = null;
    toast("Đã lưu bài tập vào nhật ký.");
    return;
  }
  if (!["hint", "ask", "analyse", "review"].includes(action)) return;
  question =
    action === "hint" ? examples[b][0] : action === "analyse" ? "So sánh ba nâng cấp" : $("#question").value;
  let record = "",
    picks = mode === 0 ? S.compare.filter(Boolean) : [];
  if (action === "review") {
    const fields = ["round", "gold", "level", "hp"].map((k) => $("#" + k).value.trim());
    if (
      !$("#confirmed").checked ||
      !/^[1-9]-[1-7]$/.test(fields[0]) ||
      fields.slice(1).some((n, i) => n && (!/^\d+$/.test(n) || +n > [999, 11, 200][i] || (i === 1 && +n < 1)))
    )
      return toast("Xác nhận vòng dạng 4-1 và kiểm tra các chỉ số.");
    const aug = $("#picked").value,
      notes = $("#remark").value,
      sec = $("video.game")?.currentTime;
    picks = aug ? [aug] : [];
    question = aug
      ? "Phân tích lõi nâng cấp"
      : notes && classify(notes) !== "other"
        ? notes
        : "Phân tích giáo án";
    record =
      fields
        .map((x, i) => (x ? ["Vòng ", "Vàng ", "Cấp ", "Máu "][i] + x : ""))
        .filter(Boolean)
        .join(" · ") +
      (sec !== undefined ? " · Video " + Math.floor(sec) + " giây" : "") +
      "\n" +
      notes;
    const lv = cur().levels.find(([l]) => l === Number(fields[2]));
    if (lv)
      record +=
        "\nCấp " +
        lv[0] +
        " trong bài tham khảo có mốc " +
        lv[1] +
        ". Một khung hình không đủ để kết luận lên cấp sớm hay muộn.";
    if (fields[1])
      record +=
        "\nNgân sách ví dụ nếu giữ 20 vàng: " +
        Math.max(0, Number(fields[1]) - 20) +
        " vàng. Đây là bài tập giả định.";
  }
  $("#question").value = question;
  const a = explain(db, cur(), question, picks);
  sessionDraft = a.practice
    ? {
        title: cur().n + " · " + labels[a.topic],
        date: new Date().toLocaleString("vi-VN"),
        record: record + "\n" + question + "\n" + a.body,
        practice: a.practice,
      }
    : null;
  $("#answer").innerHTML =
    '<div class="steps"><h3>' +
    labels[a.topic] +
    '</h3><p class="log">' +
    h((record ? record + "\n\n" : "") + a.body) +
    "</p></div>" +
    (a.practice
      ? '<div class="sub"><b class="mint">Bài tập</b><p>' +
        h(a.practice) +
        "</p></div><small>" +
        h(a.source) +
        "</small>" +
        btn("saveSession", "Lưu vào nhật ký", "star")
      : "");
}
