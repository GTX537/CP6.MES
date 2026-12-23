using Volo.Abp.Application.Services;
namespace Mes.Application;
public record Dispatch(Guid OrderId,DateTime Start,bool Automatic=false,string? Stamp=null);
public record Resourcing(Guid Id,string Stamp,string Name,string Parent,bool Active,decimal Hours,string Capability,string Source,string Model,string Vendor,DateOnly? Maintenance);
public record RateInput(string Center,decimal Labor,decimal Overhead,DateOnly From,DateOnly? Until,Guid? Id=null,string? Stamp=null);
public record StopInput(string Machine,DateTime Start,DateTime End,string Reason);
public record SpecInput(string Route,int Step,string Item,string Unit,decimal Min,decimal Max);
public record SampleInput(Guid OrderId,int Revision,Guid SpecId,decimal Value);
public record Problem(Guid OrderId,int Quantity,string Issue,string Category,string Owner,string Cause,string Resolution,DateOnly? Due,bool Close,Guid? Id=null,string? Stamp=null);
public interface IPlantAppService:IApplicationService
{
    Task<object> SnapshotAsync();
    Task ScheduleAsync(Dispatch input);
    Task ResourceAsync(Resourcing input);
    Task RateAsync(RateInput input);
    Task DeleteRateAsync(Guid id,string stamp);
    Task HaltAsync(StopInput input);
    Task SpecifyAsync(SpecInput input);
    Task RetireAsync(Guid id);
    Task<bool> InspectAsync(SampleInput input);
    Task ResolveAsync(Problem input);
}
