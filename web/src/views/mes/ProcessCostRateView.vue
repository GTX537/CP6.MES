<!-- Adapted from CP6 @ 3d500cf / ProcessCostRateView.vue -->
<template>
  <div class="mes-process-cost-rate">
    <div class="page-header">
      <h2>{{ t('工序费率') }}</h2>
      <span class="subtitle">{{ t('人工费率') }} / {{ t('制造费率') }} / {{ t('生效日') }}</span>
    </div>
    <el-card shadow="never">
      <div class="table-toolbar">
        <el-input v-model="filterWgCd" size="small" style="width: 220px" :placeholder="t('工作中心')" clearable @keyup.enter="reload" />
        <el-button type="primary" size="small" @click="reload">{{ t('查询') }}</el-button>
        <el-button  size="small" @click="openCreate" :disabled="!canWrite('edit')">{{ t('新增') }}</el-button>
        <el-tag size="small" type="info">{{ t('共 {n} 条', { n: rows.length }) }}</el-tag>
      </div>

      <el-table :data="rows" border stripe size="small" max-height="600" v-loading="loading">
        <el-table-column prop="wgCd" :label="t('工作中心')" width="150" show-overflow-tooltip />
        <el-table-column :label="t('人工费率')" width="180" align="right">
          <template #default="{ row }">{{ row.laborRate ?? '—' }}</template>
        </el-table-column>
        <el-table-column :label="t('制造费率')" width="180" align="right">
          <template #default="{ row }">{{ row.overheadRate ?? '—' }}</template>
        </el-table-column>
        <el-table-column :label="t('生效日')" width="140">
          <template #default="{ row }">{{ fmtDate(row.validFrom) }}</template>
        </el-table-column>
        <el-table-column :label="t('失效日')" width="140">
          <template #default="{ row }">{{ row.validTo ? fmtDate(row.validTo) : t('长期') }}</template>
        </el-table-column>
        <el-table-column :label="t('操作')" width="140" fixed="right">
          <template #default="{ row }">
            <el-button  link type="primary" size="small" @click="openEdit(row)" :disabled="!canWrite('edit')">{{ t('编辑') }}</el-button>
            <el-button  link type="danger" size="small" @click="doDelete(row)" :disabled="!canWrite('del')">{{ t('删除') }}</el-button>
          </template>
        </el-table-column>
        <template #empty><span>{{ t('暂无数据') }}</span></template>
      </el-table>
    </el-card>

    <el-dialog v-model="dialogVisible" :title="t('工序费率')" width="560">
      <el-form :model="form" label-width="100px" size="small">
        <el-form-item :label="t('工作中心')" required>
          <el-input v-model="form.wgCd" maxlength="10" :disabled="editing" />
        </el-form-item>
        <el-row :gutter="12">
          <el-col :span="12"><el-form-item :label="t('人工费率')"><el-input v-model="form.laborRate" inputmode="decimal" :disabled="editing && !form.laborRateWritable" :placeholder="form.laborRate == null ? '—' : ''" /></el-form-item></el-col>
          <el-col :span="12"><el-form-item :label="t('制造费率')"><el-input v-model="form.overheadRate" inputmode="decimal" :disabled="editing && !form.overheadRateWritable" :placeholder="form.overheadRate == null ? '—' : ''" /></el-form-item></el-col>
        </el-row>
        <el-row :gutter="12">
          <el-col :span="12"><el-form-item :label="t('生效日')" required><el-date-picker v-model="form.validFrom" type="date" value-format="YYYY-MM-DD" style="width:100%" /></el-form-item></el-col>
          <el-col :span="12"><el-form-item :label="t('失效日')"><el-date-picker v-model="form.validTo" type="date" value-format="YYYY-MM-DD" style="width:100%" :placeholder="t('长期')" clearable /></el-form-item></el-col>
        </el-row>
      </el-form>
      <template #footer>
        <el-button @click="dialogVisible = false" :disabled="saving">{{ t('取消') }}</el-button>
        <el-button type="primary" :loading="saving" :disabled="!canWrite('edit')" @click="submit">{{ t('确定') }}</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import {ref,computed,reactive,onMounted,onBeforeUnmount} from 'vue'
import {useRouter} from 'vue-router'
import {ElMessageBox} from 'element-plus'
import {Back,FullScreen,Close,Refresh,Search,Download,RefreshLeft} from '@element-plus/icons-vue'
import {usePlant,day,time,group,sum,percent,recent,phaseCodes,csv} from '../../plant'
import {actions,labels,api} from '../../api'
const t=(key,args={})=>key.replace(/\{(\w+)\}/g,(_,k)=>args[k]??'')
const router=useRouter()
const center=false
const {p,reload:load,run,busy:saving,can}=usePlant()
const keyword=ref(''),filterWgCd=keyword,loading=saving,dialogVisible=ref(false),editing=ref(false),form=ref<any>({})
const rows=computed(()=>(center?p.masters.filter(m=>m.kind==='Center').map(m=>({...m,wgCd:m.code,wgName:m.name,enable:m.active,dailyCapacityHours:m.resource?.hours??8})):p.rates.map(r=>({...r,wgCd:r.center,laborRate:r.labor,overheadRate:r.overhead,validFrom:r.from,validTo:r.until,laborRateWritable:true,overheadRateWritable:true}))).filter(r=>(r.wgCd+' '+(r.wgName||'')).includes(keyword.value||'')))
const reload=()=>run(load),fmtDate=x=>x,canWrite=()=>can('Master')&&!saving.value
function openCreate(){form.value={wgCd:'',wgName:'',enable:true,dailyCapacityHours:8,validFrom:day(Date.now()),laborRate:0,overheadRate:0};editing.value=false;dialogVisible.value=true}
function openEdit(row){form.value={...row};editing.value=true;dialogVisible.value=true}
async function doDelete(row){
 if(await ElMessageBox.confirm('确认删除该费率？','确认').catch(()=>false))run(async()=>{await api('plant/rates/'+row.id+'/remove?stamp='+row.stamp,{});await load()})
}
function submit(){run(async()=>{
 const f=form.value
 if(center){
  if(!(Number(f.dailyCapacityHours)>0&&Number(f.dailyCapacityHours)<=24))throw Error('日可用产能须大于 0 且不超过 24 小时')
  let m=f
  if(!editing.value){
   await api('orders/masters',{kind:'Center',code:f.wgCd,name:f.wgName,parent:'',steps:[]})
   await load();m=p.masters.find(x=>x.kind==='Center'&&x.code===f.wgCd.trim().toUpperCase())
  }
  await api('plant/resources',{capability:'',source:'',model:'',vendor:'',...m.resource,id:m.id,stamp:m.stamp,parent:'',hours:Number(f.dailyCapacityHours),active:f.enable,name:f.wgName})
 }else await api('plant/rates',{id:f.id,stamp:f.stamp,center:f.wgCd,labor:Number(f.laborRate),overhead:Number(f.overheadRate),from:f.validFrom,until:f.validTo||null})
 dialogVisible.value=false;await load()
})}

</script>
<style scoped>
.mes-process-cost-rate { padding: 16px; }
.page-header { margin-bottom: 12px; }
.page-header h2 { margin: 0; color: #303133; font-size: 20px; font-weight: 650; }
.subtitle { color: #909399; font-size: 12px; }
.table-toolbar { margin-bottom: 8px; display: flex; gap: 8px; align-items: center; flex-wrap: wrap; }
</style>
