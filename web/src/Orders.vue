<script setup>
import {ref,computed,inject,onMounted} from 'vue'
import {api,labels,actions} from './api'
import {useRoute} from 'vue-router'
const current=useRoute()
const {run,busy,error,can,reload,plant}=inject('session')
const page=ref(1),rows=ref([]),id=ref(current.query.id),lot=ref(''),catalog=ref([]),creating=ref(false),route=ref(''),plan=ref(100),form=ref({})
const o=computed(()=>rows.value.find(x=>x.id===id.value))
const active=kind=>catalog.value.filter(x=>x.kind===kind&&x.active)
const code=x=>'WO-'+x.id.slice(-10).toUpperCase()
const moves={Draft:['Release'],Released:['Start'],Running:['Report','Consume','Pause','Submit'],Paused:['Resume'],Inspection:['Approve','Flag','Reject'],Rework:['Repair'],Completed:[],Cancelled:[]}
const allowed=action=>can(action==='Release'?'Plan':['Approve','Reject','Flag'].includes(action)?'Quality':'Execute')
const ledger=computed(()=>{
 const row=plant.orders.find(x=>x.id===id.value)
 const lines=row?.release?.materials??row?.header?.materials??[]
 return [...new Set([...lines.map(x=>x.code),...o.value.history.map(x=>x.material).filter(Boolean)])].map(code=>({
  code,qty:lines.find(x=>x.code===code)?.qty,
  used:+o.value.history.filter(x=>x.material===code&&['Return','Consume'].includes(x.action)).reduce((n,x)=>n+(x.action==='Return'?-x.qty:x.qty),0).toFixed(3)
 }))
})
const total=computed(()=>o.value.good+o.value.defect)
function pick(key){
 id.value=key;error.value=''
 form.value={cumulative:false,good:0,defect:0,note:'',material:active('Material')[0]?.code||'',lot:'',qty:1,scheduled:80,runtime:60}
}
async function load(n=page.value,key=id.value){
 rows.value=await api('orders?page='+n+'&lot='+encodeURIComponent(lot.value.trim())+(current.query.id&&!lot.value?'&id='+current.query.id:''))
 page.value=n;pick(rows.value.find(x=>x.id===key)?.id||rows.value[0]?.id)
}
function act(action){run(async()=>{
 const f=form.value, payload={action,commandId:crypto.randomUUID(),revision:o.value.revision,note:f.note}
 if(['Report','Repair'].includes(action))Object.assign(payload,{good:f.good,defect:f.defect})
 if(action==='Report')payload.cumulative=!!f.cumulative
 if(action==='Flag')payload.defect=f.defect
 if(['Consume','Return'].includes(action))Object.assign(payload,{material:f.material,lot:f.lot,qty:f.qty})
 if(action==='Approve')Object.assign(payload,{scheduled:f.scheduled,runtime:f.runtime})
 await api('orders/'+id.value+'/actions',payload)
 await reload();await load()
})}
onMounted(()=>run(async()=>{
 catalog.value=await api('orders/masters');route.value=active('Route')[0]?.code||'';await load()
}))
</script>
<template>
<div class="toolbar"><form @submit.prevent="run(()=>load(1))" class="row"><input aria-label="物料批次" v-model="lot" placeholder="按物料批次反查工单"><button>追溯</button><button type="button" @click="lot='';run(()=>load(1))">全部</button></form>
<div class="line"><router-link to="/mes/production-result-list">生产履历</router-link><router-link to="/mes/production-result">全部工单</router-link><router-link v-if="can('Plan')" to="/mes/work-order">＋ 新建工单</router-link></div></div>
<section>
<aside><h3>工单队列 <small>第 {{page}} 页</small></h3>
<button class="card" v-for="x in rows" :key="x.id" :class="{active:x.id===id}" :disabled="busy" @click="pick(x.id)">
<small>{{code(x)}} <em>{{labels[x.phase]}}</em></small><b>{{x.product}}</b>
<small>{{x.step+1}} / {{x.steps.length}}　{{x.steps[x.step].name}} · {{x.good+x.defect}} / {{x.target}} 件</small></button>
<footer><button :disabled="page===1||busy" @click="run(()=>load(page-1))">上一页</button><button :disabled="rows.length<10||busy" @click="run(()=>load(page+1))">下一页</button></footer>
</aside>
<article v-if="o">
<small :title="o.id">{{code(o)}}　/　V{{o.revision}}　/　投入 {{o.plan}} 件　/　累计报废 {{o.scrap}} 件</small>
<div class="line"><router-link :to="'/mes/work-order?id='+o.id">工单详情</router-link><router-link v-if="plant.orders.find(x=>x.id===o.id)?.header?.materials.some(x=>x.tracked)" :to="'/mes/material-ledger?order='+o.id">物料预留与配送</router-link><router-link v-if="o.phase==='Inspection'" :to="'/mes/quality-inspection?id='+o.id">进入检验台 →</router-link></div>
<h2>{{o.product}} <em>{{labels[o.phase]}}</em></h2>
<div class="steps"><span v-for="(s,i) in o.steps" :class="{done:i<=o.step}">{{i+1}}　{{s.name}} · {{s.machine}}<br><small>{{s.center}} / {{s.cycle}} 秒每件</small></span></div>
<div class="metrics"><div>工序投入<b>{{o.target}}</b></div><div>良品<b style="color:#007963">{{o.good}}</b></div><div>不良<b style="color:#ba4d22">{{o.defect}}</b></div><div>待报工<b>{{o.target-total}}</b></div></div>
<div class="bar"><div :style="{width:100*o.good/o.target+'%'}"></div><div :style="{width:100*o.defect/o.target+'%',background:'#e98848'}"></div></div>
<div class="panel" v-if="o.phase==='Completed'"><b>工单完工　·　最终良品 {{o.good}} 件　·　综合良率 {{(o.good/o.plan*100).toFixed(1)}}%</b></div>
<div class="panel" :inert="busy" v-else-if="moves[o.phase].some(allowed)">
<div class="row" v-if="['Running','Rework'].includes(o.phase)">
<label v-if="o.phase==='Running'">报工方式<select v-model="form.cumulative" @change="form.good=form.cumulative?o.good:0;form.defect=form.cumulative?o.defect:0"><option :value="false">增量报工</option><option :value="true">累计报工</option></select></label>
<label>{{o.phase==='Rework'?'返修合格':form.cumulative?'累计良品':'本次良品'}}<input type="number" min="0" v-model.number="form.good"></label>
<label>{{o.phase==='Rework'?'仍不合格':form.cumulative?'累计不良':'本次不良'}}<input type="number" min="0" v-model.number="form.defect"></label></div>
<details v-if="o.phase==='Running'"><summary>物料领用</summary><div class="row">
<label>物料<select v-model="form.material"><option v-for="m in active('Material')" :value="m.code">{{m.name}}</option></select></label>
<label>批次<input v-model.trim="form.lot"></label><label>用量<input type="number" v-model.number="form.qty" step=".001"></label><button @click="act('Consume')" :disabled="busy">领用</button><button @click="act('Return')" :disabled="busy">退料</button></div>
<div class="log" v-for="m in ledger" :key="m.code"><b>{{m.code}}</b> 计划 {{m.qty??'未指定'}} · 净领用 {{m.used}} · 剩余 {{m.qty==null?'—':+(m.qty-m.used).toFixed(3)}}</div>
</details>
<template v-if="o.phase==='Inspection'"><div class="row"><label>新增不良件数<input v-model.number="form.defect" type="number" min="0"></label><label>计划分钟<input v-model.number="form.scheduled" type="number"></label><label>运行分钟<input v-model.number="form.runtime" type="number"></label></div>
<small>新增不良请先点“登记不良”。放行后 {{o.defect}} 件不良计入报废。理论加工时间至少 {{Math.ceil(o.target*o.steps[o.step].cycle/60)}} 分钟。</small></template>
<label v-if="['Inspection','Running','Rework'].includes(o.phase)">备注<input :disabled="busy" v-model="form.note" placeholder="不良原因、暂停原因或检验结论" maxlength="200"></label>
<div class="row"><button v-for="(a,i) in moves[o.phase].filter(a=>a!=='Consume')" :class="{primary:i===0}" :disabled="busy||!allowed(a)||(a==='Approve'&&form.defect!==0)" @click="act(a)">{{actions[a]}}</button></div>
</div>
<div class="panel" v-else>当前角色可查看记录，等待授权岗位处理。</div>
<h3>执行履历 <small>最新操作在前</small></h3>
<div class="log" v-for="e in o.history" :key="e.revision"><small>V{{e.revision}} · {{e.machine}}</small><b>{{actions[e.action]}}</b>
<span>{{e.action==='Flag'?'新增不良 '+e.defect:['Report','Repair'].includes(e.action)?'良 '+e.good+' / 不良 '+e.defect:e.material?e.material+' · '+e.lot+' × '+e.qty:e.action==='Approve'?e.runtime+'/'+e.scheduled+' 分钟':''}}　{{e.note}}</span><small>{{e.actor}} · {{new Date(e.at).toLocaleString('zh-CN')}}</small></div>
</article><article v-else>{{busy?'加载中…':'暂无符合条件的工单。'}}</article>
</section>
</template>
