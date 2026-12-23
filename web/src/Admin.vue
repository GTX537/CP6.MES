<script setup>
import {ref,inject,onMounted} from 'vue'
import {api,perms} from './api'
const {run,busy,me}=inject('session'),host=me.value.site==='host'
const data=ref(),name=ref(''),password=ref(''),role=ref('Viewer'),roleName=ref(''),permissions=ref([])
async function load(){data.value=await api('access/'+(host?'sites':'team'))}
function save(path,body){run(async()=>{
 await api('access/'+path,body)
 name.value=password.value=roleName.value='';permissions.value=[]
 await load()
})}
onMounted(()=>run(load))
</script>
<template>
<template v-if="data">
<article v-if="host">
<h3>新建租户</h3>
<form class="panel row" @submit.prevent="save('sites',{name,password})">
<label>租户标识<input required v-model.trim="name" placeholder="如 factory01"></label>
<label>admin 初始密码<input required minlength="10" type="password" v-model="password" autocomplete="new-password"></label>
<button class="primary" :disabled="busy">创建租户</button></form>
<div class="log" v-for="s in data"><b>{{s.name}}</b><span>{{s.active?'启用中':'已停用'}}</span><button :disabled="busy" @click="save('status',{id:s.id,active:!s.active})">{{s.active?'停用':'启用'}}</button></div></article>
<template v-else>
<article><h3>成员管理</h3>
<form class="panel row" @submit.prevent="save('users',{name,password,role,active:true})">
<label>新用户名<input required v-model.trim="name"></label>
<label>密码<input type="password" v-model="password" autocomplete="new-password" minlength="10" required placeholder="至少 10 位，含大小写、数字和符号"></label>
<label>角色<select v-model="role"><option v-for="r in data.roles">{{r.name}}</option></select></label><button class="primary" :disabled="busy">新增成员</button></form>
<div class="log" v-for="u in data.members"><b>{{u.name}}</b><span>{{u.active?'正常':'停用'}}</span>
<select :disabled="busy||u.name==='admin'" :value="u.role" @change="save('users',{...u,role:$event.target.value})"><option v-for="r in data.roles">{{r.name}}</option></select>
<button :disabled="busy||u.name==='admin'" @click="save('users',{...u,active:!u.active})">{{u.active?'停用':'启用'}}</button></div>
</article>
<article><h3>角色权限</h3>
<form class="panel" @submit.prevent="save('roles',{name:roleName,permissions})"><label>角色名称<input required v-model.trim="roleName" placeholder="新角色或选择下方已有角色"></label>
<div class="row"><label v-for="(v,k) in perms" v-show="k!=='Mes.Admin'"><input type="checkbox" :value="k" v-model="permissions">{{v}}</label><button class="primary" :disabled="busy">保存授权</button></div></form>
<div class="log" v-for="r in data.roles"><b>{{r.name}}</b><span>{{r.permissions.map(p=>perms[p]).join(' · ')||'只读'}}</span><button :disabled="r.name==='Manager'" @click="roleName=r.name;permissions=[...r.permissions]">编辑</button></div>
</article></template>
</template>
</template>
