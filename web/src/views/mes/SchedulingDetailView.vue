<script setup>
import ProcessReview from './ProcessReview.vue'
import {computed} from 'vue'
import {useRoute} from 'vue-router'
import {usePlant,time} from '../../plant'
const route=useRoute(),{p,lookup}=usePlant()
const rows=computed(()=>p.slots.filter(x=>route.meta.kind==='queue'?x.machine===route.params.id:x.id===route.params.id||x.orderId===route.params.id))
</script>
<template><ProcessReview v-if="['changes','previews'].includes(route.meta.kind)" kind="Schedule" :record-id="route.params.id"/><article v-else><div class="line"><h2>{{route.meta.kind==='queue'?'资源队列':'排程明细'}}</h2><router-link to="/mes/planning-board">返回计划板</router-link></div>
<el-empty v-if="!rows.length" description="找不到排程记录"/>
<div v-for="s in rows" class="log"><router-link :to="'/mes/work-order?id='+s.orderId">{{lookup.get(s.orderId).workOrderNo}}</router-link><b>{{s.machine}} · {{lookup.get(s.orderId).steps[s.step].name}}</b><span>{{time(s.start)}} → {{time(s.end)}}</span>计划员 {{s.planner}}</div></article></template>
