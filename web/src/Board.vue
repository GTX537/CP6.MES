<script setup>
import {ref,onMounted,inject} from 'vue'
import {api,labels} from './api'
const {run}=inject('session'),board=ref()
const percent=n=>(n*100).toFixed(1)+'%'
const metrics={availability:'时间开动率',performance:'性能开动率',quality:'一次合格率',oee:'OEE'}
onMounted(()=>run(async()=>board.value=await api('orders/board')))
</script>
<template>
<article v-if="board">
<h3>工单分布 <small>本租户 · 累计</small></h3>
<div class="metrics"><div v-for="(label,k) in labels">{{label}}<b>{{board.states.find(x=>x.phase===k)?.count||0}}</b></div></div>
<div class="panel metrics"><div>完工良品（件）<b>{{board.states.find(x=>x.phase==='Completed')?.good||0}}</b></div><div>报废（件）<b>{{board.states.reduce((sum,x)=>sum+x.scrap,0)}}</b></div></div>
<h3>设备综合效率</h3>
<div class="panel" v-for="m in board.machines">
<h3>{{m.machine}} <em>OEE {{percent(m.oee)}}</em></h3>
<div class="metrics"><div v-for="(label,k) in metrics">{{label}}<b>{{percent(m[k])}}</b></div></div>
<div class="bar"><div :style="{width:percent(m.oee)}"></div></div>
</div>
<div v-if="!board.machines.length">暂无已放行工序。</div>
<small>统计已放行工序的人工填报工时。时间开动率 × 性能开动率 × 按理论节拍加权的一次合格率。返修合格件不计入一次合格量。</small>
</article>
</template>
