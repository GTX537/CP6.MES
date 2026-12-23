<script setup>
import ProcessReview from './ProcessReview.vue'
import {ref,computed} from 'vue'
import {useRoute} from 'vue-router'
import {usePlant} from '../../plant'
import {api} from '../../api'
const route=useRoute(),{p,can,run,reload,busy}=usePlant(),form=ref()
const machine=route.path.includes('machine'),sources=route.path.includes('sources')
const rows=computed(()=>p.masters.filter(m=>m.kind===(machine?'Machine':'Center')).map(m=>({hours:8,capability:'',source:'',vendor:'',model:'',...m.resource,...m})))
const review=ref()
function save(){run(async()=>{const key=await api('plant/resource-requests',{...form.value,maintenance:form.value.maintenance||null});form.value=null;await review.value.load(key)})}
</script>
<template><article><h2>{{route.meta.title}}</h2>
<el-table :data="rows" border><el-table-column prop="code" label="编码"/><el-table-column prop="name" label="名称"/><el-table-column v-if="machine" prop="parent" label="工作中心"/>
<template v-if="sources"><el-table-column prop="source" label="来源单据 / 版本"/><el-table-column prop="vendor" label="供应方"/><el-table-column prop="model" label="规格型号"/></template>
<template v-else><el-table-column prop="hours" label="日可用小时"/><el-table-column prop="capability" label="加工能力 / 约束"/></template>
<el-table-column v-if="can('Master')" label="操作"><template #default="{row}"><el-button @click="form={...row}">编辑</el-button></template></el-table-column></el-table>
<form v-if="form" @submit.prevent="save"><h3>{{form.name}}</h3><div class="fieldgrid">
<label>名称<input v-model="form.name" required></label><label>日可用小时<input type="number" step=".1" min=".1" max="24" v-model.number="form.hours"></label>
<label>加工能力<input v-model="form.capability"></label><label>来源单据 / 版本<input v-model="form.source"></label>
<label>供应方<input v-model="form.vendor"></label><label>规格型号<input v-model="form.model"></label><label v-if="machine">下次维护日期<input type="date" v-model="form.maintenance"></label></div><button :disabled="busy" class="primary">提交变更</button></form>
</article><ProcessReview ref="review" kind="Resource" :subject="machine?'Machine':'Center'"/></template>
