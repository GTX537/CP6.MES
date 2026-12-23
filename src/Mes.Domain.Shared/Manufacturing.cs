using Volo.Abp.Modularity;
namespace Mes.Domain;
[DependsOn(typeof(Volo.Abp.Domain.AbpDddDomainSharedModule))]
public class MesSharedModule: AbpModule {}
public static class MesErrors
{
    public const string Conflict="Mes:Conflict";
    public const string Rule="Mes:Rule";
}
public enum Phase { Draft, Released, Running, Paused, Inspection, Rework, Completed, Cancelled }
public record Change(string Action,int Revision,int Good=0,int Defect=0,string Note="",string Material="",string Lot="",decimal Qty=0,int Scheduled=0,int Runtime=0,Guid? CommandId=null,bool Cumulative=false);
public record Operation(string Name,string Center,string Machine,int Cycle);
