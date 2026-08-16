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
            { "contact.diss.rules", new Entry("系统：今晚匹配到 {0}。\n双方轮流出招，直到一方支持度归零。\n理解档案，自己写 Punchline。\n不要照抄档案原句。", "SYSTEM: MATCHED WITH {0}.\nTAKE TURNS UNTIL ONE SIDE HITS 0 SUPPORT.\nREAD THE DOSSIER. WRITE YOUR OWN PUNCHLINE.\nDO NOT COPY ITS WORDING.") },

            { "career.event.time", new Entry("刚刚", "JUST NOW") },
            { "career.event.freestyle.pinned", new Entry("置顶事件 · @B1MENT_RADIO", "PINNED EVENT · @B1MENT_RADIO") },
            { "career.event.freestyle.title", new Entry("今晚 Freestyle，来吗？", "FREESTYLE TONIGHT. YOU IN?") },
            { "career.event.freestyle.open", new Entry("查看 >", "OPEN >") },
            { "career.event.freestyle.sender", new Entry("@B1MENT_RADIO", "@B1MENT_RADIO") },
            { "career.event.freestyle.body", new Entry("晚上有场电台直播，临时少个人。\n\n听过你最近的东西，觉得你挺合适。\n\n现场给词，接四句。\n没稿，一遍过。\n\n有空就来。", "THERE'S A RADIO LIVESTREAM TONIGHT. SOMEONE DROPPED OUT.\n\nHEARD YOUR RECENT STUFF. THINK YOU'D FIT.\n\nFOUR WORDS. FOUR BARS.\nNO SCRIPT. ONE TAKE.\n\nCOME THROUGH IF YOU'RE FREE.") },
            { "career.event.freestyle.reward", new Entry("¥80 // STREET CRED // LIVE RECORDING", "¥80 // STREET CRED // LIVE RECORDING") },
            { "career.event.freestyle.decline", new Entry("没空", "CAN'T MAKE IT") },
            { "career.event.freestyle.accept", new Entry("我来 >", "I'M IN >") },
            { "career.event.freestyle.opened", new Entry("已打开置顶 Freestyle 邀约", "PINNED FREESTYLE INVITE OPENED") },
            { "career.event.diss.title", new Entry("DISS 战：对面先发了一段", "DISS BATTLE: THEY DROPPED FIRST") },
            { "career.event.diss.sender", new Entry("未知号码（头像戴头巾）", "UNKNOWN NUMBER (MASKED AVATAR)") },
            { "career.event.diss.body", new Entry("有人在新歌里用了十一秒评价你的发型，并宣布你不敢回应。厂牌老板已经把链接转发了八次。", "SOMEONE SPENT ELEVEN SECONDS OF A NEW TRACK TALKING ABOUT YOUR HAIR AND SAID YOU WOULD NOT RESPOND. THE BOSS HAS FORWARDED THE LINK EIGHT TIMES.") },
            { "career.event.diss.reward", new Entry("可能获得：热度 / 黑粉 / 永久搜索联想", "POSSIBLE REWARD: HEAT / HATERS / PERMANENT SEARCH SUGGESTIONS") },
            { "career.event.diss.rules", new Entry("节目规则：Beat 由节目组提供\n对手档案将在接受后解锁\n你需要自己寻找攻击点\n对方也会调查你的过去", "SHOW RULES: THE BEAT IS PROVIDED\nTHE OPPONENT FILE UNLOCKS AFTER ACCEPTING\nFIND YOUR OWN ATTACK ANGLE\nTHEY WILL INVESTIGATE YOU TOO") },
            { "career.event.audition.title", new Entry("《不要停拍》节目试录", "KEEP THE BEAT // SHOW AUDITION") },
            { "career.event.audition.sender", new Entry("节目导演 · 已读不回你三次", "SHOW DIRECTOR · LEFT YOU ON READ THREE TIMES") },
            { "career.event.audition.body", new Entry("网络 Freestyle 节目缺一位选手。导演说看中了你的临场能力，财务说看中了通告费。", "AN ONLINE FREESTYLE SHOW NEEDS A LAST-MINUTE CONTESTANT. THE DIRECTOR LIKES YOUR IMPROVISATION. ACCOUNTING LIKES THE APPEARANCE FEE.") },
            { "career.event.audition.reward", new Entry("可能获得：¥260 / 大量曝光 / 被做成表情包", "POSSIBLE REWARD: ¥260 / MAJOR EXPOSURE / BECOMING A MEME") },
            { "career.event.producer.title", new Entry("制作人合作：指定 Beat", "PRODUCER COLLAB: ASSIGNED BEAT") },
            { "career.event.producer.sender", new Entry("@808ARCHIVE · 本地制作人", "@808ARCHIVE · LOCAL PRODUCER") },
            { "career.event.producer.body", new Entry("我听了你的发行。人声有点危险，幸好我这里有个 Beat 能看住它。下一首只能用 Basement Chrome，做到 B 级以上我就把合作费也结给你。", "HEARD YOUR RELEASE. THE VOCALS ARE A LITTLE DANGEROUS. LUCKILY I HAVE A BEAT THAT CAN KEEP THEM IN LINE. USE BASEMENT CHROME AND HIT B OR HIGHER FOR THE COLLAB FEE.") },
            { "career.event.producer.reward", new Entry("合作条件：锁定 Basement Chrome\nB 级以上：合作费 ¥120 / 粉丝 +12", "COLLAB RULE: BASEMENT CHROME IS LOCKED\nGRADE B OR HIGHER: ¥120 / FANS +12") },
            { "career.event.decline", new Entry("婉拒", "DECLINE") },
            { "career.event.accept", new Entry("参加 >", "ACCEPT >") },
            { "career.event.footer", new Entry("活动会改变现金、粉丝或厂牌声誉", "EVENTS MAY CHANGE CASH, FANS, OR LABEL REPUTATION") },
            { "career.event.report.close", new Entry("收起战报，继续做歌 >", "CLOSE REPORT AND KEEP WORKING >") },
            { "career.event.report.closed", new Entry("活动结束 · 新的创作委托已进入收件箱", "EVENT COMPLETE · A NEW CREATIVE JOB IS IN YOUR INBOX") },
            { "career.event.freestyle.declined_result", new Entry("你拒绝了邀请。\n\n财务把“档期冲突”翻译成了“他当时在睡觉”。\n\n没有损失，也没有人记住这一天。", "YOU DECLINED THE INVITE.\n\nACCOUNTING TRANSLATED ‘SCHEDULING CONFLICT’ AS ‘THEY WERE ASLEEP.’\n\nNOTHING LOST. NOBODY REMEMBERS THIS DAY.") },
            { "career.event.diss.declined_result", new Entry("你决定保持沉默。\n\n对方宣布自己获胜，评论区宣布双方都输了。\n\n粉丝 -2　厂牌尊严 +0", "YOU DECIDED TO STAY SILENT.\n\nTHEY DECLARED VICTORY. THE COMMENTS DECLARED THAT BOTH SIDES LOST.\n\nFANS -2  LABEL DIGNITY +0") },
            { "career.event.producer.declined_result", new Entry("你拒绝了制作人的 Beat。\n\n@808ARCHIVE 回复了一个“收到”，然后把文件名改成了“给别人”。\n\n没有损失。", "YOU TURNED DOWN THE PRODUCER'S BEAT.\n\n@808ARCHIVE REPLIED ‘GOT IT,’ THEN RENAMED THE FILE ‘FOR SOMEONE ELSE.’\n\nNOTHING LOST.") },
            { "career.event.audition.declined_result", new Entry("你拒绝了邀请。\n\n节目组回复“了解”，然后在群里问还有谁能马上到。\n\n没有损失。", "YOU DECLINED THE INVITE.\n\nTHE CREW REPLIED ‘UNDERSTOOD,’ THEN ASKED THE GROUP CHAT WHO COULD ARRIVE IMMEDIATELY.\n\nNOTHING LOST.") },
            { "career.event.status.declined", new Entry("活动已婉拒 · 经纪人正在编造档期冲突", "EVENT DECLINED · MANAGEMENT IS INVENTING A SCHEDULING CONFLICT") },
            { "career.event.producer.accepted_result", new Entry("FEAT RULE // 合作规则\n\n本次 Beat 已由制作人提供，无法更换。\n你只负责完成自己的 Verse。", "FEAT RULE // COLLAB RULES\n\nTHE PRODUCER PROVIDED THE BEAT. IT CANNOT BE CHANGED.\nYOU ONLY NEED TO COMPLETE YOUR VERSE.") },
            { "career.event.producer.accepted_status", new Entry("FEAT 已接受 · 查看合作规则", "FEAT ACCEPTED · REVIEW THE COLLAB RULE") },
            { "career.event.freestyle.legacy_result", new Entry("模糊录像意外传播。\n\n现金 +¥80　粉丝 +7　厂牌生命 +3", "THE BLURRY RECORDING SPREAD BY ACCIDENT.\n\nCASH +¥80  FANS +7  LABEL HEALTH +3") },
            { "career.event.diss.won_result", new Entry("你的回应在二十四小时内完成。\n\n对方说“不回应了”，随后连续发了六条动态。\n\n粉丝 +16　厂牌生命 +5", "YOUR RESPONSE LANDED WITHIN TWENTY-FOUR HOURS.\n\nTHEY SAID ‘NO MORE RESPONSES,’ THEN POSTED SIX UPDATES.\n\nFANS +16  LABEL HEALTH +5") },
            { "career.event.diss.lost_result", new Entry("第三句 Punchline 没有人听懂，包括你自己。\n\n好消息是争议仍然带来了流量。\n\n粉丝 +6　厂牌生命 -2", "NOBODY UNDERSTOOD THE THIRD PUNCHLINE, INCLUDING YOU.\n\nTHE GOOD NEWS: THE ARGUMENT STILL BROUGHT TRAFFIC.\n\nFANS +6  LABEL HEALTH -2") },
            { "career.event.audition.completed_result", new Entry("节目播出后，你的忘词片段比完整表演多了三倍播放。\n\n厂牌决定把它称为病毒营销。\n\n现金 +¥260　粉丝 +24　厂牌生命 +8", "AFTER THE SHOW AIRED, THE CLIP OF YOU FORGETTING A LINE GOT THREE TIMES THE VIEWS OF THE FULL PERFORMANCE.\n\nTHE LABEL CALLED IT VIRAL MARKETING.\n\nCASH +¥260  FANS +24  LABEL HEALTH +8") },
            { "career.event.status.completed", new Entry("活动完成 · 职业生涯新增一段无法删除的互联网记录", "EVENT COMPLETE · YOUR CAREER NOW HAS AN UNDELETABLE INTERNET RECORD") },

            { "freestyle.status.invite", new Entry("FREESTYLE 邀约 // 4 词 · 4 句 · ONE TAKE", "FREESTYLE INVITE // 4 WORDS · 4 BARS · ONE TAKE") },
            { "freestyle.status.round", new Entry("WORD {0} / {1} · {2:0} 秒写一句", "WORD {0} / {1} · WRITE ONE BAR IN {2:0} SECONDS") },
            { "freestyle.status.bars_locked", new Entry("BARS LOCKED // 四句不能再修改", "BARS LOCKED // THE FOUR BARS CANNOT BE EDITED") },
            { "freestyle.status.skip_used", new Entry("SKIP USED // 新词：{0}", "SKIP USED // NEW WORD: {0}") },
            { "freestyle.status.one_take", new Entry("ONE TAKE // 固定 Beat · 四句一次录完", "ONE TAKE // FIXED BEAT · RECORD ALL FOUR BARS ONCE") },
            { "freestyle.status.result", new Entry("FREESTYLE SCORE {0:00} // {1}", "FREESTYLE SCORE {0:00} // {1}") },
            { "freestyle.status.complete", new Entry("FREESTYLE 完成 · ¥80 · 粉丝 +{0}", "FREESTYLE COMPLETE · ¥80 · FANS +{0}") },
            { "freestyle.status.in_progress", new Entry("FREESTYLE 进行中 · 完成当前挑战后才能离开", "FREESTYLE IN PROGRESS · FINISH THE CHALLENGE BEFORE LEAVING") },
            { "freestyle.status.back", new Entry("已返回录音室", "BACK IN THE STUDIO") },
            { "freestyle.feedback.time_up", new Entry("TIME UP // EMPTY BAR", "TIME UP // EMPTY BAR") },
            { "freestyle.feedback.time_up_detail", new Entry("时间到了，这一轮没有形成 Bar。", "TIME RAN OUT BEFORE A BAR WAS FORMED.") },
            { "freestyle.feedback.word_missed", new Entry("WORD MISSED", "WORD MISSED") },
            { "freestyle.feedback.word_missed_detail", new Entry("句子成立，但没有接住屏幕上的随机词。", "THE LINE DID NOT USE THE RANDOM WORD.") },
            { "freestyle.feedback.no_bar", new Entry("WORD USED // NO BAR", "WORD USED // NO BAR") },
            { "freestyle.feedback.spam", new Entry("你只是把那个词念了几遍。", "YOU JUST SAID THE WORD A FEW TIMES.") },
            { "freestyle.feedback.incoherent", new Entry("这个词出现了，但还没有形成可理解的表达。", "THE WORD APPEARS, BUT IT DOES NOT FORM A COHERENT BAR.") },
            { "freestyle.feedback.fire", new Entry("FIRE BAR // WORDPLAY +{0}", "FIRE BAR // WORDPLAY +{0}") },
            { "freestyle.feedback.fire_rhyme", new Entry("WORD HIT +10   RHYME +{0}   COMBO ×{1}", "WORD HIT +10   RHYME +{0}   COMBO ×{1}") },
            { "freestyle.feedback.fire_combo", new Entry("WORD HIT +10   COMBO ×{0}", "WORD HIT +10   COMBO ×{0}") },
            { "freestyle.feedback.word_hit", new Entry("WORD HIT +10", "WORD HIT +10") },
            { "freestyle.feedback.rhyme_combo", new Entry("RHYME +{0}   COMBO ×{1}", "RHYME +{0}   COMBO ×{1}") },
            { "freestyle.feedback.coherent", new Entry("表达成立   COMBO ×{0}", "COHERENT BAR   COMBO ×{0}") },
            { "freestyle.ui.title", new Entry("FREESTYLE // 即兴挑战", "FREESTYLE // RADIO CHALLENGE") },
            { "freestyle.ui.on_air", new Entry("ON AIR 98.7", "ON AIR 98.7") },
            { "freestyle.ui.invite_title", new Entry("FREESTYLE INVITE", "FREESTYLE INVITE") },
            { "freestyle.ui.host_name", new Entry("B1MENT RADIO // 主持人 LIVE", "B1MENT RADIO // HOST LIVE") },
            { "freestyle.ui.host_welcome", new Entry("欢迎来到 B1MENT RADIO。{0}，准备好了我们就开始吧。", "WELCOME TO B1MENT RADIO. {0}, WHEN YOU'RE READY, LET'S GET STARTED.") },
            { "freestyle.ui.rules", new Entry("4 WORDS\n4 BARS\nONE TAKE\n\n每个随机词有 {0:0} 秒。\n锁定后不能修改。\n四句完成后一次录完。", "4 WORDS\n4 BARS\nONE TAKE\n\n{0:0} SECONDS FOR EACH WORD.\nLOCKED BARS CANNOT BE EDITED.\nRECORD ALL FOUR IN ONE TAKE.") },
            { "freestyle.ui.rules_note", new Entry("重点不是把词塞进去。\n要让它成为一句成立的 Bar。", "DO NOT JUST INSERT THE WORD.\nTURN IT INTO A BAR THAT WORKS.") },
            { "freestyle.ui.rules_heading", new Entry("{0:0} 秒 / 词 · 4 词 / 4 句", "{0:0} SEC / WORD · 4 WORDS / 4 BARS") },
            { "freestyle.ui.rule.word.title", new Entry("必须出现当前给词", "USE THE PROMPT WORD") },
            { "freestyle.ui.rule.word.detail", new Entry("用它完成一句；只重复单词不算有效。", "BUILD A REAL BAR WITH IT. REPEATING IT DOES NOT COUNT.") },
            { "freestyle.ui.rule.rhyme.title", new Entry("押韵会加分", "RHYMES ADD SCORE") },
            { "freestyle.ui.rule.rhyme.detail", new Entry("韵脚越稳，RHYME 分与连击越高。", "CLEAN END RHYMES RAISE RHYME SCORE AND COMBO.") },
            { "freestyle.ui.rule.flow.title", new Entry("节奏与表达也计分", "FLOW AND DELIVERY COUNT") },
            { "freestyle.ui.rule.flow.detail", new Entry("句子成立、踩稳 Beat、演绎清楚都会加分。", "STAY ON BEAT, MAKE SENSE, AND DELIVER IT CLEANLY.") },
            { "freestyle.ui.rule.lock.title", new Entry("锁定后不能修改", "LOCKED MEANS FINAL") },
            { "freestyle.ui.rule.lock.detail", new Entry("每词 {0:0} 秒；四句完成后 ONE TAKE 录完。", "{0:0} SEC EACH. RECORD ALL FOUR IN ONE TAKE AT THE END.") },
            { "freestyle.ui.score_weights", new Entry("评分构成 // WORDPLAY 35% · RHYME 20%\nFLOW 30% · DELIVERY 15%", "SCORE MIX // WORDPLAY 35% · RHYME 20%\nFLOW 30% · DELIVERY 15%") },
            { "freestyle.ui.back_meta", new Entry("NAV // 录音室", "NAV // STUDIO") },
            { "freestyle.ui.back", new Entry("返回", "BACK") },
            { "freestyle.ui.ready_label", new Entry("READY CHECK // 开始后立即给出第一个词", "READY CHECK // THE FIRST WORD GOES LIVE IMMEDIATELY") },
            { "freestyle.ui.accept_meta", new Entry("LIVE SLOT // 4 WORDS · ONE TAKE", "LIVE SLOT // 4 WORDS · ONE TAKE") },
            { "freestyle.ui.accept", new Entry("接受挑战", "ACCEPT CHALLENGE") },
            { "freestyle.ui.random_word", new Entry("RANDOM WORD", "RANDOM WORD") },
            { "freestyle.ui.word_prompt", new Entry("把这个词变成一句能成立的 Bar。", "TURN THIS WORD INTO A BAR THAT WORKS.") },
            { "freestyle.ui.input_header", new Entry("你的即兴 // BAR {0}", "YOUR FREESTYLE // BAR {0}") },
            { "freestyle.ui.skip", new Entry("换词 ×1", "SKIP ×1") },
            { "freestyle.ui.used", new Entry("已使用", "USED") },
            { "freestyle.ui.lock_bar", new Entry("提交这一句 ▶", "LOCK BAR ▶") },
            { "freestyle.ui.bars_locked_title", new Entry("BARS LOCKED // 4 / 4", "BARS LOCKED // 4 / 4") },
            { "freestyle.ui.bars_locked_note", new Entry("四句已经锁定，不能修改。", "THE FOUR BARS ARE LOCKED AND CANNOT BE EDITED.") },
            { "freestyle.ui.empty_bar", new Entry("— EMPTY BAR —", "— EMPTY BAR —") },
            { "freestyle.ui.enter_one_take", new Entry("进入 ONE TAKE ▶\n固定 Beat · 一次录完", "ENTER ONE TAKE ▶\nFIXED BEAT · ONE RECORDING") },
            { "freestyle.ui.summary_used", new Entry("最高 COMBO ×{0}\nSKIP USED\n录音允许失败后重试一次", "BEST COMBO ×{0}\nSKIP USED\nONE RETRY IS AVAILABLE AFTER THE TAKE") },
            { "freestyle.ui.summary_saved", new Entry("最高 COMBO ×{0}\nSKIP SAVED\n录音允许失败后重试一次", "BEST COMBO ×{0}\nSKIP SAVED\nONE RETRY IS AVAILABLE AFTER THE TAKE") },
            { "freestyle.ui.one_take_title", new Entry("ONE TAKE // 4 BARS", "ONE TAKE // 4 BARS") },
            { "freestyle.ui.count_in", new Entry("COUNT IN // {0}", "COUNT IN // {0}") },
            { "freestyle.ui.recording", new Entry("● REC  {0:00.0}s / 32.0s", "● REC  {0:00.0}s / 32.0s") },
            { "freestyle.ui.transcribing", new Entry("LOCAL ASR // ANALYZING", "LOCAL ASR // ANALYZING") },
            { "freestyle.ui.take_saved", new Entry("TAKE SAVED // READY", "TAKE SAVED // READY") },
            { "freestyle.ui.mic_ready", new Entry("MIC READY // TAKE 1", "MIC READY // TAKE 1") },
            { "freestyle.ui.recovery", new Entry("RECOVERY DETECTED // 卡顿后重新接回 Beat", "RECOVERY DETECTED // YOU CAUGHT THE BEAT AGAIN") },
            { "freestyle.ui.analyzing_help", new Entry("正在本地识别唱词并计算 Flow……", "TRANSCRIBING LOCALLY AND CALCULATING FLOW...") },
            { "freestyle.ui.one_take_help", new Entry("Beat 固定。四句一次完成。", "THE BEAT IS FIXED. COMPLETE ALL FOUR BARS IN ONE TAKE.") },
            { "freestyle.ui.start_take", new Entry("● 开始 ONE TAKE\n倒数 3 秒", "● START ONE TAKE\n3-SECOND COUNT-IN") },
            { "freestyle.ui.stop_take", new Entry("■ STOP\n保存当前 TAKE", "■ STOP\nSAVE THIS TAKE") },
            { "freestyle.ui.cancel_count_in", new Entry("取消倒数", "CANCEL COUNT-IN") },
            { "freestyle.ui.analyzing", new Entry("正在分析……", "ANALYZING...") },
            { "freestyle.ui.retry", new Entry("重试 ×{0}", "RETRY ×{0}") },
            { "freestyle.ui.view_score", new Entry("查看评分 ▶", "VIEW SCORE ▶") },
            { "freestyle.ui.score_title", new Entry("FREESTYLE SCORE", "FREESTYLE SCORE") },
            { "freestyle.ui.crowd_title", new Entry("观众反应", "CROWD REACTION") },
            { "freestyle.ui.recovery_bonus", new Entry("+10 RECOVERY BONUS", "+10 RECOVERY BONUS") },
            { "freestyle.ui.reward", new Entry("奖励：¥80 · 粉丝与厂牌声誉根据表现结算", "REWARD: ¥80 · FANS AND LABEL HEALTH SCALE WITH PERFORMANCE") },
            { "freestyle.ui.claim", new Entry("领取奖励并返回 ▶", "CLAIM REWARD & RETURN ▶") },
            { "freestyle.ui.metric.wordplay", new Entry("WORDPLAY", "WORDPLAY") },
            { "freestyle.ui.metric.rhyme", new Entry("RHYME", "RHYME") },
            { "freestyle.ui.metric.flow", new Entry("FLOW", "FLOW") },
            { "freestyle.ui.metric.delivery", new Entry("DELIVERY", "DELIVERY") },
            { "freestyle.difficulty.easy", new Entry("简单", "EASY") },
            { "freestyle.difficulty.medium", new Entry("中等", "MEDIUM") },
            { "freestyle.difficulty.weird", new Entry("怪词", "WEIRD") },
            { "freestyle.crowd.high.0", new Entry("OOOOHHHHHH", "OOOOHHHHHH") },
            { "freestyle.crowd.high.1", new Entry("再来一轮！", "RUN ANOTHER ROUND!") },
            { "freestyle.crowd.high.2", new Entry("这真没写稿？", "NO WAY THAT WAS OFF THE TOP.") },
            { "freestyle.crowd.mid.0", new Entry("有几句真可以。", "COUPLE OF THOSE BARS WERE ACTUALLY NICE.") },
            { "freestyle.crowd.mid.1", new Entry("第三个词开始慌了哈哈。", "WORD THREE HAD YOU PANICKING.") },
            { "freestyle.crowd.mid.2", new Entry("还行，再来一轮应该更好。", "NOT BAD. RUN IT AGAIN SOMETIME.") },
            { "freestyle.crowd.low.0", new Entry("Beat 已经尽力了。", "THE BEAT DID EVERYTHING IT COULD.") },
            { "freestyle.crowd.low.1", new Entry("第二个词以后发生了什么？", "WHAT HAPPENED AFTER WORD TWO?") },
            { "freestyle.crowd.low.2", new Entry("建议下次 Freestyle 带稿。", "MAYBE BRING NOTES NEXT TIME.") },
            { "freestyle.crowd.weird", new Entry("等等，那个怪词真让他圆回来了？", "WAIT, THEY ACTUALLY MADE THE WEIRD WORD WORK?") },
            { "freestyle.crowd.spam", new Entry("他真的把那个词念了三遍。", "THEY REALLY JUST SAID THE WORD THREE TIMES.") },
            { "freestyle.crowd.recovery", new Entry("我以为他卡死了，居然接回来了。", "THOUGHT THEY LOST IT, THEN CAUGHT THE BEAT AGAIN.") },
            { "freestyle.crowd.all_four", new Entry("四个词全接住了。", "THEY CAUGHT ALL FOUR.") },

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
