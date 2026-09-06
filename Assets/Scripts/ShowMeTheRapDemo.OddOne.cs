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

    private bool OddOneOpponentOwnsSharedProfile =>
        oddOneOpponentProfileIndex >= 0 &&
        dissOpponentProfileIndex == oddOneOpponentProfileIndex;

    private OddOneBettingPolicy.RoundConfig OddOneCurrentConfig()
    {
        return OddOneBettingPolicy.GetRound(oddOneCurrentRound);
    }

    private void DrawOddOneApp(Rect phone)
    {
        PrepareOddOneOpponent();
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
            clipping = TextClipping.Clip,
            wordWrap = false,
            normal = { textColor = muted }
        };
        GUI.Label(new Rect(panel.x + 16f, panel.y + 12f, panel.width - 32f, 28f),
            "ODD // ONE", oddTitleStyle);
        GUI.Label(new Rect(panel.x + 17f, panel.y + 39f, panel.width - 34f, 18f),
            SettingsText("LIVE  //  地下 DISS 预测", "LIVE  //  UNDERGROUND DISS"), tiny);
        GUI.Label(new Rect(panel.xMax - 82f, panel.y + 15f, 66f, 24f),
            "$" + cash.ToString("N0"), tiny);

        DrawOddOneProgress(new Rect(panel.x + 16f, panel.y + 67f,
            panel.width - 32f, 30f), muted);

        var versus = new Rect(panel.x + 12f, panel.y + 107f,
            panel.width - 24f, 112f);
        DrawPhoneInsetPanel(versus, accentPurple, false, false);
        DrawOddOneAvatar(new Rect(versus.x + 20f, versus.y + 25f, 64f, 64f), true);
        DrawOddOneAvatar(new Rect(versus.xMax - 84f, versus.y + 25f, 64f, 64f), false);
        var versusStyle = new GUIStyle(subtitleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 17,
            normal = { textColor = warning }
        };
        GUI.Label(new Rect(versus.center.x - 34f, versus.y + 19f, 68f, 30f), "VS", versusStyle);
        var cardLabel = new GUIStyle(tiny) { alignment = TextAnchor.MiddleCenter };
        GUI.Label(new Rect(versus.x + 8f, versus.y + 3f, 88f, 20f),
            SettingsText("玩家", "YOU"), cardLabel);
        GUI.Label(new Rect(versus.xMax - 96f, versus.y + 3f, 88f, 20f),
            OddOneOpponentName(), cardLabel);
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
        DrawOddOnePickButton(new Rect(panel.x + 16f, pickY, pickWidth, 38f),
            SettingsText("玩家赢", "YOU WIN"), OddOneBettingPolicy.Pick.Player);
        DrawOddOnePickButton(new Rect(panel.x + 26f + pickWidth, pickY, pickWidth, 38f),
            SettingsText("对手赢 / 我输", "BET MY LOSS"),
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
        GUI.Label(new Rect(panel.x + 16f, panel.y + 432f, panel.width - 32f, 18f),
            SettingsText("预计返还  $" + possible.ToString("N0"),
                "POSSIBLE PAYOUT  $" + possible.ToString("N0")), smallStyle);
        var valid = OddOneBettingPolicy.TryValidateStake(cash, oddOneStake, out _);
        GUI.enabled = valid;
        if (DrawPhoneActionButton(new Rect(panel.x + 16f, panel.y + 460f,
            panel.width - 32f, 44f), SettingsText("下注并锁定", "PLACE BET"), true))
        {
            PlaceOddOneBet();
        }
        GUI.enabled = true;
    }

    private void DrawOddOneProgress(Rect rect, Color muted)
    {
        var gap = 6f;
        var width = (rect.width - gap * 2f) / 3f;
        for (var index = 0; index < OddOneBettingPolicy.RoundCount; index++)
        {
            var round = index + 1;
            var unlocked = OddOneBettingPolicy.IsRoundUnlocked(round,
                oddOneHighestUnlockedRound);
            var active = round == oddOneCurrentRound;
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
        if (DrawPhoneActionButton(rect, label, selected))
            oddOnePick = pick;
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

    private void DrawOddOneAvatar(Rect rect, bool player)
    {
        DrawPhoneInsetPanel(rect, player ? new Color(.08f, .045f, .12f) :
            new Color(.14f, .025f, .055f), false, false);
        if (player)
            DrawDissAvatar(new Rect(rect.x + 8f, rect.y + 8f, rect.width - 16f, rect.height - 16f), true);
        else
            DrawDissAvatar(new Rect(rect.x + 8f, rect.y + 8f, rect.width - 16f, rect.height - 16f), false);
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
                oddOneOpponentProfileIndex = -1;
                dissOpponentProfilePrepared = false;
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

    private void PrepareOddOneOpponent()
    {
        if (oddOneOpponentProfileIndex < 0 ||
            oddOneOpponentProfileIndex >= DissOpponentNames.Length)
        {
            dissOpponentProfilePrepared = false;
            SelectDissOpponentProfile();
            oddOneOpponentProfileIndex = dissOpponentProfileIndex;
        }
        else
        {
            dissOpponentProfileIndex = oddOneOpponentProfileIndex;
            dissLastOpponentProfileIndex = oddOneOpponentProfileIndex;
            dissOpponentProfilePrepared = true;
            RefreshDissWeaknessDisplayData();
        }
        EnsureDissFighterVisualResources();
    }

    private void PlaceOddOneBet()
    {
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
        if (!oddOneBetLocked || oddOneBattleActive) return;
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
        status = battleWon
            ? SettingsText("ODD ONE · 本场赢了，下一轮已解锁",
                "ODD ONE · BATTLE WON, NEXT ROUND UNLOCKED")
            : SettingsText("ODD ONE · 本场输了，当前轮仍锁定",
                "ODD ONE · BATTLE LOST, CURRENT ROUND REMAINS LOCKED");
        SaveCareerProgress();
    }

    private int ApplyOddOneOpponentDamage(int damage)
    {
        if (!oddOneBattleActive) return damage;
        var multiplier = OddOneCurrentConfig().opponentDamageMultiplier;
        return Mathf.Max(1, Mathf.CeilToInt(damage * (float)multiplier));
    }
}
