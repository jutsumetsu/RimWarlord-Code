using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.HighTitles
{
    public enum HighTitleCategory { Wargod = 0, HeavenlyKing = 1 }

    public class HighTitle : IExposable
    {
        public HighTitleCategory category;
        public bool isTribeLeader;
        public int heavenlyKingGrade;
        public Pawn holder;
        public Pawn heir;
        public Faction faction;
        public string titleName;
        public int receivedTick = -1;
        public bool inherited;
        public bool IsWargod
        {
            get { return category == HighTitleCategory.Wargod; }
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref category, "category", HighTitleCategory.Wargod);
            Scribe_Values.Look(ref isTribeLeader, "isTribeLeader", false);
            Scribe_Values.Look(ref heavenlyKingGrade, "heavenlyKingGrade", 0);
            Scribe_References.Look(ref holder, "holder");
            Scribe_References.Look(ref heir, "heir");
            Scribe_References.Look(ref faction, "faction");
            Scribe_Values.Look(ref titleName, "titleName", null);
            Scribe_Values.Look(ref receivedTick, "receivedTick", -1);
            Scribe_Values.Look(ref inherited, "inherited", false);
        }
    }
}
