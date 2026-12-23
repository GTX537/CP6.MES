<script setup>
import ProcessReview from './ProcessReview.vue'


import MachineTimeline from "./MachineTimeline.vue"
import {computed,ref} from 'vue'
import {useRoute} from 'vue-router'
import {api,labels} from '../../api'
import {usePlant,day,time,iso,sum} from '../../plant'
const {p,orders,lookup,run,reload,can,busy}=usePlant()
const open=computed(()=>orders.value.filter(x=>['Draft','Released'].includes(x.phase)).sort((a,b)=>b.priority-a.priority))
const id=ref(useRoute().query.order||open.value[0]?.id)
const start=ref(new Date(Date.now()-new Date().getTimezoneOffset()*60000+3600000).toISOString().slice(0,16))
const machine=ref(''),auto=ref(true)
const filtered=computed(()=>p.slots.filter(s=>!machine.value||machine.value===s.machine))
const tasks=computed(()=>filtered.value.map(x=>{
 const o=lookup.value.get(x.orderId),op=o.steps[x.step],hours=(Date.parse(x.end)-Date.parse(x.start))/3600000
 return {...x,no:o.workOrderNo,operation:op.name,center:op.center,begin:time(x.start),finish:time(x.end),hours:+hours.toFixed(2),phase:labels[o.phase],blocked:p.stops.some(t=>t.machine===x.machine&&t.start<x.end&&t.end>x.start)}
}))
const capacity=computed(()=>p.masters.filter(m=>m.kind==='Center').map(m=>({name:m.name,capacity:m.resource?.hours??8,load:+sum(tasks.value.filter(t=>t.center===m.code&&day(t.start)===day(start.value)),x=>x.hours).toFixed(2)})))
const review=ref(),batch=ref([])
function preview(){run(async()=>{
 const key=await api('plant/arrangement-previews',{orders:batch.value.map(orderId=>({orderId,start:iso(start.value),automatic:auto.value,stamp:lookup.value.get(orderId).stamp}))})
 await review.value.load(key)
})}
function arrange(){run(async()=>{
 await api('plant/schedule',{orderId:id.value,start:iso(start.value),automatic:auto.value,stamp:lookup.value.get(id.value).stamp})
 await reload();await review.value.load()
})}
</script>
<template><article>
<div class="line"><h2>生产排程</h2><router-link to="/mes/work-order">新建工单</router-link></div>
<div class="line"><label>待排工单<select v-model="id"><option v-for="o in open" :value="o.id">{{o.workOrderNo}} · {{o.product}} · {{o.plan}} 件</option></select></label>
<label>起始时间（本机时区）<input type="datetime-local" v-model="start"></label><el-switch v-model="auto" active-text="避让冲突自动顺排"/><button v-if="can('Plan')" class="primary" :disabled="busy||!id||!start" @click="arrange">保存排程</button></div>
<div class="line" v-if="can('Plan')"><el-select v-model="batch" multiple placeholder="按排入先后选择工单" style="width:65%">
<el-option v-for="x in open" :key="x.id" :value="x.id" :label="x.workOrderNo+' · '+x.productName"/></el-select>
<button :disabled="busy||!batch.length||!start" @click="preview">生成批量预览</button></div>
<div class="fieldgrid"><div v-for="c in capacity" class="panel">{{c.name}}　当日排入 {{c.load}} / {{c.capacity}} 小时<el-progress :percentage="Math.min(100,Math.round(100*c.load/c.capacity))" :status="c.load>c.capacity?'exception':'success'"/></div></div>
</article><ProcessReview kind="Schedule" ref="review"/><article><MachineTimeline />
<div class="line"><h3>设备队列 · 上海时间</h3><select v-model="machine"><option value="">所有设备</option><option v-for="m in p.masters.filter(x=>x.kind==='Machine')">{{m.code}}</option></select></div>
<el-table :data="tasks" border stripe><el-table-column label="工单" min-width="156"><template #default="{row}"><router-link :to="'/mes/planning-board/operations/'+row.id">{{row.no}}</router-link></template></el-table-column>
<el-table-column label="设备" width="90"><template #default="{row}"><router-link :to="'/mes/resource-queues/'+row.machine">{{row.machine}}</router-link></template></el-table-column>
<el-table-column prop="operation" label="工序"/><el-table-column prop="begin" label="开始" width="156"/><el-table-column prop="finish" label="结束" width="156"/><el-table-column prop="hours" label="小时"/><el-table-column prop="planner" label="安排人"/>
<el-table-column label="状态"><template #default="{row}"><el-tag :type="row.blocked?'danger':'info'">{{row.blocked?'停机冲突':row.phase}}</el-tag></template></el-table-column></el-table>
</article></template>
