const el=id=>document.getElementById(id)
let token='', animals=[],busy=false
async function api(path,body,method=body?'POST':'GET'){
 const r=await fetch('/api/'+path,{method,headers:{'Content-Type':'application/json',Authorization:'Bearer '+token},body:JSON.stringify(body)})
 const txt=await r.text()
 if(!r.ok)throw Error(path+' · HTTP '+r.status+' '+txt.slice(0,160))
 return txt?JSON.parse(txt):null
}
async function run(fn){
 if(busy)return
 busy=true
 el('msg').textContent='Запит…'
 try{await fn();el('msg').textContent=''}
 catch(e){el('msg').textContent=e.message;window.scrollTo(0,0)}
 finally{busy=false}
}
function rows(id,data,format){
 const box=el(id);box.textContent=data.length?'':'Записів немає'
 for(const obj of data){
  const [label,action,fn]=format(obj), row=document.createElement('article')
  row.textContent=label
  if(fn){const b=document.createElement('button');b.textContent=action;b.onclick=()=>run(fn);row.append(b)}
  box.append(row)
 }
}
function draw(){
 rows('animals',animals.filter(a=>a.name.toLowerCase().includes(el('search').value.toLowerCase())),a=>[
 '#'+a.id+' · '+a.name+' · '+a.species+(a.archived?' · архів':''),'Статистика',async()=>{
 const x=await api('monitoring/animals/'+a.id)
 alert(a.name+' · Вимірювань: '+x.count+'\nМін. / сер. / макс. °C: '+[x.min,x.average,x.max].map(n=>n??'—').join(' / ')+'\nВиконано вчасно, %: '+(x.onTimePercent??'—'))}])
}
async function refresh(){
 const [q,t,a,n,l]=await Promise.all(['monitoring/queue','tasks','animals','observations','admin/audit'].map(p=>api(p)))
 el('stats').textContent='Прострочено · '+q.overdue.length+'　 На підтвердженні · '+q.unconfirmed.length+'　 Сповіщення · '+q.alerts.length
 const update=path=>async()=>{await api(path,undefined,'PUT');await refresh()}
 rows('tasks',t,x=>['#'+x.id+' · '+x.title+' · '+(x.confirmedAt?'Підтверджено':x.done?'Виконано':'До '+new Date(x.dueAt).toLocaleString('uk-UA')),'Підтвердити',x.done&&!x.confirmedAt?update('tasks/'+x.id+'/confirm'):null])
 rows('alerts',q.alerts,x=>['Вольєр #'+x.enclosureId+' · '+x.message,'Закрити',update('alerts/'+x.id+'/resolve')])
 animals=a.reverse();draw()
 rows('notes',n.reverse(),x=>[x.author+' · Перебування #'+x.stayId+' · '+x.note])
 rows('log',l,x=>[x.actor+' · '+x.action+' · '+x.detail])
}
el('loginForm').onsubmit=e=>{e.preventDefault();run(async()=>{
 const x=await api('auth/login',{login:el('user').value,password:el('pass').value})
 el('pass').value=''
 if(x.user.role!=='admin')throw Error('Для огляду потрібен адміністратор')
 token=x.token;el('auth').hidden=true;el('desk').hidden=el('exit').hidden=false;await refresh()
})}
el('seed').onsubmit=e=>{e.preventDefault();run(async()=>{
 const login=el('vol').value, tag=Date.now().toString(36)
 const u=await api('admin/users',{login,password:el('pwd').value,role:'volunteer'})
 el('pwd').value=''
 const enc=await api('enclosures',{code:'A-'+tag,capacity:1})
 const s=await api('sensors',{enclosureId:enc.id,serial:'SC-'+tag})
 const a=await api('animals',{name:'Луна '+tag,species:'Собака'})
 const stay=await api('stays/move',{animalId:a.id,enclosureId:enc.id})
 const t=await api('tasks',{stayId:stay.id,title:'Перевірити воду · '+enc.code+' · '+a.name,assigneeId:u.id,dueAt:new Date(Date.now()+3600000).toISOString()})
 el('result').textContent='Завдання #'+t.id+' · '+login+' · Датчик #'+s.id+' · '+s.serial
 await refresh()
})}
el('search').oninput=draw
el('refresh').onclick=()=>run(refresh)
el('exit').onclick=async()=>{try{await api('auth/logout',{})}finally{location.reload()}}
