import assert from "node:assert/strict";
import {readFileSync} from "node:fs";
import {analyzeMatch,compareMatches,tierOf,reviewAction,weakWindow,health,focusKey} from "../App/www/match-analysis.js";
const db=JSON.parse(readFileSync("App/www/data/catalog.json","utf8"));
const guide=db.comps.find(g=>g.id==="431000");
const rod="DA_Component_NeedlesslyLargeRod";
const unit=id=>({id,items:[],stars:1});
const units=["DA_Ashe19","DA_Yorick19","DA_Annie19","DA_Lulu19","DA_Taric19","DA_Zac19"].map(unit);
units[0].items=["DA_Deathblade"];
function game(options={},codes=[31,32,33,35,36,37]){
  return {id:"new",patch:"19.2",trial:false,rounds:codes.map(round=>({
    round,samples:4,units,guide:guide.id,level:6,target:6,gold:40,board:6,front:2,upgraded:3,
    parts:[],worn:1,upgrades:[],matched:6,needed:6,...options
  }))};
}
const metric=(g,id)=>analyzeMatch(g).scores.find(m=>m.id===id);
function advice(g,id){
  const m=metric(g,id);
  return reviewAction(db,m,m.weakest);
}
assert.deepEqual([null,0,39,40,59,60,74,75,89,90,100].map(tierOf),["—","D","D","C","C","B","B","A","A","S","S"]);
assert.equal(analyzeMatch(game()).overall,100);
assert.equal(analyzeMatch(game({samples:1})).rated.length,0);
assert.equal(analyzeMatch(game({},[13,14,24,27,31,32,34,37])).rated.length,0);
assert.equal(analyzeMatch(game({guide:"",units:[]})).overall,null);
assert.equal(analyzeMatch(game({guide:"",units:[]})).rated.length,2);
assert.equal(metric(game({units:units.slice(0,4)}),"board").score,null);
assert.equal(metric(game({units:units.slice(0,5)}),"board").score,100);
assert.equal(metric(game({gold:null}),"economy").score,null);
assert.equal(metric(game({gold:0}),"economy").score,0);
assert.equal(metric(game({gold:0,upgrades:["DA_Ashe19"]}),"economy").score,null);
assert.equal(metric(game({gold:0,hpPercent:27}),"economy").score,null);
assert.equal(metric(game({gold:29},[32,33,35]),"economy").score,61);
assert.equal(metric(game({gold:29,goldPeak:41},[32,33,35]),"economy").score,41);
for(const key of ["economy","def"])assert.equal(metric({...game({hpPercent:100}),trial:true},key).score,null);
assert.equal(metric(game({target:9,matched:0}),"tempo").score,null);
assert.equal(metric(game({matched:0,hpPercent:100}),"flex").score,null);
assert.equal(metric(game({matched:0,guide:""}),"flex").score,null);
assert.equal(focusKey("plan"),"flex");
assert.equal(metric(game(),"def").score,null);
assert.equal(metric(game({hpPercent:90}),"def").score,100);
assert.equal(health({hpPercent:82,hpCorrection:78}),78);
assert.equal(health({hpPercent:82,hpCorrection:null}),82);
assert.equal(health({hpPercent:0}),null);
const hp=game();
hp.rounds.forEach((r,i)=>{r.hpPercent=[100,92,84,76,68,60][i]});
assert.equal(metric(hp,"def").score,50);
assert.equal(metric(hp,"flex").score,33);
const adapted=structuredClone(hp);
adapted.rounds.forEach((r,i)=>{
  if(i%2)r.units=[...units.slice(0,4),unit("DA_Ziggs19"),unit("DA_Syndra19")];
  r.worn=1+i;
});
assert.equal(metric(adapted,"flex").score,100);
assert.equal(metric(adapted,"tempo").score,100);
const transfer=structuredClone(adapted);
for(const row of transfer.rounds)row.worn=1;
transfer.rounds[1].units=structuredClone(transfer.rounds[1].units);
transfer.rounds[1].units[4].items=transfer.rounds[1].units[0].items.splice(0);
const moved=metric(transfer,"flex").data[0];
assert.match(moved.detail,/Dùng lại 1\/1 món/);
transfer.rounds[1].units[4].items=["DA_GargoyleStoneplate"];
assert.equal(metric(transfer,"flex").data[0].gearLost,true);
hp.rounds[1].hpCorrection=98;
assert.equal(metric(hp,"def").data[0].value,88);
const gaps=game({},[21,23,26,31,32,33]);
gaps.rounds.forEach((r,i)=>r.hpPercent=[90,85,61,55,70,12][i]);
assert.equal(metric(gaps,"def").data.length,0);
const poor=game({parts:[rod,rod,rod,rod],front:0,damageUnits:0,upgraded:0,matched:3,
  missing:["DA_Amumu19"],waiting:[unit("DA_Amumu19"),unit("DA_Ashe19")]});
assert.match(advice(poor,"items"),/Lulu/);
assert.doesNotMatch(advice(game({parts:[rod]}),"items"),/Lulu/);
assert.match(advice(poor,"board"),/Amumu/);
assert.equal(metric(game({gearChecked:2,gearFit:1}),"items").score,85);
const recovery=structuredClone(poor);
recovery.rounds[2].front=2;
recovery.rounds[2].damageUnits=1;
const span=weakWindow(metric(recovery,"board"));
assert.deepEqual([span.first.round,span.last.round,span.recovery.round],[31,32,33]);
assert.equal(weakWindow(metric(game({front:0,damageUnits:0},[22,26,31,35]),"board")),null);
const history=[game(),{...poor,id:"chosen"},{...poor,patch:"19.1"},{...poor,trial:true},...Array(7).fill(poor)];
assert.deepEqual(compareMatches(history[1],history).board,{baseline:40,n:5,low:5});
assert.equal(compareMatches(history.at(-1),history.slice(-1)).tempo.n,0);
const shop={shops:1,shopSlots:5,shopHits:1,shopExpected:1,shopVariance:.8};
for(const [hits,grade] of [[0,"D"],[1,"B"],[3,"S"]]){
  const result=analyzeMatch(game({...shop,shopHits:hits}));
  assert.equal(result.luck.grade,grade);
  assert.equal(result.overall,100);
  assert(!result.rated.some(m=>m.id==="luck"));
}
assert.equal(analyzeMatch(game(shop,[31,32])).luck.grade,"—");
assert.equal(analyzeMatch({...game(shop),trial:true}).luck.grade,"—");
assert.equal(analyzeMatch(game()).luck.grade,"—");
console.log("Verified six skills, HP gaps, adaptation, luck separation, archive compatibility and trends");
