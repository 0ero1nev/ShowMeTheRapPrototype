using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Curated boss voice library. The analyzer decides what happened; this class
/// only chooses a fitting line, avoids recently used template IDs, and fills
/// player-specific details into the chosen template.
/// </summary>
public static class BossReactionPool
{
    private sealed class ReactionTemplate
    {
        public readonly string id;
        public readonly string chinese;
        public readonly string english;

        public ReactionTemplate(string id, string chinese, string english)
        {
            this.id = id;
            this.chinese = chinese;
            this.english = english;
        }
    }

    private static ReactionTemplate T(string id, string chinese, string english)
    {
        return new ReactionTemplate(id, chinese, english);
    }

    private static readonly ReactionTemplate[] WeirdTokenResponses =
    {
        T("weird_01", "等一下，{word}是什么意思？", "WAIT—WHAT DOES {word} MEAN?"),
        T("weird_02", "你怎么突然开始{word}了？", "WHY DID YOU SUDDENLY START DOING {word}?"),
        T("weird_03", "我错过什么了吗？{word}已经是新黑话了？", "DID I MISS SOMETHING? IS {word} NEW SLANG NOW?"),
        T("weird_04", "前面都能听懂，到{word}我掉线了。", "I FOLLOWED YOU RIGHT UP TO {word}. THAT'S WHERE YOU LOST ME."),
        T("weird_05", "你最好告诉我{word}有什么深意。", "YOU'D BETTER TELL ME {word} HAS SOME DEEP MEANING."),
        T("weird_06", "{word}？行，我先假装你懂自己在写什么。", "{word}? FINE. I'LL PRETEND YOU KNOW WHAT YOU WROTE."),
        T("weird_07", "以后有人问{word}是什么意思，你自己解释。", "WHEN PEOPLE ASK WHAT {word} MEANS, YOU'RE EXPLAINING IT."),
        T("weird_08", "你要是把{word}唱火了，我给你道歉。", "IF YOU MAKE {word} A HIT, I'LL APOLOGIZE."),
        T("weird_09", "我已经能想象评论区全在问{word}是什么了。", "I CAN ALREADY SEE THE COMMENTS ASKING WHAT {word} IS."),
        T("weird_10", "这个{word}放这里，像键盘突然插了一句嘴。", "{word} SITS THERE LIKE THE KEYBOARD INTERRUPTED YOUR VERSE."),
        T("weird_11", "最后就一个“{word}”？你歌词写完了还是验证码没输完？", "YOU ENDED ON ‘{word}’? DID YOU FINISH THE VERSE OR FORGET THE CAPTCHA?")
    };

    private static readonly ReactionTemplate[] RepeatedWordResponses =
    {
        T("repeat_01", "你是真的很喜欢“{word}”啊。", "YOU REALLY LOVE ‘{word}’, HUH?"),
        T("repeat_02", "“{word}”今天出场费挺高，四句来了三次。", "‘{word}’ MUST HAVE A BIG APPEARANCE FEE. IT'S IN HALF THE VERSE."),
        T("repeat_03", "我知道你想说{word}，不用每句提醒我。", "I KNOW YOU MEAN {word}. YOU DON'T HAVE TO REMIND ME EVERY LINE."),
        T("repeat_04", "再来一次{word}，它都能单独发张专辑了。", "ONE MORE {word} AND IT CAN DROP A SOLO ALBUM."),
        T("repeat_05", "你这不是押韵，你这是抓着“{word}”不撒手。", "THAT'S NOT RHYMING. THAT'S HOLDING ‘{word}’ HOSTAGE."),
        T("repeat_06", "“{word}”被你用得快没电了。", "YOU'VE USED ‘{word}’ UNTIL ITS BATTERY IS DYING."),
        T("repeat_07", "换个词吧，“{word}”已经加班了。", "PICK ANOTHER WORD. ‘{word}’ IS ALREADY WORKING OVERTIME."),
        T("repeat_08", "你词库里今天是不是只剩“{word}”？", "IS ‘{word}’ THE ONLY THING LEFT IN YOUR VOCABULARY TODAY?"),
        T("repeat_09", "重复可以有记忆点，你这个“{word}”已经开始洗脑了。", "REPETITION CAN STICK. THIS MUCH ‘{word}’ IS BRAINWASHING."),
        T("repeat_10", "行，我现在闭眼都知道下一句又有“{word}”。", "FINE. I CAN CLOSE MY EYES AND KNOW ‘{word}’ IS COMING AGAIN."),
        T("repeat_11", "“{word}”的戏份已经比其他词加起来都多了。", "‘{word}’ HAS MORE SCREEN TIME THAN THE REST OF THE WORDS COMBINED.")
    };

    private static readonly ReactionTemplate[] LowEffortResponses =
    {
        T("lazy_01", "你这是真写完了，还是手滑提交了？", "DID YOU FINISH WRITING, OR DID YOUR HAND SLIP ON SUBMIT?"),
        T("lazy_02", "后面这句……你确定要留？", "THAT LAST LINE... YOU SURE YOU WANT TO KEEP IT?"),
        T("lazy_03", "我看得出来，你最后已经放弃挣扎了。", "I CAN SEE EXACTLY WHERE YOU GAVE UP."),
        T("lazy_04", "前面还像首歌，后面开始像密码。", "IT STARTED LIKE A SONG AND ENDED LIKE A PASSWORD."),
        T("lazy_05", "你是不是写到一半去接电话了？", "DID YOU TAKE A PHONE CALL HALFWAY THROUGH WRITING?"),
        T("lazy_06", "这句我读了三遍，还是决定怪我自己。", "I READ THAT THREE TIMES AND DECIDED TO BLAME MYSELF."),
        T("lazy_07", "行，至少你交稿速度挺快。", "WELL, AT LEAST YOU TURNED IT IN FAST."),
        T("lazy_08", "你对歌词字数是不是有什么私人恩怨？", "DO YOU HAVE A PERSONAL GRUDGE AGAINST WORD COUNTS?"),
        T("lazy_09", "我本来想分析一下，后来发现没什么能分析的。", "I WAS GOING TO ANALYZE IT. THEN I FOUND NOTHING TO ANALYZE."),
        T("lazy_10", "你这是极简主义？也太极简了。", "MINIMALISM? THIS IS A LITTLE TOO MINIMAL."),
        T("lazy_11", "很好，成功让我不知道该从哪句开始骂。", "IMPRESSIVE. YOU GAVE ME SO LITTLE I DON'T KNOW WHERE TO START." )
    };

    private static readonly ReactionTemplate[] StrongRhymeResponses =
    {
        T("rhyme_01", "“{word1}、{word2}”，这串可以。", "‘{word1}, {word2}’—THAT CHAIN WORKS."),
        T("rhyme_02", "“{word1}、{word2}”这几个尾音接得挺顺，先别乱改。", "‘{word1}, {word2}’ CONNECT CLEAN. DON'T MESS WITH THEM YET."),
        T("rhyme_03", "这次韵脚终于是你在控制，不是韵脚控制你。", "THIS TIME YOU CONTROLLED THE RHYME INSTEAD OF THE RHYME CONTROLLING YOU."),
        T("rhyme_04", "“{word1}”接“{word2}”，听着像一口气写出来的。", "‘{word1}’ INTO ‘{word2}’ SOUNDS LIKE IT CAME IN ONE BREATH."),
        T("rhyme_05", "这组尾巴咬得挺紧，唱出来应该舒服。", "THOSE ENDINGS LOCK TOGETHER. THEY SHOULD FEEL GOOD TO RAP."),
        T("rhyme_06", "这个韵找对了，后面继续往这个音上靠。", "YOU FOUND THE RIGHT RHYME. KEEP LEANING INTO THAT SOUND."),
        T("rhyme_07", "这一段有点东西，尤其是“{word1}”接“{word2}”。", "THERE'S SOMETHING HERE, ESPECIALLY ‘{word1}’ INTO ‘{word2}’."),
        T("rhyme_08", "“{word1}、{word2}”放一起，我已经能听见Flow了。", "PUT ‘{word1}, {word2}’ TOGETHER AND I CAN ALREADY HEAR THE FLOW."),
        T("rhyme_09", "别动“{word1}、{word2}”这组韵，先录一次看看。", "DON'T TOUCH THE ‘{word1}, {word2}’ RHYME. RECORD IT ONCE FIRST."),
        T("rhyme_10", "这次不是硬押，“{word1}”接“{word2}”算你过关。", "THAT ISN'T A FORCED RHYME. ‘{word1}’ INTO ‘{word2}’ PASSES."),
        T("rhyme_11", "“{word1}、{word2}”扣得够稳，这段能留。", "‘{word1}, {word2}’ LOCK TOGETHER. KEEP THAT PART.")
    };

    private static readonly ReactionTemplate[] ForcedRhymeResponses =
    {
        T("forced_01", "我知道你想押韵，但也不用把“{word}”硬拖进来。", "I KNOW YOU WANTED THE RHYME, BUT YOU DIDN'T HAVE TO DRAG ‘{word}’ IN."),
        T("forced_02", "这个韵是押上了，意思也没了。", "THE RHYME LANDED. THE MEANING DIDN'T."),
        T("forced_03", "你为了这个尾音牺牲得有点多。", "YOU SACRIFICED A LOT FOR THAT ENDING."),
        T("forced_04", "韵没问题，问题是为什么突然出现“{word}”？", "THE RHYME IS FINE. WHY DID ‘{word}’ SUDDENLY APPEAR?"),
        T("forced_05", "你不能因为“{word}”押韵就什么都往歌里塞。", "YOU CAN'T PUT ‘{word}’ IN THE SONG JUST BECAUSE IT RHYMES."),
        T("forced_06", "“{word}”一出现，我前面听的故事全断了。", "THE MOMENT ‘{word}’ SHOWED UP, THE WHOLE STORY BROKE."),
        T("forced_07", "押韵不是“{word}”的免死金牌。", "RHYMING ISN'T A FREE PASS FOR ‘{word}’."),
        T("forced_08", "“{word}”听起来顺，想起来怪。", "‘{word}’ SOUNDS SMOOTH AND MAKES NO SENSE AFTERWARD."),
        T("forced_09", "这个“{word}”是嘴上过去了，脑子没过去。", "‘{word}’ GOT PAST THE MOUTH, NOT THE BRAIN."),
        T("forced_10", "“{word}”属于：能押，但没必要。", "‘{word}’ IS THE DEFINITION OF: IT RHYMES, BUT WHY?"),
        T("forced_11", "为了押这一下把“{word}”请来，代价有点大。", "INVITING ‘{word}’ JUST TO LAND THAT RHYME COST TOO MUCH.")
    };

    private static readonly ReactionTemplate[] TopicMismatchResponses =
    {
        T("topic_01", "我们刚才聊的是“{topic}”，对吧？", "WE WERE TALKING ABOUT ‘{topic}’, RIGHT?"),
        T("topic_02", "怎么突然聊到“{word}”了？", "HOW DID WE SUDDENLY GET TO ‘{word}’?"),
        T("topic_03", "“{word}”这个转弯，我一点准备都没有。", "I WAS NOT READY FOR THE TURN INTO ‘{word}’."),
        T("topic_04", "你从“{topic}”是怎么一路写到“{word}”的？", "HOW DID YOU GET FROM ‘{topic}’ ALL THE WAY TO ‘{word}’?"),
        T("topic_05", "前面还是一首歌，到“{word}”这里突然换节目了。", "IT WAS A SONG UNTIL ‘{word}’ CHANGED THE WHOLE PROGRAM."),
        T("topic_06", "我以为你要讲“{topic}”，结果你开始讲“{word}”。", "I THOUGHT THIS WAS ABOUT ‘{topic}’. NOW WE'RE TALKING ABOUT ‘{word}’."),
        T("topic_07", "“{word}”单独看没问题，放这里像走错录音棚了。", "‘{word}’ IS FINE ALONE. HERE IT SOUNDS LIKE IT WALKED INTO THE WRONG STUDIO."),
        T("topic_08", "主题已经走远了，你要不要追一下？", "THE THEME IS WALKING AWAY. YOU MIGHT WANT TO CATCH IT."),
        T("topic_09", "你这剧情转得比Beat还快。", "YOUR STORY TURNED FASTER THAN THE BEAT."),
        T("topic_10", "行，但你得想办法让我相信“{word}”跟“{topic}”有关系。", "FINE, BUT MAKE ME BELIEVE ‘{word}’ BELONGS IN A SONG ABOUT ‘{topic}’."),
        T("topic_11", "任务主题还在这里，“{word}”已经坐末班车去别处了。", "THE BRIEF IS STILL HERE. ‘{word}’ TOOK THE LAST TRAIN SOMEWHERE ELSE.")
    };

    private static readonly ReactionTemplate[] StrongLineResponses =
    {
        T("strong_01", "“{line}”——这句留着。", "‘{line}’—KEEP THAT LINE."),
        T("strong_02", "前面先不说，“{line}”这句有东西。", "FORGET THE REST FOR A SECOND. ‘{line}’ HAS SOMETHING."),
        T("strong_03", "“{line}”这句我记住了，其他几句往它这个水平靠。", "I REMEMBERED ‘{line}’. MAKE THE OTHER LINES REACH THAT LEVEL."),
        T("strong_04", "到“{line}”这里，我终于抬头了。", "‘{line}’ IS WHERE YOU FINALLY MADE ME LOOK UP."),
        T("strong_05", "“{line}”像你自己的话。", "‘{line}’ SOUNDS LIKE YOUR OWN WORDS."),
        T("strong_06", "“{line}”别改，我想听你怎么唱。", "DON'T CHANGE ‘{line}’. I WANT TO HEAR HOW YOU RAP IT."),
        T("strong_07", "如果整段都像“{line}”，我们就有歌了。", "IF THE WHOLE VERSE SOUNDED LIKE ‘{line}’, WE'D HAVE A SONG."),
        T("strong_08", "“{line}”这里突然活了。", "THE VERSE CAME ALIVE AT ‘{line}’."),
        T("strong_09", "“{line}”有画面，继续往这儿写。", "‘{line}’ HAS AN IMAGE. KEEP WRITING TOWARD IT."),
        T("strong_10", "行，就冲“{line}”这句，我再给你一次机会。", "FINE. ‘{line}’ BOUGHT YOU ANOTHER CHANCE."),
        T("strong_11", "歌停了我还记得“{line}”。围着这句往下写。", "I STILL HEAR ‘{line}’ AFTER THE TRACK STOPS. BUILD AROUND IT.")
    };

    private static readonly ReactionTemplate[] GenericResponses =
    {
        T("generic_01", "都对，但我听完记不住一句。", "IT'S ALL CORRECT, AND I CAN'T REMEMBER A SINGLE LINE."),
        T("generic_02", "没毛病，也没什么让我停下来的地方。", "NOTHING IS WRONG. NOTHING MAKES ME STOP EITHER."),
        T("generic_03", "这几句谁都能写，所以还不像你写的。", "ANYONE COULD WRITE THESE LINES. THEY DON'T SOUND LIKE YOU YET."),
        T("generic_04", "道理我懂，给我点只有你能说出来的东西。", "I GET THE MESSAGE. GIVE ME SOMETHING ONLY YOU COULD SAY."),
        T("generic_05", "像歌词模板，还没像一首你的歌。", "IT SOUNDS LIKE A LYRIC TEMPLATE, NOT YOUR SONG YET."),
        T("generic_06", "别只告诉我“{word}”，告诉我你到底经历了什么。", "DON'T JUST TELL ME ‘{word}’. TELL ME WHAT ACTUALLY HAPPENED."),
        T("generic_07", "现在很安全，安全得有点无聊。", "THIS IS SAFE. SAFE ENOUGH TO BE BORING."),
        T("generic_08", "意思到了，画面没到。", "THE MESSAGE ARRIVED. THE IMAGE DIDN'T."),
        T("generic_09", "这几句换个人唱也成立，那就有问题了。", "ANYONE COULD RAP THESE LINES. THAT'S THE PROBLEM."),
        T("generic_10", "我需要一句能让我记住你的。", "I NEED ONE LINE THAT MAKES ME REMEMBER YOU."),
        T("generic_11", "“{word}”这道理没错，但它还不是你的故事。", "‘{word}’ ISN'T WRONG. IT JUST ISN'T YOUR STORY YET.")
    };

    private static readonly ReactionTemplate[] TooShortResponses =
    {
        T("short_01", "最后这个“{word}”……你是真舍不得多写两个字。", "THAT LAST ‘{word}’... YOU REALLY COULDN'T SPARE TWO MORE WORDS?"),
        T("short_02", "“{word}”这句短得我差点以为游戏卡了。", "‘{word}’ WAS SO SHORT I THOUGHT THE GAME FROZE."),
        T("short_03", "“{word}”刚开始就结束了。", "‘{word}’ ENDED THE MOMENT IT STARTED."),
        T("short_04", "这不是一句，这是一个关键词：“{word}”。", "THAT'S NOT A LINE. THAT'S A KEYWORD: ‘{word}’."),
        T("short_05", "前面铺这么久，就给我一个“{word}”？", "ALL THAT BUILDUP, AND YOU GIVE ME ONE ‘{word}’?"),
        T("short_06", "“{word}”这句像预算突然没了。", "THE BUDGET RAN OUT RIGHT AT ‘{word}’."),
        T("short_07", "“{word}”？我还在等后半句呢。", "‘{word}’? I'M STILL WAITING FOR THE REST OF THE LINE."),
        T("short_08", "你是不是觉得“{word}”自己能撑住全场？", "YOU THINK ‘{word}’ CAN CARRY THE WHOLE STAGE ALONE?"),
        T("short_09", "“{word}”够狠，就是有点太省。", "‘{word}’ HITS HARD. IT'S ALSO WAY TOO CHEAP."),
        T("short_10", "一个“{word}”就收工，留白艺术是吧。", "ONE ‘{word}’ AND YOU CLOCK OUT. NEGATIVE SPACE, HUH?"),
        T("short_11", "“{word}”短得连Beat都没反应过来。", "‘{word}’ ENDED BEFORE THE BEAT COULD REACT.")
    };

    private static readonly ReactionTemplate[] TooLongResponses =
    {
        T("long_01", "“{line}”这句你准备一口气唱完？", "YOU PLAN TO RAP ‘{line}’ IN ONE BREATH?"),
        T("long_02", "先问一下，唱“{line}”之前你肺活量怎么样？", "BEFORE ‘{line}’: HOW'S YOUR LUNG CAPACITY?"),
        T("long_03", "这不是一句歌词，这是段落。", "THAT ISN'T A LYRIC LINE. THAT'S A PARAGRAPH."),
        T("long_04", "你给Beat留点地方说话。", "LEAVE THE BEAT SOME ROOM TO SPEAK."),
        T("long_05", "字很多，不代表拍子会自己变长。", "MORE WORDS DON'T MAKE THE BAR LONGER."),
        T("long_06", "唱这一句之前记得先吸气。", "REMEMBER TO BREATHE BEFORE YOU RAP THAT LINE."),
        T("long_07", "你这是Rap，别写成辞职信。", "THIS IS RAP. DON'T TURN IT INTO A RESIGNATION LETTER."),
        T("long_08", "信息量够了，呼吸空间没了。", "PLENTY OF INFORMATION. ZERO ROOM TO BREATHE."),
        T("long_09", "删两个词，它不会恨你的。", "CUT A COUPLE WORDS. THE LINE WON'T HATE YOU."),
        T("long_10", "Beat都快被你这句挤出去了。", "THAT LINE IS PUSHING THE BEAT OUT OF THE TRACK."),
        T("long_11", "“{line}”还没唱完，我已经替你缺氧了。", "I'M RUNNING OUT OF AIR JUST READING ‘{line}’." )
    };

    private static readonly ReactionTemplate[] AbstractResponses =
    {
        T("abstract_01", "我不确定你在说什么，但你说得挺坚定。", "I'M NOT SURE WHAT YOU MEAN, BUT YOU SOUND VERY CERTAIN."),
        T("abstract_02", "“{line}”我懂每个字，连起来就不认识了。", "I KNOW EVERY WORD IN ‘{line}’. TOGETHER, THEY'RE STRANGERS."),
        T("abstract_03", "“{line}”——你最好自己知道是什么意思。", "‘{line}’—YOU'D BETTER KNOW WHAT THAT MEANS."),
        T("abstract_04", "这是歌词，还是给未来的自己留的谜？", "IS THIS A LYRIC OR A RIDDLE FOR YOUR FUTURE SELF?"),
        T("abstract_05", "我理解到一半，剩下一半跑了。", "I UNDERSTOOD HALF OF IT. THE OTHER HALF RAN AWAY."),
        T("abstract_06", "听起来很深，具体多深我不知道。", "IT SOUNDS DEEP. I HAVE NO IDEA HOW DEEP."),
        T("abstract_07", "“{line}”？我先不装懂。", "‘{line}’? I'M NOT GOING TO PRETEND I GET IT."),
        T("abstract_08", "这东西要是火了，肯定有人写三千字分析。", "IF THIS BLOWS UP, SOMEONE WILL WRITE A THREE-THOUSAND-WORD ANALYSIS."),
        T("abstract_09", "有点玄，你唱的时候给我唱得像真的。", "IT'S MYSTICAL. RAP IT LIKE IT'S REAL."),
        T("abstract_10", "我没听懂，但至少不是无聊。", "I DIDN'T UNDERSTAND IT, BUT AT LEAST IT WASN'T BORING."),
        T("abstract_11", "“{line}”像一句暗号，可惜我不在群里。", "‘{line}’ SOUNDS LIKE A CODE WORD. APPARENTLY I'M NOT IN THE CHAT.")
    };

    private static readonly ReactionTemplate[] GrandioseResponses =
    {
        T("grand_01", "口气挺大，先看看麦克风答不答应。", "BIG TALK. LET'S SEE IF THE MICROPHONE AGREES."),
        T("grand_02", "世界先放一边，咱先把这首录完。", "LEAVE THE WORLD FOR LATER. FINISH THE TRACK FIRST."),
        T("grand_03", "“{line}”这句已经准备统治地球了。", "‘{line}’ IS ALREADY READY TO RULE THE PLANET."),
        T("grand_04", "可以，野心比我们厂牌账户余额大多了。", "GOOD. YOUR AMBITION IS BIGGER THAN THE LABEL'S BANK BALANCE."),
        T("grand_05", "这么狂？唱的时候最好也这么狂。", "THAT COCKY? BETTER RAP IT THAT COCKY TOO."),
        T("grand_06", "词已经登基了，Flow别掉链子。", "THE LYRICS TOOK THE THRONE. DON'T LET THE FLOW FAIL THEM."),
        T("grand_07", "你要真能把“{line}”唱得让我信，我就不拦你。", "IF YOU CAN MAKE ME BELIEVE ‘{line}’, I WON'T STOP YOU."),
        T("grand_08", "很好，欠债没还完，先准备征服世界。", "GREAT. THE DEBT ISN'T PAID, BUT WE'RE CONQUERING THE WORLD."),
        T("grand_09", "地下室都没出去，已经开始俯瞰众生了。", "WE HAVEN'T LEFT THE BASEMENT AND YOU'RE ALREADY LOOKING DOWN ON MANKIND."),
        T("grand_10", "“{line}”这种词最怕唱得没底气。", "A LINE LIKE ‘{line}’ DIES IF YOU RAP IT WITHOUT CONFIDENCE."),
        T("grand_11", "野心我收到了，现在让Beat也收到。", "I GOT THE AMBITION. NOW MAKE SURE THE BEAT GETS IT TOO.")
    };

    private static readonly ReactionTemplate[] NoRhymeResponses =
    {
        T("norhyme_01", "你这是决定跟韵脚彻底分手了？", "DID YOU DECIDE TO BREAK UP WITH RHYME ENTIRELY?"),
        T("norhyme_02", "每句都往不同方向跑。", "EVERY LINE IS RUNNING IN A DIFFERENT DIRECTION."),
        T("norhyme_03", "内容能懂，但嘴唱起来会很累。", "I UNDERSTAND THE CONTENT. YOUR MOUTH IS GOING TO HATE IT."),
        T("norhyme_04", "给这些句尾介绍一下彼此吧。", "INTRODUCE THESE LINE ENDINGS TO EACH OTHER."),
        T("norhyme_05", "四句话，四个不同的家。", "FOUR LINES, FOUR DIFFERENT HOMES."),
        T("norhyme_06", "你不用每句都押，但至少让我听出它们认识。", "EVERY LINE DOESN'T HAVE TO RHYME. THEY SHOULD AT LEAST SOUND ACQUAINTED."),
        T("norhyme_07", "这段像四个人各唱各的。", "THIS VERSE SOUNDS LIKE FOUR PEOPLE RAPPING SEPARATELY."),
        T("norhyme_08", "先找一个尾音，你会轻松很多。", "FIND ONE ENDING SOUND FIRST. YOUR LIFE GETS EASIER."),
        T("norhyme_09", "现在故事是一首歌，韵脚是四首歌。", "THE STORY IS ONE SONG. THE RHYMES ARE FOUR DIFFERENT SONGS."),
        T("norhyme_10", "内容先留，把句尾重新收一下。", "KEEP THE CONTENT. PULL THE ENDINGS BACK TOGETHER."),
        T("norhyme_11", "这几个句尾互相都不留联系方式。", "NONE OF THESE LINE ENDINGS EVEN EXCHANGED NUMBERS.")
    };

    private static readonly ReactionTemplate[] StrongVerseResponses =
    {
        T("verse_01", "行，这次我没什么好骂的。", "FINE. I DON'T HAVE MUCH TO YELL ABOUT THIS TIME."),
        T("verse_02", "这段能录。", "THIS VERSE CAN BE RECORDED."),
        T("verse_03", "别再改了，再改容易把好的也改没。", "STOP EDITING. YOU'LL START REMOVING THE GOOD PARTS."),
        T("verse_04", "这次像首真正的歌了。", "THIS SOUNDS LIKE A REAL SONG NOW."),
        T("verse_05", "可以，拿麦。", "GOOD. TAKE THE MIC."),
        T("verse_06", "终于不像我逼你交作业了。", "FINALLY, THIS DOESN'T SOUND LIKE I FORCED YOU TO TURN IN HOMEWORK."),
        T("verse_07", "这一版留着。", "KEEP THIS VERSION."),
        T("verse_08", "有几句我已经能想象现场怎么喊了。", "I CAN ALREADY HEAR THE CROWD SHOUTING A FEW OF THESE LINES."),
        T("verse_09", "行，你今天状态在线。", "ALL RIGHT. YOU'RE LOCKED IN TODAY."),
        T("verse_10", "我本来准备挑毛病的，算了。", "I CAME READY TO FIND PROBLEMS. NEVER MIND."),
        T("verse_11", "录吧。别唱砸就行。", "RECORD IT. JUST DON'T RUIN IT ON THE MIC.")
    };

    public static BossReactionRequest Select(BossLyricsAnalysis analysis,
        bool english, IEnumerable<string> recentlyUsedTemplateIds = null,
        int selectionSalt = 0)
    {
        if (analysis == null) throw new ArgumentNullException(nameof(analysis));
        var pool = PoolFor(analysis.primaryFeature);
        var recent = new HashSet<string>(recentlyUsedTemplateIds ??
            Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        // Every pool contains 11 entries while memory contains at most 10, so
        // a valid never-recent template is always available.
        var available = pool.Where(item => !recent.Contains(item.id)).ToArray();
        if (available.Length == 0) available = pool;

        var hashSource = analysis.primaryFeature + "|" + analysis.standoutText +
                         "|" + string.Join("|", analysis.lines ?? Array.Empty<string>()) +
                         "|" + selectionSalt;
        var template = available[StableHash(hashSource) % available.Length];
        var lineIndex = analysis.primaryLineIndex;
        if (lineIndex < 0 || analysis.lines == null ||
            lineIndex >= analysis.lines.Length)
            lineIndex = analysis.weirdestLineIndex >= 0
                ? analysis.weirdestLineIndex : analysis.bestLineIndex;
        var sourceLine = lineIndex >= 0 && analysis.lines != null &&
                         lineIndex < analysis.lines.Length
            ? analysis.lines[lineIndex] : "";
        var focusParts = SplitFocus(analysis.standoutText);
        var word = focusParts.Length > 0 ? focusParts[0] : sourceLine;
        var word1 = focusParts.Length > 0 ? focusParts[0] : word;
        var word2 = focusParts.Length > 1 ? focusParts[1] : word1;
        var topic = ThemeLabel(analysis.theme, english);
        var raw = english ? template.english : template.chinese;
        var rendered = raw.Replace("{word}", word)
            .Replace("{line}", string.IsNullOrWhiteSpace(sourceLine) ? word : sourceLine)
            .Replace("{topic}", topic)
            .Replace("{word1}", word1)
            .Replace("{word2}", word2);
        // A low-effort reaction still needs to point at what the player
        // actually submitted. Generic lazy jokes without the tiny/repeated
        // line felt unrelated even though the analyzer chose the right issue.
        if (analysis.primaryFeature == BossLyricFeature.LowEffort &&
            !string.IsNullOrWhiteSpace(word) &&
            !FocusAppears(rendered, word))
            rendered = english
                ? $"‘{word}’—{rendered}"
                : $"“{word}”——{rendered}";
        var request = new BossReactionRequest
        {
            category = CategoryFor(analysis.primaryFeature),
            focus = analysis.standoutText ?? "",
            secondaryFocus = word2,
            topic = topic,
            sourceLine = sourceLine,
            lineIndex = lineIndex,
            intensity = Clamp01(Math.Max(.35f, analysis.primaryConfidence)),
            fallback = rendered,
            templateId = template.id,
            // Keep the old field populated for save-data compatibility.
            jokeKey = template.id
        };
        request.requiresFocusMention = FocusAppears(rendered, request.focus);
        return request;
    }

    public static int TemplateCount(BossLyricFeature feature)
    {
        return PoolFor(feature).Length;
    }

    private static ReactionTemplate[] PoolFor(BossLyricFeature feature)
    {
        switch (feature)
        {
            case BossLyricFeature.WeirdNumber:
            case BossLyricFeature.WeirdToken:
            case BossLyricFeature.RandomEnglish:
                return WeirdTokenResponses;
            case BossLyricFeature.LowEffort:
                return LowEffortResponses;
            case BossLyricFeature.RepeatedWord:
            case BossLyricFeature.SameEnding:
                return RepeatedWordResponses;
            case BossLyricFeature.StrongRhyme:
                return StrongRhymeResponses;
            case BossLyricFeature.ForcedRhyme:
                return ForcedRhymeResponses;
            case BossLyricFeature.UnexpectedTurn:
            case BossLyricFeature.TopicMismatch:
                return TopicMismatchResponses;
            case BossLyricFeature.StrongLine:
                return StrongLineResponses;
            case BossLyricFeature.VeryShortLine:
                return TooShortResponses;
            case BossLyricFeature.VeryLongLine:
                return TooLongResponses;
            case BossLyricFeature.Nonsense:
            case BossLyricFeature.Abstract:
                return AbstractResponses;
            case BossLyricFeature.Grandiose:
                return GrandioseResponses;
            case BossLyricFeature.WeakRhyme:
            case BossLyricFeature.NoRhyme:
                return NoRhymeResponses;
            case BossLyricFeature.StrongVerse:
                return StrongVerseResponses;
            default:
                return GenericResponses;
        }
    }

    private static BossReactionCategory CategoryFor(BossLyricFeature feature)
    {
        switch (feature)
        {
            case BossLyricFeature.WeirdNumber:
            case BossLyricFeature.WeirdToken:
            case BossLyricFeature.RandomEnglish:
                return BossReactionCategory.RoastWeirdToken;
            case BossLyricFeature.LowEffort:
                return BossReactionCategory.CallOutLazy;
            case BossLyricFeature.RepeatedWord:
            case BossLyricFeature.SameEnding:
                return BossReactionCategory.NoticeRepetition;
            case BossLyricFeature.StrongRhyme:
                return BossReactionCategory.PraiseSpecificRhyme;
            case BossLyricFeature.ForcedRhyme:
                return BossReactionCategory.CallOutForcedRhyme;
            case BossLyricFeature.UnexpectedTurn:
                return BossReactionCategory.ReactUnexpectedTurn;
            case BossLyricFeature.TopicMismatch:
                return BossReactionCategory.CallOutTopic;
            case BossLyricFeature.StrongLine:
                return BossReactionCategory.PraiseSpecificLine;
            case BossLyricFeature.VeryShortLine:
                return BossReactionCategory.CallOutTooShort;
            case BossLyricFeature.VeryLongLine:
                return BossReactionCategory.CallOutTooLong;
            case BossLyricFeature.Nonsense:
            case BossLyricFeature.Abstract:
                return BossReactionCategory.ReactAbstract;
            case BossLyricFeature.Grandiose:
                return BossReactionCategory.PlayAlongGrandiose;
            case BossLyricFeature.WeakRhyme:
            case BossLyricFeature.NoRhyme:
                return BossReactionCategory.CallOutNoRhyme;
            case BossLyricFeature.StrongVerse:
                return BossReactionCategory.ApproveVerse;
            default:
                return BossReactionCategory.ReactGenericLine;
        }
    }

    private static string ThemeLabel(string theme, bool english)
    {
        switch ((theme ?? "").ToLowerInvariant())
        {
            case "still_alive": return english ? "the label comeback" : "厂牌翻身";
            case "street_story": return english ? "your street story" : "街区故事";
            case "dream": return english ? "your dream" : "追梦";
            case "heartbreak": return english ? "the breakup" : "失恋";
            case "diss": return english ? "the battle" : "对决";
            default: return english ? "the brief" : "任务主题";
        }
    }

    private static string[] SplitFocus(string focus)
    {
        return (focus ?? "").Split(new[] { '/', '／', ',', '，' },
            StringSplitOptions.RemoveEmptyEntries)
            .Select(item => item.Trim()).Where(item => item.Length > 0).ToArray();
    }

    private static bool FocusAppears(string response, string focus)
    {
        if (string.IsNullOrWhiteSpace(focus)) return false;
        return SplitFocus(focus).Any(piece => response.IndexOf(piece,
            StringComparison.OrdinalIgnoreCase) >= 0);
    }

    private static int StableHash(string value)
    {
        unchecked
        {
            uint hash = 2166136261;
            foreach (var character in value ?? "")
            {
                hash ^= character;
                hash *= 16777619;
            }
            return (int)(hash & 0x7fffffff);
        }
    }

    private static float Clamp01(float value)
    {
        return Math.Max(0f, Math.Min(1f, value));
    }
}
