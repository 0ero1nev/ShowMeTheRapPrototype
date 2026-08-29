using System;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private enum UiButtonTone
    {
        Neutral,
        Primary,
        Back
    }

    private AudioSource uiButtonSfxSource;
    private AudioClip uiButtonClickClip;
    private AudioClip uiButtonPrimaryClip;
    private float lastUiButtonSfxAt = -1f;
    private int uiButtonSfxVariation;

    private bool UiButton(Rect position, string text)
    {
        var clicked = GUI.Button(position, text);
        if (clicked) PlayUiButtonSfx(InferUiButtonTone(text));
        return clicked;
    }

    private bool UiButton(Rect position, Texture image)
    {
        var clicked = GUI.Button(position, image);
        if (clicked) PlayUiButtonSfx(UiButtonTone.Neutral);
        return clicked;
    }

    private bool UiButton(Rect position, GUIContent content)
    {
        var clicked = GUI.Button(position, content);
        if (clicked) PlayUiButtonSfx(InferUiButtonTone(content));
        return clicked;
    }

    private bool UiButton(Rect position, string text, GUIStyle style)
    {
        var clicked = GUI.Button(position, text, style);
        if (clicked) PlayUiButtonSfx(InferUiButtonTone(text));
        return clicked;
    }

    private bool UiButton(Rect position, Texture image, GUIStyle style)
    {
        var clicked = GUI.Button(position, image, style);
        if (clicked) PlayUiButtonSfx(UiButtonTone.Neutral);
        return clicked;
    }

    private bool UiButton(Rect position, GUIContent content, GUIStyle style)
    {
        var clicked = GUI.Button(position, content, style);
        if (clicked) PlayUiButtonSfx(InferUiButtonTone(content));
        return clicked;
    }

    private UiButtonTone InferUiButtonTone(GUIContent content)
    {
        if (content == null) return UiButtonTone.Neutral;
        return InferUiButtonTone((content.text ?? string.Empty) + " " +
                                 (content.tooltip ?? string.Empty));
    }

    private UiButtonTone InferUiButtonTone(string label)
    {
        var normalized = (label ?? string.Empty).ToUpperInvariant();
        if (ContainsAny(normalized,
                "BACK", "CANCEL", "CLOSE", "EXIT", "QUIT", "REMOVE",
                "DELETE", "CLEAR", "RETAKE", "STOP", "SKIP", "DISMISS",
                "返回", "取消", "关闭", "退出", "移除", "删除", "清空",
                "重录", "停止", "跳过", "拒绝"))
            return UiButtonTone.Back;

        if (ContainsAny(normalized,
                "CONFIRM", "CONTINUE", "NEXT", "START", "SAVE", "SUBMIT",
                "PUBLISH", "UPLOAD", "ACCEPT", "CREATE", "CLAIM", "DONE",
                "NEW GAME", "RECORD", "BUY", "USE ",
                "确认", "继续", "下一步", "开始", "保存", "提交", "发布",
                "上传", "接受", "创建", "领取", "完成", "新游戏", "录制",
                "购买", "使用"))
            return UiButtonTone.Primary;

        return UiButtonTone.Neutral;
    }

    private static bool ContainsAny(string value, params string[] tokens)
    {
        for (var index = 0; index < tokens.Length; index++)
            if (value.IndexOf(tokens[index], StringComparison.Ordinal) >= 0)
                return true;
        return false;
    }

    private void PlayUiButtonSfx(UiButtonTone tone)
    {
        // A modal can draw over another IMGUI surface. If both controls happen
        // to resolve the same mouse-up, keep the click transient singular.
        if (Time.unscaledTime - lastUiButtonSfxAt < .018f) return;

        EnsureUiButtonAudio();
        if (uiButtonSfxSource == null) return;

        var clip = tone == UiButtonTone.Primary
            ? uiButtonPrimaryClip ?? uiButtonClickClip
            : uiButtonClickClip ?? uiButtonPrimaryClip;
        if (clip == null) return;

        uiButtonSfxVariation = (uiButtonSfxVariation + 1) % 3;
        var variation = (uiButtonSfxVariation - 1) * .025f;
        uiButtonSfxSource.Stop();
        uiButtonSfxSource.pitch = tone == UiButtonTone.Primary
            ? .96f + variation
            : tone == UiButtonTone.Back
                ? .84f + variation
                : 1.02f + variation;
        uiButtonSfxSource.PlayOneShot(clip,
            tone == UiButtonTone.Primary ? .30f :
            tone == UiButtonTone.Back ? .18f : .22f);
        lastUiButtonSfxAt = Time.unscaledTime;
    }

    private void EnsureUiButtonAudio()
    {
        if (uiButtonSfxSource == null)
        {
            uiButtonSfxSource = gameObject.AddComponent<AudioSource>();
            uiButtonSfxSource.playOnAwake = false;
            uiButtonSfxSource.loop = false;
            uiButtonSfxSource.spatialBlend = 0f;
            uiButtonSfxSource.volume = 1f;
            uiButtonSfxSource.priority = 8;
            uiButtonSfxSource.ignoreListenerPause = true;
        }

        if (uiButtonClickClip == null)
            uiButtonClickClip = LoadBundledAudioClip(
                "Audio/UI/DialogueChoiceConfirm");
        if (uiButtonPrimaryClip == null)
            uiButtonPrimaryClip = LoadBundledAudioClip(
                "Audio/UI/StudioProductionFlowClick");
    }

    private void StopUiButtonSfxLayer()
    {
        if (uiButtonSfxSource != null)
            uiButtonSfxSource.Stop();
    }
}
