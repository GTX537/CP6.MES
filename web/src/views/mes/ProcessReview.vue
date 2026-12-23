<script setup>
import {ref,computed,onMounted} from 'vue'
import {time,usePlant,code} from '../../plant'
import {api} from '../../api'
const props=defineProps({kind:String,subject:String,recordId:String})
const {p,can,busy,error,run,reload}=usePlant()
const list=ref([]),reason=ref({}),expanded=ref('')
const schedule=props.kind==='Schedule'
async function load(id){
 list.value=await api('plant/processes/'+props.kind)
 expanded.value=id||props.recordId||list.value[0]?.id
}
defineExpose({load})
onMounted(()=>load().catch(e=>error.value=e.message))
const rows=computed(()=>list.value.filter(x=>(!props.recordId||x.id===props.recordId)&&(!props.subject||p.masters.some(m=>m.id===x.subject&&m.kind===props.subject))))
function decide(row,approve){run(async()=>{
 await api('plant/processes/'+row.id+'/decision',{approve,reason:reason.value[row.id]})
 await reload();await load(row.id)
})}
</script>
<template>
<article><h3>{{schedule?'排程预览与变更记录':'资源版本与审批'}} · {{rows.length}}</h3>
<el-empty v-if="!rows.length" :image-size="56" description="暂无记录"/>
<el-collapse v-model="expanded" accordion>
<el-collapse-item v-for="r in rows" :key="r.id" :name="r.id">
<template #title><el-tag :type="r.state==='Accepted'?'success':r.state==='Pending'?'warning':'info'">{{ ({Pending:'待处理',Accepted:'已生效',Rejected:'已驳回'})[r.state]}}</el-tag>
　{{schedule?r.input.input.orders.length+' 张工单 · '+r.input.rows.length+' 道工序':r.input.name}}　{{r.actor}} · {{time(r.at)}}</template>
<el-table v-if="schedule" :data="r.input.rows" border><el-table-column label="工单" width="160"><template #default="{row}"><router-link :to="'/mes/work-order?id='+row.orderId">{{code(row.orderId)}}</router-link></template></el-table-column>
<el-table-column label="工序 / 设备"><template #default="{row}">{{row.step+1}} · {{row.machine}}</template></el-table-column>
<el-table-column label="原时段" min-width="176"><template #default="{row}">{{row.beforeStart?time(row.beforeStart)+' ～ '+time(row.beforeEnd):'未排程'}}</template></el-table-column>
<el-table-column label="新时段" min-width="176"><template #default="{row}">{{time(row.start)}} ～ {{time(row.end)}}</template></el-table-column></el-table>
<div v-else class="panel">{{r.input.name}} · {{r.input.hours}} 小时 / 日 · {{r.input.capability}} · {{r.input.source}} · {{r.input.vendor}} {{r.input.model}}<br>基于版本 {{r.input.stamp}}</div>
<div v-if="r.result">{{r.reviewer}} · {{time(r.reviewed)}}　{{r.result.reason}}</div>
<div v-else-if="schedule?can('Plan'):can('Admin')&&can('Master')" class="line"><input placeholder="处理理由" v-model.trim="reason[r.id]"><button class="primary" :disabled="busy||!reason[r.id]" @click="decide(r,true)">{{schedule?'应用排程':'批准生效'}}</button><button :disabled="busy||!reason[r.id]" @click="decide(r,false)">驳回</button></div>
</el-collapse-item></el-collapse></article>
</template>
