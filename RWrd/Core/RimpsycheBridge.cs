using RimWorld;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Verse;
using UnityEngine;

namespace Electromagnetic.Core
{
    internal static class RimpsycheBridge
    {
        private static bool initialized;
        private static Type compPsycheType;
        private static Type personalityDefType;
        private static PropertyInfo enabledProperty;
        private static PropertyInfo personalityProperty;
        private static MethodInfo getPersonalityMethod;
        private static MethodInfo getNamedMethod;
        private static FieldInfo thoughtTagDbField;
        private static FieldInfo formulaNameField;
        private static readonly Dictionary<string, object> personalityDefCache =
            new Dictionary<string, object>();


        private static void EnsureInit()
        {
            if (initialized) return;
            initialized = true;


            Assembly core = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => a.GetName().Name == "RimPsyche");
            if (core == null) return;


            compPsycheType = core.GetType("Maux36.RimPsyche.CompPsyche");
            personalityDefType = core.GetType("Maux36.RimPsyche.PersonalityDef");
            if (compPsycheType == null || personalityDefType == null) return;


            enabledProperty = compPsycheType.GetProperty("Enabled");
            personalityProperty = compPsycheType.GetProperty("Personality");


            Type trackerType = core.GetType("Maux36.RimPsyche.Pawn_PersonalityTracker");
            if (trackerType != null)
            {
                getPersonalityMethod = trackerType.GetMethod(
                    "GetPersonality",
                    new[] { personalityDefType });
            }


            Type dbType = typeof(DefDatabase<>).MakeGenericType(personalityDefType);
            getNamedMethod = dbType.GetMethod(
                "GetNamed",
                BindingFlags.Public | BindingFlags.Static,
                null,
                new[] { typeof(string), typeof(bool) },
                null);


            Assembly disposition = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => a.GetName().Name == "Rimpsyche_Disposition");
            if (disposition != null)
            {
                Type utilType = disposition.GetType(
                    "Maux36.RimPsyche.Disposition.ThoughtUtil");
                if (utilType != null)
                {
                    thoughtTagDbField = utilType.GetField(
                        "ThoughtTagDB",
                        BindingFlags.Public | BindingFlags.Static);
                    Type formulaType = core.GetType(
                        "Maux36.RimPsyche.RimpsycheFormula");
                    formulaNameField = formulaType?.GetField(
                        "formulaName",
                        BindingFlags.Public | BindingFlags.Instance);
                }
            }


            Log.Message("[RimWarlord] Rimpsyche bridge initialized: " +
                        (getPersonalityMethod != null ? "core " : "no core ") +
                        (thoughtTagDbField != null ? "+ disposition" : ""));
        }


        private static ThingComp GetPsycheComp(Pawn pawn)
        {
            if (!ModDetector.RimpsycheIsLoaded || pawn == null) return null;
            EnsureInit();
            if (compPsycheType == null) return null;
            return pawn.AllComps?.FirstOrDefault(c =>
                c.GetType().FullName == "Maux36.RimPsyche.CompPsyche");
        }


        private static object GetPersonalityDef(string defName)
        {
            if (string.IsNullOrEmpty(defName)) return null;
            EnsureInit();
            if (getNamedMethod == null) return null;
            object def;
            if (personalityDefCache.TryGetValue(defName, out def)) return def;
            try
            {
                def = getNamedMethod.Invoke(null, new object[] { defName, false });
            }
            catch (Exception ex)
            {
                Log.Warning("[RimWarlord] PersonalityDef lookup failed: " + ex.Message);
                def = null;
            }
            personalityDefCache[defName] = def;
            return def;
        }


        internal static float GetPersonality(Pawn pawn, string defName)
        {
            if (!ModDetector.RimpsycheIsLoaded || pawn == null) return 0f;
            ThingComp comp = GetPsycheComp(pawn);
            if (comp == null || enabledProperty == null || personalityProperty == null) return 0f;
            if (!(bool)enabledProperty.GetValue(comp, null)) return 0f;


            object personality = personalityProperty.GetValue(comp, null);
            object def = GetPersonalityDef(defName);
            if (personality == null || def == null || getPersonalityMethod == null) return 0f;


            try
            {
                return (float)getPersonalityMethod.Invoke(personality, new[] { def });
            }
            catch (Exception ex)
            {
                Log.Warning("[RimWarlord] GetPersonality failed: " + ex.Message);
                return 0f;
            }
        }


        internal static string GetThoughtTag(Thought thought)
        {
            if (!ModDetector.RimpsycheDispositionIsLoaded || thought == null || thought.def == null) return null;
            EnsureInit();
            if (thoughtTagDbField == null || formulaNameField == null) return null;


            int key = (thought.CurStageIndex << 16) | thought.def.shortHash;
            try
            {
                IDictionary db = thoughtTagDbField.GetValue(null) as IDictionary;
                if (db == null) return null;
                object formula = db[key];
                if (formula == null) return null;
                return formulaNameField.GetValue(formula) as string;
            }
            catch
            {
                return null;
            }
        }


        internal static void ProcessThought(Pawn pawn, Thought thought)
        {
            if (!ModDetector.RimpsycheIsLoaded || pawn == null || thought == null) return;
            if (!pawn.IsHavePowerRoot()) return;


            Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
            if (root == null || root.energy == null) return;
            if (root.energy.level >= 97)
            {
                return;
            }
            if (root.emotionCooldown == null)
            {
                root.emotionCooldown = new Dictionary<string, int>();
            }

            int now = Find.TickManager.TicksGame;
            string tag = GetThoughtTag(thought);


            if (tag == "Tag_Loved" || tag == "Tag_Empathy_Loved")
            {
                root.lastLovedThoughtTick = now;
            }


            if (!root.heartAspectDefName.NullOrEmpty())
            {
                HeartAspect aspect = GetHeartAspect(root.heartAspectDefName);
                if (aspect != null)
                {
                    if (aspect.AlignedTags.Contains(tag))
                    {
                        root.heartDeviation = Mathf.Clamp(root.heartDeviation + 0.02f, -1f, 1f);
                    }
                    else if (aspect.OpposedTags.Contains(tag))
                    {
                        root.heartDeviation = Mathf.Clamp(root.heartDeviation - 0.03f, -1f, 1f);
                    }
                }
            }


            float mood = Mathf.Abs(thought.MoodOffset());
            bool major = tag != null && MajorTags.Contains(tag);
            bool strong = mood >= 20f ||
                          (major && mood >= 15f) ||
                          (root.emotionPressure >= 1f && mood >= 10f);
            Log.Message($"[RimWarlord] ProcessThought: {pawn.Name} got thought {thought.LabelCap} (tag={tag}, mood={mood}, major={major}, strong={strong})");

            if (!strong)
            {
                if (major && mood >= 10f)
                {
                    root.emotionPressure = Mathf.Clamp01(root.emotionPressure + 0.15f);
                }
                return;
            }


            string cooldownKey = thought.def.defName + ":" +
                (thought is Thought_Memory tm && tm.otherPawn != null
                    ? tm.otherPawn.thingIDNumber.ToString()
                    : "self");
            int last;
            if (root.emotionCooldown.TryGetValue(cooldownKey, out last) &&
                now - last < 60000)
            {
                return;
            }
            root.emotionCooldown[cooldownKey] = now;




            root.energy.EmotionalBreakthrough(Rand.RangeInclusive(2, 8));
            root.emotionPressure = 0f;
            root.lastEmotionBurstTick = now;
        }


        internal static void Tick(Hediff_RWrd_PowerRoot root)
        {
            if (!ModDetector.RimpsycheIsLoaded || root == null || root.pawn == null) return;
            int now = Find.TickManager.TicksGame;
            if (root.lastHeartDailyTick > 0
                && now >= root.lastHeartDailyTick
                && now - root.lastHeartDailyTick < 60000)
            {
                return;
            }

            root.lastHeartDailyTick = now;


            root.emotionPressure = Mathf.Max(0f, root.emotionPressure - 0.01f);
            root.heartDeviation = Mathf.Lerp(root.heartDeviation, 0f, 0.02f);


            TryUnlockHeart(root);


            float alignment = GetHeartAlignment(root);
            if (root.energy.level >= 98 && alignment < 0.15f)
            {
                root.heartBelowThresholdTicks += 60000;
            }
            else
            {
                root.heartBelowThresholdTicks = 0;
            }


            if (root.heartBelowThresholdTicks >= 180000)
            {
                root.energy.ForceSetLevel(97);
                root.energy.exp = 0f;
                root.heartBelowThresholdTicks = 0;
            }


            if (root.heartUnlocked)
            {
                HeartAspect aspect = GetHeartAspect(root.heartAspectDefName);
                float daily = 10f * (0.5f + 0.5f * alignment);
                if (aspect != null)
                {
                    daily *= aspect.PassiveExpPerDay;
                }
                if (daily > 0f)
                {
                    root.energy.SetExp(daily);
                }
            }
        }


        private static void TryUnlockHeart(Hediff_RWrd_PowerRoot root)
        {
            if (!root.heartAspectDefName.NullOrEmpty())
            {
                root.heartUnlocked = true;
                return;
            }

            root.heartUnlocked = false;
            if (GetPersonality(root.pawn, "Rimpsyche_Authenticity") < 0.50f) return;


            HeartAspect best = null;
            float bestScore = -2f;
            foreach (HeartAspect aspect in Aspects)
            {
                float score = GetAspectScore(root.pawn, aspect);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = aspect;
                }
            }


            if (best == null || bestScore < 0.25f) return;


            root.heartAspectDefName = best.DefName;
            root.heartUnlocked = true;
            if(root.pawn.IsPlayerControlled) Find.LetterStack.ReceiveLetter(
                "RWrd_HeartAwakened".Translate(),
                "RWrd_HeartAwakenedDesc".Translate(best.LabelKey.Translate()),
                LetterDefOf.PositiveEvent,
                root.pawn);
        }


        internal static bool CanPassHeartGate(Pawn pawn)
        {
            if (!ModDetector.RimpsycheIsLoaded) return true;
            if (pawn == null) return false;
            Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
            if (root == null || root.heartAspectDefName.NullOrEmpty()) return false;
            if (GetPersonality(pawn, "Rimpsyche_Authenticity") < 0.50f) return false;
            return GetHeartAlignment(root) >= 0.25f;
        }


        internal static float GetHeartAlignment(Hediff_RWrd_PowerRoot root)
        {
            if (root == null || root.heartAspectDefName.NullOrEmpty()) return 0f;
            HeartAspect aspect = GetHeartAspect(root.heartAspectDefName);
            if (aspect == null) return 0f;
            float aspectScore = GetAspectScore(root.pawn, aspect);
            return Mathf.Clamp01(0.5f + 0.5f * aspectScore + 0.5f * root.heartDeviation);
        }


        private static float GetAspectScore(Pawn pawn, HeartAspect aspect)
        {
            if (pawn == null || aspect == null || aspect.Nodes.Length == 0) return 0f;
            float sum = 0f;
            foreach (string node in aspect.Nodes)
            {
                sum += GetPersonality(pawn, node);
            }
            return sum / aspect.Nodes.Length;
        }


        private static HeartAspect GetHeartAspect(string defName)
        {
            return Aspects.FirstOrDefault(a => a.DefName == defName);
        }


        internal static int GetMillionHpBonus(Pawn pawn)
        {
            if (pawn == null) return 0;


            float resolve = 0.5f;
            float love = 0f;


            if (ModDetector.RimpsycheIsLoaded)
            {
                float bravery = GetPersonality(pawn, "Rimpsyche_Bravery");
                float tenacity = GetPersonality(pawn, "Rimpsyche_Tenacity");
                float stability = GetPersonality(pawn, "Rimpsyche_Stability");
                float insecurity = GetPersonality(pawn, "Rimpsyche_Insecurity");
                resolve = Mathf.Clamp01((bravery + tenacity + stability + (1f - insecurity)) / 4f);


                float passion = GetPersonality(pawn, "Rimpsyche_Passion");
                float compassion = GetPersonality(pawn, "Rimpsyche_Compassion");
                float loyalty = GetPersonality(pawn, "Rimpsyche_Loyalty");
                float trust = GetPersonality(pawn, "Rimpsyche_Trust");
                love = Mathf.Clamp01((passion + compassion + loyalty + trust) / 4f);
            }


            float positive = pawn.needs?.mood != null
                ? Mathf.Clamp01(pawn.needs.mood.CurLevel)
                : 0f;
            int desperation = GetDesperationBonus(pawn);


            Hediff_RWrd_PowerRoot root = pawn.GetPowerRoot();
            int now = Find.TickManager.TicksGame;
            bool loved = root != null && now - root.lastLovedThoughtTick <= 60000;


            int bonus = Mathf.RoundToInt(
                45f * resolve +
                55f * love +
                10f * positive +
                (loved ? 10f : 0f) +
                desperation);


            return Mathf.Clamp(bonus, 0, 90);
        }


        private static int GetDesperationBonus(Pawn pawn)
        {
            Map map = pawn.Map;
            if (map == null) return 0;


            bool hostile = map.mapPawns.AllPawnsSpawned.Any(
                p => p.HostileTo(Faction.OfPlayer));
            if (!hostile) return 0;


            int standing = map.mapPawns.FreeColonistsSpawned.Count(
                p => !p.Downed && !p.Dead);


            if (standing <= 1) return 25;
            if (standing <= 3) return 10;
            return 0;
        }

        private static HeartAspect GetClosestHeart(Pawn pawn, out float score)
        {
            HeartAspect best = null;
            score = -2f;
            foreach (HeartAspect aspect in Aspects)
            {
                float value = GetAspectScore(pawn, aspect);
                if (value > score)
                {
                    score = value;
                    best = aspect;
                }
            }
            return best;
        }

        internal static void DrawITabSection(Listing_Standard listing, Hediff_RWrd_PowerRoot root)
        {
            if (!ModDetector.RimpsycheIsLoaded || listing == null || root == null) return;


            listing.GapLine(6f);
            listing.Label("RWrd_HeartSection".Translate(), -1f, null);

            if (DebugSettings.godMode)
            {
                float score;
                HeartAspect closest = GetClosestHeart(root.pawn, out score);
                listing.Label("RWrd_HeartClosest".Translate(
                    closest != null ? closest.LabelKey.Translate() : "-",
                    score.ToString("P0"), GetHeartAlignment(root).ToString("P0")), -1f, null);
                /*listing.Label($"本真度：{GetPersonality(root.pawn, "Rimpsyche_Authenticity")}");
                listing.Label("unlocked=" + root.heartUnlocked + ", aspect=" + (root.heartAspectDefName ?? "null"));*/
            }

            if (root.heartAspectDefName.NullOrEmpty())
            {
                listing.Label("RWrd_HeartNotAwakened".Translate(), -1f, null);
                return;
            }

            HeartAspect aspect = GetHeartAspect(root.heartAspectDefName);
            listing.Label("RWrd_HeartAspect".Translate(
                aspect != null ? aspect.LabelKey.Translate() : root.heartAspectDefName), -1f, null);
            listing.Label("RWrd_HeartAlignment".Translate(
                GetHeartAlignment(root).ToString("P0")), -1f, null);
            if(root.energy.level < 97) listing.Label("RWrd_EmotionPressure".Translate(
                root.emotionPressure.ToString("P0")), -1f, null);
        }


        private sealed class HeartAspect
        {
            internal string DefName;
            internal string LabelKey;
            internal string[] Nodes;
            internal string[] AlignedTags;
            internal string[] OpposedTags;
            internal float PassiveExpPerDay;


            internal HeartAspect(
                string defName,
                string labelKey,
                string[] nodes,
                string[] alignedTags,
                string[] opposedTags,
                float passiveExpPerDay)
            {
                DefName = defName;
                LabelKey = labelKey;
                Nodes = nodes;
                AlignedTags = alignedTags;
                OpposedTags = opposedTags;
                PassiveExpPerDay = passiveExpPerDay;
            }
        }


        private static readonly HeartAspect[] Aspects =
        {
            new HeartAspect(
                "RWrd_Heart_Aggression",
                "RWrd_Heart_Aggression_Label",
                new[] { "Rimpsyche_Aggressiveness", "Rimpsyche_Ambition", "Rimpsyche_Competitiveness", "Rimpsyche_SelfInterest" },
                new[] { "Tag_Harmed", "Tag_Bloodlust", "Tag_SawDeath_Outsider" },
                new[] { "Tag_Empathy", "Tag_Empathy_Kin" },
                1.0f),
            new HeartAspect(
                "RWrd_Heart_Compassion",
                "RWrd_Heart_Compassion_Label",
                new[] { "Rimpsyche_Compassion", "Rimpsyche_Loyalty", "Rimpsyche_Trust", "Rimpsyche_Morality" },
                new[] { "Tag_Empathy", "Tag_Loved", "Tag_Gathering" },
                new[] { "Tag_Harmed", "Tag_Bloodlust" },
                1.0f),
            new HeartAspect(
                "RWrd_Heart_Freedom",
                "RWrd_Heart_Freedom_Label",
                new[] { "Rimpsyche_Spontaneity", "Rimpsyche_Playfulness", "Rimpsyche_Openness", "Rimpsyche_Authenticity" },
                new[] { "Tag_Art", "Tag_Gathering", "Tag_Concert" },
                new[] { "Tag_Decency", "Tag_Judgemental" },
                1.0f),
            new HeartAspect(
                "RWrd_Heart_Dao",
                "RWrd_Heart_Dao_Label",
                new[] { "Rimpsyche_Discipline", "Rimpsyche_Focus", "Rimpsyche_Reflectiveness", "Rimpsyche_Stability" },
                new[] { "Tag_Art", "Tag_Morality", "Tag_Gathering" },
                new[] { "Tag_Bloodlust", "Tag_Harmed" },
                1.0f),
            new HeartAspect(
                "RWrd_Heart_Passion",
                "RWrd_Heart_Passion_Label",
                new[] { "Rimpsyche_Passion", "Rimpsyche_Emotionality", "Rimpsyche_Tension", "Rimpsyche_Bravery" },
                new[] { "Tag_Loved", "Tag_Harmed", "Tag_SawDeath" },
                new[] { "Tag_Decency" },
                1.0f)
        };


        private static readonly HashSet<string> MajorTags = new HashSet<string>
        {
            "Tag_SawDeath_Kin",
            "Tag_SawDeath",
            "Tag_Harmed_Kin",
            "Tag_Harmed_Loved",
            "Tag_Harmed_Bond",
            "Tag_Loved",
            "Tag_Bloodlust",
            "Tag_Empathy_Loved",
            "Tag_Empathy_Kin"
        };
    }
}
