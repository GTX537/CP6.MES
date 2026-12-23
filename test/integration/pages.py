from playwright.sync_api import sync_playwright
from pathlib import Path
with sync_playwright() as p:
 b=p.chromium.launch(executable_path='/usr/bin/chromium',args=['--no-sandbox'])
 page=b.new_page(viewport={'width':1500,'height':950})
 page.set_default_timeout(6000)
 errors=[]
 page.on('pageerror',lambda e:errors.append(str(e)))
 page.on('console',lambda msg:errors.append(msg.text[:200]) if msg.type=='error' and '401' not in msg.text else None)
 page.goto('http://127.0.0.1:5310/mes/dashboard')
 page.locator('.login').wait_for();page.screenshot(path='docs/login.png')
 page.get_by_label('密码',exact=True).fill(Path('.local/login').read_text().strip())
 page.get_by_role('button',name='登录工作台').click()
 page.locator('.rail a').first.wait_for()
 page.locator('.kpi-row').wait_for()
 links=page.locator('.rail a').evaluate_all('a=>a.map(x=>x.getAttribute("href"))')
 for link in links:
  page.locator('.rail a[href="'+link+'"]').click()
  page.wait_for_timeout(420)
  content=page.locator('.surface').inner_text()
  if not content.strip():errors.append('no content')
  print(link,len(content),errors[:3],flush=True)
  if any(link.endswith(x) for x in ['dashboard','work-order-list','control-tower','planning-board','oee','work-order','machine-list']):
   page.screenshot(path='docs/'+link.split('/')[-1]+'.png')
  if link.endswith('/dashboard'):
   page.get_by_role('button',name='趋势分析').click()
   page.get_by_text('每日报工趋势').first.wait_for()
   page.screenshot(path='docs/analytics.png')
   page.get_by_role('button',name='返回总览').click()
   page.set_viewport_size({'width':390,'height':844})
   page.wait_for_timeout(350)
   page.screenshot(path='docs/mobile.png')
   assert page.evaluate('document.documentElement.scrollWidth<=innerWidth')
   page.set_viewport_size({'width':1500,'height':950})
 assert not errors,errors[:6]
 b.close()
