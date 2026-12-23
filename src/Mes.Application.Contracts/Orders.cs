using Mes.Domain;
using Volo.Abp.Application.Services;
namespace Mes.Application;

public record NewOrder(string Route,int Plan,OrderHeader? Header=null);
public record Asset(string Kind,string Code,string Name,string Parent,Operation[] Steps);
public record Toggle(Guid Id,bool Active);
public record Entry(int Revision,string Action,int Good,int Defect,string Actor,DateTime At,int Step,string Machine,string Note,string Material,string Lot,decimal Qty,int Scheduled,int Runtime);
public record OrderView(Guid Id,string Product,string Route,Operation[] Steps,int Step,int Plan,int Target,int Good,int Defect,int Scrap,string Phase,int Revision,Entry[] History);


public record MaterialPlan(string Code,decimal Qty);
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
