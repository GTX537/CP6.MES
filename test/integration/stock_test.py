"""Local-only receipt, race and reversal tests against a new isolated tenant."""
from concurrent.futures import ThreadPoolExecutor
from smoke import Client,password,uuid
from sample import load
site='stock'+uuid.uuid4().hex[:8]
Client('host','host').call('access/sites',dict(name=site,password=password))
a,b=Client(site),Client(site)
load(a)
receipt=dict(reference='RC1',code='AL',lot='LOT1',qty=10)
a.call('plant/stock',receipt)
a.call('plant/stock',receipt)
a.call('plant/stock',dict(receipt,qty=11),[422])
header=dict(customer='C',salesNo='S',lot='B',due='2027-01-01',priority=1,materials=[dict(code='AL',qty=10,tracked=True)])
def create():
    key=a.call('orders',dict(route='R01',header=header,plan=100))
    path='orders/'+key+'/actions'
    a.call(path,dict(action='Release',revision=1))
    return path
paths=[create(),create()]
def reserve(i):
    return [a,b][i].call(paths[i],dict(action='Reserve',revision=2,material='AL',lot='LOT1',qty=8),[204,409,422],True)
with ThreadPoolExecutor(2) as pool:
    statuses=list(pool.map(reserve,[0,1]))
assert statuses.count(204)==1,statuses
path=paths[statuses.index(204)]
def move(action,revision,qty,expect=(204,)):
    a.call(path,dict(action=action,revision=revision,material='AL',lot='LOT1',qty=qty),expect)
def stock():
    row=a.call('plant/stock')[0]
    return tuple(row[k] for k in ['received','reserved','lineSide','consumed','available'])
move('Stage',3,6)
assert stock()==(10,8,6,0,2)
move('Unreserve',4,3,[422])
a.call(path,dict(action='Start',revision=4))
move('Consume',5,7,[422])
move('Consume',5,5)
assert stock()==(10,3,1,5,2)
move('Unstage',6,1)
move('Unreserve',7,3)
move('Return',8,2)
assert stock()==(10,0,0,3,7)
a.call(path,dict(action='Report',revision=9,good=20,defect=1,note='划痕'))
a.call(path,dict(action='Report',revision=10,good=99,defect=1,cumulative=True))
snapshot=a.call('plant')
assert len(snapshot['findings'])==1
assert sum(x['good'] for x in snapshot['logs'] if x['action']=='Report')==99
print('PASS receipt, competing reservations',statuses,'line side, consumption, reversals, cumulative meter')
