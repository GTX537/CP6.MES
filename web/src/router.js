import {createRouter,createWebHistory} from 'vue-router'
const modules=import.meta.glob(['./views/mes/*.vue','./Orders.vue','./Masters.vue','./Admin.vue'])
export const sections=[
 ['运营中心',[['dashboard','生产看板','MesDashboard'],['control-tower','生产控制塔','ControlTower'],['plan-achievement','计划达成率','PlanAchievement'],['oee','OEE 分析','OeeAnalysis']]],
 ['计划与执行',[['sales-intake','订单展开','SalesIntake'],['work-order-list','工单查询','WorkOrderList'],['work-order','制造工单','WorkOrderEntry'],['material-ledger','物料责任','MaterialLedger'],['planning-board','排程计划板','PlanningBoard'],['production-result','生产执行','Orders'],['production-result-list','生产履历','ProductionResultList']]],
 ['质量管理',[['return-quality','退货质检','ReturnQuality'],['quality-inspection','质量检验','QualityInspectionEntry'],['quality-inspection-list','检验记录','QualityInspectionList'],['defect','不良品管理','DefectManagement'],['quality-specifications','检验规格','QualitySpecifications']]],
 ['产能与成本',[['machine-list','设备管理','MachineList'],['work-center','工作中心','WorkCenter'],['process-cost-rate','工序费率','ProcessCostRate'],['machine-capabilities','设备能力','Resources'],['work-center-capabilities','中心能力','Resources'],['machine-sources','设备来源','Resources'],['work-center-sources','中心来源','Resources']]],
 ['系统管理',[['masters','基础资料','Masters'],['team','用户与角色','Admin'],['tenants','租户管理','Admin']]]
]
const routes=sections.flatMap(([group,rows])=>rows.map(([key,title,view])=>({path:'/mes/'+key,component:modules['./views/mes/'+view+'View.vue']||modules['./'+view+'.vue'],meta:{title,group}})))
for(const kind of ['operations','changes','previews','work','queue']){
 routes.push({path:'/mes/'+(kind==='queue'?'resource-queues':'planning-board/'+kind)+'/:id',component:modules['./views/mes/SchedulingDetailView.vue'],meta:{title:'排程明细',kind,group:'计划与执行'}})
}
routes.push({path:'/mes/control-tower/standalone',component:modules['./views/mes/ControlTowerView.vue'],meta:{title:'生产控制塔',group:'运营中心'}})
export default createRouter({history:createWebHistory(),routes:[...routes,{path:'/:pathMatch(.*)*',redirect:'/mes/dashboard'}]})
