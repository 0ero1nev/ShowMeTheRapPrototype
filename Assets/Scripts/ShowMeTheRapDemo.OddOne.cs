using System;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private int oddOneCurrentRound = 1;
    private int oddOneHighestUnlockedRound = 1;
    private int oddOneStake;
    private OddOneBettingPolicy.Pick oddOnePick = OddOneBettingPolicy.Pick.Player;
    private bool oddOneBetLocked;
    private bool oddOneBattleActive;
    private bool oddOneSettlementShown;
    private bool oddOneLastBattleWon;
    private int oddOneLastPayout;
    private int oddOneLastResultRound;
    private int oddOneOpponentProfileIndex = -1;
    private bool oddOneLaunchRequested;
    private bool oddOneDossierPending;

    private bool OddOneDissUnlocked =>
        completedTasks != null && completedTasks.Length > 2 &&
        completedTasks[2];

    private bool OddOneSeriesComplete => OddOneBettingPolicy.SeriesComplete(
        oddOneSettlementShown, oddOneLastBattleWon, oddOneLastResultRound);

    private void ShowOddOneSeriesCompleteStatus()
    {
        status = SettingsText(
            "ODD ONE 三轮已经完成 · 地下赛程已结束",
            "ODD ONE COMPLETE · THE THREE-ROUND EVENT HAS ENDED");
    }

    private void TryOpenOddOneApp()
    {
        var replayingCompletedSeries = OddOneSeriesComplete;
        if (replayingCompletedSeries)
            ResetOddOneForReplay();
        phoneAppPage = 8;
        phoneScroll = Vector2.zero;
        status = replayingCompletedSeries
            ? SettingsText("ODD ONE 重赛已开启 · 可以重新下注",
                "ODD ONE REPLAY OPENED · BETTING IS AVAILABLE")
            : SettingsText("ODD ONE 已打开", "ODD ONE OPENED");
        if (replayingCompletedSeries)
            SaveCareerProgress();
    }

    private void ResetOddOneForReplay()
    {
        var replayStake = Mathf.Min(Mathf.Max(0, oddOneStake),
            Mathf.Max(0, cash));
        if (replayStake == 0 && cash > 0)
            replayStake = Mathf.Min(10, cash);
        oddOneCurrentRound = 1;
        oddOneHighestUnlockedRound = 1;
        oddOneStake = replayStake;
        oddOnePick = OddOneBettingPolicy.Pick.Player;
        oddOneBetLocked = false;
        oddOneBattleActive = false;
        oddOneSettlementShown = false;
        oddOneLastBattleWon = false;
        oddOneLastPayout = 0;
        oddOneLastResultRound = 0;
        oddOneOpponentProfileIndex = -1;
        oddOneLaunchRequested = false;
        oddOneDossierPending = false;
        dissOpponentProfilePrepared = false;
    }

    private OddOneBettingPolicy.RoundConfig OddOneCurrentConfig()
    {
        return OddOneBettingPolicy.GetRound(oddOneCurrentRound);
    }

    private void DrawOddOneApp(Rect phone)
    {
        var dissUnlocked = OddOneDissUnlocked;
        if (dissUnlocked)
        {
            if (PrepareOddOneOpponent())
                SaveCareerProgress();
        }
        else
            EnsureDissFighterVisualResources();
        var panel = new Rect(phone.x + 28f, phone.y + 82f,
            phone.width - 56f, phone.height - 178f);
        var config = OddOneCurrentConfig();
        var accentPurple = new Color(.10f, .045f, .16f);
        var muted = new Color(.52f, .40f, .67f);

        GUI.color = new Color(.025f, .012f, .038f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 3f), whiteTexture);
        GUI.color = Color.white;

        var oddTitleStyle = new GUIStyle(this.titleStyle)
        {
            fontSize = 20,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = acid }
        };
        var tiny = new GUIStyle(smallStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0),
            normal = { textColor = muted }
        };
        GUI.Label(new Rect(panel.x + 16f, panel.y + 12f, panel.width - 32f, 28f),
            "ODD // ONE", oddTitleStyle);
        GUI.Label(new Rect(panel.x + 17f, panel.y + 39f, panel.width - 34f, 18f),
            SettingsText("LIVE  //  地下 DISS 预测", "LIVE  //  UNDERGROUND DISS"), tiny);
        GUI.Label(new Rect(panel.xMax - 82f, panel.y + 15f, 66f, 24f),
            "$" + cash.ToString("N0"), tiny);

        DrawOddOneProgress(new Rect(panel.x + 16f, panel.y + 67f,
            panel.width - 32f, 30f), muted, dissUnlocked);

        var versus = new Rect(panel.x + 12f, panel.y + 107f,
            panel.width - 24f, 112f);
        DrawPhoneInsetPanel(versus, accentPurple, false, false);
        DrawOddOneAvatar(new Rect(versus.x + 20f, versus.y + 25f, 64f, 64f),
            true, !dissUnlocked);
        DrawOddOneAvatar(new Rect(versus.xMax - 84f, versus.y + 25f, 64f, 64f),
            false, !dissUnlocked);
        var cardLabel = new GUIStyle(tiny) { alignment = TextAnchor.MiddleCenter };
        GUI.Label(new Rect(versus.x + 8f, versus.y + 3f, 88f, 20f),
            SettingsText("玩家", "YOU"), cardLabel);
        GUI.Label(new Rect(versus.xMax - 96f, versus.y + 3f, 88f, 20f),
            dissUnlocked ? OddOneOpponentName() : SettingsText("对手", "OPPONENT"),
            cardLabel);

        if (!dissUnlocked)
        {
            var lockedStyle = new GUIStyle(subtitleStyle)
            {
                fontSize = UsesEnglishContent() ? 11 : 13,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0),
                normal = { textColor = new Color(.58f, .56f, .64f) }
            };
            GUI.Label(new Rect(versus.center.x - 72f, versus.y + 36f,
                    144f, 40f),
                SettingsText("DISS 战未开启", "DISS BATTLE LOCKED"),
                lockedStyle);
            return;
        }

        var versusStyle = new GUIStyle(subtitleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 17,
            normal = { textColor = warning }
        };
        GUI.Label(new Rect(versus.center.x - 34f, versus.y + 19f, 68f, 30f), "VS", versusStyle);
        var oddsStyle = new GUIStyle(oddTitleStyle)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleCenter
        };
        var opponentOddsStyle = new GUIStyle(oddsStyle)
            { normal = { textColor = warning } };
        GUI.Label(new Rect(versus.x + 8f, versus.y + 89f, 88f, 20f),
            config.playerOdds.ToString("0.00") + "x", oddsStyle);
        GUI.Label(new Rect(versus.xMax - 96f, versus.y + 89f, 88f, 20f),
            config.opponentOdds.ToString("0.00") + "x", opponentOddsStyle);
        GUI.Label(new Rect(versus.center.x - 54f, versus.y + 51f, 108f, 20f),
            $"R{oddOneCurrentRound} // {config.displayRatio}", cardLabel);
        GUI.Label(new Rect(versus.center.x - 54f, versus.y + 73f, 108f, 30f),
            SettingsText("伤害 ×" + config.opponentDamageMultiplier.ToString("0.00"),
                "DAMAGE ×" + config.opponentDamageMultiplier.ToString("0.00")), cardLabel);

        GUI.Label(new Rect(panel.x + 16f, panel.y + 228f, panel.width - 32f, 18f),
            SettingsText("社区预测", "COMMUNITY PREDICTION"), tiny);
        var playerPrediction = OddOneBettingPolicy.PlayerPredictionPercent(
            oddOneCurrentRound);
        DrawOddOneSupportBar(new Rect(panel.x + 16f, panel.y + 248f,
            panel.width - 32f, 12f), playerPrediction);
        GUI.Label(new Rect(panel.x + 16f, panel.y + 263f, 70f, 18f),
            playerPrediction.ToString("00") + "%", tiny);
        GUI.Label(new Rect(panel.xMax - 84f, panel.y + 263f, 68f, 18f),
            (100 - playerPrediction).ToString("00") + "%", tiny);

        if (oddOneSettlementShown)
        {
            DrawOddOneSettlement(panel, config);
            return;
        }

        if (oddOneBetLocked)
        {
            var locked = SettingsText(
                "下注已锁定 · 点击开始进入完整 Diss 战",
                "BET LOCKED · START THE FULL DISS BATTLE");
            GUI.Label(new Rect(panel.x + 16f, panel.y + 290f,
                panel.width - 32f, 42f), locked, smallStyle);
            if (DrawPhoneActionButton(new Rect(panel.x + 16f, panel.y + 340f,
                panel.width - 32f, 44f), oddOneBattleActive
                    ? SettingsText("战斗进行中", "BATTLE ACTIVE")
                    : SettingsText("开始战斗 →", "START BATTLE →"), true))
            {
                if (!oddOneBattleActive) StartOddOneBattle();
            }
            return;
        }

        GUI.Label(new Rect(panel.x + 16f, panel.y + 290f, panel.width - 32f, 18f),
            SettingsText("你的选择", "YOUR PICK"), tiny);
        var pickY = panel.y + 314f;
        var pickWidth = (panel.width - 42f) / 2f;
        var displayedPlayerId = DisplayPlayerId();
        var displayedOpponentId = OddOneOpponentName();
        DrawOddOnePickButton(new Rect(panel.x + 16f, pickY, pickWidth, 38f),
            SettingsText($"{displayedPlayerId} 赢", $"{displayedPlayerId} WINS"),
            OddOneBettingPolicy.Pick.Player);
        DrawOddOnePickButton(new Rect(panel.x + 26f + pickWidth, pickY, pickWidth, 38f),
            SettingsText($"{displayedOpponentId} 赢",
                $"{displayedOpponentId} WINS"),
            OddOneBettingPolicy.Pick.Opponent);

        GUI.Label(new Rect(panel.x + 16f, panel.y + 363f, 108f, 18f),
            SettingsText("下注金额", "BET AMOUNT"), tiny);
        var amountRect = new Rect(panel.x + 16f, panel.y + 386f, 120f, 38f);
        DrawPhoneInsetPanel(amountRect, new Color(.045f, .025f, .070f), false, false);
        GUI.Label(new Rect(amountRect.x + 10f, amountRect.y + 7f,
            amountRect.width - 20f, 24f), "$ " + oddOneStake.ToString("N0"), subtitleStyle);
        if (DrawPhoneActionButton(new Rect(panel.x + 144f, panel.y + 386f, 44f, 38f), "−"))
            oddOneStake = Mathf.Max(0, oddOneStake - 10);
        if (DrawPhoneActionButton(new Rect(panel.x + 194f, panel.y + 386f, 44f, 38f), "+"))
            oddOneStake = Mathf.Min(Mathf.Max(0, cash), oddOneStake + 10);
        if (DrawPhoneActionButton(new Rect(panel.x + 244f, panel.y + 386f, 70f, 38f), "ALL"))
            oddOneStake = Mathf.Max(0, cash);

        var odds = oddOnePick == OddOneBettingPolicy.Pick.Player
            ? config.playerOdds : config.opponentOdds;
        var possible = oddOneStake > 0 ? OddOneBettingPolicy.Payout(oddOneStake, odds) : 0;
        var payoutStyle = new GUIStyle(smallStyle)
        {
            fontSize = 12,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0)
        };
        payoutStyle.normal.textColor = beatLavender;
        GUI.Label(new Rect(panel.x + 16f, panel.y + 430f,
                panel.width - 32f, 28f),
            SettingsText("预计返还  $" + possible.ToString("N0"),
                "POSSIBLE PAYOUT  $" + possible.ToString("N0")), payoutStyle);
        var valid = OddOneBettingPolicy.TryValidateStake(cash, oddOneStake, out _);
        GUI.enabled = valid;
        if (DrawPhoneActionButton(new Rect(panel.x + 16f, panel.y + 466f,
            panel.width - 32f, 44f), SettingsText("下注并锁定", "PLACE BET"), true))
        {
            PlaceOddOneBet();
        }
        GUI.enabled = true;
    }

    private void DrawOddOneProgress(Rect rect, Color muted, bool appUnlocked)
    {
        var gap = 6f;
        var width = (rect.width - gap * 2f) / 3f;
        for (var index = 0; index < OddOneBettingPolicy.RoundCount; index++)
        {
            var round = index + 1;
            var unlocked = appUnlocked && OddOneBettingPolicy.IsRoundUnlocked(
                round, oddOneHighestUnlockedRound);
            var active = appUnlocked && round == oddOneCurrentRound;
            var slot = new Rect(rect.x + index * (width + gap), rect.y, width, rect.height);
            DrawPhoneInsetPanel(slot, active ? new Color(.11f, .07f, .15f) :
                new Color(.045f, .030f, .060f), active, false);
            GUI.color = unlocked ? (active ? acid : beatLavender) : muted;
            GUI.Label(slot, "R" + round, new GUIStyle(phoneNavStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = GUI.color }
            });
            GUI.color = Color.white;
        }
    }

    private void DrawOddOnePickButton(Rect rect, string label,
        OddOneBettingPolicy.Pick pick)
    {
        var selected = oddOnePick == pick;
        var hovered = rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown &&
                      Event.current.button == 0;
        var drawn = DrawPhoneInsetPanel(rect,
            selected ? new Color(.13f, .075f, .18f) :
                new Color(.075f, .050f, .105f), hovered, pressed);
        GUI.color = selected ? acid : beatLavender;
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 3f,
            drawn.width - 6f, 2f), whiteTexture);
        var labelStyle = new GUIStyle(phoneButtonLabelStyle)
        {
            fontSize = 13,
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(3, 3, 0, 0)
        };
        var content = new GUIContent(label);
        while (labelStyle.fontSize > 9 &&
               labelStyle.CalcSize(content).x > drawn.width - 12f)
            labelStyle.fontSize--;
        labelStyle.normal.textColor = Color.white;
        GUI.color = Color.white;
        GUI.Label(new Rect(drawn.x + 6f, drawn.y + 4f,
            drawn.width - 12f, drawn.height - 8f), label, labelStyle);
        if (hovered) UseHandCursor(rect);
        if (UiButton(rect, GUIContent.none, GUIStyle.none))
            oddOnePick = pick;
        GUI.color = Color.white;
    }

    private void DrawOddOneSupportBar(Rect rect, int playerPercent)
    {
        var playerShare = Mathf.Clamp01(playerPercent / 100f);
        GUI.color = new Color(.035f, .025f, .050f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = acid;
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * playerShare,
            rect.height), whiteTexture);
        GUI.color = warning;
        GUI.DrawTexture(new Rect(rect.x + rect.width * playerShare, rect.y,
            rect.width * (1f - playerShare), rect.height), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawOddOneAvatar(Rect rect, bool player, bool locked = false)
    {
        DrawPhoneInsetPanel(rect, locked ? new Color(.055f, .052f, .064f) :
            player ? new Color(.08f, .045f, .12f) :
                new Color(.14f, .025f, .055f), false, false);
        if (player)
            DrawDissAvatar(new Rect(rect.x + 8f, rect.y + 8f, rect.width - 16f, rect.height - 16f), true);
        else
            DrawDissAvatar(new Rect(rect.x + 8f, rect.y + 8f, rect.width - 16f, rect.height - 16f), false);
        if (locked)
        {
            GUI.color = new Color(.18f, .18f, .20f, .72f);
            GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 5f,
                rect.width - 10f, rect.height - 10f), whiteTexture);
            GUI.color = Color.white;
        }
    }

    private void DrawOddOneSettlement(Rect panel,
        OddOneBettingPolicy.RoundConfig config)
    {
        var won = oddOneLastBattleWon;
        var accent = won ? acid : warning;
        GUI.color = new Color(accent.r, accent.g, accent.b, .15f);
        GUI.DrawTexture(new Rect(panel.x + 16f, panel.y + 295f,
            panel.width - 32f, 128f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 28f, panel.y + 308f, panel.width - 56f, 28f),
            won ? SettingsText("战斗胜利", "BATTLE WON") :
                SettingsText("战斗失利", "BATTLE LOST"),
            new GUIStyle(subtitleStyle) { normal = { textColor = accent } });
        var result = oddOneLastPayout > 0
            ? SettingsText("赔付已到账  $" + oddOneLastPayout.ToString("N0"),
                "PAYOUT RECEIVED  $" + oddOneLastPayout.ToString("N0"))
            : SettingsText("本次下注未命中", "BET DID NOT HIT");
        GUI.Label(new Rect(panel.x + 28f, panel.y + 344f, panel.width - 56f, 24f), result, smallStyle);
        var progression = won && oddOneLastResultRound < OddOneBettingPolicy.RoundCount
            ? SettingsText("下一轮已解锁", "NEXT ROUND UNLOCKED")
            : won ? SettingsText("三轮完成 · ODD ONE CLEARED", "THREE ROUNDS COMPLETE")
            : SettingsText("必须赢下本场才能进入下一轮", "WIN THIS BATTLE TO UNLOCK THE NEXT ROUND");
        var progressionStyle = new GUIStyle(smallStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.UpperLeft,
            wordWrap = true,
            clipping = TextClipping.Clip
        };
        GUI.Label(new Rect(panel.x + 28f, panel.y + 372f,
            panel.width - 56f, 38f), progression, progressionStyle);
        if (won && oddOneLastResultRound < OddOneBettingPolicy.RoundCount)
        {
            if (DrawPhoneActionButton(new Rect(panel.x + 16f, panel.y + 440f,
                panel.width - 32f, 44f), SettingsText("进入下一轮 →", "NEXT ROUND →"), true))
            {
                oddOneCurrentRound = oddOneLastResultRound + 1;
                oddOneSettlementShown = false;
                oddOneStake = 0;
                QueueNextOddOneOpponent();
                SaveCareerProgress();
            }
        }
        else if (!won)
        {
            if (DrawPhoneActionButton(new Rect(panel.x + 16f, panel.y + 440f,
                panel.width - 32f, 44f), SettingsText("重试本轮 →", "RETRY THIS ROUND →"), true))
            {
                oddOneSettlementShown = false;
                oddOneStake = 0;
                SaveCareerProgress();
            }
        }
    }

    private string OddOneOpponentName()
    {
        return string.IsNullOrWhiteSpace(DissOpponent) ? "RICO" : DissOpponent;
    }

    private bool PrepareOddOneOpponent()
    {
        var assignedOpponent = false;
        if (oddOneOpponentProfileIndex < 0 ||
            oddOneOpponentProfileIndex >= DissOpponentNames.Length)
        {
            // Whichever surface performs matchmaking first owns the shared
            // opponent. Opening ODD ONE after the Diss entrance must adopt the
            // dossier already shown instead of silently drawing a new rival.
            if (!dissOpponentProfilePrepared ||
                dissOpponentProfileIndex < 0 ||
                dissOpponentProfileIndex >= DissOpponentNames.Length)
                SelectDissOpponentProfile();
            oddOneOpponentProfileIndex = dissOpponentProfileIndex;
            assignedOpponent = true;
        }

        // ODD ONE and the regular Diss entrance are two views of the same
        // upcoming match. Keep name, portrait and weakness dossier on one
        // profile until progression explicitly advances to the next round.
        dissOpponentProfileIndex = oddOneOpponentProfileIndex;
        dissLastOpponentProfileIndex = oddOneOpponentProfileIndex;
        dissOpponentProfilePrepared = true;
        RefreshDissWeaknessDisplayData();
        EnsureDissFighterVisualResources();
        return assignedOpponent;
    }

    private void QueueNextOddOneOpponent()
    {
        var profileCount = DissOpponentNames.Length;
        if (profileCount <= 0)
        {
            oddOneOpponentProfileIndex = -1;
            dissOpponentProfilePrepared = false;
            return;
        }

        var previous = oddOneOpponentProfileIndex >= 0 &&
                       oddOneOpponentProfileIndex < profileCount
            ? oddOneOpponentProfileIndex
            : dissOpponentProfileIndex >= 0 &&
              dissOpponentProfileIndex < profileCount
                ? dissOpponentProfileIndex
                : dissLastOpponentProfileIndex;
        oddOneOpponentProfileIndex = profileCount > 1 && previous >= 0
            ? (previous + UnityEngine.Random.Range(1, profileCount)) %
              profileCount
            : UnityEngine.Random.Range(0, profileCount);
        // Keep the defeated fighter on the arena result screen. The queued
        // profile becomes visible when Contacts or ODD ONE next prepares the
        // shared dossier, and is already persisted if the game closes first.
        dissOpponentProfilePrepared = false;
    }

    private void PlaceOddOneBet()
    {
        if (OddOneSeriesComplete)
        {
            ShowOddOneSeriesCompleteStatus();
            return;
        }
        if (!OddOneDissUnlocked)
        {
            status = SettingsText("DISS 战尚未开启。", "DISS BATTLE IS LOCKED.");
            return;
        }
        if (oddOneBetLocked || oddOneSettlementShown) return;
        if (!OddOneBettingPolicy.TryValidateStake(cash, oddOneStake, out _))
        {
            status = SettingsText("下注金额无效。", "INVALID BET AMOUNT.");
            return;
        }
        cash -= oddOneStake;
        oddOneBetLocked = true;
        oddOneBattleActive = false;
        oddOneSettlementShown = false;
        status = SettingsText("下注已锁定 · 请选择开始战斗",
            "BET LOCKED · START THE BATTLE");
        SaveCareerProgress();
    }

    private void StartOddOneBattle()
    {
        if (OddOneSeriesComplete)
        {
            ShowOddOneSeriesCompleteStatus();
            return;
        }
        if (!OddOneDissUnlocked)
        {
            status = SettingsText("DISS 战尚未开启。", "DISS BATTLE IS LOCKED.");
            return;
        }
        if (!oddOneBetLocked || oddOneBattleActive) return;
        if (PrepareOddOneOpponent())
            SaveCareerProgress();
        oddOneDossierPending = true;
        phoneOpen = true;
        phoneAppPage = 4;
        selectedPublisher = DissContactIndex;
        phoneScroll = Vector2.zero;
        status = SettingsText(
            $"已匹配 {OddOneOpponentName()} · 查看弱点后开始战斗",
            $"MATCHED WITH {OddOneOpponentName()} · REVIEW WEAKNESSES BEFORE STARTING");
    }

    private void LaunchOddOneBattle()
    {
        if (OddOneSeriesComplete)
        {
            ShowOddOneSeriesCompleteStatus();
            return;
        }
        if (!OddOneDissUnlocked || !oddOneBetLocked || oddOneBattleActive)
            return;
        oddOneDossierPending = false;
        oddOneLaunchRequested = true;
        try
        {
            StartDissBattle();
        }
        finally
        {
            oddOneLaunchRequested = false;
        }
    }

    private void ResolveOddOneBattleSettlement(bool battleWon)
    {
        if (oddOneSettlementShown) return;
        var result = OddOneBettingPolicy.Settle(oddOneCurrentRound,
            oddOnePick, battleWon, oddOneStake);
        oddOneLastBattleWon = battleWon;
        oddOneLastPayout = result.payout;
        oddOneLastResultRound = oddOneCurrentRound;
        oddOneSettlementShown = true;
        oddOneBetLocked = false;
        cash = OddOneBettingPolicy.AddPayout(cash, result.payout);
        if (result.advances)
            oddOneHighestUnlockedRound = Mathf.Max(oddOneHighestUnlockedRound,
                oddOneCurrentRound + 1);
        status = result.completes
            ? SettingsText("ODD ONE · 三轮完成，地下赛程结束",
                "ODD ONE · THREE ROUNDS COMPLETE, EVENT ENDED")
            : battleWon
            ? SettingsText("ODD ONE · 本场赢了，下一轮已解锁",
                "ODD ONE · BATTLE WON, NEXT ROUND UNLOCKED")
            : SettingsText("ODD ONE · 本场输了，当前轮仍锁定",
                "ODD ONE · BATTLE LOST, CURRENT ROUND REMAINS LOCKED");
        SaveCareerProgress();
    }

    private void AdvanceOddOneAfterDirectDissVictory(bool saveProgress = true)
    {
        if (!OddOneDissUnlocked || oddOneBattleActive || OddOneSeriesComplete)
            return;
        // A settled ODD ONE win has already unlocked this round. Re-entering
        // the same opponent through Contacts must not count that win twice.
        if (oddOneSettlementShown && oddOneLastBattleWon &&
            oddOneLastResultRound >= oddOneCurrentRound)
            return;

        var completedRound = oddOneCurrentRound;
        oddOneLastBattleWon = true;
        oddOneLastPayout = 0;
        oddOneLastResultRound = completedRound;
        oddOneBetLocked = false;
        oddOneStake = 0;
        oddOneDossierPending = false;

        if (completedRound < OddOneBettingPolicy.RoundCount)
        {
            oddOneHighestUnlockedRound = Mathf.Max(
                oddOneHighestUnlockedRound, completedRound + 1);
            oddOneCurrentRound = completedRound + 1;
            oddOneSettlementShown = false;
            QueueNextOddOneOpponent();
        }
        else
        {
            oddOneSettlementShown = true;
        }
        if (saveProgress)
            SaveCareerProgress();
    }

    private void RepairOddOneProgressFromLegacyDirectDiss(int savedVersion)
    {
        if (savedVersion >= 53 || !dissStoryComplete || oddOneBetLocked ||
            oddOneSettlementShown || oddOneCurrentRound != 1 ||
            oddOneHighestUnlockedRound != 1)
            return;

        // Before v53, a win entered through Contacts completed the story but
        // never advanced the shared ODD ONE series. Treat that persisted story
        // victory as round one so existing players do not have to repeat it.
        AdvanceOddOneAfterDirectDissVictory(false);
    }

    private int ApplyOddOneOpponentDamage(int damage)
    {
        if (!oddOneBattleActive) return damage;
        return OddOneBettingPolicy.OpponentDamage(oddOneCurrentRound, damage);
    }
}
