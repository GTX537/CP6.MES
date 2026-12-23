"""Populate the local alpha tenant using only normal MES APIs. Existing order numbers are preserved."""
from smoke import Client
from sample import load
from datetime import datetime,timedelta,timezone
a=Client()
load(a)
snap=lambda:a.call('plant')
data=snap()
now=datetime.now(timezone.utc).replace(microsecond=0)
start=now.replace(hour=0,minute=0,second=0)
def asset(kind,code,name,parent='',steps=None):
 if not any(m['kind']==kind and m['code']==code for m in data['masters']):
  a.call('orders/masters',dict(kind=kind,code=code,name=name,parent=parent,steps=steps or []))
asset('Center','C02','精密装配')
asset('Center','C03','终检与包装')
for i,(name,center) in enumerate([('五轴加工中心','C01'),('自动压装机','C02'),('激光测量仪','C03'),('数控铣床','C01'),('超声清洗机','C02'),('动平衡机','C03')],3):
 asset('Machine','M%02d'%i,name,center)
asset('Material','STEEL','合金钢棒料')
for num,name,ops in [(2,'精密减速轴',[('粗铣','C01','M06',40),('精切','C01','M03',24),('尺寸检测','C03','M05',12)]),(3,'机床轴承座',[('车削','C01','M01',30),('清洗','C02','M07',16),('压装','C02','M04',22)]),(4,'主轴组件',[('精磨','C01','M02',30),('压装','C02','M04',20),('动平衡','C03','M08',20)])]:
 asset('Product','P0'+str(num),name)
 asset('Route','R0'+str(num),name+'标准路线','P0'+str(num),[dict(name=n,center=c,machine=m,cycle=t) for n,c,m,t in ops])
for center in ('C01','C02','C03'):
 if not any(r['center']==center for r in data['rates']):a.call('plant/rates',{'center':center,'labor':48,'overhead':65,'from':'2026-01-01'})
for idx,(route,count,state) in enumerate([('R02',80,1),('R03',120,2),('R04',60,3),('R02',140,0),('R03',65,4),('R04',85,2),('R01',90,4),('R02',55,3),('R03',75,0),('R04',130,0)]):
 so='SO-SZ-'+str(8031+idx)
 if any((x.get('header') or {}).get('salesNo')==so for x in data['orders']):continue
 header=dict(customer=['宏远机电','华东精工','苏州智造'][idx%3],salesNo=so,lot='LOT-SZ-'+str(610+idx),due=str((now+timedelta(days=idx-2)).date()),priority=3-idx%3,materials=[dict(code='STEEL',qty=count*1.25)])
 uid=a.call('orders',dict(route=route,plan=count,header=header))
 stamp=next(x['stamp'] for x in snap()['orders'] if x['id']==uid)
 a.call('plant/schedule',dict(orderId=uid,start=(start+timedelta(minutes=30*idx)).isoformat(),automatic=True,stamp=stamp))
 revision=1
 def act(action,**kw):
  global revision
  a.call('orders/'+uid+'/actions',dict(action=action,revision=revision,**kw))
  revision+=1
 if state==0:continue
 act('Release')
 if state==1:continue
 act('Start')
 act('Consume',material='STEEL',lot='ST-880'+str(idx%3),qty=count*1.25)
 act('Report',good=(count if state==4 else count//2)-2,defect=2,note='外观划痕')
 if state==3:act('Pause',note='刀具调整')
 if state==4:act('Submit')
 issue=next(x for x in snap()['findings'] if x['orderId']==uid)
 a.call('plant/findings',dict(issue,category='外观划痕',owner='inspector',cause='夹具磨损',resolution='更换软爪',close=False))
print('Reference orders ready')
