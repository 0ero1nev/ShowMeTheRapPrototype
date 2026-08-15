using System;
using System.Collections.Generic;

internal enum GameUiLanguage
{
    Chinese = 0,
    English = 1,
    Japanese = 2,
    Korean = 3
}

internal static partial class GameLocalization
{
    private sealed class Entry
    {
        public readonly string chinese;
        public readonly string english;

        public Entry(string chinese, string english)
        {
            this.chinese = chinese;
            this.english = english;
        }
    }

    private static readonly Dictionary<string, Entry> entries =
        new Dictionary<string, Entry>(StringComparer.Ordinal)
        {
            { "phone.home.signal", new Entry("03:17　蹭网成功　粉丝 {0}", "03:17  BORROWED WI-FI  FANS {0}") },
            { "phone.home.greeting", new Entry("晚上好，{0}", "GOOD EVENING, {0}") },
            { "phone.app.contacts", new Entry("通讯录", "CONTACTS") },
            { "phone.app.jobs", new Entry("任务", "JOBS") },
            { "phone.feed.title", new Entry("通知 // 生涯动态", "NOTICE // CAREER FEED") },
            { "phone.feed.summary", new Entry("当前可选委托：{0}\n新的联系人会随着厂牌成长出现。", "AVAILABLE JOBS: {0}\nNEW CONTACTS APPEAR AS THE LABEL GROWS.") },
            { "phone.contacts.recent", new Entry("消息 // 最近联系", "MESSAGES // RECENT CONTACTS") },
            { "phone.contact.open", new Entry("打开完整聊天", "OPEN CONVERSATION") },
            { "phone.contact.back", new Entry("< 返回", "< BACK") },
            { "phone.contact.theme.still_alive", new Entry("主题：STILL ALIVE  →", "THEME: STILL ALIVE  →") },
            { "phone.contact.view_job", new Entry("查看委托 // {0}  →", "VIEW JOB // {0}  →") },
            { "phone.contact.new", new Entry("新联系人", "NEW CONTACT") },
            { "phone.contact.new_message", new Entry("新消息", "NEW MESSAGE") },
            { "phone.contact.new_song", new Entry("新歌 // {0}  →", "NEW SONG // {0}  →") },
            { "phone.contact.popup.job", new Entry("有个新任务，聊聊？", "GOT A NEW JOB. LET'S TALK.") },
            { "phone.contact.start_making", new Entry("进入制作  >", "START MAKING  >") },
            { "phone.contact.wait_message", new Entry("等下一条消息。", "WAIT FOR THE NEXT MESSAGE.") },
            { "phone.contact.job.still_alive", new Entry("告诉大家，这个地方还活着。", "TELL THEM THIS PLACE IS STILL ALIVE.") },
            { "phone.contact.job.street_story", new Entry("讲一个地下室的故事。", "TELL A BASEMENT STORY.") },
            { "phone.job.new_song", new Entry("新歌", "NEW SONG") },
            { "phone.job.direction", new Entry("方向 // {0}", "DIRECTION // {0}") },
            { "phone.contact.no_jobs", new Entry("暂时没有新的委托", "NO NEW JOBS YET") },
            { "phone.launcher.unread", new Entry("手机｜有一条新的委托消息。", "PHONE | ONE NEW JOB MESSAGE.") },
            { "phone.launcher.open", new Entry("手机｜打开通讯录、委托和 SOUNDREIN。", "PHONE | OPEN CONTACTS, JOBS, AND SOUNDREIN.") },
            { "phone.status.open", new Entry("手机已打开 · UNDERGO 内部通讯", "PHONE OPEN · UNDERGO INTERNAL COMMS") },
            { "phone.status.closed", new Entry("手机已收起 · 未读消息仍然留在通讯录", "PHONE CLOSED · UNREAD MESSAGES REMAIN IN CONTACTS") },
            { "phone.desktop.contacts.tooltip", new Entry("通讯录｜查看委托发布人。", "CONTACTS | VIEW JOB PUBLISHERS.") },
            { "phone.desktop.contacts.status", new Entry("通讯录已打开 · 联系人会随着厂牌成长出现", "CONTACTS OPEN · NEW PEOPLE APPEAR AS THE LABEL GROWS") },
            { "phone.desktop.soundrein.tooltip", new Entry("SOUNDREIN｜查看歌曲与网友评论。", "SOUNDREIN | VIEW SONGS AND AUDIENCE COMMENTS.") },
            { "phone.desktop.soundrein.status", new Entry("SOUNDREIN 已打开 · 评论区通常比歌曲更早完成", "SOUNDREIN OPEN · THE COMMENTS USUALLY FINISH BEFORE THE SONG") },
            { "phone.desktop.jobs.tooltip", new Entry("接单｜只显示尚未完成的创作委托。", "JOBS | SHOW UNFINISHED CREATIVE CONTRACTS.") },
            { "phone.desktop.jobs.status", new Entry("接单已打开 · 已完成任务不会再混在这里", "JOBS OPEN · COMPLETED WORK STAYS OUT OF THIS LIST") },
            { "phone.desktop.archive.tooltip", new Entry("作品档案｜查看已完成任务并重新录制。", "ARCHIVE | VIEW COMPLETED JOBS AND RERECORD THEM.") },
            { "phone.desktop.archive.status", new Entry("作品档案已打开 · 重录会覆盖旧成绩", "ARCHIVE OPEN · RERECORDING OVERWRITES THE OLD RESULT") },

            { "settings.ui_language", new Entry("界面语言", "UI LANGUAGE") },
            { "settings.transcript_language", new Entry("录音识别语言", "LOCAL TRANSCRIPT LANGUAGE") },
            { "settings.saved_local", new Entry("设置保存在本机，不需要联网", "SAVED LOCALLY // NO NETWORK REQUIRED") },
            { "settings.language_locked", new Entry("录音识别结束后才能切换语言", "LANGUAGE IS LOCKED WHILE TRANSCRIBING") },
            { "settings.status.ui_language", new Entry("界面语言：{0}", "UI LANGUAGE: {0}") },
            { "settings.status.recognition", new Entry("录音识别语言：{0}", "TRANSCRIPT LANGUAGE: {0}") },
            { "settings.status.recognition_auto", new Entry("自动识别语言已启用", "AUTOMATIC LANGUAGE DETECTION ENABLED") },
            { "settings.status.recognition_selected", new Entry("识别语言：{0}", "RECOGNITION LANGUAGE: {0}") },
            { "app.audio.local", new Entry("所有声音只在本机处理", "ALL AUDIO IS PROCESSED LOCALLY") },

            { "studio.brief.countdown", new Entry("破产倒计时 · 7 DAYS", "BANKRUPTCY COUNTDOWN · 7 DAYS") },
            { "studio.brief.health", new Entry("厂牌生命 {0}%　欠租 ¥2,000", "LABEL HEALTH {0}%  RENT DUE ¥2,000") },
            { "studio.brief.welcome", new Entry("{0}，欢迎来到今天的 UNDERGO。", "{0}, WELCOME TO ANOTHER DAY AT UNDERGO.") },
            { "studio.brief.first", new Entry("以前这里有很多人来录音，但现在已经没人记得这个地方。\n\n设备旧了，钱也快没了。老板把第一份任务发到你的手机：做一首歌，告诉所有人这个厂牌还没有消失。", "THIS PLACE USED TO BE FULL OF PEOPLE RECORDING. NOW NOBODY REMEMBERS IT.\n\nTHE GEAR IS OLD AND THE MONEY IS ALMOST GONE. THE BOSS SENT YOUR FIRST JOB TO THE PHONE: MAKE A SONG THAT TELLS EVERYONE THIS LABEL IS STILL HERE.") },
            { "studio.brief.later", new Entry("空调依然坏着。财务在计算卖掉饮水机能撑几天，老板正在假装没有看见房东的信息。\n\n你的旧手机突然开始震动。看来又有人愿意把工作交给这家还活着的厂牌。", "THE AIR CONDITIONER IS STILL BROKEN. ACCOUNTING IS PRICING THE WATER COOLER WHILE THE BOSS PRETENDS NOT TO SEE THE LANDLORD'S MESSAGES.\n\nYOUR OLD PHONE STARTS VIBRATING. SOMEONE IS WILLING TO TRUST THIS STILL-BREATHING LABEL WITH ANOTHER JOB.") },
            { "studio.brief.phone", new Entry("查看右上角手机，读取新的创作委托。", "CHECK THE PHONE IN THE TOP-RIGHT FOR THE NEW CREATIVE JOB.") },
            { "studio.brief.camera", new Entry("OFFICE_CAM_02　　第 {0} 天　　网络状态：蹭到楼上的 Wi-Fi", "OFFICE_CAM_02  DAY {0}  NETWORK: BORROWING UPSTAIRS WI-FI") },
            { "studio.brief.tip", new Entry("TIP // 手机震动时代表剧情或新的行业事故正在发生。", "TIP // A VIBRATING PHONE MEANS STORY—OR A NEW INDUSTRY ACCIDENT.") },

            { "contact.boss.name", new Entry("BOSS // UNDERGO", "BOSS // UNDERGO") },
            { "contact.boss.role", new Entry("厂牌老板", "LABEL BOSS") },
            { "contact.boss.description", new Entry("预算不稳定，语气一直很稳定。", "The budget changes constantly. His tone never does.") },
            { "contact.boss.last", new Entry("就告诉大家这个地方还活着吧。", "Then tell everyone this place is still alive.") },
            { "contact.boss.time", new Entry("03:12", "03:12") },
            { "contact.boss.chat.0", new Entry("酒醒了吗？", "Are you sober yet?") },
            { "contact.boss.chat.1", new Entry("如果想重新开始，", "If you really want to start over,") },
            { "contact.boss.chat.2", new Entry("就告诉大家这个地方还活着吧。", "tell everyone this place is still alive.") },

            { "contact.moon.name", new Entry("DJ MIKE // 地下 DJ", "DJ MIKE // UNDERGROUND DJ") },
            { "contact.moon.role", new Entry("地下 DJ", "UNDERGROUND DJ") },
            { "contact.moon.description", new Entry("以前常在 UNDERGO 办地下活动。还记得这里被遗忘前的样子。", "Used to throw underground nights at UNDERGO. He remembers the place before everyone forgot it.") },
            { "contact.moon.last", new Entry("我这里有个机会。讲讲那个地方。", "I have an opportunity. Tell the story of that place.") },
            { "contact.moon.time", new Entry("刚刚", "JUST NOW") },
            { "contact.moon.chat.0", new Entry("Yo。刚听了你们的新歌。没想到那个地下室还开着。", "Yo. I just heard your new track. Didn't think that basement was still open.") },
            { "contact.moon.chat.1", new Entry("你是谁？", "Who are you?") },
            { "contact.moon.chat.2", new Entry("以前在那里办过地下活动。这个地方以前有很多故事，但已经没人记得了。", "I used to throw underground nights there. That place had stories, but nobody remembers them now.") },
            { "contact.moon.chat.3", new Entry("我这里有个机会。做一首歌，讲讲那个地方。让新人知道它以前发生过什么。", "I have an opportunity. Make a track about that place. Let the new kids know what happened there.") },

            { "contact.blockfm.name", new Entry("BLOCK FM // 街区电台", "BLOCK FM // STREET RADIO") },
            { "contact.blockfm.role", new Entry("街区电台", "STREET RADIO") },
            { "contact.blockfm.description", new Entry("只收街头题材。节目播出后可能剪掉你最好的一句。", "Only takes street records. May cut your best bar before broadcast.") },
            { "contact.blockfm.last", new Entry("节目组要一段真东西。能播的那种真。", "The show wants something real. Broadcast-safe real.") },
            { "contact.blockfm.time", new Entry("昨天", "YESTERDAY") },
            { "contact.blockfm.chat.0", new Entry("节目组要一段真东西。", "The show wants something real.") },
            { "contact.blockfm.chat.1", new Entry("多真？", "How real?") },
            { "contact.blockfm.chat.2", new Entry("能播出的那种真。脏字我们会消音，没气势救不了。", "Real enough to air. We can censor words, but we cannot censor weakness.") },
            { "contact.blockfm.chat.3", new Entry("Beat 到现场才给。别提前把最好的一句发朋友圈。", "You get the beat on site. Do not post your best bar before the show.") },

            { "contact.vanta.name", new Entry("VANTA // 网络制作人", "VANTA // ONLINE PRODUCER") },
            { "contact.vanta.role", new Entry("网络制作人", "ONLINE PRODUCER") },
            { "contact.vanta.description", new Entry("只通过网络联系。头像三年没换，报价每周都换。", "Online only. Same avatar for three years; new rate every week.") },
            { "contact.vanta.last", new Entry("我发了个 Beat。报价在文件名里，密码另算。", "Sent a beat. The rate is in the filename. Password costs extra.") },
            { "contact.vanta.time", new Entry("周一", "MONDAY") },
            { "contact.vanta.chat.0", new Entry("我发了个 Beat。", "I sent a beat.") },
            { "contact.vanta.chat.1", new Entry("文件名为什么叫 FINAL_真的最终版_47？", "Why is it called FINAL_ACTUAL_FINAL_47?") },
            { "contact.vanta.chat.2", new Entry("报价在文件名里，密码另算。", "The rate is in the filename. Password costs extra.") },
            { "contact.vanta.chat.3", new Entry("别问我在哪。延迟低就算见过面。", "Do not ask where I am. Low latency counts as meeting in person.") },

            { "contact.listener.name", new Entry("@LASTSEEN_2AM // 听众", "@LASTSEEN_2AM // LISTENER") },
            { "contact.listener.role", new Entry("普通听众", "LISTENER") },
            { "contact.listener.description", new Entry("第一次主动找到 UNDERGO 的普通听众。想把一段没有删干净的回忆写成歌。", "The first ordinary listener to contact UNDERGO, carrying a memory they never fully deleted.") },
            { "contact.listener.last", new Entry("你们接受点歌吗？", "You guys take requests?") },
            { "contact.listener.time", new Entry("刚刚", "JUST NOW") },
            { "contact.listener.chat.0", new Entry("你们接受点歌吗？", "You guys take requests?") },
            { "contact.listener.chat.1", new Entry("我跟一个人在一起四年。上周分了。", "I was with someone for four years. We broke up last week.") },
            { "contact.listener.chat.2", new Entry("人已经走了，但生活里到处还是她。", "Someone's gone, but somehow they're still everywhere.") },
            { "contact.listener.chat.3", new Entry("能做吗？", "Can you do it?") },

            { "contact.diss.name", new Entry("地下 DISS 战", "UNDERGROUND DISS") },
            { "contact.diss.time", new Entry("现在", "NOW") },
            { "contact.diss.last", new Entry("匿名匹配已开启。输赢都算节目效果。", "Anonymous matchmaking is live. Winning and losing both count as content.") },
            { "contact.diss.open", new Entry("打开地下 DISS 战", "OPEN UNDERGROUND DISS") },
            { "contact.diss.role", new Entry("匿名节目组 · 律师暂时在线", "ANONYMOUS SHOW · LAWYER CURRENTLY ONLINE") },
            { "contact.diss.dossier", new Entry("对手档案 // 可攻击情报", "OPPONENT FILE // ATTACKABLE INTEL") },
            { "contact.diss.accept", new Entry("接受匹配 // 进入地下擂台 →", "ACCEPT MATCH // ENTER THE ARENA →") },
            { "contact.diss.prototype_note", new Entry("首版支持文字上麦。之后会接入录音 Take 与本地转写。", "THE FIRST BUILD SUPPORTS TEXT BARS. RECORDED TAKES AND LOCAL TRANSCRIPTION COME NEXT.") },

            { "beat.status.play", new Entry("PLAY · 听一遍鼓点和旋律是否贴合", "PLAY · CHECK HOW THE DRUMS AND MELODY FIT") },
            { "beat.status.pause", new Entry("PAUSE · 当前节奏已经保留", "PAUSE · CURRENT PATTERN SAVED") },
            { "beat.status.to_lyrics", new Entry("不用押韵。写日记、背菜单、乱说都可以。", "RHYMES ARE OPTIONAL. WRITE A DIARY, READ A MENU, OR SAY ANYTHING.") },
            { "beat.timeline.time", new Entry("时间 →", "TIME →") },
            { "beat.timeline.volume", new Entry("音量", "VOLUME") },
            { "beat.timeline.beat", new Entry("拍{0}", "BEAT {0}") },
            { "beat.timeline.marker", new Entry("第 {0} 拍 · 第 {1} 小格", "BEAT {0} · STEP {1}") },
            { "beat.pitch.airy", new Entry("AIRY｜最高、最轻。GROOVE -5 · EMOTION +15 · CATCHY +5", "AIRY | HIGHEST AND LIGHTEST. GROOVE -5 · EMOTION +15 · CATCHY +5") },
            { "beat.pitch.bright", new Entry("BRIGHT｜偏高、清晰。GROOVE ±0 · EMOTION +5 · CATCHY +10", "BRIGHT | HIGH AND CLEAR. GROOVE ±0 · EMOTION +5 · CATCHY +10") },
            { "beat.pitch.steady", new Entry("STEADY｜位于中间。GROOVE +15 · EMOTION -5 · CATCHY +5", "STEADY | THE SAFE MIDDLE. GROOVE +15 · EMOTION -5 · CATCHY +5") },
            { "beat.pitch.dark", new Entry("DARK｜偏低、偏沉。GROOVE +5 · EMOTION +15 · CATCHY -5", "DARK | LOWER AND HEAVIER. GROOVE +5 · EMOTION +15 · CATCHY -5") },
            { "beat.pitch.deep", new Entry("DEEP｜最低、最厚。GROOVE +10 · EMOTION +10 · CATCHY -10", "DEEP | LOWEST AND THICKEST. GROOVE +10 · EMOTION +10 · CATCHY -10") },

            { "lyrics.record.guide_on", new Entry("歌词本辅助已开启", "LYRIC GUIDE ENABLED") },
            { "lyrics.record.freestyle_on", new Entry("现场发挥，不参考歌词本", "FREESTYLE MODE · NO LYRIC GUIDE") },
            { "lyrics.record.preparing", new Entry("录音棚已就绪 · 正在后台准备麦克风", "BOOTH READY · PREPARING MICROPHONE") },
            { "lyrics.tooltip.language", new Entry("切换本地语音识别语言", "CHANGE LOCAL TRANSCRIPT LANGUAGE") },
            { "lyrics.tooltip.add_line", new Entry("新增一行歌词；自动生成仍固定为四行", "ADD A LYRIC LINE; GENERATED DRAFTS STILL USE FOUR LINES") },
            { "lyrics.rhyme", new Entry("韵脚", "RHYME") },
            { "lyrics.tooltip.pause_beat", new Entry("暂停节目指定 Beat", "PAUSE ASSIGNED BEAT") },
            { "lyrics.tooltip.play_beat", new Entry("播放节目指定 Beat", "PLAY ASSIGNED BEAT") },
            { "lyrics.button.back", new Entry("返回编曲台", "BACK TO BEAT LAB") },
            { "lyrics.button.writer_busy", new Entry("厂牌写手正在写新歌词", "LABEL WRITER IS WORKING") },
            { "lyrics.button.new_draft", new Entry("按当前任务生成另一版歌词", "GENERATE ANOTHER DRAFT FOR THIS JOB") },
            { "lyrics.button.keep", new Entry("带着当前歌词进入录音棚", "TAKE THESE LYRICS INTO THE BOOTH") },
            { "lyrics.button.freestyle", new Entry("不使用歌词本，直接现场发挥并进入录音棚", "ENTER THE BOOTH IN FREESTYLE MODE") },
            { "lyrics.writer.online", new Entry("WRITER ONLINE // 正在重写四句歌词……", "WRITER ONLINE // REWRITING FOUR LINES...") },

            { "record.status.get_ready", new Entry("GET READY // 倒数结束后从第一拍开始", "GET READY // START ON THE FIRST BEAT") },
            { "record.status.recording", new Entry("REC {0:0.0}s / 60.0s // STOP 可随时保存", "REC {0:0.0}s / 60.0s // PRESS STOP ANY TIME") },
            { "record.status.take_analyzing", new Entry("TAKE SAVED {0:0.0}s // 正在识别完整唱词", "TAKE SAVED {0:0.0}s // ANALYZING FULL TRANSCRIPT") },
            { "record.status.take_ready", new Entry("TAKE SAVED {0:0.0}s // 可试听、重录或送去混音", "TAKE SAVED {0:0.0}s // PREVIEW, RETAKE, OR SEND TO MIX") },
            { "record.status.score", new Entry("演唱分 {0:000} // 关键词 +{1} // 押韵 {2}×5 = +{3}", "PERFORMANCE {0:000} // KEYWORDS +{1} // RHYMES {2}×5 = +{3}") },
            { "record.status.guide_idle", new Entry("最多录 60 秒 // 可随时 STOP // 唱出来更好", "UP TO 60 SECONDS // STOP ANY TIME // PERFORM IT YOUR WAY") },
            { "record.status.freestyle_idle", new Entry("最多录 60 秒 // 可随时 STOP // 戴耳机识别更准", "UP TO 60 SECONDS // STOP ANY TIME // HEADPHONES IMPROVE TRANSCRIPTION") },
            { "record.transcript.analyzing", new Entry("ANALYZING TAKE // 正在识别完整唱词……", "ANALYZING TAKE // PROCESSING FULL TRANSCRIPT...") },
            { "record.transcript.listening", new Entry("LISTENING // 正在识别这一段……", "LISTENING // TRANSCRIBING THIS PHRASE...") },
            { "record.transcript.waiting", new Entry("LISTENING // 等待清晰人声……", "LISTENING // WAITING FOR A CLEAR VOICE...") },
            { "record.transcript.freestyle", new Entry("FREESTYLE MODE // 开麦后唱词会显示在这里", "FREESTYLE MODE // YOUR WORDS APPEAR HERE WHEN THE MIC OPENS") },
            { "record.headphones", new Entry("建议佩戴耳机，可获得更好的录音效果", "HEADPHONES RECOMMENDED FOR A CLEANER RECORDING") },

            { "mix.status.released", new Entry("虚拟发行完成：没有任何录音离开你的电脑", "VIRTUAL RELEASE COMPLETE · NO RECORDING LEFT YOUR COMPUTER") },
            { "mix.transcript.empty", new Entry("没有识别出清晰唱词\n\n{0}", "NO CLEAR TRANSCRIPT DETECTED\n\n{0}") },
            { "mix.transcript.saved", new Entry("TRANSCRIPT SAVED // {0} 字 // {1} // 录音未上传", "TRANSCRIPT SAVED // {0} CHARACTERS // {1} // AUDIO NOT UPLOADED") },
            { "mix.progress.buffer", new Entry("正在准备音频缓冲区……", "PREPARING AUDIO BUFFER...") },
            { "mix.progress.sync", new Entry("正在建立 Beat 与人声同步预览……", "BUILDING BEAT AND VOCAL SYNC PREVIEW...") },
            { "mix.progress.autotune", new Entry("正在生成 AUTO TUNE 人声……", "RENDERING AUTO-TUNED VOCALS...") },
            { "mix.progress.raw", new Entry("正在载入原始人声……", "LOADING RAW VOCALS...") },
            { "mix.progress.transcript", new Entry("正在进行本地歌词识别……", "RUNNING LOCAL TRANSCRIPTION...") },
            { "mix.progress.final", new Entry("正在提交最后的处理结果……", "COMMITTING FINAL PROCESSING...") },
            { "mix.progress.done_tuned", new Entry("处理完成 ✓　AUTO TUNE ✓　{0:0.00} SEC", "PROCESSING COMPLETE ✓  AUTO TUNE ✓  {0:0.00} SEC") },
            { "mix.progress.done_raw", new Entry("处理完成 ✓　原始人声保留 ✓　{0:0.00} SEC", "PROCESSING COMPLETE ✓  RAW VOCAL KEPT ✓  {0:0.00} SEC") },
            { "release.online", new Entry("在线 {0}", "ONLINE {0}") },
            { "release.replies", new Entry("回复 {0}/{1}", "REPLIES {0}/{1}") },
            { "release.pinned_boss", new Entry("置顶  厂牌老板 // UNDERGO", "PINNED  LABEL BOSS // UNDERGO") },
            { "release.just_now", new Entry("刚刚  ·  综合 {0}/100", "JUST NOW  ·  OVERALL {0}/100") },
            { "release.audience", new Entry("听众评价", "AUDIENCE REACTIONS") },
            { "release.comments_loading", new Entry("评论加载中……", "LOADING COMMENTS...") },
            { "release.read_comments", new Entry("先看看评论区", "READ THE COMMENTS FIRST") },
            { "release.finish_tutorial", new Entry("完成教程  [F5]", "FINISH TUTORIAL  [F5]") },
            { "release.make_another", new Entry("再做一首  [F5]", "MAKE ANOTHER  [F5]") },
            { "release.return_studio", new Entry("返回工作室  [ESC]", "RETURN TO STUDIO  [ESC]") },
            { "release.status.returned", new Entry("已返回工作室 · 发行数据已经结算", "BACK IN THE STUDIO · RELEASE RESULTS SAVED") },
            { "release.grade.s", new Entry("S · 封面上锁", "S · LOCK THE COVER") },
            { "release.grade.a", new Entry("A · 立刻发行", "A · RELEASE IT NOW") },
            { "release.grade.b", new Entry("B · 有点东西", "B · SOMETHING IS HERE") },
            { "release.grade.c", new Entry("C · 黑红候选", "C · CONTROVERSY CANDIDATE") },
            { "release.grade.d", new Entry("D · 烂得具体", "D · SPECIFICALLY BAD") },

            { "app.status.stage.brief", new Entry("消息与任务已按当前语言刷新", "MESSAGES AND JOBS REFRESHED") },
            { "app.status.stage.beat", new Entry("Beat 页面已按当前语言刷新", "BEAT PAGE REFRESHED") },
            { "app.status.stage.lyrics", new Entry("歌词页面已按当前语言刷新", "LYRICS PAGE REFRESHED") },
            { "app.status.stage.record", new Entry("录音页面已按当前语言刷新", "RECORDING PAGE REFRESHED") },
            { "app.status.stage.mix", new Entry("混音页面已按当前语言刷新", "MIX PAGE REFRESHED") },
            { "app.status.stage.release", new Entry("发布页面已按当前语言刷新", "RELEASE PAGE REFRESHED") },
            { "app.status.stage.freestyle", new Entry("即兴页面已按当前语言刷新", "FREESTYLE PAGE REFRESHED") },
            { "record.status.waiting", new Entry("等待录音", "WAITING TO RECORD") },
            { "record.status.pending", new Entry("尚未分析实际唱词", "VOCAL TRANSCRIPT NOT ANALYZED YET") },
            { "record.status.processing", new Entry("正在本机分析录音……", "ANALYZING THE RECORDING LOCALLY...") },
            { "beat.boss.refresh.empty", new Entry("先随手敲几下，找到一个自己会点头的顺序。", "TAP A FEW COMBINATIONS AND FIND A PATTERN THAT MAKES YOU NOD.") },
            { "beat.boss.refresh.recording", new Entry("行，我听着。照刚才的感觉来。", "I'M LISTENING. PLAY IT THE WAY YOU JUST FELT IT.") },
            { "beat.boss.refresh.pattern", new Entry("我在听。再放一遍，看看鼓点和旋律有没有站在一起。", "I'M LISTENING. PLAY IT AGAIN AND CHECK WHETHER THE DRUMS AND MELODY MOVE TOGETHER.") },
            { "lyrics.boss.refresh", new Entry("继续第 {0} 句。先把意思说清楚，再考虑押韵。", "KEEP WORKING ON LINE {0}. MAKE THE THOUGHT CLEAR BEFORE CHASING THE RHYME.") }
        };

    private static readonly Dictionary<string, string> sourcePairKeys =
        BuildSourcePairKeys();

    private static Dictionary<string, string> BuildSourcePairKeys()
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in entries)
            result[pair.Value.chinese + "\u001f" + pair.Value.english] =
                pair.Key;
        return result;
    }

    public static string Get(GameUiLanguage language, string key)
    {
        Entry entry;
        if (!entries.TryGetValue(key, out entry))
            return "[" + key + "]";
        if (language == GameUiLanguage.Chinese) return entry.chinese;
        if (language == GameUiLanguage.English) return entry.english;
        string asianText;
        return TryGetAsianTranslation(language, key, out asianText)
            ? asianText : entry.english;
    }

    public static string Format(GameUiLanguage language, string key, params object[] args)
    {
        return string.Format(Get(language, key), args);
    }

    public static string GetLegacy(GameUiLanguage language, string chinese,
        string english)
    {
        if (language == GameUiLanguage.Chinese) return chinese;
        if (language == GameUiLanguage.English) return english;
        string key;
        return sourcePairKeys.TryGetValue(chinese + "\u001f" + english,
                out key)
            ? Get(language, key)
            : english;
    }
}
