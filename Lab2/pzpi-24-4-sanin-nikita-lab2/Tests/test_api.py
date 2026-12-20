import http.client,json,uuid
session=http.client.HTTPConnection('127.0.0.1',5080,timeout=10)
ids={};n=0
def call(m,r,status,data=None):
 global n
 session.request(m,'/api/'+r,None if data is None else json.dumps(data),{'Content-Type':'application/json'})
 res=session.getresponse()
 text=res.read().decode()
 print(m,r,res.status,text[:120])
 assert res.status==status,(text,status)
 n+=1
 if text:return json.loads(text)
key=uuid.uuid4().hex[:8]
def test(r,**body):
 item=call('POST',r,201,body)
 i=ids[r]=item['id']
 path=r+'/'+str(i)
 assert item==dict(body,id=i)
 assert item==call('GET',path,200)
 assert item in call('GET',r,200)
 assert item==call('PUT',path,200,body)
test('animals',name='Луна',species='кіт')
test('enclosures',code=key)
test('stays',animalId=ids['animals'],enclosureId=ids['enclosures'],start='2026-12-01T10:00:00Z',end=None)
test('observations',stayId=ids['stays'],note='Активна')
test('tasks',stayId=ids['stays'],title='Вода',done=False)
test('sensors',enclosureId=ids['enclosures'],serial=key)
data=dict(sensorId=ids['sensors'],measuredAt='2026-12-01T10:15:00Z',celsius=21.5)
test('readings',**data)
path='animals/'+str(ids['animals'])
call('PUT',path,200,dict(name='Луна II',species='кіт'))
assert call('GET',path,200)['name']=='Луна II'
call('POST','readings',409,data)
call('POST','readings',400,dict(data,celsius=100))
call('POST','animals',400,dict(name=' ',species='кіт'))
call('POST','stays',400,dict(animalId=1,enclosureId=1,start=data['measuredAt'],end=data['measuredAt']))
call('DELETE','enclosures/'+str(ids['enclosures']),409)
call('POST','tasks',409,dict(stayId=-1,title='Вода',done=True))
for r,i in reversed(ids.items()):
 call('DELETE',r+'/'+str(i),204)
 call('GET',r+'/'+str(i),404)
print(n,'passed')
