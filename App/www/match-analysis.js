// These are transparent practice targets. A grade compares measured rounds
// with a rule, never with other players or with an inferred final placement.
export const tierOf = n => n == null ? "—" : n >= 90 ? "S" : n >= 75 ? "A" : n >= 60 ? "B" : n >= 40 ? "C" : "D";
export const roundText = r => Math.floor(r / 10) + "-" + r % 10;
const num = n => Number.isFinite(n);
const avg = ns => ns.length ? Math.round(ns.reduce((a,b)=>a+b,0)/ns.length) : null;
const trusted = r => r.board >= 3 && r.level >= 3 && r.board >= r.level-1 &&
  r.board <= r.level+1 && r.units.length >= Math.ceil(.8*r.board);
const floor = r => r.round<25 ? 10 : r.round<32 ? 20 : 30;
const metrics = [
  {
    id:"economy", name:"Tích lợi tức", short:"Vàng",
    rule:"Mốc luyện tập là 10 vàng từ 2-1, 20 từ 2-5 và 30 từ 3-2 đến 3-6. Bỏ qua vòng vừa lên cấp hoặc nâng sao nếu số vàng thấp.",
    test:(r,g,prev)=>!g.trial && r.round<=36 && num(r.gold) &&
      (r.gold>=floor(r) || !(r.upgrades.length || prev?.level && r.level>prev.level)),
    score:r=>Math.min(100,100*r.gold/floor(r)),
    fact:r=>`${r.gold}/${floor(r)} vàng`,
    tip:r=>`Còn thiếu ${floor(r)-r.gold} vàng để chạm mốc ${floor(r)}. Nếu sân đủ khỏe, hoãn roll và giữ phần vàng này. Nếu đang thua đậm, ưu tiên nâng sân.`,
    drill:"Trước mỗi lượt roll ở giai đoạn 2 và 3, chọn một mốc vàng để dừng."
  },
  {
    id:"tempo", name:"Nhịp lên cấp", short:"Cấp",
    rule:"Đối chiếu cấp đã đọc với mốc của bài ghim. Đúng hoặc vượt mốc được 100 điểm, chậm một cấp được 50, chậm từ hai cấp được 0.",
    test:(r,g)=>!g.trial && r.guide && r.level>0 && r.target>0,
    score:r=>Math.max(0,100-50*Math.max(0,r.target-r.level)),
    fact:r=>`Cấp ${r.level} · Mốc ${r.target}`,
    tip:r=>`Bài ghim đặt mốc cấp ${r.target}. Nếu chưa cần roll để giữ máu, dành vàng cho ${r.target-r.level} cấp còn thiếu. Kiểm tra lại mốc khi đổi bài.`,
    drill:"Xem mốc cấp tiếp theo trước khi mua kinh nghiệm hoặc đổi shop."
  },
  {
    id:"items", name:"Ghép trang bị", short:"Mảnh",
    rule:"Từ 2-5, giữ tối đa 2 mảnh trong kho được 100 điểm. Trừ 25 điểm cho mỗi mảnh dư. Chỉ tính khi có bằng chứng về trang bị.",
    test:r=>r.round>=25 && (r.parts.length || r.worn>0) && r.board>=2,
    score:r=>Math.max(0,100-25*Math.max(0,r.parts.length-2)),
    fact:r=>`${r.parts.length} mảnh trong kho · ${r.worn} món trên sân`,
    tip:r=>`Kho còn ${r.parts.length} mảnh. Trước vòng đấu tiếp theo, thử ghép một món cho tuyến trước hoặc tướng giữ đồ. Giữ lại cặp mảnh chủ lực nếu sắp đổi tướng.`,
    drill:"Kiểm tra kho ở 2-5 và 3-2. Tìm ít nhất một món dùng ngay khi còn từ 4 mảnh."
  },
  {
    id:"front", name:"Tuyến trước", short:"Đỡ đòn",
    rule:"Đếm tướng Đỡ Đòn và Đấu Sĩ đã nhận diện. Mốc tham khảo là 1 tướng ở cấp 3–5 và 2 tướng từ cấp 6. Chia số tướng có mặt cho mốc, tối đa 100.",
    test:r=>trusted(r) && num(r.front),
    score:r=>Math.min(100,100*r.front/(r.level>=6?2:1)),
    fact:r=>`${r.front}/${r.level>=6?2:1} tướng chống chịu`,
    tip:r=>`Ở cấp ${r.level}, thử thay một tướng hỗ trợ ít tác dụng bằng Đỡ Đòn hoặc Đấu Sĩ. Ưu tiên quân 2 sao có thể cầm đồ thủ.`,
    drill:"Trước khi thêm sát thương ở cấp 6, kiểm tra xem hai quân tuyến trước đã đủ cứng chưa."
  },
  {
    id:"stars", name:"Nâng sao", short:"Sao",
    rule:"Từ 3-1, mốc luyện tập là nâng tối thiểu một nửa số tướng nhận diện lên 2 sao. Điểm bằng phần trăm hoàn thành mốc.",
    test:r=>r.round>=31 && trusted(r) && num(r.upgraded) && r.units.every(u=>u.stars>0) &&
      new Set(r.units.map(u=>u.id)).size===r.units.length,
    score:r=>Math.min(100,100*r.upgraded/Math.ceil(r.units.length/2)),
    fact:r=>`${r.upgraded}/${r.units.length} tướng đạt 2★ trở lên`,
    tip:r=>`Còn ${Math.ceil(r.units.length/2)-r.upgraded} quân cần nâng để đạt mốc luyện tập. Giữ các đôi đang dùng trên sân trước khi mua tướng cho khung cuối trận.`,
    drill:"Đầu giai đoạn 3, so lại các đôi và ưu tiên nâng tướng đang cầm đồ."
  },
  {
    id:"plan", name:"Khớp giáo án", short:"Khung",
    rule:"Tỷ lệ tướng của khung đúng cấp đã có trên sân. Chỉ tính khi ghim bài và nhận diện được ít nhất 80% quân trên sân. Xoay bài hợp lý vẫn có thể làm chỉ số này giảm.",
    test:r=>trusted(r) && r.guide && num(r.matched) && r.needed>0,
    score:r=>Math.min(100,100*r.matched/r.needed),
    fact:r=>`${r.matched}/${r.needed} quân trùng khung cấp ${r.level}`,
    tip:r=>r.pivot ? r.advice : `Thiếu ${r.needed-r.matched} quân so với khung cấp ${r.level}. So sánh lại bài đang ghim với các quân 2 sao và đồ đã ghép trước khi chi thêm vàng.`,
    drill:"Nếu thiếu quá nửa khung trong hai vòng, so thêm một bài giữ được nhiều tướng đang có."
  }
];

export function analyzeMatch(game) {
  const rounds=game.rounds.filter(r=>r.samples>=2 && r.round>=21 && (game.trial || ![4,7].includes(r.round%10)));
  const scores=metrics.map(m=>{
    const data=rounds.filter((r,i)=>m.test(r,game,rounds[i-1])).map(r=>({
      round:r.round,value:Math.round(m.score(r)),detail:m.fact(r),row:r
    }));
    const score=data.length>=3 ? avg(data.map(s=>s.value)) : null;
    const weakest=data.reduce((a,v)=>a&&a.value<=v.value?a:v,null);
    const strong=data.filter(r=>r.value>=90).length;
    return {...m,data,score,grade:tierOf(score),weakest,strong};
  });
  const rated=scores.filter(m=>m.score!=null).sort((a,b)=>a.score-b.score);
  const overall=rated.length>=3 ? avg(rated.map(m=>m.score)) : null;
  return {scores,rated,overall,grade:tierOf(overall),rounds,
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
  if(m.id==="front"){
    const tank=waiting.find(u=>/Tank|Fighter/.test(db.units[u.id].role));
    if(tank)return `Hàng chờ có ${name(tank)}. Thử đưa lên tuyến đầu trước khi roll tìm thêm tướng chống chịu. Ưu tiên giữ các quân đã có đồ và mốc hệ đang kích hoạt.`;
  }
  if(m.id==="plan"){
    const onBench=waiting.filter(u=>r.missing?.includes(u.id));
    if(onBench.length)return `Đã có ${onBench.slice(0,3).map(name).join(", ")} ở hàng chờ. So cấp sao và mốc hệ khi thay quân trước khi tốn vàng tìm thêm tướng.`;
    if(!r.pivot){
      const missing=(r.missing??[]).map(id=>db.units[id]?.n).filter(Boolean);
      if(missing.length)return `Chưa thấy ${missing.slice(0,3).join(", ")} trên sân. Nếu quân đang giữ đồ mạnh hơn, giữ nguyên đến khi có tướng thay thế đủ sao.`;
    }
  }
  if(m.id==="stars"){
    const pairs=units.filter(u=>u.stars===1 && waiting.some(v=>v.id===u.id && v.stars===1));
    const pair=pairs.sort((a,b)=>b.items.length-a.items.length)[0];
    if(pair)return `Sân và hàng chờ cùng có ${name(pair)} 1★. Giữ đôi này, chỉ cần thêm một bản để nâng 2★. Ưu tiên trước các quân chưa dùng đến.`;
  }
  if(m.id==="items"){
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
  return m.tip(r);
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
