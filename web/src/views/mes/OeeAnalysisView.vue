<!-- Adapted from CP6 @ 3d500cf / OeeAnalysisView.vue -->
<template>
  <div class="oee-analysis">
    <el-alert :title="t('按检验放行时记录的工时和标准节拍统计。停机分钟为计划与运行之差。')" type="info" :closable="false" />
    <el-card shadow="never" class="search-card">
      <el-form inline size="small">
        <el-form-item :label="t('设备编码')">
          <el-select v-model="machineCd" clearable filterable style="width: 200px;" :placeholder="t('全部设备')">
            <el-option v-for="m in allMachines" :key="m.machineCd"
              :label="`${m.machineCd} - ${m.machineName}`" :value="m.machineCd" />
          </el-select>
        </el-form-item>
        <el-form-item :label="t('日期区间')">
          <el-date-picker v-model="dateRange" type="daterange" value-format="YYYY-MM-DD" style="width: 280px;" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" :loading="loading" @click="loadAll">{{ t('查询') }}</el-button>
          <el-button  type="success" :loading="recalcing" :disabled="busy" @click="onRecalc">{{ t('重新计算') }}</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <!-- 本日 OEE カード -->
    <el-card shadow="never" class="today-card">
      <template #header>{{ t('今日设备综合效率') }}</template>
      <div class="oee-cards">
        <div v-for="o in todayOee" :key="o.machineCd" class="oee-card">
          <div class="oee-cd">{{ o.machineCd }} {{ o.machineName }}</div>
          <div class="oee-main" :style="{ color: oeeColor(o.oee) }">{{ o.oee }}%</div>
          <div class="oee-sub">
            <div>{{ t('时间开动率') }} <strong>{{ o.availability }}%</strong></div>
            <div>{{ t('性能') }} <strong>{{ o.performance }}%</strong></div>
            <div>{{ t('质量') }} <strong>{{ o.quality }}%</strong></div>
          </div>
          <div class="oee-detail">
            <span>{{ t('运行') }} {{ o.actualRunMinutes }}/{{ o.plannedRunMinutes }}{{ t('分') }}</span>
            <span style="margin-left: 8px;">{{ t('一次合格') }} {{ o.goodQty }} / {{ t('一次不良') }} {{ o.defectQty }}</span>
          </div>
        </div>
      </div>
    </el-card>

    <!-- OEE 推移グラフ -->
    <el-card shadow="never" style="margin-top: 12px;">
      <template #header>
        <div style="display: flex; justify-content: space-between; align-items: center;">
          <span>{{ t('OEE 趋势（近 {trendDays} 天）', { trendDays }) }}</span>
          <el-radio-group v-model="trendDays" size="small" @change="loadTrend">
            <el-radio-button :value="7">{{ t('7 天') }}</el-radio-button>
            <el-radio-button :value="14">{{ t('14 天') }}</el-radio-button>
            <el-radio-button :value="30">{{ t('30 天') }}</el-radio-button>
          </el-radio-group>
        </div>
      </template>
      <div v-if="trendMachines.length === 0" class="empty">{{ t('暂无数据') }}</div>
      <svg v-else :viewBox="'0 0 ' + chartW + ' ' + chartH" :width="chartW" :height="chartH" style="max-width: 100%;">
        <!-- グリッド & Y軸 -->
        <g v-for="i in 6" :key="'gy'+i">
          <line :x1="40" :x2="chartW - 10"
            :y1="paddingTop + (chartH - paddingTop - paddingBottom) * (i - 1) / 5"
            :y2="paddingTop + (chartH - paddingTop - paddingBottom) * (i - 1) / 5"
            stroke="#eee" stroke-width="1" />
          <text x="35"
            :y="paddingTop + (chartH - paddingTop - paddingBottom) * (i - 1) / 5 + 4"
            text-anchor="end" font-size="10" fill="#666">
            {{ 100 - (i - 1) * 20 }}
          </text>
        </g>
        <!-- 折線：設備別 -->
        <g v-for="(m, mi) in trendMachines" :key="m.machineCd">
          <polyline :points="getLinePoints(m)" fill="none" :stroke="lineColors[mi % lineColors.length]" stroke-width="2" />
          <circle v-for="(p, pi) in m.points" :key="pi"
            :cx="dateX(p.oeeDate)" :cy="pointY(p.oee)" r="3"
            :fill="lineColors[mi % lineColors.length]">
            <title>{{ formatDate(p.oeeDate) }}: OEE {{ p.oee }}%</title>
          </circle>
        </g>
        <!-- X 軸ラベル -->
        <text v-for="(d, i) in xLabels" :key="'x'+i"
          :x="pointX(i, xLabels.length)" :y="chartH - paddingBottom + 15"
          text-anchor="middle" font-size="10" fill="#666">
          {{ d }}
        </text>
      </svg>
      <div v-if="trendMachines.length > 0" class="trend-legend">
        <span v-for="(m, mi) in trendMachines" :key="m.machineCd" class="legend-tag">
          <span class="dot" :style="{ background: lineColors[mi % lineColors.length] }"></span>
          {{ m.machineCd }}
        </span>
      </div>
    </el-card>

    <!-- OEE 一覧表 -->
    <el-card shadow="never" style="margin-top: 12px;">
      <template #header>{{ t('每日 OEE 明细') }} <small v-if="report">服务端重算 · {{dateRange?.length?'所选区间':'近 30 天'}} · {{time(report.calculatedAt)}}</small></template>
      <el-table :data="rows" border stripe size="small" max-height="500">
        <el-table-column :label="t('日期')" width="110">
          <template #default="{ row }">{{ formatDate(row.oeeDate) }}</template>
        </el-table-column>
        <el-table-column prop="machineCd" :label="t('设备编码')" width="100" />
        <el-table-column prop="machineName" :label="t('设备名称')" min-width="160" />
        <el-table-column prop="plannedRunMinutes" :label="t('计划(分)')" width="100" align="right" />
        <el-table-column prop="actualRunMinutes" :label="t('运行(分)')" width="110" align="right" />
        <el-table-column prop="downtimeMinutes" :label="t('停机(分)')" width="100" align="right" />
        <el-table-column prop="goodQty" :label="t('一次合格')" width="100" align="right" />
        <el-table-column prop="defectQty" :label="t('一次不良')" width="100" align="right" />
        <el-table-column :label="t('时间开动率')" width="120">
          <template #default="{ row }">
            <el-progress :percentage="Math.round(row.availability)" :stroke-width="10" :color="'#409EFF'" />
          </template>
        </el-table-column>
        <el-table-column :label="t('性能')" width="120">
          <template #default="{ row }">
            <el-progress :percentage="Math.round(row.performance)" :stroke-width="10" :color="'#E6A23C'" />
          </template>
        </el-table-column>
        <el-table-column :label="t('质量')" width="120">
          <template #default="{ row }">
            <el-progress :percentage="Math.round(row.quality)" :stroke-width="10" :color="'#67C23A'" />
          </template>
        </el-table-column>
        <el-table-column label="OEE" width="100" align="center">
          <template #default="{ row }">
            <strong :style="{ color: oeeColor(row.oee), fontSize: '16px' }">{{ row.oee }}%</strong>
          </template>
        </el-table-column>
      </el-table>
    </el-card>
  </div>
</template>

<script setup lang="ts">
import {ref,computed,reactive,onMounted,onBeforeUnmount,watch} from 'vue'
import {useRouter} from 'vue-router'
import {ElMessageBox} from 'element-plus'
import {Back,FullScreen,Close,Refresh,Search,Download,RefreshLeft} from '@element-plus/icons-vue'
import {usePlant,day,time,group,sum,percent,recent,phaseCodes,csv} from '../../plant'
import {actions,labels,api} from '../../api'
const t=(key,args={})=>key.replace(/\{(\w+)\}/g,(_,k)=>args[k]??'')
const router=useRouter()
const {daily,resources:allMachines,busy,run,reload}=usePlant()
const machineCd=ref(''),trendDays=ref(14),dateRange=ref([]),recalcing=busy,loading=busy
const selected=computed(()=>daily.value.filter(x=>!machineCd.value||x.machineCd===machineCd.value))
const todayOee=computed(()=>selected.value.filter(x=>x.oeeDate===day(Date.now())))
const report=ref()
watch([machineCd,dateRange],()=>report.value=null)
const rows=computed(()=>report.value?.rows??selected.value.filter(x=>!dateRange.value?.length||(x.oeeDate>=dateRange.value[0]&&x.oeeDate<=dateRange.value[1])))
const trendMachines=computed(()=>group(selected.value.filter(x=>recent(x.oeeDate,trendDays.value)),r=>r.machineCd).map(([machineCd,points])=>({machineCd,points:points.reverse()})))
const loadAll=()=>run(async()=>{report.value=null;await reload()}),loadTrend=()=>{}
function onRecalc(){run(async()=>{
 const [from,until]=dateRange.value?.length?dateRange.value:[day(Date.now()-29*86400000),day(Date.now())]
 const machine=machineCd.value
 const data=await api('plant/oee/recalculate',{from,until,machine})
 if(machine===machineCd.value&&from===(dateRange.value?.[0]||day(Date.now()-29*86400000))&&until===(dateRange.value?.[1]||day(Date.now())))report.value=data
})}
const chartW = 1100
const chartH = 240
const paddingTop = 10
const paddingBottom = 24
const paddingLeft = 40

const lineColors = ['#409EFF', '#67C23A', '#E6A23C', '#F56C6C', '#909399', '#36CFC9', '#9254DE', '#FA8C16']

const dates=computed(()=>[...new Set(trendMachines.value.flatMap(m=>m.points.map(p=>p.oeeDate)))].sort())
const xLabels=computed(()=>dates.value.map(d=>String(d).slice(5)))
const dateX=(value:string)=>pointX(dates.value.indexOf(value),dates.value.length)

function pointX(i: number, total: number) {
  if (total <= 1) return paddingLeft
  return paddingLeft + ((chartW - paddingLeft - 25) * i / (total - 1))
}
function pointY(v: number) {
  const range = chartH - paddingTop - paddingBottom
  return paddingTop + range - (v / 100) * range
}
function getLinePoints(m: { points: any[] }) {
  return m.points.map((p, i) => `${dateX(p.oeeDate)},${pointY(p.oee)}`).join(' ')
}

function oeeColor(v: number) {
  if (v >= 80) return '#67C23A'
  if (v >= 60) return '#E6A23C'
  return '#F56C6C'
}

function formatDate(v?: string | null) { return v ? v.substring(0, 10) : '' }


</script>
<style scoped>
.oee-analysis { padding: 16px; }
.search-card { margin-bottom: 12px; }
.today-card { margin-bottom: 12px; }

.oee-cards {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(220px, 1fr));
  gap: 12px;
}
.oee-card {
  border: 1px solid #ebeef5;
  border-radius: 6px;
  padding: 12px;
  text-align: center;
  background: linear-gradient(135deg, #fafbfc, white);
}
.oee-cd { font-size: 12px; color: #606266; }
.oee-main { font-size: 36px; font-weight: 700; margin: 8px 0; line-height: 1; }
.oee-sub {
  display: grid; grid-template-columns: repeat(3, 1fr); gap: 4px;
  font-size: 11px; color: #606266;
}
.oee-detail {
  margin-top: 8px; padding-top: 6px; border-top: 1px solid #f0f0f0;
  font-size: 11px; color: #909399;
}

.trend-legend { margin-top: 12px; display: flex; gap: 12px; flex-wrap: wrap; }
.legend-tag {
  font-size: 12px; display: inline-flex; align-items: center; gap: 4px;
}
.dot { width: 10px; height: 10px; border-radius: 50%; display: inline-block; }

.empty { padding: 60px; text-align: center; color: #909399; }
</style>
