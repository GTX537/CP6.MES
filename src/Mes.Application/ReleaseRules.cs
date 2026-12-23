using Mes.Domain;
using System.Text.Json;
using Volo.Abp.Data;
namespace Mes.Application;

internal static class ReleaseRules
{
    public static OrderHeader? Header(this WorkOrder order)=>JsonSerializer.Deserialize<OrderHeader>(order.GetProperty<string>("Header")??"null");
    public static ReleaseCheck? Released(this WorkOrder order)=>JsonSerializer.Deserialize<ReleaseCheck>(order.GetProperty<string>("Release")??"null");
    public static bool Applies(this WorkOrder order,Specification spec)=>
        spec.Route==order.Route && spec.Step==order.Step && (order.Released()?.Specifications.Contains(spec.Id)??spec.Active);
    public static ReleaseCheck Evaluate(WorkOrder order,List<Master> catalog,List<Specification> specs)
    {
        var issues=new HashSet<string>();
        var used=new Dictionary<(string,string),ReleaseResource>();
        Master? Match(string kind,string code)
        {
            var row=catalog.FirstOrDefault(x=>x.Kind==kind&&x.Code==code);
            if(row==null||!row.Active)issues.Add($"资料缺失或已停用 · {code}");
            if(row!=null)used[(kind,code)]=new(kind,code,row.Name,row.ConcurrencyStamp,
                JsonSerializer.Deserialize<Resourcing>(row.GetProperty<string>("Resource")??"null"));
            return row;
        }
        var route=Match("Route",order.Route);
        if(route!=null)
        {
            Match("Product",route.Parent);
            if(route.Routing!=(order.GetProperty<string>("OriginalRouting")??order.Snapshot))issues.Add("路线已变更，请重新确认工艺。");
        }
        foreach(var op in order.Steps())
        {
            Match("Center",op.Center);
            if(Match("Machine",op.Machine)?.Parent!=op.Center)issues.Add($"设备归属不匹配 · {op.Machine}");
        }
        var materials=order.Header()?.Materials??[];
        foreach(var item in materials)Match("Material",item.Code);
        return new(order.Route,order.Product,order.Steps(),used.Values.ToArray(),
            specs.Where(x=>x.Route==order.Route&&x.Active).Select(x=>x.Id).Order().ToArray(),materials,issues.ToArray());
    }
}
