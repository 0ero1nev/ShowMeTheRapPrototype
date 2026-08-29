# Beat keyboard entry guide

Verified in Unity 6000.5.7f1 on 2026-08-27.

- `BeatKeyboardGuideTests.RunChecks`: 27 checks passed in the Unity editor.
- Covers first entry, other pages/modals, click/drag/release consumption,
  retained keyboard events, repeat entry, dismissal save round-trip, and old saves.
- Visual inspection used the actual `DrawBeatKeyboardGuide` and input handler
  over the Beat hardware texture in an isolated EditorWindow. No Awake, microphone,
  career reset, or new-game flow was invoked by the harness.
- Chinese, English, Japanese, and Korean labels fit without clipping.
- Dismissing click left the underlying test button counter at 0; the following
  click incremented it to 1. Screenshots retain Chinese and English appearances.
- The temporary preview window and its script were removed after verification.
- Live pad audio was not auditioned; the existing pad trigger still runs after
  acknowledging the guide, and input tests ensure the guide does not consume keys.

## Recording follow-up step

- Updated suite: 36 checks passed in Unity, including recording-step transitions,
  completion/save round-trip, modal suppression, pointer shielding, and target
  geometry at four window sizes.
- After the first card, the second hint says “找到鼓点后点击录音进行录制” and
  points down to the same rectangle used by the real drum-record button.
- The second card shields clicks on its text only; it does not block the record
  button or the performance keys. Completion is called after StartBeatboxRecording
  has entered recording mode, and is preserved in the career save.
- Actual guide rendering and input were inspected in an isolated EditorWindow
  with a stub recorder on the real button rectangle. The first click advanced
  to the recording hint (0 record clicks); clicking the target incremented to 1
  and removed the hint. No real recording or career reset was invoked.
- Chinese and English text contrast, wrapping, and arrow placement verified.
  Screenshots: recording-step-chinese.jpeg and recording-step-english.jpeg.
- Temporary recording preview window and script removed after verification.

## Delayed stop-recording step

- Updated suite: 53 checks passed in Unity. New cases cover minimum hits, the
  three-second delay from the first recorded hit (not the REC click), empty takes,
  take restart, overlays, input shielding, save round-trip, and conversion.
- During an active drum recording, four recorded hits and at least three seconds
  from the first hit reveal the third card pointing at the same control, now
  labeled “结束录音”. It never stops recording automatically or consumes J/K/L.
- The card reads “录制完成后点击结束，鼓点会转化到面板”. Stopping a nonempty take
  completes this step after conversion; the completion flag persists in the save.
- Isolated visual QA used the actual button/guide renderers and conversion
  method, with a test input collector and editor clock instead of live audio.
  REC showed no third card; three J/K/L hits still showed none; a fourth hit
  after the delay showed the card. Clicking STOP removed it and converted all
  four test events to pattern cells. The test also confirms bass is preserved.
- Chinese/English text and arrow placement verified. Screenshots:
  stop-step-chinese.jpeg and stop-step-english.jpeg.
- No microphone, live recording, career reset, or real-player pattern edits were
  performed by the preview. Temporary preview script/window removed afterward.

## Melody discovery follow-up

- Updated suite: 64 checks passed in Unity. New cases cover ordering after drum
  conversion, numeric/numpad input passthrough, modal suppression, completion in
  melody preview/recording, pointer shielding, drum preservation, and save state.
- After a nonempty drum take is stopped and converted, the right melody panel
  displays “点击键盘 1–5，找到旋律” with five numeric keycaps. The first melody
  note completes the guide after normal note playback; completion is saved.
- Isolated visual QA rendered the actual guide and exercised its input handler.
  Pressing 1 incremented the preview input counter to 1 and removed the card.
  Chinese/English layout and contrast verified, with drum controls unobscured.
  Screenshots: melody-step-chinese.jpeg and melody-step-english.jpeg.
- The preview used a synthetic note callback, not live audio. No microphone,
  real-player patterns, or career saves were changed. The temporary preview
  script and window were removed after verification.

## Melody recording button follow-up

- Updated suite: 81 checks passed in Unity. New checks cover transition after
  melody preview, completion only after the melody recorder starts, early
  recording, save round-trip, overlays, input shielding, and target geometry at
  four screen sizes. Existing drum and melody discovery checks still pass.
- After the first melody note, the new card says “点击「录制旋律」开始录制” and
  points down to the real melody-record button's shared rectangle. Continuing
  to preview keys does not dismiss it. Starting melody recording completes and
  saves this step; stopping or returning to Beat does not replay it.
- Isolated visual QA rendered the actual guide and input handler with a stub
  record button on that shared rectangle. Pressing 1 advanced from discovery to
  the arrow (notes: 1, record clicks: 0); clicking the card kept clicks at 0;
  clicking the target incremented to 1 and removed the card and arrow.
- Chinese/English text, wrapping, target clearance, and arrow alignment verified.
  Screenshots: melody-recording-step-chinese.jpeg and
  melody-recording-step-english.jpeg.
- No live audio, microphone, or real-player career/pattern changes were made by
  the preview. Its temporary script and window were removed after verification.

## Delayed melody stop follow-up

- Updated suite: 100 checks passed in Unity. Added timing/note thresholds,
  overlay and page suppression, take restart, pointer shielding, number-key
  passthrough, empty/early takes, save round-trip, and melody conversion checks.
- The stop hint appears after four recorded melody notes and three seconds from
  the first note in the current take. It points to the same melody-record control,
  now labeled “停止录制”, and reads “录制完成后点击停止录制，旋律会转化到面板”.
  It does not auto-stop or block the number keys or stop button.
- Stopping a nonempty take completes the guide after conversion. Empty takes do
  not complete it; the next take gets a fresh delay. Completion survives saves.
- Isolated preview used actual guide/input/conversion methods, a synthetic
  recorder and the editor clock. Starting REC showed no stop card; three notes
  still showed none; the fourth note after the delay revealed the stop arrow.
  Clicking STOP removed the hint and converted four notes to panel data.
  Regression checks verify every drum cell is preserved by melody conversion.
- Chinese and English copy/arrow layout verified. Screenshots:
  melody-stop-step-chinese.jpeg and melody-stop-step-english.jpeg.
- No live audio, microphone, real-player patterns, or career saves were used.
  The temporary preview script/window was removed afterward.

## KIT / MELODY sound-switch follow-up

- Updated suite: 115 checks passed in Unity. New checks cover ordering after
  melody conversion, save round-trip, modal suppression, both knob hit areas,
  input shielding, music/unlock preservation, and four window sizes.
- After melody conversion, one card says “点击可以切换鼓点和 MELODY 音色”.
  Two arrows point at the exact KIT and MELODY knob rectangles. Clicking either
  knob dismisses the guide and saves completion; the guide itself never changes
  unlocked sounds, the drum pattern, or melody notes.
- Actual guide rendering and shared knob input were inspected in an isolated
  preview. KIT click count advanced from 0 to 1 and the card disappeared.
  Chinese and English layout verified. Screenshots:
  sound-switch-step-chinese.jpeg and sound-switch-step-english.jpeg.
- No audio, real-player patterns, unlocks, or career saves were used. The
  temporary preview script/window was removed afterward.

## Recording control localization

- The physical recording-deck labels now use the current UI language. Chinese
  labels are 返回、播放伴奏、录音、重录、静音模式、保存录音, with dynamic
  取消 and 停止 states. English text remains BACK, PLAY BEAT, RECORD, RETAKE,
  QUIET MODE, SAVE TAKE, CANCEL, and STOP.
- The actual `DrawRecordPlateButton` renderer was visually checked over the V3
  recording hardware texture. Chinese idle, countdown, and recording states fit
  their button faces; English idle labels remain unchanged.
- Screenshot: ../recording-controls-chinese.jpeg. No microphone, actual take,
  save, or career mutation was performed. Temporary preview removed afterward.
