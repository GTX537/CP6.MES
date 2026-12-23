using Volo.Abp.Uow;
using Microsoft.AspNetCore.Authentication;
using Mes.Application;
using Mes.Infrastructure;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using Volo.Abp;
using Volo.Abp.AspNetCore.Mvc;
using Volo.Abp.Autofac;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.PostgreSql;
using Volo.Abp.Modularity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Security.Claims;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseAutofac();
await builder.AddApplicationAsync<MesModule>();
var app = builder.Build();
await app.InitializeApplicationAsync();
await app.RunAsync();

[DependsOn(typeof(AbpAspNetCoreMvcModule),typeof(AbpAutofacModule),typeof(Volo.Abp.Identity.AspNetCore.AbpIdentityAspNetCoreModule),typeof(Volo.Abp.Swashbuckle.AbpSwashbuckleModule),typeof(MesHttpApiModule),typeof(MesPersistenceModule),typeof(MesApplicationModule))]
public class MesModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<Volo.Abp.AspNetCore.ExceptionHandling.AbpExceptionHttpStatusCodeOptions>(o=>{
            o.Map("Mes:Conflict",System.Net.HttpStatusCode.Conflict);
            o.Map("Mes:Rule",System.Net.HttpStatusCode.UnprocessableEntity);
        });
        Configure<Volo.Abp.Timing.AbpClockOptions>(o=>o.Kind=DateTimeKind.Utc);
        Configure<AbpMultiTenancyOptions>(o=>o.IsEnabled=true);

        context.Services.AddSignalR();
        context.Services.AddScoped<IDirectory,DirectoryService>();
        context.Services.AddAuthentication(o=>o.DefaultScheme=o.DefaultAuthenticateScheme=o.DefaultChallengeScheme=o.DefaultForbidScheme="MesCookie")
            .AddCookie("MesCookie",o=>{
                o.Cookie.Name="Mes.Session";
                o.Cookie.SameSite=SameSiteMode.Strict;
                o.ExpireTimeSpan=TimeSpan.FromHours(4);
                o.Events.OnRedirectToLogin=c=>{c.Response.StatusCode=401;return Task.CompletedTask;};
                o.Events.OnRedirectToAccessDenied=c=>{c.Response.StatusCode=403;return Task.CompletedTask;};
            });
        context.Services.AddAuthorization(o=>o.AddPolicy("HostOnly",p=>p.RequireClaim("site","host")));
        context.Services.AddTransient<Volo.Abp.Authorization.Permissions.IPermissionStore,PermissionStore>();
        context.Services.AddAbpSwaggerGen(o=>{
            o.SwaggerDoc("v1",new(){Title="CP6 MES",Version="v3"});
            o.DocInclusionPredicate((_,d)=>d.RelativePath?.StartsWith("api/")==true && !d.RelativePath.StartsWith("api/abp/"));
            o.CustomSchemaIds(t=>t.FullName!.Replace("+","."));
        });
    }

    public override void OnApplicationInitialization(ApplicationInitializationContext context)
    {
        var app=context.GetApplicationBuilder();
        app.Use(async (ctx,next)=>{ if(HttpMethods.IsGet(ctx.Request.Method)&&ctx.Request.Path.StartsWithSegments("/mes"))ctx.Request.Path="/index.html"; await next(); });
        app.UseDefaultFiles();
        app.UseStaticFiles();
        app.UseSwagger();
        app.UseSwaggerUI();
        app.UseRouting();
        app.UseAuthentication();
        app.Use(async (ctx,next)=>{
            if(!HttpMethods.IsGet(ctx.Request.Method) && !ctx.Request.HasJsonContentType())
            { ctx.Response.StatusCode=415;return; }
            Guid? tid=Guid.TryParse(ctx.User.FindFirstValue(AbpClaimTypes.TenantId),out var tenant)?tenant:null;
            using var changed=ctx.RequestServices.GetRequiredService<ICurrentTenant>().Change(tid);
            if(ctx.User.Identity?.IsAuthenticated==true && !ctx.Request.Path.StartsWithSegments("/api/access/login") && !ctx.Request.Path.StartsWithSegments("/api/access/logout"))
            {
                var fresh=await ctx.RequestServices.GetRequiredService<IDirectory>().Principal(Guid.Parse(ctx.User.FindFirstValue(AbpClaimTypes.UserId)!),ctx.User.FindFirstValue("stamp")!);
                if(fresh==null){ctx.Response.StatusCode=401;return;}
                ctx.User=fresh;
            }
            if(!ctx.Request.Path.StartsWithSegments("/api/access") && (!tid.HasValue || ctx.User.Identity?.IsAuthenticated!=true))
            {ctx.Response.StatusCode=ctx.User.Identity?.IsAuthenticated==true?403:401;return;}
            await next();
        });
        app.UseUnitOfWork();
        app.UseAuthorization();
        app.UseConfiguredEndpoints(endpoints=>endpoints.MapHub<ProductionHub>("/hubs/production",o=>o.CloseOnAuthenticationExpiration=true));
    }
}
