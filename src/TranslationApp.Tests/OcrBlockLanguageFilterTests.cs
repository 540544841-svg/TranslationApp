using TranslationApp.Core.Capture;
using Xunit;

namespace TranslationApp.Tests;

/// <summary>
/// 混语截图块级分流判定（2026-11-07 修复）：纯目标语言块保留原文，其余送引擎。
/// 判定保守：块中含任何非目标脚本的字母即需要翻译；数字/标点/符号中性。
/// </summary>
public sealed class OcrBlockLanguageFilterTests
{
    // ---------- 目标 zh-CN ----------

    [Fact]
    public void ZhTarget_KeepsPureChineseBlock() =>
        Assert.True(OcrBlockLanguageFilter.IsPureTargetLanguage("这是一段纯中文说明文字", "zh-CN"));

    [Fact]
    public void ZhTarget_TranslatesMixedAndForeignBlocks()
    {
        Assert.False(OcrBlockLanguageFilter.IsPureTargetLanguage("中英混排 This is English", "zh-CN"));
        Assert.False(OcrBlockLanguageFilter.IsPureTargetLanguage("Pure English block", "zh-CN"));
        Assert.False(OcrBlockLanguageFilter.IsPureTargetLanguage("Текст кириллицей", "zh-CN"));
    }

    [Fact]
    public void ZhTarget_KeepsNeutralAndEmptyBlocks()
    {
        Assert.True(OcrBlockLanguageFilter.IsPureTargetLanguage("数字与标点 123 456 !?", "zh-CN"));
        Assert.True(OcrBlockLanguageFilter.IsPureTargetLanguage("", "zh-CN"));
        Assert.True(OcrBlockLanguageFilter.IsPureTargetLanguage(null, "zh-CN"));
    }

    // ---------- 目标 en ----------

    [Fact]
    public void IsPureTargetLanguage_EnTarget_KeepsLatinAndNeutral()
    {
        Assert.True(OcrBlockLanguageFilter.IsPureTargetLanguage("This is a pure English block", "en"));
        Assert.True(OcrBlockLanguageFilter.IsPureTargetLanguage("123 456 !?", "en"));
        Assert.True(OcrBlockLanguageFilter.IsPureTargetLanguage("Café résumé", "en")); // 拉丁扩展属于拉丁类
        Assert.False(OcrBlockLanguageFilter.IsPureTargetLanguage("English with 中文 mixed in", "en"));
        Assert.False(OcrBlockLanguageFilter.IsPureTargetLanguage("Текст кириллицей", "en"));
    }

    // ---------- 目标 ja / ru ----------

    [Fact]
    public void IsPureTargetLanguage_JaAndRuTargets_RespectMainScript()
    {
        Assert.True(OcrBlockLanguageFilter.IsPureTargetLanguage("これは日本語のテキストです", "ja"));
        Assert.False(OcrBlockLanguageFilter.IsPureTargetLanguage("ローマ字 Roman letters", "ja"));
        Assert.True(OcrBlockLanguageFilter.IsPureTargetLanguage("Это русский текст", "ru"));
        Assert.False(OcrBlockLanguageFilter.IsPureTargetLanguage("Русский с English words", "ru"));
        Assert.False(OcrBlockLanguageFilter.IsPureTargetLanguage("俄语夹中文", "ru"));
    }

    // ---------- 汇总判定 ----------

    [Fact]
    public void HasTranslatableBlocks_FindsMixedLanguageBlock()
    {
        var allTarget = new string?[] { "纯中文第一块", "第二块也是中文" };
        Assert.False(OcrBlockLanguageFilter.HasTranslatableBlocks(allTarget, "zh-CN"));

        var mixed = new string?[] { "纯中文第一块", "Second block is English" };
        Assert.True(OcrBlockLanguageFilter.HasTranslatableBlocks(mixed, "zh-CN"));
    }

    [Fact]
    public void IsPureTargetLanguage_NullTarget_TreatsAsKeep()
    {
        // 目标语言为空时保守保留（该分支实际不可达：TargetOptions 固定 8 种）
        Assert.True(OcrBlockLanguageFilter.IsPureTargetLanguage("any text", null));
    }
}
