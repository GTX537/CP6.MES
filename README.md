# CP6.MES 4.0 ｜ 生产计划、执行与质量追溯

本项目从 CP6 生产执行规则出发，按 ABP Framework 10.3 重写。独立进程、独立 PostgreSQL、Vue 3 同源前端。当前是云端验收版。原 CP6、第一版数据和 CP6.DEV 保持独立。本轮增量与限制见 [迁移核对表](docs/MIGRATION.md)。上一版界面预览可打开 docs/preview.html，面试先打开 interview.html，演练清单见 ACCEPTANCE.md，设计见 ARCHITECTURE.md。

## 启动

需要 .NET 10 SDK、支持 Linux 容器的 Docker、Bash 与 OpenSSL 或 Windows PowerShell。完整交付 ZIP 带 wwwroot。仅从源码启动需 Node 22.12+ 或 24 和 npm。首次启动联网还原依赖并拉取 postgres:17-alpine。脚本已在云端 Linux 环境运行，Windows 脚本未实机验证。

1. 在项目根目录执行 `bash run.sh` 或 Windows 下 `.\run.ps1`。首次启动后等待控制台显示监听地址。应用绑定运行机器的 http://127.0.0.1:5310/ ，Swagger 路径为 /swagger/index.html 。云端的回环地址不能直接从个人电脑访问。
2. 首次在新电脑运行时，另开终端，在项目目录执行 `python3 test/integration/factory.py` 导入 alpha 示例资料。Windows 可用 `py test/integration/factory.py`。也可以在界面自行建档。云端已导入。
3. 查看运行机器项目内的私有文件 `.local/login` 获取随机初始化密码。演示用预置账户共享这个密码，切勿对外开放或用于真实业务。新建租户由平台账户单独设置初始密码。保留 .local 与数据库卷的对应关系，压缩包不含密码。
4. 演示结束按 Ctrl+C，再执行 `docker stop mes-studio-db`。数据库位于 mes-studio-data 卷，重启会保留记录。保留 5310 与数据库本地端口 55438。第一版的端口、库和卷均未复用。
5. 前端改动后在 web 内执行 `npm ci`、`npm run build`。后端执行 `dotnet build Mes.sln -m:1`。脚本先运行 Mes.DbMigrator。空库用 EnsureCreated 建基础表，检查 Slots 和 ProcessRecords 是否存在，缺失时按模块追加车间表和流程记录表。仅支持空库与完整的上一版演示库，正式升级须补版本化迁移与回滚。

| 租户 | 用户 | 演示权限 |
|---|---|---|
| alpha、beta | admin | 资料、计划、生产、质量、成员管理 |
| alpha、beta | operator | 开工、报工、领用、暂停恢复、送检、返工 |
| alpha、beta | inspector | 登记不良、退回返工、检验放行 |
| alpha、beta | viewer | 读取工单、资料、看板与追溯 |
| host | host | 新增、停用和恢复租户，无工单访问权限 |

同一浏览器标签共享登录状态。不同角色同时演示请使用不同浏览器或隔离窗口。重现旧版本冲突则用同一账户的两个标签。

## 验证

- `python3 test/integration/smoke.py` 用 Python 标准库对本机服务执行接口回归。需保留预置账户、角色和示例编码，每次会新增测试租户、用户与一张完工单，限隔离演示库。运行时不要同时修改同一租户资料。
- `python3 test/integration/ui_test.py` 需要 Python Playwright 和 Chromium，默认路径 /usr/bin/chromium，可通过 CHROMIUM 指定。预先导入样例，保持 R01 为首条可用路线。生成 docs/execution.png。
- 索引实验使用 `docker exec -i mes-studio-db psql -X -U postgres -d mes_studio -v ON_ERROR_STOP=1 < explain.sql`。脚本只使用临时数据并回滚。explain.txt 是一次实验记录，不能据此推算生产性能。

- 组织端浏览器回归可运行 `python3 test/integration/org_test.py`，使用 /usr/bin/chromium 和 Playwright，创建独立测试租户及基础资料，仅在演示库执行。

- 在根目录执行 `dotnet test Mes.sln --no-build` 运行领域测试。启动服务后执行 `python3 test/integration/plant_test.py` 验证停机、排程冲突、费率、检验规格和不良处置，执行 `python3 test/integration/pages.py` 遍历租户管理员菜单并刷新截图。浏览器测试需 Python Playwright 和 /usr/bin/chromium。
- 示例数据为模拟订单，按执行当天生成。跨天演示可现场新建工单并报工，使今日指标有值。重复执行 factory.py 会保留已有订单。

- 新增回归脚本为 `python3 test/integration/flow_test.py`、`python3 test/integration/stock_test.py`、`python3 test/integration/flow_ui.py`。三者各建独立租户，不要在正式环境运行。

## 从上一版更新

在仓库根目录重新执行 `(cd web && npm ci && npm run build)`，再执行 `bash run.sh`。启动脚本仅在 wwwroot 缺失时自动构建前端。Windows 先进入 web 依次运行 npm ci 和 npm run build，回到根目录执行 run.ps1。保留原数据库卷和匹配的 .local 文件，更新前备份数据库。已下达的老工单没有历史快照，仍按当前有效检验规则校验。新工单从下达时起冻结检验要求。

控制塔通过同源 WebSocket 路径 `/hubs/production` 接收 SignalR 通知，须支持 WebSocket 升级。15 秒轮询用于断线和非工单事件。跨设备使用应配置 HTTPS 并替换演示账号凭据。未执行远端部署。
