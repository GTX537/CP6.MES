"""Load reference data into the alpha demo tenant (fresh instance)."""
from smoke import Client

def load(a):
    masters=a.call('orders/masters')
    def master(kind,code,name,parent='',steps=[]):
        if not any(x['code']==code and x['kind']==kind for x in masters):
            a.call('orders/masters',dict(kind=kind,code=code,name=name,parent=parent,steps=steps))
    master('Center','C01','精密加工中心')
    master('Product','P01','伺服电机转子')
    master('Machine','M01','数控车床','C01')
    master('Machine','M02','精磨机','C01')
    master('Material','AL','铝合金棒料')
    master('Route','R01','车削与精磨','P01',[dict(name='车削',center='C01',machine='M01',cycle=30),dict(name='精磨',center='C01',machine='M02',cycle=24)])

if __name__=="__main__":
    load(Client())
    print("Ready: P01 / R01 / M01 + M02 / AL")
