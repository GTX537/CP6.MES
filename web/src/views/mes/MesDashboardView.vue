<!-- Adapted from CP6 @ 3d500cf / MesDashboardView.vue -->
<template>
  <div class="mes-dashboard">
    <Overview :processes="processProgress" v-model="analysis"/>
    <template v-if="analysis">
    <el-row :gutter="12" style="margin-top: 12px;">
      <!-- 工程別進捗（横棒積上） -->
      <el-col :span="12">
        <el-card shadow="never" class="chart-card">
          <template #header>{{ t('工序进度') }}</template>
          <div v-if="processProgress.length === 0" class="empty">{{ t('暂无数据') }}</div>
          <div v-else class="process-bars">
            <div v-for="p in processProgress" :key="p.processName" class="proc-row">
              <div class="proc-label">{{ p.processCd }} {{ p.processName || '' }}</div>
              <div class="proc-bar" :style="{ background: '#f5f5f5' }">
                <div class="proc-seg" :style="{ width: pct(p, 'completed') + '%', background: '#099987' }" :title="t('完工 {n}', { n: p.completed })"></div>
                <div class="proc-seg" :style="{ width: pct(p, 'inProgress') + '%', background: '#efa944' }" :title="t('在制 {n}', { n: p.inProgress })"></div>
                <div class="proc-seg" :style="{ width: pct(p, 'notStarted') + '%', background: '#8396aa' }" :title="t('未开工 {n}', { n: p.notStarted })"></div>
              </div>
              <div class="proc-count">
                <span style="color: #099987;">{{ p.completed }}</span> /
                <span style="color: #efa944;">{{ p.inProgress }}</span> /
                <span style="color: #8396aa;">{{ p.notStarted }}</span>
              </div>
            </div>
          </div>
        </el-card>
      </el-col>

      <!-- 不良 TOP5（円グラフ） -->
      <el-col :span="12">
        <el-card shadow="never" class="chart-card">
          <template #header>{{ t('不良分类 TOP 5（近 30 天）') }}</template>
          <div v-if="defectTop5.length === 0" class="empty">{{ t('暂无数据') }}</div>
          <div v-else style="display: flex; align-items: center; gap: 16px;">
            <svg :width="200" :height="200" viewBox="0 0 200 200">
              <g v-for="(slice, i) in pieSlices" :key="i">
                <path :d="slice.d" :fill="slice.color" stroke="white" stroke-width="2" />
              </g>
            </svg>
            <div class="legend-list">
              <div v-for="(slice, i) in pieSlices" :key="i" class="legend-row">
                <span class="dot" :style="{ background: slice.color }"></span>
                <span class="legend-name">{{ slice.label }}</span>
                <span class="legend-val">{{ slice.value }}{{ t('件') }}</span>
              </div>
            </div>
          </div>
        </el-card>
      </el-col>
    </el-row>

    <el-row :gutter="12" style="margin-top: 12px;">
      <!-- 日別生産推移（折線） -->
      <el-col :span="24">
        <el-card shadow="never" class="chart-card">
          <template #header>
            <div style="display: flex; justify-content: space-between; align-items: center;">
              <span>{{ t('每日报工趋势') }}</span>
              <el-radio-group v-model="trendDays" size="small" @change="loadTrend">
                <el-radio-button :value="7">{{ t('7 天') }}</el-radio-button>
                <el-radio-button :value="14">{{ t('14 天') }}</el-radio-button>
                <el-radio-button :value="30">{{ t('30 天') }}</el-radio-button>
              </el-radio-group>
            </div>
          </template>
          <div v-if="dailyTrend.length === 0" class="empty">{{ t('暂无数据') }}</div>
          <svg v-else :viewBox="'0 0 ' + chartW + ' ' + chartH" :width="chartW" :height="chartH" style="max-width: 100%;">
            <!-- グリッド線 -->
            <line v-for="i in 4" :key="i" x1="40" :x2="chartW - 10"
              :y1="paddingTop + (chartH - paddingTop - paddingBottom) * (i - 1) / 4"
              :y2="paddingTop + (chartH - paddingTop - paddingBottom) * (i - 1) / 4"
              stroke="#eee" stroke-width="1" />
            <!-- Y軸ラベル -->
            <text v-for="i in 5" :key="'y'+i" x="35"
              :y="paddingTop + (chartH - paddingTop - paddingBottom) * (i - 1) / 4 + 4"
              text-anchor="end" font-size="10" fill="#666">
              {{ Math.round(maxY - (maxY * (i - 1) / 4)) }}
            </text>
            <!-- 折線 good -->
            <polyline :points="goodPoints" fill="none" stroke="#099987" stroke-width="2" />
            <!-- 折線 defect -->
            <polyline :points="defectPoints" fill="none" stroke="#dc6372" stroke-width="2" />
            <!-- 点 -->
            <g v-for="(p, i) in dailyTrend" :key="'p'+i">
              <circle :cx="pointX(i)" :cy="pointY(p.goodQty)" r="3" fill="#099987">
                <title>{{ t('{date} 良品 {good} / 不良 {defect}', { date: p.date, good: p.goodQty, defect: p.defectQty }) }}</title>
              </circle>
              <circle :cx="pointX(i)" :cy="pointY(p.defectQty)" r="3" fill="#dc6372">
                <title>{{ t('{date} 良品 {good} / 不良 {defect}', { date: p.date, good: p.goodQty, defect: p.defectQty }) }}</title>
              </circle>
            </g>
            <!-- X軸ラベル（隔列） -->
            <text v-for="(p, i) in dailyTrend" :key="'x'+i"
              v-show="i % Math.max(1, Math.floor(dailyTrend.length / 10)) === 0"
              :x="pointX(i)" :y="chartH - paddingBottom + 15"
              text-anchor="middle" font-size="10" fill="#666">
              {{ p.date.substring(5) }}
            </text>
          </svg>
          <div style="margin-top: 8px; font-size: 12px;">
            <span style="color: #099987;">●</span> {{ t('良品数') }}
            <span style="color: #dc6372; margin-left: 16px;">●</span> {{ t('不良数') }}
          </div>
        </el-card>
      </el-col>
    </el-row>

    <el-row :gutter="12" style="margin-top: 12px;">
      <!-- 工程稼働ヒートマップ -->
      <el-col :span="12">
        <el-card shadow="never" class="chart-card">
          <template #header>{{ t('设备报工热力图（近 7 天，按小时）') }}</template>
          <div v-if="heatmap.length === 0" class="empty">{{ t('暂无数据') }}</div>
          <div v-else class="heatmap">
            <div class="heatmap-header">
              <div class="heat-row-label"></div>
              <div v-for="h in 24" :key="h" class="heat-col-label">{{ h - 1 }}</div>
            </div>
            <div v-for="m in machineList" :key="m" class="heat-row">
              <div class="heat-row-label">{{ m }}</div>
              <div v-for="h in 24" :key="h" class="heat-cell"
                :style="{ background: heatColor(getHeat(m, h - 1)) }"
                :title="t('{m} {h} 时 · {n} 条', { m, h: h - 1, n: getHeat(m, h - 1) })">
              </div>
            </div>
          </div>
        </el-card>
      </el-col>

      <!-- 納期遅延アラート -->
      <el-col :span="12">
        <el-card shadow="never" class="chart-card">
          <template #header>{{ t('交期预警（{n} 条）', { n: delayAlerts.length }) }}</template>
          <el-table :data="delayAlerts" border stripe size="small" max-height="320">
            <el-table-column prop="workOrderNo" :label="t('工单号')" width="155" />
            <el-table-column prop="productName" :label="t('产品名称')" min-width="120" />
            <el-table-column :label="t('计划完成')" width="110">
              <template #default="{ row }">{{ formatDate(row.planEndDate) }}</template>
            </el-table-column>
            <el-table-column :label="t('逾期')" width="80" align="center">
              <template #default="{ row }">
                <el-tag type="danger" size="small">{{ row.delayDays }}{{ t('天') }}</el-tag>
              </template>
            </el-table-column>
            <el-table-column :label="t('进度')" width="100">
              <template #default="{ row }">{{ row.progressRate }}%</template>
            </el-table-column>
          </el-table>
        </el-card>
      </el-col>
    </el-row>

    <el-row :gutter="12" style="margin-top: 12px;">
      <!-- 直近完了 -->
      <el-col :span="24">
        <el-card shadow="never" class="chart-card">
          <template #header>{{ t('最近完工（{n} 条）', { n: recentCompleted.length }) }}</template>
          <el-table :data="recentCompleted" border stripe size="small">
            <el-table-column prop="workOrderNo" :label="t('工单号')" width="160" />
            <el-table-column prop="productCd" :label="t('产品编码')" width="155" />
            <el-table-column prop="productName" :label="t('产品名称')" min-width="180" />
            <el-table-column prop="productionQty" :label="t('计划数量')" width="110" align="right" />
            <el-table-column prop="completedQty" :label="t('完工数量')" width="110" align="right" />
            <el-table-column :label="t('完成时间')" width="170">
              <template #default="{ row }">{{ formatDateTime(row.actualEndDate) }}</template>
            </el-table-column>
          </el-table>
        </el-card>
      </el-col>
    </el-row>
    </template>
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
import Overview from './Overview.vue'
const analysis=ref(false)
const router=useRouter()
const {summary,orders,p,trendFor,events}=usePlant()
const processProgress=computed(()=>group(orders.value.filter(o=>o.phase!=='Cancelled').flatMap(o=>o.steps.map((step,i)=>({name:step.name,state:i<o.completedProcessCount?2:i===o.step&&!['Draft','Released','Completed'].includes(o.phase)?1:0}))),r=>r.name).map(([processName,g])=>({processName,completed:g.filter(x=>x.state===2).length,inProgress:g.filter(x=>x.state===1).length,notStarted:g.filter(x=>!x.state).length})))
const trendDays=ref(14),dailyTrend=computed(()=>trendFor(trendDays.value)),loadTrend=()=>{}
const defectTop5=computed(()=>group(p.findings.filter(x=>recent(x.creationTime,30)),x=>x.category).map(([categoryName,g])=>({categoryCd:'',categoryName,count:sum(g,r=>r.quantity)})).sort((a,b)=>b.count-a.count).slice(0,5))
const heatmap=computed(()=>group(events.value.filter(x=>x.action==='Report'&&recent(x.at,7)),x=>x.machine+'|'+time(x.at).slice(11,13)).map(([key,g])=>({machineCd:g[0].machine,hour:+key.split('|')[1],count:g.length})))
const delayAlerts=computed(()=>orders.value.filter(x=>x.delayDays>0).sort((a,b)=>b.delayDays-a.delayDays))
const recentCompleted=computed(()=>orders.value.filter(o=>o.actualEndDate).sort((a,b)=>b.actualEndDate.localeCompare(a.actualEndDate)).slice(0,10))
function pct(p: any, key: 'notStarted' | 'inProgress' | 'completed') {
  const total = p.notStarted + p.inProgress + p.completed
  return total > 0 ? Math.round((p[key] / total) * 100) : 0
}

// ─── 折線図 ───
const chartW = 1100
const chartH = 240
const paddingTop = 10
const paddingBottom = 24
const paddingLeft = 40

const maxY = computed(() => {
  const arr = dailyTrend.value
  if (arr.length === 0) return 100
  const m = Math.max(...arr.map(x => Math.max(x.goodQty, x.defectQty)), 10)
  // 切り上げ
  return Math.ceil(m / 100) * 100 || m
})

function pointX(i: number) {
  if (dailyTrend.value.length <= 1) return paddingLeft
  return paddingLeft + ((chartW - paddingLeft - 25) * i / (dailyTrend.value.length - 1))
}
function pointY(v: number) {
  const range = chartH - paddingTop - paddingBottom
  return paddingTop + range - (v / Number(maxY.value)) * range
}

const goodPoints = computed(() => dailyTrend.value.map((p, i) => `${pointX(i)},${pointY(p.goodQty)}`).join(' '))
const defectPoints = computed(() => dailyTrend.value.map((p, i) => `${pointX(i)},${pointY(p.defectQty)}`).join(' '))

// ─── 円グラフ ───
const pieColors = ['#538be9', '#099987', '#efa944', '#dc6372', '#8396aa']
const pieSlices = computed(() => {
  const total = defectTop5.value.reduce((s, x) => s + x.count, 0)
  if (total === 0) return []
  let startAngle = -Math.PI / 2
  const cx = 100, cy = 100, r = 80
  return defectTop5.value.map((x, i) => {
    const angle = (x.count / total) * 2 * Math.PI - 0.000001
    const x1 = cx + r * Math.cos(startAngle)
    const y1 = cy + r * Math.sin(startAngle)
    const x2 = cx + r * Math.cos(startAngle + angle)
    const y2 = cy + r * Math.sin(startAngle + angle)
    const largeArc = angle > Math.PI ? 1 : 0
    const d = `M ${cx},${cy} L ${x1},${y1} A ${r},${r} 0 ${largeArc} 1 ${x2},${y2} Z`
    const slice = {
      d,
      color: pieColors[i % pieColors.length],
      label: `${x.categoryCd} ${x.categoryName || ''}`,
      value: x.count,
    }
    startAngle += angle
    return slice
  })
})

// ─── ヒートマップ ───
const machineList = computed(() => Array.from(new Set(heatmap.value.map(x => x.machineCd))).sort())
const heatMap = computed(() => {
  const m: Record<string, Record<number, number>> = {}
  for (const h of heatmap.value) {
    if (!m[h.machineCd]) m[h.machineCd] = {}
    m[h.machineCd]![h.hour] = h.count
  }
  return m
})
const maxHeat = computed(() => Math.max(1, ...heatmap.value.map(x => x.count)))

function getHeat(m: string, h: number) {
  return heatMap.value[m]?.[h] ?? 0
}
function heatColor(v: number) {
  if (v === 0) return '#fafafa'
  const intensity = v / maxHeat.value
  const r = 64
  const g = Math.round(158 - 80 * intensity)
  const b = Math.round(255 - 100 * intensity)
  return `rgb(${r}, ${g}, ${b})`
}

const formatDate=d=>d||'—',formatDateTime=time
</script>
<style scoped>
.mes-dashboard { padding: 16px; }

/* ─── KPI ─── */
.chart-card { min-height: 280px; }
.empty {
  display: flex; justify-content: center; align-items: center;
  min-height: 200px; color: #8396aa; font-size: 14px;
}

/* ─── process-bars ─── */
.process-bars { display: flex; flex-direction: column; gap: 8px; }
.proc-row {
  display: grid; grid-template-columns: 150px 1fr 120px; align-items: center; gap: 12px;
  font-size: 12px;
}
.proc-label { font-weight: 600; }
.proc-bar {
  display: flex; height: 18px; border-radius: 3px; overflow: hidden;
}
.proc-seg { height: 100%; transition: width 0.3s; }
.proc-count { text-align: right; font-size: 12px; }

/* ─── pie legend ─── */
.legend-list { flex: 1; display: flex; flex-direction: column; gap: 6px; font-size: 12px; }
.legend-row { display: flex; align-items: center; gap: 6px; }
.dot { width: 10px; height: 10px; border-radius: 50%; }
.legend-name { flex: 1; }
.legend-val { color: #606266; }

/* ─── heatmap ─── */
.heatmap { font-size: 11px; }
.heatmap-header { display: grid; grid-template-columns: 70px repeat(24, 1fr); margin-bottom: 4px; }
.heat-row { display: grid; grid-template-columns: 70px repeat(24, 1fr); }
.heat-row-label { padding: 2px 6px; font-weight: 600; }
.heat-col-label { text-align: center; color: #8396aa; }
.heat-cell {
  height: 22px; border: 1px solid white; cursor: default;
}
</style>

<style scoped>.mes-dashboard{padding:0;background:none}</style>
