<script setup>
import {ref,onMounted,inject} from 'vue'
import {api,kinds} from './api'
const {run,can,busy,reload}=inject('session')
const data=ref([]),kind=ref('Product'),name=ref(''),code=ref(''),parent=ref(''),steps=ref([])
const list=k=>data.value.filter(x=>x.kind===k&&x.active)
const add=()=>steps.value.push({name:'',machine:'',cycle:30})
function reset(){code.value=name.value=parent.value='';steps.value=[];add()}
async function load(){data.value=await api('orders/masters')}
function save(){run(async()=>{
 const routing=steps.value.map(s=>({...s,center:list('Machine').find(x=>x.code===s.machine)?.parent||''}))
 await api('orders/masters',{kind:kind.value,code:code.value,name:name.value,parent:parent.value,steps:kind.value==='Route'?routing:[]})
 reset();await Promise.all([load(),reload()])
})}
function toggle(x){run(async()=>{await api('orders/active',{id:x.id,active:!x.active});await Promise.all([load(),reload()])})}
onMounted(()=>run(load))
</script>
<template>
<div class="toolbar"><div class="row"><button v-for="(v,k) in kinds" :class="{primary:kind===k}" @click="kind=k;reset()">{{v}}</button></div></div>
<article>
<form v-if="can('Master')" @submit.prevent="save" class="panel">
<div class="row"><label>编码<input v-model.trim="code" required placeholder="如 P01"></label><label>名称<input v-model.trim="name" required></label>
<label v-if="kind==='Machine'||kind==='Route'">{{kind==='Machine'?'所属工作中心':'关联产品'}}<select required v-model="parent"><option v-for="x in list(kind==='Machine'?'Center':'Product')" :value="x.code">{{x.code}} · {{x.name}}</option></select></label></div>
<template v-if="kind==='Route'">
<div class="row" v-for="(s,i) in steps"><label>工序 {{i+1}}<input required v-model.trim="s.name"></label><label>设备<select v-model="s.machine" required><option v-for="x in list('Machine')" :value="x.code">{{x.name}} / {{x.parent}}</option></select></label><label>单件秒数<input type="number" min="1" required v-model.number="s.cycle"></label><button type="button" :disabled="steps.length===1" @click="steps.splice(i,1)">移除</button></div>
<button type="button" @click="add">＋ 添加工序</button> </template>
<button :disabled="busy" class="primary">新增{{kinds[kind]}}</button></form>
<h3>{{kinds[kind]}}清单</h3>
<div class="log" v-for="x in data.filter(x=>x.kind===kind)"><b>{{x.code}}</b><span>{{x.name}}　{{x.parent}}　{{x.steps.map(s=>s.name+' / '+s.machine+' · '+s.cycle+'s').join(' → ')}}</span>
<small>{{x.active?'启用中':'已停用'}}</small><button v-if="can('Master')" :disabled="busy" @click="toggle(x)">{{x.active?'停用':'启用'}}</button></div>
<small v-if="!data.some(x=>x.kind===kind)">暂无资料</small>
</article>
</template>
