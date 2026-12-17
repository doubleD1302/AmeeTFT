// A balance change is a net observation, never an itemised transaction.
// Keep corrections separate so clearing them can always restore the original.
const number=Number.isFinite;
export const health=r=>{
  const n=r?.hpCorrection??r?.hpPercent;
  return Number.isInteger(n)&&n>=1&&n<=100?n:null;
};
export const roundText=r=>Math.floor(r/10)+"-"+r%10;
export const interest=(gold,limit=5)=>number(gold)&&number(limit)?Math.min(limit,Math.floor(gold/10)):null;

export function correctionError(v){
  const wallet=[v.opening,v.received,v.spent,v.closing];
  if(wallet.some(number)){
    if(!wallet.every(n=>Number.isInteger(n)&&n>=0&&n<=999))return "Điền đủ bốn ô vàng hoặc để trống cả bốn để dùng số liệu tự đọc.";
    const balance=v.opening+v.received-v.spent;
    if(balance!==v.closing)return `Số dư chưa khớp. ${v.opening} + ${v.received} − ${v.spent} = ${balance}, còn ô cuối vòng đang là ${v.closing}.`;
  }
  if(v.limit!=null && ![0,5,7,10].includes(v.limit))return "Kiểm tra lại giới hạn lợi tức.";
  if(v.paid!=null && (!Number.isInteger(v.paid)||v.paid<0||v.paid>10))return "Lãi đã nhận phải từ 0 đến 10 vàng.";
  if(v.remaining!=null && (!Number.isInteger(v.remaining)||v.remaining<0||v.remaining>100))return "Máu còn lại phải từ 0 đến 100%.";
  return "";
}

function money(r,limit){
  const trace=r.balances??[],manual=r.correction;
  let start=r.carryGold??trace[0]?.gold??null,prior=r.carryGold;
  let received=0,spent=0,moves=0,gaps=0;
  for(const point of trace){
    if(point.gap)gaps++;
    else if(number(prior)){
      const diff=point.gold-prior;
      received+=Math.max(0,diff);
      spent+=Math.max(0,-diff);
      moves++;
    }
    prior=point.gold;
  }
  const measured=!!moves || trace.length===1 && r.walletChecks>=2;
  if(!measured)received=spent=null;
  let closing=trace.at(-1)?.gold??r.gold??null;
  const entered=manual?.opening!=null&&!correctionError(manual);
  if(entered){
    start=manual.opening;
    received=manual.received;
    spent=manual.spent;
    closing=manual.closing;
  }
  return {start,closing,received,spent,gaps,entered,trace,limit,
    held:interest(closing,limit),paid:manual?.paid??null,
    peak:entered?null:(r.goldPeak??null)};
}

// Resolve the position independently of the purchase log. An event identifies
// a champion and tier, not which copy on the player's bench or board merged.
export function promotions(r){
  const events=r.starEvents?.length?r.starEvents:(r.upgrades??[]).map(id=>({id,stars:null}));
  return events.map(ev=>{
    const field=r.units.filter(u=>u.id===ev.id),bench=(r.waiting??[]).filter(u=>u.id===ev.id);
    const single=field.length+bench.length===1;
    const seen=single?(field[0]??bench[0]):null;
    const verified=!!seen && !seen.inferred && ev.stars!=null && seen.stars>=ev.stars;
    return {...ev,verified,location:!seen?"unknown":field.length?"field":"bench"};
  });
}
export function ledger(game){
  const codes=new Map(game.rounds.map(r=>[r.round,r]));
  let limit=game.trial?null:5;
  return game.rounds.map(row=>{
    if(!game.trial && [0,5,7,10].includes(row.correction?.limit))limit=row.correction.limit;
    const next=codes.get(row.round+1)??(row.round%10===7?codes.get(row.round+4):null);
    const after=!game.trial && row.round%10===3 && health(next)==null?codes.get(row.round+2):next;
    const hp=game.trial?null:health(row);
    const remaining=game.trial?null:row.correction?.remaining??health(after);
    const delta=hp!=null&&remaining!=null?hp-remaining:null;
    const loss=delta!=null && delta>=0 && (delta<=35 || row.correction?.remaining!=null)?delta:null;
    return {row,round:row.round,...money(row,limit),hp,remaining,loss,after,
      stars:promotions(row),manualHp:row.correction?.remaining!=null};
  });
}
export function totals(rows){
  const measured=rows.filter(r=>number(r.received)&&number(r.spent));
  const sum=key=>measured.length?measured.reduce((a,r)=>a+r[key],0):null;
  return {received:sum("received"),spent:sum("spent"),count:measured.length,
    partial:measured.filter(r=>!r.entered&&r.gaps>0).length,
    confirmed:measured.filter(r=>r.entered).length};
}
