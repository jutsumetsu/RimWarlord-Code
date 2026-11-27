using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Electromagnetic.Compatibility;
using Verse;
using Electromagnetic.HarmonyPatchs;

namespace Electromagnetic.HighTitles
{
    public class HighTitleSystem : GameComponent
    {
        public List<HighTitle> titles = new List<HighTitle>();
        private Dictionary<Pawn, HighTitle> wargodByPawn = new Dictionary<Pawn, HighTitle>();
        private Dictionary<Faction, HighTitle> tribeLeaderByFaction = new Dictionary<Faction, HighTitle>();

        public static HighTitleSystem Instance { get; private set; }

        public HighTitleSystem(Game game) : base()
        {
            Instance = this;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref titles, "rwrdHighTitles", LookMode.Deep);
            if (titles == null)
            {
                titles = new List<HighTitle>();
            }
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                titles.RemoveAll(t => t == null || t.holder == null);
                RebuildCache();
            }
        }

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            Instance = this;
            RebuildCache();
            HighTitleMigration.RunOnce();
            for (int i = 0; i < titles.Count; i++)
            {
                CaptureTitleName(titles[i]);
            }
        }
        private int nextAscensionCheckTick;

        public override void GameComponentTick()
        {
            if (Find.TickManager == null)
            {
                return;
            }
            if (Find.TickManager.TicksGame < nextAscensionCheckTick)
            {
                return;
            }
            nextAscensionCheckTick = Find.TickManager.TicksGame + 2500;
            WargodAscensionUtility.CheckAll();
        }
        /// <summary>
        /// 重建缓存
        /// </summary>
        private void RebuildCache()
        {
            wargodByPawn.Clear();
            tribeLeaderByFaction.Clear();
            for (int i = 0; i < titles.Count; i++)
            {
                HighTitle title = titles[i];
                if (title == null || title.holder == null)
                {
                    continue;
                }
                if (title.category == HighTitleCategory.Wargod)
                {
                    if (!wargodByPawn.ContainsKey(title.holder) || title.isTribeLeader)
                    {
                        wargodByPawn[title.holder] = title;
                    }
                }
                if (title.isTribeLeader && title.faction != null)
                {
                    tribeLeaderByFaction[title.faction] = title;
                }
            }
        }
        /// <summary>
        /// 获取武神头衔
        /// </summary>
        /// <param name="pawn"></param>
        /// <returns></returns>
        public HighTitle GetWargodTitle(Pawn pawn)
        {
            if (pawn == null)
            {
                return null;
            }
            HighTitle title;
            return wargodByPawn.TryGetValue(pawn, out title) ? title : null;
        }
        /// <summary>
        /// 是武神吗
        /// </summary>
        /// <param name="pawn"></param>
        /// <returns></returns>
        public bool IsWargod(Pawn pawn)
        {
            HighTitle title = GetWargodTitle(pawn);
            return title != null && title.IsWargod;
        }
        /// <summary>
        /// 获取部族领袖头衔
        /// </summary>
        /// <param name="faction"></param>
        /// <returns></returns>
        public HighTitle GetTribeLeaderTitle(Faction faction)
        {
            if (faction == null)
            {
                return null;
            }
            HighTitle title;
            return tribeLeaderByFaction.TryGetValue(faction, out title) ? title : null;
        }
        /// <summary>
        /// 尝试授予武神
        /// </summary>
        /// <param name="pawn"></param>
        /// <returns></returns>
        public HighTitle TryGrantWargod(Pawn pawn)
        {
            if (pawn == null)
            {
                return null;
            }
            HighTitle existing = GetWargodTitle(pawn);
            if (existing != null)
            {
                return existing;
            }
            HighTitle title = new HighTitle();
            title.category = HighTitleCategory.Wargod;
            title.isTribeLeader = false;
            title.holder = pawn;
            title.receivedTick = Find.TickManager.TicksGame;
            titles.Add(title);
            wargodByPawn[pawn] = title;
            CaptureTitleName(title);
            GrantWargodThought(pawn);
            MeditationFocusTypeAvailabilityCache.ClearFor(pawn);
            return title;
        }
        /// <summary>
        /// 记录武神名号
        /// </summary>
        /// <param name="title"></param>
        public static void CaptureTitleName(HighTitle title)
        {
            if (title == null || !title.titleName.NullOrEmpty())
            {
                return;
            }
            Pawn pawn = title.holder;
            if (pawn == null)
            {
                return;
            }
            if (title.isTribeLeader && title.faction != null)
            {
                title.titleName = Pawn_Patch.LeaderNickFromFaction(title.faction.Name);
            }
            if (title.titleName.NullOrEmpty() && IsWargodNamerKind(pawn))
            {
                NameTriple name = pawn.Name as NameTriple;
                if (name != null && !name.Nick.NullOrEmpty())
                {
                    if (IsTitleNameInUse(name.Nick))
                    {
                        string first = name.First;
                        string last = name.Last;
                        pawn.Name = new NameTriple(first, GenerateTitleName(), last);
                    }
                    title.titleName = name.Nick;
                }
            }
            if (title.titleName.NullOrEmpty())
            {
                title.titleName = GenerateTitleName();
            }
        }
        /// <summary>
        /// 兵种是否用武神命名器生成（这类小人的 Nick 本身就是 WargodTitle）
        /// </summary>
        private static bool IsWargodNamerKind(Pawn pawn)
        {
            if (pawn == null || pawn.kindDef == null)
            {
                return false;
            }
            RulePackDef namer = pawn.kindDef.GetNameMaker(pawn.gender);
            if (namer == null)
            {
                return false;
            }
            string defName = namer.defName;
            return defName == "NamerPersonWargod"
                || defName == "NamerPersonWargodFemale"
                || defName == "NamerPersonBaakWargod"
                || defName == "NamerPersonBaakWargodFemale";
        }

        /// <summary>
        /// 从 WargodTitle 规则包生成一个新的武神名号
        /// </summary>
        private static string GenerateTitleName()
        {
            RulePackDef pack = DefDatabase<RulePackDef>.GetNamedSilentFail("NamerWargodTitle");
            if (pack == null)
            {
                return null;
            }
            return NameGenerator.GenerateName(pack, delegate (string x) { return !IsTitleNameInUse(x); });
        }

        /// <summary>
        /// 名号是否已被其他头衔占用
        /// </summary>
        private static bool IsTitleNameInUse(string name)
        {
            HighTitleSystem system = HighTitleSystem.Instance;
            if (system == null || system.titles == null)
            {
                return false;
            }
            for (int i = 0; i < system.titles.Count; i++)
            {
                HighTitle title = system.titles[i];
                if (title != null && title.titleName == name)
                {
                    return true;
                }
            }
            return false;
        }
        /// <summary>
        /// 尝试授予部族领袖
        /// </summary>
        /// <param name="pawn"></param>
        /// <param name="faction"></param>
        /// <returns></returns>
        public HighTitle TryGrantTribeLeader(Pawn pawn, Faction faction)
        {
            if (pawn == null || faction == null)
            {
                return null;
            }
            HighTitle title = GetWargodTitle(pawn);
            if (title == null)
            {
                title = TryGrantWargod(pawn);
            }
            if (title == null)
            {
                return null;
            }
            title.isTribeLeader = true;
            title.faction = faction;
            if (title.receivedTick < 0)
            {
                title.receivedTick = Find.TickManager.TicksGame;
            }
            tribeLeaderByFaction[faction] = title;
            CaptureTitleName(title);
            return title;
        }
        /// <summary>
        /// 尝试授予天王
        /// </summary>
        /// <param name="pawn"></param>
        /// <param name="grade"></param>
        /// <returns></returns>
        public HighTitle TryGrantHeavenlyKing(Pawn pawn, int grade)
        {
            if (pawn == null)
            {
                return null;
            }
            HighTitle title = new HighTitle();
            title.category = HighTitleCategory.HeavenlyKing;
            title.heavenlyKingGrade = grade;
            title.holder = pawn;
            title.receivedTick = Find.TickManager.TicksGame;
            titles.Add(title);
            return title;
        }
        /// <summary>
        /// 设置继承人
        /// </summary>
        /// <param name="title"></param>
        /// <param name="heir"></param>
        public void SetHeir(HighTitle title, Pawn heir)
        {
            if (title == null)
            {
                return;
            }
            if (heir != null && (heir == title.holder || heir.Dead))
            {
                return;
            }
            title.heir = heir;
        }

        public void Transfer(HighTitle title, Pawn newHolder)
        {
            if (title == null || newHolder == null || newHolder.Dead)
            {
                return;
            }

            HighTitle target = title;
            if (title.category == HighTitleCategory.Wargod)
            {
                HighTitle existing = GetWargodTitle(newHolder);
                if (existing != null && existing != title)
                {
                    existing.isTribeLeader = title.isTribeLeader;
                    existing.faction = title.faction;
                    existing.inherited = true;
                    existing.receivedTick = title.receivedTick;
                    titles.Remove(title);
                    target = existing;
                }
            }

            Pawn oldHolder = target.holder;
            target.holder = newHolder;
            target.heir = null;
            target.inherited = true;
            target.receivedTick = Find.TickManager.TicksGame;
            CaptureTitleName(target);

            if (target.isTribeLeader && target.faction != null)
            {
                target.faction.leader = newHolder;
                ClearTribeLeaderRoyalTitle(oldHolder, target.faction);
                EnsureTribeLeaderRoyalTitle(newHolder, target.faction);
            }

            if (target.category == HighTitleCategory.Wargod)
            {
                if (oldHolder != null)
                {
                    wargodByPawn.Remove(oldHolder);
                }
                wargodByPawn[newHolder] = target;
                GrantWargodThought(newHolder);
            }

            MeditationFocusTypeAvailabilityCache.ClearFor(oldHolder);
            MeditationFocusTypeAvailabilityCache.ClearFor(newHolder);
        }
        /// <summary>
        /// 确保族主持有皇权头衔
        /// </summary>
        public static void EnsureTribeLeaderRoyalTitle(Pawn pawn, Faction faction)
        {
            if (pawn == null || faction == null || pawn.royalty == null)
            {
                return;
            }
            RoyalTitleDef def = DefDatabase<RoyalTitleDef>.GetNamedSilentFail("RWrd_Title_TribeLeader");
            if (def == null)
            {
                return;
            }
            RoyalTitle current = pawn.royalty.GetCurrentTitleInFaction(faction);
            if (current != null && current.def == def)
            {
                return;
            }
            pawn.royalty.SetTitle(faction, def, false, false, false);
        }
        /// <summary>
        /// 清除族主皇权头衔
        /// </summary>
        public static void ClearTribeLeaderRoyalTitle(Pawn pawn, Faction faction)
        {
            if (pawn == null || faction == null || pawn.royalty == null)
            {
                return;
            }
            RoyalTitle current = pawn.royalty.GetCurrentTitleInFaction(faction);
            if (current == null || current.def == null ||
                current.def.defName != "RWrd_Title_TribeLeader")
            {
                return;
            }
            pawn.royalty.SetTitle(faction, null, false, false, false);
        }
        /// <summary>
        /// 授予武神想法
        /// </summary>
        /// <param name="pawn"></param>
        private static void GrantWargodThought(Pawn pawn)
        {
            if (pawn == null || !pawn.IsColonist || pawn.needs == null || pawn.needs.mood == null)
            {
                return;
            }
            ThoughtDef def = DefDatabase<ThoughtDef>.GetNamedSilentFail("RWrd_Thought_BecomeWargod");
            if (def != null)
            {
                pawn.needs.mood.thoughts.memories.TryGainMemory(def);
            }
        }
    }
}
