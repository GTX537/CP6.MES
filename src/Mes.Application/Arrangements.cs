using Mes.Domain;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Data;
using static Mes.Domain.PlantEntity;
namespace Mes.Application;

public partial class PlantAppService
{
    // Queue order is explicit. A later job may fill an earlier gap on a different resource.
    async Task<Placement[]> Arrange(BatchInput batch,bool apply)
    {
        var ids=batch.Orders.Select(x=>x.OrderId).ToArray();
        Rule(ids.Length is >0 and <=100&&ids.Distinct().Count()==ids.Length,"选择 1 到 100 张不重复的工单。");
        var jobs=(await orders.GetListAsync(x=>ids.Contains(x.Id))).ToDictionary(x=>x.Id);
        Rule(jobs.Count==ids.Length,"工单不存在或不可见。");
        var equipment=jobs.Values.SelectMany(o=>o.Steps().Skip(o.Step)).Select(s=>s.Machine).Distinct().Order();
        foreach(var code in equipment)
        {
            var machine=await Active("Machine",code);
            if(apply)await Touch(machine);
        }
        var prior=await slots.GetListAsync();
        var occupied=prior.Where(s=>!jobs.TryGetValue(s.OrderId,out var job)||s.Step<job.Step)
            .Select(s=>(s.Machine,s.Start,s.End)).ToList();
        occupied.AddRange((await stops.GetListAsync()).Select(x=>(x.Machine,x.Start,x.End)));
        var result=new List<Placement>();
        foreach(var input in batch.Orders)
        {
            var order=jobs[input.OrderId];
            Rule(order.Phase is Phase.Draft or Phase.Released,"只能安排草稿或待开工工单。");
            Rule(order.ConcurrencyStamp==input.Stamp,"工单已变更，请重新预览。");
            var cursor=input.Start;
            Rule(cursor.Kind==DateTimeKind.Utc&&cursor.Year is >=2000 and <=2100,"请填写有效排程时间。");
            var steps=order.Steps();
            var previous=prior.SingleOrDefault(s=>s.OrderId==order.Id&&s.Step==order.Step-1);
            if(previous!=null&&cursor<previous.End)cursor=previous.End;
            for(int i=order.Step;i<steps.Length;i++)
            {
                var step=steps[i];
                await Active("Center",step.Center);
                Rule((await Active("Machine",step.Machine)).Parent==step.Center,"设备已经更换工作中心。");
                var duration=TimeSpan.FromSeconds((long)order.Target*step.Cycle);
                cursor=Scheduling.FirstFit(cursor,duration,occupied.Where(x=>x.Machine==step.Machine).Select(x=>(x.Start,x.End)),input.Automatic);
                var old=prior.SingleOrDefault(s=>s.OrderId==order.Id&&s.Step==i);
                var end=cursor+duration;
                result.Add(new(order.Id,i,step.Machine,cursor,end,old?.Start,old?.End));
                occupied.Add((step.Machine,cursor,end));
                if(apply)
                {
                    var slot=old??new Slot(Tenant,order.Id,i,step.Machine);
                    slot.Move(cursor,end,Actor);
                    if(old==null)await slots.InsertAsync(slot);else await slots.UpdateAsync(slot);
                }
                cursor=end;
            }
            if(apply)
            {
                order.SetProperty("ScheduleVersion",Guid.NewGuid().ToString());
                await orders.UpdateAsync(order);
            }
        }
        return result.ToArray();
    }

    async Task<ProcessRecord> Plan(BatchInput input,bool immediate)
    {
        var plan=new Arrangement(input,await Arrange(input,immediate));
        var record=new ProcessRecord(Tenant,"Schedule",Guid.NewGuid().ToString("N"),input.Orders[0].OrderId,Actor,plan);
        if(immediate)record.Decide(Actor,new Decision(true,"单工单排程"));
        await records.InsertAsync(record);
        return record;
    }
    [Authorize("Mes.Plan")]
    public virtual async Task ScheduleAsync(Dispatch input)=>await Plan(new([input]),true);
    [Authorize("Mes.Plan")]
    public virtual async Task<Guid> PreviewAsync(BatchInput input)=>(await Plan(input,false)).Id;

    public virtual async Task DecideAsync(Guid id,Decision input)
    {
        var item=await records.GetAsync(id);
        Rule(item.Kind is "Schedule" or "Resource","不支持该类型。");
        await AuthorizationService.CheckAsync(item.Kind=="Schedule"?"Mes.Plan":"Mes.Admin");
        Rule(item.State=="Pending"&&!string.IsNullOrWhiteSpace(input.Reason),"请填写处理理由并确认单据待处理。");
        if(input.Approve&&item.Kind=="Schedule")
        {
            var preview=item.Read<Arrangement>();
            var rows=await Arrange(preview.Input,true);
            Rule(preview.Rows.SequenceEqual(rows),"排程条件已变化，请重新生成预览。");
        }
        if(input.Approve&&item.Kind=="Resource")
        {
            await AuthorizationService.CheckAsync("Mes.Master");
            await ApplyResource(item.Read<Resourcing>());
        }
        item.Decide(Actor,input,input.Approve);
        await records.UpdateAsync(item);
    }
}
