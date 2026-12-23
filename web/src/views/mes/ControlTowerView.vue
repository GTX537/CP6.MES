<!-- Adapted from CP6 @ 3d500cf / ControlTowerView.vue -->
<template>
  <div class="control-tower" :class="{ fullscreen: isFullscreen }">
    <!-- ヘッダー -->
    <div class="tower-header">
      <div class="title">
        <RadioTower class="logo"/>
        CP6 MES　生产控制塔
      </div>
      <div class="header-info">
        <span class="clock">{{ clock }}</span>
        <span class="sep">|</span>
        <span :class="['hub-status', hubConnected ? 'ok' : 'ng']">
          {{ hubConnected ? '● 实时' : online?'○ 15s 轮询':'○ 离线' }}
        </span>
        <el-button size="small" :icon="isFullscreen ? Close : FullScreen" aria-label="切换全屏" circle @click="toggleFullscreen" style="margin-left: 16px;" />
        <el-button size="small" :icon="Back" aria-label="返回" circle @click="$router.back()" style="margin-left: 4px;" />
      </div>
    </div>


    <!-- 4 象限 -->
    <div class="grid">
      <!-- 左上：KPI -->
      <div class="quad q-kpi">
        <div class="quad-title">{{ t('今日概况') }}</div>
        <div class="kpi-grid">
          <div class="kpi-cell blue">
            <div class="cell-label">{{ t('在制工单') }}</div>
            <div class="cell-value">{{ summary.inProgressCount }}</div>
            <div class="cell-sub">{{ t('完工') }} {{ summary.completedCount }}</div>
          </div>
          <div class="kpi-cell green">
            <div class="cell-label">{{ t('良品数') }}</div>
            <div class="cell-value">{{ summary.totalGoodQty }}</div>
          </div>
          <div class="kpi-cell red">
            <div class="cell-label">{{ t('不良率') }}</div>
            <div class="cell-value">{{ summary.defectRate }}%</div>
            <div class="cell-sub">{{ t('一次不良') }} {{ summary.totalDefectQty }}</div>
          </div>
          <div class="kpi-cell orange">
            <div class="cell-label">{{ t('逾期工单') }}</div>
            <div class="cell-value">{{ summary.delayedCount }}</div>
          </div>
        </div>
      </div>

      <!-- 右上：設備状態グリッド -->
      <div class="quad q-machines">
        <div class="quad-title">{{ t('设备状态（{n} 台）', { n: machines.length }) }}</div>
        <div class="machine-grid">
          <div v-for="m in machines" :key="m.machineCd"
            class="m-cell"
            :class="'light-' + getLight(m.status)"
            :title="`${m.machineName} | ${getStatusLabel(m.status)} | OEE ${m.todayOee ?? '-'}%`">
            <div class="m-cd">{{ m.machineCd }}</div>
            <div class="machine-name">{{m.machineName}}</div><div class="m-stat">{{ getStatusLabel(m.status) }}</div>
            <div v-if="m.todayOee != null" class="m-oee">{{ m.todayOee }}%</div>
          </div>
        </div>
      </div>

      <!-- 左下：日次生産推移 -->
      <div class="quad q-trend">
        <div class="quad-title">{{ t('每日报工趋势（14 天）') }}</div>
        <svg v-if="trend.length > 0" :viewBox="'0 0 ' + trendW + ' ' + trendH" preserveAspectRatio="none" class="trend-svg">
          <g v-for="i in 4" :key="'gy'+i">
            <line x1="0" :x2="trendW"
              :y1="(trendH * (i - 1) / 4)" :y2="(trendH * (i - 1) / 4)"
              stroke="rgba(255,255,255,0.08)" stroke-width="1" />
          </g>
          <polyline :points="goodPoints" fill="none" stroke="#2dbba4" stroke-width="2" />
          <polyline :points="defectPoints" fill="none" stroke="#F56C6C" stroke-width="2" />
          <g v-for="(p, i) in trend" :key="'p'+i">
            <circle :cx="trendX(i)" :cy="trendY(p.goodQty)" r="3" fill="#2dbba4" />
            <circle :cx="trendX(i)" :cy="trendY(p.defectQty)" r="3" fill="#F56C6C" />
          </g>
        </svg>
        <div class="trend-legend">
          <span><span class="dot" style="background:#2dbba4;"></span>{{ t('一次合格') }}</span>
          <span><span class="dot" style="background:#F56C6C;"></span>{{ t('一次不良') }}</span>
        </div>
      </div>

      <!-- 右下：実時間イベント + 遅延アラート -->
      <div class="quad q-events">
        <div class="quad-title">
          {{ t('车间动态') }}
          <span class="event-count">{{ t('最新 {n} 条', { n: events.length }) }}</span>
        </div>
        <div class="event-list">
          <transition-group name="event">
            <div v-for="ev in events" :key="ev.id" class="event-row" :class="'ev-' + ev.type">
              <span class="ev-time">{{ ev.time }}</span>
              <span class="ev-tag">{{ ev.tag }}</span>
              <span class="ev-msg">{{ ev.msg }}</span>
            </div>
          </transition-group>
          <div v-if="events.length === 0" class="empty">{{ t('等待新动态') }}</div>
        </div>

        <div class="quad-title" style="margin-top: 12px;">
          {{ t('交期预警 TOP 5') }}
        </div>
        <div class="delay-list">
          <div v-for="d in delayAlerts.slice(0, 5)" :key="d.workOrderNo" class="delay-row">
            <span class="d-no">{{ d.workOrderNo }}</span>
            <span class="d-name">{{ d.productName || '-' }}</span>
            <span class="d-days">{{ t('逾期 {n} 天', { n: d.delayDays }) }}</span>
          </div>
          <div v-if="delayAlerts.length === 0" class="empty">{{ t('无逾期') }}</div>
        </div>
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import {HubConnectionBuilder,HttpTransportType,LogLevel} from '@microsoft/signalr'
import {RadioTower} from "lucide-vue-next"
import {ref,computed,reactive,onMounted,onBeforeUnmount} from 'vue'
import {useRouter} from 'vue-router'
import {ElMessageBox} from 'element-plus'
import {Back,FullScreen,Close,Refresh,Search,Download,RefreshLeft} from '@element-plus/icons-vue'
import {usePlant,day,time,group,sum,percent,recent,phaseCodes,csv} from '../../plant'
import {actions,labels,api} from '../../api'
const t=(key,args={})=>key.replace(/\{(\w+)\}/g,(_,k)=>args[k]??'')
const router=useRouter()
const {resources:machines,summary,orders,events:ev,trendFor,reload}=usePlant()
const clock=ref(time(Date.now())),isFullscreen=ref(false),hubConnected=ref(false),online=ref(true)
const toggleFullscreen=()=>isFullscreen.value=!isFullscreen.value
const events=computed(()=>ev.value.slice(0,15).map(x=>({id:x.id,time:time(x.at).slice(11),tag:actions[x.action],msg:x.workOrderNo+' · '+x.machine+' · '+x.actor,type:'production'})))
const delayAlerts=computed(()=>orders.value.filter(x=>x.delayDays).sort((a,b)=>b.delayDays-a.delayDays).slice(0,5))
const getLight=s=>({'运行':'green','空闲':'gray','停机':'red','暂停':'yellow'}[s]||'gray'),getStatusLabel=s=>s
const trend=computed(()=>trendFor(14)),trendW=520,trendH=160,trendX=i=>i*40
const trendY=v=>155-v*150/Math.max(1,...trend.value.map(x=>Math.max(x.goodQty,x.defectQty)))
const points=k=>computed(()=>trend.value.map((x,i)=>trendX(i)+','+trendY(x[k])).join(' '))
const goodPoints=points('goodQty'),defectPoints=points('defectQty')
const hub=new HubConnectionBuilder().withUrl('/hubs/production',{transport:HttpTransportType.WebSockets,skipNegotiation:true})
 .configureLogging(LogLevel.None).withAutomaticReconnect().build()
async function sync(){
 clock.value=time(Date.now())
 try{await reload();online.value=true}catch{online.value=false;hubConnected.value=false}
}
let pending
hub.on('ProductionChanged',()=>{clearTimeout(pending);pending=setTimeout(sync,180)})
hub.onreconnecting(()=>hubConnected.value=false)
hub.onreconnected(()=>{hubConnected.value=true;sync()})
hub.onclose(()=>hubConnected.value=false)
onMounted(async()=>{try{await hub.start();hubConnected.value=true;await sync()}catch{hubConnected.value=false}})
const timer=setInterval(sync,15000)
onBeforeUnmount(()=>{clearInterval(timer);clearTimeout(pending);hub.stop()})
</script>
<style scoped>
.control-tower {
  background: #0c1a2c;
  color: #e0e6ed;
  min-height: 100vh;
  padding: 16px;
  font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', sans-serif;
}
.control-tower.fullscreen { position:fixed;inset:0;z-index:5000;overflow:auto;padding:12px; }

/* ─── Header ─── */
.tower-header {
  display: flex; justify-content: space-between; align-items: center;
  margin-bottom: 12px;
  padding: 8px 16px;
  background: linear-gradient(90deg, rgba(64,158,255,0.15), transparent);
  border-radius: 6px;
  border-left: 4px solid #6db3ff;
}
.title { font-size: 24px; font-weight: 700; display: flex; gap: 10px; align-items: center; }
.logo { color: #6db3ff; font-size: 28px; }
.header-info { display: flex; align-items: center; gap: 10px; font-size: 14px; }
.clock { font-family: 'Consolas', monospace; color: #66B1FF; font-size: 16px; }
.sep { color: rgba(255,255,255,0.2); }
.hub-status.ok { color: #2dbba4; }
.hub-status.ng { color: #F56C6C; }

/* ─── 4 象限 ─── */
.grid {
  display: grid;
  grid-template-columns: 1fr 1fr;
  grid-template-rows: 1fr 1fr;
  gap: 12px;
  height: calc(100vh - 100px);
}
.quad {
  background: linear-gradient(135deg, rgba(255,255,255,0.04), rgba(255,255,255,0.02));
  border: 1px solid rgba(64,158,255,0.2);
  border-radius: 8px;
  padding: 12px;
  display: flex;
  flex-direction: column;
  overflow: hidden;
}
.quad-title {
  font-size: 14px;
  color: #6db3ff;
  border-bottom: 1px solid rgba(64,158,255,0.15);
  padding-bottom: 6px;
  margin-bottom: 10px;
  display: flex; justify-content: space-between; align-items: center;
}

/* ─── KPI ─── */
.kpi-grid {
  display: grid; grid-template-columns: 1fr 1fr; gap: 12px;
  flex: 1;
}
.kpi-cell {
  border-radius: 6px; padding: 16px;
  display: flex; flex-direction: column; justify-content: center;
}
.cell-label { font-size: 13px; opacity: 0.85; }
.cell-value { font-size: 42px; font-weight: 800; line-height: 1; margin-top: 4px; }
.cell-sub { font-size: 12px; opacity: 0.75; margin-top: 4px; }





/* ─── 設備グリッド ─── */
.machine-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(110px, 1fr));
  gap: 8px;
  flex: 1; overflow-y: auto;
}
.m-cell {
  border-radius: 6px;
  padding: 10px 6px;
  text-align: center;
  font-size: 11px;
  color: white;
  position: relative;
}
.m-cell::before {
  content: ''; position: absolute; top: 5px; right: 5px;
  width: 8px; height: 8px; border-radius: 50%; background: white;
  background:var(--accent);top:12px;right:12px;
}
@keyframes blink { 0%,50%{opacity:1;} 51%,100%{opacity:0.3;} }





.m-cd { font-weight: 700; font-size: 13px; }
.m-stat { font-size: 11px; opacity: 0.9; margin-top: 2px; }
.m-oee { font-size: 14px; font-weight: 600; margin-top: 2px; }

/* ─── 折線 ─── */
.trend-svg { width: 100%; height: calc(100% - 30px); }
.trend-legend {
  display: flex; gap: 16px; font-size: 12px; justify-content: center;
  margin-top: 4px;
}
.dot { display: inline-block; width: 10px; height: 10px; border-radius: 50%; margin-right: 4px; vertical-align: middle; }

/* ─── イベント ─── */
.event-list {
  height: 200px; overflow-y: auto;
  font-size: 12px;
}
.event-row {
  display: grid; grid-template-columns: 80px 60px 1fr; gap: 8px;
  padding: 4px 8px;
  border-radius: 3px;
  margin-bottom: 3px;
  align-items: center;
}
.ev-time { color: #909399; font-family: 'Consolas', monospace; }
.ev-tag { padding: 1px 6px; border-radius: 3px; font-size: 10px; text-align: center; font-weight: 600; }
.ev-prod .ev-tag { background: #2dbba4; color: white; }
.ev-defect .ev-tag { background: #F56C6C; color: white; }
.ev-machine .ev-tag { background: #E6A23C; color: white; }
.ev-wo .ev-tag { background: #6db3ff; color: white; }
.ev-downtime .ev-tag { background: #909399; color: white; }
.ev-msg { color: #e0e6ed; }

.event-enter-active { transition: all 0.3s ease; }
.event-leave-active { transition: all 0.2s ease; }
.event-enter-from { opacity: 0; transform: translateX(-20px); }
.event-leave-to { opacity: 0; transform: translateX(20px); }

.delay-list { font-size: 12px; }
.delay-row {
  display: grid; grid-template-columns: 140px 1fr 100px; gap: 8px;
  padding: 4px 8px;
  border-bottom: 1px dashed rgba(255,255,255,0.08);
}
.d-no { font-family: 'Consolas', monospace; color: #66B1FF; }
.d-days { color: #F56C6C; text-align: right; font-weight: 600; }

.empty {
  text-align: center; padding: 30px; color: #606266; font-style: italic;
}
.event-count {
  font-size: 11px; color: #909399; font-weight: normal;
}

.control-tower{border-radius:14px;background:#0d1d2a;font-family:var(--el-font-family)}
.control-tower.fullscreen{border-radius:0}
.tower-header{background:none;padding:9px 4px 15px}
.logo,.hub-status.ok{color:#4cd6bf}
.quad{background:#132636;border-color:#273d4e;padding:17px;border-radius:12px}
.quad-title{font-size:16px;font-weight:600;color:#e3eef7;padding-bottom:12px;margin-bottom:15px}
.blue,.light-blue{--accent:#77b8ff}.green,.light-green{--accent:#4cd6ba}.orange,.light-yellow{--accent:#ffc367}.red,.light-red{--accent:#ff8388}.light-gray{--accent:#92a8b9}
.kpi-cell,.m-cell{background:color-mix(in srgb,var(--accent) 8%,#112535);border:1px solid color-mix(in srgb,var(--accent) 20%,#112535);border-radius:10px}
.cell-value{font-size:36px;font-weight:600;color:var(--accent);margin:10px 0 4px}
.m-cell{display:flex;flex-direction:column;align-items:center;justify-content:center;gap:4px}
.m-cd{font-size:16px}.machine-name{font-size:12px;color:#b0c5d6}.m-stat{font-size:13px;color:var(--accent)}
@media(max-width:1050px){.grid{height:auto;grid-template-columns:1fr;grid-template-rows:auto}.quad{min-height:310px}.tower-header{flex-wrap:wrap;gap:10px}.clock,.sep{display:none}.cell-value{font-size:24px}.kpi-cell{padding:10px}.control-tower{padding:10px}}
</style>
