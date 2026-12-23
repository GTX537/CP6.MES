using Mes.Domain;
using Volo.Abp.Modularity;
using Volo.Abp.Authorization.Permissions;
namespace Mes.Application;
[DependsOn(typeof(MesSharedModule),typeof(Volo.Abp.Application.AbpDddApplicationContractsModule))]
public class MesContractsModule: AbpModule {}

public class MesPermissionDefinitionProvider : PermissionDefinitionProvider
{
    public override void Define(IPermissionDefinitionContext context)
    {
        var group=context.AddGroup("Mes");
        group.AddPermission("Mes.Plan");
        group.AddPermission("Mes.Execute");
        group.AddPermission("Mes.Quality");
        group.AddPermission("Mes.Master");
        group.AddPermission("Mes.Admin");
    }
}
