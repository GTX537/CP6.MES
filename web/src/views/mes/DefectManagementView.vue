<script setup>
import {ref,computed} from 'vue'
import {usePlant,code,csv,day} from '../../plant'
import {api} from '../../api'
const {orders,p,can,run,reload,busy}=usePlant(),form=ref(),filter=ref(''),state=ref('')
const rows=computed(()=>p.findings.map(x=>({...x,no:'NG-'+x.id.slice(-8),order:code(x.orderId),date:day(x.creationTime),state:x.closed?'已结案':x.owner?'处理中':'待分派'})).filter(x=>(!state.value||x.state===state.value)&&[x.no,x.order,x.owner,x.category,x.issue].join(' ').toLowerCase().includes(filter.value.toLowerCase())))
function edit(x){form.value=x?{...x}:{orderId:orders.value[0]?.id,quantity:1,issue:'',category:'',owner:'',cause:'',resolution:'',due:null}}
function save(close){run(async()=>{await api('plant/findings',{...form.value,due:form.value.due||null,close});form.value=null;await reload()})}
</script>
<template><article>
<div class="line"><h2>不良品管理</h2><input v-model="filter" placeholder="工单 / 分类 / 负责人"><select v-model="state"><option value="">全部状态</option><option>待分派</option><option>处理中</option><option>已结案</option></select><button @click="csv('不良清单',rows)">导出 CSV</button><button v-if="can('Quality')" class="primary" @click="edit()">手动开单</button></div>
<el-table :data="rows" border stripe @row-click="edit"><el-table-column prop="no" label="不良单" width="130"/><el-table-column prop="order" label="工单" width="160"/><el-table-column prop="category" label="分类"/><el-table-column prop="issue" label="不良内容" min-width="120"/><el-table-column prop="quantity" label="件数"/><el-table-column prop="reporter" label="发现人"/><el-table-column prop="owner" label="负责人"/><el-table-column prop="due" label="处理期限" width="110"/><el-table-column prop="state" label="状态"/><el-table-column label="操作"><template #default><el-button link type="primary">详情</el-button></template></el-table-column></el-table>
<el-dialog :model-value="!!form" @close="form=null" title="不良处置" width="700px">
<template v-if="form"><div class="subtle">用于追踪原因和整改，不重复扣减生产数量。</div><div class="fieldgrid">
<label>工单<select :disabled="!!form.id" v-model="form.orderId"><option v-for="o in orders" :value="o.id">{{o.workOrderNo}}</option></select></label><label>数量<input type="number" v-model.number="form.quantity" :disabled="!!form.id"></label><label>不良内容<input v-model="form.issue" :disabled="!!form.id"></label>
<label>不良分类<input v-model="form.category"></label><label>负责人<input v-model="form.owner"></label><label>处置期限<input type="date" v-model="form.due"></label><label>原因分析（5 Why）<input v-model="form.cause"></label><label>纠正措施<input v-model="form.resolution"></label></div>
<div class="line" v-if="!form.closed&&can('Quality')"><button :disabled="busy" @click="save(false)">保存处理进度</button><button class="primary" :disabled="busy" @click="save(true)">确认结案</button></div>
</template></el-dialog></article></template>
