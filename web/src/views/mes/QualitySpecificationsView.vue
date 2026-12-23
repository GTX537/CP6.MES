<script setup>
import {reactive,computed} from 'vue'
import {api} from '../../api'
import {usePlant} from '../../plant'
const {p,can,run,reload,busy}=usePlant()
const routes=computed(()=>p.masters.filter(m=>m.active&&m.kind==='Route'))
const form=reactive({route:routes.value[0]?.code,step:0,item:'',unit:'mm',min:0,max:1})
const selected=computed(()=>routes.value.find(m=>m.code===form.route))
function save(){run(async()=>{await api('plant/specs',form);await reload();form.item=''})}
function retire(row){run(async()=>{await api('plant/specs/'+row.id+'/retire',{});await reload()})}
</script>
<template><article>
<h2>工序检验规格</h2><div class="subtle">当前启用的规格必须逐项合格，包含已送检的工单。停用后保留历史读数。</div>
<form v-if="can('Quality')" @submit.prevent="save"><div class="fieldgrid">
<label>路线<select required v-model="form.route" @change="form.step=0"><option v-for="r in routes" :value="r.code">{{r.name}}</option></select></label>
<label>工序<select required v-model="form.step"><option v-for="(s,i) in selected?.steps" :value="i">{{i+1}} · {{s.name}}</option></select></label>
<label>检验项目<input required v-model.trim="form.item"></label><label>单位<input required v-model="form.unit"></label>
<label>下限<input required type="number" step="any" v-model.number="form.min"></label><label>上限<input required type="number" step="any" v-model.number="form.max"></label></div>
<button :disabled="busy" class="primary">发布规格</button></form>
<el-table :data="p.specs" border style="margin-top:20px"><el-table-column prop="route" label="路线"/><el-table-column label="工序"><template #default="{row}">{{row.step+1}}</template></el-table-column><el-table-column prop="item" label="检验项目"/><el-table-column prop="unit" label="单位"/><el-table-column prop="min" label="下限"/><el-table-column prop="max" label="上限"/><el-table-column label="状态"><template #default="{row}">{{row.active?'生效':'已停用'}}　<el-popconfirm v-if="row.active&&can('Quality')" title="确认停用此项规格？" @confirm="retire(row)"><template #reference><el-button link type="danger">停用</el-button></template></el-popconfirm></template></el-table-column></el-table></article></template>
