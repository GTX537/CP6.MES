using Mes.Domain;
using Volo.Abp.Modularity;
using Volo.Abp.Authorization.Permissions;
namespace Mes.Application;

[DependsOn(typeof(MesContractsModule),typeof(MesDomainModule), typeof(Volo.Abp.Application.AbpDddApplicationModule))]
public class MesApplicationModule : AbpModule {}
