namespace TranslationApp.Core.Translation;

/// <summary>
/// 译文区「同格互斥」状态的唯一真源。
/// <para>
/// 小窗的 <c>ResultArea</c> 与工作台的 <c>wb-dst</c> 是同一格：错误块、对比分栏、跟读列表、
/// 逐段对照、载入骨架、整块译文、空态占位都画在这里，靠各自的 Visibility 互斥。
/// 过去每一块各写各的条件——空态只写了「没有译文」而漏了「没有出错」——于是翻译失败时
/// 「输入文字，按 Enter 落印」和「翻译引擎异常」落在同一基线上叠印；副行、对照、跟读这些
/// 上一次成功留下的状态同样不会因为这次失败而让位，叠印路径一共七条。
/// </para>
/// <para>
/// 现在改成：只在这里判定一次，按固定优先级返回**唯一**的显示项。
/// 「任意状态组合下最多只有一个块可见」于是成了可穷举、可单测的不变量
/// （见 <c>ResultAreaStateTests</c>），新增状态也只需在这一个 if 链里插一行。
/// </para>
/// </summary>
public readonly record struct ResultAreaState
{
    /// <summary>「这一印没盖上」错误块（最高优先级：出错时不让任何别的文字留在格子里）。</summary>
    public bool ShowError { get; private init; }

    /// <summary>多引擎对比分栏。</summary>
    public bool ShowComparison { get; private init; }

    /// <summary>对比结果被清空后的「请重新点击对比」提示。</summary>
    public bool ShowCompareHint { get; private init; }

    /// <summary>影子跟读逐句列表。</summary>
    public bool ShowShadow { get; private init; }

    /// <summary>逐段对照列表。</summary>
    public bool ShowAlign { get; private init; }

    /// <summary>载入骨架。</summary>
    public bool ShowBusy { get; private init; }

    /// <summary>整块译文（主行）。</summary>
    public bool ShowResult { get; private init; }

    /// <summary>译文副行（「定制印 N 条命中」那句），只跟着整块译文一起出现。</summary>
    public bool ShowResultSub { get; private init; }

    /// <summary>空态占位（「输入文字，按 Enter 落印」）。</summary>
    public bool ShowPlaceholder { get; private init; }

    /// <summary>
    /// 按优先级判定这一次该显示哪一块：错误 → 对比 → 跟读 → 对照 → 载入 → 译文 → 空态。
    /// 分支全部 return，因此返回值里有且只有一个 Show* 为 true。
    /// </summary>
    public static ResultAreaState Resolve(ResultAreaInputs inputs)
    {
        // 出错就只留错误块：译文、副行、对照、跟读一律让位，绝不与「这一印没盖上」抢同一格。
        if (inputs.HasError)
        {
            return new ResultAreaState { ShowError = true };
        }

        if (inputs.IsComparing)
        {
            // 栏数被语言 / 引擎集合变更清空时给提示；1 栏（理论上的中间态）也按对比显示，不留空档。
            return inputs.CompareItemCount == 0
                ? new ResultAreaState { ShowCompareHint = true }
                : new ResultAreaState { ShowComparison = true };
        }

        // 对照与跟读都建立在「已经有一份译文」之上：失败后译文已被清空，
        // 不能再让上一次的段落列表占着格子（它读的是旧句，与错误提示自相矛盾）。
        if (inputs.IsShadowMode && inputs.HasResult)
        {
            return new ResultAreaState { ShowShadow = true };
        }

        if (inputs.IsAlignView && inputs.HasResult)
        {
            return new ResultAreaState { ShowAlign = true };
        }

        if (inputs.IsBusy)
        {
            return new ResultAreaState { ShowBusy = true };
        }

        if (inputs.HasResult)
        {
            return new ResultAreaState
            {
                ShowResult = true,
                ShowResultSub = inputs.HasResultSubText,
            };
        }

        return new ResultAreaState { ShowPlaceholder = true };
    }
}

/// <summary>
/// 译文区状态的输入：VM 侧既有的原始信号，全部为纯布尔/计数，便于穷举。
/// </summary>
public readonly record struct ResultAreaInputs(
    bool HasResult,
    bool HasError,
    bool IsBusy,
    bool IsComparing,
    int CompareItemCount,
    bool IsAlignView,
    bool IsShadowMode,
    bool HasResultSubText);
