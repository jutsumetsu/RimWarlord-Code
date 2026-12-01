using Electromagnetic.Core;
using Electromagnetic.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.GameComponents
{
    public enum EnvironmentStage
    {
        Classic,
        Antigravity,
        Atomic,
        Final
    }
    public enum EnvironmentCategory
    {
        Growth,
        Imbalance
    }
    public class GameComponent_ElectromagneticEnvironment : GameComponent
    {
        public EnvironmentCategory category = EnvironmentCategory.Growth;
        public EnvironmentStage stage = EnvironmentStage.Classic;
        public GameComponent_ElectromagneticEnvironment(Game game)
        {
        }
        public override void FinalizeInit()
        {
            base.FinalizeInit();
            AtomSplitInitialize();
        }
        private void AtomSplitInitialize()
        {
            PowerRootUtillity.spawnableThings = Dialog_SelectThings.AllThingsDefs.ToList();
        }
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look<EnvironmentCategory>(ref category, "category", EnvironmentCategory.Growth);
            Scribe_Values.Look<EnvironmentStage>(ref stage, "stage", EnvironmentStage.Classic);
        }
    }
}
