using LudeonTK;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.HighTitles
{
    public static class DebugActions_HighTitle
    {
        [DebugAction("Electromagnetic", "Grant wargod title",
        actionType = DebugActionType.ToolMapForPawns,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void GrantWargod(Pawn p)
        {
            if (p == null)
            {
                return;
            }
            if (HighTitleUtility.IsWargod(p))
            {
                Messages.Message(p.LabelShort + " 已经是武神。", MessageTypeDefOf.RejectInput, false);
                return;
            }
            HighTitle title = HighTitleSystem.Instance != null
                ? HighTitleSystem.Instance.TryGrantWargod(p)
                : null;
            if (title == null)
            {
                Messages.Message("授予失败：" + p.LabelShort, MessageTypeDefOf.RejectInput, false);
                return;
            }
            Messages.Message(p.LabelShort + " 获得武神称号：" + title.titleName,
                MessageTypeDefOf.PositiveEvent, false);
        }

        [DebugAction("Electromagnetic", "Add 1000 kills",
            actionType = DebugActionType.ToolMapForPawns,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Add1000Kills(Pawn p)
        {
            AddKills(p, 1000f);
        }

        [DebugAction("Electromagnetic", "Add 10000 kills",
            actionType = DebugActionType.ToolMapForPawns,
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Add10000Kills(Pawn p)
        {
            AddKills(p, 10000f);
        }

        private static void AddKills(Pawn p, float amount)
        {
            if (p == null || p.records == null)
            {
                return;
            }
            p.records.AddTo(RecordDefOf.Kills, amount);
            Messages.Message(p.LabelShort + " 杀戮数 +" + amount.ToString("0")
                + "，当前 " + p.records.GetAsInt(RecordDefOf.Kills),
                MessageTypeDefOf.PositiveEvent, false);
        }
    }
}
