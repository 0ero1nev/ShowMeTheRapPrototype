using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private void DrawOpeningSequenceDebugLauncher()
    {
        var rect = new Rect(816f, 192f, 220f, 42f);
        var hovered = rect.Contains(Event.current.mousePosition);
        DrawTitleCutPanel(rect, hovered
            ? new Color(.30f, .12f, .48f, .98f)
            : new Color(.045f, .018f, .065f, .96f));
        DrawTitlePixelRect(new Rect(rect.x + 10f, rect.y,
            rect.width - 20f, 3f), hovered ? acid : beatLavender);
        var style = new GUIStyle(phoneButtonLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 14,
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = hovered ? Color.white : beatLavender;
        GUI.color = Color.white;
        GUI.Label(rect, SettingsText("重播开头动画", "REPLAY OPENING"),
            style);
        if (hovered) UseHandCursor(rect);
        if (UiButton(rect, GUIContent.none, GUIStyle.none))
            ReplayOpeningSequenceForCapture();
        GUI.color = Color.white;
    }

    private void ReplayOpeningSequenceForCapture()
    {
        var sequence = OpeningSequence.GetOrCreate(gameObject);
        if (sequence.IsPlaying) return;
        sequence.Play(() => status = SettingsText(
            "开头动画重播完成", "OPENING REPLAY COMPLETE"));
    }

    private void DrawOpeningSequenceOverlay()
    {
        var sequence = GetComponent<OpeningSequence>();
        if (sequence != null && sequence.IsPlaying)
            sequence.DrawOverlay();
    }

}
