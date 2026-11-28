using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Globalization;
using RimWorld;
using UnityEngine.Diagnostics;
using UnityEngine;
using Verse;
using Verse.Sound;
using Electromagnetic.Core;
using Electromagnetic.Setting;
using Electromagnetic.Abilities;
using HarmonyLib;
using static HarmonyLib.AccessTools;

namespace Electromagnetic.UI
{
    public class Dialog_SelectThings : Window
    {
        public override Vector2 InitialSize => new Vector2(620f, 500f);

        public List<ThingDef> allArtifactDefs;
        private Hediff_RWrd_PowerRoot root;
        private RWrd_AbilityBase ability;
        private float mastery = 0;
        private Vector2 scrollPosition;

        private static readonly HashSet<ThingDef> WarnedMeals = new HashSet<ThingDef>();
        private static readonly FieldRef<CompIngredients, List<string>> MealMergeTags =
            AccessTools.FieldRefAccess<CompIngredients, List<string>>("cachedMergeCompatibilityTags");
        private static ILookup<ThingDef, RecipeDef> mealRecipes;
        private static readonly ThingCategoryDef MealCategory = DefDatabase<ThingCategoryDef>.GetNamed("FoodMeals", true);

        string searchKey;
        private QualityCategory? selectedQuality;

        public Dialog_SelectThings(Hediff_RWrd_PowerRoot root, RWrd_AbilityBase ability = null)
        {
            doCloseButton = false;
            doCloseX = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = false;
            allArtifactDefs = PowerRootUtillity.spawnableThings;
            forcePause = true;
            this.root = root;
            this.ability = ability;
            this.mastery = ability.mastery;
            baseCostCache = new Dictionary<ThingDef, float>();
        }
        /// <summary>
        /// 获取物品列表
        /// </summary>
        public static IEnumerable<ThingDef> AllThingsDefs
        {
            get
            {
                var filters = DefDatabase<RWrd_ItemFilterDef>.AllDefs;

                var categoryWhiteList = filters
                    .SelectNotNull<RWrd_ItemFilterDef, ThingCategoryDef>(f => f.categoryWhiteList)
                    .Distinct()
                    .ToHashSet();

                var categoryBlackList = filters
                    .SelectNotNull<RWrd_ItemFilterDef, ThingCategoryDef>(f => f.categoryBlackList)
                    .Distinct()
                    .ToHashSet();

                var thingWhiteList = filters
                    .SelectNotNull<RWrd_ItemFilterDef, ThingDef>(f => f.thingWhiteList)
                    .Distinct()
                    .ToHashSet();

                var thingBlackList = filters
                    .SelectNotNull<RWrd_ItemFilterDef, ThingDef>(f => f.thingBlackList)
                    .Distinct()
                    .ToHashSet();

                return DefDatabase<ThingDef>.AllDefs.Where(x =>
                {
                    if (x.thingCategories == null)
                        return false;

                    bool hasWhite = categoryWhiteList.Count > 0 &&
                        x.thingCategories.Any(c => categoryWhiteList.Any(w => c == w || c.Parents.Contains(w)));
                    bool hasBlack = categoryBlackList.Count > 0 &&
                        x.thingCategories.Any(c => categoryBlackList.Any(b => c == b || c.Parents.Contains(b)));

                    return (hasWhite || thingWhiteList.Contains(x)) &&
                           !(hasBlack || thingBlackList.Contains(x)) &&
                           CalculateValueToShow(x) != 0;
                });
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Small;

            Text.Anchor = TextAnchor.MiddleLeft;
            var searchLabel = new Rect(inRect.x, inRect.y, 60, 24);
            Widgets.Label(searchLabel, "RWrd_Search".Translate());
            var searchRect = new Rect(searchLabel.xMax + 5, searchLabel.y, 200, 24f);
            searchKey = Widgets.TextField(searchRect, searchKey);
            DrawQualityButton(inRect);
            Text.Anchor = TextAnchor.UpperLeft;

            Pawn pawn = root.pawn;

            Rect outRect = new Rect(inRect);
            outRect.y = searchRect.yMax + 5;
            outRect.height = inRect.yMax - outRect.y - 10f;

            float offset = ResolveOffset(root, mastery);
            baseCostCache.Clear();

            var filtered = allArtifactDefs.Where(x => Mathf.Clamp(
                    Mathf.FloorToInt(root.energy.energy / CostForDraw(x, offset)),
                    0, x.stackLimit) > 0);

            if (!searchKey.NullOrEmpty())
            {
                string key = searchKey.ToLower();
                filtered = filtered.Where(x => x.label.ToLower().Contains(key));
            }

            List<ThingDef> displayItem = SortForDraw(filtered.ToList(), x => x.label);

            Rect viewRect = new Rect(0f, 0f, outRect.width - 16f, displayItem.Count * 35f);
            Widgets.AdjustRectsForScrollView(outRect, ref outRect, ref viewRect);
            Widgets.BeginScrollView(outRect, ref scrollPosition, viewRect);
            int firstRow = Mathf.Max(0, Mathf.FloorToInt(scrollPosition.y / 35f) - 1);
            int lastRow = Mathf.Min(displayItem.Count() - 1, Mathf.CeilToInt((scrollPosition.y + outRect.height) / 35f) + 1);
            try
            {
                for (int i = firstRow; i <= lastRow; i++)
                {
                    ThingDef thingDef = displayItem[i];
                    int maxNumber = Mathf.Clamp(
                        Mathf.FloorToInt(root.energy.energy / CostForDraw(thingDef, offset)),
                        0, thingDef.stackLimit * 9);
                    float num = i * 35f;
                    //图标矩形
                    Rect iconRect = new Rect(0f, num, 24, 32);
                    //详情界面按钮
                    Widgets.InfoCardButton(iconRect, thingDef);
                    iconRect.x += 24;
                    //物品图标
                    Widgets.ThingIcon(iconRect, thingDef);
                    //物品名称
                    Rect rect = new Rect(iconRect.xMax + 5, num, viewRect.width * 0.7f, 32f);
                    Text.Anchor = TextAnchor.MiddleLeft;
                    Widgets.LabelFit(rect, thingDef.LabelCap);
                    Text.Anchor = TextAnchor.UpperLeft;
                    rect.x = rect.xMax + 10;
                    rect.width = 100;

                    if (!thingValues.ContainsKey(thingDef))
                    {
                        thingValues[thingDef] = 1; // 默认值
                    }

                    // 在按钮左侧绘制输入框
                    Rect textFieldNumeric = new Rect(iconRect.xMax + 345f, num, 50f, 32f);
                    int textFieldNumber = thingValues[thingDef];
                    string text = textFieldNumber.ToString();
                    /*int maxNumber = (int)Math.Floor(root.energy.energy / CalculateValueToShow(thingDef, offset));*/
                    /*Widgets.TextFieldNumeric<int>(textFieldNumeric, ref textFieldNumber, ref text, 1f, Math.Min(thingDef.stackLimit, maxNumber));
                    thingValues[thingDef] = textFieldNumber;*/
                    int stored = thingValues[thingDef];
                    int count = Mathf.Clamp(stored, 0, maxNumber);
                    string buffer = countBuffers.TryGetValue(thingDef, out string b) ? b : count.ToString();
                    if (count != stored) buffer = count.ToString();
                    Widgets.TextFieldNumeric<int>(textFieldNumeric, ref count, ref buffer, 0f, maxNumber);
                    thingValues[thingDef] = Mathf.Clamp(count, 0, maxNumber);
                    countBuffers[thingDef] = buffer;


                    //能耗数值
                    float valueToShow = CostForDraw(thingDef, offset) * thingValues[thingDef];
                    float valueToReduce = CostForDraw(thingDef, offset);
                    bool isButtonEnabled = pawn != null &&  valueToShow <= root.energy.energy;
                    //能耗显示
                    if (Mouse.IsOver(rect))
                    {
                        TooltipHandler.TipRegion(rect, "RWrd_EnergyReduce".Translate() + valueToShow.ToString());
                    }
                    //创造物品按钮
                    if (Widgets.ButtonText(rect, "RWrd_Create".Translate(), true, true, isButtonEnabled))
                    {
                        if (isButtonEnabled)
                        {
                            int itemCount = thingValues[thingDef];
                            if (IsMeal(thingDef))
                            {
                                ShowMealIngredientDialog(thingDef, itemCount, valueToReduce);
                            }
                            else
                            {
                                CreateThings(thingDef, itemCount, valueToReduce, null);
                            }
                        }
                    }
                }
            }
            finally
            {
                Widgets.EndScrollView();
            }
        }
        /// <summary>
        /// 绘制品质按钮
        /// </summary>
        /// <param name="inRect"></param>
        private void DrawQualityButton(Rect inRect)
        {
            string current = selectedQuality.HasValue
                ? selectedQuality.Value.GetLabel()
                : "RWrd_AtomSplitQuality_Default".Translate().ToString();
            Rect rect = new Rect(inRect.x + 275f, inRect.y, Mathf.Min(255f, inRect.width - 275f), 24f);
            if (Widgets.ButtonText(rect, "RWrd_AtomSplitQuality_Select".Translate(current)))
            {
                Find.WindowStack.Add(new FloatMenu(QualityOptions()));
            }
        }
        private List<FloatMenuOption> QualityOptions()
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            options.Add(new FloatMenuOption("RWrd_AtomSplitQuality_Default".Translate(), delegate
            {
                selectedQuality = null;
            }));
            foreach (QualityCategory quality in Enum.GetValues(typeof(QualityCategory)))
            {
                QualityCategory selected = quality;
                options.Add(new FloatMenuOption(selected.GetLabel(), delegate
                {
                    selectedQuality = selected;
                }));
            }
            return options;
        }
        /// <summary>
        /// 应用选择品质
        /// </summary>
        /// <param name="thing"></param>
        private void ApplySelectedQuality(Thing thing)
        {
            if (!selectedQuality.HasValue)
            {
                return;
            }
            if (!thing.def.IsWeapon && !thing.def.IsApparel)
            {
                return;
            }
            CompQuality quality = thing.TryGetComp<CompQuality>();
            if (quality == null)
            {
                return;
            }
            bool fullHitPoints = thing.def.useHitPoints && thing.HitPoints == thing.MaxHitPoints;
            quality.SetQuality(selectedQuality.Value, ArtGenerationContext.Colony);
            if (fullHitPoints)
            {
                thing.HitPoints = thing.MaxHitPoints;
            }
        }
        /// <summary>
        /// 显示食物配料窗口
        /// </summary>
        /// <param name="thingDef"></param>
        /// <param name="itemCount"></param>
        /// <param name="valueToReduce"></param>
        private void ShowMealIngredientDialog(ThingDef thingDef, int itemCount, float valueToReduce)
        {
            CompProperties_Ingredients props = thingDef.GetCompProperties<CompProperties_Ingredients>();
            FoodKind kind = props != null ? props.noIngredientsFoodKind : FoodKind.Any;
            List<RecipeDef> recipes = GetMealRecipes(thingDef, kind);
            if (recipes.Count == 0)
            {
                WarnMeal(thingDef, "no fully resolvable recipe");
                CreateThings(thingDef, itemCount, valueToReduce, null);
                return;
            }
            RecipeDef recipe = recipes[0];
            List<ThingDef[]> slots = BuildMealSlots(recipe, thingDef, kind);
            if (slots == null || slots.Count == 0)
            {
                WarnMeal(thingDef, "no resolvable ingredient slot");
                CreateThings(thingDef, itemCount, valueToReduce, null);
                return;
            }
            List<string> labels = BuildMealSlotLabels(recipe);
            Find.WindowStack.Add(new Dialog_MealIngredients(thingDef, slots, labels, delegate (ThingDef[] ingredients)
            {
                CreateThings(thingDef, itemCount, valueToReduce, ingredients);
            }));
        }
        /// <summary>
        /// 创造物品
        /// </summary>
        /// <param name="thingDef"></param>
        /// <param name="itemCount"></param>
        /// <param name="valueToReduce"></param>
        /// <param name="recipe"></param>
        private void CreateThings(ThingDef thingDef, int itemCount, float valueToReduce, ThingDef[] ingredients)
        {
            for (int j = 0; j < itemCount; j++)
            {
                Thing thing = ThingMaker.MakeThing(thingDef, GenStuff.DefaultStuffFor(thingDef));
                if (ingredients != null)
                {
                    CompIngredients comp = thing.TryGetComp<CompIngredients>();
                    if (comp != null)
                    {
                        try
                        {
                            ReplaceMealIngredients(thing, comp, ingredients);
                        }
                        catch (Exception ex)
                        {
                            WarnMeal(thingDef, ex.Message);
                        }
                    }
                }
                ApplySelectedQuality(thing);
                SoundDefOf.Click.PlayOneShotOnCamera();
                GenPlace.TryPlaceThing(thing, root.pawn.Position, root.pawn.Map, ThingPlaceMode.Near);
                root.energy.SetEnergy(-(float)valueToReduce);
                root.energy.SetExp(0.1f * -(float)valueToReduce);
                ability.SetMastery(0.05f);
            }
            Close();
        }
        /// <summary>
        /// 是食物吗
        /// </summary>
        /// <param name="def"></param>
        /// <returns></returns>
        private static bool IsMeal(ThingDef def)
        {
            if (!def.IsIngestible)
            {
                return false;
            }
            if ((def.ingestible.foodType & FoodTypeFlags.Meal) != 0)
            {
                return true;
            }
            return def.IsWithinCategory(MealCategory);
        }
        /// <summary>
        /// 替换食物配料
        /// </summary>
        /// <param name="meal"></param>
        /// <param name="comp"></param>
        /// <param name="selected"></param>
        private static void ReplaceMealIngredients(Thing meal, CompIngredients comp, ThingDef[] selected)
        {
            List<ThingDef> ingredients = comp.ingredients;
            List<string> mergeTags = MealMergeTags.Invoke(comp);
            comp.ingredients = new List<ThingDef>(selected);
            MealMergeTags.Invoke(comp) = null;
            try
            {
                FoodKind expected = comp.Props.noIngredientsFoodKind;
                if (expected != FoodKind.Any && FoodUtility.GetFoodKind(meal) != expected)
                {
                    throw new InvalidOperationException("final food kind disagrees with the meal definition");
                }
            }
            catch
            {
                comp.ingredients = ingredients;
                MealMergeTags.Invoke(comp) = mergeTags;
                throw;
            }
        }

        private static void WarnMeal(ThingDef def, string reason)
        {
            if (WarnedMeals.Add(def))
            {
                Log.Warning("[RimWarlord] " + def.defName + ": " + reason);
            }
        }
        /// <summary>
        /// 确认食物配方
        /// </summary>
        private static void EnsureMealRecipes()
        {
            if (mealRecipes != null)
            {
                return;
            }
            mealRecipes = (
                from recipe in DefDatabase<RecipeDef>.AllDefsListForReading
                where recipe.products != null && recipe.ingredients != null && recipe.ingredients.Count > 0
                from product in recipe.products
                where product?.thingDef != null && product.count > 0
                orderby product.count == 1 descending
                select new { product.thingDef, recipe }
            ).ToLookup(x => x.thingDef, x => x.recipe);
        }
        /// <summary>
        /// 获取食物配方
        /// </summary>
        /// <param name="meal"></param>
        /// <param name="kind"></param>
        /// <returns></returns>
        internal static List<RecipeDef> GetMealRecipes(ThingDef meal, FoodKind kind)
        {
            EnsureMealRecipes();
            List<RecipeDef> recipes = new List<RecipeDef>();
            foreach (RecipeDef recipe in mealRecipes[meal])
            {
                if (BuildMealSlots(recipe, meal, kind) != null)
                {
                    recipes.Add(recipe);
                }
            }
            return recipes;
        }
        /// <summary>
        /// 建构食物槽位
        /// </summary>
        /// <param name="recipe"></param>
        /// <param name="meal"></param>
        /// <param name="kind"></param>
        /// <returns></returns>
        internal static List<ThingDef[]> BuildMealSlots(RecipeDef recipe, ThingDef meal, FoodKind kind)
        {
            List<ThingDef[]> slots = new List<ThingDef[]>();
            foreach (IngredientCount slot in recipe.ingredients)
            {
                if (slot == null || slot.filter == null)
                {
                    return null;
                }
                if (slot.GetBaseCount() <= 0f)
                {
                    continue;
                }
                ThingDef[] options = slot.filter.AllowedThingDefs
                    .Where(d => d != null && d != meal && d.IsIngestible)
                    .Where(d =>
                    {
                        ThingFilter fixedFilter = recipe.fixedIngredientFilter;
                        if (fixedFilter != null && !fixedFilter.Allows(d))
                        {
                            return false;
                        }
                        if (!slot.IsFixedIngredient)
                        {
                            ThingFilter defaultFilter = recipe.defaultIngredientFilter;
                            if (defaultFilter != null && !defaultFilter.Allows(d))
                            {
                                return false;
                            }
                        }
                        return kind == FoodKind.Any || FoodUtility.GetFoodKind(d) == kind;
                    })
                    .OrderBy(d => d.defName, StringComparer.Ordinal)
                    .ToArray();
                if (options.Length == 0)
                {
                    return null;
                }
                slots.Add(options);
            }
            return slots.Count > 0 ? slots : null;
        }
        /// <summary>
        /// 构建食物槽位标签
        /// </summary>
        /// <param name="recipe"></param>
        /// <returns></returns>
        internal static List<string> BuildMealSlotLabels(RecipeDef recipe)
        {
            List<string> labels = new List<string>();
            foreach (IngredientCount slot in recipe.ingredients)
            {
                if (slot == null || slot.filter == null || slot.GetBaseCount() <= 0f)
                {
                    continue;
                }
                labels.Add(slot.filter.Summary);
            }
            return labels;
        }
        /// <summary>
        /// 计算物品EMC
        /// </summary>
        /// <param name="thingDef"></param>
        /// <returns></returns>
        public static float CalculateValueToShow(ThingDef thingDef, float offset = 0)
        {
            //获取配方
            RecipeDef recipeDef = DefDatabase<RecipeDef>.AllDefs.FirstOrDefault(r => r.products.Any(p => p.thingDef == thingDef));
            float value = ResolveBaseCost(thingDef, recipeDef);

            value *= 1 - offset;
            return value;
        }
        private static float ResolveBaseCost(ThingDef thingDef, RecipeDef recipe)
        {
            float workAmount = recipe != null ? recipe.workAmount : 0f;
            if (!float.IsNaN(workAmount) && workAmount > 0f) return workAmount / 500f;
            float baseMarketValue = thingDef.BaseMarketValue;
            if (!float.IsNaN(baseMarketValue) && baseMarketValue > 0f) return baseMarketValue / 500f;
            return 0f;
        }
        public static float ResolveOffset(Hediff_RWrd_PowerRoot root, float mastery)
        {
            float crOffset = root.energy.AvailableCompleteRealm() > 1 ? Mathf.Min(9f, root.energy.AvailableCompleteRealm() - 1) : 0f;
            return (mastery / 200f) + (crOffset / 20f);
        }
        private void EnsureRecipeIndex()
        {
            if (recipeByProduct != null)
                return;

            recipeByProduct = new Dictionary<ThingDef, RecipeDef>();
            foreach (RecipeDef recipe in DefDatabase<RecipeDef>.AllDefs)
            {
                foreach (ThingDefCountClass product in recipe.products)
                {
                    if (!recipeByProduct.ContainsKey(product.thingDef))
                        recipeByProduct.Add(product.thingDef, recipe);
                }
            }
        }
        /// <summary>
        /// 基础消耗
        /// </summary>
        /// <param name="thingDef"></param>
        /// <returns></returns>
        private float BaseCost(ThingDef thingDef)
        {
            if (baseCostCache.TryGetValue(thingDef, out float cached))
                return cached;

            EnsureRecipeIndex();
            recipeByProduct.TryGetValue(thingDef, out RecipeDef recipe);
            float value = ResolveBaseCost(thingDef, recipe);

            baseCostCache[thingDef] = value;
            return value;
        }

        private float CostForDraw(ThingDef thingDef, float offset)
        {
            return BaseCost(thingDef) * (1f - offset);
        }
        private List<ThingDef> SortForDraw(List<ThingDef> source, Func<ThingDef, string> selector)
        {
            bool reuse = sortedSource != null
                && sortedCulture == CultureInfo.CurrentCulture
                && source.Count == sortedSource.Count;

            if (reuse)
            {
                for (int i = 0; i < source.Count; i++)
                {
                    if (source[i] != sortedSource[i] || selector(source[i]) != sortedLabels[i])
                    {
                        reuse = false;
                        break;
                    }
                }
            }

            if (reuse) return sortedDefs;

            sortedSource = new List<ThingDef>(source);
            sortedLabels = new string[source.Count];
            for (int i = 0; i < source.Count; i++) sortedLabels[i] = selector(source[i]);
            sortedCulture = CultureInfo.CurrentCulture;
            sortedDefs = source.OrderBy(selector).ToList();
            return sortedDefs;
        }
        private Dictionary<ThingDef, int> thingValues = new Dictionary<ThingDef, int>();
        private Dictionary<ThingDef, string> countBuffers = new Dictionary<ThingDef, string>();
        private Dictionary<ThingDef, RecipeDef> recipeByProduct;
        private Dictionary<ThingDef, float> baseCostCache;
        private List<ThingDef> sortedDefs;
        private List<ThingDef> sortedSource;
        private string[] sortedLabels;
        private CultureInfo sortedCulture;
    }
}
