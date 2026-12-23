<script setup>
import ExecutionIntentPanel from "./ExecutionIntentPanel.vue"
import {ref,computed,onMounted} from 'vue'
import {api} from '../../api'
import {usePlant,day,code,time} from '../../plant'
const {p,run,busy,can,reload,error}=usePlant()
const routes=computed(()=>p.masters.filter(x=>x.kind==='Route'&&x.active))
const rows=ref([]),salesNo=ref(''),customer=ref(''),due=ref(day(Date.now()+604800000)),lines=ref([])
function add(){lines.value.push({route:routes.value[0]?.code||'',plan:100,lot:'',priority:1})}
async function load(){rows.value=await api('plant/processes/Sales')}
onMounted(()=>{add();load().catch(e=>error.value=e.message)})
function expand(){run(async()=>{
 await api('intake/expand-from-order',{salesNo:salesNo.value,lines:lines.value.map((x,i)=>({line:String(i+1),order:{route:x.route,plan:x.plan,header:{due:due.value,customer:customer.value,salesNo:salesNo.value,priority:x.priority,lot:x.lot,materials:[]}}}))})
 await reload();await load();salesNo.value='';lines.value=[];add()
})}
</script>
<template>
<article v-if="can('Plan')"><form @submit.prevent="expand">
<div class="line"><h2>销售订单转工单</h2><button type="button" @click="add">添加订单行</button><button class="primary" :disabled="busy||!routes.length">展开为草稿</button></div>
<div class="fieldgrid"><label>销售单号<input required v-model.trim="salesNo" maxlength="64"></label><label>客户<input required v-model.trim="customer"></label><label>交货日期<input required type="date" v-model="due"></label></div>
<div class="line" v-for="(line,i) in lines" :key="i">
<b>{{i+1}}</b><label>产品 / 工艺路线<select required v-model="line.route"><option v-for="r in routes" :value="r.code">{{r.parent}} · {{r.name}}</option></select></label>
<label>数量<input type="number" required min="1" max="1000000" v-model.number="line.plan"></label>
<label>生产批次<input v-model.trim="line.lot"></label><label>优先级<select v-model.number="line.priority"><option value="1">普通</option><option value="2">紧急</option><option value="3">特急</option></select></label>
<button type="button" :disabled="lines.length===1" @click="lines.splice(i,1)">删除</button></div>
<small>一行生成一张工单，使用所选路线的当前版本。所有订单行通过校验后一起保存。</small></form></article>
<article><h3>展开记录</h3><el-empty v-if="!rows.length" description="暂无销售订单"/>
<div class="log" v-for="row in rows" :key="row.id"><b>{{row.number}}</b><span>{{row.input.lines[0].order.header.customer}}</span>
<div><div v-for="x in row.result"><router-link :to="'/mes/work-order?id='+x.orderId">行 {{x.line}} · {{code(x.orderId)}}</router-link></div></div>
<small>{{row.actor}} · {{time(row.at)}}</small></div></article>
<ExecutionIntentPanel/>
</template>
