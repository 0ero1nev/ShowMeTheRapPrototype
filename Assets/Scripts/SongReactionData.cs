using System;
using System.Collections.Generic;
using UnityEngine;

public enum ViewerType
{
    Normie,
    UndergroundListener,
    EmoListener,
    MemeViewer,
    ProducerViewer
}

public enum SongPreviewEventType
{
    None,
    ChatArgument,
    SuddenViral,
    EmoWave
}

[Serializable]
public sealed class SongTags
{
    [Range(0f, 100f)] public float sad;
    [Range(0f, 100f)] public float aggressive;
    [Range(0f, 100f)] public float weird;
    [Range(0f, 100f)] public float mainstream;
    [Range(0f, 100f)] public float meme;
    [Range(0f, 100f)] public float dark;
    [Range(0f, 100f)] public float experimental;
    [Range(0f, 100f)] public float technical;

    public void Clamp()
    {
        sad = Mathf.Clamp(sad, 0f, 100f);
        aggressive = Mathf.Clamp(aggressive, 0f, 100f);
        weird = Mathf.Clamp(weird, 0f, 100f);
        mainstream = Mathf.Clamp(mainstream, 0f, 100f);
        meme = Mathf.Clamp(meme, 0f, 100f);
        dark = Mathf.Clamp(dark, 0f, 100f);
        experimental = Mathf.Clamp(experimental, 0f, 100f);
        technical = Mathf.Clamp(technical, 0f, 100f);
    }

    public SongTags Clone()
    {
        return new SongTags
        {
            sad = sad,
            aggressive = aggressive,
            weird = weird,
            mainstream = mainstream,
            meme = meme,
            dark = dark,
            experimental = experimental,
            technical = technical
        };
    }
}

[Serializable]
public sealed class AudienceReaction
{
    public float hype;
    public float confusion;
    public float hate;
    public float nicheLove;
    public float normieLike;

    public AudienceReaction Clone()
    {
        return new AudienceReaction
        {
            hype = hype,
            confusion = confusion,
            hate = hate,
            nicheLove = nicheLove,
            normieLike = normieLike
        };
    }
}

[Serializable]
public sealed class ChatMessage
{
    public string author = "";
    public string text = "";
    public ViewerType viewerType;
    public bool isNoise;
    public bool positive;
    public float delay;

    public ChatMessage Clone()
    {
        return new ChatMessage
        {
            author = author ?? "",
            text = text ?? "",
            viewerType = viewerType,
            isNoise = isNoise,
            positive = positive,
            delay = delay
        };
    }
}

[Serializable]
public sealed class ViewerAffinity
{
    public ViewerType viewerType;
    public float weight;

    public ViewerAffinity Clone()
    {
        return new ViewerAffinity { viewerType = viewerType, weight = weight };
    }
}

[Serializable]
public sealed class ReactionPool
{
    public ViewerType viewerType;
    public string[] likesEn = new string[0];
    public string[] dislikesEn = new string[0];
    public string[] likesZh = new string[0];
    public string[] dislikesZh = new string[0];
}

[Serializable]
public sealed class SongReactionData
{
    public SongTags songTags = new SongTags();
    public ViewerType[] viewerTypes = new ViewerType[0];
    public ReactionPool[] reactionPools = new ReactionPool[0];
}

[Serializable]
public sealed class CurrentLiveAudienceProfile
{
    public SongTags songTags = new SongTags();
    public AudienceReaction reaction = new AudienceReaction();
    public List<ViewerAffinity> viewers = new List<ViewerAffinity>();
    public List<ChatMessage> previewChat = new List<ChatMessage>();
    public SongPreviewEventType specialEvent;
    public int initialViewers = 140;
    public float growthMultiplier = 1f;
    public float breakoutMultiplier = 1f;
    public string chatMood = "mixed";

    public float WeightFor(ViewerType type)
    {
        if (viewers == null) return 0f;
        for (var i = 0; i < viewers.Count; i++)
            if (viewers[i] != null && viewers[i].viewerType == type)
                return viewers[i].weight;
        return 0f;
    }

    public ViewerType DominantViewer()
    {
        var type = ViewerType.Normie;
        var best = float.MinValue;
        if (viewers == null) return type;
        for (var i = 0; i < viewers.Count; i++)
        {
            var item = viewers[i];
            if (item == null || item.weight <= best) continue;
            best = item.weight;
            type = item.viewerType;
        }
        return type;
    }

    public CurrentLiveAudienceProfile Clone()
    {
        var clone = new CurrentLiveAudienceProfile
        {
            songTags = songTags == null ? new SongTags() : songTags.Clone(),
            reaction = reaction == null ? new AudienceReaction() : reaction.Clone(),
            specialEvent = specialEvent,
            initialViewers = initialViewers,
            growthMultiplier = growthMultiplier,
            breakoutMultiplier = breakoutMultiplier,
            chatMood = chatMood ?? "mixed"
        };
        if (viewers != null)
            for (var i = 0; i < viewers.Count; i++)
                if (viewers[i] != null) clone.viewers.Add(viewers[i].Clone());
        if (previewChat != null)
            for (var i = 0; i < previewChat.Count; i++)
                if (previewChat[i] != null)
                    clone.previewChat.Add(previewChat[i].Clone());
        return clone;
    }
}

public static class SongReactionGenerator
{
    private static readonly string[] NoiseEn =
    {
        "first", "what did I miss", "turn it up", "W chat",
        "anyone else here at 3AM", "bro read chat", "where is everybody",
        "headphones gang", "the room looks different", "wait for the drop"
    };

    private static readonly string[] NoiseZh =
    {
        "第一", "我错过什么了", "声音开大点", "弹幕集合",
        "凌晨三点还有人吗", "主播看看弹幕", "人呢", "耳机党报道",
        "房间是不是变了", "等一下落点"
    };

    private static readonly string[][] Authors =
    {
        new[] { "daily_scroll", "jayden", "mia.wav", "notabot" },
        new[] { "void", "basementrat", "tapehiss", "no_signal" },
        new[] { "lonelykid", "rainywindow", "2018again", "heart.zip" },
        new[] { "ratboy", "catonkeys", "lol.exe", "brainoffline" },
        new[] { "808doctor", "mixbus", "sidechain_sam", "roomtone" }
    };

    private static readonly ReactionPool[] Pools =
    {
        new ReactionPool
        {
            viewerType = ViewerType.Normie,
            likesEn = new[] { "this is catchy", "I can see this on TikTok", "finally something normal", "not bad", "okay this hook works", "I would replay this" },
            dislikesEn = new[] { "I don't understand this", "why does it sound like that", "can we get a normal beat", "this lost me", "too weird for the playlist" },
            likesZh = new[] { "这段挺上头", "短视频会用这个吧", "终于来首正常的", "还不错", "副歌真能记住", "这首我会重播" },
            dislikesZh = new[] { "没听懂", "为什么要做成这样", "能不能来点正常的", "这下跟丢了", "歌单不敢收" }
        },
        new ReactionPool
        {
            viewerType = ViewerType.UndergroundListener,
            likesEn = new[] { "this is actually insane", "finally someone doing something different", "don't let this become mainstream", "real underground stuff", "this sound has teeth", "keep it this strange" },
            dislikesEn = new[] { "label playlist music", "too safe", "heard this a hundred times", "where is the risk", "this belongs in a mall" },
            likesZh = new[] { "这个真有点疯", "终于有人做不一样的了", "别让这首变大众", "真地下东西", "这个声音会咬人", "就保持这么怪" },
            dislikesZh = new[] { "厂牌歌单味", "太安全了", "这套听过一百遍", "风险呢", "商场该放这个" }
        },
        new ReactionPool
        {
            viewerType = ViewerType.EmoListener,
            likesEn = new[] { "why does this hurt", "I remember 2018 again", "this sounds like a goodbye song", "bro made depression music", "that piano knows too much", "saving this for the walk home" },
            dislikesEn = new[] { "I feel absolutely nothing", "too clean to hurt", "where is the emotion", "this sounds happy by accident", "skip the fake sad voice" },
            likesZh = new[] { "为什么听得这么痛", "我又想起2018了", "像一首告别歌", "哥们做了首抑郁音乐", "这钢琴知道太多了", "留着回家路上听" },
            dislikesZh = new[] { "完全没感觉", "太干净了痛不起来", "情绪呢", "怎么意外地很开心", "别装伤心了" }
        },
        new ReactionPool
        {
            viewerType = ViewerType.MemeViewer,
            likesEn = new[] { "my cat started dancing", "what am I watching", "this is illegal", "I can't tell if this is genius or trash", "my brain stopped working", "bro cooked without a permit" },
            dislikesEn = new[] { "not even weird enough", "meme denied", "my cat went back to sleep", "zero chaos detected", "where is the cursed part" },
            likesZh = new[] { "我家猫开始跳舞了", "我在看什么", "这首违法了吧", "分不清是天才还是垃圾", "我大脑停机了", "无证下厨是吧" },
            dislikesZh = new[] { "还不够怪", "梗审核不通过", "我家猫又睡了", "没有检测到混乱", "邪门的部分呢" }
        },
        new ReactionPool
        {
            viewerType = ViewerType.ProducerViewer,
            likesEn = new[] { "that drum pattern tho", "the mix is crazy", "interesting sound design", "who made this?", "that texture is deliberate", "the low end actually works" },
            dislikesEn = new[] { "the mix is fighting itself", "drums need space", "interesting idea bad balance", "that low end is gone", "cool preset now finish the mix" },
            likesZh = new[] { "这个鼓组排列可以", "混音有点疯", "音色设计挺有意思", "谁做的", "这个质感是故意的", "低频居然成立" },
            dislikesZh = new[] { "混音在互相打架", "鼓需要点空间", "想法有意思平衡不行", "低频没了", "预设不错现在把混音做完" }
        }
    };

    public static SongReactionData CreateDefaultData(SongTags tags)
    {
        return new SongReactionData
        {
            songTags = tags == null ? new SongTags() : tags.Clone(),
            viewerTypes = (ViewerType[])Enum.GetValues(typeof(ViewerType)),
            reactionPools = Pools
        };
    }

    public static SongTags TagsFromSong(MusicFileData song)
    {
        if (song == null) return new SongTags();
        MusicDNASystem.EnsureAssetDNA(song);
        var dna = song.musicDNA ?? new MusicDNA();
        var mix = song.mixDNA ?? new MusicDNA();
        var darkness = Mathf.Max(song.darkness,
            Mathf.Max(dna.Get("darkness"), dna.Get("tone_darkness")));
        var aggression = Mathf.Max(song.aggression, dna.Get("aggression"));
        var weirdness = Mathf.Max(song.weirdness,
            Mathf.Max(song.chaos, Mathf.Max(dna.Get("weird"),
                dna.Get("weirdness"))));
        var experimental = Mathf.Max(dna.Get("experimental"),
            weirdness * .58f + Mathf.Max(song.chaos, dna.Get("chaos")) * .42f);
        experimental = Mathf.Clamp(experimental +
            Mathf.Max(0f, mix.Get("rawness")) * .18f, 0f, 100f);
        var sadness = Mathf.Max(dna.Get("sad"),
            Mathf.Max(dna.Get("sadness"), dna.Get("introspection") * .60f +
                dna.Get("emotion") * .25f + darkness * .15f));
        var clarity = dna.Get("clarity");
        var catchy = Mathf.Max(dna.Get("catchy"), dna.Get("hook"));
        var commercial = dna.Get("commercial");
        var mainstream = 48f + clarity * .18f + catchy * .30f +
                         commercial * .32f - weirdness * .34f -
                         experimental * .16f;
        var meme = Mathf.Max(dna.Get("meme"),
            Mathf.Max(dna.Get("viral"), weirdness * .58f +
                song.cuteness * .18f + catchy * .24f));
        var technical = Mathf.Max(song.mixQuality,
            Mathf.Max(dna.Get("technical"),
                Mathf.Max(dna.Get("sound_design"),
                    clarity * .52f + dna.Get("groove") * .28f +
                    experimental * .20f)));
        var tags = new SongTags
        {
            sad = sadness,
            aggressive = aggression,
            weird = weirdness,
            mainstream = mainstream,
            meme = meme,
            dark = darkness,
            experimental = experimental,
            technical = technical
        };
        tags.Clamp();
        song.songTags = tags.Clone();
        return tags;
    }

    public static CurrentLiveAudienceProfile Generate(SongTags source,
        int messageCount, int seed, bool english)
    {
        var tags = source == null ? new SongTags() : source.Clone();
        tags.Clamp();
        var random = new System.Random(seed);
        var profile = BuildProfile(tags);
        var count = Mathf.Clamp(messageCount, 10, 20);
        var taggedTarget = Mathf.RoundToInt(count * .70f);
        AppendEventChat(profile, english);

        while (profile.previewChat.Count < taggedTarget)
        {
            var type = PickViewer(profile, random);
            var affinity = profile.WeightFor(type);
            var positive = LikesSong(type, tags, affinity);
            var pool = Pools[(int)type];
            var lines = english
                ? positive ? pool.likesEn : pool.dislikesEn
                : positive ? pool.likesZh : pool.dislikesZh;
            AddFresh(profile.previewChat, new ChatMessage
            {
                author = Pick(Authors[(int)type], random),
                text = Pick(lines, random),
                viewerType = type,
                positive = positive,
                isNoise = false
            }, random, lines);
        }

        var noise = english ? NoiseEn : NoiseZh;
        while (profile.previewChat.Count < count)
        {
            var type = (ViewerType)random.Next(0, Pools.Length);
            AddFresh(profile.previewChat, new ChatMessage
            {
                author = Pick(Authors[(int)type], random),
                text = Pick(noise, random),
                viewerType = type,
                positive = true,
                isNoise = true
            }, random, noise);
        }

        for (var i = 0; i < profile.previewChat.Count; i++)
            profile.previewChat[i].delay = .18f + i * .34f;
        return profile;
    }

    public static SongPreviewEventType SpecialEventFor(SongTags tags)
    {
        if (tags == null) return SongPreviewEventType.None;
        if (tags.weird > 80f && tags.mainstream < 30f)
            return SongPreviewEventType.ChatArgument;
        if (tags.meme > 80f || IsUniqueCombination(tags))
            return SongPreviewEventType.SuddenViral;
        if (tags.sad > 78f && tags.dark > 62f)
            return SongPreviewEventType.EmoWave;
        return SongPreviewEventType.None;
    }

    private static CurrentLiveAudienceProfile BuildProfile(SongTags tags)
    {
        var reaction = new AudienceReaction
        {
            hype = Mathf.Clamp(tags.mainstream * .32f + tags.meme * .36f +
                tags.aggressive * .22f + tags.experimental * .10f, 0f, 100f),
            confusion = Mathf.Clamp(tags.weird * .58f +
                tags.experimental * .30f - tags.mainstream * .20f, 0f, 100f),
            hate = Mathf.Clamp(tags.weird * .26f + tags.aggressive * .20f +
                (100f - tags.mainstream) * .12f, 0f, 100f),
            nicheLove = Mathf.Clamp(tags.experimental * .38f +
                tags.weird * .30f + tags.dark * .17f + tags.sad * .15f,
                0f, 100f),
            normieLike = Mathf.Clamp(tags.mainstream * .86f -
                tags.weird * .34f - tags.experimental * .16f, -100f, 100f)
        };
        var specialEvent = SpecialEventFor(tags);
        if (specialEvent == SongPreviewEventType.ChatArgument)
        {
            reaction.hype = Mathf.Clamp(reaction.hype + 20f, 0f, 100f);
            reaction.confusion = Mathf.Clamp(reaction.confusion + 12f, 0f, 100f);
            reaction.nicheLove = Mathf.Clamp(reaction.nicheLove + 10f, 0f, 100f);
        }
        else if (specialEvent == SongPreviewEventType.SuddenViral)
            reaction.hype = Mathf.Clamp(reaction.hype + 28f, 0f, 100f);

        var weirdNiche = tags.weird >= 70f && tags.mainstream < 38f;
        var broad = tags.mainstream >= 62f && reaction.confusion < 45f;
        var ordinary = tags.mainstream >= 42f && tags.weird < 58f;
        var profile = new CurrentLiveAudienceProfile
        {
            songTags = tags.Clone(),
            reaction = reaction,
            specialEvent = specialEvent,
            initialViewers = broad ? 300 : weirdNiche ? 80 : ordinary ? 200 : 140,
            growthMultiplier = broad ? 1.16f : weirdNiche ? .82f : ordinary ? .88f : 1f,
            breakoutMultiplier = weirdNiche ? 1.75f :
                specialEvent == SongPreviewEventType.SuddenViral ? 1.55f : 1f,
            chatMood = reaction.confusion > 58f && reaction.nicheLove > 55f
                ? "divided" : reaction.hate > reaction.hype
                    ? "hostile" : reaction.normieLike > 42f
                        ? "positive" : "mixed"
        };
        for (var i = 0; i < Pools.Length; i++)
        {
            var type = (ViewerType)i;
            profile.viewers.Add(new ViewerAffinity
            {
                viewerType = type,
                weight = Affinity(type, tags)
            });
        }
        return profile;
    }

    private static float Affinity(ViewerType type, SongTags tags)
    {
        switch (type)
        {
            case ViewerType.Normie:
                return Mathf.Clamp(tags.mainstream * 1.08f -
                    tags.weird * .34f, 4f, 100f);
            case ViewerType.UndergroundListener:
                return Mathf.Clamp(tags.experimental * .42f +
                    tags.weird * .36f + tags.dark * .22f, 4f, 100f);
            case ViewerType.EmoListener:
                return Mathf.Clamp(tags.sad * .62f + tags.dark * .38f,
                    4f, 100f);
            case ViewerType.MemeViewer:
                return Mathf.Clamp(tags.meme * .58f + tags.weird * .42f,
                    4f, 100f);
            default:
                return Mathf.Clamp(tags.experimental * .48f +
                    tags.technical * .52f, 4f, 100f);
        }
    }

    private static bool LikesSong(ViewerType type, SongTags tags,
        float affinity)
    {
        if (type == ViewerType.Normie && tags.weird > tags.mainstream + 12f)
            return false;
        if (type == ViewerType.UndergroundListener &&
            tags.mainstream > 76f && tags.experimental < 42f)
            return false;
        if (type == ViewerType.EmoListener && tags.sad < 34f) return false;
        if (type == ViewerType.MemeViewer && tags.meme + tags.weird < 74f)
            return false;
        if (type == ViewerType.ProducerViewer && tags.technical < 38f)
            return false;
        return affinity >= 48f;
    }

    private static ViewerType PickViewer(CurrentLiveAudienceProfile profile,
        System.Random random)
    {
        var total = 0f;
        for (var i = 0; i < profile.viewers.Count; i++)
            total += 14f + profile.viewers[i].weight;
        var roll = (float)random.NextDouble() * total;
        for (var i = 0; i < profile.viewers.Count; i++)
        {
            roll -= 14f + profile.viewers[i].weight;
            if (roll <= 0f) return profile.viewers[i].viewerType;
        }
        return ViewerType.Normie;
    }

    private static bool IsUniqueCombination(SongTags tags)
    {
        var extremes = 0;
        if (tags.sad > 72f) extremes++;
        if (tags.aggressive > 72f) extremes++;
        if (tags.weird > 72f) extremes++;
        if (tags.dark > 72f) extremes++;
        if (tags.experimental > 72f) extremes++;
        if (tags.mainstream > 72f) extremes++;
        return extremes >= 3 && tags.weird + tags.experimental > 125f;
    }

    private static void AppendEventChat(CurrentLiveAudienceProfile profile,
        bool english)
    {
        if (profile.specialEvent == SongPreviewEventType.ChatArgument)
        {
            AddEvent(profile, ViewerType.Normie, "playlistkid",
                english ? "this is garbage" : "这什么垃圾");
            AddEvent(profile, ViewerType.UndergroundListener, "void",
                english ? "you don't understand art" : "你根本不懂艺术");
            AddEvent(profile, ViewerType.MemeViewer, "ratboy",
                english ? "fight fight fight" : "打起来打起来");
        }
        else if (profile.specialEvent == SongPreviewEventType.SuddenViral)
        {
            AddEvent(profile, ViewerType.MemeViewer, "lol.exe",
                english ? "bro accidentally made a hit" : "哥们不小心做了首爆款");
            AddEvent(profile, ViewerType.Normie, "daily_scroll",
                english ? "everyone is using this sound" : "所有人都在用这个声音");
        }
        else if (profile.specialEvent == SongPreviewEventType.EmoWave)
        {
            AddEvent(profile, ViewerType.EmoListener, "lonelykid",
                english ? "chat went quiet for this one" : "弹幕听到这里都安静了");
            AddEvent(profile, ViewerType.EmoListener, "rainywindow",
                english ? "this one found the exact bruise" : "这首刚好按到那块伤口");
        }
    }

    private static void AddEvent(CurrentLiveAudienceProfile profile,
        ViewerType type, string author, string text)
    {
        profile.previewChat.Add(new ChatMessage
        {
            author = author,
            text = text,
            viewerType = type,
            positive = type != ViewerType.Normie,
            isNoise = false
        });
    }

    private static void AddFresh(List<ChatMessage> output,
        ChatMessage message, System.Random random, string[] alternatives)
    {
        for (var attempt = 0; attempt < alternatives.Length; attempt++)
        {
            var duplicate = false;
            for (var i = 0; i < output.Count; i++)
                if (output[i].text == message.text) duplicate = true;
            if (!duplicate) break;
            message.text = Pick(alternatives, random);
        }
        output.Add(message);
    }

    private static string Pick(string[] values, System.Random random)
    {
        return values == null || values.Length == 0
            ? "..." : values[random.Next(0, values.Length)];
    }
}
