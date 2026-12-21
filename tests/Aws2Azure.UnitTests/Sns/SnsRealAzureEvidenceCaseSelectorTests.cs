using Aws2Azure.Conformance.Sns;

namespace Aws2Azure.UnitTests.Sns;

public sealed class SnsRealAzureEvidenceCaseSelectorTests
{
    [Fact]
    public void Fifo_throughput_scope_roundtrip_is_visible_but_skipped_for_real_azure()
    {
        var cases = SnsRealAzureEvidenceCaseSelector.SelectCases();

        var fifoScopeCase = Assert.Single(
            cases,
            selection => selection.Case.Name == "fifo-throughput-scope-roundtrip");

        Assert.True(fifoScopeCase.ShouldSkip);
        Assert.Contains("Service Bus rejects", fifoScopeCase.SkipReason, StringComparison.Ordinal);
    }

    [Fact]
    public void Other_sns_cases_remain_runnable_for_real_azure()
    {
        var cases = SnsRealAzureEvidenceCaseSelector.SelectCases();

        Assert.All(
            cases.Where(selection => selection.Case.Name != "fifo-throughput-scope-roundtrip"),
            selection => Assert.False(selection.ShouldSkip));
    }
}
