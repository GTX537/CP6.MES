using Mes.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController,Authorize,Route("api/plant")]
public class PlantController(IPlantAppService plant):ControllerBase
{
    [HttpGet] public Task<object> Get()=>plant.SnapshotAsync();
    [HttpPost("schedule")] public Task Schedule(Dispatch input)=>plant.ScheduleAsync(input);
    [HttpPost("resources")] public Task Resource(Resourcing input)=>plant.ResourceAsync(input);
    [HttpPost("rates")] public Task Rate(RateInput input)=>plant.RateAsync(input);
    [HttpPost("rates/{id:guid}/remove")] public Task DeleteRate(Guid id,[FromQuery]string stamp)=>plant.DeleteRateAsync(id,stamp);
    [HttpPost("stops")] public Task Stop(StopInput input)=>plant.HaltAsync(input);
    [HttpPost("specs")] public Task Specify(SpecInput input)=>plant.SpecifyAsync(input);
    [HttpPost("specs/{id:guid}/retire")] public Task Retire(Guid id)=>plant.RetireAsync(id);
    [HttpPost("readings")] public Task<bool> Inspect(SampleInput input)=>plant.InspectAsync(input);
    [HttpPost("findings")] public Task Resolve(Problem input)=>plant.ResolveAsync(input);
}
