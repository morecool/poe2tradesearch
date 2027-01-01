using System.Collections.Generic;

namespace Poe2TradeSearch
{
    /// <summary>아이템의 옵션 한 줄이 가진 값</summary>
    internal sealed class ItemMod
    {
        internal string Stat = "";      // "stat_3372524247"
        internal double Value;
        internal bool IsHidden;         // 고정·룬처럼 총합에는 들어가지만 그 옵션으로 검색하지 않는 줄
        internal int Row = -1;          // 화면의 몇 번째 줄인지. 화면에 없으면 -1
    }

    /// <summary>
    /// 거래소의 유사(pseudo) 총합. 고정·비고정·분열·훼손·룬을 모두 더한 값이다. "결속됨" 효과는 들어가지 않는다.
    /// 2027-01-01에 매물 24개의 총합 54개와 맞춰 확인했다. 생명력에는 힘의 2배, 마나에는 지능의 2배가 더해진다.
    /// </summary>
    internal static class PseudoTotal
    {
        // 원소 저항과 카오스 저항은 가치가 달라 따로 합산한다.
        internal const string Elemental = "pseudo_total_elemental_resistance";
        internal const string Chaotic = "pseudo_total_chaos_resistance";
        internal static readonly string[] Resistances = { Elemental, Chaotic };

        private const string Fire = "stat_3372524247", Cold = "stat_4220027924", Lightning = "stat_1671376347", Chaos = "stat_2923486259",
            FireCold = "stat_2915988346", ColdLightning = "stat_4277795662", FireLightning = "stat_3441501978",
            FireChaos = "stat_378817135", ColdChaos = "stat_3393628375", LightningChaos = "stat_3465022881", AllElemental = "stat_2901986750",
            Strength = "stat_4080418644", Dexterity = "stat_3261801346", Intelligence = "stat_328541901", AllAttributes = "stat_1379411836",
            StrDex = "stat_538848803", StrInt = "stat_1535626285", DexInt = "stat_2300185227";

        // 총합 → (옵션, 배수)
        private static readonly Dictionary<string, Dictionary<string, int>> sWeights = new Dictionary<string, Dictionary<string, int>>()
        {
            { Elemental, new Dictionary<string, int>() {
                { Fire, 1 }, { Cold, 1 }, { Lightning, 1 }, { AllElemental, 3 },
                { FireCold, 2 }, { ColdLightning, 2 }, { FireLightning, 2 }, { FireChaos, 1 }, { ColdChaos, 1 }, { LightningChaos, 1 } } },
            { "pseudo_total_fire_resistance", new Dictionary<string, int>() { { Fire, 1 }, { FireCold, 1 }, { FireLightning, 1 }, { FireChaos, 1 }, { AllElemental, 1 } } },
            { "pseudo_total_cold_resistance", new Dictionary<string, int>() { { Cold, 1 }, { FireCold, 1 }, { ColdLightning, 1 }, { ColdChaos, 1 }, { AllElemental, 1 } } },
            { "pseudo_total_lightning_resistance", new Dictionary<string, int>() { { Lightning, 1 }, { ColdLightning, 1 }, { FireLightning, 1 }, { LightningChaos, 1 }, { AllElemental, 1 } } },
            { Chaotic, new Dictionary<string, int>() { { Chaos, 1 }, { FireChaos, 1 }, { ColdChaos, 1 }, { LightningChaos, 1 } } },
            { "pseudo_total_life", new Dictionary<string, int>() { { "stat_3299347043", 1 }, { Strength, 2 }, { StrDex, 2 }, { StrInt, 2 }, { AllAttributes, 2 } } },
            { "pseudo_total_mana", new Dictionary<string, int>() { { "stat_1050105434", 1 }, { Intelligence, 2 }, { StrInt, 2 }, { DexInt, 2 }, { AllAttributes, 2 } } },
            { "pseudo_total_strength", new Dictionary<string, int>() { { Strength, 1 }, { StrDex, 1 }, { StrInt, 1 }, { AllAttributes, 1 } } },
            { "pseudo_total_dexterity", new Dictionary<string, int>() { { Dexterity, 1 }, { StrDex, 1 }, { DexInt, 1 }, { AllAttributes, 1 } } },
            { "pseudo_total_intelligence", new Dictionary<string, int>() { { Intelligence, 1 }, { StrInt, 1 }, { DexInt, 1 }, { AllAttributes, 1 } } },
        };

        /// <summary>옵션 값이 이 총합에 몇 배로 들어가는지. 들어가지 않으면 0.</summary>
        internal static int Weight(string pseudo, string stat)
        {
            return sWeights.TryGetValue(pseudo ?? "", out Dictionary<string, int> stats) && stats.TryGetValue(stat ?? "", out int weight) ? weight : 0;
        }

        /// <summary>
        /// 총합 조건으로 검색하는 줄(rows)의 값에 더 얹어야 할 값. 고정·룬과, 다른 옵션에서 오는 값(힘 → 생명력)이다.
        /// 사용자가 체크를 끈 같은 옵션은 더하지 않는다.
        /// </summary>
        internal static double Extra(string pseudo, IEnumerable<ItemMod> mods, ICollection<int> rows)
        {
            double sum = 0;
            foreach (ItemMod mod in mods)
            {
                if (mod.Row >= 0 && rows.Contains(mod.Row)) continue;
                if (mod.IsHidden || !IsOwn(pseudo, mod.Stat)) sum += mod.Value * Weight(pseudo, mod.Stat);
            }
            return sum;
        }

        // 이 옵션 줄이 바로 그 총합으로 검색할 수 있는 줄인지
        private static bool IsOwn(string pseudo, string stat)
        {
            if (pseudo == Elemental || pseudo == Chaotic) return Weight(pseudo, stat) > 0;
            return RS.lPseudo.TryGetValue(stat, out string own) && own == pseudo;
        }
    }
}
