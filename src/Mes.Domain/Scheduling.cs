namespace Mes.Domain;
public static class Scheduling
{
    // Earliest available uninterrupted interval on a machine, considering other jobs and stops.
    public static DateTime FirstFit(DateTime start,TimeSpan duration,IEnumerable<(DateTime From,DateTime Until)> occupied,bool automatic)
    {
        PlantEntity.Rule(duration>TimeSpan.Zero && duration.TotalDays<=365,"请拆分超长任务。");
        foreach(var period in occupied.OrderBy(x=>x.From))
        {
            if(period.Until<=start)continue;
            if(period.From>=start+duration)break;
            PlantEntity.Rule(automatic,"设备时段与其他工单或停机冲突，请调整时间或选择自动顺排。");
            start=period.Until;
        }
        return start;
    }
}
