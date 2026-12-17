import assert from "node:assert/strict";
import {ledger,totals,interest,correctionError,promotions} from "../App/www/round-ledger.js";
import {analyzeMatch,explainTier} from "../App/www/match-analysis.js";

const trace=(...values)=>values.map((gold,second)=>({second,gold}));
const unit=(id,stars,inferred=false)=>({id,stars,inferred,items:[]});
const row=(round,extra={})=>({round,samples:5,units:[unit("a",2),unit("b",1),unit("c",1)],
  board:3,level:3,upgraded:1,front:1,damageUnits:2,parts:[],waiting:[],upgrades:[],...extra});
const game={rounds:[
  row(21,{balances:trace(12,10,18,11,13),hpPercent:100}),
  row(22,{carryGold:13,balances:trace(20,15,18),hpPercent:95}),
  row(23,{balances:[...trace(18,12),{second:20,gold:40,gap:true},{second:22,gold:38}],hpPercent:90}),
  row(25,{gold:30,hpPercent:83}),
  row(26,{balances:trace(11),walletChecks:4,hpPercent:72}),
  row(31,{balances:trace(33),walletChecks:1,hpPercent:60}),
  row(32,{gold:21,hpPercent:55,correction:{remaining:0}})
]};
const [a,b,c,d,e,f,last]=ledger(game);
assert.deepEqual([a.received,a.spent,a.start,a.closing],[10,9,12,13]);
assert.deepEqual([b.received,b.spent,b.start,b.closing],[10,5,13,18]);
assert.deepEqual([c.received,c.spent,c.gaps,c.loss],[0,8,1,7]);
assert.deepEqual([d.start,d.received,d.spent,d.closing,d.held],[null,null,null,30,3]);
assert.deepEqual([e.received,e.spent,e.loss],[0,0,null]);
assert.equal(f.spent,null);
assert.equal(last.remaining,0);
assert.deepEqual(totals([a,b,c,d,e,f]),{received:20,spent:22,count:4,confirmed:0,partial:1});
assert.equal(totals([d]).received,null);
assert.equal(interest(null),null);
assert.equal(interest(57),5);
assert.equal(interest(92,7),7);
assert.equal(interest(51,0),0);
assert.equal(interest(112,10),10);
const corrected=structuredClone(game);
const fix={opening:13,received:20,spent:15,closing:18,limit:0,paid:0,remaining:89};
assert.equal(correctionError(fix),"");
assert.ok(correctionError({...fix,received:90}));
assert.ok(correctionError({opening:5}));
assert.ok(correctionError({remaining:101}));
corrected.rounds[1].correction=fix;
corrected.rounds[4].correction={limit:7};
const result=ledger(corrected);
assert.deepEqual(result.map(v=>v.limit),[5,0,0,0,7,7,7]);
assert.equal(result[1].received,20);
assert.equal(result[1].trace[1].gold,15);
assert.equal(result[1].paid,0);
assert.equal(result[1].loss,6);
assert.equal(result[2].held,0);
assert(!analyzeMatch(corrected).scores.find(m=>m.id==="economy").data.some(d=>d.round===22));
assert.equal(ledger({...game,trial:true})[1].held,null);
const up=row(31,{waiting:[unit("b",1),unit("x",3)],starEvents:[{id:"a",stars:2},{id:"b",stars:2},{id:"x",stars:3}]});
assert.deepEqual(promotions(up).map(v=>[v.location,v.verified]),[["field",true],["unknown",false],["bench",true]]);
assert.equal(promotions(row(31,{units:[unit("x",2,true)],starEvents:[{id:"x",stars:2}]}))[0].verified,false);
assert.equal(promotions(row(31,{upgrades:["a"]}))[0].verified,false);
assert.match(explainTier(66,[100,98,0]),/60 đến 74/);
assert.match(explainTier(66,[100,98,0]),/9 điểm/);
assert.match(explainTier(95,[90,100]),/Tier S/);
for(const s of analyzeMatch(game).scores)for(const sample of s.data){
  assert(sample.why?.length>20);
  assert(!/undefined|NaN|null/.test(sample.why+sample.detail));
}
console.log("Round accounting, manual reconciliation, HP intervals, promotions and tier arithmetic passed");
