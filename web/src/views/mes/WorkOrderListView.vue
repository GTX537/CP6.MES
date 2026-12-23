<!-- Adapted from CP6 @ 3d500cf / WorkOrderListView.vue -->
<template>
  <div class="work-order-list">
    <!-- 検索条件 -->
    <el-card shadow="never" class="search-card">
      <el-form :model="query" label-width="100px" size="small" inline>
        <el-form-item :label="t('站点')">
          <el-input v-model="query.baseCd" style="width: 120px" :placeholder="t('站点')" />
        </el-form-item>
        <el-form-item :label="t('工单号')">
          <el-input v-model="query.workOrderNo" style="width: 180px" placeholder="WO-…" />
        </el-form-item>
        <el-form-item :label="t('订单号')">
          <el-input v-model="query.orderNo" style="width: 180px" :placeholder="t('销售订单号')" />
        </el-form-item>
        <el-form-item :label="t('产品编码')">
          <el-input v-model="query.productCd" style="width: 150px" />
        </el-form-item>
        <el-form-item :label="t('客户编码')">
          <el-input v-model="query.customerCd" style="width: 130px" />
        </el-form-item>
        <el-form-item :label="t('交期起')">
          <el-date-picker v-model="query.deliveryDateFrom" type="date" value-format="YYYY-MM-DD" style="width: 150px" />
        </el-form-item>
        <el-form-item :label="t('交期止')">
          <el-date-picker v-model="query.deliveryDateTo" type="date" value-format="YYYY-MM-DD" style="width: 150px" />
        </el-form-item>
        <el-form-item :label="t('计划开始起')">
          <el-date-picker v-model="query.planStartDateFrom" type="date" value-format="YYYY-MM-DD" style="width: 150px" />
        </el-form-item>
        <el-form-item :label="t('计划开始止')">
          <el-date-picker v-model="query.planStartDateTo" type="date" value-format="YYYY-MM-DD" style="width: 150px" />
        </el-form-item>
        <el-form-item :label="t('优先级')">
          <el-select v-model="query.priority" clearable style="width: 100px">
            <el-option v-for="o in PRIORITY_OPTIONS" :key="o.value" :label="t(o.label)" :value="o.value" />
          </el-select>
        </el-form-item>
        <el-form-item :label="t('工序')">
          <el-input v-model="query.processCd" style="width: 120px" />
        </el-form-item>
        <el-form-item label="工作中心">
          <el-input v-model="query.wgCd" style="width: 100px" />
        </el-form-item>
        <el-form-item :label="t('状态')">
          <el-checkbox-group v-model="query.statuses">
            <el-checkbox v-for="s in WORK_ORDER_STATUS_OPTIONS" :key="s.value" :value="s.value">{{ t(s.label) }}</el-checkbox>
          </el-checkbox-group>
        </el-form-item>
        <el-form-item>
          <el-checkbox v-model="query.delayedOnly">{{ t('只看逾期') }}</el-checkbox>
        </el-form-item>
        <el-form-item>
          <el-button type="primary" :loading="loading" @click="search">{{ t('查询') }}</el-button>
          <el-button @click="resetQuery">{{ t('重置') }}</el-button>
          <el-button v-show="can('Plan')" type="success" @click="onCreate">{{ t('新建工单') }}</el-button>
          <el-button type="warning" @click="exportCsv">{{ t('导出 CSV') }}</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <!-- 結果 -->
    <el-card shadow="never">
      <div style="margin-bottom: 8px;">
        <el-tag size="small">{{ t('共 {total} 条', { total }) }}</el-tag>
      </div>
      <el-table :data="rows" border stripe size="small" style="width: 100%" max-height="600">
        <el-table-column prop="workOrderNo" :label="t('工单号')" width="160" fixed />
        <el-table-column :label="t('状态')" width="100" align="center">
          <template #default="{ row }">
            <el-tag :color="getStatusColor(row.status)" effect="dark" size="small">
              {{ getStatusLabel(row.status) }}
            </el-tag>
          </template>
        </el-table-column>
        <el-table-column :label="t('优先级')" width="80" align="center">
          <template #default="{ row }">
            <el-tag v-if="row.priority === 3" type="danger" size="small">{{ t('特急') }}</el-tag>
            <el-tag v-else-if="row.priority === 2" type="warning" size="small">{{ t('紧急') }}</el-tag>
            <span v-else>{{ t('普通') }}</span>
          </template>
        </el-table-column>
        <el-table-column prop="orderNo1" :label="t('订单号')" width="140" />
        <el-table-column prop="productCd" :label="t('产品编码')" width="130" />
        <el-table-column prop="productName" :label="t('产品名称')" min-width="180" />
        <el-table-column prop="customerCd" :label="t('客户')" width="100" />
        <el-table-column prop="productionQty" :label="t('计划数量')" width="100" align="right" />
        <el-table-column prop="completedQty" :label="t('完工数量')" width="100" align="right" />
        <el-table-column :label="t('进度')" width="120" align="center">
          <template #default="{ row }">
            <el-progress :percentage="row.progressRate || 0" :stroke-width="10" />
          </template>
        </el-table-column>
        <el-table-column prop="deliveryDate" :label="t('客户交期')" width="100">
          <template #default="{ row }">{{ formatDate(row.deliveryDate) }}</template>
        </el-table-column>
        <el-table-column prop="planStartDate" :label="t('计划开始')" width="100">
          <template #default="{ row }">{{ formatDate(row.planStartDate) }}</template>
        </el-table-column>
        <el-table-column prop="planEndDate" :label="t('计划完成')" width="100">
          <template #default="{ row }">{{ formatDate(row.planEndDate) }}</template>
        </el-table-column>
        <el-table-column prop="actualStartDate" :label="t('动作时间')" width="100">
          <template #default="{ row }">{{ formatDate(row.actualStartDate) }}</template>
        </el-table-column>
        <el-table-column prop="actualEndDate" :label="t('登记时间')" width="100">
          <template #default="{ row }">{{ formatDate(row.actualEndDate) }}</template>
        </el-table-column>
        <el-table-column :label="t('逾期')" width="80" align="center">
          <template #default="{ row }">
            <el-tag v-if="row.delayDays > 0" type="danger" size="small">{{ row.delayDays }}{{ t('天') }}</el-tag>
            <span v-else>-</span>
          </template>
        </el-table-column>
        <el-table-column :label="t('工序')" width="100" align="center">
          <template #default="{ row }">
            {{ row.completedProcessCount }} / {{ row.processCount }}
          </template>
        </el-table-column>
        <el-table-column prop="defectQty" :label="t('不良数')" width="80" align="right" />
        <el-table-column prop="lotNo" :label="t('批次号')" width="120" />
        <el-table-column prop="baseCd" :label="t('站点')" width="80" />
        <el-table-column :label="t('操作')" width="180" align="center" fixed="right">
          <template #default="{ row }">
            <el-button link type="primary" size="small" @click="goDetail(row)">{{ t('详情') }}</el-button>
            <el-button link type="success" size="small" @click="goResult(row)">{{ t('报工') }}</el-button>
            <el-button v-if="row.status === 0" v-show="can('Plan')" link type="danger" size="small" @click="onDelete(row)">{{ t('取消') }}</el-button>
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
const source=orders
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
.work-order-list {
  padding: 16px;
}
.search-card {
  margin-bottom: 12px;
}
</style>
