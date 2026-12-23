using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using Mes.Infrastructure;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Identity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Security.Claims;
using Volo.Abp.TenantManagement;
using Volo.Abp.Uow;
using Microsoft.AspNetCore.Identity;
using IdentityUser=Volo.Abp.Identity.IdentityUser;
using IdentityRole=Volo.Abp.Identity.IdentityRole;

public class DirectoryService(IdentityUserManager users,IdentityRoleManager roles,ICurrentTenant current,
    ITenantRepository sites,TenantManager manager,MesDbContext db):IDirectory
{
    public static readonly string[] All=["Mes.Plan","Mes.Execute","Mes.Quality","Mes.Master","Mes.Admin"];
    public static void Require(bool ok,string reason)
    {
        if(!ok) throw new UserFriendlyException(reason,code:"Mes:Rule");
    }
    static void Check(IdentityResult result) => Require(result.Succeeded,string.Join(" ",result.Errors.Select(x=>x.Description)));
    static void Name(string name) => Require(System.Text.RegularExpressions.Regex.IsMatch(name??"","^[a-zA-Z][a-zA-Z0-9_-]{1,31}$"),"名称需 2–32 位，字母开头，可使用数字、下划线和短横线。");

    public async Task SetRole(RoleChange input,bool seed=false)
    {
        Name(input.Name);
        Require(seed || !input.Name.Equals("Manager",StringComparison.OrdinalIgnoreCase),"主管角色受保护。");
        Require(input.Permissions!=null && input.Permissions.All(x=>All.Contains(x)&&(seed||x!="Mes.Admin")),"权限无效。");
        var role=await roles.FindByNameAsync(input.Name);
        var item=role??new IdentityRole(Guid.NewGuid(),input.Name,current.Id);
        item.SetProperty("MesGrants",string.Join(",",input.Permissions!.Distinct()));
        Check(role==null ? await roles.CreateAsync(item) : await roles.UpdateAsync(item));
    }

    public async Task SetUser(Account input,bool seed=false)
    {
        Name(input.Name);
        Require(seed||!input.Name.Equals("admin",StringComparison.OrdinalIgnoreCase),"内置管理员受保护。");
        var role=await roles.FindByNameAsync(input.Role);
        Require(role!=null,"请选择本租户的角色。");
        var user=await users.FindByNameAsync(input.Name);
        if(user==null)
        {
            Require(!string.IsNullOrEmpty(input.Password)&&input.Password.Length>=10,"新账户密码至少 10 位，并包含大小写、数字和符号。");
            user=new IdentityUser(Guid.NewGuid(),input.Name,input.Name+"@mes.example",current.Id);
            Check(await users.CreateAsync(user,input.Password!));
        }
        else Require(string.IsNullOrEmpty(input.Password),"已有账户请留空密码，仅更新角色与状态。");
        user.SetIsActive(input.Active);
        Check(await users.UpdateAsync(user));
        Check(await users.SetRolesAsync(user,[role!.Name]));
        if(!seed) Check(await users.UpdateSecurityStampAsync(user));
    }

    public async Task CreateSite(NewSite input,bool examples=false)
    {
        Name(input.Name);
        Require(!input.Name.Equals("host",StringComparison.OrdinalIgnoreCase),"host 为保留名称。");
        var site=await manager.CreateAsync(input.Name);
        await sites.InsertAsync(site,autoSave:true);
        using(current.Change(site.Id))
        {
            await SetRole(new("Manager",All),true);
            await SetRole(new("Operator",["Mes.Execute"]));
            await SetRole(new("Inspector",["Mes.Quality"]));
            await SetRole(new("Viewer",[]));
            await SetUser(new("admin","Manager",true,input.Password),true);
            if(examples)
                foreach(var r in new[]{"Operator","Inspector","Viewer"})
                    await SetUser(new(r.ToLowerInvariant(),r,true,input.Password),true);
        }
    }

    public async Task Init(string? password)
    {
        if(await users.FindByNameAsync("host")!=null)return;
        Require(password?.Length>=10,"请使用 run.sh 或 run.ps1 初始化演示用户。");
        var host=new IdentityUser(Guid.NewGuid(),"host","host@mes.example",null);
        Check(await users.CreateAsync(host,password!));
        foreach(var site in new[]{"alpha","beta"}) await CreateSite(new(site,password!),true);
    }

    public async Task<ClaimsPrincipal?> Principal(Guid id,string stamp)
    {
        var user=await db.Set<IdentityUser>().AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id&&x.TenantId==current.Id);
        if(user==null || !user.IsActive || user.SecurityStamp!=stamp) return null;
        var claims=new List<Claim>{new(AbpClaimTypes.UserId,user.Id.ToString()),new(AbpClaimTypes.UserName,user.UserName),new("stamp",stamp)};
        if(current.Id is Guid tenant)
        {
            var site=await db.Set<Tenant>().AsNoTracking().FirstOrDefaultAsync(x=>x.Id==tenant);
            if(site==null || site.GetProperty<bool>("Disabled"))return null;
            claims.Add(new(AbpClaimTypes.TenantId,tenant.ToString()));
            claims.Add(new("site",site.Name));
            var assigned=await (from r in db.Set<IdentityRole>().AsNoTracking()
                                join ur in db.Set<IdentityUserRole>() on r.Id equals ur.RoleId
                                where ur.UserId==id && r.TenantId==tenant select r).ToListAsync();
            foreach(var role in assigned)
            {
                claims.Add(new(AbpClaimTypes.Role,role.Name));
                foreach(var p in Grants(role)) claims.Add(new("mes.grant",role.Name+"/"+p));
            }
        }
        else if(user.UserName=="host")claims.Add(new("site","host"));
        else return null;
        return new ClaimsPrincipal(new ClaimsIdentity(claims,"MesCookie",AbpClaimTypes.UserName,AbpClaimTypes.Role));
    }
    public static string[] Grants(IdentityRole r)=>(r.GetProperty<string>("MesGrants")??"").Split(',',StringSplitOptions.RemoveEmptyEntries);

    public async Task<ClaimsPrincipal?> Authenticate(Login input)
    {
        Guid? tenant=null;
        if(input.Tenant!="host")
        {
            tenant=await db.Set<Tenant>().Where(x=>x.Name==input.Tenant).Select(x=>(Guid?)x.Id).FirstOrDefaultAsync();
            if(!tenant.HasValue)return null;
        }
        using(current.Change(tenant))
        {
            var u=await users.FindByNameAsync(input.Name);
            if(u==null||u.TenantId!=tenant||!u.IsActive||await users.IsLockedOutAsync(u))return null;
            if(!await users.CheckPasswordAsync(u,input.Password))
            {
                await users.AccessFailedAsync(u);
                return null;
            }
            await users.ResetAccessFailedCountAsync(u);
            var principal=await Principal(u.Id,u.SecurityStamp!);
            return principal;
        }
    }
    public async Task<object> SitesAsync()=> (await sites.GetListAsync()).Select(x=>new{x.Id,x.Name,active=!x.GetProperty<bool>("Disabled")});
    public async Task ChangeAsync(SiteState input)
    {
        var site=await sites.GetAsync(input.Id);
        site.SetProperty("Disabled",!input.Active);
        await sites.UpdateAsync(site,true);
    }

    public async Task<object> TeamAsync()
    {
        var roles=await db.Set<IdentityRole>().AsNoTracking().Where(r=>r.TenantId==current.Id).ToListAsync();
        var members=await (from u in db.Set<IdentityUser>() join ur in db.Set<IdentityUserRole>() on u.Id equals ur.UserId
            join r in db.Set<IdentityRole>() on ur.RoleId equals r.Id where u.TenantId==current.Id && r.TenantId==current.Id select new {name=u.UserName,role=r.Name,active=u.IsActive}).ToListAsync();
        return new {roles=roles.Select(r=>new{r.Name,permissions=DirectoryService.Grants(r)}),members};
    }
}
