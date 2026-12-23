<script setup>
import {ref,computed,onMounted,reactive} from 'vue'
import {api} from '../../api'
import {usePlant,code,time} from '../../plant'
const {orders,run,busy,can,reload,error}=usePlant()
const rows=ref([]),selected=ref(),form=reactive({orderId:'',number:'',quantity:1,reason:''}),check=ref({})
const remaining=o=>o.good-rows.value.filter(x=>x.subject===o.id).reduce((n,r)=>n+r.input.quantity,0)
const available=computed(()=>orders.value.filter(x=>x.phase==='Completed'&&remaining(x)>0))
async function load(){rows.value=await api('plant/processes/Return')}
onMounted(()=>load().catch(e=>error.value=e.message))
function apply(){run(async()=>{await api('plant/returns',form);form.number=form.orderId=form.reason='';await load();await reload()})}
function inspect(row){selected.value=row;check.value={passed:row.input.quantity,disposition:'隔离',note:''}}
function finish(){run(async()=>{
 const rejected=selected.value.input.quantity-check.value.passed
 await api('plant/returns/'+selected.value.id+'/inspection',{...check.value,rejected,disposition:rejected?check.value.disposition:'合格'})
 selected.value=null;await load();await reload()
})}
</script>
<template>
<article v-if="can('Quality')"><form @submit.prevent="apply">
<div class="line"><h2>登记客户退货</h2><button class="primary" :disabled="busy">提交退货申请</button></div>
<div class="fieldgrid"><label>退货单号<input v-model.trim="form.number" required></label>
<label>来源完工单<select v-model="form.orderId" required><option value="">选择工单</option><option v-for="o in available" :value="o.id">{{o.workOrderNo}} · {{o.productName}} · 可退 {{remaining(o)}}</option></select></label>
<label>退货数量<input type="number" min="1" v-model.number="form.quantity" required></label><label>退货原因<input v-model.trim="form.reason" required></label></div></form></article>
<article><div class="line"><h3>退货检验记录</h3><router-link to="/mes/defect">不良品管理 →</router-link></div>
<el-empty v-if="!rows.length" description="暂无退货申请"/>
<div v-for="r in rows" class="log"><b>{{r.number}}</b><router-link :to="'/mes/work-order?id='+r.subject">{{code(r.subject)}}</router-link>
<span>{{r.input.reason}} · {{r.input.quantity}} 件</span>
<span v-if="r.result">合格 {{r.result.passed}} / 不合格 {{r.result.rejected}} · {{r.result.disposition}} · {{r.result.note}}<br>{{r.reviewer}} · {{time(r.reviewed)}}</span>
<button v-else-if="can('Quality')" @click="inspect(r)">检验</button><span v-else>待检验</span></div>
<form class="panel" v-if="selected" @submit.prevent="finish"><h3>{{selected.number}} · 退货检验</h3>
<div class="fieldgrid"><label>合格件数<input type="number" min="0" :max="selected.input.quantity" v-model.number="check.passed" required></label>
<label v-if="check.passed<selected.input.quantity">不合格 {{selected.input.quantity-check.passed}} 件<select v-model="check.disposition"><option>隔离</option><option>返修</option><option>报废</option></select></label>
<label>检验结论<input v-model.trim="check.note" required></label></div><button class="primary" :disabled="busy">确认检验</button></form></article>
</template>
