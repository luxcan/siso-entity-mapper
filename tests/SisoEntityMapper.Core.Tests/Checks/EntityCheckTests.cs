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
    public void EvaluateAll_SystemB_MatchesThePrototype()
    {
        Dictionary<string, CheckResult> checks = CheckByName(new SampleWorkbook(), "System B");

        Assert.Equal("OK", checks["Fighter_Gen4_A"].Text);
        Assert.Equal("Collision (Row 2)", checks["Fighter_Gen4_A_Late"].Text);
        Assert.Equal(2, checks["Fighter_Gen4_A_Late"].CollisionRow);
        Assert.Equal("OK", checks["Helo_Utility_B"].Text);
        Assert.Equal("No SISO Type", checks["UAV_Recon_B"].Text);
        Assert.Equal("Fallback Target", checks["Generic_Land"].Text);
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
    public void EvaluateAll_FallbackTargetWinsOverAnyCodeAndIsNotACollisionSource()
    {
        var workbook = new Workbook();
        SisoEntityType fighter = SisoEntityType.Parse("1:2:225:1:2:0:0");
        workbook.ReplaceImported([new SisoEntry(fighter, "Fighter (USA)", SisoSource.Imported)], "v30");
        SimulationSystem system = workbook.AddSystem("System B");
        NativeEntity generic = workbook.AddEntity(system.Id, "Generic_Fighter");
        workbook.SetEntitySiso(system.Id, generic.Id, fighter.ToString());
        workbook.SetFallbackTarget(system.Id, generic.Id, true);
        NativeEntity real = workbook.AddEntity(system.Id, "Fighter_Gen4_C");
        workbook.SetEntitySiso(system.Id, real.Id, fighter.ToString());

        IReadOnlyList<CheckResult> checks = EntityCheck.EvaluateAll(system, workbook.SisoList);

        Assert.Equal("Fallback Target", checks[0].Text);
        Assert.Equal("OK", checks[1].Text);
    }

    [Fact]
    public void EvaluateAll_EmptyBeatsCollisionAndNotInListBeatsCollision()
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
        Assert.Equal(2, checks.Values.Count(c => c.TagState == TagState.Untagged));
        Assert.Equal(2, checks.Values.Count(c => c.TagState == TagState.FallbackTarget));
    }
}
