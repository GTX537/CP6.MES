using Mes.Domain;
using Volo.Abp.Application.Services;
namespace Mes.Application;

public record NewOrder(string Route,int Plan,OrderHeader? Header=null);
public record Asset(string Kind,string Code,string Name,string Parent,Operation[] Steps);
public record Toggle(Guid Id,bool Active);
public record Entry(int Revision,string Action,int Good,int Defect,string Actor,DateTime At,int Step,string Machine,string Note,string Material,string Lot,decimal Qty,int Scheduled,int Runtime);
public record OrderView(Guid Id,string Product,string Route,Operation[] Steps,int Step,int Plan,int Target,int Good,int Defect,int Scrap,string Phase,int Revision,Entry[] History);


public record MaterialPlan(string Code,decimal Qty,bool Tracked=false);
public record OrderHeader(string Customer,string SalesNo,string Lot,DateOnly Due,int Priority,MaterialPlan[] Materials);
public interface IOrdersAppService:IApplicationService
{
    Task<object> GetMastersAsync();
    Task AddMasterAsync(Asset input);
    Task SetActiveAsync(Toggle input);
    Task<List<OrderView>> GetListAsync(int page=1,string? lot=null,Guid? id=null);
    Task<Guid> CreateAsync(NewOrder input);
    Task ExecuteAsync(Guid id,Change input);
    Task<object> GetBoardAsync();
}

public record ReleaseResource(string Kind,string Code,string Name,string Version,Resourcing? Parameters);
public record ReleaseCheck(string Route,string Product,Operation[] Operations,ReleaseResource[] Resources,
    Guid[] Specifications,MaterialPlan[] Materials,string[] Blockers);
public record SalesLine(string Line,NewOrder Order);
public record SalesIntake(string SalesNo,SalesLine[] Lines);
public record SalesAllocation(string Line,Guid OrderId);
public interface IIntakeAppService:IApplicationService
{
    Task<ReleaseCheck> CheckReleaseAsync(Guid id);
    Task ReassignAsync(Guid id,Reassignment input);
    Task SettleAsync(Guid id,MaterialClosure input);
    Task<SalesAllocation[]> ExpandAsync(SalesIntake input);
    Task<Guid> RegisterAsync(ExecutionIntent input);
    Task<IntentResult> AdoptAsync(Guid id,Decision decision);
}

public record ExecutionIntent(string Key,string Purpose,string Baseline,string Route,string Version,int From,int Until,OrderHeader Header);
public record IntentResult(Guid? OrderId,string Reason);

public record Reassignment(string Stamp,int Step,string Machine,string Reason);
public record MaterialClosure(string Stamp,string Reason);
public record MaterialBalance(string Code,decimal Planned,decimal Issued,decimal Returned,decimal Residual);
public record MaterialSettlement(string Actor,DateTime At,string Reason,MaterialBalance[] Lines);
public record OperationCost(int Step,string Center,DateOnly Date,int Minutes,Guid? RateId,decimal? Labor,decimal? Overhead,decimal? Amount);
