using System.Collections.Generic;
using System.Linq;

namespace Poe2TradeSearch
{
    // 옵션(stat) 판별에 쓰는 표. 게임 패치로 옵션이 바뀌면 주로 여기를 고친다.
    internal static partial class RS
    {
        internal static Dictionary<string, string> lFilterType = new Dictionary<string, string>()
        {
            { "pseudo", "유사"}, { "explicit", "비고정"}, { "implicit", "고정"}, { "fractured", "분열된"},
            { "enchant", "인챈트"},  { "crafted", "제작된"}, { "rune", "증강물"}, { "desecrated", "훼손된"}, { "sanctum", "성역"},
            { "veiled", "장막"}, { "monster", "야수"}, { "delve", "탐광"}, { "skill", "스킬"}
        };

        internal static Dictionary<string, bool> lDefaultPosition = new Dictionary<string, bool>();

        /// <summary>
        /// 게임 문구는 같은데 서판 종류·희귀도에 따라 거래소 ID가 갈리는 옵션 쌍. 검색할 때 "둘 중 하나"로 묶는다.
        /// 숫자만 다른 옵션을 자동으로 묶으면 안 된다: "추가 균열 1개"와 "추가 균열 3개"는 서로 다른 옵션이다.
        /// </summary>
        internal static readonly Dictionary<string, string> lLinkedStat = new Dictionary<string, string>()
        {
            { "stat_3490187949", "stat_1070816711" }, { "stat_1070816711", "stat_3490187949" }, // 지도에 심연 #개 / 1개 추가 등장
            { "stat_3240183538", "stat_3040603554" }, { "stat_3040603554", "stat_3240183538" }, // 지도에 금고 #개 / 1개 추가 등장
            { "stat_358129101", "stat_775597083" }, { "stat_775597083", "stat_358129101" }      // 지도에 아즈메리 혼백 #개 / 1개 추가 등장
        };

        private static readonly string[] sArmourExceptQuiver = { "armour.helmet", "armour.chest", "armour.gloves", "armour.boots",
            "armour.shield", "armour.towershield", "armour.targe", "armour.crestshield", "armour.focus", "armour.buckler" };

        /// <summary>
        /// 문구가 같은 옵션 중, 해당 종류의 아이템에는 매물이 하나도 없는 ID (옵션 ID → 아이템 종류, ""은 모든 종류).
        /// 묶음 검색은 점수가 비싸서(20~25점, 하나만 보내면 5점) 이 ID를 빼고 보낸다.
        /// 2027-01-01 한국 거래소 전수 조회. 패치로 옵션이 바뀌면 tools/scan-same-text.py로 다시 확인한다.
        /// </summary>
        internal static readonly Dictionary<string, string[]> lAbsentStat = new Dictionary<string, string[]>()
        {
            { "stat_587431675",  new[] { "weapon" } },                            // 치명타 확률 #% 증가 (전체)
            { "stat_2375316951", new[] { "armour", "accessory" } },               // 치명타 확률 #% 증가 (무기)
            { "stat_2557965901", new[] { "weapon" } },                            // 생명력으로 흡수 (전체)
            { "stat_55876295",   new[] { "armour", "accessory" } },               // 생명력으로 흡수 (무기)
            { "stat_707457662",  new[] { "weapon", "armour.quiver" } },           // 마나로 흡수 (전체)
            { "stat_669069897",  sArmourExceptQuiver.Concat(new[] { "accessory" }).ToArray() }, // 마나로 흡수 (무기, 화살통)
            { "stat_2897413282", new[] { "armour", "accessory" } },               // 모든 능력치 #
            { "stat_2704225257", new[] { "" } },                                  // 정신력 #
            { "stat_3984865854", new[] { "armour", "accessory" } },               // 정신력 #% 증가 (셉터)
            { "stat_1416406066", new[] { "weapon" } },                            // 정신력 #% 증가 (전체)
            { "stat_2886964002", new[] { "armour", "weapon.wand" } },             // 주문 피해 #% 증폭
            { "stat_586295982",  new[] { "armour" } },                            // 주문 피해 #% 증폭
            { "stat_3217704906", new[] { "weapon" } },                            // 주문 피해 #% 증폭 (방어구)
            { "stat_326965591",  new[] { "" } },                                  // 철의 반사신경
            { "stat_1174954559", new[] { "" } },                                  // 환영 안개가 #초 추가로 지속
            { "stat_2625554454", new[] { "" } }                                   // 무작위 비-피해 성소 버프
        };

        internal static Dictionary<string, bool> lDisable = new Dictionary<string, bool>()
        {
            { "stat_57434274", true}, { "stat_3666934677", true}
        };

        internal static Dictionary<string, byte> lParticular = new Dictionary<string, byte>()
        {
            { "stat_210067635", 1}, { "stat_691932474", 1}, { "stat_3885634897", 1}, { "stat_2223678961", 1},
            { "stat_1940865751", 1}, { "stat_3336890334", 1}, { "stat_709508406", 1}, { "stat_1037193709", 1}, { "stat_821021828", 1 },
            { "stat_55876295", 1 }, { "stat_1574531783", 1 },
            { "stat_4052037485", 2}, { "stat_4015621042", 2}, { "stat_124859000", 2}, { "stat_53045048", 2},
            { "stat_1062208444", 2}, { "stat_3484657501", 2}, { "stat_3321629045", 2}, { "stat_1999113824", 2}, { "stat_2451402625", 2}, { "stat_3523867985", 2 },
            { "stat_2481353198", 2 }
        };

        internal static Dictionary<string, bool> lResistance = new Dictionary<string, bool>()
        {
            { "stat_4220027924", true }, { "stat_3372524247", true }, { "stat_1671376347", true }, { "stat_2923486259", true },
            { "stat_2915988346", true }, { "stat_4277795662", true }, { "stat_3441501978", true }
        };

        internal static Dictionary<string, string> lPseudo = new Dictionary<string, string>()
        {
            // POE2에 실제로 존재하는 pseudo stat만 등록
            { "stat_4220027924", "pseudo_total_cold_resistance" }, { "stat_3372524247", "pseudo_total_fire_resistance" }, { "stat_1671376347", "pseudo_total_lightning_resistance" }, { "stat_2923486259", "pseudo_total_chaos_resistance" },
            { "stat_3299347043", "pseudo_total_life" }, { "stat_1050105434", "pseudo_total_mana" }, { "stat_3489782002", "pseudo_total_energy_shield" }, { "stat_2482852589", "pseudo_increased_energy_shield" },
            { "stat_4080418644", "pseudo_total_strength" }, { "stat_3261801346", "pseudo_total_dexterity" }, { "stat_328541901", "pseudo_total_intelligence" },
            { "stat_2250533757", "pseudo_increased_movement_speed" }
        };
    }
}
