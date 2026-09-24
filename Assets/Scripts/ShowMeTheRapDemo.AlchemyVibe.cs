using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private AlchemyVibeResult ApplyAlchemyVibeSfx(ref AudioClip mixClip,
        MixAnalysisResult analysis, string mixId, int capturedDose,
        bool[] capturedIngredients)
    {
        var result = AlchemyVibeSystem.Evaluate(
            AlchemyVibeSystem.DefaultBaseDrugId, capturedDose,
            capturedIngredients, unlockedAlteredExclusiveSfxIds, mixId);

        if (Application.isEditor || Debug.isDebugBuild)
            Debug.Log(AlchemyVibeSystem.BuildDebugReport(result));

        var selected = result.selectedSfx;
        var selectedClip = selected?.LoadClip();
        if (selected == null || selectedClip == null || mixClip == null)
        {
            if (selected != null && selectedClip == null)
                Debug.LogWarning("[Alchemy] Missing SFX audio: " +
                    selected.resourcePath);
            return result;
        }

        var insertSeconds = Mathf.Clamp(mixClip.length * .52f, .1f,
            Mathf.Max(.1f, mixClip.length - .1f));
        var rendered = AudioMixProcessor.InsertOneShot(mixClip, selectedClip,
            insertSeconds, .58f);
        if (rendered == null || rendered == mixClip) return result;

        DestroyTransientAlchemyClip(mixClip);
        mixClip = rendered;
        if (analysis != null)
        {
            if (!analysis.effects.Contains(selected.displayName))
                analysis.effects.Add(selected.displayName);
            if (!analysis.resultTags.Contains("alchemy-sfx"))
                analysis.resultTags.Add("alchemy-sfx");
            if (!analysis.resultTags.Contains(selected.id))
                analysis.resultTags.Add(selected.id);
        }
        return result;
    }

    private bool FinalizeAlchemyVibeSfx(AlchemyVibeResult result,
        MusicFileData completedSong)
    {
        if (result?.selectedSfx == null || completedSong == null) return false;
        completedSong.alchemySfxAppliedId = result.selectedSfx.id;
        if (!result.selectedWasLocked ||
            !UnlockAlteredExclusiveSfx(result.selectedSfx.id)) return false;

        completedSong.alchemySfxDiscoveredId = result.selectedSfx.id;
        alteredExclusiveSfxNoticeId = result.selectedSfx.id;
        alteredExclusiveSfxNoticeUntil = Time.unscaledTime + 5.2f;
        SaveCareerProgressImmediately();
        return true;
    }
}
