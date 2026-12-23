using Mes.Domain;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Services;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using System.Text.Json;
using static Mes.Domain.PlantEntity;

namespace Mes.Application;

[Authorize]
public partial class PlantAppService(IRepository<ProcessRecord,Guid> records,IRepository<WorkOrder,Guid> orders,IRepository<Journal,Guid> logs,
    IRepository<Master,Guid> masters,IRepository<Slot,Guid> slots,IRepository<Stop,Guid> stops,
    IRepository<Rate,Guid> rates,IRepository<Finding,Guid> findings,IRepository<Specification,Guid> specs,
    IRepository<Reading,Guid> readings):ApplicationService,IPlantAppService
{
    Guid Tenant=>CurrentTenant.Id!.Value;
    string Actor=>CurrentUser.UserName!;
    async Task<Master> Active(string kind,string code)=>await masters.FindAsync(x=>x.Kind==kind&&x.Code==code&&x.Active)
        ??throw new UserFriendlyException("关联资料不可用："+code,code:MesErrors.Rule);

    // Updating the concurrency stamp also serializes reservations for the same resource.
    async Task Touch(Master m)
    {
        m.SetProperty("ChangedByOperation",Guid.NewGuid().ToString());
        await masters.UpdateAsync(m,true);
    }

    [Authorize("Mes.Master")]
    public virtual async Task ResourceAsync(Resourcing input)
    {
        await AuthorizationService.CheckAsync("Mes.Admin");
        var request=await Proposal(input);
        await ApplyResource(input);
        request.Decide(Actor,new Decision(true,"管理员直接维护"));
        await records.InsertAsync(request);
    }

    async Task ApplyResource(Resourcing input)
    {
        var m=await masters.GetAsync(input.Id);
        Rule(m.Kind is "Center" or "Machine" && input.Hours is >0 and <=24,"工作时长须大于 0 且不超过 24 小时。");
        Rule(m.ConcurrencyStamp==input.Stamp,"资源已修改，请重新加载。");
        if(m.Kind=="Machine")
        {
            await Active("Center",input.Parent);
            if(input.Parent!=m.Parent)
                Rule(!(await masters.GetListAsync(x=>x.Kind=="Route"&&x.Active)).Any(r=>r.Steps().Any(s=>s.Machine==m.Code)),
                    "设备已绑定有效路线，不能直接切换工作中心。");
        }
        m.Edit(input.Name,m.Kind=="Center"?"":input.Parent);
        m.SetActive(input.Active);
        m.SetProperty("Resource",JsonSerializer.Serialize(input));
        await masters.UpdateAsync(m);
    }

    [Authorize("Mes.Master")]
    public virtual async Task RateAsync(RateInput input)
    {
        await Touch(await Active("Center",input.Center));
        var item=input.Id.HasValue?await rates.GetAsync(input.Id.Value):new Rate(Tenant,input.Center);
        if(input.Id.HasValue)item.Check(input.Stamp);
        Rule(item.Center==input.Center,"工作中心不得变更。");
        item.Set(input.Labor,input.Overhead,input.From,input.Until);
        Rule(!await rates.AnyAsync(x=>x.Id!=item.Id&&x.Center==input.Center&&
            (x.Until==null||x.Until>=input.From)&&(input.Until==null||x.From<=input.Until)),"费率有效期重叠。");
        if(input.Id.HasValue)await rates.UpdateAsync(item);else await rates.InsertAsync(item);
    }
    [Authorize("Mes.Master")]
    public virtual async Task DeleteRateAsync(Guid id,string stamp)
    {
        var item=await rates.GetAsync(id);
        item.Check(stamp);
        await rates.DeleteAsync(item);
    }
    [Authorize("Mes.Execute")]
    public virtual async Task HaltAsync(StopInput input)
    {
        await Touch(await Active("Machine",input.Machine));
        Rule(!await stops.AnyAsync(x=>x.Machine==input.Machine&&x.Start<input.End&&x.End>input.Start),"停机登记重叠。");
        await stops.InsertAsync(new Stop(Tenant,input.Machine,input.Start,input.End,input.Reason,Actor));
    }
    [Authorize("Mes.Quality")]
    public virtual async Task<Guid> PublishAsync(QualityPlan input)
    {
        var route=await Active("Route",input.Route);
        var version=input.Version.Trim();
        var number=route.Code+":"+version;
        Rule(version.Length is >0 and <=48,"请输入有效的检验方案版本。");
        Rule(!await records.AnyAsync(x=>x.Kind=="Quality"&&x.Number==number),"该版本已经发布。");
        Rule(route.ConcurrencyStamp==input.Stamp,"工艺或检验依据已变化，请重新加载。");
        var count=route.Steps().Length;
        Rule(input.Items.Length is >0 and <=200&&input.Items.All(x=>x.Route==input.Route&&x.Step>=0&&x.Step<count),
            "检验项必须归属当前路线的有效工序。");
        Rule(input.Items.Select(x=>(x.Step,x.Item.Trim())).Distinct().Count()==input.Items.Length,"同一工序不能重复指定检验项目。");
        var next=input.Items.Select(x=>new Specification(Tenant,x.Route,x.Step,x.Item.Trim(),x.Unit,x.Min,x.Max)).ToList();
        await Touch(route);
        foreach(var old in await specs.GetListAsync(x=>x.Route==input.Route&&x.Active))
        {
            old.Retire();
            await specs.UpdateAsync(old);
        }
        await specs.InsertManyAsync(next);
        var change=new ProcessRecord(Tenant,"Quality",number,route.Id,Actor,input);
        change.Decide(Actor,new Decision(true,"发布整套检验项目"));
        await records.InsertAsync(change);
        return change.Id;
    }

    [Authorize("Mes.Quality")]
    public virtual async Task SpecifyAsync(SpecInput input)
    {
        var route=await Active("Route",input.Route);
        Rule(input.Step>=0&&input.Step<route.Steps().Length,"无此工序。");
        await Touch(route);
        Rule(!await specs.AnyAsync(x=>x.Active&&x.Route==input.Route&&x.Step==input.Step&&x.Item==input.Item),"此工序已有同名规格。");
        await specs.InsertAsync(new Specification(Tenant,input.Route,input.Step,input.Item,input.Unit,input.Min,input.Max));
    }
    [Authorize("Mes.Quality")]
    public virtual async Task RetireAsync(Guid id)
    {
        var spec=await specs.GetAsync(id);
        await Touch(await Active("Route",spec.Route));
        spec.Retire();
        await specs.UpdateAsync(spec);
    }
    [Authorize("Mes.Quality")]
    public virtual async Task<bool> InspectAsync(SampleInput input)
    {
        var order=await orders.GetAsync(input.OrderId);
        Rule(order.Revision==input.Revision,"工单版本已变更。");
        var spec=await specs.GetAsync(input.SpecId);
        var result=new Reading(Tenant,order,spec,input.Value,Actor,order.Applies(spec));
        Rule(!await readings.AnyAsync(r=>r.OrderId==order.Id&&r.Revision==order.Revision&&r.SpecId==spec.Id),"该轮次已登记，请对不合格项返工后复检。");
        await readings.InsertAsync(result);
        return result.Pass;
    }
    [Authorize("Mes.Quality")]
    public virtual async Task ResolveAsync(Problem input)
    {
        var issue=input.Id.HasValue?await findings.GetAsync(input.Id.Value):
            new Finding(Tenant,await orders.GetAsync(input.OrderId),input.Quantity,input.Issue,Actor);
        if(input.Id.HasValue)issue.Check(input.Stamp);
        issue.Assign(input.Category,input.Owner,input.Cause,input.Resolution,input.Due,input.Close);
        if(input.Id.HasValue)await findings.UpdateAsync(issue);else await findings.InsertAsync(issue);
    }

    public virtual async Task<object> SnapshotAsync()
    {
        var rows=await orders.GetListAsync();
        var resources=await masters.GetListAsync();
        var history=await logs.GetListAsync();
        return new {
            orders=rows.OrderByDescending(o=>o.CreationTime).Select(o=>new{
                o.Id,o.CreationTime,o.Product,o.Route,o.Step,o.Plan,o.Target,o.Good,o.Defect,o.FirstPass,o.Scrap,o.Revision,
                phase=o.Phase.ToString(),steps=o.Steps(),stamp=o.ConcurrencyStamp,
                header=o.Header(),release=o.Released(),
                settlement=JsonSerializer.Deserialize<MaterialSettlement>(o.GetProperty<string>("Settlement")??"null"),
                costs=JsonSerializer.Deserialize<OperationCost[]>(o.GetProperty<string>("Costs")??"[]")
            }),
            masters=resources.Select(m=>new{m.Id,m.Name,m.Kind,m.Code,m.Parent,m.Active,stamp=m.ConcurrencyStamp,steps=m.Steps(),
                resource=JsonSerializer.Deserialize<Resourcing>(m.GetProperty<string>("Resource")??"null")}),
            logs=history.OrderByDescending(x=>x.At).Select(x=>new{x.Id,x.OrderId,x.Action,x.Actor,x.At,x.Revision,x.Step,x.Cycle,x.Machine,x.Total,x.FirstPass,x.Good,x.Defect,x.Note,x.Lot,x.Material,x.Qty,x.Scheduled,x.Runtime}),
            slots=(await slots.GetListAsync()).OrderBy(x=>x.Start).Select(x=>new{x.Id,x.OrderId,x.Step,x.Machine,x.Start,x.End,x.Planner}),
            stops=(await stops.GetListAsync()).Select(x=>new{x.Id,x.Machine,x.Start,x.End,x.Reason,x.Operator}),
            rates=(await rates.GetListAsync()).Select(x=>new{x.Id,x.Center,x.Labor,x.Overhead,x.From,x.Until,stamp=x.ConcurrencyStamp}),
            findings=(await findings.GetListAsync()).OrderByDescending(x=>x.CreationTime).Select(x=>new{x.Id,x.OrderId,x.Step,x.Quantity,x.Issue,x.Category,x.Owner,x.Reporter,x.Cause,x.Resolution,x.Due,x.Closed,x.CreationTime,stamp=x.ConcurrencyStamp}),
            specs=(await specs.GetListAsync()).Select(x=>new{x.Id,x.Route,x.Step,x.Item,x.Unit,x.Min,x.Max,x.Active}),
            readings=(await readings.GetListAsync()).Select(x=>new{x.Id,x.OrderId,x.SpecId,x.Step,x.Revision,x.Value,x.Pass,x.Inspector,x.CreationTime})
        };
    }
}
