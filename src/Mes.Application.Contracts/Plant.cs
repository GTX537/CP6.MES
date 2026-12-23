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
    Task<OeeReport> RecalculateAsync(OeeQuery input);
    Task ReceiveAsync(StockReceipt input);
    Task<List<StockPosition>> GetStockAsync();
    Task<Guid> PreviewAsync(BatchInput input);
    Task DecideAsync(Guid id,Decision input);
    Task<Guid> ProposeAsync(Resourcing input);
    Task<Guid> ReturnAsync(ReturnApplication input);
    Task InspectReturnAsync(Guid id,ReturnInspection input);
    Task<List<ProcessView>> GetProcessesAsync(string kind);
    Task ResourceAsync(Resourcing input);
    Task RateAsync(RateInput input);
    Task DeleteRateAsync(Guid id,string stamp);
    Task HaltAsync(StopInput input);
    Task SpecifyAsync(SpecInput input);
    Task<Guid> PublishAsync(QualityPlan input);
    Task RetireAsync(Guid id);
    Task<bool> InspectAsync(SampleInput input);
    Task ResolveAsync(Problem input);
}

public record BatchInput(Dispatch[] Orders);
public record Placement(Guid OrderId,int Step,string Machine,DateTime Start,DateTime End,DateTime? BeforeStart,DateTime? BeforeEnd);
public record Arrangement(BatchInput Input,Placement[] Rows);
public record Decision(bool Approve,string Reason);
public record ReturnApplication(string Number,Guid OrderId,int Quantity,string Reason);
public record ReturnInspection(int Passed,int Rejected,string Disposition,string Note);
public record ProcessView(Guid Id,Guid Subject,string Number,string State,string Actor,DateTime At,string? Reviewer,DateTime? Reviewed,object Input,object? Result);
public record QualityPlan(string Route,string Version,string Stamp,SpecInput[] Items);
public record StockReceipt(string Reference,string Code,string Lot,decimal Qty);
public record StockPosition(string Code,string Lot,decimal Received,decimal Reserved,decimal LineSide,decimal Consumed,decimal Available);
public record OeeQuery(DateOnly From,DateOnly Until,string? Machine=null);
public record DailyOee(DateOnly OeeDate,string MachineCd,string? MachineName,long PlannedRunMinutes,long ActualRunMinutes,
    long DowntimeMinutes,long GoodQty,long DefectQty,decimal Availability,decimal Performance,decimal Quality,decimal Oee);
public record OeeReport(DateTime CalculatedAt,DailyOee[] Rows);
