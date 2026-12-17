import { analyzeMatch, compareMatches, roundText, reviewAction, weakWindow, health, focusKey, explainTier } from "./match-analysis.js";
import {journalView,journalDetail,readCorrection} from "./round-journal.js";
import { eligible, freshLab, cleanLab, options } from "./training.js";
import { compCore } from "./comps.js";

let history=[],selected="",metric="",point=null,stage=0;
export function setReports(list,id="") {
  history=Array.isArray(list)?list.slice(0,20):[];
  if(id || !history.some(g=>g.id===selected)){
    selected=id||history[0]?.id||"";
    metric="";point=null;stage=0;
  }
}
const current=()=>history.find(g=>g.id===selected)??history[0];
const date=g=>new Date(g.ended).toLocaleString("vi-VN",{day:"2-digit",month:"2-digit",hour:"2-digit",minute:"2-digit"});
const gradeTag=grade=>`<span class="mr-tier" data-grade="${grade}">${grade}</span>`;
const action=(value,text,cl="",title="")=>`<button class="${cl}" data-a="match:${value}" ${title?`title="${title}"`:""}>${text}</button>`;

function ribbon(m,peer){
  if(m.score==null)return `<small>${m.data.length}/${m.min} vòng</small>`;
  if(!peer.n)return `<small>${m.data.length} vòng</small>`;
  const change=m.score-peer.baseline;
  return `<small class="${change<0?"mr-down":change>0?"mr-up":""}" title="So với trung bình ${peer.n} ván trước cùng bản vá và chế độ">${change>0?"+":""}${change} đ</small>`;
}
function luckPanel(luck){
  const {slots,hits,expected,shops,grade,label}=luck;
  return `<details class="mr-luck"><summary>
    ${gradeTag(grade)}<span><strong>May mắn shop</strong><small>Tách khỏi điểm kỹ năng</small></span>
    <span class="mr-result">${label}<small>${hits} lần trúng · Kỳ vọng ${expected.toFixed(1)}</small></span>
    </summary>
    <p>Amee đã thấy ${shops} shop đủ 5 tướng, trong đó ${slots} ô có giá trùng với tướng cần tìm. Bấm vào từng vòng ở dưới để xem danh sách mục tiêu.</p>
    <p>Mục tiêu lấy từ khung ghim ở vòng trước, hoặc các quân 1★ đã nhận diện trên sân nếu chưa ghim. Mỗi ô cùng giá được so với tỷ lệ tên mục tiêu trong danh mục cùng giá. Bỏ tên trùng và tướng cần mở khóa.</p>
    <p>Cần 5 shop, 15 ô phù hợp, kỳ vọng ít nhất 3 lần trúng và phương sai từ 2. B gần kỳ vọng, A và C lệch từ 0,65 độ lệch chuẩn, S và D từ 1,5. Đây là ước tính vì Amee chưa biết số bản còn lại trong bể tướng, các shop bỏ lỡ hay cơ chế đặc biệt.</p>
    </details>`;
}
function criteria(a,peers,trial){
  return `<section class="mr-box mr-metrics">
    <div class="mr-between"><h3>Điểm từng kỹ năng</h3><span>${a.rated.length}/6 đã chấm</span></div>
    ${a.scores.map(m=>action("metric,"+m.id,
      `${gradeTag(m.grade)}<strong>${m.name}<small>${m.label}</small></strong><i class="mr-bar" data-grade="${m.grade}"><i style="width:${m.score??0}%"></i></i>
      <b>${m.score??"—"}</b>${ribbon(m,peers[m.id])}`,
      "mr-row"+(m.id===metric?" is-selected":""))).join("")}
    ${trial?"":luckPanel(a.luck)}
    <details><summary>Cách tính tier và độ tin cậy</summary>
      ${a.overall!=null?`<p>${explainTier(a.overall,a.rated.map(m=>m.score),"kỹ năng")}</p>`:""}
      <p>Flex cần 2 tình huống thích nghi. Mỗi kỹ năng khác cần 3 vòng đủ dữ liệu, mỗi vòng có từ 2 lần quan sát. Trận thường bỏ giai đoạn 1, vòng đi chợ và vòng quái cuối giai đoạn. Khi chấm Xây sân, Flex và Tempo cần nhận diện ít nhất 80% của ít nhất 3 quân, thiếu tối đa 1 quân so với cấp.</p>
      <p>Điểm chung là trung bình các kỹ năng đủ mẫu, tối thiểu 3 kỹ năng. S từ 90, A từ 75, B từ 60, C từ 40, D dưới 40. Đây là mốc luyện tập của Amee, không phản ánh thứ hạng xếp hạng. Dấu ± so với tối đa 5 ván trước cùng chế độ và bản vá.</p>
      <p>${a.scores.find(s=>s.id===metric).rule}</p>
    </details>
  </section>`;
}

function coaching(ctx,a,m,peer){
  const {S,h,db}=ctx;
  const weak=m.weakest;
  const focus=focusKey(S.reviewFocus)===m.id;
  const suggestion=m.id==="flex" && weak?.row.pivot && db.comps.find(c=>c.id===weak.row.pivot&&eligible(c));
  const run=weakWindow(m);
  const chain=peer.low>=2&&m.score!=null&&m.score<60;
  return `<section class="mr-box mr-focus">
    <div class="mr-between"><span class="mr-kicker">${m.score==null?"CẦN THÊM DỮ LIỆU":chain?"ĐIỂM YẾU LẶP LẠI":m.score<75?"ƯU TIÊN CẢI THIỆN":"CỦNG CỐ KỸ NĂNG"}</span>${gradeTag(m.grade)}</div>
    <h2>${m.name} <small>${m.label}</small></h2>
    ${m.score!=null?`<p class="mr-grade-explanation">${explainTier(m.score,m.data.map(p=>p.value))}</p>
      <p class="mr-fact">${action("round,"+weak.round,roundText(weak.round))} ${h(weak.detail)}</p>
      ${weak.value<90?`<p>${h(weak.why)}</p>`:""}
      <p>${h(reviewAction(db,m,weak))}</p>
      ${run?`<div class="mr-fact mr-run">${action("round,"+run.first.round,roundText(run.first.round)+" → "+roundText(run.last.round))} ${run.count} vòng liền dưới 60 điểm${run.recovery?` · Phục hồi ở ${action("round,"+run.recovery.round,roundText(run.recovery.round))}`:""}</div>`:""}
      <small>${m.strong}/${m.data.length} vòng đạt ít nhất 90 điểm.${peer.n?` Trung bình ${peer.n} ván trước đạt ${peer.baseline}/100.`:""}${chain?` Có ${peer.low} ván trước dưới 60 điểm.`:""}</small>`:
      `<p>${current().trial && ["def","economy"].includes(m.id)?"Không chấm mục này trong Gà Máy.":m.id==="flex"?"Chưa thấy đủ tình huống cần xoay bài. Sân ổn và giữ nguyên bài vẫn là lựa chọn hợp lý.":m.id==="def"?"Cần cặp số máu trước và sau giao tranh. Bạn có thể bổ sung các mốc còn thiếu.":`Đọc được ${m.data.length} vòng đủ điều kiện. Cần thêm ${m.min-m.data.length} vòng để chấm.`}</p><p>${m.rule}</p>`}
    ${m.score!=null?`<details><summary>Quy tắc và điểm của từng vòng</summary><p>${m.rule}</p>
      <div class="jr-marks">${m.data.map(p=>action("score,"+p.round,roundText(p.round)+" · "+p.value)).join("")}</div></details>`:""}
    ${m.id==="def"&&!current().trial?action("hp","Xem và sửa mốc máu","mr-auto"):""}
    <div class="mr-drill"><strong>Bài tập ván sau</strong><p>${h(m.drill)}</p>
    <div class="mr-actions">${action("focus,"+m.id,focus?"Đang theo dõi · Bỏ chọn":"Đặt mục tiêu luyện",focus?"":"primary")}
    ${suggestion? action("guide,"+suggestion.id,"Xem hướng xoay"):""}
    ${a.priorities.length>1 ? action("metric,"+(a.priorities.find(v=>v.id!==metric)?.id||m.id),"Điểm yếu khác →"):""}</div></div>
  </section>`;
}

function meterEditor(game){
  const rows=game.rounds.filter(r=>r.samples>=2 && r.round>=21);
  if(game.trial || !rows.length)return "";
  return `<details class="mr-box mr-health" id="reportHp">
    <summary>Máu đầu vòng <span>${rows.filter(r=>health(r)!=null).length}/${rows.length} mốc · Kiểm tra và chỉnh sửa</span></summary>
    <p>Nhập % máu của Linh Thú đầu mỗi vòng (1–100). Số mờ là kết quả đọc từ thanh máu. Xóa số tự nhập để dùng lại dữ liệu gốc. Bỏ trống nếu chưa biết.</p>
    <div class="mr-hp-grid">${rows.map(r=>`<label>${roundText(r.round)}
      <input type="number" min="1" max="100" step="1" data-hp="${r.round}" aria-label="Máu đầu vòng ${roundText(r.round)}" placeholder="${r.hpPercent??"—"}" value="${r.hpCorrection??""}"></label>`).join("")}</div>
    <div class="mr-actions">${action("saveHp","Lưu và chấm lại","primary")}${action("cancelHp","Hủy")}</div>
    </details>`;
}

function timeline(ctx,game,a,m){
  const {h,db}=ctx;
  const rounds=game.rounds.filter(r=>!stage||Math.floor(r.round/10)===stage);
  if(!rounds.length)return `<section class="mr-box"><h3>Chưa đọc được số vòng</h3><p>Giữ cửa sổ TFT ở phía trước và để vùng hiển thị vòng đấu ở mép trên không bị che. Amee chỉ ghi nhận khi đang chạy.</p></section>`;
  const r=rounds.find(r=>r.round===point)??rounds.find(r=>r===m.weakest?.row)??rounds.at(-1);
  const book=a.journal.find(b=>b.row===r);
  const bars=rounds.map(v=>{
    const p=m.data.find(s=>s.round===v.round);
    const n=p?.value;
    const tone=n==null?"#384559":n>=75?"#72ebc9":n>=60?"#92adff":"#ffad79";
    return action("round,"+v.round,`<i style="height:${Math.max(5,(n??0)*.38)}px;background:${tone}"></i><span>${roundText(v.round)}</span>`,
      "mr-tick"+(v===r?" is-selected":""),h(p?`${roundText(v.round)} · ${p.detail} · ${n}/100`:"Vòng chưa chấm"));
  }).join("");
  const part=id=>db.items[id]?`<img src="img/${h(id)}.png" alt="${h(db.items[id].n)}" title="${h(db.items[id].n)}">`:"";
  const unit=u=>db.units[u.id]?`<div class="mr-unit" title="${h(db.units[u.id].n)}${u.inferred?" · Tên dự đoán":""}">
    <img src="img/${h(u.id)}.png" alt="${h(db.units[u.id].n)}"><b>${u.stars?u.stars+"★":"–"}${u.inferred?" ?":""}</b><div>${u.items.map(part).join("")}</div></div>`:"";
  const grade=m.data.find(v=>v.round===r.round);
  return journalView(ctx,a,m,stage,r.round)+`<section class="mr-box mr-timeline">
    <div class="mr-between"><h3>Diễn biến · ${m.name}</h3>
      ${game.patch===db.meta.patch && (r.units.length || book.closing!=null || r.parts.length)
        ?action("practice,"+r.round,"Luyện lại vòng "+roundText(r.round)+" ↗","mr-auto")
        :"<span>Chọn một vòng để xem lại</span>"}</div>
    <div class="mr-chart">${bars}</div>
    <div class="mr-round">
      <div><span class="mr-kicker">VÒNG ${roundText(r.round)}</span>
      <h3>${r.level?`Cấp ${r.level}`:"Chưa rõ cấp"}${book.closing!=null?` · ${book.closing} vàng`:""}</h3>
      ${book.hp!=null||book.remaining!=null?`<p class="mr-hp">♥ ${book.hp??"—"} → ${book.remaining??"—"}% máu</p>`:""}
      <small>${r.board!=null?`Sân ${r.board} · Chờ ${r.bench} · Nhận diện ${r.units.length}/${r.board}`:"Chưa xác nhận số quân"}</small></div>
      <div><div class="mr-faces">${r.units.map(unit).join("")||"<small>Chưa xác nhận tên tướng trên sân</small>"}</div>
      ${r.waiting?.length?`<div class="mr-faces mr-bench"><small>Chờ</small>${r.waiting.map(unit).join("")}</div>`:""}
      ${r.parts.length?`<div class="mr-parts">Kho ${r.parts.map(part).join("")}</div>`:""}
      </div>
      <div><strong>${grade?`${grade.value}/100 · ${h(grade.detail)}`:"Chưa chấm kỹ năng ở vòng này"}</strong>
      ${grade?`<p>${h(grade.why)}</p>`:""}
      ${grade && grade.value<90?`<p>${h(reviewAction(db,m,grade))}</p>`:""}</div>
    </div>
    ${journalDetail(ctx,book)}
    ${r.advice?`<details><summary>Lời nhắc lúc đang chơi</summary><p>${h(r.advice)}</p></details>`:""}
    ${r.shops?`<div class="mr-shop"><b>Shop vòng ${roundText(r.round)}</b> · ${r.shopHits} lần trúng trong ${r.shopSlots} ô cùng giá · Kỳ vọng ${r.shopExpected.toFixed(1)}
      <p>Tìm trước khi mở shop · ${r.shopTargets.map(id=>h(db.units[id]?.n??"")).filter(Boolean).join(", ")}</p></div>`:""}
  </section>`;
}
export function reportView(ctx){
  const {db,h,S}=ctx, game=current();
  const setting=action("auto",S.autoReview===false?"Tự mở sau trận · Tắt":"Tự mở sau trận · Bật",S.autoReview===false?"":"mr-auto");
  if(!game)return `<div class="match-review"><section class="mr-box mr-empty">
    <span class="mr-kicker">PHÂN TÍCH TRẬN ĐẤU</span><h2>Ván tiếp theo của bạn</h2>
    <p>Mở Amee khi chơi TFT. Sau trận, bạn sẽ thấy 6 kỹ năng và chỉ số may mắn shop riêng. Amee lưu 20 ván gần nhất trên máy.</p>
    <div class="mr-actions">${setting}${action("media","Phân tích ảnh hoặc video")}</div>
    <div class="mr-empty-grid">${analyzeMatch({rounds:[]}).scores.map(m=>`<div><b>${m.name}</b><p>${m.drill}</p></div>`).join("")}</div>
    </section></div>`;
  const a=analyzeMatch(game), peers=compareMatches(game,history);
  const selectedMetric=a.scores.find(m=>m.id===metric)??a.rated[0]??a.scores.find(m=>m.data.length)??a.scores[0];
  metric=selectedMetric.id;
  const guide=db.comps.find(c=>c.id===game.guide);
  const owned=Object.entries(game.stars).filter(([id])=>db.units[id]).sort((a,b)=>b[1]-a[1]);
  const carry=guide?compCore(db,guide).carry:owned[0]?.[0];
  const focus=a.scores.find(m=>m.id===focusKey(game.focus));
  const title=guide?guide.n:game.trial?"Thử Thách Của Gà Máy":"Đội hình tự chọn";
  const last=game.rounds.filter(r=>r.samples).at(-1);
  const score=a.overall==null?"Chưa đủ dữ liệu":`${a.overall}/100`;
  const count=game.rounds.filter(r=>r.samples).length;
  return `<div class="match-review">
    <div class="mr-toolbar">
      <label>Ván đấu <select aria-label="Lịch sử trận" id="reportHistory">${history.map((g,i)=>`<option value="${i}" ${g===game?"selected":""}>${date(g)} · ${g.trial?"Gà Máy":g.placement?"Top "+g.placement:"TFT"}</option>`).join("")}</select></label>
      ${game.trial?"":`<label>Thứ hạng <select id="reportPlace" aria-label="Thứ hạng tự nhập"><option value="">Tự nhập</option>${Array.from({length:8},(_,i)=>`<option ${game.placement===i+1?"selected":""}>${i+1}</option>`).join("")}</select></label>`}
      ${a.journal.length?action("journal","Xem sổ từng vòng ↓"):""}${setting}${action("remove","Xóa ván","mr-delete")}
    </div>
    <section class="mr-hero" data-grade="${a.grade}">
      ${carry?`<img class="mr-art" src="img/${h(carry)}_wide.png" alt="">`:""}
      <div class="mr-ring" style="--progress:${(a.overall??0)*3.6}deg"><b>${a.grade}</b></div>
      <div class="mr-intro">
        <span class="mr-kicker">ĐIỂM KỸ NĂNG · ${score}</span><h2>${h(title)}</h2>
        <div class="mr-data"><span>Bản ${h(game.patch)}</span><span>${count} vòng ghi nhận</span>
        ${last?`<span>Đến ${roundText(last.round)}</span>`:""}<span>${owned.length} tướng đã nhận diện</span></div>
        <p>${a.best?`Điểm mạnh · ${a.best.name} ${a.best.score}/100`:"Cần đủ mẫu ở 3 kỹ năng để chấm toàn trận."}
        ${focus?` · Mục tiêu đã chọn · ${focus.name} ${focus.grade}`:""}</p>
      </div>
      ${guide&&eligible(guide)?action("guide,"+guide.id,"Xem giáo án ↗","mr-guide"):""}
    </section>
    <div class="mr-columns">${criteria(a,peers,game.trial)}${coaching(ctx,a,selectedMetric,peers[metric])}</div>
    ${timeline(ctx,game,a,selectedMetric)}
    ${meterEditor(game)}
    <footer>Điểm luyện tập dựa trên dữ liệu Amee đọc được. Thứ hạng do bạn nhập được lưu riêng. Dấu ? đánh dấu tên dự đoán. 20 ván gần nhất được lưu trên máy.</footer></div>`;
}

function persistEdit(ctx,remove,health,amendment){
  const g=current();
  if(!g)return;
  if(ctx.bridge)ctx.send("editReport",{id:g.id,place:g.placement,remove,health,amendment});
  if(remove)setReports(history.filter(v=>v!==g));
  if(!ctx.bridge)localStorage.setItem("ameeReports",JSON.stringify(history));
}
function practiceRound(ctx,row){
  const {db,S}=ctx;
  const state=freshLab(db,4);
  const known=[...row.units,...(row.waiting??[])];
  state.units=known.map(u=>u.id);
  state.items=known.flatMap(u=>u.items.filter(id=>!id.startsWith("DA_Component_")));
  state.parts=[...row.parts];
  state.level=Math.min(9,Math.max(4,row.level??4));
  const cash=row.correction?.closing??row.gold;
  state.gold=cash??state.gold;
  state.reserve=Math.min(50,Math.floor(state.gold/10)*10);
  state.xp=state.buy=0;
  state.stage=metric==="flex"?4:["board","def"].includes(metric)?2:3;
  const lab=cleanLab(db,state);
  if(row.guide && options(db,lab).ready.some(r=>r.c.id===row.guide))lab.focus=row.guide;
  const facts=[row.level?"cấp "+row.level:"", cash!=null?cash+" vàng":"",health(row)!=null?health(row)+"% máu":"",lab.units.length+" tướng",lab.parts.length+" mảnh trong kho"];
  if(health(row)!=null)lab.hp=health(row);
  lab.replayNote=`Luyện lại vòng ${roundText(row.round)} · ${facts.filter(Boolean).join(" · ")}. Phòng tập mô phỏng cấp 4–9, dùng tối đa 12 tướng và 9 món hoàn chỉnh. Kiểm tra tên dự đoán. Máu quy đổi về thang 100. Vị trí và các giá trị chưa đọc được là giả định. ${row.guide&&!lab.focus?"Chưa xác nhận đủ điều kiện bài đã ghim nên Amee gợi ý hướng khác. ":""}`;
  S.training=lab;
  ctx.save();
}
export function reportInput(t,ctx,refresh){
  if(t.id==="reportHistory"){
    const id=history[+t.value]?.id;
    if(id)setReports(history,id);
  }else if(t.id==="reportPlace"&&current()){
    current().placement=+t.value||null;
    persistEdit(ctx,false);
  }else return false;
  refresh(ctx);
  return true;
}
export function reportEvent(arg,ctx,refresh,coachTab){
  const [key,value]=arg.split(",");
  const kind=key==="score"?"round":key;
  if(kind==="journal")return document.getElementById("matchJournal")?.scrollIntoView({block:"start"});
  if(kind==="stage"){
    stage=Number(value);point=null;
    refresh(ctx);
    document.getElementById("matchJournal")?.scrollIntoView({block:"start"});
    return;
  }
  if(kind==="correct"||kind==="restore"){
    const row=current()?.rounds.find(r=>r.round===Number(value));
    if(!row)return;
    const values=kind==="restore"?null:readCorrection();
    if(values===undefined)return;
    point=row.round;
    row.correction=values;
    persistEdit(ctx,false,undefined,{round:row.round,values});
    refresh(ctx);
    document.querySelector(".jr-detail")?.scrollIntoView({block:"nearest"});
    return;
  }
  if(kind==="hp"){
    const form=document.getElementById("reportHp");
    if(!form)return ctx.toast("Chưa ghi nhận đủ vòng để sửa máu.");
    form.open=true;
    form.scrollIntoView({block:"nearest"});
    return;
  }
  if(kind==="saveHp"){
    const values={};
    for(const input of document.querySelectorAll("#reportHp input")){
      if(!input.reportValidity())return;
      values[input.dataset.hp]=input.value===""?null:input.valueAsNumber;
    }
    for(const r of current().rounds)if(Object.hasOwn(values,r.round))r.hpCorrection=values[r.round];
    persistEdit(ctx,false,values);
    metric="def";
    point=null;stage=0;
    refresh(ctx);
    document.querySelector(".mr-focus")?.scrollIntoView({block:"nearest"});
    return;
  }
  if(kind==="practice"){
    const row=current()?.rounds.find(r=>r.round===Number(value));
    if(!row || current().patch!==ctx.db.meta.patch)return;
    practiceRound(ctx,row);
    coachTab(3);
    refresh(ctx);
    document.querySelector("#page").scrollTop=0;
    return;
  }
  if(kind==="metric"){metric=value;point=null;stage=0;}
  if(kind==="round"){
    point=Number(value);
    if(stage&&Math.floor(point/10)!==stage)stage=0;
  }
  if(kind==="guide")return ctx.openGuide(value);
  if(kind==="media")coachTab(1);
  if(kind==="auto"){ctx.S.autoReview=ctx.S.autoReview===false;ctx.save();}
  if(kind==="focus"){
    ctx.S.reviewFocus=focusKey(ctx.S.reviewFocus)===value?"":value;
    ctx.save();
    ctx.toast(ctx.S.reviewFocus?"Amee sẽ nhắc mục tiêu ở ván sau.":"Đã bỏ mục tiêu.");
  }
  if(kind==="remove"){
    if(!confirm("Xóa báo cáo ván này khỏi máy?"))return;
    persistEdit(ctx,true);
  }
  const scroll=document.querySelector(".jr-scroll")?.scrollTop;
  refresh(ctx);
  if(kind==="round"){
    const table=document.querySelector(".jr-scroll");
    if(table)table.scrollTop=scroll??0;
    document.querySelector(".mr-tick.is-selected")?.scrollIntoView({block:"nearest",inline:"center"});
    document.querySelector(".mr-timeline")?.scrollIntoView({block:"start"});
  }
  if(kind==="metric")document.querySelector(".mr-focus")?.scrollIntoView({block:"nearest"});
}
