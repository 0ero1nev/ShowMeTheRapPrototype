using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private string LocalizedStillAlivePhrase(string theme, string phase,
        string type, int index, string english)
    {
        if (UsesEnglishContent() || theme == null || !IsStillAliveDirection(theme))
            return english;

        string[] phrases = null;
        switch (theme + "/" + phase + "/" + type)
        {
            case "underground/problem/opening": phrases = new[] { "从这间地下室", "没人知道这个地方", "他们忘了我们的名字", "在地下深处" }; break;
            case "underground/problem/action": phrases = new[] { "我们继续制造声响", "我们还在创作", "我们重新搭起来", "我们写下自己的故事" }; break;
            case "underground/problem/ending": phrases = new[] { "他们终会听见", "我们还在这里", "这还不是结局", "记住我们的名字" }; break;
            case "underground/action/opening": phrases = new[] { "在这间破旧房里", "没有聚光灯", "藏在城市角落", "回到阴影之中" }; break;
            case "underground/action/action": phrases = new[] { "我继续干活", "我做自己的音乐", "我熬过整个夜晚", "我从一无所有开始" }; break;
            case "underground/action/ending": phrases = new[] { "总有一天他们会知道", "我的声音越来越响", "我们不会消失", "这个地方会活下去" }; break;
            case "underground/resolve/opening": phrases = new[] { "一夜又一夜", "停电的时候", "即使台下没人", "穿过灰尘和寂静" }; break;
            case "underground/resolve/action": phrases = new[] { "我们让磁带继续转", "我们守住这声音", "我们把怀疑甩在身后", "我们把疼痛变成节奏" }; break;
            case "underground/resolve/ending": phrases = new[] { "信号依然活着", "我们拒绝褪色", "我们的根扎得很稳", "这房间仍在震动" }; break;
            case "underground/punchline/opening": phrases = new[] { "记住这间地下室", "当他们说我们完了", "说出 UNDERGO 的名字", "从他们遗忘的地方" }; break;
            case "underground/punchline/action": phrases = new[] { "我们让沉默变得响亮", "我们让整间房重新醒来", "我们把它刻进历史", "我们让全城听见" }; break;
            case "underground/punchline/ending": phrases = new[] { "这才刚刚开始", "UNDERGO 还活着", "记住我们的名字", "我们依然活着" }; break;

            case "comeback/problem/opening": phrases = new[] { "曾经这里挤满了人", "人群散去以后", "他们把我们丢在灰里", "当灯光熄灭" }; break;
            case "comeback/problem/action": phrases = new[] { "我们数过每一次失败", "我们看着数字往下掉", "我们差点弄丢这声音", "我们站在废墟旁边" }; break;
            case "comeback/problem/ending": phrases = new[] { "但火星还没有灭", "但梦想还在身边", "但我们还留着一支麦", "但我们从没说再见" }; break;
            case "comeback/action/opening": phrases = new[] { "现在把卷帘门拉起", "一块一块拼回来", "每录下一次新 Take", "从零开始" }; break;
            case "comeback/action/action": phrases = new[] { "重建这个厂牌", "把音箱重新搬回来", "把队伍重新聚起来", "把失败变成燃料" }; break;
            case "comeback/action/ending": phrases = new[] { "反击从这里开始", "这房间再次醒来", "今晚名字重新出现", "未来从这里开始" }; break;
            case "comeback/resolve/opening": phrases = new[] { "一步接一步", "每晚都更响一点", "当整座城看着", "当老听众再次回来" }; break;
            case "comeback/resolve/action": phrases = new[] { "跨过那些怀疑", "接住留下的传承", "让整条街动起来", "证明这一切值得" }; break;
            case "comeback/resolve/ending": phrases = new[] { "没人能抹掉我们", "这股势头不会停", "他们会认出这名字", "我们比从前更强" }; break;
            case "comeback/punchline/opening": phrases = new[] { "把它写在天际线上", "告诉每个正在听的人", "让 UNDERGO 亮起来", "当他们问谁回来了" }; break;
            case "comeback/punchline/action": phrases = new[] { "我们接手下个篇章", "我们重新站回位置", "把生存变成胜利", "让整座城重新记住" }; break;
            case "comeback/punchline/ending": phrases = new[] { "这个厂牌还没完", "这是我们的回归", "记住我们的名字", "我们依然活着" }; break;

            case "desperate/problem/opening": phrases = new[] { "房租明天到期", "最后一盏灯忽明忽暗", "抽屉里一分钱也没有", "房里只剩一支麦" }; break;
            case "desperate/problem/action": phrases = new[] { "我们数着还剩下什么", "墙壁像在不断逼近", "今晚押上一切", "我们面对最后通牒" }; break;
            case "desperate/problem/ending": phrases = new[] { "已经什么都不剩", "这可能就是结局", "时间快用完了", "我们只有这一次" }; break;
            case "desperate/action/opening": phrases = new[] { "在门关上之前", "拿着最后二十块", "在最后一个夜晚", "房东又打来电话" }; break;
            case "desperate/action/action": phrases = new[] { "我按下录音", "我们把钱全花在声音上", "我把恐惧录进磁带", "我们做最后一首歌" }; break;
            case "desperate/action/ending": phrases = new[] { "让每一秒都算数", "一点余力也不留", "把所有真话说出来", "把慌乱烧成火" }; break;
            case "desperate/resolve/opening": phrases = new[] { "就算双手发抖", "当房间越来越窄", "当一切都押在这里", "就算没人再回来" }; break;
            case "desperate/resolve/action": phrases = new[] { "我让声音保持平稳", "我们一起守住底线", "我顶着压力继续唱", "我们拒绝安静" }; break;
            case "desperate/resolve/ending": phrases = new[] { "我不会浪费这次机会", "我们不会消失", "恐惧会变成燃料", "沉默赢不了" }; break;
            case "desperate/punchline/opening": phrases = new[] { "如果这是最后一首歌", "当最后一盏灯熄灭", "告诉他们这里发生过什么", "只剩最后一口气" }; break;
            case "desperate/punchline/action": phrases = new[] { "我们向整座城呐喊", "我把名字留在磁带上", "我们让房间重新有心跳", "我们把结局扳回来" }; break;
            case "desperate/punchline/ending": phrases = new[] { "这还不是结局", "最后一击会命中", "记住我们的名字", "我们依然活着" }; break;
        }

        return phrases != null && index >= 0 && index < phrases.Length
            ? phrases[index] : english;
    }

    private static bool IsStillAliveDirection(string theme)
    {
        return theme == "underground" || theme == "comeback" ||
               theme == "desperate";
    }

    private string LocalizedLyricWildcard(string text)
    {
        if (UsesEnglishContent()) return text;
        switch (text)
        {
            case "My toaster knows my pain": return "我的烤面包机懂我的痛";
            case "I fight the purple chicken": return "我和紫色的鸡狠狠干了一架";
            case "the vending machine remembers us": return "自动售货机会记住我们";
            default: return text;
        }
    }

    private string LocalizedLyricTag(string tag)
    {
        if (UsesEnglishContent()) return string.IsNullOrWhiteSpace(tag) ? "RAW" : tag;
        switch (tag)
        {
            case "CORE": return "核心";
            case "REAL": return "真实";
            case "TURN": return "转折";
            case "WILD": return "野路";
            case "WEIRD": return "怪诞";
            case "DEEP": return "有画面";
            case "FUNNY": return "节目效果";
            case "ODD": return "离奇";
            case "UNDERGROUND": return "地下";
            case "DEFIANT": return "不服";
            case "COMEBACK": return "回归";
            case "RISE": return "上升";
            case "LEGACY": return "传承";
            case "ONE SHOT": return "孤注";
            case "PRESSURE": return "压力";
            case "RAW": return "原生";
            case "STORY": return "故事";
            case "ABSTRACT": return "抽象";
            case "PERSIST": return "坚持";
            case "WORK": return "努力";
            case "FIRE": return "热血";
            case "CHALLENGE": return "宣战";
            default: return string.IsNullOrWhiteSpace(tag) ? "原生" : tag;
        }
    }

    private string LyricPhraseTypeLabel(int phraseType)
    {
        if (phraseType == 0) return SettingsText("开头", "OPENING");
        if (phraseType == 1) return SettingsText("行动", "ACTION");
        return SettingsText("结尾", "END");
    }

    private string DisplayedLyricPhraseText(LyricPhrase phrase, int phraseType,
        int phraseIndex, int lineIndex)
    {
        if (phrase == null) return "";
        if (!string.IsNullOrWhiteSpace(phrase.english) ||
            !string.IsNullOrWhiteSpace(phrase.chinese))
            return UsesEnglishContent()
                ? (!string.IsNullOrWhiteSpace(phrase.english)
                    ? phrase.english : phrase.text)
                : (!string.IsNullOrWhiteSpace(phrase.chinese)
                    ? phrase.chinese : phrase.text);
        if (UsesEnglishContent() || lyricBuilderThemeBriefIndex != 0)
            return phrase.text;

        var direction = CurrentLyricDirection();
        var safeLine = Mathf.Clamp(lineIndex, 0, direction.verses.Length - 1);
        var verse = direction.verses[safeLine];
        var type = phraseType == 0 ? "opening" :
            phraseType == 1 ? "action" : "ending";
        var localized = LocalizedStillAlivePhrase(direction.id, verse.phase,
            type, phraseIndex, phrase.text);
        return LocalizedLyricWildcard(localized);
    }

    private void RefreshLyricBuilderLanguage()
    {
        if (!lyricBuilderInitialized || stillAliveLyricTheme == null) return;

        var directionId = CurrentLyricDirection().id;
        var activeBrief = Mathf.Clamp(lyricBuilderThemeBriefIndex,
            0, briefTitles.Length - 1);
        stillAliveLyricTheme = activeBrief == 0
            ? BuildStillAliveLyricTheme()
            : BuildTaskLyricTheme(activeBrief);
        lyricBuilderContentLanguage = EffectiveContentLanguageIndex();
        lyricBuilderDirectionIndex = 0;
        for (var index = 0; index < stillAliveLyricTheme.directions.Length; index++)
            if (stillAliveLyricTheme.directions[index].id == directionId)
                lyricBuilderDirectionIndex = index;

        lyricBuilderPolished = false;
        lyricBuilderAnalysis = null;
        for (var index = 0; index < lyricBuilderLines.Length; index++)
        {
            lyricBuilderLines[index].polishedLine = "";
            if (lyricBuilderLines[index].confirmed)
                lyricBuilderLines[index].rawLine = BuildRawLyricLine(index);
        }
        SyncLyricsFromBuilder();
        SetLyricBuilderBossFeedback(DirectionIntroFeedback(directionId));
        ResetLyricRushState();
    }
}
