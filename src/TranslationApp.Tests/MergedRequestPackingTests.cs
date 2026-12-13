using TranslationApp.Core.Capture;
using Xunit;

namespace TranslationApp.Tests;

/// <summary>合并翻译的分组与切分（原本藏在 App 私有实现里，挪到 Core 后按边界穷举）。</summary>
public sealed class MergedRequestPackingTests
{
    [Fact]
    public void PackBlocks_Empty_ReturnsNoGroup()
    {
        Assert.Empty(MergedRequestPacking.PackBlocks([], 900));
    }

    [Fact]
    public void PackBlocks_FitsInBudget_ReturnsSingleGroup()
    {
        // "abc" + "\n\n" + "de" = 7 字符，预算 7 恰好放下
        var groups = MergedRequestPacking.PackBlocks([Block("abc"), Block("de")], 7);
        Assert.Equal([(0, 2)], groups);
    }

    [Fact]
    public void PackBlocks_SeparatorCountsTowardBudget()
    {
        var groups = MergedRequestPacking.PackBlocks([Block("abc"), Block("de")], 6);
        Assert.Equal([(0, 1), (1, 1)], groups);
    }

    [Fact]
    public void PackBlocks_OversizedSegmentOwnsItsGroup()
    {
        var groups = MergedRequestPacking.PackBlocks([Block("a"), Block(new string('x', 50)), Block("b")], 10);
        Assert.Equal([(0, 1), (1, 1), (2, 1)], groups);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void PackBlocks_NonPositiveBudget_StillCoversEveryBlock(int budget)
    {
        var groups = MergedRequestPacking.PackBlocks([Block("a"), Block("b")], budget);
        Assert.Equal([(0, 1), (1, 1)], groups);
    }

    [Fact]
    public void PackBlocks_NullSourceText_CountsAsEmpty()
    {
        var groups = MergedRequestPacking.PackBlocks([Block(null), Block(null)], 2);
        Assert.Equal([(0, 2)], groups);
    }

    [Theory]
    [InlineData("一\n\n二", 2, 2)]
    [InlineData("一\r\n\r\n二", 2, 2)]
    [InlineData("一\n二", 2, 2)]
    [InlineData("一\r\n二", 2, 2)]
    public void SplitMerged_AcceptsEverySeparator(string translated, int expected, int count)
    {
        Assert.Equal(count, MergedRequestPacking.SplitMerged(translated, expected)?.Count);
    }

    [Theory]
    [InlineData(null, 2)]
    [InlineData("", 2)]
    [InlineData("   ", 2)]
    [InlineData("一句", 2)]
    [InlineData("一\n\n二\n\n三", 2)]
    [InlineData("一", 0)]
    [InlineData("一", -1)]
    public void SplitMerged_CountMismatchOrEmpty_ReturnsNull(string? translated, int expected)
    {
        Assert.Null(MergedRequestPacking.SplitMerged(translated, expected));
    }

    [Fact]
    public void SplitMerged_TrimsAndDropsBlankParts()
    {
        var parts = MergedRequestPacking.SplitMerged("  一  \n\n\n\n  二  ", 2);
        Assert.Equal(["一", "二"], parts);
    }

    private static OcrBlock Block(string? text) =>
        new(0, [0], new OcrRect(0, 0, 10, 10), new OcrRect(0, 0, 10, 10), text ?? "");
}
