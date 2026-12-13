namespace TranslationApp.Core.Capture;

/// <summary>
/// OCR「脚本合理性」打分（13.2.5 C-⑥：auto 双跑择优）。
///
/// 背景：中文系统上 <c>auto</c> = 配置文件语言引擎（zh-Hans-CN），英文文本会被识别成 CJK 乱码，
/// 乱码又被当作 zh→zh 直通显示。修法：auto 时配置文件语言引擎与 en-US 引擎各识别一次，
/// 按**脚本合理性**择优——纯函数放 Core 以便穷举单测，WinRT 双跑留在 App 层 <c>OcrService</c>。
///
/// 打分语义：<see cref="Score"/> 正值偏拉丁文本（成词拉丁字母 + 常规标点占比高），
/// 负值偏 CJK（汉字/假名/谚文占比高）；空串、纯数字等无脚本特征的内容为 0（中性）。
/// 择优（<see cref="ShouldPreferSecondary"/>）刻意**偏保守**：候选必须"像成段文字"且
/// 内容量与主候选相当才允许推翻配置文件语言引擎，两者接近时保持配置文件语言引擎——
/// 宁可维持现状，不可把中文界面截图的零散英文碎片误判成"英文更优"。
/// </summary>
public static class OcrScriptScoring
{
    /// <summary>择优得分差阈值：候选领先不足该值视为"接近"，保持配置文件语言引擎。</summary>
    public const double Epsilon = 0.15;

    /// <summary>候选参与择优所需的最低"成段文字特征"量（2+ 字母单词字符 + CJK 字符）。</summary>
    public const int MinSubstantialChars = 6;

    /// <summary>候选内容量下限（相对主候选）：低于该比例说明候选引擎只认出了零散碎片，不参与择优。
    /// 仅在词框面积不可得时的**回退口径**（见 <see cref="ShouldPreferSecondary"/>）。</summary>
    public const double MinCoverageRatio = 0.8;

    /// <summary>
    /// 词框总面积覆盖率下限（相对主候选）：条件②的现行口径。
    /// 几何量对「乱码更长」免疫——zh 引擎对英文的 CJK 乱码输出往往比英文原文更**长**（字符数更多），
    /// 用字符数比较会让门控失效；而两个引擎看到的是同一张图，识别正确时词框总面积必然接近。
    /// </summary>
    public const double MinAreaCoverageRatio = 0.6;

    /// <summary>各字符类的权重（非空格字符的归一化得分）。</summary>
    private const double WordCharWeight = 1.0;    // 2+ 字母单词中的拉丁字母（有词结构，英文强特征）
    private const double LoneLetterWeight = 0.1;  // 孤立单字母（中文截图的英文碎片多为单字母，几乎不加分）
    private const double AsciiPunctWeight = 0.3;  // 常规 ASCII 标点（英文伴随特征）
    private const double CjkWeight = -1.0;        // CJK 字符与全角标点（中文强特征）

    /// <summary>
    /// 脚本冲突逃生口（14.3.12.8）的「拉丁方向」判定线：与 <see cref="OcrLanguages.ScriptConflictThreshold"/>
    /// 同值同义（0.5）——正是 <c>ReconcileWithScript</c> 判「文本实为拉丁」的同一口径，直接引用该常量保证永不漂移。
    /// </summary>
    public const double EscapeScoreThreshold = OcrLanguages.ScriptConflictThreshold;

    /// <summary>主候选混入 CJK 杂质的计数下限：≥ 2 个 CJK 才构成「zh 误读拉丁文本」的结构签名（1 个视为噪声）。</summary>
    public const int EscapeMinCjkChars = 2;

    /// <summary>
    /// 脚本合理性得分：正值偏拉丁文本、负值偏 CJK 文本；空串 / 纯数字 / 无字符特征返回 0（中性）。
    /// 数字计为中性（中英文场景同样常见，不参与方向判定）。
    /// </summary>
    public static double Score(string? text) => ScoreOf(Count(text));

    /// <summary>
    /// 西里尔成段判定（2026-11-09 俄语截图修复）：西里尔字母数 ≥ <see cref="MinSubstantialChars"/>
    /// 且占全部字母（西里尔 + 拉丁 + CJK）的 60% 以上。
    /// 用途：① 双跑择优时保护正确识别的俄语候选不被拉丁形近字乱码推翻；
    /// ② 语言对账时把西里尔文本直接判为 <c>ru</c>（语言表内唯一西里尔语言）。
    /// </summary>
    public static bool IsCyrillicDominant(string? text)
    {
        var stats = Count(text);
        var letters = stats.WordChars + stats.LoneLetters + stats.Cjk + stats.Cyrillic;
        return stats.Cyrillic >= MinSubstantialChars
               && stats.Cyrillic * 1.0 / Math.Max(1, letters) >= CyrillicDominanceRatio;
    }

    /// <summary>西里尔「成段」所需的字母占比（60%：纯俄语 / 俄语夹少量术语均命中，俄英对半不算）。</summary>
    public const double CyrillicDominanceRatio = 0.6;

    /// <summary>
    /// 非俄语西里尔语言的特征字母（2026-11-09）：乌克兰/白俄/塞尔维亚/马其顿/哈萨克/鞑靼等
    /// 用过即说明「这段西里尔不是俄语」的字母。俄语自身的 ё 不在此列。
    /// 用途：语言对账时不要把这些语言硬判成 ru（本程序语言表里只有俄语一种西里尔语言）。
    /// </summary>
    private static readonly char[] NonRussianCyrillicMarkers =
    [
        '\u0456', '\u0457', '\u0454', '\u0491',             // і ї є ґ（乌克兰、哈萨克）
        '\u045E',                                           // ў（白俄罗斯）
        '\u0452', '\u045B', '\u045F', '\u0459', '\u045A',
        '\u045C', '\u0453', '\u0455', '\u0458',             // ђ ћ џ љ њ ќ ѓ ѕ ј（塞尔维亚、马其顿）
        '\u04D9', '\u0493', '\u049B', '\u04A3', '\u04E9',
        '\u04B1', '\u04AF', '\u04BB', '\u04AB', '\u04D5',
        '\u04E7', '\u04F1', '\u04F3',                       // ә ғ қ ң ө ұ ү һ ҫ ӕ ӧ ӱ ӳ（哈萨克、鞑靼、巴什基尔等）
    ];

    /// <summary>
    /// 文本里是否出现非俄语西里尔的特征字母。仅凭西里尔字母无法区分俄语与乌克兰语/哈萨克语等，
    /// 但上面这些字母不是俄语正字法的一部分，出现即可判定「不是俄语」。
    /// </summary>
    public static bool HasNonRussianCyrillicMarkers(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        foreach (var ch in text)
        {
            if (Array.IndexOf(NonRussianCyrillicMarkers, ch) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>得分的纯计算核心（字符统计 → 归一化得分），供 <see cref="IsScriptConflictEscape"/> 复用统计避免重复扫描。</summary>
    private static double ScoreOf(ScriptStats stats) => stats.Total == 0
        ? 0
        : (stats.WordChars * WordCharWeight
           + stats.LoneLetters * LoneLetterWeight
           + stats.AsciiPunct * AsciiPunctWeight
           + stats.Cjk * CjkWeight)
          / stats.Total;

    /// <summary>
    /// 双跑择优判定（两参数版，保留给既有测试）：面积缺省时条件②回退旧的 Content 字符数比例。
    /// </summary>
    public static bool ShouldPreferSecondary(string? primary, string? secondary) =>
        ShouldPreferSecondary(primary, secondary, double.NaN, double.NaN);

    /// <summary>
    /// 双跑择优判定：secondary（en-US 引擎候选）是否应胜过 primary（配置文件语言引擎候选）。
    /// 三个条件全部满足才切换——① 候选自身"像成段文字"（空串/纯数字/零散单字符不参与）；
    /// ② 候选**词框总面积**达到主候选的 <see cref="MinAreaCoverageRatio"/>（几何量对乱码长度免疫；
    /// 面积不可得（≤0）时回退旧的 Content 字符数比例 <see cref="MinCoverageRatio"/>，防中文界面截图被零散英文碎片推翻）；
    /// ③ 得分领先超过 <see cref="Epsilon"/>（两者接近时保持配置文件语言引擎），
    /// 或命中脚本冲突逃生口 <see cref="IsScriptConflictEscape"/>（14.3.12.8；①②不可豁免）。
    /// </summary>
    /// <param name="secondaryBoxArea">secondary 的词框总面积（Σ word.BoundingRect 面积，图像像素²）。</param>
    /// <param name="primaryBoxArea">primary 的词框总面积。</param>
    public static bool ShouldPreferSecondary(
        string? primary, string? secondary, double secondaryBoxArea, double primaryBoxArea)
    {
        var s = Count(secondary);
        if (s.Substantial < MinSubstantialChars)
        {
            return false; // ①
        }

        var p = Count(primary);
        if (!HasEnoughCoverage(s.Content, p.Content, secondaryBoxArea, primaryBoxArea))
        {
            return false; // ②
        }

        // 西里尔（2026-11-09 俄语截图修复）：西里尔字符在 ScoreOf 里权重为 0（中性），
        // 因此**不能用条件③的得分差**判俄语候选——0 分会无条件压过 CJK 负分。
        // 西里尔方向单独决策：次候选是西里尔成段时才可能切换；主候选是中文成段（≥ 门槛）时不切换，
        // 防止「中文界面里夹一个俄语词」的截图被俄语候选整段替换掉中文。
        var secondaryCyrillic = IsCyrillicDominant(secondary);
        var primaryCyrillic = IsCyrillicDominant(primary);
        if (secondaryCyrillic)
        {
            // ⑤：西里尔字母不可能由非西里尔脚本引擎凭空产出，俄语候选是「en/zh 引擎把俄语读成形近拉丁乱码」的解脱路径
            return !primaryCyrillic && p.Cjk < MinSubstantialChars;
        }

        if (primaryCyrillic)
        {
            // ④：主候选是正确俄语时，纯拉丁次候选大概率是形近字乱码（г→r、р→p、о→0），不得推翻
            return false;
        }

        return Score(secondary) - Score(primary) > Epsilon // ③
               || IsScriptConflictEscape(primary, secondary); // ③ 的逃生口豁免分支（14.3.12.8）
    }

    /// <summary>
    /// 脚本冲突逃生口（14.3.12.8）：条件①②已通过的前提下，免除条件③的 0.15 领先要求。
    /// 结构签名 =「主候选拉丁为主、混入 CJK 杂质（E1）」+「次候选纯拉丁成段（E2）」——
    /// 主候选文本已被判为拉丁方向（得分过 <see cref="EscapeScoreThreshold"/>）却带 ≥ <see cref="EscapeMinCjkChars"/> 个 CJK，
    /// 正是 zh 引擎误读拉丁文本的形态；领先幅度随图像渲染不可靠（同内容族 0.358 vs 0.077），结构性特征才可靠。
    /// 依据与「把 Epsilon 降到 0.05」「拉丁词平均词长」两替代方案均被探针实测否决的结论（见需求文档 14.3.12.8）。
    /// </summary>
    private static bool IsScriptConflictEscape(string? primary, string? secondary)
    {
        // E1：主候选整文已过「拉丁方向」线，却混入 ≥ 2 个 CJK（拉丁为主的杂质）
        var p = Count(primary);
        if (p.Cjk < EscapeMinCjkChars || ScoreOf(p) <= EscapeScoreThreshold)
        {
            return false;
        }

        // E2：次候选纯拉丁成段（无 CJK）且自身也过「拉丁方向」线
        var s = Count(secondary);
        return s.Cjk == 0 && ScoreOf(s) > EscapeScoreThreshold;
    }

    /// <summary>条件②：优先用词框总面积比较；面积缺省时回退 Content 字符数比例（旧行为，保持兼容）。</summary>
    private static bool HasEnoughCoverage(
        int secondaryContent, int primaryContent, double secondaryArea, double primaryArea) =>
        secondaryArea > 0 && primaryArea > 0
            ? secondaryArea >= primaryArea * MinAreaCoverageRatio
            : secondaryContent >= primaryContent * MinCoverageRatio;

    /// <summary>识别文本的内容字符数（Content = 有词结构的拉丁字符 + 孤立字母 + CJK），双跑决策日志用（不含内容本身）。</summary>
    public static int ContentChars(string? text) => Count(text).Content;

    /// <summary>
    /// 双跑决策的命中条件描述（日志用，不含识别内容）：
    /// 返回「全部条件命中」或第一个未命中的条件，让「为什么保持 / 为什么切换」能直接从日志读出。
    /// </summary>
    public static string DescribeDecision(
        string? primary, string? secondary, double secondaryBoxArea, double primaryBoxArea)
    {
        var s = Count(secondary);
        if (s.Substantial < MinSubstantialChars)
        {
            return "条件①未命中（候选无成段文字特征）";
        }

        var p = Count(primary);
        if (!HasEnoughCoverage(s.Content, p.Content, secondaryBoxArea, primaryBoxArea))
        {
            return secondaryBoxArea > 0 && primaryBoxArea > 0
                ? "条件②未命中（候选词框面积不足）"
                : "条件②未命中（候选字符数不足）";
        }

        // 与 ShouldPreferSecondary 的西里尔分支一一对应（含「俄语候选不得用得分差翻盘」）
        var secondaryCyrillic = IsCyrillicDominant(secondary);
        var primaryCyrillic = IsCyrillicDominant(primary);
        if (secondaryCyrillic)
        {
            return !primaryCyrillic && p.Cjk < MinSubstantialChars
                ? "全部条件命中（⑤ 次候选为西里尔成段）"
                : "条件⑤未命中（主候选已是中文成段，保持主候选）";
        }

        if (primaryCyrillic)
        {
            return "条件④命中（主候选为西里尔成段，候选是拉丁形近字乱码）";
        }

        if (Score(secondary) - Score(primary) > Epsilon)
        {
            return "全部条件命中";
        }

        return IsScriptConflictEscape(primary, secondary)
            ? "全部条件命中（③ 经脚本冲突逃生口豁免：主候选拉丁为主混入 CJK）"
            : "条件③未命中（得分接近）";
    }

    /// <summary>
    /// 字符统计（内部）。Substantial = 有词结构的拉丁字符 + CJK + 西里尔；Content = 两者 + 孤立字母。
    /// 西里尔计入成段/内容量：俄语识别正确时若不计入，会因「Substantial=0」被条件①直接否掉，
    /// 双跑永远选不到俄语候选（2026-11-09 修复）。
    /// </summary>
    private readonly record struct ScriptStats(
        int WordChars, int LoneLetters, int AsciiPunct, int Cjk, int Cyrillic, int Total)
    {
        public int Substantial => WordChars + Cjk + Cyrillic;
        public int Content => WordChars + LoneLetters + Cjk + Cyrillic;
    }

    private static ScriptStats Count(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return default;
        }

        int wordChars = 0, loneLetters = 0, asciiPunct = 0, cjk = 0, cyrillic = 0, total = 0;
        var inWord = false;

        foreach (var ch in text)
        {
            if (char.IsWhiteSpace(ch))
            {
                inWord = false; // 词边界
                continue;
            }

            total++;
            if (IsCjk(ch))
            {
                cjk++;
                inWord = false;
            }
            else if ((ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z'))
            {
                if (inWord)
                {
                    wordChars++;
                }
                else
                {
                    loneLetters++;
                    inWord = true;
                }
            }
            else if (ch is >= '\u0400' and <= '\u04FF' && char.IsLetter(ch))
            {
                // 西里尔（俄语等）：既非拉丁也非 CJK，单独计数（2026-11-09）
                cyrillic++;
                inWord = false;
            }
            else
            {
                inWord = false;
                if (ch is >= '!' and <= '/' or >= ':' and <= '@' or >= '[' and <= '`' or >= '{' and <= '~')
                {
                    asciiPunct++;
                }
                // 其余（数字、符号等）计入 Total 但权重为 0：数字保持中性
            }
        }

        return new ScriptStats(wordChars, loneLetters, asciiPunct, cjk, cyrillic, total);
    }

    /// <summary>CJK 判定：汉字（含扩展 A/兼容区）、假名、谚文、CJK 标点与全角形式。</summary>
    private static bool IsCjk(char ch) =>
        ch is >= '\u2E80' and <= '\u9FFF'   // 部首补充 ~ 统一表意文字（含 CJK 标点、假名、注音、谚文兼容、扩展 A）
        or >= '\uAC00' and <= '\uD7AF'      // 谚文音节
        or >= '\uF900' and <= '\uFAFF'      // 兼容表意文字
        or >= '\uFF00' and <= '\uFFEF';     // 全角形式与半角片假名
}
