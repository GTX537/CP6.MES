<script setup>
import {ref,reactive,provide,onMounted,computed,watch} from 'vue'
import {api} from './api'
import router,{sections} from './router'
import {useRoute} from 'vue-router'
const route=useRoute()
const me=ref(),busy=ref(false),error=ref(''),version=ref(0),collapsed=ref(innerWidth<850),plant=reactive({})
matchMedia('(max-width:849px)').addEventListener('change',event=>{collapsed.value=event.matches})
const login=reactive({tenant:'alpha',name:'admin',password:''})
const can=p=>me.value?.permissions.includes('Mes.'+p)
const visible=key=>me.value?.site==='host'?key==='tenants':key!=='tenants'&&(key!=='team'||can('Admin'))
const nav=computed(()=>sections.map(([g,rs])=>[g,rs.filter(([key])=>visible(key))]).filter(([,rs])=>rs.length))
let generation=0
function clear(){generation++;me.value=null;Object.keys(plant).forEach(k=>delete plant[k])}
window.addEventListener('signedout',clear)
async function reload(){
 const token=++generation
 if(me.value?.site==='host')return
 const data=await api('plant')
 if(token===generation){Object.assign(plant,data);updated.value=new Date()}
}
async function run(task){
 if(busy.value)return
 busy.value=true;error.value=''
 try{await task()}catch(e){error.value=e.message}finally{busy.value=false}
}
function guard(){
 if(!me.value)return
 if(me.value.site==='host'&&route.path!=='/mes/tenants')return router.replace('/mes/tenants')
 if(!visible(route.path.split('/').at(-1)))return router.replace('/mes/dashboard')
}
async function session(signIn=false){
 let user
 await run(async()=>{
  if(signIn){await api('access/login',login);login.password=''}
  const identity=await api('access/me')
  if(identity.site!=='host')await reload()
  user=identity
 })
 if(user){me.value=user;version.value++;await guard()}
}
function enter(){session(true)}
function exit(){run(async()=>{await api('access/logout',{});clear();await router.replace('/mes/dashboard')})}
provide('session',{me,can,run,busy,error,reload,plant})
onMounted(async()=>{await session();if(error.value.startsWith('401'))error.value=''})
watch(()=>route.fullPath,()=>{error.value='';guard();if(me.value&&!busy.value)reload().catch(e=>error.value=e.message)})

import Brand from './Brand.vue'
import {LayoutDashboard,MonitorPlay,ChartColumnIncreasing,Gauge,ClipboardList,FilePlus2,CalendarRange,Factory,History,ScanLine,ClipboardCheck,ShieldAlert,Ruler,Cpu,Building2,Coins,Settings2,Workflow,Cable,Network,Database,Users,Building,PanelLeft,ChevronRight,ChevronDown,RefreshCw,BookOpen,LogOut,Menu,X,ArrowRight,LockKeyhole,UserRound,Eye,EyeOff,Search} from 'lucide-vue-next'
const icons=[LayoutDashboard,MonitorPlay,ChartColumnIncreasing,Gauge,FilePlus2,ClipboardList,FilePlus2,Database,CalendarRange,Factory,History,ClipboardCheck,ScanLine,ClipboardCheck,ShieldAlert,Ruler,Cpu,Building2,Coins,Settings2,Workflow,Cable,Network,Database,Users,Building]
const iconMap=Object.fromEntries(sections.flatMap(x=>x[1]).map(([key],i)=>[key,icons[i]]))
const hidden=reactive({}),updated=ref(new Date()),show=ref(false),search=ref('')
const links=computed(()=>nav.value.map(([g,rs])=>[g,rs.filter(([k,l])=>!search.value||l.includes(search.value)||k.includes(search.value))]).filter(x=>x[1].length))
const stamp=computed(()=>updated.value.toLocaleTimeString('zh-CN',{hour12:false,timeZone:'Asia/Shanghai'}))
watch(()=>route.fullPath,()=>{if(innerWidth<850)collapsed.value=true;search.value='';hidden[route.meta.group]=false})
</script>
<template>
<div v-if="!me" class="signin">
 <div class="blueprint">
  <Brand/><div class="bp-grid"></div>
  <svg class="gear" viewBox="-300 -300 600 600" fill="none" stroke="currentColor">
    <g opacity=".55"><circle v-for="r in [110,175,219,245,253]" :r="r" stroke-dasharray="6 5"/><path d="M-300 0H300 M0-300V300"/><path v-for="i in 72" d="M0 -244v8" :transform="'rotate('+5*i+')'"/></g>
    <g stroke-width="1.5" transform="rotate(7)"><path v-for="i in 24" :transform="'rotate('+15*i+')'" d="M-25 -187L-17 -190 -11 -215H11L17 -190 25 -187"/>
    <circle r="173"/><circle r="161"/><circle r="120"/><circle r="104"/><circle r="87"/><circle r="68"/>
    <g v-for="i in 12" :transform="'rotate('+30*i+')'"><circle cy="-141" r="13"/><circle cy="-141" r="9"/><path d="M-17 -141H17 M0 -158V-124" opacity=".5"/></g></g>
    <path d="M80 80l124 112h88M143 -142l72 -73h75M-104 -80l-90 -80h-100"/><g fill="currentColor"><circle cx="80" cy="80" r="4"/><circle cx="-104" cy="-80" r="4"/><circle cx="143" cy="-142" r="4"/></g>
  </svg>
  <div class="bp-title">制造执行系统<span>Manufacturing Execution System</span></div>
 </div>
 <form class="login" @submit.prevent="enter"><Brand/><h1>登录工作台</h1><div class="hint">使用所属租户的账户登录</div>
 <label>租户<div><Building2/><input aria-label="租户" v-model.trim="login.tenant" autocomplete="organization" required></div></label>
 <label>用户名<div><UserRound/><input aria-label="用户名" v-model.trim="login.name" autocomplete="username" required></div></label>
 <label>密码<div><LockKeyhole/><input aria-label="密码" :type="show?'text':'password'" placeholder="输入密码" v-model="login.password" autocomplete="current-password" required><button type="button" aria-label="显示或隐藏密码" @click="show=!show"><component :is="show?EyeOff:Eye"/></button></div></label>
 <p role="alert" v-if="error">{{error}}</p><button class="primary" :disabled="busy">登录工作台 <ArrowRight/></button>
 </form>
</div>
<div v-else class="shell" :class="{collapsed}">
<div v-if="!collapsed" class="veil" @click="collapsed=true"></div>
<div class="rail">
 <Brand/><button class="close-rail" @click="collapsed=true" aria-label="关闭导航"><X/></button>
 <div class="rail-search" v-if="me.site!=='host'"><Search/><input placeholder="查找功能" aria-label="查找功能" v-model.trim="search"></div>
 <div class="groups">
  <div v-for="[group,items] in links" :key="group" class="navgroup">
   <button class="group" @click="hidden[group]=!hidden[group]">{{group}}<component :is="hidden[group]?ChevronRight:ChevronDown"/></button>
   <template v-if="!hidden[group]||search"><router-link v-for="[key,title] in items" :to="'/mes/'+key" :key="key"><component :is="iconMap[key]"/>{{title}}</router-link></template>
  </div>
  <div v-if="!links.length" class="hint">未找到匹配的功能</div>
 </div>
 <div class="profile"><div>{{me.name[0].toUpperCase()}}</div><span>{{me.name}}<small>{{me.roles[0]||'平台管理员'}}</small></span><button aria-label="退出" title="退出" @click="exit" :disabled="busy"><LogOut/></button></div>
</div>
<div class="workspace">
 <div class="top">
  <button @click="collapsed=!collapsed" aria-label="切换菜单"><PanelLeft/></button>
  <div class="crumb">{{route.meta.group}}<ChevronRight/><b>{{route.meta.title}}</b></div>
  <div class="site"><Factory/>{{me.site}}</div>
  <a href="/swagger/index.html" target="_blank" title="API 文档"><BookOpen/> API 文档</a>
  <button aria-label="刷新" title="刷新数据" @click="session()" :disabled="busy"><RefreshCw :class="{spin:busy}"/></button>
 </div>
 <div class="surface">
  <div class="pageTitle" v-if="route.meta.title!=='生产控制塔'"><h1>{{route.meta.title}}</h1><div class="hint"><span class="online"></span>更新于 {{stamp}}</div></div>
  <p role="alert" v-if="error" @click="error=''">{{error}}</p>
  <router-view :key="route.fullPath+version" v-if="me.site==='host'?route.path==='/mes/tenants':plant.orders&&route.path!=='/mes/tenants'"/>
 </div>
</div>
</div></template>
