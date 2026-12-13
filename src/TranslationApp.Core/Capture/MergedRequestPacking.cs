namespace TranslationApp.Core.Capture;

/// <summary>合并翻译请求的纯函数：分组与译文切分必须可独立单测。</summary>
public static class MergedRequestPacking
{
    /// <summary>
    /// 把连续段落按字符预算分组（保持段序，不重排、不跨段拆分）：
    /// 组内以空行拼接后的长度不超过 <paramref name="budget"/>；单段自身超预算时独占一组。
    /// </summary>
    public static IReadOnlyList<(int Start, int Count)> PackBlocks(IReadOnlyList<OcrBlock> blocks, int budget)
    {
        var groups = new List<(int Start, int Count)>();
        if (blocks.Count == 0)
        {
            return groups;
        }

        var limit = Math.Max(1, budget);
        var start = 0;
        var length = blocks[0].SourceText?.Length ?? 0;

        for (var i = 1; i < blocks.Count; i++)
        {
            var textLength = blocks[i].SourceText?.Length ?? 0;
            var withSeparator = length + 2 + textLength; // "\n\n" 的两个字符也要计入
            if (withSeparator > limit)
            {
                groups.Add((start, i - start));
                start = i;
                length = textLength;
            }
            else
            {
                length = withSeparator;
            }
        }

        groups.Add((start, blocks.Count - start));
        return groups;
    }

    /// <summary>合并请求的返回切分：先按空行、再按单换行；段数对不上返回 null（→ 降级整块排版）。</summary>
    public static IReadOnlyList<string?>? SplitMerged(string? translated, int expected)
    {
        if (string.IsNullOrWhiteSpace(translated) || expected <= 0)
        {
            return null;
        }

        foreach (var separator in new[] { "\n\n", "\r\n\r\n", "\n", "\r\n" })
        {
            var parts = translated
                .Split(separator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(part => part.Length > 0)
                .ToArray();
            if (parts.Length == expected)
            {
                return parts;
            }
        }

        return null;
    }
}
