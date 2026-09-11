using UnityEngine;

/// <summary>
/// Presentation-only Gift Rush layer. Rewards are supplied by the caller;
/// pooled gift icons and their random tiers never affect gameplay income.
/// </summary>
public sealed class GiftRushFxController : MonoBehaviour
{
    public const int MaxVisibleGiftFx = 10;
    private const int PoolSize = 12;
    private const int MaxRepresentativeGifts = 20;
    private const float RushDuration = 7f;
    private const float OutroDuration = .8f;

    private sealed class GiftFx
    {
        public bool active;
        public bool counted;
        public bool big;
        public bool medium;
        public int comboValue;
        public Texture2D texture;
        public string giftName;
        public string sender;
        public string callout;
        public float bornAt;
        public float duration;
        public float rotation;
        public float spin;
        public Vector2 start;
        public Vector2 control;
        public Vector2 target;
    }

    private readonly GiftFx[] pool = new GiftFx[PoolSize];
    private AudioSource audioSource;
    private AudioClip startClip;
    private AudioClip giftClip;
    private AudioClip bigGiftClip;
    private AudioClip authoredImpactClip;
    private AudioClip authoredConfirmClip;
    private AudioClip authoredCoinClip;
    private AudioClip authoredBoomClip;
    private AudioClip authoredRocketClip;
    private Texture2D goldMicTexture;
    private Texture2D platinumRecordTexture;
    private Texture2D icedChainTexture;
    private Texture2D supercarTexture;
    private Texture2D rocketTexture;
    private Texture2D leanCupTexture;
    private bool active;
    private bool ending;
    private float startedAt;
    private float outroStartedAt;
    private float nextSpawnAt;
    private float lastGiftSfxAt = -99f;
    private float comboPopAt = -99f;
    private System.Random visualRandom = new System.Random(1);
    private int totalIncome;
    private int displayedIncome;
    private int spawned;
    private int combo;
    private bool spawnedBigGift;
    private string milestone = "";
    private float milestoneUntil;
    private float lastBigGiftAt = -99f;
    private bool initialized;

    public bool IsVisible => active || ending || HasLiveGift();
    public bool IsRushActive => active;
    public int DisplayedIncome => displayedIncome;
    public int Combo => combo;

    public float CameraScale
    {
        get
        {
            if (!active) return 1f;
            var startAge = Time.unscaledTime - startedAt;
            var startPunch = Punch01(startAge, .28f);
            var bigPunch = Punch01(Time.unscaledTime - lastBigGiftAt, .34f);
            return 1f + Mathf.Max(startPunch * .04f, bigPunch * .025f);
        }
    }

    public Vector2 CameraShake
    {
        get
        {
            if (!active) return Vector2.zero;
            var startAge = Time.unscaledTime - startedAt;
            var start = Mathf.Clamp01(1f - startAge / .24f);
            var bigAge = Time.unscaledTime - lastBigGiftAt;
            var big = Mathf.Clamp01(1f - bigAge / .30f);
            var strength = Mathf.Max(start * 3.2f, big * 2.4f);
            return new Vector2(Mathf.Sin(Time.unscaledTime * 101f),
                Mathf.Cos(Time.unscaledTime * 83f)) * strength;
        }
    }

    public float HypeScale
    {
        get
        {
            if (!active) return 1f;
            var age = Time.unscaledTime - startedAt;
            if (age < .16f) return Mathf.Lerp(1f, 1.34f, age / .16f);
            if (age < .34f) return Mathf.Lerp(1.34f, 1f,
                (age - .16f) / .18f);
            return 1f;
        }
    }

    public float HypeShakeX
    {
        get
        {
            if (!active) return 0f;
            var age = Time.unscaledTime - startedAt;
            return age < .28f
                ? Mathf.Sin(age * 93f) * (1f - age / .28f) * 3.5f : 0f;
        }
    }

    public float HypeFlash
    {
        get
        {
            if (!active) return 0f;
            var age = Time.unscaledTime - startedAt;
            return age < .22f ? 1f - age / .22f : 0f;
        }
    }

    private void Awake()
    {
        EnsureInitialized();
    }

    private void EnsureInitialized()
    {
        if (initialized)
        {
            for (var i = 0; i < pool.Length; i++)
                if (pool[i] == null) pool[i] = new GiftFx();
            return;
        }
        initialized = true;
        for (var i = 0; i < pool.Length; i++) pool[i] = new GiftFx();
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 0f;
        startClip = BuildFxClip("Gift Rush Start", .34f, 92f, 620f, .56f);
        giftClip = BuildFxClip("Gift Pop", .13f, 760f, 1180f, .22f);
        bigGiftClip = BuildFxClip("Big Gift", .48f, 62f, 920f, .48f);
        authoredImpactClip = Resources.Load<AudioClip>(
            "Audio/Viral/Splice/FF_ET_impact_appearance") ??
            Resources.Load<AudioClip>(
                "Audio/Freestyle/Reactions/success_crowd_hit");
        authoredConfirmClip = Resources.Load<AudioClip>(
            "Audio/Viral/Splice/ESM_FG_FX_one_shot_user_interface_collect_item_2_click_pop_fun_cartoon") ??
            Resources.Load<AudioClip>("Audio/UI/DialogueChoiceConfirm");
        authoredCoinClip = Resources.Load<AudioClip>(
            "Audio/Viral/Splice/ESM_SPG_fx_action_transaction_cash_register_ding_coins_02") ??
            Resources.Load<AudioClip>("Audio/Kits/SamplePi/elec_chime");
        authoredBoomClip = Resources.Load<AudioClip>(
            "Audio/Kits/SamplePi/bd_boom");
        authoredRocketClip = Resources.Load<AudioClip>(
            "Audio/Viral/Splice/FNF_CE_foley_coins_mega_jackpot") ??
            authoredCoinClip ??
            Resources.Load<AudioClip>(
                "Audio/StoreBeats/ArcadeSfx/FireworkRocket");
        goldMicTexture = Resources.Load<Texture2D>("Art/Viral/Gifts/GoldMic");
        platinumRecordTexture = Resources.Load<Texture2D>(
            "Art/Viral/Gifts/PlatinumRecord");
        icedChainTexture = Resources.Load<Texture2D>("Art/Viral/Gifts/IcedChain");
        supercarTexture = Resources.Load<Texture2D>("Art/Viral/Gifts/Supercar");
        rocketTexture = Resources.Load<Texture2D>("Art/Viral/Gifts/Rocket");
        leanCupTexture = Resources.Load<Texture2D>("Art/Viral/Gifts/LeanCup");
    }

    public void StartGiftRushFx(int awardedIncome, int sequence)
    {
        EnsureInitialized();
        active = true;
        ending = false;
        startedAt = Time.unscaledTime;
        nextSpawnAt = startedAt + .48f;
        visualRandom = new System.Random(unchecked(sequence * 7919 +
            awardedIncome * 131 + 17));
        totalIncome = Mathf.Max(0, awardedIncome);
        displayedIncome = 0;
        spawned = 0;
        combo = 0;
        spawnedBigGift = false;
        milestone = "";
        milestoneUntil = 0f;
        comboPopAt = -99f;
        lastGiftSfxAt = -99f;
        lastBigGiftAt = -99f;
        for (var i = 0; i < pool.Length; i++) pool[i].active = false;
        if (audioSource != null && audioSource.isActiveAndEnabled &&
            startClip != null)
        {
            audioSource.pitch = 1f;
            audioSource.PlayOneShot(startClip, .72f);
            if (authoredImpactClip != null)
                audioSource.PlayOneShot(authoredImpactClip, .84f);
            if (authoredCoinClip != null)
                audioSource.PlayOneShot(authoredCoinClip, .20f);
        }
    }

    public void StopGiftRushFx()
    {
        if (!active && !ending) return;
        active = false;
        ending = true;
        outroStartedAt = Time.unscaledTime;
    }

    public void ResetGiftRushFx()
    {
        EnsureInitialized();
        active = false;
        ending = false;
        displayedIncome = 0;
        totalIncome = 0;
        combo = 0;
        for (var i = 0; i < pool.Length; i++) pool[i].active = false;
    }

    private void Update()
    {
        EnsureInitialized();
        var now = Time.unscaledTime;
        if (active)
        {
            var age = now - startedAt;
            if (age >= .48f && age <= 6.25f &&
                spawned < MaxRepresentativeGifts && now >= nextSpawnAt)
            {
                SpawnGift(now, age);
                var slowOut = Mathf.InverseLerp(5.35f, 6.25f, age);
                nextSpawnAt = now + Mathf.Lerp(
                    RandomRange(.20f, .31f), RandomRange(.42f, .58f),
                    slowOut);
            }
            var moneyProgress = Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(.55f, 6.45f, age));
            var target = Mathf.RoundToInt(totalIncome * moneyProgress);
            displayedIncome = Mathf.RoundToInt(Mathf.MoveTowards(
                displayedIncome, target,
                Mathf.Max(18f, totalIncome * 3.4f) * Time.unscaledDeltaTime));
        }
        else if (ending)
        {
            displayedIncome = Mathf.RoundToInt(Mathf.MoveTowards(
                displayedIncome, totalIncome,
                Mathf.Max(24f, totalIncome * 4f) * Time.unscaledDeltaTime));
            if (now - outroStartedAt >= OutroDuration && !HasLiveGift())
            {
                displayedIncome = totalIncome;
                ending = false;
            }
        }

        for (var i = 0; i < pool.Length; i++)
        {
            var gift = pool[i];
            if (!gift.active) continue;
            var progress = (now - gift.bornAt) / gift.duration;
            if (!gift.counted && progress >= .82f)
            {
                gift.counted = true;
                var previousCombo = combo;
                combo += gift.comboValue;
                comboPopAt = now;
                var milestoneValue = previousCombo < 50 && combo >= 50 ? 50 :
                    previousCombo < 30 && combo >= 30 ? 30 :
                    previousCombo < 20 && combo >= 20 ? 20 :
                    previousCombo < 10 && combo >= 10 ? 10 : 0;
                if (milestoneValue > 0)
                {
                    milestone = milestoneValue >= 50 ? "INSANE" :
                        milestoneValue >= 30
                        ? "WOW" : "GIFT COMBO";
                    milestoneUntil = now + .72f;
                }
            }
            if (progress >= 1f) gift.active = false;
        }
    }

    private void SpawnGift(float now, float rushAge)
    {
        var visible = 0;
        GiftFx slot = null;
        for (var i = 0; i < pool.Length; i++)
        {
            if (pool[i].active) visible++;
            else if (slot == null) slot = pool[i];
        }
        if (slot == null || visible >= MaxVisibleGiftFx) return;

        var tier = RandomValue();
        // Preserve the 3% surprise chance, but guarantee one readable finale.
        var big = tier >= .97f || (!spawnedBigGift && rushAge >= 5.35f);
        var medium = !big && tier >= .80f;
        Texture2D texture;
        string giftName;
        if (big && RandomValue() < .58f)
        {
            texture = rocketTexture;
            giftName = "ROCKET";
        }
        else if (big)
        {
            texture = supercarTexture;
            giftName = "SUPERCAR";
        }
        else if (medium)
        {
            var mediumIndex = RandomRange(0, 3);
            texture = mediumIndex == 0 ? goldMicTexture : mediumIndex == 1
                ? platinumRecordTexture : icedChainTexture;
            giftName = mediumIndex == 0 ? "GOLD MIC" : mediumIndex == 1
                ? "PLATINUM RECORD" : "ICED CHAIN";
        }
        else
        {
            texture = leanCupTexture;
            giftName = "LEAN CUP";
        }

        var source = RandomRange(0, 3);
        slot.active = true;
        slot.counted = false;
        slot.big = big;
        slot.medium = medium;
        slot.comboValue = big ? RandomRange(8, 13) : medium
            ? RandomRange(4, 7) : RandomRange(2, 5);
        slot.texture = texture;
        slot.giftName = giftName;
        slot.sender = RandomSender();
        slot.callout = giftName + "  ×1";
        slot.bornAt = now;
        slot.duration = big ? RandomRange(.92f, 1.22f) :
            RandomRange(.80f, 1.40f);
        slot.rotation = RandomRange(-16f, 16f);
        slot.spin = RandomRange(-46f, 46f);
        slot.start = source == 0 ? new Vector2(-.03f, .88f) : source == 1
            ? new Vector2(1.03f, .90f)
            : new Vector2(1.03f, RandomRange(.36f, .72f));
        slot.target = new Vector2(RandomRange(.48f, .67f),
            RandomRange(.15f, .29f));
        var midpoint = (slot.start + slot.target) * .5f;
        slot.control = midpoint + new Vector2(RandomRange(-.10f, .10f),
            RandomRange(-.18f, -.07f));
        spawned++;
        if (big)
        {
            spawnedBigGift = true;
            lastBigGiftAt = now;
        }

        if (audioSource == null || !audioSource.isActiveAndEnabled) return;
        if (big && bigGiftClip != null)
        {
            audioSource.pitch = 1f;
            audioSource.PlayOneShot(bigGiftClip, .72f);
            if (authoredRocketClip != null)
                audioSource.PlayOneShot(authoredRocketClip, .46f);
            if (authoredBoomClip != null)
                audioSource.PlayOneShot(authoredBoomClip, .58f);
            if (authoredCoinClip != null)
                audioSource.PlayOneShot(authoredCoinClip, .26f);
            lastGiftSfxAt = now;
        }
        else if (giftClip != null && now - lastGiftSfxAt >= .18f)
        {
            audioSource.pitch = RandomRange(.94f, 1.08f);
            audioSource.PlayOneShot(giftClip, .42f);
            if (authoredConfirmClip != null)
                audioSource.PlayOneShot(authoredConfirmClip,
                    medium ? .34f : .18f);
            if (medium && authoredCoinClip != null)
                audioSource.PlayOneShot(authoredCoinClip, .16f);
            lastGiftSfxAt = now;
        }
    }

    public void Draw(Rect room, Texture2D whiteTexture, GUIStyle baseStyle,
        Color rose, Color purple, Color accent)
    {
        if (!IsVisible || whiteTexture == null || baseStyle == null) return;
        var now = Time.unscaledTime;
        var age = active ? now - startedAt : RushDuration;
        var outro = ending ? Mathf.Clamp01((now - outroStartedAt) /
            OutroDuration) : 0f;
        var pulse = .5f + .5f * Mathf.Sin(now * 7.2f);
        var overlayAlpha = (active ? Mathf.Lerp(.08f, .16f, pulse) : .12f) *
                           (1f - outro);
        DrawEdgeGlow(room, whiteTexture, rose, purple, overlayAlpha);
        DrawLightSweep(room, whiteTexture, rose, age, outro);

        if (active && age <= .11f)
        {
            GUI.color = new Color(1f, .74f, .94f,
                (1f - age / .11f) * .18f);
            GUI.DrawTexture(room, whiteTexture);
            GUI.color = Color.white;
        }

        var target = new Vector2(room.x + room.width * .58f,
            room.y + room.height * .22f);
        for (var i = 0; i < pool.Length; i++)
            if (pool[i].active)
                DrawGift(pool[i], room, target, whiteTexture, baseStyle,
                    rose, accent);

        DrawPerformerReaction(room, whiteTexture, baseStyle, age, rose,
            accent);

        DrawRushHeader(room, whiteTexture, baseStyle, rose, purple, accent,
            age, outro);
    }

    private void DrawRushHeader(Rect room, Texture2D whiteTexture,
        GUIStyle baseStyle, Color rose, Color purple, Color accent,
        float age, float outro)
    {
        var titleAlpha = active ? age < 1.45f
            ? Mathf.Clamp01(1f - Mathf.Max(0f, age - 1.05f) / .40f) : 0f
            : 0f;
        if (titleAlpha > 0f)
        {
            var scale = age < .18f ? Mathf.Lerp(.70f, 1.15f, age / .18f) :
                age < .31f ? Mathf.Lerp(1.15f, 1f, (age - .18f) / .13f) : 1f;
            var titleStyle = new GUIStyle(baseStyle)
            {
                fontSize = Mathf.RoundToInt(42f * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(1f, 1f, 1f, titleAlpha) }
            };
            var rise = Mathf.SmoothStep(0f, 18f,
                Mathf.InverseLerp(.30f, 1.05f, age));
            GUI.Label(new Rect(room.center.x - 240f,
                room.y + 92f - rise, 480f, 72f), "GIFT RUSH!", titleStyle);
        }

        var labelAlpha = active ? Mathf.Clamp01((age - .78f) / .32f) :
            1f - outro;
        var status = new Rect(room.center.x - 82f, room.y + 12f, 164f, 27f);
        GUI.color = new Color(.18f, .035f, .24f, .92f * labelAlpha);
        GUI.DrawTexture(status, whiteTexture);
        GUI.color = Color.white;
        GUI.Label(status, "GIFT RUSH", new GUIStyle(baseStyle)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(1f, 1f, 1f, labelAlpha) }
        });

        var counterPop = Mathf.Clamp01(1f -
            (Time.unscaledTime - comboPopAt) / .22f);
        GUI.Label(new Rect(room.xMax - 238f, room.y + 41f, 216f, 34f),
            "GIFTS  $" + displayedIncome, new GUIStyle(baseStyle)
            {
                fontSize = Mathf.RoundToInt(18f + counterPop * 3f),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = accent }
            });
        var comboBoost = Mathf.Clamp01(1f -
            (Time.unscaledTime - comboPopAt) / .18f);
        GUI.Label(new Rect(room.x + 208f, room.y + 42f, 160f, 32f),
            "GIFT  ×" + combo, new GUIStyle(baseStyle)
            {
                fontSize = Mathf.RoundToInt(17f + comboBoost *
                    (combo >= 20 ? 6f : 4f)),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = rose }
            });
        if (Time.unscaledTime < milestoneUntil)
            GUI.Label(new Rect(room.center.x - 100f, room.y + 48f,
                200f, 34f), milestone, new GUIStyle(baseStyle)
                {
                    fontSize = combo >= 30 ? 24 : 18,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = Color.white }
                });
    }

    private static void DrawGift(GiftFx gift, Rect room, Vector2 target,
        Texture2D whiteTexture, GUIStyle baseStyle, Color rose, Color accent)
    {
        var progress = Mathf.Clamp01((Time.unscaledTime - gift.bornAt) /
                                     gift.duration);
        if (!gift.medium && !gift.big)
        {
            DrawSmallGiftNotification(gift, room, progress, whiteTexture,
                baseStyle, rose, accent);
            return;
        }
        var eased = 1f - Mathf.Pow(1f - progress, 3f);
        var start = ToPoint(room, gift.start);
        var control = ToPoint(room, gift.control);
        var end = target + new Vector2((gift.target.x - .58f) * room.width,
            (gift.target.y - .22f) * room.height);
        var inv = 1f - eased;
        var point = inv * inv * start + 2f * inv * eased * control +
                    eased * eased * end;
        var arrivalFade = Mathf.Clamp01((1f - progress) / .14f);
        var pop = progress < .24f ? Mathf.Lerp(.70f, 1.10f,
            progress / .24f) : Mathf.Lerp(1.10f, 1f,
            Mathf.InverseLerp(.24f, .62f, progress));
        if (progress > .86f) pop *= Mathf.Lerp(1f, .25f,
            Mathf.InverseLerp(.86f, 1f, progress));
        if (gift.big)
        {
            if (gift.giftName == "ROCKET")
            {
                point = Vector2.Lerp(new Vector2(room.x + 90f,
                        room.yMax + 42f),
                    new Vector2(room.xMax - 180f, room.y + 56f), eased);
            }
            else
            {
                point = Vector2.Lerp(new Vector2(room.x - 150f,
                        room.yMax - 105f),
                    new Vector2(room.center.x + 40f, room.yMax - 105f),
                    eased);
            }
        }
        var size = (gift.big ? 142f : 82f) * pop;
        var previous = GUI.matrix;
        GUIUtility.RotateAroundPivot(gift.rotation + gift.spin * progress,
            point);
        GUI.color = new Color(1f, 1f, 1f, arrivalFade);
        if (gift.texture != null)
            GUI.DrawTexture(new Rect(point.x - size * .5f,
                point.y - size * .5f, size, size), gift.texture,
                ScaleMode.ScaleToFit, true);
        GUI.matrix = previous;
        GUI.color = Color.white;

        if (progress > .14f && progress < .82f)
        {
            var bannerWidth = gift.big ? 300f : 244f;
            var banner = new Rect(room.center.x - bannerWidth * .5f,
                gift.big ? room.yMax - 58f : room.y + 80f,
                bannerWidth, gift.big ? 44f : 38f);
            GUI.color = new Color(.045f, .012f, .065f,
                arrivalFade * .94f);
            GUI.DrawTexture(banner, whiteTexture);
            GUI.color = new Color(rose.r, rose.g, rose.b,
                arrivalFade * .92f);
            GUI.DrawTexture(new Rect(banner.x, banner.y, 5f,
                banner.height), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(banner.x + 12f, banner.y + 2f,
                banner.width - 24f, 20f), gift.sender + " SENT A " +
                gift.giftName, new GUIStyle(baseStyle)
                {
                    fontSize = gift.big ? 15 : 13,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft,
                    normal = { textColor = Color.white }
                });
            GUI.Label(new Rect(banner.x + 12f, banner.y + 19f,
                banner.width - 24f, 20f), gift.callout,
                new GUIStyle(baseStyle)
                {
                    fontSize = gift.big ? 13 : 11,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft,
                    normal = { textColor = accent }
                });
        }
        if (gift.medium && progress > .78f)
        {
            var burst = Mathf.InverseLerp(.78f, 1f, progress);
            for (var i = 0; i < 7; i++)
            {
                var angle = i * Mathf.PI * 2f / 7f + .4f;
                var radius = burst * 40f;
                GUI.color = i % 2 == 0 ? rose : accent;
                GUI.DrawTexture(new Rect(point.x + Mathf.Cos(angle) * radius,
                    point.y + Mathf.Sin(angle) * radius, 5f, 5f), whiteTexture);
            }
            GUI.color = Color.white;
        }
    }

    private static void DrawSmallGiftNotification(GiftFx gift, Rect room,
        float progress, Texture2D whiteTexture, GUIStyle baseStyle,
        Color rose, Color accent)
    {
        var fadeIn = Mathf.Clamp01(progress / .12f);
        var fadeOut = Mathf.Clamp01((1f - progress) / .20f);
        var alpha = Mathf.Min(fadeIn, fadeOut);
        var lane = gift.comboValue % 3;
        var x = Mathf.Lerp(room.xMax + 30f, room.xMax - 272f,
            Mathf.SmoothStep(0f, 1f, fadeIn));
        var y = room.yMax - 84f - lane * 48f - progress * 18f;
        var panel = new Rect(x, y, 258f, 42f);
        GUI.color = new Color(.035f, .012f, .052f, alpha * .94f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(rose.r, rose.g, rose.b, alpha);
        GUI.DrawTexture(new Rect(panel.x, panel.y, 4f, panel.height),
            whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, alpha);
        if (gift.texture != null)
            GUI.DrawTexture(new Rect(panel.x + 7f, panel.y + 3f, 36f, 36f),
                gift.texture, ScaleMode.ScaleToFit, true);
        GUI.Label(new Rect(panel.x + 48f, panel.y + 2f, 202f, 20f),
            gift.sender + " SENT " + gift.giftName,
            new GUIStyle(baseStyle)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = new Color(1f, 1f, 1f, alpha) }
            });
        GUI.Label(new Rect(panel.x + 48f, panel.y + 20f, 202f, 18f),
            "GIFT  ×" + gift.comboValue, new GUIStyle(baseStyle)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = new Color(accent.r, accent.g,
                    accent.b, alpha) }
            });
        GUI.color = Color.white;
    }

    private void DrawPerformerReaction(Rect room, Texture2D whiteTexture,
        GUIStyle baseStyle, float rushAge, Color rose, Color accent)
    {
        var reactionAge = Mathf.Min(rushAge,
            Time.unscaledTime - lastBigGiftAt);
        if (reactionAge < 0f || reactionAge > 1.05f) return;
        var alpha = Mathf.Clamp01(reactionAge / .10f) *
                    Mathf.Clamp01((1.05f - reactionAge) / .22f);
        var bounce = Mathf.Sin(reactionAge * Mathf.PI * 3.2f) * 5f;
        var bubble = new Rect(room.center.x - 128f,
            room.y + 66f - bounce, 52f, 38f);
        GUI.color = new Color(.08f, .02f, .12f, alpha * .94f);
        GUI.DrawTexture(bubble, whiteTexture);
        GUI.color = new Color(rose.r, rose.g, rose.b, alpha);
        GUI.DrawTexture(new Rect(bubble.x, bubble.yMax - 4f,
            bubble.width, 4f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(bubble, "?!", new GUIStyle(baseStyle)
        {
            fontSize = 24,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(accent.r, accent.g,
                accent.b, alpha) }
        });
    }

    private static void DrawLightSweep(Rect room, Texture2D whiteTexture,
        Color rose, float age, float outro)
    {
        if (age < 0f || age > 1.05f) return;
        var p = Mathf.SmoothStep(0f, 1f, age / 1.05f);
        var x = Mathf.Lerp(room.x - 90f, room.xMax + 40f, p);
        GUI.color = new Color(rose.r, rose.g, rose.b,
            Mathf.Sin(p * Mathf.PI) * .20f * (1f - outro));
        GUI.DrawTexture(new Rect(x, room.y, 38f, room.height), whiteTexture);
        GUI.color = Color.white;
    }

    private string RandomSender()
    {
        var senders = new[] { "lilboy47", "MoneyMike", "BBQueen",
            "808kid", "NO_CAP", "kingofchat" };
        return senders[RandomRange(0, senders.Length)];
    }

    private static float Punch01(float age, float duration)
    {
        if (age < 0f || age >= duration) return 0f;
        var p = age / duration;
        return Mathf.Sin(p * Mathf.PI) * (1f - p * .28f);
    }

    private static Vector2 ToPoint(Rect rect, Vector2 normalized)
    {
        return new Vector2(rect.x + rect.width * normalized.x,
            rect.y + rect.height * normalized.y);
    }

    private static void DrawEdgeGlow(Rect room, Texture2D whiteTexture,
        Color rose, Color purple, float alpha)
    {
        GUI.color = new Color(rose.r, rose.g, rose.b, alpha);
        GUI.DrawTexture(new Rect(room.x, room.y, room.width, 9f), whiteTexture);
        GUI.DrawTexture(new Rect(room.x, room.yMax - 9f, room.width, 9f),
            whiteTexture);
        GUI.color = new Color(purple.r, purple.g, purple.b, alpha * .9f);
        GUI.DrawTexture(new Rect(room.x, room.y, 9f, room.height), whiteTexture);
        GUI.DrawTexture(new Rect(room.xMax - 9f, room.y, 9f, room.height),
            whiteTexture);
        GUI.color = Color.white;
    }

    private bool HasLiveGift()
    {
        for (var i = 0; i < pool.Length; i++)
            if (pool[i] != null && pool[i].active) return true;
        return false;
    }

    private float RandomValue()
    {
        return (float)visualRandom.NextDouble();
    }

    private float RandomRange(float minimum, float maximum)
    {
        return Mathf.Lerp(minimum, maximum, RandomValue());
    }

    private int RandomRange(int minimum, int maximum)
    {
        return visualRandom.Next(minimum, maximum);
    }

    private static AudioClip BuildFxClip(string clipName, float duration,
        float lowFrequency, float highFrequency, float amplitude)
    {
        const int sampleRate = 44100;
        var samples = Mathf.CeilToInt(duration * sampleRate);
        var data = new float[samples];
        uint noise = 2166136261u;
        for (var i = 0; i < samples; i++)
        {
            var t = i / (float)sampleRate;
            var progress = Mathf.Clamp01(t / duration);
            noise ^= noise << 13;
            noise ^= noise >> 17;
            noise ^= noise << 5;
            var hiss = (noise / (float)uint.MaxValue * 2f - 1f) *
                       Mathf.Exp(-t * 18f) * .08f;
            var frequency = Mathf.Lerp(lowFrequency, highFrequency,
                Mathf.SmoothStep(0f, 1f, progress));
            var tone = Mathf.Sin(Mathf.PI * 2f * frequency * t) *
                       Mathf.Exp(-t * 7f);
            data[i] = Mathf.Clamp((tone + hiss) * amplitude *
                Mathf.Clamp01((duration - t) / .035f), -.9f, .9f);
        }
        var clip = AudioClip.Create(clipName, samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private void OnDestroy()
    {
        if (startClip != null) Destroy(startClip);
        if (giftClip != null) Destroy(giftClip);
        if (bigGiftClip != null) Destroy(bigGiftClip);
    }
}
