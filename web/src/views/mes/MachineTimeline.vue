<script setup>
import {computed,ref} from 'vue'
import {day,time,code,usePlant} from '../../plant'
const {p,lookup}=usePlant()
const date=ref(day(Date.now()))
const from=computed(()=>Date.parse(date.value+'T00:00:00+08:00'))
const bars=computed(()=>[...p.slots,...p.stops].filter(x=>Date.parse(x.end)>from.value&&Date.parse(x.start)<from.value+86400000).map(x=>{
 const left=Math.max(0,(Date.parse(x.start)-from.value)/864000)
 const right=Math.min(100,(Date.parse(x.end)-from.value)/864000)
 const order=lookup.value.get(x.orderId)
 const name=order?order.steps[x.step].name+' · '+code(x.orderId):'停机 · '+x.reason
 const color=order?['#2474cc','#108674','#7155bb','#b57919'][order.route.charCodeAt(order.route.length-1)%4]:'#cc463e'
 return {...x,name,title:name+' '+time(x.start)+' → '+time(x.end),style:{left:left+'%',width:(right-left)+'%',backgroundColor:color}}
}))
const machines=computed(()=>p.masters.filter(x=>x.kind==='Machine'))
function shift(n){date.value=day(from.value+n*86400000)}
</script>
<template>
<div class="line"><h3>设备排程甘特图 · 上海时间</h3><button @click="shift(-1)">前一天</button><input type="date" v-model="date"><button @click="shift(1)">后一天</button></div>
<div class="scroll"><div class="gantt">
<div class="head"><span v-for="n in 12">{{String((n-1)*2).padStart(2,'0')}}:00</span></div>
<div class="track" v-for="m in machines"><router-link :to="'/mes/resource-queues/'+m.code">{{m.code}}　{{m.name}}</router-link>
<div class="lanes"><router-link v-for="v in bars.filter(x=>x.machine===m.code)" :key="v.id" :to="v.reason?'/mes/machine-list':'/mes/planning-board/operations/'+v.id" :title="v.title" :style="v.style" :class="{stop:v.reason}">{{parseFloat(v.style.width)>4?v.name.split(" · ")[0]:""}}</router-link></div></div>
</div></div></template>
<style scoped>
.scroll{overflow:auto;margin-bottom:24px}.gantt{min-width:820px;border:1px solid #dce4ec;border-radius:6px}.head{display:flex;padding-left:164px;background:#f4f7fb;line-height:30px;color:#61778b;font-size:12px}.head span{flex:1}.track{display:grid;grid-template-columns:164px auto;border-top:1px solid #e6ebf1;font-size:13px}.track>a{padding:9px}.lanes{position:relative;background:repeating-linear-gradient(to right,#e3eaf3 0 1px,transparent 1px 8.333333%)}.lanes a{position:absolute;top:5px;border-radius:4px;overflow:hidden;white-space:nowrap;color:white;text-indent:5px;border-right:1px solid white;line-height:26px;font-size:11px}.lanes .stop{z-index:2;top:18px;line-height:15px}
</style>
