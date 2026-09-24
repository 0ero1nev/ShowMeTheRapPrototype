using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public sealed class OpeningSequence : MonoBehaviour
{
    private const float TextFadeDuration = .68f;
    private const float StageFantasyDuration = 10f;
    private const int StageFantasyPage = 4;
    private const float DistantCrowdIntroVolume = .0631f; // About -24 dB.
    private const float DistantCrowdWalkStartVolume = .0794f; // -22 dB.
    private const float DistantCrowdWalkingVolume = .1585f; // -16 dB.
    private const float DistantCrowdNearVolume = .3162f; // -10 dB.
    private const float MuffledLoopVolume = .1f; // -20 dB.
    private const float FullStageVolume = 1f;
    private const float StageRevealHoldDuration = .23f;

    private static readonly string[] StageFantasyLineKeys =
    {
        "opening.stage.voice",
        "opening.stage.closer",
        "opening.stage.clearer"
    };
    private static readonly string[] PageKeys =
    {
        "opening.stage.page.0",
        "opening.stage.page.1",
        "opening.stage.page.2",
        "opening.stage.page.3",
        "opening.stage.page.4",
        "opening.stage.page.5",
        "opening.stage.page.6"
    };

    [Header("Screen and text")]
    [SerializeField] private GameObject blackScreen;
    [SerializeField] private GameObject textDisplay;

    [Header("Camera")]
    [SerializeField] private Animator cameraAnimator;

    [Header("Audio")]
    [SerializeField] private AudioMixerGroup openingMixerGroup;
    [SerializeField] private AudioSource lowFrequencyAmbienceSource;
    [SerializeField] private AudioSource distantCrowdSource;
    [SerializeField] private AudioSource stageCheerSource;
    [SerializeField] private AudioSource phoneInterruptSource;
    [SerializeField] private AudioSource stageImpactCheerSource;
    [SerializeField] private AudioSource finale808Source;
    [SerializeField] private AudioSource finaleMelodySource;
    [SerializeField] private AudioLowPassFilter distantCrowdLowPass;
    [SerializeField] private AudioLowPassFilter finale808LowPass;
    [SerializeField] private AudioLowPassFilter finaleMelodyLowPass;

    private Coroutine playRoutine;
    private Action completed;
    private bool waitingForClick;
    private int currentPage = -1;
    private float textAlpha;
    private bool stageFantasyActive;
    private float stageFantasyElapsed;
    private float stageFantasyAlpha;
    private int stageFantasyLineIndex = -1;
    private float stageFantasyLineAlpha;
    private bool stageAdvanceRequested;
    private Material circleMaterial;
    private Font openingSubtitleFont;
    private bool stageAudioInterrupted;
    private Texture2D concertStageTexture;
    private bool concertStageRevealActive;
    private readonly Texture2D[] originalComicPanels = new Texture2D[4];
    private bool originalComicActive;
    private int originalComicPage;
    private float originalComicPageElapsed;
    private bool listenerPauseCaptured;
    private bool listenerWasPaused;

    public bool IsPlaying => playRoutine != null;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureDebugInstance()
    {
        var demo = FindObjectOfType<ShowMeTheRapDemo>();
        if (demo != null) GetOrCreate(demo.gameObject);
    }
#endif

#if UNITY_EDITOR
    [UnityEditor.Callbacks.DidReloadScripts]
    private static void EnsureDebugInstanceAfterScriptReload()
    {
        if (!Application.isPlaying) return;
        UnityEditor.EditorApplication.delayCall += EnsureDebugInstance;
    }
#endif

    public static OpeningSequence GetOrCreate(GameObject owner)
    {
        var sequence = owner.GetComponent<OpeningSequence>();
        return sequence != null ? sequence : owner.AddComponent<OpeningSequence>();
    }

    public void Play(Action onCompleted = null)
    {
        if (IsPlaying) return;

        completed = onCompleted;
        currentPage = -1;
        textAlpha = 0f;
        concertStageRevealActive = false;
        EnsureAudioRig();
        ConfigureAudioSources();
        StopStageAudio();
        if (phoneInterruptSource != null) phoneInterruptSource.Stop();
        PauseExistingGameAudio();
        stageAudioInterrupted = false;
        stageAdvanceRequested = false;
        SetBlackScreenVisible(true);
        SetTextVisible(true);
        playRoutine = StartCoroutine(PlayRoutine());
    }

    private IEnumerator PlayRoutine()
    {
        while (currentPage < PageKeys.Length)
        {
            if (currentPage != StageFantasyPage || !stageAdvanceRequested)
                yield return WaitForClick();
            stageAdvanceRequested = false;
            if (currentPage >= 0)
            {
                if (currentPage == PageKeys.Length - 1)
                {
                    yield return FadeText(1f, 0f);
                    yield return PlayPhoneRingAndFourFrames();
                }
                else if (currentPage == StageFantasyPage)
                    yield return FadeStageFantasyOut();
                else
                    yield return FadeText(1f, 0f);
            }

            currentPage++;
            if (currentPage < PageKeys.Length)
            {
                BeginAudioForPage(currentPage);
                if (currentPage == StageFantasyPage)
                    yield return PlayStageFantasy();
                else
                {
                    if (currentPage == 5)
                        yield return new WaitForSecondsRealtime(
                            StageRevealHoldDuration);
                    yield return FadeText(0f, 1f);
                }
            }
        }

        // Do not let the click that closes the sequence leak through to the
        // registration button underneath and start the sequence again.
        while (Input.GetMouseButton(0)) yield return null;
        yield return null;
        Complete();
    }

    private IEnumerator FadeText(float from, float to)
    {
        textAlpha = from;
        var elapsed = 0f;
        while (elapsed < TextFadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            var progress = Mathf.Clamp01(elapsed / TextFadeDuration);
            textAlpha = Mathf.Lerp(from, to,
                Mathf.SmoothStep(0f, 1f, progress));
            yield return null;
        }
        textAlpha = to;
    }

    private IEnumerator PlayStageFantasy()
    {
        stageFantasyActive = true;
        stageFantasyElapsed = 0f;
        stageFantasyAlpha = 0f;
        stageFantasyLineIndex = -1;
        stageFantasyLineAlpha = 0f;
        yield return PlayStageBeat(0, 3.3f, 2.6f,
            DistantCrowdWalkingVolume, DistantCrowdWalkingVolume,
            1500f, 1500f, 1500f, 1500f);
        yield return FadeStageLineOut();

        yield return PlayStageBeat(1, 6.4f, 2.4f,
            DistantCrowdWalkingVolume, DistantCrowdNearVolume,
            1500f, 3500f, 1500f, 3500f);
        yield return FadeStageLineOut();

        yield return PlayStageBeat(2, 8.2f, 2.4f,
            DistantCrowdNearVolume, DistantCrowdNearVolume,
            3500f, 8500f, 3500f, 8500f);
        yield return FadeStageLineOut();
        stageAdvanceRequested = true;
    }

    private IEnumerator PlayStageBeat(int lineIndex, float targetElapsed,
        float duration, float crowdFrom, float crowdTo,
        float crowdCutoffFrom, float crowdCutoffTo,
        float melodyCutoffFrom, float melodyCutoffTo)
    {
        stageFantasyLineIndex = lineIndex;
        stageFantasyLineAlpha = 0f;
        var startElapsed = stageFantasyElapsed;
        var elapsed = 0f;
        waitingForClick = true;

        while (waitingForClick)
        {
            elapsed += Time.unscaledDeltaTime;
            var progress = Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01(elapsed / duration));
            stageFantasyElapsed = Mathf.Lerp(startElapsed,
                targetElapsed, progress);
            stageFantasyAlpha = Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01(stageFantasyElapsed / .55f));
            stageFantasyLineAlpha = Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01(elapsed / TextFadeDuration));
            SetDistantCrowdVolume(Mathf.Lerp(crowdFrom, crowdTo, progress));
            SetDistantCrowdCutoff(Mathf.Lerp(
                crowdCutoffFrom, crowdCutoffTo, progress));
            SetFinaleMelodyCutoff(Mathf.Lerp(
                melodyCutoffFrom, melodyCutoffTo, progress));
            yield return null;
        }

        stageFantasyElapsed = targetElapsed;
        SetDistantCrowdVolume(crowdTo);
        SetDistantCrowdCutoff(crowdCutoffTo);
        SetFinaleMelodyCutoff(melodyCutoffTo);
    }

    private IEnumerator FadeStageLineOut()
    {
        var from = stageFantasyLineAlpha;
        var elapsed = 0f;
        while (elapsed < TextFadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            stageFantasyLineAlpha = Mathf.Lerp(from, 0f,
                Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01(elapsed / TextFadeDuration)));
            yield return null;
        }
        stageFantasyLineAlpha = 0f;
    }

    private IEnumerator FadeStageFantasyOut()
    {
        stageFantasyLineIndex = -1;
        TriggerFullStageReveal();
        var approachStart = stageFantasyElapsed;
        var approachElapsed = 0f;
        const float finalApproachDuration = .5f;
        while (approachElapsed < finalApproachDuration)
        {
            approachElapsed += Time.unscaledDeltaTime;
            stageFantasyElapsed = Mathf.Lerp(approachStart,
                StageFantasyDuration, Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01(approachElapsed /
                                  finalApproachDuration)));
            yield return null;
        }
        stageFantasyElapsed = StageFantasyDuration;
        yield return new WaitForSecondsRealtime(.1f);

        var elapsed = 0f;
        while (elapsed < TextFadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            var progress = Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01(elapsed / TextFadeDuration));
            stageFantasyAlpha = 1f - progress;
            yield return null;
        }

        stageFantasyActive = false;
        stageFantasyAlpha = 0f;
        stageFantasyLineIndex = -1;
    }

    public void SetBlackScreenVisible(bool visible)
    {
        if (blackScreen != null) blackScreen.SetActive(visible);
    }

    public void SetTextVisible(bool visible)
    {
        if (textDisplay != null) textDisplay.SetActive(visible);
    }

    public IEnumerator WaitForClick()
    {
        waitingForClick = true;
        while (waitingForClick) yield return null;
    }

    public void PlayCameraAnimation(string stateName)
    {
        if (cameraAnimator == null || string.IsNullOrEmpty(stateName)) return;
        cameraAnimator.Play(stateName, 0, 0f);
    }

    public void PlayPhoneInterrupt()
    {
        stageAudioInterrupted = true;
        StopStageAudio();
        if (phoneInterruptSource == null ||
            phoneInterruptSource.clip == null) return;
        phoneInterruptSource.volume = 1f;
        phoneInterruptSource.pitch = 1.04f;
        phoneInterruptSource.Play();
    }

    private IEnumerator PlayPhoneRingAndFourFrames()
    {
        PlayPhoneInterrupt();
        if (phoneInterruptSource != null &&
            phoneInterruptSource.clip != null)
        {
            yield return new WaitForSecondsRealtime(.42f);
            phoneInterruptSource.pitch = .94f;
            phoneInterruptSource.PlayOneShot(phoneInterruptSource.clip);
            yield return new WaitForSecondsRealtime(.62f);
            phoneInterruptSource.pitch = 1.04f;
            phoneInterruptSource.PlayOneShot(phoneInterruptSource.clip);
            yield return new WaitForSecondsRealtime(.42f);
            phoneInterruptSource.pitch = .94f;
            phoneInterruptSource.PlayOneShot(phoneInterruptSource.clip);
            yield return new WaitForSecondsRealtime(.46f);
            phoneInterruptSource.pitch = 1f;
        }

        yield return PlayOriginalFourPanelComic();
    }

    private IEnumerator PlayOriginalFourPanelComic()
    {
        var resourceNames = new[]
        {
            "OpeningRoomPanel",
            "OpeningPhonePanel",
            "OpeningBossPanel",
            "OpeningDoorFrames"
        };
        for (var index = 0; index < originalComicPanels.Length; index++)
        {
            if (originalComicPanels[index] == null)
                originalComicPanels[index] = Resources.Load<Texture2D>(
                    "Intro/" + resourceNames[index]);
            if (originalComicPanels[index] == null) yield break;
        }

        concertStageRevealActive = false;
        originalComicActive = true;
        for (originalComicPage = 0; originalComicPage < 4;
             originalComicPage++)
        {
            originalComicPageElapsed = 0f;
            var minimumReveal = originalComicPage == 3 ? 1.05f : .34f;
            while (originalComicPageElapsed < minimumReveal)
            {
                originalComicPageElapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return WaitForClick();
        }
        originalComicActive = false;
    }

    private void ConfigureAudioSources()
    {
        ConfigureAudioSource(lowFrequencyAmbienceSource, true);
        ConfigureAudioSource(distantCrowdSource, true);
        ConfigureAudioSource(stageCheerSource, true);
        ConfigureAudioSource(phoneInterruptSource, false);
        ConfigureAudioSource(stageImpactCheerSource, false);
        ConfigureAudioSource(finale808Source, true);
        ConfigureAudioSource(finaleMelodySource, true);

        if (lowFrequencyAmbienceSource != null)
            lowFrequencyAmbienceSource.bypassEffects = true;
        if (stageCheerSource != null)
            stageCheerSource.bypassEffects = true;
        if (phoneInterruptSource != null)
            phoneInterruptSource.bypassEffects = true;
        if (stageImpactCheerSource != null)
            stageImpactCheerSource.bypassEffects = true;
        ConfigureIsolatedLowPass(finale808Source,
            ref finale808LowPass, 320f);
        ConfigureIsolatedLowPass(finaleMelodySource,
            ref finaleMelodyLowPass, 700f);
        if (distantCrowdSource != null)
        {
            distantCrowdSource.bypassEffects = false;
            if (distantCrowdLowPass == null)
                distantCrowdLowPass =
                    distantCrowdSource.GetComponent<AudioLowPassFilter>();
            if (distantCrowdLowPass == null)
                distantCrowdLowPass = distantCrowdSource.gameObject
                    .AddComponent<AudioLowPassFilter>();
            distantCrowdLowPass.enabled = true;
            distantCrowdLowPass.lowpassResonanceQ = 1f;
            SetDistantCrowdCutoff(500f);
        }
    }

    private void EnsureAudioRig()
    {
        EnsureAudioSource(ref distantCrowdSource,
            "Opening Distant Crowd",
            "Audio/Ambience/" +
            "BRS_Crowd_Ext_Club_The_Boat_Happy_Drunks_Far_3");
        EnsureAudioSource(ref phoneInterruptSource,
            "Opening Phone Interrupt",
            "Audio/StoreBeats/ArcadeSfx/ArcadeGlitchNotification");
        EnsureAudioSource(ref stageImpactCheerSource,
            "Opening Stage Impact Cheer",
            "Audio/Ambience/" +
            "BRS_Crowd_Teens_Cheer_Claps-Whistles_Sustained");
        EnsureAudioSource(ref finale808Source,
            "Opening Finale 808",
            "Audio/Ambience/SOUTHSIDE_130_808_finale_D#min");
        EnsureAudioSource(ref finaleMelodySource,
            "Opening Finale Melody",
            "Audio/Ambience/" +
            "SOUTHSIDE_130_synth_melody_finale_verse_D#min");
    }

    private void EnsureAudioSource(ref AudioSource source,
        string childName, string resourcePath)
    {
        if (source == null)
        {
            var child = transform.Find(childName);
            if (child == null)
            {
                var audioObject = new GameObject(childName);
                audioObject.transform.SetParent(transform, false);
                child = audioObject.transform;
            }
            source = child.GetComponent<AudioSource>();
            if (source == null)
                source = child.gameObject.AddComponent<AudioSource>();
        }

        if (source.clip == null)
            source.clip = Resources.Load<AudioClip>(resourcePath);
    }

    private static void ConfigureIsolatedLowPass(AudioSource source,
        ref AudioLowPassFilter filter, float initialCutoff)
    {
        if (source == null) return;
        source.bypassEffects = false;
        if (filter == null)
            filter = source.GetComponent<AudioLowPassFilter>();
        if (filter == null)
            filter = source.gameObject.AddComponent<AudioLowPassFilter>();
        filter.enabled = true;
        filter.lowpassResonanceQ = 1f;
        filter.cutoffFrequency = initialCutoff;
    }

    private void ConfigureAudioSource(AudioSource source, bool loop)
    {
        if (source == null) return;
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;
        if (openingMixerGroup != null)
            source.outputAudioMixerGroup = openingMixerGroup;
    }

    private void PauseExistingGameAudio()
    {
        if (!listenerPauseCaptured)
        {
            listenerWasPaused = AudioListener.pause;
            listenerPauseCaptured = true;
        }
        AudioListener.pause = true;
    }

    private void RestoreExistingGameAudio()
    {
        if (!listenerPauseCaptured) return;
        AudioListener.pause = listenerWasPaused;
        listenerPauseCaptured = false;
    }

    private void BeginAudioForPage(int page)
    {
        if (page == 0)
            StartCoroutine(FadeLoopTo(distantCrowdSource,
                DistantCrowdIntroVolume, .42f));
        else if (page == 1)
        {
            StartFinale808Muffled();
        }
        else if (page == 2)
            StartFinaleMelodyMuffled();
        else if (page == 3)
        {
            SetDistantCrowdVolume(DistantCrowdWalkStartVolume);
            StartCoroutine(FadeLoopTo(distantCrowdSource,
                DistantCrowdWalkingVolume, 1.5f));
            StartCoroutine(FadeLowPassTo(500f, 1500f, 1.5f));
            StartCoroutine(FadeFinaleMelodyLowPassTo(
                700f, 1500f, 1.5f));
        }
    }

    private void StartFinale808Muffled()
    {
        if (finale808Source == null || finale808Source.clip == null) return;
        if (finale808LowPass != null)
        {
            finale808LowPass.enabled = true;
            finale808LowPass.cutoffFrequency = 320f;
        }
        finale808Source.volume = MuffledLoopVolume;
        finale808Source.Play();
    }

    private void StartFinaleMelodyMuffled()
    {
        if (finaleMelodySource == null || finaleMelodySource.clip == null)
            return;
        if (finaleMelodyLowPass != null)
        {
            finaleMelodyLowPass.enabled = true;
            finaleMelodyLowPass.cutoffFrequency = 700f;
        }
        finaleMelodySource.volume = MuffledLoopVolume;
        SyncLoopPosition(finaleMelodySource, finale808Source);
        finaleMelodySource.Play();
    }

    private static void SyncLoopPosition(AudioSource target,
        AudioSource reference)
    {
        if (target == null || target.clip == null || reference == null ||
            reference.clip == null || !reference.isPlaying) return;
        var normalized = reference.timeSamples /
                         (float)Mathf.Max(1, reference.clip.samples);
        target.timeSamples = Mathf.Clamp(
            Mathf.RoundToInt(normalized * target.clip.samples),
            0, Mathf.Max(0, target.clip.samples - 1));
    }

    private void TriggerFullStageReveal()
    {
        concertStageRevealActive = true;
        if (concertStageTexture == null)
            concertStageTexture = Resources.Load<Texture2D>(
                "Intro/OpeningConcertStage");

        if (distantCrowdLowPass != null)
            distantCrowdLowPass.enabled = false;
        if (finale808LowPass != null)
            finale808LowPass.enabled = false;
        if (finaleMelodyLowPass != null)
            finaleMelodyLowPass.enabled = false;

        SetDistantCrowdVolume(FullStageVolume);
        if (finale808Source != null)
            finale808Source.volume = FullStageVolume;
        if (finaleMelodySource != null)
            finaleMelodySource.volume = FullStageVolume;

        if (stageImpactCheerSource == null ||
            stageImpactCheerSource.clip == null) return;
        stageImpactCheerSource.Stop();
        stageImpactCheerSource.volume = FullStageVolume;
        stageImpactCheerSource.Play();
    }

    private IEnumerator FadeLoopTo(AudioSource source, float target,
        float duration)
    {
        if (source == null || source.clip == null || stageAudioInterrupted)
            yield break;
        var startVolume = source.isPlaying ? source.volume : 0f;
        if (!source.isPlaying)
        {
            source.volume = startVolume;
            source.Play();
        }
        var elapsed = 0f;
        while (elapsed < duration && !stageAudioInterrupted)
        {
            elapsed += Time.unscaledDeltaTime;
            source.volume = Mathf.Lerp(startVolume, target,
                Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01(elapsed / duration)));
            yield return null;
        }
        if (!stageAudioInterrupted) source.volume = target;
    }

    private IEnumerator FadeLowPassTo(float from, float to, float duration)
    {
        if (distantCrowdLowPass == null) yield break;
        var elapsed = 0f;
        while (elapsed < duration && !stageAudioInterrupted)
        {
            elapsed += Time.unscaledDeltaTime;
            SetDistantCrowdCutoff(Mathf.Lerp(from, to,
                Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01(elapsed / duration))));
            yield return null;
        }
        if (!stageAudioInterrupted) SetDistantCrowdCutoff(to);
    }

    private void SetDistantCrowdVolume(float volume)
    {
        if (distantCrowdSource != null)
            distantCrowdSource.volume = volume;
    }

    private void SetDistantCrowdCutoff(float cutoff)
    {
        if (distantCrowdLowPass != null)
            distantCrowdLowPass.cutoffFrequency = cutoff;
    }

    private IEnumerator FadeFinaleMelodyLowPassTo(float from, float to,
        float duration)
    {
        if (finaleMelodyLowPass == null) yield break;
        var elapsed = 0f;
        while (elapsed < duration && !stageAudioInterrupted)
        {
            elapsed += Time.unscaledDeltaTime;
            SetFinaleMelodyCutoff(Mathf.Lerp(from, to,
                Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01(elapsed / duration))));
            yield return null;
        }
        if (!stageAudioInterrupted) SetFinaleMelodyCutoff(to);
    }

    private void SetFinaleMelodyCutoff(float cutoff)
    {
        if (finaleMelodyLowPass != null)
            finaleMelodyLowPass.cutoffFrequency = cutoff;
    }

    private void StopStageAudio()
    {
        StopAudioSource(lowFrequencyAmbienceSource);
        StopAudioSource(distantCrowdSource);
        StopAudioSource(stageCheerSource);
        StopAudioSource(stageImpactCheerSource);
        StopAudioSource(finale808Source);
        StopAudioSource(finaleMelodySource);
    }

    private static void StopAudioSource(AudioSource source)
    {
        if (source == null) return;
        source.Stop();
        source.volume = 0f;
    }

    private void Update()
    {
        if (!waitingForClick) return;
        if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) ||
            Input.GetKeyDown(KeyCode.Return) ||
            Input.GetKeyDown(KeyCode.KeypadEnter))
            waitingForClick = false;
    }

    public void DrawOverlay()
    {
        if (!IsPlaying) return;

        var oldDepth = GUI.depth;
        var oldMatrix = GUI.matrix;
        var oldColor = GUI.color;
        var oldContentColor = GUI.contentColor;
        var oldEnabled = GUI.enabled;
        GUI.depth = -10000;
        GUI.matrix = Matrix4x4.identity;
        GUI.enabled = true;
        GUI.contentColor = Color.white;

        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height),
            Texture2D.whiteTexture);
        GUI.color = Color.white;

        if (concertStageRevealActive)
            DrawConcertStage();

        if (stageFantasyActive)
            DrawStageFantasy();
        else if (originalComicActive)
            DrawOriginalFourPanelComic();
        else if (currentPage >= 0 && currentPage < PageKeys.Length)
            DrawCurrentPage();
        if (waitingForClick && !originalComicActive) DrawClickPrompt();

        if (Event.current.isMouse || Event.current.isKey)
            Event.current.Use();

        GUI.color = oldColor;
        GUI.contentColor = oldContentColor;
        GUI.enabled = oldEnabled;
        GUI.matrix = oldMatrix;
        GUI.depth = oldDepth;
    }

    private void DrawConcertStage()
    {
        if (concertStageTexture == null)
            concertStageTexture = Resources.Load<Texture2D>(
                "Intro/OpeningConcertStage");
        if (concertStageTexture == null) return;

        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height),
            concertStageTexture, ScaleMode.ScaleAndCrop, true);
    }

    private void DrawOriginalFourPanelComic()
    {
        const float referenceWidth = 1180f;
        const float referenceHeight = 760f;
        var scale = Mathf.Min(Screen.width / referenceWidth,
            Screen.height / referenceHeight);
        var offset = new Vector2(
            (Screen.width - referenceWidth * scale) * .5f,
            (Screen.height - referenceHeight * scale) * .5f);

        for (var index = 0; index <= originalComicPage && index < 4;
             index++)
        {
            if (originalComicPanels[index] == null) continue;
            var panelElapsed = index == originalComicPage
                ? originalComicPageElapsed : 99f;
            var reveal = index == originalComicPage
                ? Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01(panelElapsed / .34f))
                : 1f;
            var panel = OriginalComicPanelRect(index);
            panel.x += (1f - reveal) * (index % 2 == 0 ? -46f : 46f);
            panel.y += (1f - reveal) * 14f;
            panel = ScaleOriginalComicRect(panel, scale, offset);

            if (index == 3)
                DrawOriginalDoorPanel(panel, panelElapsed);
            else
            {
                if (index == 1)
                {
                    var shake = Mathf.Pow(Mathf.Abs(
                        Mathf.Sin(Time.unscaledTime * 14f)), 3f);
                    panel.x += Mathf.Round(Mathf.Sin(
                        Time.unscaledTime * 48f) * 1.4f * shake * scale);
                    panel.y += Mathf.Round(Mathf.Sin(
                        Time.unscaledTime * 64f) * .7f * shake * scale);
                }
                GUI.color = Color.white;
                GUI.DrawTexture(panel, originalComicPanels[index],
                    ScaleMode.StretchToFill, true);
                if (index == 2)
                    DrawOriginalBossSpeech(panel, panelElapsed, scale);
            }

            if (index == originalComicPage && reveal < 1f)
            {
                GUI.color = new Color(0f, 0f, 0f, 1f - reveal);
                GUI.DrawTexture(panel, Texture2D.whiteTexture);
            }
        }

        DrawOriginalComicProgress(scale, offset);
    }

    private static Rect OriginalComicPanelRect(int index)
    {
        switch (index)
        {
            case 0: return new Rect(16f, 18f, 676f, 290f);
            case 1: return new Rect(686f, 24f, 478f, 258f);
            case 2: return new Rect(22f, 314f, 626f, 332f);
            default: return new Rect(638f, 288f, 526f, 358f);
        }
    }

    private static Rect ScaleOriginalComicRect(Rect rect, float scale,
        Vector2 offset)
    {
        return new Rect(offset.x + rect.x * scale,
            offset.y + rect.y * scale, rect.width * scale,
            rect.height * scale);
    }

    private void DrawOriginalDoorPanel(Rect rect, float elapsed)
    {
        var frame = elapsed < .24f ? 0 :
            elapsed < .50f ? 1 :
            elapsed < .82f ? 2 : 3;
        Rect uv;
        switch (frame)
        {
            case 0: uv = new Rect(0f, .5f, .5f, .5f); break;
            case 1: uv = new Rect(.5f, .5f, .5f, .5f); break;
            case 2: uv = new Rect(0f, 0f, .5f, .5f); break;
            default: uv = new Rect(.5f, 0f, .5f, .5f); break;
        }
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(rect, originalComicPanels[3], uv, true);
    }

    private void DrawOriginalBossSpeech(Rect panel, float elapsed,
        float scale)
    {
        var language = (GameUiLanguage)Mathf.Clamp(
            DemoPreferences.LoadUiLanguage(0), 0, 3);
        var speech = GameLocalization.Get(language, "opening.boss.speech");
        var visibleCount = Mathf.Clamp(
            Mathf.FloorToInt(Mathf.Max(0f, elapsed - .18f) / .045f),
            0, speech.Length);
        var style = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            font = OpeningSubtitleFont(),
            fontSize = Mathf.Clamp(Mathf.RoundToInt(14f * scale), 10, 18),
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };
        SetStyleTextColor(style, new Color(.055f, .070f, .125f));
        var speechRect = new Rect(
            panel.x + panel.width * (548f / 1180f),
            panel.y + panel.height * (72f / 664f),
            panel.width * (566f / 1180f),
            panel.height * (270f / 664f));
        while (style.fontSize > 9 &&
               style.CalcHeight(new GUIContent(speech), speechRect.width) >
               speechRect.height)
            style.fontSize--;
        GUI.Label(speechRect, speech.Substring(0, visibleCount), style);
    }

    private void DrawOriginalComicProgress(float scale, Vector2 offset)
    {
        var footer = ScaleOriginalComicRect(
            new Rect(0f, 664f, 1180f, 96f), scale, offset);
        GUI.color = new Color(.010f, .008f, .020f, .96f);
        GUI.DrawTexture(footer, Texture2D.whiteTexture);
        for (var index = 0; index < 4; index++)
        {
            GUI.color = index <= originalComicPage
                ? (index == originalComicPage
                    ? new Color(.25f, .90f, 1f)
                    : new Color(.65f, .48f, .90f))
                : new Color(.22f, .20f, .28f);
            GUI.DrawTexture(ScaleOriginalComicRect(
                new Rect(48f + index * 28f, 708f, 16f, 6f),
                scale, offset), Texture2D.whiteTexture);
        }
        if (waitingForClick)
        {
            var language = (GameUiLanguage)Mathf.Clamp(
                DemoPreferences.LoadUiLanguage(0), 0, 3);
            var promptKey = originalComicPage == 1
                ? "opening.prompt.answer"
                : originalComicPage == 2
                    ? "opening.prompt.studio"
                    : "opening.prompt.continue";
            var promptStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleRight,
                font = OpeningSubtitleFont(),
                fontSize = Mathf.Clamp(Mathf.RoundToInt(15f * scale), 11, 19)
            };
            SetStyleTextColor(promptStyle,
                new Color(.90f, .88f, .92f, .84f));
            GUI.Label(ScaleOriginalComicRect(
                    new Rect(850f, 690f, 276f, 34f), scale, offset),
                GameLocalization.Get(language, promptKey) + "  →",
                promptStyle);
        }
        GUI.color = Color.white;
    }

    private void DrawStageFantasy()
    {
        if (Event.current.type != EventType.Repaint) return;

        var progress = Mathf.Clamp01(stageFantasyElapsed /
                                     StageFantasyDuration);
        var run = stageFantasyElapsed;
        var center = new Vector2(
            Screen.width * .5f +
            Mathf.Sin(run * 4.6f) * Screen.width * .012f +
            Mathf.Sin(run * 1.35f) * Screen.width * .005f,
            Screen.height * .5f +
            Mathf.Abs(Mathf.Sin(run * 8.4f)) * Screen.height * .009f -
            Screen.height * .0045f);

        var startRadius = Mathf.Max(24f,
            Mathf.Min(Screen.width, Screen.height) * .045f);
        var endRadius = Mathf.Sqrt(Screen.width * Screen.width +
                                   Screen.height * Screen.height) * 1.05f;

        // The light behaves like a distant stage exit rapidly approaching,
        // rather than a flat circle being scaled on the screen.
        var approach = Mathf.SmoothStep(0f, 1f,
            Mathf.Pow(progress, 1.65f));
        var radius = Mathf.Lerp(startRadius, endRadius, approach);
        var exposure = Mathf.Lerp(.42f, 1f,
            Mathf.SmoothStep(0f, 1f, progress));

        // Wide, low-opacity passes create the soft bloom around the exit.
        DrawRadialLight(center, radius * 2.25f,
            exposure * .12f * stageFantasyAlpha, 2.8f);
        DrawRadialLight(center, radius * 1.55f,
            exposure * .24f * stageFantasyAlpha, 2.35f);
        DrawRadialLight(center, radius,
            exposure * .96f * stageFantasyAlpha, 1.85f);

        // The final approach blows out the camera exposure until the stage
        // light has completely replaced the backstage darkness.
        var whiteout = Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(.82f, 1f, progress)) * stageFantasyAlpha;
        if (whiteout > 0f)
        {
            GUI.color = new Color(1f, .995f, .98f, whiteout);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height),
                Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        DrawStageFantasyText();
    }

    private void DrawRadialLight(Vector2 center, float radius,
        float intensity, float falloff)
    {
        if (!EnsureCircleMaterial() || radius <= 0f || intensity <= 0f)
            return;

        circleMaterial.SetPass(0);
        GL.PushMatrix();
        GL.LoadPixelMatrix(0f, Screen.width, Screen.height, 0f);
        GL.Begin(GL.TRIANGLES);
        const int segments = 96;
        const int rings = 18;
        for (var ring = 0; ring < rings; ring++)
        {
            var innerT = ring / (float)rings;
            var outerT = (ring + 1f) / rings;
            var innerRadius = radius * innerT;
            var outerRadius = radius * outerT;
            var innerAlpha = Mathf.Pow(1f - innerT, falloff) * intensity;
            var outerAlpha = Mathf.Pow(1f - outerT, falloff) * intensity;
            var innerColor = new Color(1f, .992f, .965f, innerAlpha);
            var outerColor = new Color(1f, .975f, .91f, outerAlpha);

            for (var index = 0; index < segments; index++)
            {
                var first = Mathf.PI * 2f * index / segments;
                var second = Mathf.PI * 2f * (index + 1) / segments;
                var innerFirst = new Vector2(
                    center.x + Mathf.Cos(first) * innerRadius,
                    center.y + Mathf.Sin(first) * innerRadius);
                var innerSecond = new Vector2(
                    center.x + Mathf.Cos(second) * innerRadius,
                    center.y + Mathf.Sin(second) * innerRadius);
                var outerFirst = new Vector2(
                    center.x + Mathf.Cos(first) * outerRadius,
                    center.y + Mathf.Sin(first) * outerRadius);
                var outerSecond = new Vector2(
                    center.x + Mathf.Cos(second) * outerRadius,
                    center.y + Mathf.Sin(second) * outerRadius);

                GL.Color(innerColor);
                GL.Vertex3(innerFirst.x, innerFirst.y, 0f);
                GL.Color(outerColor);
                GL.Vertex3(outerFirst.x, outerFirst.y, 0f);
                GL.Vertex3(outerSecond.x, outerSecond.y, 0f);

                GL.Color(innerColor);
                GL.Vertex3(innerFirst.x, innerFirst.y, 0f);
                GL.Color(outerColor);
                GL.Vertex3(outerSecond.x, outerSecond.y, 0f);
                GL.Color(innerColor);
                GL.Vertex3(innerSecond.x, innerSecond.y, 0f);
            }
        }
        GL.End();
        GL.PopMatrix();
    }

    private bool EnsureCircleMaterial()
    {
        if (circleMaterial != null) return true;
        var shader = Shader.Find("Hidden/Internal-Colored");
        if (shader == null) return false;

        circleMaterial = new Material(shader)
        {
            hideFlags = HideFlags.HideAndDontSave
        };
        circleMaterial.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        circleMaterial.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        circleMaterial.SetInt("_Cull", (int)CullMode.Off);
        circleMaterial.SetInt("_ZWrite", 0);
        circleMaterial.SetInt("_ZTest", (int)CompareFunction.Always);
        return true;
    }

    private void DrawStageFantasyText()
    {
        if (stageFantasyLineIndex < 0 ||
            stageFantasyLineIndex >= StageFantasyLineKeys.Length) return;
        var alpha = stageFantasyLineAlpha * stageFantasyAlpha;
        if (alpha <= 0f) return;
        DrawStageFantasyLine(OpeningText(
            StageFantasyLineKeys[stageFantasyLineIndex]), alpha);
    }

    private void DrawStageFantasyLine(string line, float alpha)
    {
        var style = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            font = OpeningSubtitleFont(),
            fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * .032f),
                20, 36),
            fontStyle = FontStyle.Normal,
            wordWrap = true
        };
        var progress = Mathf.Clamp01(stageFantasyElapsed /
                                     StageFantasyDuration);
        var darkText = Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(.72f, .88f, progress));
        var textColor = Color.Lerp(Color.white,
            new Color(.035f, .035f, .04f, 1f), darkText);
        textColor.a = alpha;
        SetStyleTextColor(style, textColor);
        var shadow = new GUIStyle(style);
        SetStyleTextColor(shadow,
            new Color(0f, 0f, 0f, alpha * .92f));
        var rect = new Rect(Screen.width * .12f, Screen.height * .32f,
            Screen.width * .76f, Screen.height * .36f);

        const float outline = 2f;
        GUI.Label(new Rect(rect.x - outline, rect.y, rect.width, rect.height),
            line, shadow);
        GUI.Label(new Rect(rect.x + outline, rect.y, rect.width, rect.height),
            line, shadow);
        GUI.Label(new Rect(rect.x, rect.y - outline, rect.width, rect.height),
            line, shadow);
        GUI.Label(new Rect(rect.x, rect.y + outline, rect.width, rect.height),
            line, shadow);
        GUI.Label(rect, line, style);
    }

    private void DrawCurrentPage()
    {
        var style = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            font = OpeningSubtitleFont(),
            fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * .029f),
                19, 33),
            fontStyle = FontStyle.Normal,
            wordWrap = true,
            richText = false
        };
        SetStyleTextColor(style,
            new Color(1f, 1f, 1f, textAlpha));

        var width = Mathf.Min(Screen.width * .76f, 980f);
        var height = Screen.height * .58f;
        var textRect = new Rect((Screen.width - width) * .5f,
            (Screen.height - height) * .5f, width, height);

        var shadowStyle = new GUIStyle(style);
        SetStyleTextColor(shadowStyle,
            new Color(0f, 0f, 0f, textAlpha * .72f));
        var pageText = OpeningText(PageKeys[currentPage]);
        GUI.Label(new Rect(textRect.x + 2f, textRect.y + 3f,
            textRect.width, textRect.height), pageText, shadowStyle);
        GUI.Label(textRect, pageText, style);
    }

    private void DrawClickPrompt()
    {
        var style = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            font = OpeningSubtitleFont(),
            fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * .021f),
                14, 22),
            fontStyle = FontStyle.Normal
        };
        if (stageFantasyActive)
        {
            var progress = Mathf.Clamp01(stageFantasyElapsed /
                                         StageFantasyDuration);
            var darkPrompt = Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(.68f, .88f, progress));
            var promptColor = Color.Lerp(Color.white,
                new Color(.02f, .02f, .025f, 1f), darkPrompt);
            promptColor.a = .58f * stageFantasyAlpha;
            SetStyleTextColor(style, promptColor);
        }
        else
            SetStyleTextColor(style, new Color(1f, 1f, 1f, .58f));
        GUI.Label(new Rect(0f, Screen.height * .86f, Screen.width,
            Screen.height * .08f), OpeningText("opening.prompt.continue"), style);
    }

    private static string OpeningText(string key)
    {
        var language = (GameUiLanguage)Mathf.Clamp(
            DemoPreferences.LoadUiLanguage(0), 0, 3);
        return GameLocalization.Get(language, key);
    }

    private Font OpeningSubtitleFont()
    {
        if (openingSubtitleFont == null)
            openingSubtitleFont = Resources.Load<Font>(
                "Fonts/NotoSansCJKsc-Light");
        return openingSubtitleFont;
    }

    private static void SetStyleTextColor(GUIStyle style, Color color)
    {
        style.normal.textColor = color;
        style.hover.textColor = color;
        style.active.textColor = color;
        style.focused.textColor = color;
        style.onNormal.textColor = color;
        style.onHover.textColor = color;
        style.onActive.textColor = color;
        style.onFocused.textColor = color;
    }

    private void Complete()
    {
        waitingForClick = false;
        StopStageAudio();
        stageFantasyActive = false;
        concertStageRevealActive = false;
        originalComicActive = false;
        playRoutine = null;
        SetTextVisible(false);
        SetBlackScreenVisible(false);
        RestoreExistingGameAudio();

        var callback = completed;
        completed = null;
        callback?.Invoke();
    }

    private void OnDestroy()
    {
        StopStageAudio();
        if (phoneInterruptSource != null) phoneInterruptSource.Stop();
        RestoreExistingGameAudio();
        if (circleMaterial != null) Destroy(circleMaterial);
    }
}
