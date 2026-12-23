<script setup>
import {ref,computed} from 'vue'
import {usePlant,time,iso} from '../../plant'
import {api} from '../../api'
const {resources,p,can,run,busy,reload}=usePlant(),filter=ref(''),form=ref(),machine=ref('')
const list=computed(()=>resources.value.filter(x=>[x.name,x.code,x.parent,x.status].join(' ').includes(filter.value)))
function save(){run(async()=>{const f=form.value;await api('plant/stops',{...f,start:iso(f.start),end:iso(f.end)});form.value=null;await reload()})}
</script>
<template><article><div class="line"><h2>设备状态</h2><input placeholder="设备 / 中心 / 状态" v-model="filter"><router-link to="/mes/masters">新增设备</router-link><router-link to="/mes/machine-sources">编辑设备档案</router-link></div>
<div class="fieldgrid"><button v-for="m in list" :class="{active:machine===m.code}" @click="machine=m.code"><em>{{m.status}}</em><h3>{{m.code}} · {{m.name}}</h3>{{m.current||'暂无在制工单'}}<br>今日 OEE　{{m.todayOee==null?'—':m.todayOee+'%'}}</button></div>
<el-table :data="list" border><el-table-column prop="code" label="设备"/><el-table-column prop="name" label="名称"/><el-table-column prop="parent" label="中心"/><el-table-column prop="resource.model" label="型号"/><el-table-column prop="resource.maintenance" label="下次维护"/><el-table-column prop="status" label="状态"/><el-table-column label="操作" width="180"><template #default="{row}"><router-link :to="'/mes/resource-queues/'+row.code">队列</router-link>　<el-button v-if="can('Execute')" @click="form={machine:row.code,reason:''}">登记停机</el-button></template></el-table-column></el-table>
<form v-if="form" class="panel" @submit.prevent="save"><h3>{{form.machine}} · 停机登记</h3><div class="fieldgrid"><label>开始时间<input type="datetime-local" required v-model="form.start"></label><label>结束时间<input type="datetime-local" required v-model="form.end"></label><label>停机原因<input required v-model="form.reason"></label></div><button class="primary" :disabled="busy">保存停机</button></form>
<div class="line" style="margin-top:18px"><h3>停机记录　{{machine}}</h3><button @click="machine=''">全部</button></div>
<div class="log" v-for="x in p.stops.filter(x=>!machine||x.machine===machine)"><b>{{x.machine}}</b><span>{{time(x.start)}} ～ {{time(x.end)}}</span>{{x.reason}} · {{x.operator}}</div>
</article></template>
