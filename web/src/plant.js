import {computed,inject} from 'vue'
import {actions,labels} from './api'
export const iso=d=>new Date(d).toISOString()
export const day=d=>d?new Date(+new Date(d)+28800000).toISOString().slice(0,10):''
export const time=d=>d?new Date(+new Date(d)+28800000).toISOString().slice(0,16).replace('T',' '):''
export const sum=(rows,fn)=>rows.reduce((v,r)=>v+fn(r),0)
export const percent=(a,b)=>b?+(a/b*100).toFixed(2):0
export const code=id=>'WO-'+id.slice(-10).toUpperCase()
export const phaseCodes={Draft:0,Released:2,Running:3,Completed:4,Paused:5,Inspection:6,Rework:7,Cancelled:9}
export const recent=(date,n)=>day(date)>=day(Date.now()-(n-1)*86400000)
export const group=(arr,key)=>Object.entries(arr.reduce((m,x)=>{(m[key(x)]??=[]).push(x);return m},Object.create(null)))
export function csv(name,rows){
 if(!rows.length)return
 const keys=Object.keys(rows[0]).filter(k=>!['id','stamp','orderId'].includes(k)&&!rows.some(r=>r[k]&&typeof r[k]==='object'))
 const quote=v=>'"'+String(v??'').replace(/^[=+@\-\t\r]/,c=>"'"+c).replaceAll('"','""')+'"'
 const content=[keys,...rows.map(x=>keys.map(k=>x[k]))].map(r=>r.map(quote).join(',')).join('\r\n')
 const a=document.createElement('a')
 a.href=URL.createObjectURL(new Blob(['\uFEFF',content],{type:'text/csv;charset=utf-8'}));a.download=name+'.csv';a.click();setTimeout(()=>URL.revokeObjectURL(a.href),1000)
}
export function usePlant(){
 const session=inject('session'),{plant:p,me}=session
 const machines=computed(()=>p.masters.filter(x=>x.kind==='Machine'))
 const orders=computed(()=>p.orders.map(o=>{
   const h=o.header||{},slots=p.slots.filter(s=>s.orderId===o.id),last=slots.at(-1)
   const log=p.logs.filter(x=>x.orderId===o.id),op=o.steps[o.step],finished=o.phase==='Completed'
   const due=h.due||day(last?.end),done=finished?log[0]?.at:null
   const delayDays=due&&!finished&&o.phase!=='Cancelled'?Math.max(0,(Date.parse(day(Date.now()))-Date.parse(due))/86400000):0
   return {...o,op,slots,log,workOrderNo:code(o.id),baseCd:me.value.site,productCd:o.product.split(' · ')[0],productName:o.product.split(' · ').slice(1).join(' · '),customerCd:h.customer,orderNo1:h.salesNo,lotNo:h.lot,priority:h.priority||1,deliveryDate:due,delayDays,
    productionQty:o.plan,completedQty:finished?o.good:0,defectQty:o.scrap+(finished?0:o.defect),planStartDate:day(slots[0]?.start),planEndDate:day(last?.end),actualStartDate:log.findLast(x=>x.action==='Start')?.at,actualEndDate:done,
    processCount:o.steps.length,completedProcessCount:log.filter(x=>x.action==='Approve').length,status:phaseCodes[o.phase],progressRate:finished?100:Math.floor((o.step+(o.good+o.defect)/o.target)*100/o.steps.length),wgCd:op.center,processCd:op.name}
 }))
 const lookup=computed(()=>new Map(orders.value.map(o=>[o.id,o])))
 const events=computed(()=>p.logs.map(x=>{
   const o=lookup.value.get(x.orderId)
   return {...x,processCd:o.steps[x.step].name,productCd:o.productCd,productName:o.productName,workOrderNo:o.workOrderNo}
 }))
 const results=computed(()=>events.value.map(x=>({...x,resultNo:'PR-'+x.id.slice(-8),processName:x.processCd,operatorCd:x.actor,operatorName:x.actor,resultType:x.action,machineCd:x.machine,goodQty:x.good,defectQty:x.defect,
   actualLossRate:percent(x.defect,x.good+x.defect),defectReasonCd:x.defect?x.note:'',suspendReasonCd:x.action==='Pause'?x.note:'',resultNote:['Consume','Return'].includes(x.action)?[x.material,x.lot,x.qty].join(' · '):x.note,createDate:time(x.at),actualStartTime:time(x.at),actualEndTime:time(x.at)})))
 const inspections=computed(()=>events.value.filter(x=>['Flag','Reject','Approve'].includes(x.action)).map(x=>{
   const sampled=p.readings.filter(y=>y.orderId===x.orderId&&y.revision===x.revision-1)
   const passed=sampled.filter(s=>s.pass).length
   return {...x,inspectionNo:'QC-'+x.id.slice(-8),inspectorCd:x.actor,inspectionType:x.action,overallResult:x.action==='Approve'?1:2,inspectionDate:day(x.at),createDate:time(x.at),dispositionAction:actions[x.action],itemCount:sampled.length,passCount:passed,passRate:sampled.length?percent(passed,sampled.length):'—',sampled}
 }))
 const today=()=>day(Date.now())
 const summary=computed(()=>{
   const active=orders.value.filter(o=>['Running','Paused','Inspection','Rework'].includes(o.phase))
   const reported=p.logs.filter(x=>x.action==='Report'&&day(x.at)===today())
   const good=sum(reported,x=>x.good),bad=sum(reported,x=>x.defect)
   return {inProgressCount:active.length,completedCount:orders.value.filter(x=>day(x.actualEndDate)===today()).length,totalGoodQty:good,totalDefectQty:bad,defectRate:percent(bad,good+bad),delayedCount:orders.value.filter(x=>x.delayDays>0).length}
 })
 const trendFor=n=>Array.from({length:n},(_,i)=>{
   const date=day(Date.now()-(n-i-1)*86400000),r=p.logs.filter(x=>x.action==='Report'&&day(x.at)===date)
   return {date,goodQty:sum(r,x=>x.good),defectQty:sum(r,x=>x.defect)}
 })
 const daily=computed(()=>group(p.logs.filter(x=>x.action==='Approve'),x=>day(x.at)+'|'+x.machine).map(([key,g])=>{
   const [oeeDate,machineCd]=key.split('|'),planned=sum(g,x=>x.scheduled),runtime=sum(g,x=>x.runtime),ideal=sum(g,x=>x.total*x.cycle),quality=sum(g,x=>x.firstPass*x.cycle)
   return {oeeDate,machineCd,machineName:machines.value.find(x=>x.code===machineCd)?.name,plannedRunMinutes:planned,actualRunMinutes:runtime,downtimeMinutes:planned-runtime,availability:percent(runtime,planned),performance:percent(ideal,runtime*60),quality:percent(quality,ideal),oee:percent(quality,planned*60),goodQty:sum(g,x=>x.firstPass),defectQty:sum(g,x=>x.total-x.firstPass)}
 }))
 const resources=computed(()=>machines.value.map(m=>{
   const open=orders.value.filter(x=>x.op.machine===m.code&&['Running','Paused'].includes(x.phase)),stop=p.stops.find(x=>x.machine===m.code&&Date.parse(x.start)<=Date.now()&&Date.parse(x.end)>Date.now())
   return {...m,machineCd:m.code,machineName:m.name,status:!m.active?'停用':stop?'停机':open.some(x=>x.phase==='Running')?'运行':open.length?'暂停':'空闲',current:open.map(x=>x.workOrderNo).join(' / '),todayOee:daily.value.find(x=>x.machineCd===m.code&&x.oeeDate===today())?.oee}
 }))
 return {...session,p,machines,resources,orders,lookup,events,results,inspections,summary,daily,trendFor}
}
