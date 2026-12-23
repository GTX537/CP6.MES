"""Run only against the local demo database. Creates an isolated tenant for every run."""
from datetime import datetime, timezone, timedelta
from smoke import Client, password, uuid
from sample import load
site = 'flow'+uuid.uuid4().hex[:7]
Client('host','host').call('access/sites',dict(name=site,password=password))
a=Client(site)
load(a)
snap=lambda:a.call('plant')
def master(code):
    return next(x for x in snap()['masters'] if x['code']==code)
def job(key):
    return next(x for x in snap()['orders'] if x['id']==key)
def decision(key,accept=True,expect=(204,)):
    a.call('plant/processes/'+key+'/decision',dict(approve=accept,reason='审核'),expect)
header=dict(customer='C',salesNo='S',lot='B',due='2027-01-01',priority=1,materials=[dict(code='AL',qty=10)])
line=dict(route='R01',plan=10,header=header)
sale=dict(salesNo='SO1',lines=[dict(line='10',order=line),dict(line='20',order=line)])
expand='intake/expand-from-order'
a.call(expand,dict(salesNo='SO2',lines=[sale['lines'][0],dict(line='20',order=dict(line,plan=-5))]),[422])
assert not snap()['orders']
result=a.call(expand,sale)
assert result==a.call(expand,sale) and len(snap()['orders'])==2
a.call(expand,dict(sale,lines=sale['lines'][:1]),[422])
key,other=[x['orderId'] for x in result]
assert a.call('plant/processes/Sales')[0]['result']==result
print('PASS sales expansion, atomic validation, exact replay',flush=True)
m=master('M01')
resource=dict(id=m['id'],stamp=m['stamp'],name=m['name'],parent='C01',active=True,hours=12,model='',source='ERP',capability='精加工',vendor='')
req=a.call('plant/resource-requests',resource)
assert not master('M01')['resource']
decision(req)
assert master('M01')['resource']['hours']==12
decision(req,True,[422])
assert a.call('plant/processes/Resource')[0]['result']['approve']
now=datetime.now(timezone.utc).replace(microsecond=0)+timedelta(days=1)
batch=dict(orders=[dict(orderId=k,start=now.isoformat(),stamp=job(k)['stamp'],automatic=True) for k in [key,other]])
preview=lambda:a.call('plant/arrangement-previews',batch)
old=preview()
assert not snap()['slots']
a.call('plant/stops',dict(machine='M01',start=now.isoformat(),end=(now+timedelta(minutes=10)).isoformat(),reason='检修'))
decision(old,True,[422])
assert not snap()['slots']
decision(old,False)
new=preview()
decision(new)
assert len(snap()['slots'])==4
assert len(a.call('plant/processes/Schedule')[0]['input']['rows'])==4
assert not any(x['id']==new for x in Client('beta').call('plant/processes/Schedule'))
print('PASS resource approval, batch preview, stale preview rollback, tenant scope',flush=True)
def act(action,rev,expected=(204,),**kw):
    return a.call('orders/'+key+'/actions',dict(action=action,revision=rev,**kw),expected)
a.call('plant/specs',dict(route='R01',step=0,item='直径',unit='mm',min=10,max=13))
spec=snap()['specs'][0]['id']
toggle=lambda active:a.call('orders/active',dict(id=m['id'],active=active))
toggle(False)
assert a.call('intake/'+key+'/release')['blockers']
act('Release',1,[422])
toggle(True)
act('Release',1)
a.call('plant/specs/'+spec+'/retire',{})
assert job(key)['release']['specifications']==[spec]
act('Start',2)
cmd=dict(material='AL',qty=8,lot='AL1',commandId=str(uuid.uuid4()))
act('Consume',3,**cmd)
act('Consume',3,**cmd)
act('Consume',3,[422],**dict(cmd,qty=6))
act('Return',4,[422],material='AL',qty=2,lot='AL2')
act('Return',4,material='AL',qty=2,lot='AL1')
act('Consume',5,[422],material='AL',qty=5,lot='AL1')
act('Consume',5,material='AL',qty=4,lot='AL1')
act('Report',6,good=10)
act('Submit',7)
a.call('plant/rates',{'center':'C01','labor':45,'overhead':15,'from':'2020-01-01'})
approve=dict(scheduled=20,runtime=15,note='合格')
act('Approve',8,[422],**approve)
a.call('plant/readings',dict(orderId=key,revision=8,specId=spec,value=11))
act('Approve',8,**approve)
act('Start',9)
act('Report',10,good=10)
act('Submit',11)
act('Approve',12,**approve)
print('PASS release checks and pinned policy, command replay and batch returns',flush=True)
rma=dict(orderId=key,number='RA1',quantity=6,reason='异常')
r=a.call('plant/returns',rma)
a.call('plant/returns',dict(rma,number='RA2'),[422])
path='plant/returns/'+r+'/inspection'
check=dict(passed=2,rejected=4,disposition='隔离',note='超差')
a.call(path,dict(check,passed=3),[422])
a.call(path,check)
a.call(path,check,[422])
assert len(snap()['findings'])==1 and a.call('plant/processes/Return')[0]['result']['rejected']==4
print('PASS return quantity limit, inspection balance and defect creation')
intent=dict(key='K1',purpose='TRIAL',baseline='TECH-2026',route='R01',version=master('R01')['stamp'],header=header,**{'from':10,'until':15})
register='intake/execution-intents'
request=a.call(register,intent)
assert request==a.call(register,intent)
a.call(register,dict(intent,until=16),[422])
accept=dict(approve=True,reason='已核对')
created=a.call(register+'/'+request,accept)
assert created==a.call(register+'/'+request,accept)
assert job(created['orderId'])['plan']==5
pending=a.call(register,dict(intent,key='K2'))
policy=dict(route='R01',stamp=master('R01')['stamp'],version='V1',items=[dict(route='R01',step=0,item='长度',unit='mm',min=2,max=4)])
a.call('plant/quality-plans',policy)
a.call('plant/quality-plans',dict(policy,version='V2'),[422])
a.call(register+'/'+pending,accept,[422])
a.call(register+'/'+pending,dict(accept,approve=False))
a.call(register+'/'+pending,accept,[422])
assert a.call('plant/processes/Intent')[0]['state']=='Rejected'
assert a.call('plant/processes/Quality')[0]['number']=='R01:V1'
print('PASS execution intent replay, immutable closure, route revision and quality versions')
assert [x['amount'] for x in job(key)['costs']]==[15,15]
a.call('intake/'+key+'/material-closure',dict(stamp=job(key)['stamp'],reason='领退核平'))
assert job(key)['settlement']['lines'][0]['residual']==0
a.call('intake/'+key+'/material-closure',dict(stamp=job(key)['stamp'],reason='重复'),[422])
def transfer(k,expect):
    a.call('intake/'+k+'/rebind',dict(stamp=job(k)['stamp'],machine='M02',step=0,reason='备用机'),expect)
transfer(key,[422])
transfer(other,[422])
newmachine=master('M02')
a.call('plant/resources',dict(resource,id=newmachine['id'],stamp=newmachine['stamp'],name=newmachine['name']))
transfer(other,[204])
assert not any(s['orderId']==other for s in snap()['slots'])
assert job(other)['steps'][0]['machine']=='M02' and master('R01')['steps'][0]['machine']=='M01'
a.call('orders/'+other+'/actions',dict(action='Release',revision=2))
assert job(other)['release']['operations'][0]['machine']=='M02'
print('PASS operation cost, material settlement, capability gate, draft rebind and release')
today=(datetime.now(timezone.utc)+timedelta(hours=8)).date().isoformat()
req={'from':today,'until':today,'machine':'M01'}
metrics=a.call('plant/oee/recalculate',req)['rows']
assert len(metrics)==1 and metrics[0]['oee']==25 and metrics[0]['goodQty']==10,metrics
a.call('plant/oee/recalculate',dict(req,until='1999-01-01'),[422])
print('PASS OEE server aggregation and date window')
