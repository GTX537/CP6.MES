using Mes.Domain;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Data;
using static Mes.Domain.PlantEntity;
namespace Mes.Application;

public partial class PlantAppService
{
    async Task<ProcessRecord> Proposal(Resourcing input)
    {
        var m=await masters.GetAsync(input.Id);
        Rule(m.Kind is "Center" or "Machine" && input.Hours is >0 and <=24,"请核对资源类型和可用时间。");
        Rule(m.ConcurrencyStamp==input.Stamp,"资源已修改，请重新加载。");
        Rule(!string.IsNullOrWhiteSpace(input.Name),"名称不能为空。");
        return new(Tenant,"Resource",Guid.NewGuid().ToString("N"),input.Id,Actor,input);
    }
    [Authorize("Mes.Master")]
    public virtual async Task<Guid> ProposeAsync(Resourcing input)
    {
        var change=await Proposal(input);
        await records.InsertAsync(change);
        return change.Id;
    }

    [Authorize("Mes.Quality")]
    public virtual async Task<Guid> ReturnAsync(ReturnApplication input)
    {
        var order=await orders.GetAsync(input.OrderId);
        var number=input.Number.Trim().ToUpperInvariant();
        var prior=await records.FindAsync(x=>x.Kind=="Return"&&x.Number==number);
        if(prior!=null)
        {
            Rule(prior.Read<ReturnApplication>()==input,"退货单号已占用。");
            return prior.Id;
        }
        Rule(order.Phase==Phase.Completed&&input.Quantity>0&&!string.IsNullOrWhiteSpace(input.Reason),"退货需要完工单、正数数量和原因。");
        var used=(await records.GetListAsync(x=>x.Kind=="Return"&&x.Subject==order.Id))
            .Sum(x=>x.Read<ReturnApplication>().Quantity);
        Rule(input.Quantity<=order.Good-used,"累计退货超过完工良品。");
        order.SetProperty("ReturnVersion",Guid.NewGuid().ToString());
        await orders.UpdateAsync(order);
        var record=new ProcessRecord(Tenant,"Return",number,order.Id,Actor,input);
        await records.InsertAsync(record);
        return record.Id;
    }

    [Authorize("Mes.Quality")]
    public virtual async Task InspectReturnAsync(Guid id,ReturnInspection input)
    {
        var record=await records.GetAsync(id);
        Rule(record.Kind=="Return","退货单不可用。");
        var request=record.Read<ReturnApplication>();
        Rule(input.Passed>=0&&input.Rejected>=0&&(long)input.Passed+input.Rejected==request.Quantity,"合格与不合格数量必须核平。");
        Rule(!string.IsNullOrWhiteSpace(input.Note)&&(input.Rejected==0?input.Disposition=="合格":input.Disposition is "返修" or "报废" or "隔离"),"请填写检验结论和有效处置方式。");
        record.Decide(Actor,input);
        await records.UpdateAsync(record);
        if(input.Rejected>0)
        {
            var order=await orders.GetAsync(record.Subject);
            await findings.InsertAsync(new Finding(Tenant,order,input.Rejected,"退货 "+record.Number+" · "+input.Disposition,Actor));
        }
    }
    public virtual async Task<List<ProcessView>> GetProcessesAsync(string kind)
    {
        Rule(kind is "Schedule" or "Resource" or "Return" or "Sales" or "Intent" or "Quality","未知单据类型。");
        var data=await records.GetListAsync(x=>x.Kind==kind);
        return data.OrderByDescending(x=>x.CreationTime).Select(x=>new ProcessView(x.Id,x.Subject,x.Number,x.State,x.Actor,
            x.CreationTime,x.DecidedBy,x.DecidedAt,kind switch{
                "Quality"=>x.Read<QualityPlan>(),"Schedule"=>x.Read<Arrangement>(),"Resource"=>x.Read<Resourcing>(),
                "Intent"=>x.Read<ExecutionIntent>(),"Sales"=>x.Read<SalesIntake>(),_=>x.Read<ReturnApplication>()
            },x.State=="Pending"?null:kind switch{
                "Intent"=>System.Text.Json.JsonSerializer.Deserialize<IntentResult>(x.Result),
                "Return"=>System.Text.Json.JsonSerializer.Deserialize<ReturnInspection>(x.Result),
                "Sales"=>System.Text.Json.JsonSerializer.Deserialize<SalesAllocation[]>(x.Result),
                _=>System.Text.Json.JsonSerializer.Deserialize<Decision>(x.Result)
            })).ToList();
    }
}
