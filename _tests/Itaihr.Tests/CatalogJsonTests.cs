using Itaihr.Core.Catalog;

namespace Itaihr.Tests;

public class CatalogJsonTests
{
    [Fact]
    public void Teaser_keeps_short_text_and_cuts_long_job_blocks()
    {
        Assert.Equal("Kurzer Satz zur Stelle.", CatalogJson.Teaser("Kurzer Satz zur Stelle."));
        var longText = "The AI orchestration of your wildest imagination. n8n is the open workflow orchestration platform built for the new era of AI. We give technical teams the freedom of code with the speed of no-code.";
        var teaser = CatalogJson.Teaser(longText);
        Assert.NotNull(teaser);
        Assert.True(teaser!.Length <= 182);
        Assert.EndsWith("…", teaser);
        Assert.DoesNotContain("speed of no-code", teaser);
        Assert.Equal("Plain text after tags.", CatalogJson.Teaser("<p>Plain text after tags.</p>"));
    }
}
