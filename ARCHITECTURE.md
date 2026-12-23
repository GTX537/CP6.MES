# 设计说明 ｜ 从一笔车削报工到工序放行

## 边界与依赖

CP6 基线 3d500cf 的 WorkOrder 和 ProductionExecutionDecisionV1 提供了工单状态、数量预算和版本约束。独立版以 WorkOrder 为一致性边界，不引用原主仓程序集。解决方案 Mes.sln 含以下九个工程，另有 test/Mes.Domain.Tests 与 test/integration。

| src 下的工程 | 职责及阅读入口 |
|---|---|
| Mes.Domain.Shared | Manufacturing.cs 定义状态、工序、变更数据与业务错误码 |
| Mes.Domain | WorkOrder.cs 保护数量与状态，Scheduling.cs 处理排程，Journal.cs 定义履历 |
| Mes.Application.Contracts | Orders.cs、Plant.cs、Access.cs 描述边界，Permissions.cs 定义授权 |
| Mes.Application | OrdersAppService 与 PlantAppService 组织用例、调用聚合及仓储 |
| Mes.EntityFrameworkCore | MesDbContext、PlantDbContext、ProcessDbContext 映射与索引，DirectoryService 管理身份资料 |
| Mes.HttpApi | Access、Orders、Plant 三个显式控制器 |
| Mes.HttpApi.Client | MesClient 提供 .NET 工单调用代理，每个实例独立登录，地址配置 RemoteServices:Mes:BaseUrl |
| Mes.HttpApi.Host | Program.cs 组合模块，配置 Autofac、Cookie、租户、Swagger 和静态资源 |
| Mes.DbMigrator | 初始化演示表、租户和账户，尚无完整版本迁移链 |

```mermaid
flowchart LR
  Vue[Vue 3] -->|JSON + Cookie| Host[HttpApi.Host]
  Client[HttpApi.Client] -->|HTTP| Host
  Client --> Contracts[Application.Contracts]
  Host --> HttpApi --> Contracts
  Host --> Application --> Contracts
  Application --> Domain
  Host --> EF[EntityFrameworkCore] --> Domain
  EF --> PG[(PostgreSQL)]
  DbMigrator --> EF
  Domain --> Shared[Domain.Shared]
  Contracts --> Shared
```

宿主通过 DependsOn 加载 ABP 模块，Autofac 建立服务代理。Vue 调用显式控制器，控制器通过应用服务接口进入业务层。Domain 不依赖 EF Core。工单与履历通过同一工作单元提交。

### 与 CP6 的对应关系

web/src/views/mes 下的生产看板、控制塔、计划达成率、OEE、工单查询、生产履历、检验记录、工作中心和工序费率改自 CP6 同名模板。独立版新增 Overview 总览、分步建单、排程、停机、质量规格和不良处置页面，保留原有 MES 路径。用 web/src/router.js 查页面，用 web/src/plant.js 查统计口径。

GET /api/plant 返回当前租户的生产快照。工序进度按工序出现次数统计，工单状态按单统计，今日良品按上海自然日累计各工序报工，会跨工序重复计件。最终产出看末道放行。设备、工序和趋势图在前端分组，数据量增加时需改成有时间范围的服务端聚合和分页。Slots 与 Stops 记录排程及停机，Rates 管理费率，Specifications、Readings 与 Findings 对应检验规格、实测值及不良单。

## 身份与组织

- POST /api/access/login 提交 tenant、name、password。IdentityUserManager 在指定租户查找用户、校验密码及锁定状态。签名 Cookie 的有效期为四小时，启用 SameSite Strict。接收 JSON 写请求。POST /api/access/logout 退出。GET /api/access/me 返回当前角色和权限。
- 请求中间件从已验证 Cookie 取得租户，使用 ICurrentTenant.Change 建立作用域。DirectoryService.Principal 每次读取账户启用状态、安全戳、租户状态和最新角色，重新构造声明。权限通过角色 ExtraProperties.MesGrants 存储，由 PermissionStore 转为 ABP 的授权结果。未接入商业 SaaS 计费或完整授权管理 UI 套件。
- host 的 sites、status 接口管理租户。Mes.Admin 可访问 team、roles、users。受保护的 Manager 拥有管理权。应用内一名成员分配一个角色。Mes.Plan 负责新建下达，Mes.Execute 负责执行，Mes.Quality 负责质量，Mes.Master 维护资料。
- IMultiTenant 配合 ABP 仓储按 TenantId 过滤业务实体。组织页直接使用 EF Core 时，用户与角色两侧均显式限定 TenantId。任何新增原生 SQL、缓存、任务都要处理租户维度。服务端既检查权限，也检查对象归属。

## 生产与数据

| 表 | 主数据与约束 |
|---|---|
| Masters | Product、Material、Center、Machine、Route 共用编码目录。租户、类型、编码联合唯一。Machine 指向 Center，Route 关联 Product 及有序工序。支持新增与启停，修订路线用新编码 |
| Orders | 聚合根保存路线 JSON 快照、当前步骤、工序投入、一次合格、良品、不良、累计报废、版本号和审计字段。TenantId 与 CreationTime 组合索引 |
| Journals | OrderChanged 本地事件写入履历。记录操作者、UTC、动作、设备、工序、数量、物料批次、备注、工时。租户、工单、版本联合唯一，另有租户与批次索引 |
| AbpUsers、AbpRoles、AbpUserRoles、AbpTenants | 身份账户、角色、关联和租户。停用状态存于租户扩展属性 |

GET /api/orders/masters 读目录，POST 同路径建档，POST /api/orders/active 启停。POST /api/orders 提交 `{"route":"R01","plan":100}` 冻结工艺路线。GET /api/orders?page=1&lot=AL001 按物料批次反查，每页 10 张。读取先对工单排序分页，再批量查本页履历，避免逐单查询。大规模场景需要将履历独立分页并用游标替代深分页。

POST /api/orders/{id}/actions 的报工参数示例为 `{"action":"Report","revision":3,"good":58,"defect":2,"note":"划痕"}`。版本取页面当前值。权限不足返回 403，其他租户的工单返回 404，版本冲突返回 409，业务规则拒绝返回 422。无有效会话返回 401。

```mermaid
stateDiagram-v2
 Draft --> Cancelled: Cancel
 Draft --> Released: Release
 Released --> Running: Start
 Running --> Paused: Pause
 Paused --> Running: Resume
 Running --> Running: Consume / Report
 Running --> Inspection: Submit
 Inspection --> Inspection: Flag
 Inspection --> Rework: Reject
 Rework --> Inspection: Repair
 Inspection --> Released: Approve 有下一工序且有良品
 Inspection --> Completed: Approve 末工序或无良品
```

送检要求累计良品与不良数量之和等于工序投入。Flag 从当前良品转出不良，优先扣除一次合格件。返工必须核平所有待返工件，返修合格件只恢复良品数量。放行把剩余不良计入报废并记录检验结论。下一工序投入等于上一工序良品。全部报废时结束该工单，不创建零投入工序。零件级精确判定需引入序列号模型。

## 一致性与看板

客户端传预期版本，聚合拒绝陈旧请求。两个事务都先通过内存校验时，EF 仍按 Revision 及并发标记条件更新。ABP 工作单元内用本地事件写成功履历。异常导致事务回滚。版本冲突后人工核对，不自动重放。设备断线重试场景还需来源流水唯一键与首次回执。外部库存和财务集成应增加 Outbox、消费端去重、异常补偿及对账。

GET /api/orders/board 按租户统计工单状态、终态良品及累计报废，按设备汇总已放行工序。设 S 为计划秒数之和，R 为运行秒数之和，I 为各工序投入量乘单件标准秒数之和，Q 为各工序一次合格量乘单件标准秒数之和。时间开动率 R/S，性能开动率 I/R，按标准工时加权的一次合格率 Q/I，OEE 为 Q/S。计划 80 分钟、运行 60 分钟、100 件、节拍 30 秒、一次合格 98 件时，OEE 为 61.25%。看板累计所有已放行记录，单单示例和看板可能不同。工时手工填报，没有按自然班次去重，不能直接当作设备联网实测。


## 新增业务边界

- `ProcessDbContext` 的 ProcessRecords 按租户、类型、业务编号唯一。原请求和处理结果分别保存，受 ABP 并发标记保护。销售订单采用原单号重放，工单动作可附加 CommandId，同一用户、同一工单、同一载荷才能返回既有成功结果。不同操作不得共用编号。并发首次插入仍可能发生数据库唯一约束冲突，遇到不确定回执时须查原单再重试。
- `IntakeAppService` 接收试制区间和销售订单。转换时复核本地路线版本。工单草稿可换绑同中心设备。清空旧排程后需重新排产。已指定加工能力时，换绑要求相同的能力文本。放行成本以中国标准时间当天的中心费率和实际运行分钟快照计算，无费率时保留未定价状态。
- `ReleaseRules` 生成下达依据。下达前检查启用状态和设备归属，工艺、资源版本、材料及检验项随单保存。测量和放行引用同一套项目。规格的上下限不可就地覆盖，发布新方案会停用上一组并插入新项目。
- `Arrangements` 统一单工单与批量排程。按所选工单顺序，逐工序查找最早连续可用时段。应用预览时通过设备并发标记串行化写入，重新排算并逐行核对，差异触发工作单元回滚。未对多班日历、交接损耗和全局最优做保证。
- `LotPosition` 使用履历还原某一工单和批次的预留、线边量、净耗。入库加总减去全部预留和净耗后为可预留量，线边量是预留子集。库存动作先更新物料并发标记，再校验批次余额。只对启用库存管理的物料行生效。该实现按需重放履历，大库需要按批次投影、索引及定期对账。
- `ProductionUpdates` 只在事务成功提交后通知当前租户的 SignalR 组，事件不含工单数据。浏览器重新请求受授权保护的快照。当前宿主为单实例，跨实例通知尚未配置。
