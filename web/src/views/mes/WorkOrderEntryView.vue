<script setup>
import {ref,reactive,computed,watch} from 'vue'
import {useRoute,useRouter} from 'vue-router'
import {usePlant,day,time,sum} from '../../plant'
import {api,labels} from '../../api'
const {p,lookup,run,busy,can,me,reload}=usePlant(),route=useRoute(),router=useRouter()
const o=computed(()=>lookup.value.get(route.query.id)),index=ref(0)
const active=k=>p.masters.filter(x=>x.kind===k&&x.active)
const form=reactive({customer:'',salesNo:'',lot:'',priority:1,due:day(Date.now()+604800000),materials:[]})
const plan=ref(100),routing=ref(active('Route')[0]?.code||'')
const chosen=computed(()=>active('Route').find(x=>x.code===routing.value))
watch(()=>active('Route'),routes=>{if(!routing.value)routing.value=routes[0]?.code||''})
const steps=computed(()=>o.value?.steps||chosen.value?.steps||[])
const lines=computed(()=>o.value?.header?.materials||form.materials)
const usage=code=>sum(o.value.log.filter(x=>x.material===code&&['Consume','Return'].includes(x.action)),x=>x.action==="Return"?-x.qty:x.qty)
const estimate=computed(()=>steps.value.map((s,i)=>{
 const hours=(o.value?.plan||plan.value)*s.cycle/3600
 const d=o.value?.slots.find(x=>x.step===i)?.start||o.value?.creationTime||Date.now()
 const rate=p.rates.find(x=>x.center===s.center&&x.from<=day(d)&&(!x.until||x.until>=day(d)))
 return {...s,hours:hours.toFixed(2),cost:rate?((rate.labor+rate.overhead)*hours).toFixed(2):'未定价'}
}))
function create(){run(async()=>{
 const id=await api('orders',{route:routing.value,plan:plan.value,header:form})
 await reload();await router.replace('/mes/work-order?id='+id)
})}
const check=ref(),reason=ref(''),binding=ref()
const batches=computed(()=>o.value?.log.filter(x=>['Consume','Return'].includes(x.action))||[])
function rebind(){run(async()=>{
 await api('intake/'+o.value.id+'/rebind',{stamp:o.value.stamp,...binding.value})
 binding.value=null;check.value=null;await reload()
})}
function settle(){run(async()=>{
 await api('intake/'+o.value.id+'/material-closure',{stamp:o.value.stamp,reason:reason.value})
 await reload()
})}
function preflight(){run(async()=>{check.value=await api('intake/'+o.value.id+'/release')})}
function release(){run(async()=>{await api('orders/'+o.value.id+'/actions',{action:'Release',commandId:crypto.randomUUID(),revision:o.value.revision});await reload()})}
</script>
<template>
<article v-if="route.query.id&&!o">该工单不存在或不可见。</article>
<article v-else>
<div class="line"><h2>{{o?o.workOrderNo+'　'+labels[o.phase]:'新建制造工单'}}</h2><router-link to="/mes/work-order-list">工单查询</router-link>
<template v-if="o"><router-link :to="'/mes/planning-board?order='+o.id">安排生产</router-link>
<el-button v-if="o.phase==='Draft'&&can('Plan')" @click="preflight">下达预检</el-button>
<el-button v-if="o.phase==='Draft'&&can('Plan')" type="primary" :disabled="busy" @click="release">下达工单</el-button>
<router-link :to="'/mes/production-result?id='+o.id">执行与报工 →</router-link></template></div>
<div class="panel" v-if="o&&(o.release||check)">
 <b>{{o.release?'下达快照':'预检结果'}}　{{(o.release||check).resources.length}} 项资料 · {{(o.release||check).specifications.length}} 项检验 · {{(o.release||check).materials.length}} 项用料</b>
 <div v-for="msg in (o.release||check).blockers" style="color:#b94e28">{{msg}}</div>
 <details><summary>查看绑定版本</summary>
 <div v-for="r in (o.release||check).resources" class="log">{{r.code}} · {{r.name}}　{{r.parameters?.source}}　{{r.parameters?.capability}}<small>{{r.version}}</small></div>
 <div v-for="s in p.specs.filter(x=>(o.release||check).specifications.includes(x.id))">工序 {{s.step+1}} · {{s.item}}　{{s.min}} ~ {{s.max}} {{s.unit}}</div></details>
</div>
<el-steps :active="index" finish-status="success" simple><el-step title="基本信息"/><el-step title="工序计划"/><el-step title="材料确认"/></el-steps>
<template v-if="index===0">
<div class="fieldgrid" v-if="!o">
<label>站点<input disabled :value="me.site"></label>
<label>优先级<select v-model.number="form.priority"><option value="1">普通</option><option value="2">紧急</option><option value="3">特急</option></select></label>
<label>客户编码<input v-model.trim="form.customer"></label>
<label>销售订单号<input v-model.trim="form.salesNo"></label>
<label>生产批次<input v-model.trim="form.lot"></label>
<label>客户交期<input type="date" v-model="form.due"></label>
<label>产品与路线<select v-model="routing"><option v-for="r in active('Route')" :value="r.code">{{r.parent}} · {{r.code}} {{r.name}}</option></select></label>
<label>计划投入（件）<input type="number" min="1" v-model.number="plan"></label></div>
<el-descriptions v-else border :column="3" style="margin:20px 0">
<el-descriptions-item label="产品">{{o.product}}</el-descriptions-item><el-descriptions-item label="订单">{{o.orderNo1||'—'}}</el-descriptions-item><el-descriptions-item label="客户">{{o.customerCd||'—'}}</el-descriptions-item><el-descriptions-item label="计划">{{o.plan}} 件</el-descriptions-item><el-descriptions-item label="批次">{{o.lotNo||'—'}}</el-descriptions-item><el-descriptions-item label="交期">{{o.deliveryDate||'待定'}}</el-descriptions-item>
</el-descriptions>
</template>
<template v-if="index===1"><div class="subtle">按计划投入与标准节拍估算。费率取排程日，未排程取建单日。</div>
<el-table :data="estimate" border><el-table-column type="index"/><el-table-column prop="name" label="工序"/><el-table-column prop="center" label="中心"/><el-table-column prop="machine" label="设备"/><el-table-column prop="cycle" label="秒 / 件"/><el-table-column prop="hours" label="预计工时"/><el-table-column prop="cost" label="成本估算"/>
<el-table-column label="换绑" v-if="o?.phase==='Draft'&&can('Plan')"><template #default="{$index}"><button @click="binding={step:$index,machine:'',reason:''}">更换设备</button></template></el-table-column></el-table>
<form v-if="binding&&o?.phase==='Draft'" class="panel" @submit.prevent="rebind">
<h3>{{steps[binding.step].name}} · 更换设备后需重新安排整张工单</h3>
<div class="line"><select required v-model="binding.machine"><option value="">选择同中心设备</option>
<option v-for="m in active('Machine').filter(m=>m.parent===steps[binding.step].center&&m.code!==steps[binding.step].machine)" :value="m.code">{{m.code}} · {{m.name}}</option></select>
<input required placeholder="换绑原因" maxlength="120" v-model.trim="binding.reason"><button class="primary" :disabled="busy">确认换绑并清除原排程</button><button type="button" @click="binding=null">取消</button></div></form>
<template v-if="o?.costs?.length"><h3>放行时实际工时成本（元）</h3>
<div class="log" v-for="x in o.costs"><b>{{steps[x.step].name}} · {{x.center}}</b><span>{{x.date}} · {{x.minutes}} 分钟</span>
<span v-if="x.amount!=null">人工 {{x.labor}} / 小时 · 制费 {{x.overhead}} / 小时</span><b>{{x.amount??'无有效费率'}}</b></div></template>
</template>
<template v-if="index===2"><div class="line"><h3>材料计划</h3><el-button v-if="!o" @click="form.materials.push({code:active('Material')[0]?.code||'',qty:1})">新增材料</el-button></div>
<div class="line" v-for="(m,i) in lines"><template v-if="o">{{m.code}}　计划 {{m.qty}}　<router-link v-if="m.tracked" :to="'/mes/material-ledger?order='+o.id">库存台账</router-link>　净领用 {{+usage(m.code).toFixed(3)}}　剩余 {{+(m.qty-usage(m.code)).toFixed(3)}}</template><template v-else><select v-model="m.code"><option v-for="a in active('Material')" :value="a.code">{{a.name}}</option></select><input type="number" v-model.number="m.qty" min=".001" step=".001"><el-checkbox v-model="m.tracked">管理库存与预留</el-checkbox><button @click="form.materials.splice(i,1)">移除</button></template></div>
<el-empty v-if="!lines.length" description="未指定材料计划" :image-size="60"/>
<div class="log" v-for="e in batches"><b>{{e.action==='Return'?'退料':'领用'}} · {{e.material}}</b><span>{{e.lot}} × {{e.qty}}</span>{{e.actor}} · {{time(e.at)}}</div>
<div v-if="o?.settlement" class="panel"><h3>物料已结清 · {{o.settlement.actor}} · {{time(o.settlement.at)}}</h3>{{o.settlement.reason}}
<div class="log" v-for="x in o.settlement.lines">{{x.code}} · 计划 {{x.planned}} · 领 {{x.issued}} · 退 {{x.returned}} · 差异 {{x.residual}}</div></div>
<div class="line" v-else-if="o?.phase==='Completed'&&can('Plan')&&(lines.length||batches.length)"><input maxlength="200" v-model.trim="reason" placeholder="结清依据与差异原因"><button :disabled="busy||!reason" @click="settle">确认结清物料</button></div></template>
<div class="line" style="margin-top:22px"><button v-if="index" @click="index--">上一步</button>
<button class="primary" v-if="index<2" @click="index++" :disabled="!o&&(!routing||!form.due||plan<1)">下一步</button>
<button v-if="index===2&&!o&&can('Plan')" class="primary" :disabled="busy" @click="create">创建草稿</button></div></article>
</template>
