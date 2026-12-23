using static Mes.Domain.PlantEntity;
namespace Mes.Application;

public partial class PlantAppService
{
    public virtual async Task<OeeReport> RecalculateAsync(OeeQuery input)
    {
        Rule(input.From.Year>=2000&&input.Until.Year<=2100&&input.Until.DayNumber-input.From.DayNumber is >=0 and <=365,
            "请选择 2000 到 2100 年之间、不超过 366 天的日期区间。");
        var from=input.From.ToDateTime(TimeOnly.MinValue,DateTimeKind.Utc).AddHours(-8);
        var end=input.Until.ToDateTime(TimeOnly.MinValue,DateTimeKind.Utc).AddDays(1).AddHours(-8);
        var source=(await logs.GetQueryableAsync()).Where(x=>x.Action=="Approve"&&x.At>=from&&x.At<end);
        if(!string.IsNullOrWhiteSpace(input.Machine))source=source.Where(x=>x.Machine==input.Machine);
        var data=await AsyncExecuter.ToListAsync(source.GroupBy(x=>new{x.Machine,Day=x.At.AddHours(8).Date})
            .Select(g=>new{g.Key.Machine,g.Key.Day,
                Plan=g.Sum(x=>(long)x.Scheduled),Run=g.Sum(x=>(long)x.Runtime),
                Total=g.Sum(x=>(long)x.Total),First=g.Sum(x=>(long)x.FirstPass),
                Ideal=g.Sum(x=>(long)x.Total*x.Cycle),Qualified=g.Sum(x=>(long)x.FirstPass*x.Cycle)}));
        var names=(await masters.GetListAsync(x=>x.Kind=="Machine")).ToDictionary(m=>m.Code,m=>m.Name);
        static decimal Pct(long n,long d)=>d==0?0:Math.Round(100m*n/d,2,MidpointRounding.AwayFromZero);
        return new(DateTime.UtcNow,data.OrderByDescending(x=>x.Day).ThenBy(x=>x.Machine)
            .Select(x=>new DailyOee(DateOnly.FromDateTime(x.Day),x.Machine,names.GetValueOrDefault(x.Machine),
                x.Plan,x.Run,x.Plan-x.Run,x.First,x.Total-x.First,Pct(x.Run,x.Plan),Pct(x.Ideal,x.Run*60),
                Pct(x.Qualified,x.Ideal),Pct(x.Qualified,x.Plan*60))).ToArray());
    }
}
