using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Electromagnetic.Abilities
{
    public static class DamageSourceContext
    {
        [ThreadStatic] private static int projectileDepth;
        [ThreadStatic] private static int explosionDepth;

        public static bool IsRangedDamage(DamageInfo dinfo)
        {
            return projectileDepth > 0 || explosionDepth > 0;
        }

        public static void EnterProjectile()
        {
            projectileDepth++;
        }

        public static void ExitProjectile()
        {
            projectileDepth = Math.Max(0, projectileDepth - 1);
        }

        public static void EnterExplosion()
        {
            explosionDepth++;
        }

        public static void ExitExplosion()
        {
            explosionDepth = Math.Max(0, explosionDepth - 1);
        }
    }
}
