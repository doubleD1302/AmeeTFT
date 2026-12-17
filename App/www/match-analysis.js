// Targets for practice, not a ladder percentile. Compare only adjacent
// observations. Never reconstruct an earlier decision from the final board.
import {ledger,health,roundText,interest} from "./round-ledger.js";
import {activeTraits} from "./core.js";
export {health,roundText};
const grades=[[90,"S"],[75,"A"],[60,"B"],[40,"C"],[0,"D"]];
export const tierOf=n=>n==null?"—":grades.find(([cut])=>n>=cut)?.[1]??"—";
export function explainTier(score,values,unit="vòng"){
  if(score==null)return "Chưa có đủ dữ liệu để xếp hạng.";
  const total=values.reduce((sum,n)=>sum+n,0);
  const index=grades.findIndex(([,grade])=>grade===tierOf(score));
  const [min,grade]=grades[index],higher=grades[index-1];
  const range=higher?`từ ${min} đến ${higher[0]-1}`:"từ 90 đến 100";
  return `${total} điểm qua ${values.length} ${unit} cho điểm trung bình ${score}/100 sau khi làm tròn. Tier ${grade} nằm trong khoảng ${range} điểm.${higher?` Cần thêm ${higher[0]-score} điểm trung bình để lên ${higher[1]}.`:""}`;
}
const num = Number.isFinite;
const avg = ns => ns.length ? Math.round(ns.reduce((a,b)=>a+b,0)/ns.length) : null;
const cap = n => Math.round(Math.max(0,Math.min(100,n)));
export const focusKey = id => ({front:"board",stars:"tempo",plan:"flex"})[id]??id;
const trusted = r => r?.samples>=2 && r.board>=3 && r.level>=3 && r.board>=r.level-1 &&
  r.board<=r.level+1 && r.units.length>=Math.ceil(.8*r.board);
const frontGoal=r=>r.level>=6?2:1;
const threshold=r=>r.round<25?10:r.round<32?20:r.round<35?30:40;
const pressure=r=>r.round<30?6:r.round<40?8:r.round<50?10:12;
const report=(value,detail,tip,why)=>({value:cap(value),detail,tip,why});
const isFull=r=>num(r.board)&&r.level>=3&&r.board+(r.units.some(u=>u.id==="DA_BaronNashor19")?1:0)>=r.level;
function power(r,prev,book){
  if(!prev)return [];
  const changes=[];
  if(book.stars.some(x=>x.location==="field"&&x.verified))changes.push("tướng trên sân lên sao");
  else if(trusted(r) && trusted(prev) && num(prev.upgraded) && r.upgraded>prev.upgraded)
    changes.push("có thêm quân từ 2★ trên sân");
  if(num(r.worn)&&num(prev.worn)&&r.worn>prev.worn)changes.push("thêm đồ hoàn chỉnh");
  if(r.level>prev.level && prev.level>0 && isFull(r))changes.push("lên cấp và dùng đủ ô");
  if(trusted(r)&&trusted(prev)&&prev.front<frontGoal(prev)&&r.front>prev.front)changes.push("gia cố tuyến trước");
  return changes;
}
const metrics=[
  {
    id:"economy",name:"Eco",label:"Quản lý lợi tức",
    rule:"Từ 2-1 đến 4-1, so số mốc lãi giữ được với mục tiêu 10/20/30/40 vàng từ 2-1/2-5/3-2/3-5. Bỏ vòng vừa nâng cấp, nâng sao, mất máu nặng hoặc còn dưới 35% máu. Mỗi mốc lãi bị mất khi chi mà chưa thấy sân mạnh lên trừ 10 điểm.",
    assess({r,prev,g,priorLoss,gains,book}){
      if(g.trial || r.round>41 || !num(book.closing) || !book.limit || book.hp!=null && book.hp<35 ||
        book.stars.length || prev?.level>0 && r.level>prev.level || priorLoss>=pressure(r))return;
      const target=threshold(r),cash=book.held;
      const lost=gains.length || book.gaps || !trusted(prev) || !trusted(r) ? 0:Math.max(0,interest(book.peak??book.closing,book.limit)-cash);
      const base=Math.min(100,100*cash/(target/10));
      const next=Math.min(book.limit*10,(cash+1)*10);
      const tip=next>book.closing?`Để lên mốc ${next} vàng, bạn cần thêm ${next-book.closing} vàng. Nếu chưa thể đưa một quân mạnh hơn lên sân, hãy giữ số tiền này trước khi đổi shop. Nếu còn ít máu, hãy ưu tiên nâng sân để sống qua vòng tới.`:
        "Bạn đã giữ đủ vàng cho mức lãi cao nhất theo luật đang chọn. Nếu sân yếu, hãy cân nhắc dùng phần vàng vượt mốc cho một nâng cấp cụ thể.";
      return report(base-10*lost,`Còn ${book.closing} vàng, giữ được ${cash} vàng lãi dự kiến.`,tip,
        `Mốc luyện vòng này là ${target} vàng, tương ứng ${target/10} vàng lãi. Mức lãi dự kiến đạt ${cash}/${target/10} mục tiêu, được ${Math.round(base)} điểm trước khi điều chỉnh.${lost?` Ví từng có ${book.peak} vàng. Mức lãi giảm ${lost} mà chưa ghi nhận nâng cấp trên sân, nên trừ ${lost*10} điểm.`:""}`);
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
      const tip=gearLost?`Trong ${used.length} món ở vòng trước, Amee chỉ nhận diện lại ${reused} món trên sân. Kiểm tra kho và hàng chờ. Nếu bạn định bán tướng đang cầm đồ, hãy chọn sẵn người nhận và chuyển đồ ngay sau khi bán.`:
        "Trước khi đổi cả dàn, thử thay vị trí yếu nhất bằng một quân dự bị. Giữ người cầm đồ đến khi có quân thay đủ mạnh rồi so lại số máu mất.";
      const breakdown=[`phản ứng ${response?100:0} điểm`,keep!=null?`giữ tướng đã nâng và trang bị ${keep} điểm`:"",impact||num(loss)?`kết quả ${impact?100:0} điểm`:""].filter(Boolean);
      return {...report(avg(criteria),desc,tip,
        `So với vòng ${roundText(prev.round)}, ${breakdown.join(", ")}. Amee lấy trung bình ${criteria.length} phần này.${num(loss)?` Sau khi đánh, lượng máu giảm ${loss} điểm phần trăm.`:""}`),gearLost};
    },
    drill:"Chuẩn bị một hướng có thể dùng lại đồ và ít nhất một tướng 2★. So sức mạnh hai sân trước khi đổi."
  },
  {
    id:"def",name:"Def máu",label:"Hạn chế sát thương",
    rule:"So phần trăm máu Linh Thú đầu vòng với mốc kế tiếp sau giao tranh. Giữ nguyên máu được 100 điểm. Mất 6/8/10/12 điểm % tại giai đoạn 2/3/4/5+ còn 50 điểm, gấp đôi còn 0. Bỏ khoảng trống, hồi máu và chênh lệch trên 35 điểm %. Chuỗi thua chủ động cũng có thể làm điểm giảm.",
    assess({r,g,book,loss}){
      if(g.trial||loss==null)return;
      return report(100-50*loss/pressure(r),`Máu ${book.hp}% → ${book.remaining}% sau giao tranh.`,
        r.parts.length>=4?`Bạn còn ${r.parts.length} mảnh. Nếu hàng đầu gục trước lần tung chiêu đầu của chủ lực, hãy thử ghép một món chống chịu trước khi đổi shop.`:
        book.closing>=40?`Ví còn ${book.closing} vàng. Nếu bạn vừa thua đậm và có đôi tướng đang dùng, hãy cân nhắc giảm một mốc lãi để tìm bản thứ ba. Đừng tiếp tục roll khi đã nâng được quân đó.`:
        "Hãy xem lại mục tiêu mà chủ lực đánh đầu tiên. Khi muốn giữ chuỗi thua, xếp hai nguồn sát thương cùng phía để cố hạ ít nhất một tướng địch sớm hơn.",
        `Ở giai đoạn ${Math.floor(r.round/10)}, mất ${pressure(r)} điểm phần trăm máu sẽ bị trừ 50 điểm. Vòng này mất ${loss}, nên điểm là 100 − 50 × ${loss}/${pressure(r)}, thấp nhất là 0. Chỉ số này đo thiệt hại sau giao tranh. Đánh chuỗi thua có chủ đích cũng có thể làm điểm giảm.`);
    },
    drill:"Sau mỗi lần thua nặng, đổi một yếu tố rồi so lượng máu mất ở vòng kế tiếp. Nếu đang đánh chuỗi thua, tập thua sát nút."
  },
  {
    id:"tempo",name:"Tempo",label:"Đổi vàng lấy sức mạnh",
    rule:"Xét khi lên cấp, tổng các lần ví giảm từ 10 vàng hoặc vừa thua nặng. Có thêm quân từ 2 sao, thêm đồ, lên cấp dùng đủ ô hoặc bổ sung chống chịu được 100. Nếu chưa thấy nâng cấp, giữ nguyên máu hoặc mất ít máu hơn được 75. Mất dưới ngưỡng thua nặng được 50, còn lại 0.",
    assess({r,prev,gains,loss,priorLoss,book}){
      if(!trusted(r)||!trusted(prev))return;
      const spend=book.spent??0;
      const level=r.level>prev.level;
      if(spend<10 && !level && !(priorLoss>=pressure(prev)))return;
      const event=level?`Lên cấp ${r.level}`:spend>=10?`${book.entered?"Đã chi":"Ví giảm tổng cộng"} ${spend} vàng`:"Sau vòng thua nặng";
      if(!gains.length && !num(loss))return;
      const score=gains.length?100:loss===0 || num(loss)&&num(priorLoss)&&loss<priorLoss?75:num(loss)&&loss<pressure(r)?50:0;
      return report(score,`${event} · ${gains.join(", ")||"Chưa thấy nâng cấp trên sân"}`,
        level&&!isFull(r)?`Đã lên cấp ${r.level} nhưng mới thấy ${r.board} quân. Chuẩn bị sẵn một quân bổ sung trước khi mua kinh nghiệm.`:
        "Trước lần đổi shop tiếp theo, hãy chọn quân sẽ được thay ngay nếu tìm thấy tướng cần mua. Nếu chỉ mua thêm tướng để chờ cấp sau, giữ tiền đến khi có ô cho chúng.",
        gains.length?`So với ${roundText(prev.round)}, sân đã có thay đổi (${gains.join(", ")}). Vòng này đạt mốc Tempo 100 điểm. Amee không thể xác định thay đổi đó đến từ khoản chi nào.`:
        `${num(loss)?`Máu giảm ${loss} điểm phần trăm${num(priorLoss)?` so với ${priorLoss} ở vòng trước`:""}.`:"Chưa thấy bạn dùng đủ ô sau khi lên cấp."} ${score===75?"Bạn đã giảm được thiệt hại hoặc giữ nguyên máu.":score===50?"Thiệt hại còn dưới ngưỡng thua nặng.":num(loss)?`Mức mất máu chạm hoặc vượt ngưỡng ${pressure(r)} điểm phần trăm của giai đoạn này.`:"Chưa có thông tin máu sau giao tranh."} Vòng này được ${score} điểm. Biến động của ví không cho biết tiền đã dùng vào việc gì.`);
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
        "So món đang dùng với kỹ năng của tướng cầm. Nếu bạn đang dùng tướng giữ hộ, chỉ chuyển đồ khi đã có người thay đủ mạnh.",
        `Hai vòng liên tiếp còn ${prev.parts.length} rồi ${r.parts.length} mảnh. Lấy số thấp hơn, bỏ qua 2 mảnh dự trữ, còn ${excess} mảnh vượt mốc. Điểm ghép đồ là ${timing}/100.${fit!=null?` Phần này chiếm 70%. 30% còn lại dựa vào ${r.gearFit}/${r.gearChecked} món khớp danh mục. Món ngoài danh mục vẫn có thể hữu ích trong ván này.`:" Chưa đủ thông tin để chấm món nào hợp tướng."}`);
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
        "Thử thêm một quân chống chịu để chủ lực có thời gian tung chiêu. Trước khi thay, kiểm tra xem bạn có mất mốc hệ quan trọng nào không.",
        `Dùng ô được ${full?40:0}/40 điểm. Tuyến trước có ${r.front} quân so với mốc ${front}, được ${Math.round(35*Math.min(1,r.front/front)*10)/10}/35 điểm. ${num(damage)?`Nguồn sát thương được ${damage?25:0}/25 điểm.`:"Thiếu dữ liệu sát thương nên quy đổi hai phần đã biết từ thang 75 sang thang 100."}${r.units.length<r.board?" Một số tướng chưa rõ tên nên điểm này có thể thấp hơn thực tế.":""}`);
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
  const journal=ledger(game);
  const books=new Map(journal.map(b=>[b.round,b]));
  const measured=game.rounds.filter(r=>r.samples>=2 && r.round>=21);
  const byCode=new Map(measured.map(r=>[r.round,r]));
  const rounds=measured.filter(r=>game.trial || ![4,7].includes(r.round%10));
  const windows=rounds.map(r=>{
    const digit=r.round%10;
    const prev=byCode.get(r.round-(digit===5&&!game.trial?2:digit===1?4:1));
    // Never attribute a PvE loss to the previous player combat.
    const book=books.get(r.round);
    return {r,prev,g:game,book,gains:power(r,prev,book),loss:book.loss,
      priorLoss:game.trial||digit===1?null:books.get(prev?.round)?.loss??null};
  });
  const scores=metrics.map(m=>{
    const data=windows.flatMap(w=>{
      const result=m.assess(w);
      return result?[{...result,round:w.r.round,row:w.r,book:w.book,prev:w.prev}]:[];
    });
    const min=m.min??3;
    const score=data.length>=min?avg(data.map(s=>s.value)):null;
    const weakest=data.reduce((a,v)=>a&&a.value<=v.value?a:v,null);
    return {...m,min,data,score,grade:tierOf(score),weakest,strong:data.filter(p=>p.value>=90).length};
  });
  const rated=scores.filter(m=>m.score!=null).sort((a,b)=>a.score-b.score);
  const overall=rated.length>=3?avg(rated.map(m=>m.score)):null;
  return {scores,rated,overall,grade:tierOf(overall),rounds,journal,luck:analyzeLuck(game.trial?[]:measured),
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

// Compare a same-role swap only with a complete roster, including emblems.
function compareBench(db,r,bench,units){
  if(units.length!==r.board || units.some(u=>!u.stars || u.id===bench.id) ||
    bench.id==="DA_BaronNashor19")return "";
  const role=id=>db.units[id].role.replace(/^(Attack|Magic|Hybrid)/,"").split("_")[0];
  const traits=team=>activeTraits(db,team.map(u=>({...u,u:u.id}))).filter(t=>t.on);
  const before=traits(units);
  const candidates=units.filter(u=>u.stars<bench.stars && u.items.length===0 && u.id!=="DA_BaronNashor19" &&
    role(u.id)===role(bench.id)).map(u=>{
      const after=traits(units.map(v=>v===u?bench:v));
      const lost=before.filter(t=>!after.some(v=>v.id===t.id && v.milestone>=t.milestone));
      return {u,lost};
    }).sort((a,b)=>a.lost.length-b.lost.length);
  if(!candidates.length)return "";
  const {u,lost}=candidates[0];
  const replaces=`${db.units[bench.id].n} ${bench.stars}★ đang ở hàng chờ. Trên sân, ${db.units[u.id].n} ${u.stars}★ cùng vai trò và chưa thấy cầm đồ.`;
  const cost=lost.map(t=>`${t.milestone} ${db.traits[t.id].n}`).join(", ");
  return replaces+(lost.length?` Theo các tướng và đồ đã nhận diện, đổi hai quân sẽ mất mốc ${cost}. Nếu chủ lực cần mốc này, hãy giữ nguyên và thử đổi một vị trí khác.`:
    " Với các tướng và đồ đã nhận diện, đổi hai quân vẫn giữ các mốc hệ đang kích hoạt. Hãy thử cách này trước khi dùng thêm vàng để đổi shop.")+
    (units.some(v=>v.inferred)?" Kiểm tra lại các tên có dấu hỏi trước khi áp dụng.":"");
}

// Use the equipment and bench seen in that round. A future purchase or an
// item from the final board cannot justify a recommendation for an earlier turn.
export function reviewAction(db,m,entry) {
  const r=entry?.row;
  if(!r)return "";
  const waiting=(r.waiting??[]).filter(u=>db.units[u.id]);
  const units=r.units.filter(u=>db.units[u.id]);
  const name=u=>db.units[u.id].n+(u.inferred?" (?)":"");
  const b=entry.book;
  if(entry.value>=90){
    if(m.id==="economy")return `Ở mốc ${b.closing} vàng, bạn có thể dùng ${b.closing%10+(Math.max(0,Math.floor(b.closing/10)-b.limit)*10)} vàng mà vẫn giữ mức lãi dự kiến ${b.held}. Hãy kiểm tra số dư này trước khi mua tướng dự bị.`;
    if(m.id==="def")return `Máu còn ${b.remaining}% sau vòng này. Khi xem lại, hãy so dàn chắn và người cầm đồ với vòng bạn mất nhiều máu nhất. Không thể xác định riêng tác dụng của cách xếp cờ từ thanh máu.`;
    return entry.why;
  }
  if(m.id==="economy" && b.loss!=null && b.loss>=pressure(r))
    return `Bạn còn ${b.closing} vàng và mất ${b.loss} điểm phần trăm máu ở vòng này. Dù Eco thấp, tích thêm vàng có thể khiến bạn thua đậm tiếp. Hãy ưu tiên một nâng cấp có thể dùng ngay. Chỉ quay lại giữ mốc ${(b.held+1)*10} vàng khi lượng máu mất đã giảm.`;
  if(m.id==="def" && b.remaining===0)return "Đây là vòng bị loại theo số máu bạn nhập. Hãy quay lại vòng liền trước để xem còn vàng, đồ hoặc tướng chờ nào có thể đưa lên sân sớm hơn.";
  if(m.id==="def" && b.remaining>0 && b.loss>0 && b.remaining<=b.loss*3){
    const turns=Math.ceil(b.remaining/b.loss)-1;
    return `Bạn còn ${b.remaining}% máu. Nếu mỗi lần thua lại mất đúng ${b.loss} điểm phần trăm, ${turns===0?"chỉ một lần thua nữa là hết máu":`bạn chỉ chịu thêm được ${turns} lần thua trước khi bị loại`}. ${b.closing>=10?`Đừng cố giữ nguyên ${b.closing} vàng nếu có thể nâng ngay một quân đang cầm đồ. Trước khi roll, kiểm tra những đôi có thể đưa lên sân.`:"Với ít thời gian để sửa sân, hãy trinh sát đối thủ có thể gặp. Chuyển chủ lực khỏi phía dễ bị tiếp cận và ghép nốt món dùng được ngay."}`;
  }
  if(["def","tempo"].includes(m.id) && trusted(r) && !entry.gearLost){
    const reserve=waiting.find(u=>b.stars.some(e=>e.id===u.id && e.location==="bench"&&e.verified));
    if(reserve){
      const alternative=compareBench(db,r,reserve,units);
      if(alternative)return alternative;
    }
  }
  if((m.id==="board"||m.id==="def") && trusted(r) && r.front<frontGoal(r)){
    const tank=waiting.find(u=>/Tank|Fighter/.test(db.units[u.id].role));
    if(tank)return `Ở cấp ${r.level}, Amee nhận diện ${r.front} quân chống chịu trên sân. ${tank.inferred?"Nếu đúng là "+name(tank)+" trên hàng chờ, hãy thử đưa tướng này lên tuyến đầu.":"Bạn có sẵn "+name(tank)+" trên hàng chờ. Hãy thử đưa tướng này lên tuyến đầu."} ${isFull(r)?"Trước khi thay, kiểm tra tướng nào chưa cầm đồ và có thể rút ra mà không mất mốc hệ.":"Kiểm tra ô còn trống trước khi bỏ vàng tìm tướng khác."}`;
  }
  if(m.id==="flex" && !entry.gearLost){
    const lost=entry.prev.units.filter(u=>u.stars>=2 && db.units[u.id] && !units.some(v=>v.id===u.id));
    if(lost.length)return `So với ${roundText(entry.prev.round)}, Amee không còn nhận diện ${lost.map(u=>name(u)+" "+u.stars+"★").join(", ")} trên sân. Nếu bạn đang đổi bài, hãy giữ quân cũ ở hàng chờ trong lúc thử khung mới. Chỉ bán khi đã có người giữ đồ và kiểm tra xong mốc hệ.`;
    const onBench=waiting.filter(u=>r.missing?.includes(u.id));
    if(onBench.length)return `Đã có ${onBench.slice(0,3).map(name).join(", ")} ở hàng chờ. So cấp sao và mốc hệ khi thay quân trước khi tốn vàng tìm thêm tướng.`;
    const added=units.filter(u=>!entry.prev.units.some(before=>before.id===u.id));
    if(added.length)return `So với vòng trước, trên sân có thêm ${added.map(name).join(", ")}. Hãy thử đổi từng vị trí và kiểm tra lại mốc hệ sau mỗi lần thay. Nếu chỉ cần thêm chống chịu, giữ nguyên người cầm đồ sát thương trong lúc đổi dàn trước.`;
  }
  if(m.id==="tempo"){
    const pairs=units.filter(u=>u.stars===1 && waiting.some(v=>v.id===u.id && v.stars===1));
    const pair=pairs.sort((a,b)=>b.items.length-a.items.length)[0];
    if(pair)return `Amee nhận ra ${name(pair)} 1★ trên sân và một bản ở hàng chờ. Nếu đúng là một đôi, chỉ cần thêm một bản để lên 2★. Hãy cân nhắc lấy bản đó trước các tướng chưa có ô ra sân.${b.held>0?` Với số dư ${b.closing} vàng, dừng ở ${b.held*10} vàng sẽ giữ được mức lãi dự kiến ${b.held}.`:""}`;
    if(b.stars.some(e=>e.location==="bench"&&e.verified)){
      const upgrade=b.stars.find(e=>e.location==="bench"&&e.verified);
      return `${db.units[upgrade.id]?.n??"Một tướng"} đã lên ${upgrade.stars}★ nhưng vẫn ở hàng chờ lúc ghi nhận. So quân này với tướng cùng vai trò trên sân. Nếu thay vào mà vẫn giữ được mốc hệ chính, bạn có thể tăng sức mạnh ngay mà không cần đổi shop tiếp.`;
    }
    if(b.spent>=10 && num(b.loss))return `Sau khi ví giảm tổng cộng ${b.spent} vàng, máu đi từ ${b.hp}% xuống ${b.remaining}%. ${b.loss>=pressure(r)?"Trước lần chi tiếp, hãy kiểm tra xem có nâng cấp nào còn ở hàng chờ hoặc món nào chưa đưa lên sân.":"Bạn đã hạn chế được lượng máu mất. Nếu đang tích kinh nghiệm cho cấp sau thì chưa cần chi thêm để đuổi theo điểm Tempo."} Amee không có dữ liệu để tách tiền mua tướng, kinh nghiệm và đổi shop.`;
  }
  if((m.id==="items" || m.id==="def") && r.parts.length>=3){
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
          return `Bạn có thể dùng ${recipe} để ghép ${item.n} cho ${name(u)}.${held?" Tướng này đã cầm "+db.items[held].n+".":""} ${planned?"Đây là món trong giáo án bạn ghim ở vòng đó.":"Món này nằm trong nhóm đồ phổ biến của tướng."} Sau khi ghép, kho sẽ còn ${r.parts.length-(held?1:2)} mảnh. Nếu một trong hai mảnh đã dành cho chủ lực sắp ra sân, hãy kiểm tra phương án đó trước.`;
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
