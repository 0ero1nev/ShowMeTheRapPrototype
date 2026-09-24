using NUnit.Framework;
using UnityEngine;

public sealed class VoiceChangerVibeTests
{
    private static VoiceFxRenderSettings Fx(bool enabled = true,
        float voice = .5f, float correction = 0f, float texture = 0f,
        float space = .5f)
    {
        return HyperVocalEffect.ResolveMacros(enabled, correction, texture,
            space, voice);
    }

    [Test]
    public void DisabledChanger_ProducesNoModifier()
    {
        var result = VoiceChangerVibePolicy.Evaluate(Fx(enabled: false));
        Assert.AreEqual(0f, result.modifier.dark);
        Assert.AreEqual(0f, result.naturalnessPenalty);
        Assert.AreEqual(0f, result.chaosPenalty);
    }

    [Test]
    public void LowVoice_RaisesDarkAndEmotional()
    {
        // Moderate low voice (below the extreme band): dark/emotional rise
        // without the extreme-retune digital/aggressive surcharge.
        var result = VoiceChangerVibePolicy.Evaluate(Fx(voice: .2f));
        Assert.That(result.modifier.dark, Is.GreaterThan(6f));
        Assert.That(result.modifier.emotional, Is.GreaterThan(4f));
        Assert.That(result.modifier.digital, Is.LessThan(1f),
            "moderately lowering pitch does not read digital");
    }

    [Test]
    public void HighVoice_RaisesDigitalAndCatchy()
    {
        var result = VoiceChangerVibePolicy.Evaluate(Fx(voice: 1f));
        Assert.That(result.modifier.digital,
            Is.GreaterThanOrEqualTo(14f),
            "a maxed voice macro pushes digital to the tier cap");
        Assert.That(result.modifier.catchy, Is.GreaterThan(10f));
        Assert.That(result.modifier.dreamy, Is.GreaterThan(6f));
    }

    [Test]
    public void GentleTune_Polishes_HeavyTune_CoolsEmotion()
    {
        var gentle = VoiceChangerVibePolicy.Evaluate(Fx(correction: .3f));
        Assert.That(gentle.modifier.emotional, Is.GreaterThan(0f));
        Assert.That(gentle.modifier.digital, Is.EqualTo(0f).Within(.01f));

        var heavy = VoiceChangerVibePolicy.Evaluate(Fx(correction: 1f));
        Assert.That(heavy.modifier.digital,
            Is.GreaterThanOrEqualTo(14f),
            "a maxed correction macro pushes digital to the tier cap");
        Assert.That(heavy.modifier.emotional, Is.LessThan(0f),
            "over-tuned vocals lose emotion");
        Assert.That(heavy.modifier.catchy, Is.GreaterThan(10f));
    }

    [Test]
    public void BrokenTexture_AddsDigitalAndChaos_CleanTextureStaysCatchy()
    {
        var broken = VoiceChangerVibePolicy.Evaluate(Fx(texture: 1f));
        Assert.That(broken.modifier.digital,
            Is.GreaterThanOrEqualTo(14f),
            "a broken texture saturates digital at the tier cap");
        Assert.That(broken.modifier.aggressive, Is.GreaterThan(6f));
        Assert.That(broken.chaosPenalty, Is.GreaterThan(10f));

        var clean = VoiceChangerVibePolicy.Evaluate(Fx(texture: 0f));
        Assert.That(clean.modifier.catchy, Is.GreaterThan(5f));
        Assert.AreEqual(0f, clean.chaosPenalty);
    }

    [Test]
    public void Space_FocusedVsWide()
    {
        var wide = VoiceChangerVibePolicy.Evaluate(Fx(space: 1f));
        Assert.That(wide.modifier.dreamy, Is.GreaterThan(12f));
        var focused = VoiceChangerVibePolicy.Evaluate(Fx(space: 0f));
        Assert.That(focused.modifier.emotional, Is.GreaterThan(5f));
        Assert.That(focused.modifier.dark, Is.GreaterThan(3f));
    }

    [Test]
    public void TierCap_LimitsEveryDimension()
    {
        // Stack every macro to the extreme: no dimension may exceed the
        // current tier cap, so strong gear never becomes a free god roll.
        var result = VoiceChangerVibePolicy.Evaluate(Fx(voice: 1f,
            correction: 1f, texture: 1f, space: 1f));
        var cap = VoiceChangerVibePolicy.CapFor(VoiceChangerVibePolicy
            .CurrentTier);
        foreach (var value in result.modifier.ToArray())
            Assert.That(value, Is.InRange(-cap, cap));
        Assert.That(result.naturalnessPenalty, Is.GreaterThan(0f),
            "extreme retuning costs naturalness");
    }

    [Test]
    public void Blend_AppliesThirtyPercentTintWithoutErasingOriginal()
    {
        // Spec: plain rap Emotional 50 / Dark 40 / Digital 20 with a deep
        // premium changer (Emotional 80 / Dark 90 / Digital 30) ->
        // Emotional 59, Dark 55. Capped at the current tier the modifier
        // is smaller, but the blend arithmetic must hold exactly.
        var original = new VibeProfile
        {
            emotional = 50f, dark = 40f, digital = 20f, catchy = 60f
        };
        var modifier = new VibeProfile
        {
            emotional = 24f, dark = 25f, digital = 9f, catchy = 10f
        };
        var blended = VoiceChangerVibePolicy.Blend(original, modifier);

        Assert.That(blended.emotional,
            Is.EqualTo(50f + 24f * .3f).Within(.01f));
        Assert.That(blended.dark,
            Is.EqualTo(40f + 25f * .3f).Within(.01f));
        Assert.That(blended.digital,
            Is.EqualTo(20f + 9f * .3f).Within(.01f));
        Assert.That(blended.emotional, Is.LessThan(70f));
        // Null passthrough.
        Assert.AreSame(original, VoiceChangerVibePolicy.Blend(original, null));
    }

    [Test]
    public void DisabledFx_IsExactValuePassthrough()
    {
        var original = new VibeProfile
        {
            energetic = 61f, catchy = 88f, digital = 52f
        };
        var disabled = VoiceChangerVibePolicy.Evaluate(Fx(enabled: false));
        var result = VoiceChangerVibePolicy.Blend(original,
            disabled.modifier);

        Assert.That(result.energetic, Is.EqualTo(61f).Within(.01f));
        Assert.That(result.catchy, Is.EqualTo(88f).Within(.01f));
        Assert.That(result.digital, Is.EqualTo(52f).Within(.01f));
    }

    [Test]
    public void ScreenshotFxSettings_VisiblyChangeFinishedValues()
    {
        var original = new VibeProfile
        {
            energetic = 61f, catchy = 88f, digital = 52f
        };
        var enabled = VoiceChangerVibePolicy.Evaluate(
            Fx(voice: .76f, correction: .70f, texture: .76f, space: .42f));
        var result = VoiceChangerVibePolicy.Blend(original,
            enabled.modifier);

        Assert.That(result.catchy, Is.GreaterThan(original.catchy + 2f));
        Assert.That(result.digital, Is.GreaterThan(original.digital + 4f));
    }
}
