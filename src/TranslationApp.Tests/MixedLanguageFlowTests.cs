using TranslationApp.Core.Capture;
using Xunit;

namespace TranslationApp.Tests;

/// <summary>
/// 混语输入（目标语言 + 其他语言共存）复现测试（2026-11-07 用户报告：混语截图翻译失效）。
///
/// 链路事实：
/// - 截图翻译：OCR 引擎 tag → <see cref="OcrLanguages.TryMapToTranslationCode"/> →
///   <see cref="OcrLanguages.ReconcileWithScript"/>（只纠正方向性冲突，混语落在中性区间时维持映射）→
///   <see cref="OcrLanguageStatus.ShouldSkipTranslation"/>；映射语言==目标语言时整图跳过翻译
///   （调用点 ScreenCaptureTranslateFlow.IsTranslatable）。2026-11-07 修复后该判定只作为
///   **块级分流**的触发条件（TranslateMixedLanguageBlocksAsync）：混语块送翻译、纯目标块保留。
/// - 小窗 / 工作台：共用 QuickTranslateViewModel.TranslateAsync（App.xaml.cs 单例），
///   无本地跳过判定，语言直传引擎，由服务端检测主语言 —— 这里锁定截图链路语言决策层证据。
/// </summary>
public sealed class MixedLanguageFlowTests
{
    /// <summary>中文为主 + 英文夹杂：目标语言 zh-CN 场景的典型混语截图文本。</summary>
    private const string ZhDominantMixed =
        "这是第一段中文说明 This is English 还有第二段中文描述 More text";

    /// <summary>英文为主 + 少量中文：目标语言 en 场景的典型混语截图文本。</summary>
    private const string EnDominantMixed =
        "This screenshot contains mostly English sentences with a bit of 中文 text mixed in between";

    [Fact]
    public void Score_ZhDominantMixed_StaysBelowConflictThreshold()
    {
        // 混语文本得分落在中性区间：对账不会把 zh 映射纠正回自动检测
        var score = OcrScriptScoring.Score(ZhDominantMixed);
        Assert.InRange(score, -OcrLanguages.ScriptConflictThreshold, OcrLanguages.ScriptConflictThreshold);
    }

    [Fact]
    public void Reconcile_MixedTexts_KeepsOcrMapping()
    {
        Assert.Equal("zh-CN", OcrLanguages.ReconcileWithScript("zh-CN", ZhDominantMixed));

        // en 主导混语得分显著为拉丁方向；Reconcile 只在「拉丁映射但文本实为 CJK」时纠正，
        // 映射 en + 混语文本维持 en —— 与目标语言 en 相同即触发跳过
        Assert.True(OcrScriptScoring.Score(EnDominantMixed) > OcrLanguages.ScriptConflictThreshold);
        Assert.Equal("en", OcrLanguages.ReconcileWithScript("en", EnDominantMixed));
    }

    [Fact]
    public void ShouldSkipTranslation_MixedTextsWithMappedRecognition_SkipsWholeImage()
    {
        // OCR auto 双跑对「中文为主 + 英文」的截图保持 zh 引擎候选（tag zh-Hans-CN）→ 映射 zh-CN
        var zhStatus = new OcrLanguageStatus(
            true, "zh-Hans-CN", false, OcrLanguages.TryMapToTranslationCode("zh-Hans-CN"), []);
        Assert.True(zhStatus.ShouldSkipTranslation("zh-CN")); // ← 触发块级分流（修复前为整图跳过）

        // 对称场景：en 为主 + 少量中文，目标语言 en → 同样整图跳过
        var enStatus = new OcrLanguageStatus(
            true, "en-US", false, OcrLanguages.TryMapToTranslationCode("en-US"), []);
        Assert.True(enStatus.ShouldSkipTranslation("en"));
    }

    [Fact]
    public void TryMap_RecognitionTags_MapToTranslationCodes()
    {
        // 锁定映射基线：auto 双跑后主候选引擎 tag 的映射值（混语场景判定链的入口）
        Assert.Equal("zh-CN", OcrLanguages.TryMapToTranslationCode("zh-Hans-CN"));
        Assert.Equal("en", OcrLanguages.TryMapToTranslationCode("en-US"));
    }
}
