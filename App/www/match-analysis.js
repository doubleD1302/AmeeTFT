// Targets for practice, not a ladder percentile. Compare only adjacent
// observations. Never reconstruct an earlier decision from the final board.
export const tierOf = n => n == null ? "—" : n >= 90 ? "S" : n >= 75 ? "A" : n >= 60 ? "B" : n >= 40 ? "C" : "D";
export const roundText = r => Math.floor(r/10)+"-"+r%10;
const num = Number.isFinite;
const avg = ns => ns.length ? Math.round(ns.reduce((a,b)=>a+b,0)/ns.length) : null;
const cap = n => Math.round(Math.max(0,Math.min(100,n)));
export const health = r => {
  const n=r?.hpCorrection??r?.hpPercent;
  return Number.isInteger(n)&&n>=1&&n<=100?n:null;
};
export const focusKey = id => ({front:"board",stars:"tempo",plan:"flex"})[id]??id;
const trusted = r => r?.samples>=2 && r.board>=3 && r.level>=3 && r.board>=r.level-1 &&
  r.board<=r.level+1 && r.units.length>=Math.ceil(.8*r.board);
const frontGoal=r=>r.level>=6?2:1;
const threshold=r=>r.round<25?10:r.round<32?20:r.round<35?30:40;
const interest=n=>Math.min(5,Math.floor(n/10));
const pressure=r=>r.round<30?6:r.round<40?8:r.round<50?10:12;
const report=(value,detail,tip)=>({value:cap(value),detail,tip});
const isFull=r=>num(r.board)&&r.level>=3&&r.board+(r.units.some(u=>u.id==="DA_BaronNashor19")?1:0)>=r.level;
function hpChange(row,after){
  if(!row || !after || health(row)==null || health(after)==null)return null;
  const delta=health(row)-health(after);
  return delta>=0 && delta<=35 ? delta : null;
}
function power(r,prev){
  if(!prev)return [];
  const changes=[];
  if(r.upgrades?.some(id=>r.units.some(u=>u.id===id)) ||
      trusted(r) && trusted(prev) && r.upgraded>prev.upgraded)changes.push("nâng sao trên sân");
  if(num(r.worn)&&num(prev.worn)&&r.worn>prev.worn)changes.push("thêm đồ hoàn chỉnh");
  if(r.level>prev.level && prev.level>0 && isFull(r))changes.push("lên cấp và thêm quân");
  if(trusted(r)&&trusted(prev)&&prev.front<frontGoal(prev)&&r.front>prev.front)changes.push("gia cố tuyến trước");
  return changes;
}
const metrics=[
  {
    id:"economy",name:"Eco",label:"Quản lý lợi tức",
    rule:"Từ 2-1 đến 4-1, so số mốc lãi giữ được với mục tiêu 10/20/30/40 vàng từ 2-1/2-5/3-2/3-5. Bỏ vòng vừa nâng cấp, nâng sao, mất máu nặng hoặc còn dưới 35% máu. Mỗi mốc lãi bị mất khi chi mà chưa thấy sân mạnh lên trừ 10 điểm.",
    assess({r,prev,g,priorLoss,gains}){
      if(g.trial || r.round>41 || !num(r.gold) || health(r)!=null && health(r)<35 ||
        r.upgrades.length || prev?.level>0 && r.level>prev.level || priorLoss>=pressure(r))return;
      const target=threshold(r), cash=interest(r.gold);
      const lost=gains.length?0:Math.max(0,interest(r.goldPeak??r.gold)-cash);
      const detail=`${r.gold} vàng · ${cash}/${target/10} mốc lãi${lost?` · Tụt ${lost} mốc`:""}`;
      const next=Math.min(50,(cash+1)*10);
      return report(Math.min(100,100*cash/(target/10))-10*lost,detail,
        `${lost?`Đã thấy ${r.goldPeak} vàng trong vòng này. `:""}Còn thiếu ${next-r.gold} vàng để chạm ${next}. Nếu chưa có đôi quan trọng và sân vẫn giữ được máu, hoãn roll hoặc bỏ quân dự bị ít dùng.`);
    },
    drill:"Chọn mốc lãi muốn giữ trước khi mua quân. Chỉ phá mốc nếu có nâng cấp cụ thể hoặc cần chặn một trận thua nặng."
  },
  {
    id:"flex",name:"Flex",label:"Xoay bài và thích nghi",
    rule:"Xét khi thua nặng, thiếu quá nửa khung ghim hoặc thay ít nhất 2 quân. Lấy trung bình các phần đo được gồm phản ứng bằng đổi quân hay nâng sân, tỷ lệ giữ tướng đã nâng hoặc đồ đã ghép, và kết quả nâng sân hay giảm thiệt hại. Giữ nguyên sân khi vẫn ổn được bỏ qua. Cần 2 tình huống đủ dữ liệu.",
    min:2,
    assess({r,prev,loss,priorLoss,gains}){
      if(!trusted(prev)||!trusted(r))return;
      const before=new Set(prev.units.map(u=>u.id)),now=new Set(r.units.map(u=>u.id));
      const replacements=Math.min([...before].filter(id=>!now.has(id)).length,[...now].filter(id=>!before.has(id)).length);
      const heavy=priorLoss!=null && priorLoss>=pressure(prev);
      const stranded=prev.guide && prev.needed>0 && num(prev.matched) && prev.matched*2<prev.needed;
      if(!heavy && replacements<2 && !stranded)return;
      const restored=loss!=null && (loss===0 || heavy && loss<priorLoss/2);
      if(!replacements && !gains.length && (!heavy || restored || !num(loss)))return;
      const invested=prev.units.filter(u=>u.stars>=2);
      const kept=invested.filter(u=>now.has(u.id)).length;
      const equipped=board=>board.units.flatMap(u=>u.items.filter(id=>!id.startsWith("DA_Component_")));
      const used=equipped(prev),available=equipped(r);
      let reused=0;
      for(const id of used){
        const index=available.indexOf(id);
        if(index>=0){reused++;available.splice(index,1);}
      }
      const gear=used.length && used.length===prev.worn && available.length+reused===r.worn?reused/used.length:null;
      const core=invested.length?kept/invested.length:null;
      const keep=avg([gear,core].filter(num).map(n=>n*100));
      const response=replacements>0 || gains.length>0;
      const impact=restored || gains.length>0 || num(loss)&&loss<pressure(r);
      const criteria=[response?100:0,keep,impact?100:num(loss)?0:null].filter(num);
      if(criteria.length<2)return;
      const desc=`Đổi ${replacements} quân${core!=null?` · Giữ ${kept}/${invested.length} quân 2★+`:""}${gear!=null?` · Dùng lại ${reused}/${used.length} món`:""}${heavy?` · Trước đó mất ${priorLoss}% máu`:""}`;
      const gearLost=gear!=null && gear<1;
      const tip=gearLost?"Có đồ đã rời sân. Chuyển đồ sang tướng giữ hộ trước khi bán khung cũ.":
        r.pivot&&r.advice?r.advice:"Thử thay một quân yếu bằng tướng 2★ đang chờ. Giữ người cầm đồ đến khi có quân thay đủ mạnh.";
      return {...report(avg(criteria),desc,(heavy?"Vừa thua đậm. ":"")+tip),gearLost};
    },
    drill:"Chuẩn bị một hướng có thể dùng lại đồ và ít nhất một tướng 2★. So sức mạnh hai sân trước khi đổi."
  },
  {
    id:"def",name:"Def máu",label:"Hạn chế sát thương",
    rule:"So phần trăm máu Linh Thú đầu vòng với mốc kế tiếp sau giao tranh. Giữ nguyên máu được 100 điểm. Mất 6/8/10/12 điểm % tại giai đoạn 2/3/4/5+ còn 50 điểm, gấp đôi còn 0. Bỏ khoảng trống, hồi máu và chênh lệch trên 35 điểm %. Chuỗi thua chủ động cũng có thể làm điểm giảm.",
    assess({r,g,after,loss}){
      if(g.trial||loss==null)return;
      return report(100-50*loss/pressure(r),`${health(r)}% → ${health(after)}% · Mất ${loss} điểm %`,
        `${r.parts.length>=4?"Kho còn nhiều mảnh. Ưu tiên ghép một món dùng ngay để giảm số tướng địch còn sống.":r.gold>=40?"Bạn còn đủ tiền để cân nhắc phá một mốc lãi. Tìm nâng cấp trực tiếp trên sân trước khi lên cấp.":"Kiểm tra vị trí chủ lực và đổi hướng dàn chắn. Ưu tiên hạ sớm một mục tiêu thay vì chia sát thương."}`);
    },
    drill:"Sau mỗi lần thua nặng, đổi một yếu tố rồi so lượng máu mất ở vòng kế tiếp. Nếu đang đánh chuỗi thua, tập thua sát nút."
  },
  {
    id:"tempo",name:"Tempo",label:"Đổi vàng lấy sức mạnh",
    rule:"Xét khi lên cấp, chi ròng từ 10 vàng trong một vòng hoặc vừa thua nặng. Nâng sao trên sân, ghép thêm đồ, thêm quân sau khi lên cấp hoặc gia cố tuyến trước được 100. Nếu chưa thấy nâng cấp, mất ít máu hơn được 75, giữ được lượng máu mất dưới mốc thua nặng được 50, còn lại 0. Bỏ vòng thiếu bằng chứng.",
    assess({r,prev,gains,loss,priorLoss}){
      if(!trusted(r)||!trusted(prev))return;
      const spend=num(r.goldPeak)&&num(r.gold)?r.goldPeak-r.gold:0;
      const level=r.level>prev.level;
      if(spend<10 && !level && !(priorLoss>=pressure(prev)))return;
      const event=level?`Lên cấp ${r.level}`:spend>=10?`Giảm ${spend} vàng`:"Sau vòng thua nặng";
      if(!gains.length && !num(loss) && !(level && !isFull(r)))return;
      const score=gains.length?100:loss===0 || num(loss)&&num(priorLoss)&&loss<priorLoss?75:num(loss)&&loss<pressure(r)?50:0;
      return report(score,`${event} · ${gains.join(", ")||"Chưa thấy nâng cấp"}`,
        level&&!isFull(r)?`Đã lên cấp ${r.level} nhưng mới thấy ${r.board} quân. Chuẩn bị sẵn một quân bổ sung trước khi mua kinh nghiệm.`:
        "Trước khi tiêu vàng, xác định một nâng cấp có thể đưa thẳng lên sân. Dừng khi đã đủ giữ máu, tránh dàn tiền cho nhiều đôi ở hàng chờ.");
    },
    drill:"Trước khi roll, xác định tướng cần nâng và mức vàng dừng. Sau lượt chi, kiểm tra ngay quân mới, đồ và lượng máu mất."
  },
  {
    id:"items",name:"Dùng đồ",label:"Biến linh kiện thành sức mạnh",
    rule:"Từ 2-5, tính mảnh dư trên 2 qua hai vòng liên tiếp. Mỗi mảnh dư kéo dài trừ 25 điểm. Nếu nhận diện được món hoàn chỉnh, tối đa 30 điểm phụ thuộc độ phù hợp với tướng cầm theo món phổ biến, đồ thay thế và bài ghim.",
    assess({r,prev}){
      if(r.round<25 || !prev || r.board<2 || prev.board<2 || !(r.parts.length||r.worn>0))return;
      const excess=Math.max(0,Math.min(r.parts.length,prev.parts.length)-2);
      const timing=cap(100-25*excess);
      if(!r.worn && !excess)return;
      const fit=r.gearChecked>0 && num(r.gearFit)?r.gearFit/r.gearChecked:null;
      return report(fit!=null ? .7*timing+30*fit : timing,`${r.parts.length} mảnh · ${excess} mảnh dư kéo dài${fit!=null?` · ${r.gearFit}/${r.gearChecked} món hợp tướng`:""}`,
        excess?"So hai cách ghép từ những mảnh đang tồn. Giữ một cặp cho chủ lực, dùng số còn lại để tăng sức mạnh ngay.":
        "Kiểm tra món đang dùng trên tướng giữ hộ. Khi đổi khung, chuyển sang tướng có bộ kỹ năng tận dụng tốt hơn.");
    },
    drill:"Mỗi lần nhận thêm linh kiện, so một món có thể ghép ngay với lợi ích chờ đồ chuẩn. Đừng để mất nhiều máu chỉ để chờ một mảnh."
  },
  {
    id:"board",name:"Xây sân",label:"Cân bằng đội hình",
    rule:"40 điểm cho việc dùng đủ ô theo cấp, 35 cho tuyến trước (1 quân trước cấp 6, sau đó 2) và 25 cho ít nhất một nguồn sát thương. Chỉ xét sân có từ 3 quân, đọc được 80% trở lên. Tướng Đỡ Đòn và Đấu Sĩ được tính là tuyến trước.",
    assess({r}){
      if(!trusted(r)||!num(r.front))return;
      const full=isFull(r),front=frontGoal(r),damage=r.damageUnits;
      const grade=(full?40:0)+35*Math.min(1,r.front/front);
      return report(num(damage)?grade+(damage?25:0):grade/.75,
        `${r.board} quân cấp ${r.level} · ${r.front}/${front} chống chịu${num(damage)?` · ${damage} gây sát thương`:""}`,
        !full?"Kiểm tra ô còn trống. Dùng tạm quân khỏe nhất trên hàng chờ để lấy thêm sát thương hoặc kích hệ.":
        damage===0?"Đội hình thiếu sát thương. Thử đưa một tướng tận dụng được đồ công lên sân.":
        "Dùng thêm một quân chống chịu để người cầm đồ có thời gian tung chiêu. So lại mốc hệ trước khi thay.");
    },
    drill:"Trước giao tranh, kiểm tra số ô đã dùng, tướng chịu đòn chính và nguồn sát thương có thể kết liễu mục tiêu."
  }
];

export function analyzeLuck(rounds){
  const sum=key=>rounds.reduce((s,r)=>s+(num(r[key])?r[key]:0),0);
  const shops=sum("shops"),slots=sum("shopSlots"),hits=sum("shopHits");
  const expected=sum("shopExpected"),variance=sum("shopVariance");
  const ready=shops>=5 && slots>=15 && expected>=3 && variance>=2;
  const z=ready?(hits-expected)/Math.sqrt(variance):null;
  const band=z==null?-1:z>=1.5?4:z>=.65?3:z>-.65?2:z>-1.5?1:0;
  return {shops,slots,hits,expected,variance,z,grade:["D","C","B","A","S"][band]??"—",
    label:["Rất ít tướng cần","Hơi khó ra","Gần kỳ vọng","Khá thuận lợi","Rất thuận lợi"][band]??"Chưa đủ mẫu"};
}

export function analyzeMatch(game){
  const measured=game.rounds.filter(r=>r.samples>=2 && r.round>=21);
  const byCode=new Map(measured.map(r=>[r.round,r]));
  const rounds=measured.filter(r=>game.trial || ![4,7].includes(r.round%10));
  const windows=rounds.map(r=>{
    const digit=r.round%10;
    const prev=byCode.get(r.round-(digit===5&&!game.trial?2:digit===1?4:1));
    // Never attribute a PvE loss to the previous player combat.
    const after=byCode.get(r.round+1)??(digit===3&&!game.trial?byCode.get(r.round+2):null);
    return {r,prev,g:game,after,gains:power(r,prev),loss:game.trial?null:hpChange(r,after),
      priorLoss:game.trial||digit===1?null:hpChange(prev,r)};
  });
  const scores=metrics.map(m=>{
    const data=windows.flatMap(w=>{
      const result=m.assess(w);
      return result?[{...result,round:w.r.round,row:w.r}]:[];
    });
    const min=m.min??3;
    const score=data.length>=min?avg(data.map(s=>s.value)):null;
    const weakest=data.reduce((a,v)=>a&&a.value<=v.value?a:v,null);
    return {...m,min,data,score,grade:tierOf(score),weakest,strong:data.filter(p=>p.value>=90).length};
  });
  const rated=scores.filter(m=>m.score!=null).sort((a,b)=>a.score-b.score);
  const overall=rated.length>=3?avg(rated.map(m=>m.score)):null;
  return {scores,rated,overall,grade:tierOf(overall),rounds,luck:analyzeLuck(game.trial?[]:measured),
    priorities:rated.filter(m=>m.score<90).slice(0,3),best:rated.at(-1)};
}

export function compareMatches(game,history) {
  const index=history.findIndex(g=>g.id===game.id);
  const peers=history.slice(index+1).filter(g=>g.patch===game.patch && g.trial===game.trial).slice(0,5).map(analyzeMatch);
  return Object.fromEntries(metrics.map(m=>{
    const scores=peers.map(p=>p.scores.find(x=>x.id===m.id).score).filter(num);
    return [m.id,{baseline:avg(scores),n:scores.length,low:scores.filter(v=>v<60).length}];
  }));
}

// Use the equipment and bench seen in that round. A future purchase or an
// item from the final board cannot justify a recommendation for an earlier turn.
export function reviewAction(db,m,entry) {
  const r=entry?.row;
  if(!r || entry.value>=90)return m.drill;
  const waiting=(r.waiting??[]).filter(u=>db.units[u.id]);
  const units=r.units.filter(u=>db.units[u.id]);
  const name=u=>db.units[u.id].n+(u.inferred?" (?)":"");
  if((m.id==="board"||m.id==="def") && trusted(r) && r.front<frontGoal(r)){
    const tank=waiting.find(u=>/Tank|Fighter/.test(db.units[u.id].role));
    if(tank)return `Hàng chờ có ${name(tank)}. Thử đưa lên tuyến đầu trước khi roll tìm thêm tướng chống chịu. Ưu tiên giữ các quân đã có đồ và mốc hệ đang kích hoạt.`;
  }
  if(m.id==="flex" && !entry.gearLost){
    const onBench=waiting.filter(u=>r.missing?.includes(u.id));
    if(onBench.length)return `Đã có ${onBench.slice(0,3).map(name).join(", ")} ở hàng chờ. So cấp sao và mốc hệ khi thay quân trước khi tốn vàng tìm thêm tướng.`;
    if(!r.pivot){
      const missing=(r.missing??[]).map(id=>db.units[id]?.n).filter(Boolean);
      if(missing.length)return `Chưa thấy ${missing.slice(0,3).join(", ")} trên sân. Nếu quân đang giữ đồ mạnh hơn, giữ nguyên đến khi có tướng thay thế đủ sao.`;
    }
  }
  if(m.id==="tempo"){
    const pairs=units.filter(u=>u.stars===1 && waiting.some(v=>v.id===u.id && v.stars===1));
    const pair=pairs.sort((a,b)=>b.items.length-a.items.length)[0];
    if(pair)return `Sân và hàng chờ cùng có ${name(pair)} 1★. Giữ đôi này, chỉ cần thêm một bản để nâng 2★. Ưu tiên trước các quân chưa dùng đến.`;
  }
  if(m.id==="items" && r.parts.length>=3){
    const plan=db.comps.find(c=>c.id===r.guide);
    for(const planned of [true,false]){
      for(const u of units){
        const targets=planned?plan?.gear?.[u.id]:db.units[u.id].popular;
        const held=u.items.find(id=>id.startsWith("DA_Component_"));
        if(!targets || u.items.length>=3&&!held)continue;
        for(const target of targets){
          const item=db.items[target], parts=item?.recipe;
          if(parts?.length!==2 || u.items.includes(target) || held&&!parts.includes(held))continue;
          const pool=[...r.parts,...(held?[held]:[])];
          if(!parts.every(id=>{
            const i=pool.indexOf(id);
            if(i<0 || !db.items[id])return false;
            pool.splice(i,1);
            return true;
          }))continue;
          const recipe=parts.map(id=>db.items[id].n).join(" + ");
          return `${recipe} → ${item.n} cho ${name(u)}.${held?" Tướng này đã cầm "+db.items[held].n+".":""} ${planned?"Món này nằm trong giáo án đã ghim.":"Đây là món phổ biến trên tướng này."}`;
        }
      }
    }
  }
  return entry.tip;
}

// Distinguish an isolated dip from an unresolved problem. Never join a run
// across an unobserved round, or across different pinned guides.
export function weakWindow(m){
  let run=[],longest=[];
  for(const p of m.data){
    const last=run.at(-1);
    if(last && (last.row.guide!==p.row.guide || p.round-last.round!==1))run=[];
    if(p.value<60)run.push(p);
    else run=[];
    if(run.length>longest.length)longest=run.slice();
  }
  if(longest.length<2)return null;
  const first=longest[0], last=longest.at(-1);
  const recovery=m.data.find(p=>p.round>last.round && p.value>=75 && p.row.guide===last.row.guide);
  return {first,last,count:longest.length,recovery};
}
