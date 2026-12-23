using Volo.Abp.Modularity;
namespace Mes.Domain;
[DependsOn(typeof(MesSharedModule),typeof(Volo.Abp.Domain.AbpDddDomainModule))]
public class MesDomainModule : AbpModule {}
