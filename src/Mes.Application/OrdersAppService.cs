using Mes.Domain;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Data;
using System.Text.Json;
using Volo.Abp;
using Volo.Abp.Application.Services;
using Volo.Abp.Domain.Repositories;

namespace Mes.Application;
[Authorize]
public class OrdersAppService(IRepository<WorkOrder,Guid> orders,IRepository<Journal,Guid> journals,IRepository<Master,Guid> masters,
    IRepository<Slot,Guid> slots,IRepository<Stop,Guid> stops,IRepository<Specification,Guid> specs,
    IRepository<Reading,Guid> readings,IRepository<Finding,Guid> findings) : ApplicationService,IOrdersAppService
{
    static void Require(bool ok,string message)
    {
        if(!ok)throw new UserFriendlyException(message,code:"Mes:Rule");
    }
    async Task<Master> Active(string kind,string code) =>
        await masters.FindAsync(x=>x.Kind==kind&&x.Code==code&&x.Active)??throw new UserFriendlyException("关联资料不存在或已停用："+code,code:"Mes:Rule");

    async Task CheckSteps(Operation[] steps)
    {
        foreach(var s in steps)
        {
            var machine=await Active("Machine",s.Machine);
            Require(machine.Parent==s.Center,"设备与工作中心不匹配。");
            await Active("Center",s.Center);
        }
    }
    public virtual async Task<object> GetMastersAsync()=>(await masters.GetListAsync()).OrderBy(x=>x.Code).Select(x=>new{x.Kind,x.Id,x.Name,x.Code,x.Parent,x.Active,steps=x.Steps()}).ToArray();

    [Authorize("Mes.Master")]
    public virtual async Task AddMasterAsync(Asset input)
    {
        var code=input.Code.Trim().ToUpperInvariant();
        Require(!await masters.AnyAsync(x=>x.Kind==input.Kind&&x.Code==code),"相同类型的编码已存在。");
        var item=new Master(CurrentTenant.Id!.Value,input.Kind,code,input.Name,input.Parent,input.Kind=="Route"?input.Steps:[]);
        if(input.Kind=="Machine")await Active("Center",input.Parent);
        if(input.Kind=="Route"){await Active("Product",input.Parent);await CheckSteps(input.Steps);}
        await masters.InsertAsync(item);
    }
    [Authorize("Mes.Master")]
    public virtual async Task SetActiveAsync(Toggle input)
    {
        var m=await masters.GetAsync(input.Id);
        m.SetActive(input.Active);await masters.UpdateAsync(m);
    }

    public virtual async Task<List<OrderView>> GetListAsync(int page=1,string? lot=null,Guid? id=null)
    {
        var query=await orders.GetQueryableAsync();
        if(id!=null)query=query.Where(x=>x.Id==id);
        if(!string.IsNullOrWhiteSpace(lot))
        {
            var keys=(await journals.GetQueryableAsync()).Where(x=>x.Lot==lot.Trim()).Select(x=>x.OrderId);
            query=query.Where(x=>keys.Contains(x.Id));
        }
        var list=await AsyncExecuter.ToListAsync(query.OrderByDescending(x=>x.CreationTime).ThenByDescending(x=>x.Id).Skip((Math.Clamp(page,1,100000)-1)*10).Take(10));
        var ids=list.Select(x=>x.Id).ToArray();
        var logs=(await journals.GetListAsync(x=>ids.Contains(x.OrderId))).ToLookup(x=>x.OrderId);
        return list.Select(o=>new OrderView(o.Id,o.Product,o.Route,o.Steps(),o.Step,o.Plan,o.Target,o.Good,o.Defect,o.Scrap,o.Phase.ToString(),o.Revision,
            logs[o.Id].OrderByDescending(x=>x.Revision).Select(x=>new Entry(x.Revision,x.Action,x.Good,x.Defect,x.Actor,x.At,x.Step,x.Machine,x.Note,x.Material,x.Lot,x.Qty,x.Scheduled,x.Runtime)).ToArray())).ToList();
    }

    [Authorize("Mes.Plan")]
    public virtual async Task<Guid> CreateAsync(NewOrder input)
    {
        var route=await Active("Route",input.Route);
        var product=await Active("Product",route.Parent);
        await CheckSteps(route.Steps());
        var order=new WorkOrder(CurrentTenant.Id!.Value,product.Code+" · "+product.Name,route,input.Plan,CurrentUser.UserName!);
        if(input.Header is {} header)
        {
            Require(header.Due!=default&&header.Priority is >=1 and <=3&&header.Materials.All(x=>x.Qty>0),"请核对交期、优先级与材料计划。");
            Require(header.Materials.Select(x=>x.Code).Distinct().Count()==header.Materials.Length,"材料不能重复。");
            foreach(var line in header.Materials)await Active("Material",line.Code);
            order.SetProperty("Header",JsonSerializer.Serialize(header));
        }
        await orders.InsertAsync(order);
        return order.Id;
    }

    public virtual async Task ExecuteAsync(Guid id,Change input)
    {
        await AuthorizationService.CheckAsync(input.Action switch {"Release" or "Cancel"=>"Mes.Plan","Approve" or "Reject" or "Flag"=>"Mes.Quality",_=>"Mes.Execute"});
        var order=await orders.GetAsync(id);
        if(input.Action=="Consume")await Active("Material",input.Material);
        if(input.Action is "Start" or "Resume")
        {
            var machine=order.Steps()[order.Step].Machine;
            await CheckSteps([order.Steps()[order.Step]]);
            var now=DateTime.UtcNow;
            Require(!await stops.AnyAsync(x=>x.Machine==machine&&x.Start<=now&&x.End>now),"设备停机期间禁止开工。");
        }
        if(input.Action=="Approve")
        {
            var rules=await specs.GetListAsync(s=>s.Active&&s.Route==order.Route&&s.Step==order.Step);
            var results=await readings.GetListAsync(x=>x.OrderId==id&&x.Revision==order.Revision&&x.Pass);
            Require(rules.All(s=>results.Any(x=>x.SpecId==s.Id)),"当前版本的有效检验项目必须全部合格，方可放行。");
        }
        if(input.Action=="Cancel")await slots.DeleteAsync(x=>x.OrderId==id);
        order.Execute(input,CurrentUser.UserName!);
        if(input.Action is "Report" or "Flag" && input.Defect>0)
            await findings.InsertAsync(new Finding(CurrentTenant.Id!.Value,order,input.Defect,input.Note,CurrentUser.UserName!));
        await orders.UpdateAsync(order);
    }

    public virtual async Task<object> GetBoardAsync()
    {
        var q=await orders.GetQueryableAsync();
        var counts=await AsyncExecuter.ToListAsync(q.GroupBy(x=>x.Phase).Select(g=>new{Phase=g.Key,Count=g.Count(),Good=g.Sum(x=>(long)x.Good),Scrap=g.Sum(x=>(long)x.Scrap)}));
        var facts=await AsyncExecuter.ToListAsync((await journals.GetQueryableAsync()).Where(x=>x.Action=="Approve").GroupBy(x=>x.Machine)
            .Select(g=>new{Machine=g.Key,Scheduled=g.Sum(x=>(long)x.Scheduled)*60,Runtime=g.Sum(x=>(long)x.Runtime)*60,Ideal=g.Sum(x=>(long)x.Total*x.Cycle),Qualified=g.Sum(x=>(long)x.FirstPass*x.Cycle)}));
        return new {states=counts.Select(x=>new{phase=x.Phase.ToString(),x.Count,x.Good,x.Scrap}),machines=facts.Select(x=>new{x.Machine,availability=(double)x.Runtime/x.Scheduled,performance=(double)x.Ideal/x.Runtime,quality=(double)x.Qualified/x.Ideal,oee=(double)x.Qualified/x.Scheduled})};
    }
}
