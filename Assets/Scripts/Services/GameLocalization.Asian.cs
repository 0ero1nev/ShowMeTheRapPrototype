using System;
using System.Collections.Generic;

internal static partial class GameLocalization
{
    private sealed class AsianEntry
    {
        public readonly string japanese;
        public readonly string korean;

        public AsianEntry(string japanese, string korean)
        {
            this.japanese = japanese;
            this.korean = korean;
        }
    }

    // Japanese and Korean live beside the same stable keys as Chinese and
    // English. Keeping them out of UI code prevents another language switch
    // from becoming a page-by-page conditional rewrite.
    private static readonly Dictionary<string, AsianEntry> asianEntries =
        new Dictionary<string, AsianEntry>(StringComparer.Ordinal)
        {
            { "phone.home.signal", new AsianEntry("03:17　Wi-Fi借用成功　ファン {0}", "03:17　Wi-Fi 연결 성공　팬 {0}") },
            { "phone.home.greeting", new AsianEntry("こんばんは、{0}", "좋은 저녁이야, {0}") },
            { "phone.app.contacts", new AsianEntry("連絡先", "연락처") },
            { "phone.app.jobs", new AsianEntry("依頼", "의뢰") },
            { "phone.feed.title", new AsianEntry("通知 // キャリア動向", "알림 // 커리어 소식") },
            { "phone.feed.summary", new AsianEntry("現在の依頼：{0}\nレーベルの成長に合わせて新しい連絡先が増えます。", "현재 가능한 의뢰: {0}\n레이블이 성장하면 새로운 연락처가 추가됩니다.") },
            { "phone.contacts.recent", new AsianEntry("メッセージ // 最近の連絡先", "메시지 // 최근 연락처") },
            { "phone.contact.open", new AsianEntry("会話を開く", "전체 대화 열기") },
            { "phone.contact.back", new AsianEntry("< 戻る", "< 뒤로") },
            { "phone.contact.theme.still_alive", new AsianEntry("テーマ：STILL ALIVE  →", "테마: STILL ALIVE  →") },
            { "phone.contact.view_job", new AsianEntry("依頼を見る // {0}  →", "의뢰 보기 // {0}  →") },
            { "phone.contact.new", new AsianEntry("新しい連絡先", "새 연락처") },
            { "phone.contact.new_message", new AsianEntry("新着メッセージ", "새 메시지") },
            { "phone.contact.new_song", new AsianEntry("新曲 // {0}  →", "새 곡 // {0}  →") },
            { "phone.contact.popup.job", new AsianEntry("新しい依頼だ。話す？", "새 의뢰가 있어. 얘기할래?") },
            { "phone.contact.start_making", new AsianEntry("制作を始める  >", "제작 시작  >") },
            { "phone.contact.wait_message", new AsianEntry("次のメッセージを待とう。", "다음 메시지를 기다리자.") },
            { "phone.contact.job.still_alive", new AsianEntry("ここがまだ生きていると伝えろ。", "이곳이 아직 살아 있다고 알려.") },
            { "phone.contact.job.street_story", new AsianEntry("地下室の物語を書け。", "지하실의 이야기를 써.") },
            { "phone.job.new_song", new AsianEntry("新曲", "새 곡") },
            { "phone.job.direction", new AsianEntry("方向 // {0}", "방향 // {0}") },
            { "phone.contact.no_jobs", new AsianEntry("新しい依頼はまだない", "아직 새 의뢰가 없습니다") },
            { "phone.launcher.unread", new AsianEntry("携帯｜新しい依頼メッセージがあります。", "휴대폰｜새 의뢰 메시지가 있습니다.") },
            { "phone.launcher.open", new AsianEntry("携帯｜連絡先、依頼、SOUNDREINを開く。", "휴대폰｜연락처, 의뢰, SOUNDREIN 열기.") },
            { "phone.status.open", new AsianEntry("携帯を開いた · UNDERGO内部通信", "휴대폰 열림 · UNDERGO 내부 통신") },
            { "phone.status.closed", new AsianEntry("携帯を閉じた · 未読は連絡先に残っています", "휴대폰 닫힘 · 읽지 않은 메시지는 연락처에 남아 있습니다") },
            { "phone.desktop.contacts.tooltip", new AsianEntry("連絡先｜依頼主を確認。", "연락처｜의뢰인 확인.") },
            { "phone.desktop.contacts.status", new AsianEntry("連絡先を開いた · 成長すると新しい人物が現れます", "연락처 열림 · 레이블이 성장하면 새로운 사람이 나타납니다") },
            { "phone.desktop.soundrein.tooltip", new AsianEntry("SOUNDREIN｜曲とリスナーコメントを見る。", "SOUNDREIN｜곡과 청취자 댓글 보기.") },
            { "phone.desktop.soundrein.status", new AsianEntry("SOUNDREINを開いた · コメント欄は曲より先に完成しがち", "SOUNDREIN 열림 · 댓글은 보통 곡보다 먼저 완성됩니다") },
            { "phone.desktop.jobs.tooltip", new AsianEntry("依頼｜未完了の制作依頼だけを表示。", "의뢰｜완료하지 않은 제작 의뢰만 표시.") },
            { "phone.desktop.jobs.status", new AsianEntry("依頼一覧を開いた · 完了済みは表示されません", "의뢰 목록 열림 · 완료한 작업은 표시되지 않습니다") },
            { "phone.desktop.archive.tooltip", new AsianEntry("作品アーカイブ｜完了作品を確認して再録音。", "작품 보관함｜완료한 작업 확인 및 재녹음.") },
            { "phone.desktop.archive.status", new AsianEntry("作品アーカイブを開いた · 再録音すると旧スコアを上書きします", "작품 보관함 열림 · 재녹음하면 이전 점수를 덮어씁니다") },

            { "settings.ui_language", new AsianEntry("UI言語", "UI 언어") },
            { "settings.transcript_language", new AsianEntry("録音認識言語", "녹음 인식 언어") },
            { "settings.saved_local", new AsianEntry("設定は端末内に保存 · ネット接続不要", "설정은 기기에 저장됨 · 네트워크 불필요") },
            { "settings.language_locked", new AsianEntry("文字起こし完了後に言語を変更できます", "음성 인식이 끝난 뒤 언어를 변경할 수 있습니다") },
            { "settings.status.ui_language", new AsianEntry("UI言語：{0}", "UI 언어: {0}") },
            { "settings.status.recognition", new AsianEntry("録音認識言語：{0}", "녹음 인식 언어: {0}") },
            { "settings.status.recognition_auto", new AsianEntry("言語の自動認識を有効化", "언어 자동 감지 활성화") },
            { "settings.status.recognition_selected", new AsianEntry("認識言語：{0}", "인식 언어: {0}") },
            { "app.audio.local", new AsianEntry("すべての音声は端末内で処理されます", "모든 오디오는 기기에서만 처리됩니다") },

            { "studio.brief.countdown", new AsianEntry("破産まで · 7 DAYS", "파산까지 · 7 DAYS") },
            { "studio.brief.health", new AsianEntry("レーベル生命 {0}%　家賃滞納 ¥2,000", "레이블 생명 {0}%　밀린 임대료 ¥2,000") },
            { "studio.brief.welcome", new AsianEntry("{0}、今日もUNDERGOへようこそ。", "{0}, 오늘도 UNDERGO에 온 걸 환영해.") },
            { "studio.brief.first", new AsianEntry("昔はここで大勢が録音していた。今はもう、誰もこの場所を覚えていない。\n\n機材は古く、金も尽きかけている。ボスが最初の依頼を携帯に送った。このレーベルがまだ消えていないと証明する曲を作れ。", "예전에는 많은 사람이 여기서 녹음했다. 지금은 아무도 이곳을 기억하지 않는다.\n\n장비는 낡았고 돈도 거의 없다. 보스가 첫 의뢰를 휴대폰으로 보냈다. 이 레이블이 아직 사라지지 않았다는 곡을 만들어라.") },
            { "studio.brief.later", new AsianEntry("エアコンはまだ壊れている。経理は給水機を売れば何日もつか計算し、ボスは大家の連絡を見ていないふりをしている。\n\n古い携帯が突然震えた。まだ息をしているこのレーベルに、また誰かが仕事を任せるらしい。", "에어컨은 여전히 고장 났다. 회계는 정수기를 팔면 며칠 버틸지 계산하고, 보스는 집주인 메시지를 못 본 척한다.\n\n낡은 휴대폰이 갑자기 울린다. 아직 숨 쉬는 이 레이블에 누군가 또 일을 맡기려는 모양이다.") },
            { "studio.brief.phone", new AsianEntry("右上の携帯で新しい制作依頼を確認しよう。", "오른쪽 위 휴대폰에서 새 제작 의뢰를 확인하세요.") },
            { "studio.brief.camera", new AsianEntry("OFFICE_CAM_02　　第 {0} 日　　ネット：上階のWi-Fiを借用中", "OFFICE_CAM_02　　{0}일 차　　네트워크: 위층 Wi-Fi 사용 중") },
            { "studio.brief.tip", new AsianEntry("TIP // 携帯の振動は物語、または新しい業界事故の合図。", "TIP // 휴대폰 진동은 스토리 또는 새로운 업계 사고의 신호다.") },

            { "contact.boss.name", new AsianEntry("BOSS // UNDERGO", "BOSS // UNDERGO") },
            { "contact.boss.role", new AsianEntry("レーベルボス", "레이블 보스") },
            { "contact.boss.description", new AsianEntry("予算は不安定。口調だけはいつも安定。", "예산은 불안정하지만 말투는 늘 안정적이다.") },
            { "contact.boss.last", new AsianEntry("ここがまだ生きていると伝えろ。", "이곳이 아직 살아 있다고 알려.") },
            { "contact.boss.time", new AsianEntry("03:12", "03:12") },
            { "contact.boss.chat.0", new AsianEntry("酔いは覚めたか？", "술은 깼냐?") },
            { "contact.boss.chat.1", new AsianEntry("本気でやり直すなら、", "정말 다시 시작하고 싶다면,") },
            { "contact.boss.chat.2", new AsianEntry("ここがまだ生きていると皆に伝えろ。", "이곳이 아직 살아 있다고 모두에게 알려.") },

            { "contact.moon.name", new AsianEntry("DJ MIKE // 地下DJ", "DJ MIKE // 언더그라운드 DJ") },
            { "contact.moon.role", new AsianEntry("地下DJ", "언더그라운드 DJ") },
            { "contact.moon.description", new AsianEntry("昔UNDERGOで地下イベントを開いていた。忘れられる前の姿を知っている。", "예전에 UNDERGO에서 언더그라운드 공연을 열었다. 잊히기 전 이곳의 모습을 기억한다.") },
            { "contact.moon.last", new AsianEntry("チャンスがある。あの場所の話を書け。", "기회가 하나 있어. 그곳의 이야기를 써.") },
            { "contact.moon.time", new AsianEntry("たった今", "방금") },
            { "contact.moon.chat.0", new AsianEntry("Yo。新曲を聴いた。あの地下室がまだ開いてるとはな。", "Yo. 새 곡 들었어. 그 지하실이 아직 열려 있을 줄은 몰랐네.") },
            { "contact.moon.chat.1", new AsianEntry("誰だ？", "누구지?") },
            { "contact.moon.chat.2", new AsianEntry("昔そこで地下イベントをやっていた。あの場所には物語があったが、今は誰も覚えていない。", "예전에 거기서 언더그라운드 공연을 열었어. 그곳에는 많은 이야기가 있었지만 이제 아무도 기억하지 않아.") },
            { "contact.moon.chat.3", new AsianEntry("チャンスがある。あの場所について曲を作れ。昔何があったか、新しい連中に知らせるんだ。", "기회가 있어. 그곳에 관한 곡을 만들어. 예전에 무슨 일이 있었는지 새 세대에게 알려 줘.") },

            { "contact.blockfm.name", new AsianEntry("BLOCK FM // ストリートラジオ", "BLOCK FM // 스트리트 라디오") },
            { "contact.blockfm.role", new AsianEntry("ストリートラジオ", "스트리트 라디오") },
            { "contact.blockfm.description", new AsianEntry("ストリート曲だけを扱う。放送時に最高の一行を切る可能性あり。", "거리 이야기가 담긴 곡만 받는다. 방송에서 최고의 한 줄을 잘라낼 수도 있다.") },
            { "contact.blockfm.last", new AsianEntry("番組は本物を求めている。放送できる本物を。", "프로그램은 진짜를 원한다. 방송 가능한 진짜를.") },
            { "contact.blockfm.time", new AsianEntry("昨日", "어제") },
            { "contact.blockfm.chat.0", new AsianEntry("番組は本物を求めている。", "프로그램은 진짜를 원한다.") },
            { "contact.blockfm.chat.1", new AsianEntry("どれくらい本物？", "얼마나 진짜여야 하지?") },
            { "contact.blockfm.chat.2", new AsianEntry("放送できる程度の本物だ。汚い言葉は消せるが、弱さは消せない。", "방송할 수 있을 만큼 진짜여야 해. 욕은 묵음 처리할 수 있지만 약한 기세는 못 살려.") },
            { "contact.blockfm.chat.3", new AsianEntry("Beatは現場で渡す。最高の一行を先にSNSへ上げるな。", "Beat는 현장에서 준다. 최고의 한 줄을 미리 SNS에 올리지 마.") },

            { "contact.vanta.name", new AsianEntry("VANTA // オンラインプロデューサー", "VANTA // 온라인 프로듀서") },
            { "contact.vanta.role", new AsianEntry("オンラインプロデューサー", "온라인 프로듀서") },
            { "contact.vanta.description", new AsianEntry("連絡はオンラインのみ。アイコンは3年同じ、料金は毎週変わる。", "온라인으로만 연락한다. 프로필은 3년째 그대로지만 가격은 매주 바뀐다.") },
            { "contact.vanta.last", new AsianEntry("Beatを送った。料金はファイル名、パスワードは別料金。", "Beat 보냈어. 가격은 파일명에 있고 비밀번호는 별도야.") },
            { "contact.vanta.time", new AsianEntry("月曜", "월요일") },
            { "contact.vanta.chat.0", new AsianEntry("Beatを送った。", "Beat 보냈어.") },
            { "contact.vanta.chat.1", new AsianEntry("なぜファイル名がFINAL_本当の最終版_47なんだ？", "파일명이 왜 FINAL_진짜최종_47이지?") },
            { "contact.vanta.chat.2", new AsianEntry("料金はファイル名、パスワードは別料金。", "가격은 파일명에 있고 비밀번호는 별도야.") },
            { "contact.vanta.chat.3", new AsianEntry("居場所は聞くな。低遅延なら会ったことにしよう。", "어디 있냐고 묻지 마. 지연이 낮으면 만난 걸로 치자.") },

            { "contact.listener.name", new AsianEntry("@LASTSEEN_2AM // リスナー", "@LASTSEEN_2AM // 청취자") },
            { "contact.listener.role", new AsianEntry("一般リスナー", "일반 청취자") },
            { "contact.listener.description", new AsianEntry("初めてUNDERGOへ直接連絡してきた普通のリスナー。消しきれない記憶を曲にしたい。", "UNDERGO에 먼저 연락한 첫 일반 청취자. 완전히 지우지 못한 기억을 곡으로 만들고 싶어 한다.") },
            { "contact.listener.last", new AsianEntry("リクエストは受けますか？", "신청곡도 받나요?") },
            { "contact.listener.time", new AsianEntry("たった今", "방금") },
            { "contact.listener.chat.0", new AsianEntry("リクエストは受けますか？", "신청곡도 받나요?") },
            { "contact.listener.chat.1", new AsianEntry("ある人と4年間付き合っていました。先週、別れました。", "한 사람과 4년을 만났어요. 지난주에 헤어졌고요.") },
            { "contact.listener.chat.2", new AsianEntry("その人は去ったのに、生活のどこにでもまだいるんです。", "그 사람은 떠났는데 생활 곳곳에 아직 남아 있어요.") },
            { "contact.listener.chat.3", new AsianEntry("作れますか？", "만들 수 있나요?") },

            { "contact.diss.name", new AsianEntry("地下DISSバトル", "언더그라운드 DISS 배틀") },
            { "contact.diss.time", new AsianEntry("今", "지금") },
            { "contact.diss.last", new AsianEntry("匿名マッチ開始。勝敗どちらも番組のネタになる。", "익명 매칭 시작. 승패 모두 방송 소재가 된다.") },
            { "contact.diss.open", new AsianEntry("地下DISSバトルを開く", "언더그라운드 DISS 배틀 열기") },
            { "contact.diss.role", new AsianEntry("匿名番組 · 弁護士は一応オンライン", "익명 프로그램 · 변호사 임시 접속 중") },
            { "contact.diss.dossier", new AsianEntry("対戦相手ファイル // 攻撃可能情報", "상대 파일 // 공격 가능 정보") },
            { "contact.diss.accept", new AsianEntry("マッチ承認 // 地下リングへ →", "매치 수락 // 언더그라운드 링 입장 →") },
            { "contact.diss.prototype_note", new AsianEntry("初期版はテキストでの参加に対応。録音Takeとローカル文字起こしは今後接続予定。", "첫 버전은 텍스트 배틀을 지원합니다. 녹음 Take와 로컬 전사는 이후 연결됩니다.") },

            { "beat.status.play", new AsianEntry("PLAY · ドラムとメロディの相性を確認", "PLAY · 드럼과 멜로디가 어울리는지 확인") },
            { "beat.status.pause", new AsianEntry("PAUSE · 現在のリズムを保存", "PAUSE · 현재 리듬 저장됨") },
            { "beat.status.to_lyrics", new AsianEntry("韻は必須じゃない。日記でもメニューでも、好きに書け。", "라임은 필수가 아니다. 일기든 메뉴든 마음대로 써.") },
            { "beat.timeline.time", new AsianEntry("時間 →", "시간 →") },
            { "beat.timeline.volume", new AsianEntry("音量", "볼륨") },
            { "beat.timeline.beat", new AsianEntry("拍 {0}", "박자 {0}") },
            { "beat.timeline.marker", new AsianEntry("第 {0} 拍 · ステップ {1}", "{0}박 · {1}스텝") },
            { "beat.pitch.airy", new AsianEntry("AIRY｜最も高く軽い。GROOVE -5 · EMOTION +15 · CATCHY +5", "AIRY｜가장 높고 가벼움. GROOVE -5 · EMOTION +15 · CATCHY +5") },
            { "beat.pitch.bright", new AsianEntry("BRIGHT｜高めで明瞭。GROOVE ±0 · EMOTION +5 · CATCHY +10", "BRIGHT｜높고 선명함. GROOVE ±0 · EMOTION +5 · CATCHY +10") },
            { "beat.pitch.steady", new AsianEntry("STEADY｜安全な中間。GROOVE +15 · EMOTION -5 · CATCHY +5", "STEADY｜안정적인 중간. GROOVE +15 · EMOTION -5 · CATCHY +5") },
            { "beat.pitch.dark", new AsianEntry("DARK｜低めで重い。GROOVE +5 · EMOTION +15 · CATCHY -5", "DARK｜낮고 무거움. GROOVE +5 · EMOTION +15 · CATCHY -5") },
            { "beat.pitch.deep", new AsianEntry("DEEP｜最も低く太い。GROOVE +10 · EMOTION +10 · CATCHY -10", "DEEP｜가장 낮고 두꺼움. GROOVE +10 · EMOTION +10 · CATCHY -10") },

            { "lyrics.record.guide_on", new AsianEntry("歌詞ガイド ON", "가사 가이드 ON") },
            { "lyrics.record.freestyle_on", new AsianEntry("フリースタイル · 歌詞ガイドなし", "프리스타일 · 가사 가이드 없음") },
            { "lyrics.record.preparing", new AsianEntry("ブース準備完了 · マイクを準備中", "부스 준비 완료 · 마이크 준비 중") },
            { "lyrics.tooltip.language", new AsianEntry("ローカル音声認識言語を変更", "로컬 음성 인식 언어 변경") },
            { "lyrics.tooltip.add_line", new AsianEntry("歌詞を1行追加。自動生成は4行固定", "가사 한 줄 추가. 자동 생성은 4줄로 고정") },
            { "lyrics.rhyme", new AsianEntry("ライム", "라임") },
            { "lyrics.tooltip.pause_beat", new AsianEntry("指定Beatを一時停止", "지정 Beat 일시 정지") },
            { "lyrics.tooltip.play_beat", new AsianEntry("指定Beatを再生", "지정 Beat 재생") },
            { "lyrics.button.back", new AsianEntry("Beat制作へ戻る", "Beat 제작으로 돌아가기") },
            { "lyrics.button.writer_busy", new AsianEntry("レーベルライターが歌詞を作成中", "레이블 작사가가 가사 작성 중") },
            { "lyrics.button.new_draft", new AsianEntry("現在の依頼でもう一案を生成", "현재 의뢰로 새 초안 생성") },
            { "lyrics.button.keep", new AsianEntry("現在の歌詞で録音ブースへ", "현재 가사로 녹음 부스 이동") },
            { "lyrics.button.freestyle", new AsianEntry("歌詞を使わずフリースタイルで録音", "가사 없이 프리스타일로 녹음") },
            { "lyrics.writer.online", new AsianEntry("WRITER ONLINE // 4行を書き直しています……", "WRITER ONLINE // 네 줄을 다시 쓰는 중……") },

            { "record.status.get_ready", new AsianEntry("GET READY // カウント後、最初の拍から開始", "GET READY // 카운트 후 첫 박부터 시작") },
            { "record.status.recording", new AsianEntry("REC {0:0.0}s / 60.0s // STOPでいつでも保存", "REC {0:0.0}s / 60.0s // STOP으로 언제든 저장") },
            { "record.status.take_analyzing", new AsianEntry("TAKE SAVED {0:0.0}s // 歌詞全体を認識中", "TAKE SAVED {0:0.0}s // 전체 가사 인식 중") },
            { "record.status.take_ready", new AsianEntry("TAKE SAVED {0:0.0}s // 試聴、再録音、またはミックスへ", "TAKE SAVED {0:0.0}s // 미리 듣기, 재녹음 또는 믹스로 이동") },
            { "record.status.score", new AsianEntry("パフォーマンス {0:000} // キーワード +{1} // ライム {2}×5 = +{3}", "퍼포먼스 {0:000} // 키워드 +{1} // 라임 {2}×5 = +{3}") },
            { "record.status.guide_idle", new AsianEntry("最大60秒 // いつでもSTOP // 声に出すほど良い", "최대 60초 // 언제든 STOP // 직접 부르면 더 좋음") },
            { "record.status.freestyle_idle", new AsianEntry("最大60秒 // いつでもSTOP // ヘッドホンで認識精度向上", "최대 60초 // 언제든 STOP // 헤드폰 사용 시 인식 향상") },
            { "record.transcript.analyzing", new AsianEntry("ANALYZING TAKE // 歌詞全体を認識中……", "ANALYZING TAKE // 전체 가사 처리 중……") },
            { "record.transcript.listening", new AsianEntry("LISTENING // このフレーズを認識中……", "LISTENING // 이 구절 인식 중……") },
            { "record.transcript.waiting", new AsianEntry("LISTENING // はっきりした声を待っています……", "LISTENING // 선명한 음성을 기다리는 중……") },
            { "record.transcript.freestyle", new AsianEntry("FREESTYLE MODE // マイクONで歌詞がここに表示", "FREESTYLE MODE // 마이크가 켜지면 가사가 여기에 표시") },
            { "record.headphones", new AsianEntry("きれいに録音するにはヘッドホン推奨", "깔끔한 녹음을 위해 헤드폰을 권장합니다") },

            { "mix.status.released", new AsianEntry("仮想リリース完了：録音はPC外へ送信されていません", "가상 발매 완료: 녹음은 컴퓨터 밖으로 전송되지 않았습니다") },
            { "mix.transcript.empty", new AsianEntry("明瞭な歌詞を認識できませんでした\n\n{0}", "선명한 가사를 인식하지 못했습니다\n\n{0}") },
            { "mix.transcript.saved", new AsianEntry("TRANSCRIPT SAVED // {0}文字 // {1} // 録音は未送信", "TRANSCRIPT SAVED // {0}자 // {1} // 녹음 업로드 안 됨") },
            { "mix.progress.buffer", new AsianEntry("オーディオバッファを準備中……", "오디오 버퍼 준비 중……") },
            { "mix.progress.sync", new AsianEntry("Beatとボーカルの同期プレビューを作成中……", "Beat와 보컬 동기화 미리 보기 생성 중……") },
            { "mix.progress.autotune", new AsianEntry("AUTO TUNEボーカルを生成中……", "AUTO TUNE 보컬 생성 중……") },
            { "mix.progress.raw", new AsianEntry("元のボーカルを読み込み中……", "원본 보컬 불러오는 중……") },
            { "mix.progress.transcript", new AsianEntry("ローカル歌詞認識を実行中……", "로컬 가사 인식 실행 중……") },
            { "mix.progress.final", new AsianEntry("最終処理を確定中……", "최종 처리 결과 적용 중……") },
            { "mix.progress.done_tuned", new AsianEntry("処理完了 ✓　AUTO TUNE ✓　{0:0.00} SEC", "처리 완료 ✓　AUTO TUNE ✓　{0:0.00} SEC") },
            { "mix.progress.done_raw", new AsianEntry("処理完了 ✓　元ボーカル保持 ✓　{0:0.00} SEC", "처리 완료 ✓　원본 보컬 유지 ✓　{0:0.00} SEC") },

            { "release.online", new AsianEntry("オンライン {0}", "온라인 {0}") },
            { "release.replies", new AsianEntry("返信 {0}/{1}", "답글 {0}/{1}") },
            { "release.pinned_boss", new AsianEntry("固定  レーベルボス // UNDERGO", "고정  레이블 보스 // UNDERGO") },
            { "release.just_now", new AsianEntry("たった今  ·  総合 {0}/100", "방금  ·  종합 {0}/100") },
            { "release.audience", new AsianEntry("リスナーの反応", "청취자 반응") },
            { "release.comments_loading", new AsianEntry("コメント読み込み中……", "댓글 불러오는 중……") },
            { "release.read_comments", new AsianEntry("先にコメントを見る", "먼저 댓글 보기") },
            { "release.finish_tutorial", new AsianEntry("チュートリアル完了  [F5]", "튜토리얼 완료  [F5]") },
            { "release.make_another", new AsianEntry("もう1曲作る  [F5]", "한 곡 더 만들기  [F5]") },
            { "release.return_studio", new AsianEntry("スタジオへ戻る  [ESC]", "스튜디오로 돌아가기  [ESC]") },
            { "release.status.returned", new AsianEntry("スタジオへ戻りました · リリース結果を保存済み", "스튜디오 복귀 · 발매 결과 저장됨") },
            { "release.grade.s", new AsianEntry("S · ジャケットを確保", "S · 커버 잠금") },
            { "release.grade.a", new AsianEntry("A · 今すぐリリース", "A · 지금 발매") },
            { "release.grade.b", new AsianEntry("B · 光るものがある", "B · 뭔가 있다") },
            { "release.grade.c", new AsianEntry("C · 炎上候補", "C · 논란 후보") },
            { "release.grade.d", new AsianEntry("D · 具体的にひどい", "D · 구체적으로 별로") },

            { "app.status.stage.brief", new AsianEntry("メッセージとジョブを現在の言語で更新しました", "메시지와 작업을 현재 언어로 새로고침했습니다") },
            { "app.status.stage.beat", new AsianEntry("Beat画面を現在の言語で更新しました", "Beat 화면을 현재 언어로 새로고침했습니다") },
            { "app.status.stage.lyrics", new AsianEntry("歌詞画面を現在の言語で更新しました", "가사 화면을 현재 언어로 새로고침했습니다") },
            { "app.status.stage.record", new AsianEntry("録音画面を現在の言語で更新しました", "녹음 화면을 현재 언어로 새로고침했습니다") },
            { "app.status.stage.mix", new AsianEntry("ミックス画面を現在の言語で更新しました", "믹스 화면을 현재 언어로 새로고침했습니다") },
            { "app.status.stage.release", new AsianEntry("リリース画面を現在の言語で更新しました", "발매 화면을 현재 언어로 새로고침했습니다") },
            { "app.status.stage.freestyle", new AsianEntry("フリースタイル画面を現在の言語で更新しました", "프리스타일 화면을 현재 언어로 새로고침했습니다") },
            { "record.status.waiting", new AsianEntry("録音待機中", "녹음 대기 중") },
            { "record.status.pending", new AsianEntry("実際の歌詞はまだ解析されていません", "실제 가사는 아직 분석되지 않았습니다") },
            { "record.status.processing", new AsianEntry("録音をローカルで解析中……", "녹음을 로컬에서 분석 중……") },
            { "beat.boss.refresh.empty", new AsianEntry("まずは自由に叩いて、自分がうなずける順番を見つけろ。", "먼저 자유롭게 두드려서 네가 고개를 끄덕일 순서를 찾아봐.") },
            { "beat.boss.refresh.recording", new AsianEntry("よし、聴いてる。さっきの感覚のまま叩け。", "좋아, 듣고 있어. 방금 그 느낌대로 연주해.") },
            { "beat.boss.refresh.pattern", new AsianEntry("聴いてる。もう一度流して、ドラムとメロディが一緒に動いているか確かめろ。", "듣고 있어. 다시 재생해서 드럼과 멜로디가 함께 움직이는지 확인해.") },
            { "lyrics.boss.refresh", new AsianEntry("{0}行目を続けろ。韻を追う前に、まず意味をはっきりさせろ。", "{0}번째 줄을 계속 써. 라임을 쫓기 전에 뜻부터 분명히 해.") }
        };

    private static bool TryGetAsianTranslation(GameUiLanguage language,
        string key, out string value)
    {
        AsianEntry entry;
        if (!asianEntries.TryGetValue(key, out entry))
        {
            value = null;
            return false;
        }
        value = language == GameUiLanguage.Japanese
            ? entry.japanese : entry.korean;
        return !string.IsNullOrWhiteSpace(value);
    }
}
