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
        studioToast = SettingsText($"Beat 已加入档案{title}\n{file.displayName}\n位置：Mixer / BEAT",
            $"BEAT ADDED TO ARCHIVE{title}\n{file.displayName}\nLOCATION: MIXER / BEAT");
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
            "无法提交：成品未包含 FEAT 任务 Beat。请在 Mixer 加入 BASEMENT CHROME 后重新混音；二次混音也可以。",
            "CANNOT SUBMIT: FEAT TASK BEAT MISSING. ADD BASEMENT CHROME IN THE MIXER AND REMIX. NESTED MIXES COUNT.");
    }
}
