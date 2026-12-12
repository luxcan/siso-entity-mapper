using SisoEntityMapper.Core.Checks;

namespace SisoEntityMapper.Core.Tests.Checks;

public class EntityCheckTests
{
    private static Dictionary<string, CheckResult> CheckByName(SampleWorkbook sample, string systemName)
    {
        SimulationSystem system = sample.System(systemName);
        IReadOnlyList<CheckResult> results = EntityCheck.EvaluateAll(system, sample.Workbook.SisoList);
        return system.Entities.Zip(results).ToDictionary(p => p.First.Name, p => p.Second);
    }

    [Fact]
    public void EvaluateAll_SystemB_EntitiesSharingATypeAreBothOk_AndNoTypeIsNotMapped()
    {
        Dictionary<string, CheckResult> checks = CheckByName(new SampleWorkbook(), "System B");

        Assert.Equal("OK", checks["Fighter_Gen4_A"].Text);
        Assert.Equal("OK", checks["Fighter_Gen4_A_Late"].Text);
        Assert.Equal("OK", checks["Helo_Utility_B"].Text);
        Assert.Equal((CheckKind.NotMapped, "Not Mapped"), (checks["UAV_Recon_B"].Kind, checks["UAV_Recon_B"].Text));
        Assert.Equal("Not Mapped", checks["Generic_Land"].Text);
    }

    [Fact]
    public void EvaluateAll_CustomCodeIsOkCustomEntity()
    {
        CheckResult trainer = CheckByName(new SampleWorkbook(), "System A")["Fighter_RedA_Trainer"];

        Assert.Equal(CheckKind.OkCustom, trainer.Kind);
        Assert.Equal("OK (Custom Entity)", trainer.Text);
    }

    [Theory]
    [InlineData("1:2:222:99:9:0:0")]
    [InlineData("1:2:222:")]
    [InlineData("not a code")]
    public void EvaluateAll_UnknownOrInvalidCodeIsNotInList(string text)
    {
        var sample = new SampleWorkbook();
        sample.Workbook.SetEntitySiso(sample.System("System B").Id, sample.Entity("System B", "UAV_Recon_B").Id, text);

        CheckResult check = CheckByName(sample, "System B")["UAV_Recon_B"];

        Assert.Equal(CheckKind.NotInList, check.Kind);
        Assert.Equal("Not In SISO Entity List", check.Text);
    }

    [Fact]
    public void EvaluateAll_NotInList_OnlyMarksTheEntityWithTheUnknownCode()
    {
        var sample = new SampleWorkbook();
        long systemB = sample.System("System B").Id;
        sample.Workbook.SetEntitySiso(systemB, sample.Entity("System B", "Fighter_Gen4_A").Id, "1:9:9:9:9:9:9");
        sample.Workbook.SetEntitySiso(systemB, sample.Entity("System B", "Helo_Attack_B").Id, "1:9:9:9:9:9:9");

        Dictionary<string, CheckResult> checks = CheckByName(sample, "System B");

        Assert.Equal("Not In SISO Entity List", checks["Fighter_Gen4_A"].Text);
        Assert.Equal("Not In SISO Entity List", checks["Helo_Attack_B"].Text);
        Assert.Equal("OK", checks["Fighter_Gen4_A_Late"].Text);
    }

    [Fact]
    public void TagState_CountsMatchTheSisoTagFilter()
    {
        Dictionary<string, CheckResult> checks = CheckByName(new SampleWorkbook(), "System B");

        Assert.Equal(5, checks.Values.Count(c => c.TagState == TagState.Tagged));
        Assert.Equal(4, checks.Values.Count(c => c.TagState == TagState.Untagged));
    }
}
