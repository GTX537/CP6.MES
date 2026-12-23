using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.Modularity;
using Volo.Abp.Uow;
using Volo.Abp.Autofac;
using Microsoft.EntityFrameworkCore;
using Mes.Infrastructure;

using var app=await AbpApplicationFactory.CreateAsync<MigrationModule>(o=>o.UseAutofac());
await app.InitializeAsync();
using (var scope = app.ServiceProvider.CreateScope())
{
    var db=scope.ServiceProvider.GetRequiredService<MesDbContext>();
    if (db.Database.GetDbConnection().Database != "mes_studio") throw new InvalidOperationException("Only mes_studio is allowed.");
    await db.Database.EnsureCreatedAsync();
    await scope.ServiceProvider.GetRequiredService<PlantDbContext>().BootstrapAsync();
    await scope.ServiceProvider.GetRequiredService<ProcessDbContext>().BootstrapAsync();
    using var uow=scope.ServiceProvider.GetRequiredService<Volo.Abp.Uow.IUnitOfWorkManager>().Begin(isTransactional:true);
    await scope.ServiceProvider.GetRequiredService<DirectoryService>().Init(Environment.GetEnvironmentVariable("MES_BOOTSTRAP"));
    await uow.CompleteAsync();
}
await app.ShutdownAsync();

[DependsOn(typeof(AbpAutofacModule),typeof(MesPersistenceModule),typeof(Volo.Abp.Identity.AspNetCore.AbpIdentityAspNetCoreModule))]
public class MigrationModule:AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.AddLogging();
        context.Services.AddScoped<DirectoryService>();
        Configure<Volo.Abp.Timing.AbpClockOptions>(o=>o.Kind=DateTimeKind.Utc);
        Configure<Volo.Abp.MultiTenancy.AbpMultiTenancyOptions>(o=>o.IsEnabled=true);
    }
}
