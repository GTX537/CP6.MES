<script setup>
import {ref,reactive,computed,onMounted,watch} from 'vue'
import {useRoute} from 'vue-router'
import {api,actions} from '../../api'
import {usePlant,sum,time} from '../../plant'
const {orders,p,run,busy,reload,error,can}=usePlant()
const stock=ref([]),receipt=reactive({reference:'',code:'',lot:'',qty:1})
const jobs=computed(()=>orders.value.filter(x=>x.header?.materials.some(l=>l.tracked)&&!['Draft','Cancelled'].includes(x.phase)))
const id=ref(useRoute().query.order||jobs.value[0]?.id)
const job=computed(()=>jobs.value.find(x=>x.id===id.value))
const material=ref(''),lot=ref(''),qty=ref(1)
const plans=computed(()=>job.value?.header.materials.filter(x=>x.tracked)||[])
const lots=computed(()=>stock.value.filter(x=>x.code===material.value))
watch(id,()=>{material.value=plans.value[0]?.code||''},{immediate:true})
watch(lots,()=>{if(!lots.value.some(x=>x.lot===lot.value))lot.value=lots.value[0]?.lot||''},{immediate:true})
const log=computed(()=>job.value?.log.filter(e=>e.material===material.value)||[])
const total=(kind,all=false)=>sum(log.value.filter(e=>(all||e.lot===lot.value)&&e.action===kind),e=>e.qty)
const held=computed(()=>total('Reserve')-total('Unreserve')-total('Consume'))
const staged=computed(()=>total('Stage')-total('Unstage')-total('Consume'))
const remaining=computed(()=>(plans.value.find(x=>x.code===material.value)?.qty||0)-total('Reserve',true)+total('Unreserve',true)+total('Return',true))
async function load(){stock.value=await api('plant/stock')}
onMounted(()=>load().catch(e=>error.value=e.message))
function receive(){run(async()=>{await api('plant/stock',receipt);receipt.reference='';await load()})}
function move(action){run(async()=>{
 await api('orders/'+id.value+'/actions',{revision:job.value.revision,action,material:material.value,lot:lot.value,qty:qty.value,commandId:crypto.randomUUID()})
 await reload();await load()
})}
</script>
<template>
<article><div class="line"><h2>批次库存</h2><router-link to="/mes/work-order">新建工单</router-link></div>
<form v-if="can('Master')" @submit.prevent="receive" class="line">
<label>收货流水号<input required maxlength="100" v-model.trim="receipt.reference"></label>
<label>物料<select aria-label="物料" required v-model="receipt.code"><option v-for="m in p.masters.filter(m=>m.kind==='Material'&&m.active)" :value="m.code">{{m.code}} · {{m.name}}</option></select></label>
<label>收货批次<input required maxlength="64" v-model.trim="receipt.lot"></label>
<label>收货数量<input required type="number" min=".001" step=".001" v-model.number="receipt.qty"></label>
<button :disabled="busy" class="primary">登记入库</button></form>
<el-table :data="stock" border><el-table-column v-for="(title,k) in {code:'物料',lot:'批次',received:'累计入库',reserved:'工单预留',lineSide:'其中线边',consumed:'净耗用',available:'可预留'}" :key="k" :prop="k" :label="title"/></el-table>
<small>仅统计勾选库存管理的计划行。可预留 = 累计入库 − 工单预留 − 净耗用。线边库存属于已预留数量。</small></article>
<article><div class="line"><h2>工单用料</h2><router-link v-if="job" :to="'/mes/production-result?id='+id">执行台 →</router-link></div>
<el-empty v-if="!jobs.length" description="请先在制造工单的材料确认步骤勾选库存管理并下达工单"/>
<template v-else>
<div class="fieldgrid">
<label>工单<select v-model="id"><option v-for="x in jobs" :value="x.id">{{x.workOrderNo}} · {{x.productName}}</option></select></label>
<label>材料计划<select v-model="material"><option v-for="x in plans" :value="x.code">{{x.code}} · 计划 {{x.qty}}</option></select></label>
<label>库存批次<select v-model="lot"><option v-for="x in lots" :value="x.lot">{{x.lot}} · 可预留 {{x.available}}</option></select></label>
<label>操作数量<input type="number" step=".001" min=".001" v-model.number="qty"></label></div>
<div class="line">本单待预留 {{+remaining.toFixed(3)}}　该批预留 {{+held.toFixed(3)}}　其中线边 {{+staged.toFixed(3)}}　批次净耗 {{+(total('Consume')-total('Return')).toFixed(3)}}</div>
<div v-if="job&&can('Execute')&&!job.settlement" class="line">
<button v-for="a in ['Reserve','Stage','Consume','Return','Unstage','Unreserve']" :disabled="busy||!lot||!(qty>0)||!(['Consume','Return'].includes(a)?job.phase==='Running':['Reserve','Stage'].includes(a)?['Running','Released'].includes(job.phase):['Running','Released','Paused','Completed'].includes(job.phase))" @click="move(a)">{{actions[a]}}</button></div>
<div class="log" v-for="e in log"><b>{{actions[e.action]}}</b>{{e.lot}} × {{e.qty}}<small>{{e.actor}} · {{time(e.at)}}</small></div>
</template></article>
</template>
