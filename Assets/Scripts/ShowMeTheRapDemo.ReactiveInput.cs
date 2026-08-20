using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private sealed class ReactiveInputFxState
    {
        public float changedAt = -10f;
        public bool deleting;
        public char glyph;
        public int cursorIndex;
    }

    private readonly Dictionary<string, ReactiveInputFxState>
        reactiveInputFxStates = new Dictionary<string, ReactiveInputFxState>();

    private void DrawReactiveInputFx(string controlName, Rect rect,
        GUIStyle inputStyle, string previousValue, string currentValue,
        EventType inputEventType, char inputEventCharacter, Color accent,
        bool rhymeHit = false)
    {
        previousValue = previousValue ?? string.Empty;
        currentValue = currentValue ?? string.Empty;
        if (!reactiveInputFxStates.TryGetValue(controlName, out var state))
        {
            state = new ReactiveInputFxState();
            reactiveInputFxStates[controlName] = state;
        }

        if (!string.Equals(previousValue, currentValue,
                StringComparison.Ordinal))
        {
            state.changedAt = Time.unscaledTime;
            state.deleting = currentValue.Length < previousValue.Length;
            state.cursorIndex = ReactiveInputChangedIndex(previousValue,
                currentValue, state.deleting);
            state.glyph = ReactiveInputChangedGlyph(previousValue,
                currentValue, state.cursorIndex, state.deleting,
                inputEventCharacter);
            PlayFreestyleInputCharacter(previousValue, currentValue,
                inputEventType, inputEventCharacter);
        }

        if (Event.current.type != EventType.Repaint) return;

        var focused = GUI.GetNameOfFocusedControl() == controlName;
        var elapsed = Time.unscaledTime - state.changedAt;
        if (!focused && elapsed > .78f && !rhymeHit) return;

        var savedColor = GUI.color;
        if (rhymeHit)
            DrawReactiveInputFrame(rect, beatRose, .58f, 2f);

        if (elapsed >= 0f && elapsed <= .20f)
        {
            var progress = Mathf.Clamp01(elapsed / .20f);
            var strength = 1f - progress;
            var pulseColor = state.deleting
                ? new Color(1f, .24f, .42f)
                : accent;
            DrawReactiveInputFrame(rect, pulseColor,
                .18f + strength * .62f, rect.height < 34f ? 1f : 2f);

            var cursor = ReactiveInputCursorPosition(rect, inputStyle,
                currentValue, state.cursorIndex);
            var scanWidth = Mathf.Lerp(6f, rect.width * .46f, progress);
            var scanHeight = rect.height < 34f ? 1f : 2f;
            GUI.color = new Color(pulseColor.r, pulseColor.g, pulseColor.b,
                strength * .72f);
            GUI.DrawTexture(new Rect(
                Mathf.Clamp(cursor.x - scanWidth, rect.x + 2f,
                    rect.xMax - scanWidth * 2f - 2f),
                Mathf.Clamp(cursor.y - scanHeight * .5f, rect.y + 2f,
                    rect.yMax - scanHeight - 2f),
                Mathf.Min(scanWidth * 2f, rect.width - 4f), scanHeight),
                whiteTexture);

            if (rect.height >= 34f)
            {
                var ringSize = Mathf.Lerp(7f, 29f, progress);
                DrawReactiveInputRing(cursor, ringSize, pulseColor,
                    strength * .82f);
                if (!state.deleting && state.glyph != '\0' &&
                    !char.IsControl(state.glyph))
                    DrawReactiveInputGhost(cursor, state.glyph, inputStyle,
                        pulseColor, strength);
            }
        }

        // After the player pauses, briefly settle the field like a CRT line
        // locking back onto its horizontal sync.
        if (focused && currentValue.Length > 0 &&
            elapsed >= .50f && elapsed <= .76f)
        {
            var lockProgress = Mathf.Clamp01((elapsed - .50f) / .26f);
            var lockAlpha = Mathf.Sin(lockProgress * Mathf.PI) * .34f;
            DrawReactiveInputFrame(rect, accent, lockAlpha, 1f);
        }
        GUI.color = savedColor;
    }

    private static int ReactiveInputChangedIndex(string previousValue,
        string currentValue, bool deleting)
    {
        var shared = Mathf.Min(previousValue.Length, currentValue.Length);
        var changedAt = 0;
        while (changedAt < shared &&
               previousValue[changedAt] == currentValue[changedAt])
            changedAt++;
        if (deleting) return Mathf.Clamp(changedAt, 0, currentValue.Length);
        return Mathf.Clamp(changedAt + Mathf.Max(1,
            currentValue.Length - previousValue.Length), 0,
            currentValue.Length);
    }

    private static char ReactiveInputChangedGlyph(string previousValue,
        string currentValue, int cursorIndex, bool deleting,
        char inputEventCharacter)
    {
        if (!deleting && inputEventCharacter != '\0' &&
            !char.IsControl(inputEventCharacter))
            return inputEventCharacter;
        if (deleting)
        {
            if (previousValue.Length == 0) return '\0';
            return previousValue[Mathf.Clamp(cursorIndex, 0,
                previousValue.Length - 1)];
        }
        if (currentValue.Length == 0) return '\0';
        return currentValue[Mathf.Clamp(cursorIndex - 1, 0,
            currentValue.Length - 1)];
    }

    private static Vector2 ReactiveInputCursorPosition(Rect rect,
        GUIStyle style, string value, int cursorIndex)
    {
        var content = new GUIContent(value ?? string.Empty);
        var index = Mathf.Clamp(cursorIndex, 0, content.text.Length);
        var cursor = style.GetCursorPixelPosition(rect, content, index);
        cursor.x = Mathf.Clamp(cursor.x, rect.x + 3f, rect.xMax - 3f);
        cursor.y = Mathf.Clamp(cursor.y + style.lineHeight * .5f,
            rect.y + 3f, rect.yMax - 3f);
        return cursor;
    }

    private void DrawReactiveInputFrame(Rect rect, Color color,
        float alpha, float thickness)
    {
        if (alpha <= 0f) return;
        GUI.color = new Color(color.r, color.g, color.b, alpha);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness,
            rect.width, thickness), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y,
            thickness, rect.height), whiteTexture);
    }

    private void DrawReactiveInputRing(Vector2 center, float size,
        Color color, float alpha)
    {
        var half = size * .5f;
        GUI.color = new Color(color.r, color.g, color.b, alpha);
        GUI.DrawTexture(new Rect(center.x - half, center.y - half,
            size, 1f), whiteTexture);
        GUI.DrawTexture(new Rect(center.x - half, center.y + half,
            size, 1f), whiteTexture);
        GUI.DrawTexture(new Rect(center.x - half, center.y - half,
            1f, size), whiteTexture);
        GUI.DrawTexture(new Rect(center.x + half, center.y - half,
            1f, size), whiteTexture);
    }

    private void DrawReactiveInputGhost(Vector2 cursor, char glyph,
        GUIStyle inputStyle, Color color, float alpha)
    {
        var ghostStyle = new GUIStyle(inputStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(),
            margin = new RectOffset(),
            normal = { background = null, textColor = Color.white }
        };
        var size = Mathf.Max(18f, inputStyle.fontSize + 8f);
        GUI.color = new Color(color.r, color.g, color.b, alpha * .72f);
        GUI.Label(new Rect(cursor.x - size * .72f,
            cursor.y - size * .5f, size, size), glyph.ToString(), ghostStyle);
    }
}
