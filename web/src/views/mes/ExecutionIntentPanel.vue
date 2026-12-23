<script setup>
import {ref,computed,onMounted,reactive} from 'vue'
import {api} from '../../api'
import {usePlant,day,code} from '../../plant'
const {p,run,busy,error,reload,can}=usePlant()
const routes=computed(()=>p.masters.filter(x=>x.kind==='Route'&&x.active))
const rows=ref([]),filter=ref(''),reason=ref({})
const form=reactive({key:'',purpose:'TRIAL',baseline:'',route:routes.value[0]?.code,from:0,until:10})
const selected=computed(()=>routes.value.find(x=>x.code===form.route))
const header=reactive({customer:'',salesNo:'',lot:'',priority:1,due:day(Date.now()+604800000),materials:[]})
async function load(){rows.value=await api('plant/processes/Intent')}
onMounted(()=>load().catch(e=>error.value=e.message))
function submit(){run(async()=>{
 await api('intake/execution-intents',{...form,version:selected.value.stamp,header})
 form.key='';filter.value='';await load()
})}
function decide(row,approve){run(async()=>{
 await api('intake/execution-intents/'+row.id,{approve,reason:reason.value[row.id]})
 await reload();await load()
})}
</script>
<template>
<article><div class="line"><h2>工程执行意图</h2><input v-model.trim="filter" placeholder="查找原执行键"></div>
<form v-if="can('Plan')" @submit.prevent="submit">
<div class="fieldgrid">
<label>执行键<input required maxlength="100" v-model.trim="form.key"></label>
<label>用途<select v-model="form.purpose"><option value="TRIAL">试制</option><option value="ENGINEERING">工程</option></select></label>
<label>技术基线编号<input v-model.trim="form.baseline" required></label>
<label>技术路线<select v-model="form.route" required><option v-for="r in routes" :value="r.code">{{r.code}} · {{r.name}}</option></select></label>
<label>起始序号（含）<input type="number" min="0" v-model.number="form.from" required></label>
<label>截止序号（不含）<input type="number" :min="form.from+1" v-model.number="form.until" required></label>
<label>交付日期<input type="date" required v-model="header.due"></label>
</div><div class="line"><button class="primary" :disabled="busy||!selected">登记意图</button><small>数量 {{form.until-form.from}} 件 · 本地路线版本 {{selected?.stamp}}</small></div></form>
<div v-for="r in rows.filter(x=>x.number.includes(filter))" class="log">
<b>{{r.number}}</b><span>{{r.input.baseline}} · {{r.input.route}}　[{{r.input.from}}, {{r.input.until}})</span>
<router-link v-if="r.result?.orderId" :to="'/mes/work-order?id='+r.result.orderId">{{code(r.result.orderId)}}</router-link>
<span v-else-if="r.result">永久关闭 · {{r.result.reason}}</span>
<div class="line" v-else-if="can('Plan')"><input placeholder="接收或关闭原因" v-model.trim="reason[r.id]"><button :disabled="busy||!reason[r.id]" @click="decide(r,true)">接收并创建工单</button><button :disabled="busy||!reason[r.id]" @click="decide(r,false)">永久关闭</button></div>
<span v-else>等待计划员处理</span></div></article>
</template>
