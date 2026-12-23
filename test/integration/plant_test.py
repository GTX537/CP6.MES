"""Exercise the independent application through HTTP in a new test tenant."""
from smoke import Client,password,uuid
from sample import load
from datetime import datetime,timezone,timedelta
site='qa'+uuid.uuid4().hex[:7]
host=Client('host','host')
host.call('access/sites',dict(name=site,password=password))
a=Client(site)
load(a)
snap=lambda:a.call('plant')
b=Client('beta')
v=Client('alpha','viewer')
data=snap()
center=next(m for m in data['masters'] if m['kind']=='Center')
resource=dict(id=center['id'],stamp=center['stamp'],name='精加工',parent='',active=True,hours=12,model='',source='ERP-02',capability='精密加工',vendor='')
a.call('plant/resources',resource)
a.call('plant/resources',resource,[422,409])
rate=dict(center='C01',labor=40,overhead=35,**{'from':'2026-01-01'})
v.call('plant/rates',rate,[403])
a.call('plant/rates',rate)
a.call('plant/rates',rate,[422])
now=datetime.now(timezone.utc).replace(microsecond=0)
at=lambda minutes:(now+timedelta(minutes=minutes)).isoformat()
new=dict(route='R01',plan=100,header=dict(customer='C9',salesNo='SO-13',lot='TEST',due='2027-01-01',priority=2,materials=[dict(code='AL',qty=5)]))
uid=a.call('orders',new)
uid2=a.call('orders',new)
def slot(id,auto=False):
 return dict(orderId=id,start=at(180),automatic=auto,stamp=next(x['stamp'] for x in snap()['orders'] if x['id']==id))
a.call('plant/schedule',slot(uid))
a.call('plant/schedule',slot(uid2),[422])
a.call('plant/stops',dict(machine='M01',start=at(230),end=at(245),reason='检修'))
a.call('plant/schedule',slot(uid2,True))
data=snap()
assert len(data['slots'])==4
assert not any(x['orderId']==uid for x in b.call('plant')['slots'])
assert datetime.fromisoformat(next(x['start'] for x in data['slots'] if x['orderId']==uid2 and x['step']==0))>=now+timedelta(minutes=245)
print('PASS rate overlap, stamps, manual scheduling, conflict avoidance and tenant boundaries',flush=True)
a.call('plant/specs',dict(route='R01',step=0,item='外径',unit='mm',min=23,max=24))
spec=snap()['specs'][0]['id']
def step(action,revision,expected=[204],**kw):
 a.call('orders/'+uid+'/actions',dict(action=action,revision=revision,**kw),expected)
step('Release',1)
step('Start',2)
step('Report',3,good=99,defect=1,note='表面划痕')
step('Submit',4)
approve=dict(note='复检',runtime=60,scheduled=80)
step('Approve',5,[422],**approve)
sample=dict(orderId=uid,revision=5,specId=spec,value=24.8)
assert a.call('plant/readings',sample)==False
step('Approve',5,[422],**approve)
step('Reject',5,note='外径超差')
step('Repair',6,good=1)
assert a.call('plant/readings',dict(sample,revision=7,value=23.5))==True
step('Approve',7,**approve)
data=snap()
issue=data['findings'][0]
assert len(data['findings'])==1 and len(data['readings'])==2
a.call('plant/findings',dict(issue,category='尺寸',owner='qa',cause='刀具偏移',resolution='调整',close=True))
assert snap()['findings'][0]['closed']
a.call('orders/'+uid2+'/actions',dict(action='Cancel',revision=1))
assert len(snap()['slots'])==2
print('PASS inspection gate, rework, measurements, corrective action and cancelled slots')
