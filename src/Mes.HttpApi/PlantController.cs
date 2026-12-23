using Mes.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController,Authorize,Route("api/plant")]
public class PlantController(IPlantAppService plant):ControllerBase
{
    [HttpGet] public Task<object> Get()=>plant.SnapshotAsync();
    [HttpPost("schedule")] public Task Schedule(Dispatch input)=>plant.ScheduleAsync(input);
    [HttpPost("oee/recalculate")] public Task<OeeReport> Recalculate(OeeQuery input)=>plant.RecalculateAsync(input);
    [HttpPost("stock")] public Task Receive(StockReceipt input)=>plant.ReceiveAsync(input);
    [HttpGet("stock")] public Task<List<StockPosition>> Stock()=>plant.GetStockAsync();
    [HttpPost("arrangement-previews")] public Task<Guid> Preview(BatchInput input)=>plant.PreviewAsync(input);
    [HttpPost("processes/{id:guid}/decision")] public Task Decide(Guid id,Decision input)=>plant.DecideAsync(id,input);
    [HttpPost("resource-requests")] public Task<Guid> Propose(Resourcing input)=>plant.ProposeAsync(input);
    [HttpPost("returns")] public Task<Guid> ApplyReturn(ReturnApplication input)=>plant.ReturnAsync(input);
    [HttpPost("returns/{id:guid}/inspection")] public Task InspectReturn(Guid id,ReturnInspection input)=>plant.InspectReturnAsync(id,input);
    [HttpGet("processes/{kind}")] public Task<List<ProcessView>> History(string kind)=>plant.GetProcessesAsync(kind);
    [HttpPost("resources")] public Task Resource(Resourcing input)=>plant.ResourceAsync(input);
    [HttpPost("rates")] public Task Rate(RateInput input)=>plant.RateAsync(input);
    [HttpPost("rates/{id:guid}/remove")] public Task DeleteRate(Guid id,[FromQuery]string stamp)=>plant.DeleteRateAsync(id,stamp);
    [HttpPost("stops")] public Task Stop(StopInput input)=>plant.HaltAsync(input);
    [HttpPost("specs")] public Task Specify(SpecInput input)=>plant.SpecifyAsync(input);
    [HttpPost("quality-plans")] public Task<Guid> Publish(QualityPlan input)=>plant.PublishAsync(input);
    [HttpPost("specs/{id:guid}/retire")] public Task Retire(Guid id)=>plant.RetireAsync(id);
    [HttpPost("readings")] public Task<bool> Inspect(SampleInput input)=>plant.InspectAsync(input);
    [HttpPost("findings")] public Task Resolve(Problem input)=>plant.ResolveAsync(input);
}
