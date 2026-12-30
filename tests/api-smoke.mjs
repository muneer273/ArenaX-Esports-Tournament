import assert from 'node:assert/strict';
const base=process.env.BASE_URL||'http://127.0.0.1:5092';
let assertions=0;
async function call(path,method='GET',body,token,status=200){
 const res=await fetch(base+'/api'+path,{method,headers:{'Content-Type':'application/json',...(token?{Authorization:'Bearer '+token}:{})},body:body===undefined?undefined:JSON.stringify(body)});
 const json=await res.json().catch(()=>null);
 assert.equal(res.status,status,method+' '+path+' '+JSON.stringify(json));assertions++;return json;
}
const health=await call('/health');assert.equal(health.mode,'local');
let snap=await call('/snapshot');assert.equal(snap.teams.length,8);assert(snap.tournaments.length>=3);assert(!JSON.stringify(snap).includes('PasswordHash'));
const login=await call('/auth/login','POST',{email:'admin@arenax.test',password:'ArenaDemo123!'});const admin=login.token;assert.equal(login.user.role,'Admin');
const captain=(await call('/auth/login','POST',{email:'captain@arenax.test',password:'ArenaDemo123!'})).token;
await call('/auth/login','POST',{email:'captain@arenax.test',password:'wrong'},undefined,401);
await call('/tournaments','POST',{name:'No access',game:'Test',capacity:4,startAt:new Date(Date.now()+3600000).toISOString()},captain,403);
await call('/teams','POST',{name:'Test',tag:'!!',color:'#000000',region:'EU',players:['Player']},captain,400);
const newTeam=await call('/teams','POST',{name:'Test Squadron',tag:'TS',region:'EU',color:'#abcdef',players:['TestOne','TestTwo']},captain,201);
const edit={name:'Test Squadron 2',tag:'TS',region:'EU',color:'#abcdef',players:['TestOne','TestTwo']};
await call('/teams/'+newTeam.id,'PUT',edit,captain);
await call('/teams/'+snap.teams[1].id,'PUT',edit,captain,403);
const reg=(await call('/auth/register','POST',{name:'Test Captain',email:'new@arenax.test',password:'TestDemo123456!'}));assert.equal(reg.user.role,'Captain');
await call('/auth/register','POST',{name:'Test Captain',email:'new@arenax.test',password:'TestDemo123456!'},undefined,400);
const t=await call('/tournaments','POST',{name:'Integration Cup',game:'Test Arena',description:'Test',capacity:4,startAt:new Date(Date.now()+3600000).toISOString()},admin,201);
await call('/tournaments/'+t.id+'/start','POST',undefined,admin,400);
await call('/tournaments/'+t.id+'/entries','POST',{teamId:newTeam.id},captain);
await call('/tournaments/'+t.id+'/entries','POST',{teamId:snap.teams[1].id},captain,403);
await call('/tournaments/'+t.id+'/entries','POST',{teamId:newTeam.id},captain,400);
await call('/tournaments/'+t.id+'/entries/'+newTeam.id,'DELETE',undefined,captain);
for(const team of [newTeam,...snap.teams.slice(0,3)])await call('/tournaments/'+t.id+'/entries','POST',{teamId:team.id},admin);
await call('/tournaments/'+t.id+'/entries','POST',{teamId:snap.teams[4].id},admin,400);
await call('/tournaments/'+t.id+'/start','POST',undefined,admin);
await call('/tournaments/'+t.id+'/start','POST',undefined,admin,400);
snap=await call('/snapshot');let m=snap.matches.filter(m=>m.tournamentId===t.id);assert.equal(m.length,3);
let final=m.find(x=>x.round===2),first=m.filter(x=>x.round===1);
await call('/matches/'+final.id+'/result','POST',{scoreA:2,scoreB:0},admin,400);
await call('/matches/'+first[0].id+'/result','POST',{scoreA:2,scoreB:2},admin,400);
await call('/matches/'+first[0].id+'/result','POST',{scoreA:2,scoreB:0},captain,403);
// Verify SSE observes a mutation in a second connection.
const abort=new AbortController(),stream=await fetch(base+'/api/events',{signal:abort.signal});
const reader=stream.body.getReader();const initial=await reader.read();assert(new TextDecoder().decode(initial.value).includes('event: change'));
await call('/matches/'+first[0].id+'/result','POST',{scoreA:2,scoreB:0},admin);
let changed=false;const timeout=setTimeout(()=>abort.abort(),5000);
try{while(!changed){const chunk=await reader.read();if(chunk.done)break;changed=new TextDecoder().decode(chunk.value).includes('event: change')}}finally{clearTimeout(timeout);abort.abort()}
assert(changed,'SSE did not signal a mutation');
await call('/matches/'+first[0].id+'/result','POST',{scoreA:2,scoreB:0},admin,400);
await call('/matches/'+first[1].id+'/result','POST',{scoreA:0,scoreB:2},admin);
snap=await call('/snapshot');final=snap.matches.find(m=>m.id===final.id);assert(final.teamAId&&final.teamBId);
await call('/matches/'+final.id+'/result','POST',{scoreA:2,scoreB:1},admin);
snap=await call('/snapshot');const finished=snap.tournaments.find(x=>x.id===t.id);assert.equal(finished.status,'Completed');assert.equal(finished.championId,final.teamAId);
console.log('PASS: '+assertions+' HTTP status checks; bracket advancement, champion, RBAC, input validation, SSE and safe public response assertions.');
