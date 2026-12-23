<script setup>
import {computed} from 'vue'
import {Boxes,PackageCheck,ShieldAlert,Clock3,Plus,ArrowRight,ChartNoAxesCombined,PanelsTopLeft} from 'lucide-vue-next'
import {usePlant} from '../../plant'
import {labels} from '../../api'
const props=defineProps({processes:Array})
const analysis=defineModel()
const {summary,orders,can}=usePlant()
const palette={Running:'#0a9989',Completed:'#538ced',Released:'#82cfc4',Draft:'#bac9dc',Inspection:'#f3ac47',Paused:'#a38ae4',Rework:'#e7746c',Cancelled:'#8799a6'}
const phases=computed(()=>{
 let offset=0
 return Object.entries(palette).map(([key,color])=>{
  const count=orders.value.filter(o=>o.phase===key).length
  const share=count*100/(orders.value.length||1)
  const record={key,color,count,share,offset}
  offset+=share
  return record
 }).filter(x=>x.count)
})
const queue=computed(()=>orders.value.filter(o=>!['Cancelled','Completed'].includes(o.phase)).sort((a,b)=>(a.deliveryDate||'9999').localeCompare(b.deliveryDate||'9999')||b.priority-a.priority))
const metrics=computed(()=>{
 const s=summary.value
 return [
  [Boxes,'在制工单',s.inProgressCount,'今日完工 '+s.completedCount+' 单','#087f75','production-result'],
  [PackageCheck,'今日报工良品',s.totalGoodQty,'报工总数 '+(s.totalGoodQty+s.totalDefectQty).toLocaleString()+' 件','#4179d6','production-result-list'],
  [ShieldAlert,'今日报工不良率',s.totalGoodQty+s.totalDefectQty?s.defectRate+'%':'—','一次不良 '+s.totalDefectQty+' 件','#865ccf','defect'],
  [Clock3,'逾期工单',s.delayedCount,'未完工 '+queue.value.length+' 单','#cf7511','work-order-list']
 ]
})
const bars=computed(()=>props.processes.map(x=>({...x,total:x.completed+x.inProgress+x.notStarted})).sort((a,b)=>b.total-a.total))
</script>
<template>
<div class="overview">
 <div class="switcher">
  <button @click="analysis=!analysis"><component :is="analysis?PanelsTopLeft:ChartNoAxesCombined"/>{{analysis?'返回总览':'趋势分析'}}</button>
  <router-link v-if="can('Plan')" to="/mes/work-order"><Plus/>新建工单</router-link>
 </div>
 <div class="kpi-row">
  <router-link class="box" v-for="[icon,title,value,hint,color,path] in metrics" :key="path" :to="'/mes/'+path" :style="{'--tint':color}">
   <span>{{title}}</span><component :is="icon"/><strong>{{value.toLocaleString()}}</strong><small>{{hint}}</small>
  </router-link>
 </div>
 <template v-if="!analysis">
 <div class="charts">
  <div class="box">
   <div class="caption">工序进度<div class="keys"><span v-for="(text,i) in ['已完工','在制','未开工']" :key="text"><i :class="'seg'+i"/>{{text}}</span></div></div>
   <div class="bars" v-if="bars.length">
    <div v-for="row in bars" :key="row.processName" class="track">
     <span>{{row.processName}}</span>
     <div :style="{width:row.total*100/bars[0].total+'%'}">
      <div v-for="(n,i) in [row.completed,row.inProgress,row.notStarted]" :key="i" :class="'seg'+i" :style="{width:n*100/row.total+'%'}" :title="['已完工','在制','未开工'][i]+' '+n">{{n&&n/bars[0].total>.055?n:''}}</div>
     </div><b>{{row.total}}</b>
    </div>
   </div>
   <el-empty v-else description="暂无工序" :image-size="78"/>
  </div>
  <div class="box">
   <div class="caption">工单状态<router-link to="/mes/work-order-list">全部工单<ArrowRight/></router-link></div>
   <div class="distribution">
    <div class="ring">
     <svg viewBox="0 0 120 120"><circle cx="60" cy="60" r="51" stroke="#eef2f5"/>
      <circle v-for="s in phases" :key="s.key" cx="60" cy="60" r="51" pathLength="100" :stroke="s.color" :stroke-dasharray="Math.max(s.share*.7,s.share-(phases.length===1?0:.6))+' 100'" :stroke-dashoffset="-s.offset"><title>{{labels[s.key]}} {{s.count}}</title></circle>
     </svg>
     <strong>{{orders.length}}</strong>工单总数
    </div>
    <div><div class="phase" v-for="s in phases" :key="s.key"><i :style="{background:s.color}"/>{{labels[s.key]}}<b>{{s.count}}</b></div></div>
   </div>
  </div>
 </div>
 <div class="box delivery">
  <div class="caption">交期跟踪<router-link to="/mes/planning-board">排程计划板<ArrowRight/></router-link></div>
  <div class="scroll-orders"><div class="order"><span v-for="h in ['工单号','产品名称','当前工序','工单状态','生产进度','交货日期','操作']" :key="h">{{h}}</span></div>
   <div class="order" v-for="o in queue.slice(0,6)" :key="o.id">
    <router-link :to="'/mes/work-order?id='+o.id">{{o.workOrderNo}}</router-link>
    <span>{{o.productName||o.productCd}}</span><span>{{o.op.name}}</span>
    <span><em :style="{color:({Released:'#137e71',Draft:'#586e89',Inspection:'#aa660c',Paused:'#7855b9'})[o.phase]||palette[o.phase],background:palette[o.phase]+'15'}">{{labels[o.phase]}}</em></span>
    <div class="completion"><div><div :style="{width:o.progressRate+'%'}"/></div>{{o.progressRate}}%</div>
    <span :style="{color:o.delayDays?'#d44f4f':''}">{{o.deliveryDate||'未指定'}} {{o.delayDays?'逾期':''}}</span>
    <router-link :to="'/mes/production-result?id='+o.id">执行台</router-link>
   </div>
  </div>
  <el-empty v-if="!queue.length" description="暂无待交付工单" :image-size="58"/>
 </div>
 </template>
</div>
</template>
<style scoped>
.overview{position:relative;font-variant-numeric:tabular-nums;--space:18px}
.switcher,.switcher a,.switcher button,.caption a,.keys,.keys span,.phase,.completion{display:flex;align-items:center;gap:7px}
.switcher{position:absolute;right:0;top:-58px;gap:10px}.switcher a,.switcher button{height:36px;padding:0 15px;border-radius:7px;font-size:14px;font-weight:500}.switcher a{color:white;background:var(--teal)}.switcher a:hover{background:#07685e}
.kpi-row,.charts{display:grid;gap:var(--space);grid-template-columns:repeat(4,minmax(0,1fr));margin-bottom:var(--space)}
.box{background:white;border:1px solid var(--edge);border-radius:13px;padding:20px 22px;box-shadow:0 2px 5px #2b435503;min-width:0}
.kpi-row a{position:relative;color:#506679;font-weight:500;transition:.2s}.kpi-row a:hover{border-color:var(--tint);transform:translateY(-2px)}
.kpi-row svg{position:absolute;right:18px;top:17px;color:var(--tint);width:38px;height:38px;padding:9px;background:color-mix(in srgb,var(--tint) 10%,white);border-radius:11px}
.overview strong{display:block;font-size:33px;line-height:1.2;letter-spacing:-1px;color:var(--ink);margin:10px 0 5px;font-weight:650}.overview small,.keys,.ring{font-size:12px;color:var(--dim)}
.charts{grid-template-columns:1.45fr 1fr}.caption{display:flex;align-items:center;justify-content:space-between;font-size:16px;font-weight:650;margin-bottom:18px}.caption a,.order a{font-size:13px;color:var(--teal);font-weight:500}.caption svg{width:15px}.keys{font-weight:400;gap:16px}.overview i{display:inline-block;width:9px;height:9px;border-radius:3px}
.bars{height:224px;overflow:auto}.track{display:grid;grid-template-columns:79px 1fr 32px;align-items:center;font-size:13px;height:28px;color:#44596a}.track>div{display:flex;border-radius:4px;overflow:hidden;height:17px;text-align:center;font:11px/17px system-ui;color:white}.track b{text-align:right;font-weight:550}.seg0{background:#119b8c}.seg1{background:#639af1}.seg2{background:#e2eaf2;color:#52667a}
.distribution{display:grid;grid-template-columns:54% 1fr;gap:6%;align-items:center;height:224px}.ring{position:relative;display:flex;flex-direction:column;align-items:center;justify-content:center;width:100%;max-width:202px;aspect-ratio:1;margin:auto}.ring svg{position:absolute;inset:0;width:100%;stroke-width:14;fill:none;transform:rotate(-90deg)}.ring strong{margin:0 0 3px}.phase{height:28px;font-size:13px;color:#516373}.phase b{margin-left:auto;color:var(--ink)}
.delivery{padding:20px 0 5px;overflow:hidden}.delivery .caption{padding:0 22px}.scroll-orders{overflow:auto}.order{display:grid;grid-template-columns:1.3fr 1.4fr 1fr 1fr 1.5fr 1.35fr 52px;gap:10px;align-items:center;min-width:885px;padding:15px 22px;color:#374d60;font-size:13px;border-top:1px solid #edf1f4}.order:first-child{background:#f6f8fa;padding-block:10px;color:#627589}.order:hover{background:#f6fafb}.order em{float:none;font-style:normal;font-weight:550}.completion>div{width:64%;height:6px;background:#e9eff3;border-radius:6px;overflow:hidden}.completion>div div{background:#0c9f90;height:100%}
@media(max-width:1160px){.charts{grid-template-columns:1.25fr 1fr}.box:not(.delivery){padding:16px}.kpi-row svg{width:28px;height:28px;padding:5px;top:12px;right:10px}}
@media(max-width:1000px){.charts{grid-template-columns:1fr}.kpi-row{grid-template-columns:repeat(2,1fr)}.overview{--space:12px}}
@media(max-width:720px){.switcher{position:static;margin-bottom:12px}.keys{gap:6px}.kpi-row svg{display:none}.overview strong{font-size:27px}.track{grid-template-columns:66px 1fr 26px}}
</style>
