using Mes.Domain;
using Volo.Abp;
using Xunit;

public class Rules
{
    [Fact] public void HandScheduledOverlapFailsAndAutoSkipsBlockedTime()
    {
        var start=DateTime.UtcNow;
        var taken=new[]{(start.AddMinutes(2),start.AddMinutes(6)),(start.AddMinutes(7),start.AddMinutes(12))};
        Assert.Throws<UserFriendlyException>(()=>Scheduling.FirstFit(start,TimeSpan.FromMinutes(5),taken,false));
        Assert.Equal(start.AddMinutes(12),Scheduling.FirstFit(start,TimeSpan.FromMinutes(5),taken,true));
        Assert.Equal(start,Scheduling.FirstFit(start,TimeSpan.FromMinutes(2),taken,false));
    }
    [Fact] public void NoOverReportingAndOnlyGoodUnitsTransfer()
    {
        var t=Guid.NewGuid();
        var route=new Master(t,"Route","R","加工","P",[new("车","C","M",10),new("磨","C","N",20)]);
        var o=new WorkOrder(t,"轴",route,10,"a");
        void Apply(Change input)=>o.Execute(input,"a");
        Apply(new("Release",1));Apply(new("Start",2));
        Assert.Throws<UserFriendlyException>(()=>Apply(new("Report",3,11)));
        Apply(new("Report",3,8,2,"裂纹"));
        Assert.Throws<UserFriendlyException>(()=>Apply(new("Report",3,2)));
        Apply(new("Submit",4));
        var spec=new Specification(t,"R",0,"尺寸","mm",10,11);
        Assert.True(new Reading(t,o,spec,10,"q").Pass);
        Assert.False(new Reading(t,o,spec,12,"q").Pass);
        Apply(new("Approve",5,Note:"报废",Runtime:5,Scheduled:6));
        Assert.Equal((1,8,2,Phase.Released),(o.Step,o.Target,o.Scrap,o.Phase));
    }
    [Fact] public void NegativeRateAndReversedDatesFail()
    {
        var rate=new Rate(Guid.NewGuid(),"C");
        Assert.Throws<UserFriendlyException>(()=>rate.Set(-1,0,new(2026,1,1),null));
        Assert.Throws<UserFriendlyException>(()=>rate.Set(1,0,new(2026,1,1),new(2025,1,1)));
    }
}
