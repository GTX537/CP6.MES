"""Run against an isolated local MES demo instance. Persists traceable test data."""
import json, urllib.request, urllib.error, http.cookiejar, uuid
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
password=Path('.local/login').read_text().strip()
class Client:
    def __init__(self,site='alpha',name='admin',pwd=password):
        self.http=urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
        if site:self.call('access/login',dict(tenant=site,name=name,password=pwd))
    def call(self,path,data=None,expected=(200,204),status=False):
        req=urllib.request.Request('http://127.0.0.1:5310/api/'+path,data=json.dumps(data).encode() if data is not None else None,headers={'Content-Type':'application/json'})
        try:r=self.http.open(req,timeout=25)
        except urllib.error.HTTPError as e:r=e
        body=r.read()
        assert r.status in expected,(path,r.status,body[:220])
        return r.status if status else json.loads(body) if body else None
if __name__=='__main__':
    Client(None).call('orders',expected=[401])
    a=Client()
    print(a.call('access/me'))
    print(len(a.call('access/team')['members']))
    host=Client('host','host')
    key='t'+uuid.uuid4().hex[:8]
    host.call('access/sites',dict(name=key,password=password))
    site=next(x for x in host.call('access/sites') if x['name']==key)
    team=Client(key)
    assert len(team.call('access/team')['members'])==1
    team.call('access/roles',dict(name='Leader',permissions=['Mes.Execute']))
    info=dict(name='jane',role='Leader',active=True)
    team.call('access/users',dict(**info,password=password))
    jane=Client(key,'jane')
    assert jane.call('access/me')['permissions']==['Mes.Execute']
    team.call('access/roles',dict(name='Leader',permissions=['Mes.Quality']))
    assert jane.call('access/me')['permissions']==['Mes.Quality']
    team.call('access/users',dict(info,active=False))
    jane.call('access/me',expected=[401])
    host.call('access/status',dict(id=site['id'],active=False))
    team.call('access/me',expected=[401])
    host.call('access/status',dict(id=site['id'],active=True))
    assert len(a.call('access/team')['members'])==4
    print('PASS tenant creation, deactivation, role change and user revocation')
    op=Client(name='operator')
    qa=Client(name='inspector')
    reader=Client(name='viewer')
    other=Client('beta')
    a.call('access/sites',expected=[403])
    host.call('orders',expected=[403])
    from sample import load
    load(a)
    new=dict(route='R01',plan=100)
    reader.call('orders',new,[403])
    op.call('orders',new,[403])
    uid=a.call('orders',new)
    path='orders/'+uid+'/actions'
    def step(client,action,revision,expect=[204],**kw):
        return client.call(path,dict(action=action,revision=revision,**kw),expect,True)
    step(other,'Release',1,[404])
    step(a,'Release',1)
    step(op,'Start',2)
    step(op,'Pause',3,note='刀具调整')
    step(op,'Report',4,[422],good=5)
    step(op,'Resume',4)
    step(op,'Consume',5,material='AL',lot=key,qty=12.5)
    step(op,'Submit',6,[422])
    step(op,'Report',6,[422],good=101)
    with ThreadPoolExecutor(2) as pool:
        statuses=list(pool.map(lambda client:step(client,'Report',6,[204,409],good=58,defect=2,note='表面划痕'),[a,op]))
    assert sorted(statuses)==[204,409],statuses
    step(op,'Report',7,good=40)
    step(op,'Submit',8)
    step(op,'Reject',9,[403],note='修整')
    step(qa,'Flag',9,defect=1,note='复核尺寸超差')
    step(qa,'Reject',10,note='修整')
    step(op,'Repair',11,[422],good=4)
    step(op,'Repair',11,good=2,defect=1)
    step(qa,'Approve',12,note='复检通过，报废一件',scheduled=80,runtime=60)
    order=a.call('orders?lot='+key)[0]
    assert (order['target'],order['step'],order['scrap'])==(99,1,1)
    step(op,'Start',13)
    step(op,'Report',14,good=99)
    step(op,'Submit',15)
    step(qa,'Approve',16,note='合格',scheduled=60,runtime=50)
    order=a.call('orders?lot='+key)[0]
    assert len(order['history'])==17 and order['phase']=='Completed' and order['good']==99
    assert other.call('orders?lot='+key)==[]
    board=a.call('orders/board')
    assert len(board['machines'])>=2
    for m in board['machines']:
        assert abs(m['availability']*m['performance']*m['quality']-m['oee'])<1e-8
    step(op,'Report',17,[422],good=1)
    assert not any(x['name']=='jane' for x in a.call('access/team')['members'])
    assert all(x['id']!=uid for x in other.call('orders'))
    assert not set(x['id'] for x in other.call('orders/masters')) & set(x['id'] for x in a.call('orders/masters'))
    print('PASS master data, roles, concurrency',statuses,'2 steps, inspection, rework, yield, batch trace and OEE')
