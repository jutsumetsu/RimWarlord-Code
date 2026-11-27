using Electromagnetic.HighTitles;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Verse;

namespace Electromagnetic.UI
{
    public class Dialog_SelectHeir : Window
    {
        private readonly HighTitle title;
        private readonly List<Pawn> candidates;
        private Vector2 scrollPosition;

        public override Vector2 InitialSize
        {
            get { return new Vector2(420f, 520f); }
        }

        public Dialog_SelectHeir(HighTitle title)
        {
            this.title = title;
            this.doCloseX = true;
            this.absorbInputAroundWindow = true;
            this.closeOnCancel = true;
            this.forcePause = true;
            this.candidates = BuildCandidates();
        }

        private static List<Pawn> BuildCandidates()
        {
            HashSet<Pawn> set = new HashSet<Pawn>();
            for (int i = 0; i < Find.Maps.Count; i++)
            {
                set.UnionWith(Find.Maps[i].mapPawns.AllPawns);
            }
            set.UnionWith(Find.WorldPawns.AllPawnsAlive);
            return set.Where(p => p != null && !p.Dead && p.RaceProps != null && p.RaceProps.Humanlike)
                .OrderBy(p => p.LabelShort)
                .ToList();
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, inRect.width, 32f), "RWrd_HighTitle_SelectHeir".Translate());
            Text.Font = GameFont.Small;

            Rect outRect = new Rect(0f, 40f, inRect.width, inRect.height - 40f);
            Rect viewRect = new Rect(0f, 0f, outRect.width - 20f, candidates.Count * 30f);
            Widgets.BeginScrollView(outRect, ref this.scrollPosition, viewRect);
            for (int i = 0; i < candidates.Count; i++)
            {
                Pawn pawn = candidates[i];
                Rect row = new Rect(0f, i * 30f, viewRect.width, 28f);
                string factionName = pawn.Faction == null
                    ? "RWrd_NoFaction".Translate().ToString()
                    : pawn.Faction.Name;
                string label = pawn.LabelShort + " (" + factionName + ")";
                if (Widgets.ButtonText(row, label))
                {
                    HighTitleSystem.Instance.SetHeir(title, pawn);
                    Close();
                    break;
                }
            }
            Widgets.EndScrollView();
        }
    }
}
