using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class StyleArchiveEntry
{
    public string id;
    public string displayNameCN;
    public string displayNameEN;
    public string locationCN;
    public string locationEN;
    public string era;
    public string taglineCN;
    public string taglineEN;
    public string descriptionCN;
    public string descriptionEN;
    public string originCN;
    public string originEN;
    public string bpm;
    public string drumsCN;
    public string drumsEN;
    public string melodyCN;
    public string melodyEN;
    public string bassCN;
    public string bassEN;
    public string vocalCN;
    public string vocalEN;
    public string image;
    public string unlockId;

    public string DisplayName(bool english) =>
        english ? displayNameEN : displayNameCN;
    public string Location(bool english) => english ? locationEN : locationCN;
    public string Tagline(bool english) => english ? taglineEN : taglineCN;
    public string Description(bool english) =>
        english ? descriptionEN : descriptionCN;
    public string Origin(bool english) => english ? originEN : originCN;
    public string Drums(bool english) => english ? drumsEN : drumsCN;
    public string Melody(bool english) => english ? melodyEN : melodyCN;
    public string Bass(bool english) => english ? bassEN : bassCN;
    public string Vocal(bool english) => english ? vocalEN : vocalCN;
}

public static class StyleArchiveCatalog
{
    public static readonly IReadOnlyList<StyleArchiveEntry> Entries =
        new[]
        {
            new StyleArchiveEntry
            {
                id = "boom_bap", displayNameCN = "BOOM BAP",
                displayNameEN = "BOOM BAP", locationCN = "纽约",
                locationEN = "NEW YORK", era = "LATE 1980s–1990s",
                taglineCN = "旧采样，硬鼓，还有一个没地方躲的人声。",
                taglineEN = "Dusty samples. Hard drums. A rapper with nowhere to hide.",
                descriptionCN = "Boom Bap 是一种非常强调鼓和采样的 Hip-Hop 制作风格。名字本身就是对鼓声的模仿——“Boom”像 Kick，“Bap”像 Snare。",
                descriptionEN = "Boom Bap is built around hard drums and sampling. Its name imitates the beat itself: ‘boom’ for the kick and ‘bap’ for the snare.",
                originCN = "这种声音与 80 年代末到 90 年代的纽约 Hip-Hop 密切相关。制作人从 Soul、Funk、Jazz 唱片中截取片段，再重组为新的 Beat。",
                originEN = "It became closely associated with New York Hip-Hop in the late 1980s and 1990s. Producers chopped Soul, Funk and Jazz records into new beats.",
                bpm = "80–100", drumsCN = "突出的硬 Kick / Snare",
                drumsEN = "Hard, prominent kick / snare",
                melodyCN = "短 Sample 与 Loop", melodyEN = "Short chopped samples / loops",
                bassCN = "Bassline 常见；808 非核心", bassEN = "Basslines common; 808s not essential",
                vocalCN = "较干，强调 Flow 与歌词", vocalEN = "Dry; focused on flow and lyrics",
                image = "UI/RapArchive/BoomBap", unlockId = "boom_bap"
            },
            new StyleArchiveEntry
            {
                id = "jazz_hiphop", displayNameCN = "JAZZ HIP-HOP",
                displayNameEN = "JAZZ HIP-HOP", locationCN = "美国 · 东海岸",
                locationEN = "U.S. · EAST COAST", era = "LATE 1980s–1990s",
                taglineCN = "像有人把一箱 Jazz 唱片搬进了地下录音室。",
                taglineEN = "Someone dragged a crate of jazz records into the studio.",
                descriptionCN = "Jazz Hip-Hop，也常被叫做 Jazz Rap，把 Hip-Hop 的鼓、Rap 与 Jazz 的和声、乐器或采样结合起来。",
                descriptionEN = "Jazz Hip-Hop, often called Jazz Rap, combines Hip-Hop drums and rapping with Jazz harmony, instruments and samples.",
                originCN = "80 年代末到 90 年代，制作人开始大量采样 Jazz 唱片中的钢琴、萨克斯、Double Bass 和鼓，形成更松弛、温暖的 Groove。",
                originEN = "In the late 1980s and 1990s, producers sampled jazz piano, saxophone, upright bass and drums, shaping a warmer, looser groove.",
                bpm = "80–105", drumsCN = "经典 Hip-Hop Groove",
                drumsEN = "Classic Hip-Hop groove",
                melodyCN = "Jazz Piano / Sax / Trumpet", melodyEN = "Jazz piano / sax / trumpet",
                bassCN = "传统 Bass / Double Bass", bassEN = "Traditional or upright bass",
                vocalCN = "自然、松弛，留出空间", vocalEN = "Relaxed, natural, spacious",
                image = "UI/RapArchive/JazzHipHop", unlockId = "jazz_hiphop"
            },
            new StyleArchiveEntry
            {
                id = "trap", displayNameCN = "TRAP", displayNameEN = "TRAP",
                locationCN = "美国南部 · 亚特兰大",
                locationEN = "SOUTHERN U.S. · ATLANTA", era = "1990s–PRESENT",
                taglineCN = "808 在下面轰，Hi-Hat 在上面跑。",
                taglineEN = "808s underneath. Hi-hats running everywhere.",
                descriptionCN = "Trap 从美国南部 Hip-Hop 发展而来，后来成为现代 Rap 最主要的制作语言之一。深沉 808、快速 Hi-Hat 与稀疏鼓组最为醒目。",
                descriptionEN = "Trap grew out of Southern U.S. Hip-Hop and became a dominant language of modern Rap, marked by deep 808s, rapid hi-hats and sparse drums.",
                originCN = "它与 Atlanta 等南部城市关系密切，2000 年代形成鲜明声音，并在 2010 年代成为全球主流 Hip-Hop 的重要基础。",
                originEN = "Closely tied to Atlanta and the Southern rap scene, it took shape in the 2000s and became a global Hip-Hop foundation in the 2010s.",
                bpm = "120–160 / HALF-TIME", drumsCN = "简洁 Snare / Clap，快速 Hi-Hat Roll",
                drumsEN = "Sparse snare / clap, fast hi-hat rolls",
                melodyCN = "简单、阴暗、循环性强", melodyEN = "Simple, dark and repetitive",
                bassCN = "808 是核心元素", bassEN = "808 is a defining element",
                vocalCN = "Rap / Melodic Rap / Auto-Tune", vocalEN = "Rap / melodic rap / Auto-Tune",
                image = "UI/RapArchive/Trap", unlockId = "trap"
            },
            new StyleArchiveEntry
            {
                id = "emo_rap", displayNameCN = "EMO RAP",
                displayNameEN = "EMO RAP", locationCN = "网络 · SOUNDCLOUD 场景",
                locationEN = "INTERNET · SOUNDCLOUD SCENE", era = "2010s",
                taglineCN = "Trap 鼓，悲伤吉他，然后把所有情绪都写进去。",
                taglineEN = "Trap drums, sad guitars, and way too many feelings.",
                descriptionCN = "Emo Rap 把 Hip-Hop，尤其是 Trap 的制作方式，与 Emo、Pop Punk、Alternative Rock 的情绪和旋律结合起来。",
                descriptionEN = "Emo Rap combines Hip-Hop—especially Trap production—with the melodies and emotional language of Emo, Pop Punk and Alternative Rock.",
                originCN = "这种混合在 2010 年代的网络音乐与 SoundCloud 场景中变得醒目。音乐人把 Rap、Rock、Emo 与电子声音直接放进同一首歌。",
                originEN = "The hybrid became visible in the online and SoundCloud scenes of the 2010s, where Rap, Rock, Emo and electronic music shared one track.",
                bpm = "110–160", drumsCN = "通常来自 Trap",
                drumsEN = "Usually Trap-influenced",
                melodyCN = "Guitar / Piano / Ambient Pad", melodyEN = "Guitar / piano / ambient pads",
                bassCN = "808 常见，但不一定凶", bassEN = "808s common, not always aggressive",
                vocalCN = "唱 Rap 混合、Auto-Tune、失真", vocalEN = "Melodic rap, Auto-Tune, distortion",
                image = "UI/RapArchive/EmoRap", unlockId = "emo_rap"
            }
        };
}
