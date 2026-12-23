<!-- Adapted from CP6 @ 3d500cf / QualityInspectionListView.vue -->
<template>
  <div class="quality-inspection-list">
    <el-card shadow="never" class="search-card">
      <el-form :model="query" label-width="100px" size="small" inline>
        <el-form-item :label="t('检验号')">
          <el-input v-model="query.inspectionNo" style="width: 180px;" />
        </el-form-item>
        <el-form-item :label="t('工单号')">
          <el-input v-model="query.workOrderNo" style="width: 180px;" />
        </el-form-item>
        <el-form-item :label="t('工序')">
          <el-input v-model="query.processCd" style="width: 130px;" />
        </el-form-item>
        <el-form-item :label="t('检验员')">
          <el-input v-model="query.inspectorCd" style="width: 130px;" />
        </el-form-item>
        <el-form-item :label="t('检验类型')">
          <el-select v-model="query.inspectionType" clearable style="width: 130px;">
            <el-option v-for="o in INSPECTION_TYPE_OPTIONS" :key="o.value" :label="t(o.label)" :value="o.value" />
          </el-select>
        </el-form-item>
        <el-form-item :label="t('综合判定')">
          <el-select v-model="query.overallResult" clearable style="width: 130px;">
            <el-option v-for="o in OVERALL_RESULT_OPTIONS" :key="o.value" :label="t(o.label)" :value="o.value" />
          </el-select>
        </el-form-item>
        <el-form-item :label="t('检验日期起')">
          <el-date-picker v-model="query.dateFrom" type="date" value-format="YYYY-MM-DD" style="width: 150px;" />
        </el-form-item>
        <el-form-item :label="t('检验日期止')">
          <el-date-picker v-model="query.dateTo" type="date" value-format="YYYY-MM-DD" style="width: 150px;" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" :loading="loading" @click="search">{{ t('查询') }}</el-button>
          <el-button @click="reset">{{ t('重置') }}</el-button>
          <el-button v-show="can('Quality')" type="success" @click="goNew">{{ t('新建检验') }}</el-button>
          <el-button type="warning" @click="exportCsv">{{ t('导出 CSV') }}</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <el-card shadow="never">
      <div style="margin-bottom: 8px;">
        <el-tag size="small">{{ t('共 {n} 条', { n: total }) }}</el-tag>
      </div>
      <el-table :data="rows" border stripe size="small" style="width: 100%;" max-height="600">
        <el-table-column prop="inspectionNo" :label="t('检验号')" width="160" fixed />
        <el-table-column prop="workOrderNo" :label="t('工单号')" width="160" />
        <el-table-column prop="productCd" :label="t('产品编码')" width="130" />
        <el-table-column prop="productName" :label="t('产品名称')" min-width="160" />
        <el-table-column prop="processCd" :label="t('工序')" width="100" />
        <el-table-column :label="t('检验类型')" width="100" align="center">
          <template #default="{ row }">{{ getTypeLabel(row.inspectionType) }}</template>
        </el-table-column>
        <el-table-column prop="inspectionDate" :label="t('检验日期')" width="110">
          <template #default="{ row }">{{ formatDate(row.inspectionDate) }}</template>
        </el-table-column>
        <el-table-column prop="inspectorCd" :label="t('检验员')" width="100" />
        <el-table-column :label="t('项目数 / 合格')" width="120" align="center">
          <template #default="{ row }">{{ row.passCount }} / {{ row.itemCount }}</template>
        </el-table-column>
        <el-table-column :label="t('合格率')" width="140" align="center">
          <template #default="{ row }">
            <el-progress :percentage="row.passRate || 0" :stroke-width="10" />
          </template>
        </el-table-column>
        <el-table-column :label="t('综合判定')" width="100" align="center">
          <template #default="{ row }">
            <el-tag v-if="row.overallResult" :color="getResultColor(row.overallResult)" effect="dark" size="small">
              {{ getResultLabel(row.overallResult) }}
            </el-tag>
            <span v-else>-</span>
          </template>
        </el-table-column>
        <el-table-column :label="t('处置')" width="110" align="center">
          <template #default="{ row }">{{ getDispositionLabel(row.dispositionAction) }}</template>
        </el-table-column>
        <el-table-column :label="t('登记时间')" width="160">
          <template #default="{ row }">{{ formatDateTime(row.createDate) }}</template>
        </el-table-column>
        <el-table-column :label="t('操作')" width="100" align="center" fixed="right">
          <template #default="{ row }">
            <el-button link type="primary" size="small" @click="goDetail(row)">{{ t('详情') }}</el-button>
          </template>
        </el-table-column>
      </el-table>

      <div style="margin-top: 12px; text-align: right;">
        <el-pagination
          v-model:current-page="query.pageIndex"
          v-model:page-size="query.pageSize"
          :total="total"
          :page-sizes="[10, 20, 50, 100]"
          layout="total, sizes, prev, pager, next, jumper"
          background
          @current-change="search"
          @size-change="search"
        />
      </div>
    </el-card>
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
const {orders,results,inspections,run,reload,busy:loading,can}=usePlant()
const source=inspections
const query=reactive<any>({statuses:[],pageIndex:1,pageSize:10})
const filtered=computed(()=>source.value.filter(r=>Object.entries(query).every(([key,v])=>{
 if(['pageIndex','pageSize'].includes(key)||!v)return true
 if(key==='statuses')return !v.length||v.includes(r.status)
 if(key==='delayedOnly')return r.delayDays>0
 if(/From$|To$/.test(key)){
  const field=key.replace(/From$|To$/,'')
  const date=field==='date'?(String(v).length>10?new Date(Date.parse(r.at)+28800000).toISOString().slice(0,19):day(r.at)):r[field]
  return !!date&&(key.endsWith('From')?date>=v:date<=v)
 }
 const value=key==='orderNo'?r.orderNo1:r[key]
 return String(value??'').toLowerCase().includes(String(v).toLowerCase())
})))
const total=computed(()=>filtered.value.length)
const rows=computed(()=>filtered.value.slice((query.pageIndex-1)*query.pageSize,query.pageIndex*query.pageSize))
const options=map=>Object.entries(map).map(([value,label])=>({value,label}))
const WORK_ORDER_STATUS_OPTIONS=Object.entries(phaseCodes).map(([k,value])=>({value,label:labels[k]}))
const PRIORITY_OPTIONS=['普通','紧急','特急'].map((label,i)=>({label,value:i+1}))
const RESULT_TYPE_OPTIONS=options(actions),INSPECTION_TYPE_OPTIONS=options({Flag:'登记不良',Approve:'放行',Reject:'退回'})
const OVERALL_RESULT_OPTIONS=[{value:1,label:'合格放行'},{value:2,label:'不合格'}]
const getResultTypeLabel=v=>actions[v],getResultTypeTag=v=>v==='Approve'?'success':v==='Reject'?'danger':'primary'
const getTypeLabel=getResultTypeLabel,getResultLabel=v=>v===1?'合格放行':'不合格',getResultColor=v=>v===1?'#168268':'#d4523e'
const getDispositionLabel=v=>v,getStatusLabel=v=>WORK_ORDER_STATUS_OPTIONS.find(x=>x.value===v)?.label
const getStatusColor=v=>({2:'#b87219',3:'#1877bb',4:'#14856c',5:'#9a5b34',6:'#7954bd',7:'#c35134'}[v]||'#758394')
const formatDate=v=>v?.slice(0,10)||'—',formatDateTime=v=>v||'—'
const search=()=>run(reload),reset=()=>{for(const k of Object.keys(query))delete query[k];Object.assign(query,{statuses:[],pageIndex:1,pageSize:10})},resetQuery=reset
const exportCsv=()=>csv('MES记录',filtered.value)
const onCreate=()=>router.push('/mes/work-order'),goNew=()=>router.push('/mes/quality-inspection')
const goDetail=r=>router.push(r.inspectionNo?'/mes/quality-inspection?id='+r.orderId+'&record='+r.id:'/mes/work-order?id='+r.id)
const goResult=r=>router.push('/mes/production-result?id='+r.id)
async function onDelete(r){
 if(await ElMessageBox.confirm('取消草稿 '+r.workOrderNo+'？','确认').catch(()=>false)) run(async()=>{await api('orders/'+r.id+'/actions',{action:'Cancel',revision:r.revision});await reload()})
}

</script>
<style scoped>
.quality-inspection-list { padding: 16px; }
.search-card { margin-bottom: 12px; }
</style>
