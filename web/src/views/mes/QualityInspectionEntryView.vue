<script setup>
import {ref,computed,reactive} from 'vue'
import {useRoute} from 'vue-router'
import {api,actions} from '../../api'
import {usePlant,time} from '../../plant'
const {p,orders,lookup,inspections,can,run,reload,busy}=usePlant()
const route=useRoute(),queue=computed(()=>orders.value.filter(o=>o.phase==='Inspection'))
const id=ref(route.query.id||queue.value[0]?.id),o=computed(()=>lookup.value.get(id.value))
const record=computed(()=>inspections.value.find(x=>x.id===route.query.record))
const samples=reactive({}),note=ref(''),qty=ref(1),scheduled=ref(80),runtime=ref(60)
const specs=computed(()=>p.specs.filter(s=>s.route===o.value?.route&&s.step===o.value?.step&&(o.value?.release?.specifications.includes(s.id)??s.active)))
const records=computed(()=>p.readings.filter(r=>r.orderId===id.value).map(x=>({...x,spec:p.specs.find(s=>s.id===x.specId)})))
const last=s=>records.value.find(r=>r.revision===o.value.revision&&r.specId===s.id)
function sample(s){run(async()=>{
 await api('plant/readings',{orderId:id.value,revision:o.value.revision,specId:s.id,value:samples[s.id]})
 await reload()
})}
function act(action){run(async()=>{
 const payload={action,revision:o.value.revision,note:note.value}
 if(action==='Flag')payload.defect=qty.value
 if(action==='Approve')Object.assign(payload,{scheduled:scheduled.value,runtime:runtime.value})
 await api('orders/'+id.value+'/actions',payload);await reload();note.value=''
})}
</script>
<template>
<article><div class="line"><h2>{{record?'检验详情':'工序检验台'}}</h2><router-link to="/mes/quality-specifications">检验规格</router-link><router-link to="/mes/quality-inspection-list">检验记录</router-link></div>
<div v-if="record" class="panel">{{record.inspectionNo}}　{{record.workOrderNo}}　{{record.processCd}}　{{record.actor}}　{{time(record.at)}}　{{record.dispositionAction}}　{{record.note}}</div>
<div v-else class="line"><select v-model="id" style="width:340px"><option v-for="x in queue" :value="x.id">{{x.workOrderNo}} · {{x.productName}} / {{x.op.name}}</option></select><router-link v-if="o" :to="'/mes/production-result?id='+id">查看执行履历</router-link></div>
<template v-if="!record&&o?.phase==='Inspection'"><div class="metrics"><div>工序投入<b>{{o.target}}</b></div><div>合格<b>{{o.good}}</b></div><div>不良<b>{{o.defect}}</b></div><div>版本<b>V{{o.revision}}</b></div></div>
<div class="log" v-for="s in specs"><b>{{s.item}}</b><span>{{s.min}} ~ {{s.max}} {{s.unit}}</span><el-tag v-if="last(s)" :type="last(s).pass?'success':'danger'">{{last(s).value}} · {{last(s).pass?'合格':'超差'}}</el-tag><template v-else-if="can('Quality')"><el-input-number :aria-label="s.item" v-model="samples[s.id]" :controls="false"/><button @click="sample(s)" :disabled="busy||samples[s.id]==null">记录读数</button></template></div>
<div class="subtle">读数绑定工单版本。超差时登记不良，退回返工。工单版本变化后需重新测量。</div>
<template v-if="can('Quality')"><div class="fieldgrid"><label>检验结论<input v-model.trim="note"></label><label>新增不良数<input v-model.number="qty" type="number" min="1"></label><label>计划分钟<input type="number" v-model.number="scheduled"></label><label>运行分钟<input type="number" v-model.number="runtime"></label></div>
<div class="line"><button :disabled="busy" @click="act('Flag')">登记不良</button><button :disabled="busy||!o.defect" @click="act('Reject')">退回返工</button><button class="primary" :disabled="busy||specs.some(s=>!last(s)?.pass)" @click="act('Approve')">放行并报废剩余 {{o.defect}} 件</button></div></template>
</template><el-empty v-else-if="!record" description="请选择待检工单"/>
<h3>该工单历次实测</h3><div class="log" v-for="x in records"><b>V{{x.revision}}　{{x.spec?.item}}</b><span>{{x.value}} {{x.spec?.unit}} · {{x.pass?'合格':'不合格'}}</span>{{x.inspector}}　{{time(x.creationTime)}}</div>
</article></template>
