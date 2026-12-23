using Mes.Domain;
using Volo.Abp.Data;
using Microsoft.AspNetCore.Authorization;
using System.Text.Json;
using Volo.Abp.Application.Services;
using Volo.Abp.Domain.Repositories;
using static Mes.Domain.PlantEntity;
namespace Mes.Application;

[Authorize("Mes.Plan")]
public class IntakeAppService(IOrdersAppService service,IRepository<WorkOrder,Guid> orders,
    IRepository<Journal,Guid> journals,IRepository<Slot,Guid> slots,IRepository<ProcessRecord,Guid> records,IRepository<Master,Guid> masters,IRepository<Specification,Guid> specs)
    :ApplicationService,IIntakeAppService
{
    public virtual async Task<ReleaseCheck> CheckReleaseAsync(Guid id)
    {
        var order=await orders.GetAsync(id);
        return order.Released()??ReleaseRules.Evaluate(order,await masters.GetListAsync(),await specs.GetListAsync());
    }

    public virtual async Task<SalesAllocation[]> ExpandAsync(SalesIntake input)
    {
        var no=input.SalesNo.Trim().ToUpperInvariant();
        Rule(no.Length is >0 and <=64 && input.Lines.Length is >0 and <=100,"请输入销售单号和 1 至 100 个订单行。");
        Rule(input.Lines.All(l=>!string.IsNullOrWhiteSpace(l.Line)&&l.Order.Header!=null)
            &&input.Lines.Select(l=>l.Line.Trim()).Distinct().Count()==input.Lines.Length,"订单行号重复或缺少订单信息。");
        var prior=await records.FindAsync(x=>x.Kind=="Sales"&&x.Number==no);
        if(prior!=null)
        {
            Rule(prior.Request==JsonSerializer.Serialize(input),"销售订单已展开，不能以相同单号变更内容。");
            return JsonSerializer.Deserialize<SalesAllocation[]>(prior.Result)!;
        }
        var record=new ProcessRecord(CurrentTenant.Id!.Value,"Sales",no,Guid.Empty,CurrentUser.UserName!,input);
        var result=new List<SalesAllocation>();
        foreach(var line in input.Lines)
        {
            var header=line.Order.Header! with{SalesNo=no};
            var id=await service.CreateAsync(line.Order with{Header=header});
            result.Add(new(line.Line,id));
        }
        record.Decide(CurrentUser.UserName!,result);
        await records.InsertAsync(record);
        return result.ToArray();
    }

    async Task ValidateSource(ExecutionIntent input)
    {
        var row=await masters.FindAsync(m=>m.Kind=="Route"&&m.Code==input.Route&&m.Active);
        Rule(row!=null&&row.ConcurrencyStamp==input.Version,"路线版本已变化，请重新冻结基线。");
    }

    public virtual async Task<Guid> RegisterAsync(ExecutionIntent input)
    {
        var key=input.Key.Trim();
        var existing=await records.FindAsync(x=>x.Kind=="Intent"&&x.Number==key);
        if(existing!=null)
        {
            Rule(existing.Request==JsonSerializer.Serialize(input),"原执行键已绑定不同请求。");
            return existing.Id;
        }
        Rule(input.Purpose is "ENGINEERING" or "TRIAL" && !string.IsNullOrWhiteSpace(input.Baseline),"请输入工程或试制基线。");
        Rule(input.From>=0&&input.Until>input.From&&input.Until-input.From<=1000000,"执行区间无效。");
        await ValidateSource(input);
        var item=new ProcessRecord(CurrentTenant.Id!.Value,"Intent",key,Guid.NewGuid(),CurrentUser.UserName!,input);
        await records.InsertAsync(item);
        return item.Id;
    }

    public virtual async Task<IntentResult> AdoptAsync(Guid id,Decision decision)
    {
        var record=await records.GetAsync(id);
        Rule(record.Kind=="Intent"&&!string.IsNullOrWhiteSpace(decision.Reason),"请核对意图并填写处理理由。");
        if(record.State!="Pending")
        {
            Rule((record.State=="Accepted")==decision.Approve,"已处理的意图不能重新打开。");
            return JsonSerializer.Deserialize<IntentResult>(record.Result)!;
        }
        Guid? orderId=null;
        if(decision.Approve)
        {
            var input=record.Read<ExecutionIntent>();
            await ValidateSource(input);
            orderId=await service.CreateAsync(new(input.Route,input.Until-input.From,input.Header));
        }
        var result=new IntentResult(orderId,decision.Reason);
        record.Decide(CurrentUser.UserName!,result,decision.Approve);
        await records.UpdateAsync(record);
        return result;
    }

    public virtual async Task ReassignAsync(Guid id,Reassignment input)
    {
        var order=await orders.GetAsync(id);
        Rule(order.ConcurrencyStamp==input.Stamp,"工单已更新。");
        var steps=order.Steps();
        Rule(input.Step>=0&&input.Step<steps.Length,"工序不存在。");
        var old=await masters.GetAsync(x=>x.Kind=="Machine"&&x.Code==steps[input.Step].Machine);
        var next=await masters.FindAsync(x=>x.Kind=="Machine"&&x.Code==input.Machine);
        Rule(next!=null,"设备不存在。");
        string? Capability(Master m)=>JsonSerializer.Deserialize<Resourcing>(m.GetProperty<string>("Resource")??"null")?.Capability;
        var expected=Capability(old);
        if(!string.IsNullOrWhiteSpace(expected))Rule(Capability(next!)==expected,"设备加工能力不匹配。");
        order.Reassign(input.Step,next!,input.Reason,CurrentUser.UserName!);
        await slots.DeleteAsync(x=>x.OrderId==id);
        await orders.UpdateAsync(order);
    }

    public virtual async Task SettleAsync(Guid id,MaterialClosure input)
    {
        var order=await orders.GetAsync(id);
        Rule(order.ConcurrencyStamp==input.Stamp&&order.Phase==Phase.Completed,"仅可结清最新版本的完工单。");
        Rule(order.GetProperty<string>("Settlement")==null,"此单已结清。");
        Rule(!string.IsNullOrWhiteSpace(input.Reason)&&input.Reason.Length<=200,"请填写结清依据和差异原因。");
        var plan=order.Released()?.Materials??order.Header()?.Materials??[];
        var history=await journals.GetListAsync(x=>x.OrderId==id&&x.Qty>0);
        foreach(var item in order.Tracked())
            Rule(LotPosition.From(history.Where(x=>x.Material==item.Code)).Reserved==0,"请先退回线边余量并解除剩余预留。");
        var moves=history.Where(x=>x.Action is "Consume" or "Return").ToList();
        var lines=plan.Select(x=>x.Code).Union(moves.Select(x=>x.Material)).Select(code=>{
            var qty=plan.FirstOrDefault(x=>x.Code==code)?.Qty??0;
            var issued=moves.Where(x=>x.Material==code&&x.Action=="Consume").Sum(x=>x.Qty);
            var returned=moves.Where(x=>x.Material==code&&x.Action=="Return").Sum(x=>x.Qty);
            return new MaterialBalance(code,qty,issued,returned,qty-issued+returned);
        }).ToArray();
        Rule(lines.Length>0,"没有可结清的物料。");
        order.SetProperty("Settlement",JsonSerializer.Serialize(new MaterialSettlement(CurrentUser.UserName!,DateTime.UtcNow,input.Reason,lines)));
        await orders.UpdateAsync(order);
    }
}
