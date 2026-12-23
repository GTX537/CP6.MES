using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mes.Domain;
using Mes.Application;
using Volo.Abp.Modularity;

[DependsOn(typeof(MesContractsModule),typeof(Volo.Abp.AspNetCore.Mvc.AbpAspNetCoreMvcModule))]
public class MesHttpApiModule:AbpModule {}

[ApiController,Authorize,Route("api/orders")]
public class OrdersController(IOrdersAppService service): ControllerBase
{
    [HttpGet("masters")] public Task<object> Masters()=>service.GetMastersAsync();
    [HttpPost("masters")] public Task Add(Asset input)=>service.AddMasterAsync(input);
    [HttpPost("active")] public Task Toggle(Toggle input)=>service.SetActiveAsync(input);
    [HttpGet] public Task<List<OrderView>> List(int page=1,string? lot=null,Guid? id=null)=>service.GetListAsync(page,lot,id);
    [HttpPost] public Task<Guid> Create(NewOrder input)=>service.CreateAsync(input);
    [HttpPost("{id:guid}/actions")] public Task Execute(Guid id,Change input)=>service.ExecuteAsync(id,input);
    [HttpGet("board")] public Task<object> Board()=>service.GetBoardAsync();
}

[ApiController,Authorize,Route("api/intake")]
public class IntakeController(IIntakeAppService service):ControllerBase
{
    [HttpPost("expand-from-order")] public Task<SalesAllocation[]> Expand(SalesIntake input)=>service.ExpandAsync(input);
    [HttpPost("execution-intents")] public Task<Guid> Register(ExecutionIntent input)=>service.RegisterAsync(input);
    [HttpPost("execution-intents/{id:guid}")] public Task<IntentResult> Adopt(Guid id,Decision input)=>service.AdoptAsync(id,input);
    [HttpGet("{id:guid}/release")] public Task<ReleaseCheck> Check(Guid id)=>service.CheckReleaseAsync(id);
    [HttpPost("{id:guid}/rebind")] public Task Reassign(Guid id,Reassignment input)=>service.ReassignAsync(id,input);
    [HttpPost("{id:guid}/material-closure")] public Task Settle(Guid id,MaterialClosure input)=>service.SettleAsync(id,input);
}
