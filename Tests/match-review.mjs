import assert from "node:assert/strict";
import {readFileSync} from "node:fs";
import {analyzeMatch,compareMatches,tierOf,reviewAction,weakWindow} from "../App/www/match-analysis.js";
const db=JSON.parse(readFileSync("App/www/data/catalog.json","utf8"));
const guide=db.comps.find(g=>g.id==="431000");
const rod="DA_Component_NeedlesslyLargeRod";
const unit=id=>({id,items:[],stars:1});
const units=["DA_Ashe19","DA_Yorick19","DA_Annie19","DA_Lulu19","DA_Taric19","DA_Zac19"].map(unit);
function game(options={},codes=[32,33,35,36]){
  return {id:"new",patch:"19.2",trial:false,rounds:codes.map(round=>({
    round,samples:4,units,guide:guide.id,level:6,target:6,gold:30,board:6,front:2,upgraded:3,
    parts:[],worn:1,upgrades:[],matched:6,needed:6,...options
  }))};
}
const metric=(g,id)=>analyzeMatch(g).scores.find(m=>m.id===id);
assert.deepEqual([null,0,39,40,59,60,74,75,89,90,100].map(tierOf),["—","D","D","C","C","B","B","A","A","S","S"]);
assert.equal(analyzeMatch(game()).overall,100);
assert.equal(analyzeMatch(game({samples:1})).rated.length,0);
assert.equal(analyzeMatch(game({},[13,14,24,27,31,32,34,37])).rated.length,0);
assert.equal(analyzeMatch(game({guide:"",units:[]})).overall,null);
assert.equal(analyzeMatch(game({guide:"",units:[]})).rated.length,2);
assert.equal(metric(game({units:units.slice(0,4)}),"front").score,null);
assert.equal(metric(game({units:units.slice(0,5)}),"front").score,100);
assert.equal(metric(game({units:units.map(()=>units[0])}),"stars").score,null);
assert.equal(metric(game({units:units.map(u=>({...u,stars:0}))}),"stars").score,null);
assert.equal(metric(game({gold:null}),"economy").score,null);
assert.equal(metric(game({gold:0}),"economy").score,0);
assert.equal(metric(game({gold:0,upgrades:["DA_Ashe19"]}),"economy").score,null);
assert.equal(metric({...game(),trial:true},"economy").score,null);
assert.equal(metric(game({target:7}),"tempo").score,50);
assert.equal(metric(game({matched:3}),"plan").score,50);
const poor=game({parts:[rod,rod,rod,rod],front:0,upgraded:0,matched:3,
  missing:["DA_Amumu19"],waiting:[unit("DA_Amumu19"),unit("DA_Ashe19")]});
function advice(g,id){
  const m=metric(g,id);
  return reviewAction(db,m,m.weakest);
}
assert.match(advice(poor,"items"),/Lulu/);
assert.doesNotMatch(advice(game({parts:[rod]}),"items"),/Lulu/);
assert.match(advice(poor,"front"),/Amumu/);
assert.match(advice(poor,"stars"),/Ashe/);
assert.match(advice(poor,"plan"),/Amumu/);
const recovery=game({front:0});
recovery.rounds[2].front=2;
const span=weakWindow(metric(recovery,"front"));
assert.deepEqual([span.first.round,span.last.round,span.recovery.round],[32,33,35]);
assert.equal(weakWindow(metric(game({front:0},[22,26,31,35]),"front")),null);
const history=[game(),{...poor,id:"chosen"},{...poor,patch:"19.1"},{...poor,trial:true},...Array(7).fill(poor)];
assert.deepEqual(compareMatches(history[1],history).front,{baseline:0,n:5,low:5});
assert.equal(compareMatches(history.at(-1),history.slice(-1)).stars.n,0);
console.log("Report grading, sample quality, decisions and trends passed");
