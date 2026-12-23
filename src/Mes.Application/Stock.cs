using Mes.Domain;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using static Mes.Domain.PlantEntity;
namespace Mes.Application;

public partial class PlantAppService
{
    [Authorize("Mes.Master")]
    public virtual async Task ReceiveAsync(StockReceipt input)
    {
        var m=await Active("Material",input.Code);
        var reference=input.Reference.Trim();
        Rule(input.Qty is >0 and <=1000000 && decimal.Round(input.Qty,3)==input.Qty
             && input.Lot.Trim().Length is >0 and <=64 && input.Lot==input.Lot.Trim(),"请核对批次与收货数量。");
        var old=await records.FindAsync(x=>x.Kind=="Receipt"&&x.Number==reference);
        if(old!=null)
        {
            Rule(old.Read<StockReceipt>()==input,"入库流水号已使用。");
            return;
        }
        await Touch(m);
        var receipt=new ProcessRecord(Tenant,"Receipt",reference,m.Id,Actor,input);
        receipt.Decide(Actor,new Decision(true,"本地收货"));
        await records.InsertAsync(receipt);
    }
    public virtual async Task<List<StockPosition>> GetStockAsync()
    {
        var receipts=(await records.GetListAsync(x=>x.Kind=="Receipt")).Select(x=>x.Read<StockReceipt>());
        var tracked=(await orders.GetListAsync()).SelectMany(o=>o.Tracked().Select(x=>(o.Id,x.Code))).ToHashSet();
        var lines=(await logs.GetListAsync(x=>x.Qty>0)).Where(x=>tracked.Contains((x.OrderId,x.Material))).ToLookup(x=>(x.Material,x.Lot));
        return receipts.GroupBy(r=>(r.Code,r.Lot)).Select(g=>{
            var balance=LotPosition.From(lines[g.Key]);
            var total=g.Sum(x=>x.Qty);
            return new StockPosition(g.Key.Code,g.Key.Lot,total,balance.Reserved,balance.LineSide,balance.Consumed,total-balance.Reserved-balance.Consumed);
        }).ToList();
    }
}

internal static class ManagedMaterial
{
    public static IEnumerable<MaterialPlan> Tracked(this WorkOrder order)=>
        (order.Released()?.Materials??order.Header()?.Materials??[]).Where(x=>x.Tracked);
}
