import {totals,roundText,correctionError} from "./round-ledger.js";
const show=(n,s="")=>n==null?"—":n+s;
const delta=(n,sign)=>n==null?"—":(n?sign:"")+n;
const action=(key,label,cl="")=>`<button class="${cl}" data-a="match:${key}">${label}</button>`;
const source=b=>b.entered?"Tự nhập":b.gaps?"Gián đoạn":b.received!=null?"Quan sát":b.closing!=null?"Chỉ có số dư":"Thiếu dữ liệu";

function starName(ctx,e){
  const u=ctx.db.units[e.id];
  return `${ctx.h(u?.n??"Chưa rõ tên")}${e.stars?` ${e.stars}★`:""}${e.verified?"":" ?"}`;
}
function upgrades(ctx,b){
  const seen=b.stars.filter(e=>e.location==="field");
  return seen.map(e=>`<span class="jr-unit">${ctx.db.units[e.id]?`<img src="img/${ctx.h(e.id)}.png" alt="">`:""}${starName(ctx,e)}</span>`).join("")||"—";
}
export function journalView(ctx,analysis,metric,stage,point){
  const journal=analysis.journal;
  if(!journal.length)return "";
  const stageOf=b=>Math.floor(b.round/10);
  const stages=[...new Set(journal.map(stageOf))];
  const rows=stage?journal.filter(b=>stageOf(b)===stage):journal;
  const sum=totals(rows);
  const body=rows.map(b=>{
    const p=metric.data.find(p=>p.round===b.round);
    const corrected=b.entered||b.manualHp||b.row.hpCorrection!=null||b.paid!=null;
    return `<tr class="${point===b.round?"jr-current":""}" data-a="match:round,${b.round}">
      <td>${action("round,"+b.round,roundText(b.round))}</td>
      <td>${show(b.start)} → ${show(b.closing)}</td>
      <td class="jr-in">${delta(b.received,"+")}</td>
      <td class="jr-out">${delta(b.spent,"−")}</td>
      <td>${b.held==null?"—":"≈"+b.held}${b.paid!=null?`<small>Đã nhận ${b.paid}</small>`:""}</td>
      <td>${show(b.hp,"%")} → ${show(b.remaining,"%")}</td>
      <td>${upgrades(ctx,b)}</td>
      <td>${show(p?.value)}</td>
      <td><small>${source(b)}${corrected&&!b.entered?" · Đã sửa":""}</small></td>
    </tr>`;
  }).join("");
  return `<section class="mr-box jr" id="matchJournal">
    <div class="mr-between"><h3>Sổ từng vòng</h3><div class="jr-tabs">${[0,...stages].map(s=>action("stage,"+s,s?"Giai đoạn "+s:"Cả trận",s===stage?"jr-active":"")).join("")}</div></div>
    <div class="jr-sums">
      <span>Vàng nhận <b class="jr-in">${delta(sum.received,"+")}</b></span>
      <span>Vàng chi <b class="jr-out">${delta(sum.spent,"−")}</b></span>
      <span>Chênh lệch <b>${sum.count?delta(sum.received-sum.spent,sum.received>sum.spent?"+":""):"—"}</b></span>
      <small>${sum.count}/${rows.length} vòng có dữ liệu vàng${sum.partial?` · ${sum.partial} vòng gián đoạn`:""}${sum.confirmed?` · ${sum.confirmed} vòng tự nhập`:""}</small>
    </div>
    <p>Vàng nhận và chi là tổng các lần ví tăng và giảm mà Amee thấy. Nếu bạn bán rồi mua giữa hai lần đọc, Amee chỉ thấy phần chênh lệch. Chọn một vòng để kiểm tra từng lần thay đổi.</p>
    <div class="jr-scroll"><table><thead><tr><th>Vòng</th><th>Ví đầu → cuối</th><th>Nhận</th><th>Chi</th><th>Lãi giữ</th><th>Máu trước → sau</th><th>Lên sao trên sân</th><th>${metric.name}</th><th>Ví vàng</th></tr></thead><tbody>${body}</tbody></table></div>
    <small>≈ là lãi dự kiến theo số dư cuối cùng đọc được. Dấu ? chỉ vị trí tướng chưa xác nhận. Dấu — nghĩa là chưa có dữ liệu. Điểm ${metric.name} tính trên thang 100.</small>
  </section>`;
}

function correctionForm(b){
  const v=b.row.correction??{};
  const field=(key,name,hint,max=999)=>`<label>${name}<input type="number" min="0" max="${max}" step="1" data-wallet="${key}" placeholder="${show(hint)}" value="${v[key]??""}"></label>`;
  const choices=[["","Giữ luật trước đó"],[5,"Chuẩn · tối đa 5"],[0,"Không có lãi"],[7,"Tối đa 7"],[10,"Tối đa 10"]];
  return `<details class="jr-edit"><summary>Đối chiếu số thực và chỉnh luật lợi tức</summary>
    <p>Chỉ điền khi bạn có số liệu để đối chiếu. Để sửa vàng, điền đủ bốn ô sao cho số đầu cộng vàng nhận, trừ vàng chi bằng số cuối. Tính cả lãi đã nhận vào vàng nhận đúng một lần. Số mờ là gợi ý từ HUD.</p>
    <div class="jr-inputs">${field("opening","Ví đầu vòng",b.start)}${field("received","Vàng đã nhận",b.received)}${field("spent","Vàng đã chi",b.spent)}${field("closing","Ví cuối vòng",b.closing)}</div>
    ${b.limit==null?"":`<div class="jr-inputs"><label>Luật lãi từ vòng này<select data-wallet="limit">${choices.map(([value,name])=>`<option value="${value}" ${v.limit===value?"selected":""}>${name}</option>`).join("")}</select></label>
    ${field("paid","Lãi thực nhận",null,10)}${field("remaining","Máu sau vòng (%)",b.remaining,100)}</div>
    <p>Mức lãi đã chọn áp dụng đến lần đổi tiếp theo. Máu sau vòng dùng để chấm giao tranh hiện tại. Lãi thực nhận được lưu riêng, Amee không tự cộng vào ví.</p>`}
    <div class="mr-actions">${action("correct,"+b.round,"Lưu và tính lại","primary")}${action("restore,"+b.round,"Dùng lại dữ liệu gốc")}</div>
    <p class="jr-error" role="alert"></p>
  </details>`;
}

export function readCorrection(){
  const form=document.querySelector(".jr-edit"),v={};
  for(const el of form.querySelectorAll("[data-wallet]")){
    if(!el.reportValidity())return;
    v[el.dataset.wallet]=el.value===""?null:Number(el.value);
  }
  const error=correctionError(v);
  form.querySelector(".jr-error").textContent=error;
  if(!error)return v;
}

export function journalDetail(ctx,b){
  const bench=b.stars.filter(e=>e.location==="bench"),unknown=b.stars.filter(e=>e.location==="unknown");
  const trace=b.trace.map((p,i)=>{
    const before=i?b.trace[i-1].gold:b.row.carryGold;
    const diff=p.gold-before;
    return `<span>${p.gap?"Ngắt · ":""}${p.second}s <b>${p.gold}</b> ${!p.gap&&before!=null&&diff?`<em class="${diff>0?"jr-in":"jr-out"}">${delta(diff,diff>0?"+":"")}</em>`:""}</span>`;
  }).join("");
  const text=b.received==null?"Chưa có đủ mốc số dư để tách vàng nhận và chi.":
    !b.entered&&b.gaps?`Có ${b.gaps} khoảng bị ngắt. Các khoản tăng và giảm chỉ cộng trong từng đoạn liên tục.`:
    `${b.start} vàng đầu kỳ + ${b.received} nhận − ${b.spent} chi = ${b.closing} vàng còn lại.`;
  const l=b.held==null?"":b.limit===0?"Luật đã chọn không cho lợi tức.":
    `Với ${b.closing} vàng, lãi dự kiến là ${b.held} vàng. ${b.held>=b.limit?`Bạn đã đạt trần ${b.limit}.`:`Cần thêm ${(b.held+1)*10-b.closing} vàng để lên mốc ${(b.held+1)*10}.`}${b.paid!=null?` Lãi thực nhận bạn ghi là ${b.paid} vàng.`:""}`;
  return `<div class="jr-detail">
    <div class="mr-between"><h3>Biến động ví vòng ${roundText(b.round)}</h3><small>${source(b)}${b.row.walletChecks?` · ${b.row.walletChecks} lần xác nhận`:""}</small></div>
    <p>${text} ${l}</p>
    ${trace?`<div class="jr-trace">${b.row.carryGold!=null?`<span>Vòng trước <b>${b.row.carryGold}</b></span>`:""}${trace}</div><small>Chuỗi gốc chỉ hiện khi số dư thay đổi. Thời gian tính từ khi Amee đọc được vòng.${b.entered?" Điểm được tính theo số bạn nhập.":""}</small>`:""}
    <div class="jr-stars">${b.stars.length?`<b>Lên sao trên sân</b> ${upgrades(ctx,b)} ${bench.length?" · Hàng chờ "+bench.map(e=>starName(ctx,e)).join(", "):""} ${unknown.length?" · Chưa rõ vị trí "+unknown.map(e=>starName(ctx,e)).join(", "):""}`:"Chưa ghi nhận sự kiện nâng sao trong vòng này."}</div>
    ${correctionForm(b)}
  </div>`;
}
