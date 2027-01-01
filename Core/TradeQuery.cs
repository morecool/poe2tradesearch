using System;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;

namespace Poe2TradeSearch
{
    /// <summary>
    /// 거래소 검색 요청(JSON) 만들기. 화면 코드를 쓰지 않으므로 tests/에서 그대로 검사한다.
    /// 거래소는 조건마다 점수를 매기고 로그인하지 않은 요청은 100점까지만 받는다(2027-01-01 실측).
    /// 값이 없는 조건도 점수에 들어가므로, 쓰지 않는 조건은 null로 두어 아예 보내지 않는다.
    /// </summary>
    internal static class TradeQuery
    {
        internal const double NoValue = 99999; // 비어 있는 최소/최대 칸

        /// <summary>둘 다 비어 있으면 null (조건을 보내지 않음)</summary>
        internal static q_Min_And_Max Range(double min, double max)
        {
            return min == NoValue && max == NoValue ? null : new q_Min_And_Max { Min = min, Max = max };
        }

        /// <summary>
        /// 이름·베이스·종류 중 필요한 것만 남긴다. 베이스를 알면 종류는 정해지므로 둘 다 보내지 않는다.
        /// </summary>
        internal static void SetItem(q_Query query, string name, string type, string category, bool isUnique, bool byType)
        {
            string root = (category ?? "").Split('.')[0];
            query.Name = null;
            query.Type = null;
            query.Term = null;

            bool keepCategory = true;
            if (isUnique && !byType && !string.IsNullOrEmpty(name))
            {
                query.Name = name;
                query.Type = string.IsNullOrEmpty(type) ? null : type;
                keepCategory = query.Type == null;
            }
            else if (byType || root == "jewel" || string.IsNullOrEmpty(type)) { } // 종류로만 찾는다
            else if (root == "prophecy") query.Name = type;
            else if (category == "monster.sample") query.Term = type;
            else
            {
                query.Type = type;
                keepCategory = false;
            }

            bool hasCategory = !string.IsNullOrEmpty(category) && category != "any";
            query.Filters.Type.Filters.Category = keepCategory && hasCategory ? new q_Option { Option = category } : null;
        }

        /// <summary>
        /// 희귀도 조건. 이름으로 찾는 고유 아이템은 이름만으로 정해지므로 보내지 않는다(5점 절약). SetItem 다음에 부른다.
        /// </summary>
        internal static void SetRarity(q_Query query, string rarityId)
        {
            bool needless = string.IsNullOrEmpty(rarityId) || (rarityId == "unique" && query.Name != null);
            query.Filters.Type.Filters.Rarity = needless ? null : new q_Option { Option = rarityId };
        }

        /// <summary>
        /// 아이템을 복사했을 때 희귀도를 "모두"로 둘지. 희귀 장비와 주얼은 옵션으로 찾으므로 희귀도를 빼도 결과가 같다.
        /// 미확인 아이템과 경로석 등은 옵션 없이 찾을 수 있어 희귀도가 필요하다.
        /// </summary>
        internal static bool IsAnyRarityByDefault(string rarityId, string rootCategory, bool isUnidentified)
        {
            return rarityId == "rare" && !isUnidentified
                && (rootCategory == "weapon" || rootCategory == "armour" || rootCategory == "accessory" || rootCategory == "jewel");
        }

        internal const int ScoreLimit = 100; // 로그인하지 않은 요청의 한도

        /// <summary>
        /// 거래소가 매기는 점수의 예상치. 2027-01-01 실측: 기본 15, 조건 종류마다 5, 조건마다 5, 옵션 묶음(and/count)마다 10.
        /// 꺼진(disabled) 조건과 매물 가격 조건은 0점이다.
        /// </summary>
        internal static int EstimateScore(JsonData data)
        {
            q_Query query = data.Query;
            int score = 15;
            if (query.Name != null) score += 5;
            if (query.Type != null) score += 5;
            if (query.Term != null) score += 5;

            foreach (q_Stats group in query.Stats ?? new q_Stats[0])
                score += 10 + 5 * Array.FindAll(group.Filters ?? new q_Stats_filters[0], f => !f.Disabled).Length;

            q_Filters filters = query.Filters;
            score += 5 + Count(filters.Type.Filters.Category, filters.Type.Filters.Rarity, filters.Type.Filters.Quality);
            if (filters.Trade != null && !filters.Trade.Disabled) score += 10;
            if (filters.Misc != null)
                score += 5 + Count(filters.Misc.Filters.Ilvl, filters.Misc.Filters.Gem_level, filters.Misc.Filters.Corrupted, filters.Misc.Filters.Identified);
            if (filters.Equipment != null)
            {
                q_Equipment_filters_filters equip = filters.Equipment.Filters;
                score += 5 + Count(equip.RuneSockets, equip.Pdps, equip.Edps, equip.Dps, equip.Armour, equip.Evasion, equip.EnergyShield, equip.Block, equip.Critical, equip.Spirit);
            }
            if (filters.Map != null)
            {
                q_Map_filters_filters map = filters.Map.Filters;
                score += 5 + Count(map.Tier, map.Revives, map.Iir, map.Packsize, map.Bonus, map.MagicMonsters, map.RareMonsters);
            }
            if (filters.Req != null) score += 5 + Count(filters.Req.Filters.Level);
            return score;
        }

        private static int Count(params object[] conditions)
        {
            return 5 * Array.FindAll(conditions, c => c != null).Length;
        }

        /// <summary>
        /// 같은 조건을 거래소 사이트에서 여는 주소. 로그인한 브라우저는 조건을 더 많이 쓸 수 있다.
        /// 주소가 약 2,000자를 넘으면 윈도우가 열지 못하므로 결과에 영향이 없는 부분을 뺀다.
        /// </summary>
        internal static string BrowserUrl(string searchUrl, string json)
        {
            json = Regex.Replace(json, @"\{""disabled"":true,""id"":""[^""]*"",""value"":\{[^}]*\}\},?", "");
            json = json.Replace(",]", "]").Replace("\"disabled\":false,", "").Replace(",\"disabled\":false", "");
            return searchUrl + "?q=" + Uri.EscapeDataString(json).Replace("%3A", ":").Replace("%2C", ",");
        }

        internal static string ToJson(JsonData data)
        {
            return Json.Serialize<JsonData>(data)
                .Replace("{\"max\":99999,\"min\":99999}", "{}").Replace("{\"max\":99999,", "{").Replace(",\"min\":99999}", "}");
        }
    }

    [DataContract]
    internal class q_Option
    {
        [DataMember(Name = "option")]
        internal string Option;
    }

    [DataContract]
    internal class q_Min_And_Max
    {
        [DataMember(Name = "min")]
        internal double Min;

        [DataMember(Name = "max")]
        internal double Max;
    }

    [DataContract]
    internal class q_Type_filters_filters
    {
        [DataMember(Name = "category", EmitDefaultValue = false)]
        internal q_Option Category = null;

        [DataMember(Name = "rarity", EmitDefaultValue = false)]
        internal q_Option Rarity = null;

        [DataMember(Name = "quality", EmitDefaultValue = false)]
        internal q_Min_And_Max Quality = null;
    }

    [DataContract]
    internal class q_Type_filters
    {
        [DataMember(Name = "filters")]
        internal q_Type_filters_filters Filters = new q_Type_filters_filters();
    }

    [DataContract]
    internal class q_Equipment_filters_filters
    {
        [DataMember(Name = "rune_sockets", EmitDefaultValue = false)]
        internal q_Min_And_Max RuneSockets = null;
        [DataMember(Name = "pdps", EmitDefaultValue = false)]
        internal q_Min_And_Max Pdps = null;
        [DataMember(Name = "edps", EmitDefaultValue = false)]
        internal q_Min_And_Max Edps = null;
        [DataMember(Name = "dps", EmitDefaultValue = false)]
        internal q_Min_And_Max Dps = null;
        [DataMember(Name = "ar", EmitDefaultValue = false)]
        internal q_Min_And_Max Armour = null;
        [DataMember(Name = "ev", EmitDefaultValue = false)]
        internal q_Min_And_Max Evasion = null;
        [DataMember(Name = "es", EmitDefaultValue = false)]
        internal q_Min_And_Max EnergyShield = null;
        [DataMember(Name = "block", EmitDefaultValue = false)]
        internal q_Min_And_Max Block = null;
        [DataMember(Name = "crit", EmitDefaultValue = false)]
        internal q_Min_And_Max Critical = null;
        [DataMember(Name = "spirit", EmitDefaultValue = false)]
        internal q_Min_And_Max Spirit = null;

        // id = pdps / edps / dps 또는 FinalStat의 id
        internal void Set(string id, q_Min_And_Max value)
        {
            switch (id)
            {
                case "pdps": Pdps = value; break;
                case "edps": Edps = value; break;
                case "dps": Dps = value; break;
                case FinalStat.Armour: Armour = value; break;
                case FinalStat.Evasion: Evasion = value; break;
                case FinalStat.EnergyShield: EnergyShield = value; break;
                case FinalStat.Block: Block = value; break;
                case FinalStat.Critical: Critical = value; break;
                case FinalStat.Spirit: Spirit = value; break;
            }
        }
    }

    [DataContract]
    internal class q_Equipment_filters
    {
        [DataMember(Name = "disabled")]
        internal bool Disabled = false;

        [DataMember(Name = "filters")]
        internal q_Equipment_filters_filters Filters = new q_Equipment_filters_filters();
    }

    [DataContract]
    internal class q_Misc_filters_filters
    {
        [DataMember(Name = "ilvl", EmitDefaultValue = false)]
        internal q_Min_And_Max Ilvl = null;

        [DataMember(Name = "gem_level", EmitDefaultValue = false)]
        internal q_Min_And_Max Gem_level = null;

        [DataMember(Name = "corrupted", EmitDefaultValue = false)]
        internal q_Option Corrupted = null;

        [DataMember(Name = "identified", EmitDefaultValue = false)]
        internal q_Option Identified = null;
    }

    [DataContract]
    internal class q_Misc_filters
    {
        [DataMember(Name = "disabled")]
        internal bool Disabled = false;

        [DataMember(Name = "filters")]
        internal q_Misc_filters_filters Filters = new q_Misc_filters_filters();
    }

    [DataContract]
    internal class q_Map_filters_filters
    {
        [DataMember(Name = "map_tier", EmitDefaultValue = false)]
        internal q_Min_And_Max Tier = null;
        [DataMember(Name = "map_revives", EmitDefaultValue = false)]
        internal q_Min_And_Max Revives = null;
        [DataMember(Name = "map_iir", EmitDefaultValue = false)]
        internal q_Min_And_Max Iir = null;
        [DataMember(Name = "map_packsize", EmitDefaultValue = false)]
        internal q_Min_And_Max Packsize = null;
        [DataMember(Name = "map_bonus", EmitDefaultValue = false)]
        internal q_Min_And_Max Bonus = null;
        [DataMember(Name = "map_magic_monsters", EmitDefaultValue = false)]
        internal q_Min_And_Max MagicMonsters = null;
        [DataMember(Name = "map_rare_monsters", EmitDefaultValue = false)]
        internal q_Min_And_Max RareMonsters = null;

        // id = RS.lWaystoneProperty 값 (map_iir 등)
        internal void Set(string id, q_Min_And_Max value)
        {
            switch (id)
            {
                case "map_revives": Revives = value; break;
                case "map_iir": Iir = value; break;
                case "map_packsize": Packsize = value; break;
                case "map_bonus": Bonus = value; break;
                case "map_magic_monsters": MagicMonsters = value; break;
                case "map_rare_monsters": RareMonsters = value; break;
            }
        }
    }

    [DataContract]
    internal class q_Map_filters
    {
        [DataMember(Name = "disabled")]
        internal bool Disabled = false;

        [DataMember(Name = "filters")]
        internal q_Map_filters_filters Filters = new q_Map_filters_filters();
    }

    [DataContract]
    internal class q_Trade_filters_filters
    {
        [DataMember(Name = "indexed")]
        internal q_Option Indexed = new q_Option();

        [DataMember(Name = "price", EmitDefaultValue = false)]
        internal q_Min_And_Max Price = null;
    }

    [DataContract]
    internal class q_Trade_filters
    {
        [DataMember(Name = "disabled")]
        internal bool Disabled = false;

        [DataMember(Name = "filters")]
        internal q_Trade_filters_filters Filters = new q_Trade_filters_filters();
    }

    [DataContract]
    internal class q_Filters
    {
        [DataMember(Name = "type_filters", EmitDefaultValue = false)]
        internal q_Type_filters Type = new q_Type_filters();

        [DataMember(Name = "equipment_filters", EmitDefaultValue = false)]
        internal q_Equipment_filters Equipment = null;

        [DataMember(Name = "map_filters", EmitDefaultValue = false)]
        internal q_Map_filters Map = null;

        [DataMember(Name = "misc_filters", EmitDefaultValue = false)]
        internal q_Misc_filters Misc = null;

        [DataMember(Name = "trade_filters", EmitDefaultValue = false)]
        internal q_Trade_filters Trade = new q_Trade_filters();

        [DataMember(Name = "weapon_filters", EmitDefaultValue = false)]
        internal q_Disabled_filters Weapon = null;
        [DataMember(Name = "armour_filters", EmitDefaultValue = false)]
        internal q_Disabled_filters Armour = null;
        [DataMember(Name = "req_filters", EmitDefaultValue = false)]
        internal q_Req_filters Req = null;
    }

    [DataContract]
    internal class q_Req_filters_filters
    {
        [DataMember(Name = "lvl", EmitDefaultValue = false)]
        internal q_Min_And_Max Level = null;
    }

    [DataContract]
    internal class q_Req_filters
    {
        [DataMember(Name = "disabled")]
        internal bool Disabled = false;

        [DataMember(Name = "filters")]
        internal q_Req_filters_filters Filters = new q_Req_filters_filters();
    }

    [DataContract]
    internal class q_Disabled_filters
    {
        [DataMember(Name = "disabled")]
        internal bool Disabled = true;
    }

    [DataContract]
    internal class q_Stats_filters
    {
        [DataMember(Name = "id")]
        internal string Id;

        [DataMember(Name = "value")]
        internal q_Min_And_Max Value;

        [DataMember(Name = "disabled")]
        internal bool Disabled;
    }

    [DataContract]
    internal class q_Stats
    {
        [DataMember(Name = "type")]
        internal string Type;

        [DataMember(Name = "filters")]
        internal q_Stats_filters[] Filters;

        // type이 "count"일 때만 사용 (Filters 중 Min개 이상 일치). "and" 그룹은 null로 두어 직렬화에서 뺀다.
        [DataMember(Name = "value", EmitDefaultValue = false)]
        internal q_Min_And_Max Value;
    }

    [DataContract]
    internal class q_Sort
    {
        [DataMember(Name = "price")]
        internal string Price;
    }

    [DataContract]
    internal class q_Query
    {
        [DataMember(Name = "status", Order = 0)]
        internal q_Option Status = new q_Option();

        [DataMember(Name = "name", EmitDefaultValue = false)]
        internal string Name;

        [DataMember(Name = "type", EmitDefaultValue = false)]
        internal string Type;

        [DataMember(Name = "term", EmitDefaultValue = false)]
        internal string Term;

        [DataMember(Name = "stats")]
        internal q_Stats[] Stats;

        [DataMember(Name = "filters")]
        internal q_Filters Filters = new q_Filters();
    }

    [DataContract]
    internal class JsonData
    {
        [DataMember(Name = "query")]
        internal q_Query Query;

        [DataMember(Name = "sort")]
        internal q_Sort Sort = new q_Sort();
    }
}
