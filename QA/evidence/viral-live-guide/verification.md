# 直播开播前引导验证

验证环境：Unity 6000.5.7f1，2026-08-28。

- Unity 脚本编译通过，无新增编译错误。
- `Tools/Show Me The Rap/Tests/Viral Live Guide and Audio`：15 项检查通过。
- 覆盖三步点击顺序、每一步长时间停留不推进时间或判定、按住/拖动不跳步、右键/键盘不推进、完整拦截最后一次点击、音频延后启动、退出保留原音频状态、重新进入重置、未选歌曲不能开播。
- Unity Game 视图实测：箭头依次指向弹幕、三张反应卡、节奏判定线；文案完整，无遮挡目标区域。
- 引导期间始终显示 01:00；最后一次点击后显示 LIVE，随后倒计时推进到 00:50，未完成挑战结算，按 Esc 退出测试直播。
- `git diff --check` 通过。

截图：`01-chat.jpeg`、`02-cards.jpeg`、`03-timing.jpeg`、`04-started.jpeg`、`05-clock-running.jpeg`。
