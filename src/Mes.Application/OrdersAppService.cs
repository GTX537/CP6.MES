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
    IRepository<Rate,Guid> rates,IRepository<ProcessRecord,Guid> records,IRepository<Slot,Guid> slots,IRepository<Stop,Guid> stops,IRepository<Specification,Guid> specs,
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
            Require(header.Due!=default&&header.Priority is >=1 and <=3&&header.Materials.All(x=>x.Qty is >0 and <=1000000 && decimal.Round(x.Qty,3)==x.Qty),"请核对交期、优先级与材料计划。");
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
        ProcessRecord? receipt=null;
        if(input.CommandId is Guid key)
        {
            Require(key!=Guid.Empty,"无效的指令编号。");
            var number=key.ToString("N");
            var prior=await records.FindAsync(x=>x.Kind=="Action"&&x.Number==number);
            if(prior!=null)
            {
                Require(prior.Subject==id&&prior.Actor==CurrentUser.UserName&&prior.Request==JsonSerializer.Serialize(input),"同一流水号不可变更操作内容。");
                return;
            }
            receipt=new ProcessRecord(CurrentTenant.Id!.Value,"Action",number,id,CurrentUser.UserName!,input);
        }
        if(order.Revision!=input.Revision)throw new UserFriendlyException("版本已更新，请刷新核对。",code:MesErrors.Conflict);
        if(input.Action=="Release")
        {
            var check=ReleaseRules.Evaluate(order,await masters.GetListAsync(),await specs.GetListAsync());
            Require(check.Blockers.Length==0,string.Join("；",check.Blockers));
            order.SetProperty("Release",JsonSerializer.Serialize(check));
        }
        if(input.Action is "Consume" or "Return" or "Reserve" or "Stage" or "Unreserve" or "Unstage")
        {
            if(input.Action=="Consume")await Active("Material",input.Material);
            var plan=order.Released()?.Materials??order.Header()?.Materials??[];
            var history=await journals.GetListAsync(j=>j.OrderId==id&&j.Material==input.Material);
            decimal Net(IEnumerable<Journal> lines)=>lines.Sum(j=>j.Action=="Return"?-j.Qty:j.Qty);
            var managed=plan.FirstOrDefault(x=>x.Code==input.Material&&x.Tracked);
            if(managed!=null)
            {
                Require(order.GetProperty<string>("Settlement")==null,"物料已结清。");
                var m=await masters.GetAsync(x=>x.Kind=="Material"&&x.Code==input.Material);
                Require(m.Active||input.Action is "Unreserve" or "Unstage" or "Return","物料已停用。");
                m.SetProperty("StockLock",Guid.NewGuid().ToString());
                await masters.UpdateAsync(m,true);
                var lot=input.Lot.Trim();
                var total=LotPosition.From(history);
                var position=LotPosition.From(history.Where(x=>x.Lot==lot));
                decimal available=0;
                if(input.Action=="Reserve")
                {
                    var receipts=await records.GetListAsync(x=>x.Kind=="Receipt"&&x.Subject==m.Id);
                    var received=receipts.Select(x=>x.Read<StockReceipt>()).Where(x=>x.Lot==lot).Sum(x=>x.Qty);
                    var ids=(await orders.GetListAsync()).Where(x=>x.Tracked().Any(y=>y.Code==m.Code)).Select(x=>x.Id).ToArray();
                    var all=LotPosition.From(await journals.GetListAsync(x=>ids.Contains(x.OrderId)&&x.Material==m.Code&&x.Lot==lot));
                    available=received-all.Reserved-all.Consumed;
                }
                position.Validate(input,available,managed.Qty-total.Reserved-total.Consumed);
            }
            else if(input.Action is not ("Consume" or "Return"))Require(false,"只有启用库存管理的材料可以操作预留。");
            else if(input.Action=="Return")
                Require(Net(history.Where(j=>j.Lot==input.Lot?.Trim()))>=input.Qty,"退料超过该批次净领用数量。");
            else if(plan.Length>0)
                Require(plan.Any(x=>x.Code==input.Material&&x.Qty>=Net(history)+input.Qty),"材料未列入计划或领用超过剩余责任量。");
        }
        if(input.Action is "Start" or "Resume")
        {
            var machine=order.Steps()[order.Step].Machine;
            await CheckSteps([order.Steps()[order.Step]]);
            var now=DateTime.UtcNow;
            Require(!await stops.AnyAsync(x=>x.Machine==machine&&x.Start<=now&&x.End>now),"设备停机期间禁止开工。");
        }
        if(input.Action=="Approve")
        {
            var rules=(await specs.GetListAsync(s=>s.Route==order.Route&&s.Step==order.Step)).Where(order.Applies);
            var results=await readings.GetListAsync(x=>x.OrderId==id&&x.Revision==order.Revision&&x.Pass);
            Require(rules.All(s=>results.Any(x=>x.SpecId==s.Id)),"当前版本的有效检验项目必须全部合格，方可放行。");
        }
        if(input.Action=="Cancel")await slots.DeleteAsync(x=>x.OrderId==id);
        var priorDefect=order.Defect;
        var step=order.Step;
        order.Execute(input,CurrentUser.UserName!);
        if(input.Action=="Approve")
        {
            var center=order.Steps()[step].Center;
            var date=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(8));
            var rate=await rates.FindAsync(x=>x.Center==center&&x.From<=date&&(x.Until==null||x.Until>=date));
            var costs=JsonSerializer.Deserialize<List<OperationCost>>(order.GetProperty<string>("Costs")??"[]")!;
            decimal? amount=rate==null?null:Math.Round((rate.Labor+rate.Overhead)*input.Runtime/60m,2,MidpointRounding.AwayFromZero);
            costs.Add(new(step,center,date,input.Runtime,rate?.Id,rate?.Labor,rate?.Overhead,amount));
            order.SetProperty("Costs",JsonSerializer.Serialize(costs));
        }
        if(input.Action is "Report" or "Flag" && order.Defect>priorDefect)
            await findings.InsertAsync(new Finding(CurrentTenant.Id!.Value,order,order.Defect-priorDefect,input.Note,CurrentUser.UserName!));
        if(receipt!=null)
        {
            receipt.Decide(CurrentUser.UserName!,new{order.Revision,order.Phase});
            await records.InsertAsync(receipt);
        }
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
