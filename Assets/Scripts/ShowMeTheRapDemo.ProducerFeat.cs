using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const string ProducerFeatBeatFileName = "FEAT - BASEMENT CHROME (TASK BEAT).wav";
    private const string ProducerFeatBeatChineseName = "地下室镀铬";
    private string ProducerFeatBeatDisplayName =>
        FindMusicFile(MusicFileProvenancePolicy.ProducerFeatBeatId)?.displayName ?? ProducerFeatBeatFileName;

    private void NotifyProducerFeatBeatAdded()
    {
        var file = FindMusicFile(MusicFileProvenancePolicy.ProducerFeatBeatId);
        if (file?.clip == null)
        {
            status = SettingsText("FEAT 任务已接下，但 Beat 暂未加载，请重新打开任务。",
                "FEAT ACCEPTED, BUT THE BEAT IS UNAVAILABLE. REOPEN THE TASK TO RETRY.");
            return;
        }
        // Keep the actual archive filename intact, including its extension.
        // A custom renamed file must not be relabelled as the stock beat.
        var title = file.displayName == ProducerFeatBeatFileName ? " · " + ProducerFeatBeatChineseName : "";
        studioToast = SettingsText(
            $"Beat 已加入档案{title}\n{file.displayName}\n新设备：音效器 · 音效商店已解锁\n桌面新增：音效器 · Beat 位于 Mixer",
            $"BEAT ADDED TO ARCHIVE{title}\n{file.displayName}\nNEW DEVICE: SFX SAMPLER · SFX STORE UNLOCKED\nON DESK: SFX SAMPLER · BEAT IN MIXER");
        studioToastUntil = Time.unscaledTime + 6f;
        status = studioToast;
    }

    private void EnsureProducerFeatTaskBeat()
    {
        if (!producerContactAccepted && !producerCollabActive &&
            !producerFeatStoryComplete) return;
        var file = FindMusicFile(MusicFileProvenancePolicy.ProducerFeatBeatId);
        if (file != null && file.clip != null) return;
        if (producerFeatBeatClip == null)
            producerFeatBeatClip = Resources.Load<AudioClip>(
                "Audio/Feat/BasementChromeFeat60");
        if (producerFeatBeatClip == null) return;
        var added = file == null;
        if (added)
        {
            file = new MusicFileData
            {
                id = MusicFileProvenancePolicy.ProducerFeatBeatId,
                displayName = ProducerFeatBeatFileName,
                type = MusicFileType.Beat,
                bpm = 146f,
                energy = 82f,
                chaos = 18f,
                darkness = 68f,
                aggression = 76f,
                tags = new List<string> { "beat", "feat", "task" }
            };
            firstChapterMusicLibrary.Insert(0, file);
        }
        file.clip = producerFeatBeatClip;
        MixGeneticsSystem.EnsureSeedGenes(file);
        if (added) SaveFirstChapterMusicLibrary();
    }

    private bool IsTaskReleaseRoute()
    {
        return releaseRouteSelection == 0 ||
               (releaseRouteSelection < 0 && !freeSessionMode);
    }

    private bool MeetsProducerFeatBeatRequirement(MusicFileData master)
    {
        return MusicFileProvenancePolicy.CanSubmit(IsTaskReleaseRoute(),
            producerCollabActive ? MusicFileProvenancePolicy.ProducerFeatBeatId : null,
            master, FindMusicFile);
    }

    private string ProducerFeatMissingBeatMessage()
    {
        return SettingsText(
            "无法提交：成品未包含 FEAT 任务 Beat。只需在 Mixer 使用 BASEMENT CHROME 并保存成品；无需歌词或录音，二次混音也可以。",
            "CANNOT SUBMIT: FEAT TASK BEAT MISSING. USE BASEMENT CHROME IN THE MIXER AND SAVE A MASTER. LYRICS AND RECORDING ARE OPTIONAL; NESTED MIXES COUNT.");
    }

    private bool MusicFileUsesSfx(MusicFileData master)
    {
        if (master == null) return false;
        var pending = new Stack<MusicFileData>();
        var visited = new HashSet<string>();
        pending.Push(master);
        while (pending.Count > 0)
        {
            var file = pending.Pop();
            if (file == null) continue;
            var identity = string.IsNullOrWhiteSpace(file.id)
                ? file.GetHashCode().ToString() : file.id;
            if (!visited.Add(identity)) continue;
            if (file.type == MusicFileType.SFX ||
                file.tags != null && file.tags.Contains("inserted-sfx"))
                return true;
            if (file.parentIds != null)
                foreach (var id in file.parentIds)
                    pending.Push(FindMusicFile(id));
            if (file.sourceFileIds != null)
                foreach (var id in file.sourceFileIds)
                    pending.Push(FindMusicFile(id));
        }
        return false;
    }

    private string ProducerFeatReleaseCommentText()
    {
        if (!producerCollabSucceeded)
            return SettingsText(
                "我发给你的是 Beat，不是对手。\n\n你为什么整首都在跟它打架？",
                "I SENT YOU A BEAT, NOT AN OPPONENT.\n\nWHY DID YOU SPEND THE WHOLE TRACK FIGHTING IT?");
        if (producerCollabUsedSfx)
            return SettingsText(
                "你没被我的 Beat 甩下去。\n\n而且那个声音放得不错。\n至少你没把我给你的东西当玩具。\n\n趁我没反悔，合作费已转。",
                "YOU STAYED ON MY BEAT.\n\nAND THAT SOUND LANDED WELL.\nAT LEAST YOU DIDN'T TREAT WHAT I GAVE YOU LIKE A TOY.\n\nSENDING THE SPLIT BEFORE I CHANGE MY MIND.");
        return SettingsText(
            "你用了我给的 Beat，版本收到了。\n\n合作费已转。",
            "YOU USED THE BEAT I SENT. MASTER RECEIVED.\n\nTHE COLLAB FEE IS ON ITS WAY.");
    }

    private string ProducerFeatFollowUpText()
    {
        if (producerCollabUsedSfx)
            return SettingsText(
                "成品听完了。\n\nBasement Chrome 还在，你放的那个声音也没抢戏。\n\n合作费已经转了。下次有合适的 Beat，我再找你。",
                "HEARD THE MASTER.\n\nBASEMENT CHROME IS STILL INTACT, AND THAT SOUND DIDN'T GET IN THE WAY.\n\nTHE COLLAB FEE IS PAID. I'LL CALL WHEN I HAVE ANOTHER BEAT FOR YOU.");
        return SettingsText(
            "成品听完了。\n\nBeat 没弄丢，版本我收了。\n\n合作费已经转了。下次有合适的 Beat，我再找你。",
            "HEARD THE MASTER.\n\nYOU KEPT THE BEAT INTACT. I'VE GOT THE VERSION.\n\nTHE COLLAB FEE IS PAID. I'LL CALL WHEN I HAVE ANOTHER BEAT FOR YOU.");
    }

    private string ProducerFeatDeliveredStatusText()
    {
        return SettingsText(
            $"FEAT 已交付\n任务奖励 // ¥{ProducerFeatTaskRewardCash}",
            $"FEAT DELIVERED\nTASK REWARD // ¥{ProducerFeatTaskRewardCash}");
    }

    private string[] ProducerFeatRequirementLines()
    {
        return new[]
        {
            "✓ " + SettingsText("成品已完成并交付",
                "MASTER COMPLETED AND DELIVERED"),
            "✓ " + SettingsText("成品包含 BASEMENT CHROME",
                "MASTER CONTAINS BASEMENT CHROME"),
            "• " + SettingsText(producerCollabUsedSfx
                    ? "可选项：使用了音效器音效"
                    : "可选项：未使用音效器，不影响任务",
                producerCollabUsedSfx
                    ? "OPTIONAL: SFX SAMPLER USED"
                    : "OPTIONAL: NO SFX USED; TASK UNAFFECTED"),
            "• " + SettingsText("歌词、录音与等级不参与判定",
                "LYRICS, RECORDING, AND GRADE ARE NOT JUDGED")
        };
    }

    private void DrawProducerFeatResultCard(Rect card)
    {
        DrawPhoneInsetPanel(card, new Color(.040f, .055f, .043f),
            false, false);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(card.x + 4f, card.y + 4f, 3f,
            card.height - 8f), whiteTexture);
        var titleStyle = new GUIStyle(phoneContactNameStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            clipping = TextClipping.Clip
        };
        GUI.color = beatIce;
        GUI.Label(new Rect(card.x + 16f, card.y + 8f,
                card.width - 32f, 22f),
            SettingsText("任务结算 // FEAT", "JOB RESULT // FEAT"),
            titleStyle);
        GUI.color = acid;
        GUI.Label(new Rect(card.x + 16f, card.y + 32f, 120f, 25f),
            $"¥{ProducerFeatTaskRewardCash}", titleStyle);
        GUI.color = beatLavender;
        GUI.Label(new Rect(card.x + 138f, card.y + 33f,
                card.width - 154f, 22f),
            SettingsText("任务奖励已到账", "JOB REWARD PAID"),
            phoneNavStyle);
        GUI.color = new Color(.26f, .18f, .31f);
        GUI.DrawTexture(new Rect(card.x + 14f, card.y + 58f,
            card.width - 28f, 1f), whiteTexture);
        DrawMissionResultRequirementLines(card,
            ProducerFeatRequirementLines());
    }
}
