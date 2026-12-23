export const labels={Draft:'草稿',Released:'待开工',Running:'生产中',Paused:'已暂停',Inspection:'待质检',Rework:'待返工',Completed:'已完工',Cancelled:'已取消'}
export const actions={Rebind:'设备换绑',Cancel:'取消',Create:'新建',Release:'下达',Start:'开工',Pause:'暂停',Resume:'恢复',Reserve:'预留',Unreserve:'解除预留',Stage:'配送上线',Unstage:'线边退回',Consume:'领用',Return:'退料',Report:'报工',Submit:'送检',Approve:'检验放行',Flag:'登记不良',Reject:'退回返工',Repair:'返工送检'}
export const kinds={Product:'产品',Center:'工作中心',Machine:'设备',Material:'物料',Route:'工艺路线'}
export const perms={'Mes.Master':'基础资料','Mes.Plan':'计划下达','Mes.Execute':'生产操作','Mes.Quality':'质量检验','Mes.Admin':'组织管理'}
export async function api(path,data){
 const r=await fetch('/api/'+path,{method:data===undefined?'GET':'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(data)})
 const result=await r.json().catch(()=>null)
 if(!r.ok){
   if(r.status===401) window.dispatchEvent(new Event('signedout'))
   throw Error(r.status+' · '+({401:'请检查租户、用户名和密码，或重新登录',403:'当前角色无权限',409:'工单已更新，请刷新核对后重试'}[r.status]||result?.error?.message||result?.title||'操作失败'))
 }
 return result
}
