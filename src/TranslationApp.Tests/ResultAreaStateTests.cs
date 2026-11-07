using TranslationApp.Core.Translation;
using Xunit;

namespace TranslationApp.Tests;

/// <summary>
/// 译文区「同格互斥」状态（v0.3.3 叠印缺陷回归）。
/// 缺陷现场：翻译失败时小窗译文区同时画出空态「输入文字，按 Enter 落印」与错误块
/// 「翻译引擎异常，请稍后重试」，两行压在同一条基线上；印脚里「待落印 · Enter 落印」
/// 与「没盖上」同样叠印。根因是每块各写各的 Visibility 条件，空态漏判了「没有出错」。
/// 这里把判定收进 Core 的纯函数后，可以把整个状态空间穷举出来，把
/// 「任意状态组合下有且只有一个块可见」变成机器可验证的不变量。
/// </summary>
public sealed class ResultAreaStateTests
{
    private static ResultAreaState Resolve(
        bool hasResult = false,
        bool hasError = false,
        bool isBusy = false,
        bool isComparing = false,
        int compareItemCount = 0,
        bool isAlignView = false,
        bool isShadowMode = false,
        bool hasResultSubText = false) =>
        ResultAreaState.Resolve(new ResultAreaInputs(
            hasResult, hasError, isBusy, isComparing,
            compareItemCount, isAlignView, isShadowMode, hasResultSubText));

    /// <summary>
    /// 把状态摊平成可见块清单，便于断言「有且只有一个」。
    /// 副行是整块译文的注脚（同一 StackPanel 里紧跟在主行下方），不算「占同一格的主块」，
    /// 所以清单刻意不含 ShowResultSub；它只受「必须跟着主行」这一条约束（另有专测）。
    /// </summary>
    private static string[] VisibleBlocks(ResultAreaState state)
    {
        var visible = new List<string>();
        if (state.ShowError) visible.Add(nameof(ResultAreaState.ShowError));
        if (state.ShowComparison) visible.Add(nameof(ResultAreaState.ShowComparison));
        if (state.ShowCompareHint) visible.Add(nameof(ResultAreaState.ShowCompareHint));
        if (state.ShowShadow) visible.Add(nameof(ResultAreaState.ShowShadow));
        if (state.ShowAlign) visible.Add(nameof(ResultAreaState.ShowAlign));
        if (state.ShowBusy) visible.Add(nameof(ResultAreaState.ShowBusy));
        if (state.ShowResult) visible.Add(nameof(ResultAreaState.ShowResult));
        if (state.ShowPlaceholder) visible.Add(nameof(ResultAreaState.ShowPlaceholder));
        return [.. visible];
    }
    // ---------------- 不变量：整个状态空间穷举 ----------------

    /// <summary>
    /// 8 个布尔输入 × 对比栏数 {0,1,2,3} 全组合：有且只有一个块可见。
    /// 「只有一个」= 不会叠印；「有一个」= 不会出现空白格。
    /// </summary>
    [Fact]
    public void Resolve_任意状态组合_有且只有一个块可见()
    {
        foreach (var hasResult in new[] { false, true })
        foreach (var hasError in new[] { false, true })
        foreach (var isBusy in new[] { false, true })
        foreach (var isComparing in new[] { false, true })
        foreach (var count in new[] { 0, 1, 2, 3 })
        foreach (var isAlignView in new[] { false, true })
        foreach (var isShadowMode in new[] { false, true })
        foreach (var hasSub in new[] { false, true })
        {
            var state = Resolve(hasResult, hasError, isBusy, isComparing, count, isAlignView, isShadowMode, hasSub);
            var visible = VisibleBlocks(state);
            var label = $"result={hasResult} error={hasError} busy={isBusy} comparing={isComparing} " +
                        $"count={count} align={isAlignView} shadow={isShadowMode} sub={hasSub}";

            Assert.True(visible.Length == 1, $"{label} → 可见块 {visible.Length} 个：{string.Join(", ", visible)}");
        }
    }

    /// <summary>副行不能脱离主行单独出现（它是主行的注脚，单独出现就会压在错误块或空态上）。</summary>
    [Fact]
    public void Resolve_副行只在整块译文显示时出现()
    {
        foreach (var hasResult in new[] { false, true })
        foreach (var hasError in new[] { false, true })
        foreach (var isBusy in new[] { false, true })
        foreach (var isComparing in new[] { false, true })
        foreach (var isAlignView in new[] { false, true })
        foreach (var isShadowMode in new[] { false, true })
        {
            var state = Resolve(hasResult, hasError, isBusy, isComparing, 2, isAlignView, isShadowMode, hasResultSubText: true);
            if (state.ShowResultSub)
            {
                Assert.True(state.ShowResult, "副行出现了，主行却没有");
            }
        }
    }

    // ---------------- 回归：截图里的失败态 ----------------

    /// <summary>截图现场：翻译失败（无译文、不在忙、不在对比）。旧代码在这里同时画出空态与错误块。</summary>
    [Fact]
    public void Resolve_翻译失败_只显示错误块不再叠空态()
    {
        var state = Resolve(hasResult: false, hasError: true);

        Assert.True(state.ShowError);
        Assert.False(state.ShowPlaceholder);
        Assert.False(state.ShowResult);
        Assert.False(state.ShowBusy);
        Assert.False(state.ShowComparison);
        Assert.False(state.ShowCompareHint);
        Assert.False(state.ShowAlign);
        Assert.False(state.ShowShadow);
        Assert.False(state.ShowResultSub);
    }

    /// <summary>失败优先：连上一次成功留下的译文、副行、对照、跟读、在途全部让位。</summary>
    [Fact]
    public void Resolve_失败压过一切残留状态()
    {
        var state = Resolve(
            hasResult: true, hasError: true, isBusy: true, isComparing: true,
            compareItemCount: 3, isAlignView: true, isShadowMode: true, hasResultSubText: true);

        Assert.Equal(["ShowError"], VisibleBlocks(state));
    }

    /// <summary>上一次成功的副行不能残留到这一次的失败提示上（「定制印 0 条命中」压「这一印没盖上」）。</summary>
    [Fact]
    public void Resolve_失败后不残留副行()
    {
        var state = Resolve(hasResult: false, hasError: true, hasResultSubText: true);

        Assert.True(state.ShowError);
        Assert.False(state.ShowResultSub);
    }

    /// <summary>失败后译文已被清空，对照 / 跟读读的是旧句，必须让位。</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Resolve_没有译文时对照与跟读都不显示(bool isAlignView, bool isShadowMode)
    {
        var state = Resolve(hasResult: false, isAlignView: isAlignView, isShadowMode: isShadowMode);

        Assert.False(state.ShowAlign);
        Assert.False(state.ShowShadow);
        Assert.True(state.ShowPlaceholder);
    }

    /// <summary>有译文时对照与跟读各自接管同一格，且互斥（跟读优先，避免两套竖排同现）。</summary>
    [Fact]
    public void Resolve_有译文时对照与跟读互斥()
    {
        Assert.Equal(["ShowAlign"], VisibleBlocks(Resolve(hasResult: true, isAlignView: true)));
        Assert.Equal(["ShowShadow"], VisibleBlocks(Resolve(hasResult: true, isShadowMode: true)));
        Assert.Equal(["ShowShadow"], VisibleBlocks(Resolve(hasResult: true, isAlignView: true, isShadowMode: true)));
    }

    // ---------------- 对比模式 ----------------

    [Fact]
    public void Resolve_对比栏为空_显示重新对比提示()
    {
        Assert.Equal(["ShowCompareHint"], VisibleBlocks(Resolve(isComparing: true, compareItemCount: 0)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Resolve_对比栏有结果_显示分栏且不留空档(int count)
    {
        Assert.Equal(["ShowComparison"], VisibleBlocks(Resolve(hasResult: true, isComparing: true, compareItemCount: count)));
    }

    // ---------------- 正常态 ----------------

    [Fact]
    public void Resolve_在途_显示骨架()
    {
        Assert.Equal(["ShowBusy"], VisibleBlocks(Resolve(isBusy: true)));
    }

    [Fact]
    public void Resolve_空会话_显示空态()
    {
        Assert.Equal(["ShowPlaceholder"], VisibleBlocks(Resolve()));
    }

    [Fact]
    public void Resolve_有译文_显示整块译文()
    {
        Assert.Equal(["ShowResult"], VisibleBlocks(Resolve(hasResult: true)));

        var withSub = Resolve(hasResult: true, hasResultSubText: true);
        Assert.Equal(["ShowResult"], VisibleBlocks(withSub));
        Assert.True(withSub.ShowResultSub);
    }
}
