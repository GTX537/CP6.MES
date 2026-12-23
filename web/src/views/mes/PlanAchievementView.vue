<!-- Adapted from CP6 @ 3d500cf / PlanAchievementView.vue -->
<template>
  <div class="plan-achievement">
    <el-alert :title="t('按工单创建日期统计，产出以末工序放行为准。')" type="info" :closable="false" />
    <div class="page-header">
      <h2>{{ t('生产计划达成率') }}</h2>
      <el-button :icon="Refresh" circle :loading="loading" @click="loadSummary" />
    </div>

    <el-card shadow="never" class="filter-card">
      <el-form :model="query" inline size="small" @submit.prevent>
        <el-form-item :label="t('开始日期')">
          <el-date-picker v-model="query.dateFrom" type="date" value-format="YYYY-MM-DD" clearable class="date-input" />
        </el-form-item>
        <el-form-item :label="t('结束日期')">
          <el-date-picker v-model="query.dateTo" type="date" value-format="YYYY-MM-DD" clearable class="date-input" />
        </el-form-item>
        <el-form-item :label="t('分组')">
          <el-radio-group v-model="query.groupBy">
            <el-radio-button label="product">{{ t('产品') }}</el-radio-button>
            <el-radio-button label="month">{{ t('月份') }}</el-radio-button>
            <el-radio-button label="customer">{{ t('客户') }}</el-radio-button>
          </el-radio-group>
        </el-form-item>
        <el-form-item :label="t('产品编码')">
          <el-input v-model="query.productCd" clearable class="text-input" @keyup.enter="search" />
        </el-form-item>
        <el-form-item :label="t('仅完工')">
          <el-switch v-model="query.onlyCompleted" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" :icon="Search" :loading="loading" @click="search">
            {{ t('查询') }}
          </el-button>
          <el-button  :icon="Download" :loading="exporting" @click="exportCsv">
            {{ t('导出 CSV') }}
          </el-button>
          <el-button :icon="RefreshLeft" @click="resetQuery">{{ t('重置') }}</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <el-row :gutter="12" class="kpi-row">
      <el-col :xs="12" :sm="6">
        <el-card shadow="never" class="kpi-card">
          <div class="kpi-label">{{ t('整体达成率') }}</div>
          <div class="kpi-value rate">{{ formatPercent(summary.achievementRate) }}</div>
        </el-card>
      </el-col>
      <el-col :xs="12" :sm="6">
        <el-card shadow="never" class="kpi-card">
          <div class="kpi-label">{{ t('工单数') }}</div>
          <div class="kpi-value">{{ formatNumber(summary.totalWorkOrders) }}</div>
        </el-card>
      </el-col>
      <el-col :xs="12" :sm="6">
        <el-card shadow="never" class="kpi-card">
          <div class="kpi-label">{{ t('达标工单') }}</div>
          <div class="kpi-value good">{{ formatNumber(summary.onTargetCount) }}</div>
        </el-card>
      </el-col>
      <el-col :xs="12" :sm="6">
        <el-card shadow="never" class="kpi-card" :class="{ warn: summary.defectRate > 0 }">
          <div class="kpi-label">{{ t('报废率') }}</div>
          <div class="kpi-value late">{{ formatPercent(summary.defectRate) }}</div>
        </el-card>
      </el-col>
    </el-row>

    <el-card shadow="never" class="chart-card">
      <template #header>
        <div class="panel-header">
          <span>{{ t('分组达成率') }}</span>
          <el-tag size="small" type="info">{{ rows.length }}</el-tag>
        </div>
      </template>
      <div v-loading="loading" class="bar-list">
        <el-empty v-if="!rows.length && !loading" :image-size="80" />
        <div v-for="row in chartRows" :key="row.groupKey" class="bar-row">
          <div class="bar-label" :title="row.groupLabel">{{ row.groupLabel }}</div>
          <div class="bar-track">
            <div class="bar-fill" :class="barClass(row.achievementRate)" :style="{ width: progressPercent(row.achievementRate) + '%' }" />
          </div>
          <div class="bar-value">{{ formatPercent(row.achievementRate) }}</div>
        </div>
      </div>
    </el-card>

    <el-card shadow="never" class="table-card">
      <el-table :data="rows" border stripe size="small" max-height="620" v-loading="loading">
        <el-table-column prop="groupLabel" :label="t('分组')" min-width="180" show-overflow-tooltip />
        <el-table-column prop="workOrderCount" :label="t('工单数')" width="100" align="right" />
        <el-table-column prop="plannedQty" :label="t('计划量')" width="120" align="right">
          <template #default="{ row }">{{ formatQty(row.plannedQty) }}</template>
        </el-table-column>
        <el-table-column prop="goodQty" :label="t('完工良品')" width="120" align="right">
          <template #default="{ row }">{{ formatQty(row.goodQty) }}</template>
        </el-table-column>
        <el-table-column prop="defectQty" :label="t('报废')" width="110" align="right">
          <template #default="{ row }">
            <span :class="{ lateText: row.defectQty > 0 }">{{ formatQty(row.defectQty) }}</span>
          </template>
        </el-table-column>
        <el-table-column :label="t('达成率')" min-width="190" align="right">
          <template #default="{ row }">
            <div class="progress-cell">
              <el-progress :percentage="progressPercent(row.achievementRate)" :status="progressStatus(row.achievementRate)" :stroke-width="10" />
              <span>{{ formatPercent(row.achievementRate) }}</span>
            </div>
          </template>
        </el-table-column>
        <el-table-column prop="defectRate" :label="t('报废率')" width="110" align="right">
          <template #default="{ row }">{{ formatPercent(row.defectRate) }}</template>
        </el-table-column>
        <el-table-column prop="onTargetCount" :label="t('达标数')" width="110" align="right" />
      </el-table>
    </el-card>
  </div>
</template>

<script setup lang="ts">
import {ref,computed,reactive,onMounted,onBeforeUnmount} from 'vue'
import {useRouter} from 'vue-router'
import {ElMessageBox} from 'element-plus'
import {Back,FullScreen,Close,Refresh,Search,Download,RefreshLeft} from '@element-plus/icons-vue'
import {usePlant,day,time,group,sum,percent,recent,phaseCodes,csv} from '../../plant'
import {actions,labels,api} from '../../api'
const t=(key,args={})=>key.replace(/\{(\w+)\}/g,(_,k)=>args[k]??'')
const router=useRouter()
const {orders,reload,run,busy:loading}=usePlant()
const defaults=()=>({groupBy:'product',dateFrom:'',dateTo:'',productCd:'',onlyCompleted:false})
const query=reactive(defaults()),exporting=false,resetQuery=()=>Object.assign(query,defaults())
const search=()=>run(reload),loadSummary=search
const filtered=computed(()=>orders.value.filter(o=>o.phase!=='Cancelled'&&(!query.onlyCompleted||o.phase==='Completed')&&(!query.dateFrom||day(o.creationTime)>=query.dateFrom)&&(!query.dateTo||day(o.creationTime)<=query.dateTo)&&o.productCd.includes(query.productCd||'')))
function aggregate(g){
 const plannedQty=sum(g,x=>x.plan),goodQty=sum(g,x=>x.completedQty),defectQty=sum(g,x=>x.scrap)
 return {plannedQty,goodQty,defectQty,onTargetCount:g.filter(x=>x.completedQty>=x.plan).length,workOrderCount:g.length,totalWorkOrders:g.length,defectRate:percent(defectQty,plannedQty),achievementRate:percent(goodQty,plannedQty)}
}
const summary=computed(()=>aggregate(filtered.value))
const rows=computed(()=>group(filtered.value,o=>query.groupBy==='month'?day(o.creationTime).slice(0,7):query.groupBy==='customer'?o.customerCd||'未指定':o.product).map(([groupKey,g])=>({groupKey,groupLabel:groupKey,...aggregate(g)})))
const chartRows=computed(()=>rows.value.slice(0,12)),formatPercent=x=>x+'%',formatNumber=x=>x.toLocaleString(),formatQty=formatNumber
const progressPercent=x=>Math.min(100,x),barClass=x=>x>=100?'good':'warn',progressStatus=x=>x>=100?'success':'warning',exportCsv=()=>csv('达成率',rows.value)

</script>
<style scoped>
.plan-achievement {
  padding: 16px;
}
.page-header {
  align-items: center;
  display: flex;
  justify-content: space-between;
  margin-bottom: 12px;
}
.page-header h2 {
  color: #303133;
  font-size: 20px;
  font-weight: 650;
  margin: 0;
}
.filter-card,
.kpi-row,
.chart-card {
  margin-bottom: 12px;
}
.date-input {
  width: 150px;
}
.text-input {
  width: 150px;
}
.kpi-card :deep(.el-card__body) {
  padding: 14px 16px;
}
.kpi-card.warn {
  border-color: #f3d19e;
}
.kpi-label {
  color: #909399;
  font-size: 12px;
  margin-bottom: 6px;
}
.kpi-value {
  color: #303133;
  font-size: 24px;
  font-weight: 700;
  line-height: 1.1;
}
.kpi-value.rate {
  color: #2f8f63;
}
.kpi-value.good {
  color: #2f8f63;
}
.kpi-value.late,
.lateText {
  color: #c45656;
  font-weight: 650;
}
.panel-header {
  align-items: center;
  display: flex;
  justify-content: space-between;
}
.bar-list {
  display: flex;
  flex-direction: column;
  gap: 8px;
  min-height: 84px;
}
.bar-row {
  align-items: center;
  display: grid;
  gap: 10px;
  grid-template-columns: minmax(120px, 220px) minmax(120px, 1fr) 62px;
}
.bar-label {
  color: #303133;
  font-size: 13px;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.bar-track {
  background: #edf2f7;
  border-radius: 6px;
  height: 12px;
  overflow: hidden;
}
.bar-fill {
  height: 100%;
  min-width: 2px;
}
.bar-fill.good {
  background: #2f8f63;
}
.bar-fill.warn {
  background: #d99b2b;
}
.bar-fill.bad {
  background: #c45656;
}
.bar-value {
  color: #606266;
  font-size: 12px;
  text-align: right;
}
.progress-cell {
  align-items: center;
  display: grid;
  gap: 8px;
  grid-template-columns: 1fr 54px;
}
@media (max-width: 767px) {
  .plan-achievement {
    padding: 12px;
  }
  .bar-row {
    grid-template-columns: 1fr 56px;
  }
  .bar-track {
    grid-column: 1 / -1;
    order: 3;
  }
}
</style>
