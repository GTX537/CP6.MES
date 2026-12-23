using Volo.Abp.Identity.EntityFrameworkCore;
using Volo.Abp.TenantManagement.EntityFrameworkCore;
using Mes.Domain;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.Modularity;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.PostgreSql;
namespace Mes.Infrastructure;

[DependsOn(typeof(MesDomainModule),typeof(AbpIdentityEntityFrameworkCoreModule),typeof(AbpTenantManagementEntityFrameworkCoreModule), typeof(AbpEntityFrameworkCorePostgreSqlModule))]
public class MesPersistenceModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.AddAbpDbContext<MesDbContext>(o=>o.AddDefaultRepositories(includeAllEntities:true));
        context.Services.AddAbpDbContext<PlantDbContext>(o=>o.AddDefaultRepositories(includeAllEntities:true));
        context.Services.AddAbpDbContext<ProcessDbContext>(o=>o.AddDefaultRepositories(includeAllEntities:true));
        Configure<AbpDbContextOptions>(o=>o.UseNpgsql());
    }
}
