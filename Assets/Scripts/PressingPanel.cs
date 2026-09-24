using System;
using UnityEngine;

/// <summary>
/// A short, presentation-only vinyl pressing sequence. Album creation,
/// inventory and pricing remain owned by the record-store flow.
/// </summary>
public sealed class PressingPanel : IDisposable
{
    private const string MachineBodyResource = "UI/VinylPressMachineBody";
    private const string MachineHeadResource = "UI/VinylPressMachineHead";
    private const string HorizontalVinylResource =
        "UI/VinylRecordHorizontal";
    private const float InsertEndsAt = .7f;
    private const float ImpactAt = 1.05f;
    private const float PressEndsAt = 1.5f;
    private const float ReleaseEndsAt = 2.3f;
    private const float RevealEndsAt = 3.2f;

    private Texture2D labelTexture;
    private Texture2D machineBodyTexture;
    private Texture2D machineHeadTexture;
    private Texture2D horizontalVinylTexture;
    private string albumName = "UNTITLED";
    private Action pressImpactSound;
    private Action closed;
    private bool pressImpactSoundPlayed;
    private float openedAt;

    public bool IsOpen { get; private set; }

    public void Open(Texture2D albumCover = null, string title = null,
        Action onPressImpact = null, Action onClosed = null)
    {
        albumName = string.IsNullOrWhiteSpace(title)
            ? "UNTITLED" : title.Trim().ToUpperInvariant();
        pressImpactSound = onPressImpact;
        closed = onClosed;
        pressImpactSoundPlayed = false;
        openedAt = Time.unscaledTime;
        EnsureMachineTextures();
        BuildLabelTexture(albumCover);
        IsOpen = true;
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        pressImpactSound = null;
        var callback = closed;
        closed = null;
        callback?.Invoke();
    }

    public void Draw(Texture2D whiteTexture, GUIStyle titleStyle,
        GUIStyle bodyStyle, GUIStyle smallStyle, Color purple, Color acid)
    {
        if (!IsOpen) return;

        var elapsed = Mathf.Max(0f, Time.unscaledTime - openedAt);
        PlayPressImpactSound(elapsed);

        // Leave the active room visible so this reads as an in-game event,
        // not a detached loading screen.
        GUI.color = new Color(.004f, .002f, .010f, .66f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        GUI.color = Color.white;

        var machine = new Rect(130f, 42f, 920f, 568f);
        var shake = ImpactShake(elapsed);
        var previousMatrix = GUI.matrix;
        GUI.matrix = previousMatrix * Matrix4x4.Translate(
            new Vector3(shake.x, shake.y, 0f));

        DrawMachineBack(machine, whiteTexture, purple, acid);

        var insert = EaseOutCubic(Mathf.InverseLerp(0f,
            InsertEndsAt, elapsed));
        // The lower mold in the authored machine sprite is slightly right of
        // the frame's geometric centre because of its perspective. Land the
        // disc on that visual centre instead of the panel centre.
        var moldCenter = MachineMoldCenter(machine);
        var recordCenter = new Vector2(
            Mathf.Lerp(machine.x - 190f, moldCenter.x, insert),
            moldCenter.y);
        var reveal = Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(ReleaseEndsAt, RevealEndsAt, elapsed));
        // At press time the disc shares the same diameter as both circular
        // dies. It only grows after release for the finished-record reveal.
        var recordWidth = Mathf.Lerp(310f, 340f, reveal);
        var recordHeight = Mathf.Lerp(141f, 154f, reveal);
        var vinyl = new Rect(recordCenter.x - recordWidth * .5f,
            recordCenter.y - recordHeight * .5f,
            recordWidth, recordHeight);
        var labelReveal = Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(PressEndsAt + .08f,
                ReleaseEndsAt - .12f, elapsed));
        DrawVinyl(vinyl, labelReveal, acid);

        var headDrop = PressHeadDrop(elapsed);
        DrawMachineFront(machine, headDrop, elapsed, whiteTexture,
            purple, acid);
        GUI.matrix = previousMatrix;

        DrawCompletion(elapsed, whiteTexture, titleStyle, bodyStyle,
            purple, acid);
        HandleInput(elapsed);
        GUI.color = Color.white;
    }

    public void Dispose()
    {
        if (labelTexture != null)
            UnityEngine.Object.Destroy(labelTexture);
        labelTexture = null;
        pressImpactSound = null;
        closed = null;
    }

    private void DrawMachineBack(Rect machine,
        Texture2D whiteTexture, Color purple, Color acid)
    {
        EnsureMachineTextures();
        if (machineBodyTexture == null) return;

        // The authored sprite contains the worn casting, lower circular mold,
        // hydraulic towers, hoses, brackets, feet and fasteners as one object.
        var body = new Rect(machine.center.x - 330f, machine.y - 12f,
            660f, 612f);
        GUI.color = Color.white;
        GUI.DrawTexture(body, machineBodyTexture,
            ScaleMode.ScaleToFit, true);
    }

    private void DrawMachineFront(Rect machine, float headDrop,
        float elapsed, Texture2D whiteTexture, Color purple, Color acid)
    {
        EnsureMachineTextures();
        // Keep the platen clearly inside the press frame instead of letting it
        // dominate the entire machine. Its lower position is recalibrated so
        // the smaller sprite still meets the vinyl surface at impact.
        var moldCenter = MachineMoldCenter(machine);
        var headY = Mathf.Lerp(machine.y - 15f,
            // Compensate for transparent padding below the authored platen so
            // its visible metal edge closes exactly on the lower die.
            moldCenter.y - 283f, headDrop);
        var head = new Rect(moldCenter.x - 220f, headY,
            440f, 293f);
        GUI.color = Color.white;
        if (machineHeadTexture != null)
            GUI.DrawTexture(head, machineHeadTexture,
                ScaleMode.ScaleToFit, true);

        var impactAge = elapsed - ImpactAt;
        if (impactAge >= 0f && impactAge < .11f)
        {
            var alpha = 1f - impactAge / .11f;
            GUI.color = new Color(acid.r, acid.g, acid.b, alpha * .7f);
            GUI.DrawTexture(new Rect(moldCenter.x - 155f,
                moldCenter.y - 2f, 310f, 3f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawVinyl(Rect vinyl, float labelReveal, Color acid)
    {
        EnsureMachineTextures();
        GUI.color = Color.white;
        if (horizontalVinylTexture != null)
            GUI.DrawTexture(vinyl, horizontalVinylTexture,
                ScaleMode.StretchToFill, true);

        // The center artwork shares the record's shallow perspective, so it
        // reads as a label printed onto a disc lying on the mold.
        // Match the authored record sprite's recessed centre label. The disc
        // is viewed at a shallow angle, so the label needs a much flatter
        // ellipse than a circle simply stretched with the full vinyl rect.
        var labelWidth = vinyl.width * .31f;
        var labelHeight = vinyl.height * .285f;
        var label = new Rect(vinyl.center.x - labelWidth * .5f,
            vinyl.center.y - labelHeight * .5f - vinyl.height * .043f,
            labelWidth, labelHeight);
        if (labelTexture != null)
        {
            GUI.color = new Color(.24f, .12f, .28f, 1f - labelReveal);
            GUI.DrawTexture(label, labelTexture,
                ScaleMode.StretchToFill, true);
        }
        if (labelTexture != null && labelReveal > .001f)
        {
            GUI.color = new Color(1f, 1f, 1f, labelReveal);
            GUI.DrawTexture(label, labelTexture,
                ScaleMode.StretchToFill, true);
        }

        GUI.color = new Color(.018f, .014f, .021f, 1f);
        GUI.DrawTexture(new Rect(vinyl.center.x - 5f,
            vinyl.center.y - 2f - vinyl.height * .043f, 10f, 4f),
            Texture2D.whiteTexture);
        GUI.color = new Color(acid.r, acid.g, acid.b,
            labelReveal * .55f);
        GUI.DrawTexture(new Rect(vinyl.center.x - 1f,
            vinyl.center.y - 1f - vinyl.height * .043f, 2f, 1f),
            Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawCompletion(float elapsed, Texture2D whiteTexture,
        GUIStyle titleStyle, GUIStyle bodyStyle, Color purple, Color acid)
    {
        var alpha = Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(ReleaseEndsAt, RevealEndsAt, elapsed));
        if (alpha <= .001f) return;

        var completeStyle = new GUIStyle(titleStyle)
        {
            fontSize = 25,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        completeStyle.normal.textColor = new Color(
            acid.r, acid.g, acid.b, alpha);
        GUI.Label(new Rect(310f, 610f, 560f, 40f),
            "PRESSING COMPLETE", completeStyle);

        var albumStyle = new GUIStyle(bodyStyle)
        {
            fontSize = 15,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            padding = new RectOffset(0, 0, 0, 0)
        };
        albumStyle.normal.textColor = new Color(1f, 1f, 1f, alpha);
        GUI.Label(new Rect(340f, 648f, 500f, 30f), albumName, albumStyle);

        if (elapsed < RevealEndsAt) return;

        var collect = new Rect(465f, 690f, 250f, 48f);
        var hovered = collect.Contains(Event.current.mousePosition);
        GUI.color = hovered ? new Color(.78f, 1f, .26f) : acid;
        GUI.DrawTexture(collect, whiteTexture);
        GUI.color = hovered ? purple : new Color(.055f, .025f, .065f);
        DrawFrame(collect, 2f, whiteTexture);
        var collectStyle = new GUIStyle(titleStyle)
        {
            fontSize = 17,
            alignment = TextAnchor.MiddleCenter,
            padding = new RectOffset(0, 0, 0, 0)
        };
        collectStyle.normal.textColor = new Color(.025f, .035f, .012f);
        GUI.color = Color.white;
        if (GUI.Button(collect, "COLLECT", collectStyle))
            Close();
    }

    private static float PressHeadDrop(float elapsed)
    {
        if (elapsed < InsertEndsAt) return 0f;
        if (elapsed < ImpactAt)
            return Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(InsertEndsAt, ImpactAt, elapsed));
        if (elapsed < PressEndsAt) return 1f;
        if (elapsed < ReleaseEndsAt)
            return 1f - Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(PressEndsAt, ReleaseEndsAt, elapsed));
        return 0f;
    }

    private static Vector2 ImpactShake(float elapsed)
    {
        var age = elapsed - ImpactAt;
        if (age < 0f || age > .13f) return Vector2.zero;
        var strength = (1f - age / .13f) * 3.2f;
        return new Vector2(Mathf.Sin(age * 176f) * strength,
            Mathf.Cos(age * 133f) * strength * .55f);
    }

    private void PlayPressImpactSound(float elapsed)
    {
        if (pressImpactSoundPlayed || elapsed < ImpactAt) return;
        pressImpactSoundPlayed = true;
        pressImpactSound?.Invoke();
    }

    private static float EaseOutCubic(float value)
    {
        value = Mathf.Clamp01(value);
        var inverse = 1f - value;
        return 1f - inverse * inverse * inverse;
    }

    private static Vector2 MachineMoldCenter(Rect machine)
    {
        // Perspective in the authored machine sprite places the circular die
        // just right of the frame centre.
        return new Vector2(machine.center.x + 30f, machine.y + 416f);
    }

    private void EnsureMachineTextures()
    {
        if (machineBodyTexture == null)
        {
            machineBodyTexture = Resources.Load<Texture2D>(
                MachineBodyResource);
            if (machineBodyTexture != null)
            {
                machineBodyTexture.filterMode = FilterMode.Bilinear;
                machineBodyTexture.wrapMode = TextureWrapMode.Clamp;
            }
        }
        if (machineHeadTexture == null)
        {
            machineHeadTexture = Resources.Load<Texture2D>(
                MachineHeadResource);
            if (machineHeadTexture != null)
            {
                machineHeadTexture.filterMode = FilterMode.Bilinear;
                machineHeadTexture.wrapMode = TextureWrapMode.Clamp;
            }
        }
        if (horizontalVinylTexture == null)
        {
            horizontalVinylTexture = Resources.Load<Texture2D>(
                HorizontalVinylResource);
            if (horizontalVinylTexture != null)
            {
                horizontalVinylTexture.filterMode = FilterMode.Bilinear;
                horizontalVinylTexture.wrapMode = TextureWrapMode.Clamp;
            }
        }
    }

    private void BuildLabelTexture(Texture2D albumCover)
    {
        if (labelTexture != null)
            UnityEngine.Object.Destroy(labelTexture);

        const int size = 128;
        labelTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Pressed vinyl album label",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        if (albumCover != null)
        {
            var previous = RenderTexture.active;
            var temporary = RenderTexture.GetTemporary(size, size, 0,
                RenderTextureFormat.ARGB32);
            Graphics.Blit(albumCover, temporary);
            RenderTexture.active = temporary;
            labelTexture.ReadPixels(new Rect(0f, 0f, size, size), 0, 0);
            labelTexture.Apply(false, false);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(temporary);
        }
        else
        {
            var fallback = new Color32[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var stripe = ((x + y) / 15) % 2 == 0;
                fallback[y * size + x] = stripe
                    ? new Color32(177, 54, 191, 255)
                    : new Color32(112, 238, 54, 255);
            }
            labelTexture.SetPixels32(fallback);
            labelTexture.Apply(false, false);
        }

        var pixels = labelTexture.GetPixels32();
        var center = (size - 1f) * .5f;
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var dx = x - center;
            var dy = y - center;
            var distance = Mathf.Sqrt(dx * dx + dy * dy);
            var index = y * size + x;
            if (distance > center - 1f)
                pixels[index] = new Color32(0, 0, 0, 0);
            else if (distance < 6f)
                pixels[index] = new Color32(8, 7, 10, 255);
        }
        labelTexture.SetPixels32(pixels);
        labelTexture.Apply(false, true);
    }

    private static void DrawFrame(Rect rect, float thickness,
        Texture2D whiteTexture)
    {
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness,
            rect.width, thickness), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y,
            thickness, rect.height), whiteTexture);
    }

    private void HandleInput(float elapsed)
    {
        var current = Event.current;
        if (current == null) return;
        if (current.type == EventType.KeyDown &&
            current.keyCode == KeyCode.Escape)
        {
            Close();
            current.Use();
        }

#if UNITY_EDITOR
        // Makes repeated timing checks fast without changing the shipped flow.
        if (current.type == EventType.KeyDown &&
            current.keyCode == KeyCode.R)
        {
            openedAt = Time.unscaledTime;
            pressImpactSoundPlayed = false;
            current.Use();
        }
#endif
    }
}
