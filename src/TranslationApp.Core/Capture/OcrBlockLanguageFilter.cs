namespace TranslationApp.Core.Capture;

/// <summary>
/// 混语截图的块级语言分流（2026-11-07 修复：混语图整图跳过翻译）。
///
/// 背景：OCR 识别语言==目标语言时（如中文为主的截图 + 目标 zh-CN），
/// 旧逻辑按 13.2.5 规则 2 整图跳过翻译，混语图里的其他语言原样残留（用户报的「翻译失效」）。
/// 现按块分流：<see cref="IsPureTargetLanguage"/> 判「纯目标语言」块保留原文，
/// 其余块按 auto 送引擎（单块的语言检测远比整图可靠）。
///
/// 判定刻意**保守**：只认「块中不含任何非目标脚本的字母」为纯目标语言——
/// 宁可对目标语言块多送一次直通请求，也不漏掉需要翻译的块。
/// 数字、标点、符号、空白为中性，不参与判定（中英文截图同样常见）。
/// CJK 范围与 <see cref="OcrScriptScoring"/> 的 IsCjk 同口径（含全角形式）。
/// </summary>
public static class OcrBlockLanguageFilter
{
    private enum ScriptKind
    {
        Neutral,
        Cjk,
        Latin,
        Cyrillic,
        Greek,
        OtherLetter,
    }

    /// <summary>块文本是否为纯目标语言（可安全保留原文、不送引擎）。</summary>
    public static bool IsPureTargetLanguage(string? text, string? targetLanguageCode)
    {
        if (string.IsNullOrWhiteSpace(text) || string.IsNullOrEmpty(targetLanguageCode))
        {
            return true;
        }

        var targetScript = TargetScript(targetLanguageCode);
        foreach (var ch in text)
        {
            var script = Classify(ch);
            if (script != ScriptKind.Neutral && script != targetScript)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>块序列里是否存在需要翻译的混语块（侧面板降级判定用）。</summary>
    public static bool HasTranslatableBlocks(IEnumerable<string?> texts, string targetLanguageCode) =>
        texts.Any(text => !IsPureTargetLanguage(text, targetLanguageCode));

    /// <summary>目标语言 → 主脚本。语言表外未知码按拉丁兜底（目标语言列表固定 8 种，实际不可达）。</summary>
    private static ScriptKind TargetScript(string code) => code switch
    {
        "zh-CN" or "ja" or "ko" => ScriptKind.Cjk,
        "ru" => ScriptKind.Cyrillic,
        _ => ScriptKind.Latin, // en / fr / de / es
    };

    private static ScriptKind Classify(char ch)
    {
        if (IsCjkChar(ch))
        {
            return ScriptKind.Cjk;
        }

        if (!char.IsLetter(ch))
        {
            return ScriptKind.Neutral; // 数字、标点、符号、空白：不参与方向判定
        }

        if (ch is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '\u00C0' and <= '\u024F'))
        {
            return ScriptKind.Latin; // ASCII 拉丁 + 拉丁扩展（é / ü / ø 等）
        }

        if (ch is >= '\u0400' and <= '\u04FF')
        {
            return ScriptKind.Cyrillic;
        }

        if (ch is >= '\u0370' and <= '\u03FF')
        {
            return ScriptKind.Greek;
        }

        return ScriptKind.OtherLetter; // 阿拉伯、希伯来等其余字母脚本：一律视为「需要翻译」信号
    }

    /// <summary>CJK 判定：与 OcrScriptScoring 的 IsCjk 同范围（汉字区、谚文、兼容表意、全角形式）。</summary>
    private static bool IsCjkChar(char ch) =>
        ch is >= '\u2E80' and <= '\u9FFF'   // 部首补充 ~ 统一表意文字（含 CJK 标点、假名）
        or >= '\uAC00' and <= '\uD7AF'      // 谚文音节
        or >= '\uF900' and <= '\uFAFF'      // 兼容表意文字
        or >= '\uFF00' and <= '\uFFEF';     // 全角形式与半角片假名
}
