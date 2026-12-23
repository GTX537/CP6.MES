<script setup>
import {reactive,computed,onMounted,ref} from 'vue'
import {api} from '../../api'
import {usePlant} from '../../plant'
const {p,can,run,reload,busy,error}=usePlant()
const routes=computed(()=>p.masters.filter(m=>m.active&&m.kind==='Route'))
const form=reactive({route:routes.value[0]?.code,step:0,item:'',unit:'mm',min:0,max:1})
const selected=computed(()=>routes.value.find(m=>m.code===form.route))
const versions=ref([]),version=ref(''),items=ref([]),base=ref('')
async function history(){versions.value=await api('plant/processes/Quality')}
onMounted(()=>history().catch(e=>error.value=e.message))
function copy(rows){
 items.value=rows.map(({route,step,item,unit,min,max})=>({route,step,item,unit,min,max}))
 base.value=selected.value.stamp
}
function publish(){run(async()=>{
 await api('plant/quality-plans',{route:form.route,stamp:base.value,version:version.value,items:items.value})
 await reload();await history();items.value=[];version.value=''
})}
function save(){run(async()=>{await api('plant/specs',form);await reload();form.item=''})}
function retire(row){run(async()=>{await api('plant/specs/'+row.id+'/retire',{});await reload()})}
</script>
<template><article>
<h2>工序检验规格</h2><div class="subtle">新下达工单绑定当时的有效规格。历史工单如无快照则使用当前有效规格。</div>
<form v-if="can('Quality')" @submit.prevent="save"><div class="fieldgrid">
<label>路线<select required v-model="form.route" @change="form.step=0;items=[]"><option v-for="r in routes" :value="r.code">{{r.name}}</option></select></label>
<label>工序<select required v-model="form.step"><option v-for="(s,i) in selected?.steps" :value="i">{{i+1}} · {{s.name}}</option></select></label>
<label>检验项目<input required v-model.trim="form.item"></label><label>单位<input required v-model="form.unit"></label>
<label>下限<input required type="number" step="any" v-model.number="form.min"></label><label>上限<input required type="number" step="any" v-model.number="form.max"></label></div>
<button :disabled="busy" class="primary">发布规格</button></form>
<el-table :data="p.specs" border style="margin-top:20px"><el-table-column prop="route" label="路线"/><el-table-column label="工序"><template #default="{row}">{{row.step+1}}</template></el-table-column><el-table-column prop="item" label="检验项目"/><el-table-column prop="unit" label="单位"/><el-table-column prop="min" label="下限"/><el-table-column prop="max" label="上限"/><el-table-column label="状态"><template #default="{row}">{{row.active?'生效':'已停用'}}　<el-popconfirm v-if="row.active&&can('Quality')" title="确认停用此项规格？" @confirm="retire(row)"><template #reference><el-button link type="danger">停用</el-button></template></el-popconfirm></template></el-table-column></el-table></article>
<article v-if="can('Quality')&&selected">
<div class="line"><h3>{{form.route}} · 整套方案版本</h3>
<button @click="copy(p.specs.filter(x=>x.route===form.route&&x.active))">复制当前有效规格</button>
<button @click="copy([...items,{...form}])" :disabled="!form.item||!form.unit">加入上方检验项</button></div>
<div v-for="(x,i) in items" class="line"><b>{{x.step+1}} · {{x.item}} ({{x.unit}})</b>
<label>下限<input type="number" step="any" v-model.number="x.min"></label>
<label>上限<input type="number" step="any" v-model.number="x.max"></label>
<button @click="items.splice(i,1)">移除</button></div>
<div v-if="items.length" class="line"><input placeholder="方案版本号" v-model.trim="version">
<el-popconfirm title="替换本路线当前生效的整套检验项目？" @confirm="publish"><template #reference><button class="primary" :disabled="busy||!version">发布整套方案</button></template></el-popconfirm></div>
<div class="log" v-for="v in versions.filter(v=>v.subject===selected.id)"><b>{{v.number}}</b><span>{{v.input.items.map(x=>x.item+' '+x.min+'~'+x.max+x.unit).join(' · ')}}</span><button @click="copy(v.input.items)">复制为新版本</button></div>
</article></template>
