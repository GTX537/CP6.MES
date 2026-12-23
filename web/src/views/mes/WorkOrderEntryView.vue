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
const usage=code=>sum(o.value.log.filter(x=>x.material===code),x=>x.qty)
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
function release(){run(async()=>{await api('orders/'+o.value.id+'/actions',{action:'Release',revision:o.value.revision});await reload()})}
</script>
<template>
<article v-if="route.query.id&&!o">该工单不存在或不可见。</article>
<article v-else>
<div class="line"><h2>{{o?o.workOrderNo+'　'+labels[o.phase]:'新建制造工单'}}</h2><router-link to="/mes/work-order-list">工单查询</router-link>
<template v-if="o"><router-link :to="'/mes/planning-board?order='+o.id">安排生产</router-link>
<el-button v-if="o.phase==='Draft'&&can('Plan')" type="primary" :disabled="busy" @click="release">下达工单</el-button>
<router-link :to="'/mes/production-result?id='+o.id">执行与报工 →</router-link></template></div>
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
<el-table :data="estimate" border><el-table-column type="index"/><el-table-column prop="name" label="工序"/><el-table-column prop="center" label="中心"/><el-table-column prop="machine" label="设备"/><el-table-column prop="cycle" label="秒 / 件"/><el-table-column prop="hours" label="预计工时"/><el-table-column prop="cost" label="成本估算"/></el-table>
</template>
<template v-if="index===2"><div class="line"><h3>材料计划</h3><el-button v-if="!o" @click="form.materials.push({code:active('Material')[0]?.code||'',qty:1})">新增材料</el-button></div>
<div class="line" v-for="(m,i) in lines"><template v-if="o">{{m.code}}　计划 {{m.qty}}　实际领用 {{usage(m.code)}}</template><template v-else><select v-model="m.code"><option v-for="a in active('Material')" :value="a.code">{{a.name}}</option></select><input type="number" v-model.number="m.qty" min=".001" step=".001"><button @click="form.materials.splice(i,1)">移除</button></template></div>
<el-empty v-if="!lines.length" description="未指定材料计划" :image-size="60"/></template>
<div class="line" style="margin-top:22px"><button v-if="index" @click="index--">上一步</button>
<button class="primary" v-if="index<2" @click="index++" :disabled="!o&&(!routing||!form.due||plan<1)">下一步</button>
<button v-if="index===2&&!o&&can('Plan')" class="primary" :disabled="busy" @click="create">创建草稿</button></div></article>
</template>
