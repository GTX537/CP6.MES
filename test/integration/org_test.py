from playwright.sync_api import sync_playwright
from pathlib import Path
import uuid
with sync_playwright() as p:
 b=p.chromium.launch(executable_path='/usr/bin/chromium',args=['--no-sandbox'])
 page=b.new_page()
 page.set_default_timeout(6000)
 page.goto('http://127.0.0.1:5310/')
 pw=Path('.local/login').read_text().strip()
 def click(s):
        if s in ['用户与角色','基础资料','生产执行','设备管理','制造工单','＋ 新建工单']:page.get_by_role('link',name=s,exact=True).first.click()
        else:page.get_by_role('button',name=s,exact=True).first.click()
 def fill(s,v):page.get_by_label(s,exact=True).first.fill(v)
 def sign(t,u):
  fill('租户',t);fill('用户名',u);fill('密码',pw);click('登录工作台')
 def wait(s):page.get_by_text(s,exact=True).filter(visible=True).first.wait_for()
 site='lab'+uuid.uuid4().hex[:6]
 sign('host','host')
 fill('租户标识',site);fill('admin 初始密码',pw);click('创建租户');wait(site)
 click('退出');sign(site,'admin');click('用户与角色')
 fill('角色名称','Lead');page.get_by_label('生产操作').check();click('保存授权');wait('Lead')
 fill('新用户名','lin');fill('密码',pw);page.locator('form select').first.select_option(label='Lead');click('新增成员');wait('lin')
 click('基础资料')
 for k,c,n in [('产品','P2','联轴器'),('工作中心','C2','精加工'),('设备','M2','铣床'),('物料','L2','棒材'),('工艺路线','R2','铣削工艺')]:
  click(k);fill('编码',c);fill('名称',n)
  if k=='设备':page.locator('form select').first.select_option('C2')
  if k=='工艺路线':
   page.locator('form select').first.select_option('P2');fill('工序 1','铣削')
   page.locator('form select').last.select_option('M2')
  click('新增'+k);wait(c)
 click('生产执行');click('＋ 新建工单');click('下一步');click('下一步');click('创建草稿');click('下达工单');page.get_by_text('待开工',exact=False).first.wait_for();page.get_by_text('执行与报工').first.click();click('开工')
 page.locator('summary').click();fill('批次','LOT42');click('领用');page.get_by_text('L2 · LOT42').first.wait_for()
 fill('物料批次','LOT42');click('追溯');page.get_by_text('L2 · LOT42').first.wait_for()
 click('退出');sign(site,'lin');click('生产执行');page.get_by_role('button',name='报工',exact=True).wait_for()
 print('PASS host, tenant, custom role, member, master, route and lot UI')
 b.close()
