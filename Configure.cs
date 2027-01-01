using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;

namespace Poe2TradeSearch
{
    internal static partial class RS
    {
        internal static string PoeClass = "POEWindowClass";
        internal static string PoeCaption = "Path of Exile 2";

        internal static string[] TradeUrl = { "https://poe.kakaogames.com/trade2/search/poe2/", "https://www.pathofexile.com/trade2/search/poe2/" };
        internal static string[] TradeApi = { "https://poe.kakaogames.com/api/trade2/search/poe2/", "https://www.pathofexile.com/api/trade2/search/poe2/" };
        internal static string[] FetchApi = { "https://poe.kakaogames.com/api/trade2/fetch/", "https://www.pathofexile.com/api/trade2/fetch/" };
        internal static string[] ExchangeUrl = { "https://poe.kakaogames.com/trade2/exchange/poe2/", "https://www.pathofexile.com/trade2/exchange/poe2/" };
        internal static string[] ExchangeApi = { "https://poe.kakaogames.com/api/trade2/exchange/poe2/", "https://www.pathofexile.com/api/trade2/exchange/poe2/" };
        internal static string[] LeaguesApi = { "https://poe.kakaogames.com/api/trade2/data/leagues", "https://www.pathofexile.com/api/trade2/data/leagues" };

        internal static string DefaultLeague = "Conquerors of Wraeclast";
        internal static List<LeagueEntry> ActiveLeagues = new List<LeagueEntry>();

        internal static string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/136.0.0.0 Safari/537.36";

        internal static byte ServerLang = 0;
        internal static string ServerType = "";

        // 경로석 상단 속성(클립보드 표기 KO/EN) → 거래소 map_filters id.
        // 라벨은 거래소 fetch 응답 item.properties 이름 기준 (2026-10-21 KR/EN 실측). map_gold/map_experience는 매물이 없어 미확인.
        internal static Dictionary<string, string> lWaystoneProperty = new Dictionary<string, string>()
        {
            { "부활 횟수", "map_revives" }, { "Revives Available", "map_revives" },
            { "아이템 희귀도", "map_iir" }, { "Item Rarity", "map_iir" },
            { "무리 규모", "map_packsize" }, { "Pack Size", "map_packsize" },
            { "경로석 출현 확률", "map_bonus" }, { "Waystone Drop Chance", "map_bonus" },
            { "몬스터 효율", "map_magic_monsters" }, { "Monster Effectiveness", "map_magic_monsters" },
            { "몬스터 희귀도", "map_rare_monsters" }, { "Monster Rarity", "map_rare_monsters" }
        };
        // 클립보드 "아이템 종류"(공백 제거) → 거래소 category. "아이템 유형으로 검색"에서 사용.
        // 게임은 "양손 검", 거래소 필터는 "양손검"처럼 띄어쓰기가 달라 공백을 빼고 비교한다.
        /// <summary>
        /// 한국·글로벌 아이템 목록의 순서만으로는 짝을 정할 수 없는 베이스 (한글 이름 → 영문 이름).
        /// 젬 "고정"은 Pin과 Pinned의 번역이 같아 구분할 수 없으므로 넣지 않는다.
        /// </summary>
        internal static readonly Dictionary<string, string> lBaseNameEN = new Dictionary<string, string>()
        {
            { "요새 거대 방패", "Fortress Tower Shield" },
            { "룬벼림 요새 거대 방패", "Runeforged Fortress Tower Shield" },
            { "룬벼림 성벽 거대 방패", "Runeforged Rampart Tower Shield" },
            { "몸 풀린 석궁", "Flexed Crossbow" },
            { "가시투성이 부적", "Spiny Talisman" },
            { "핵심 조준 치명타", "Pinpoint Critical" }
        };

        internal static Dictionary<string, string> lItemClass = new Dictionary<string, string>()
        {
            { "클로", "weapon.claw" }, { "Claws", "weapon.claw" },
            { "단검", "weapon.dagger" }, { "Daggers", "weapon.dagger" },
            { "한손검", "weapon.onesword" }, { "OneHandSwords", "weapon.onesword" },
            { "한손도끼", "weapon.oneaxe" }, { "OneHandAxes", "weapon.oneaxe" },
            { "한손철퇴", "weapon.onemace" }, { "OneHandMaces", "weapon.onemace" },
            { "창", "weapon.spear" }, { "Spears", "weapon.spear" },
            { "도리깨", "weapon.flail" }, { "Flails", "weapon.flail" },
            { "양손검", "weapon.twosword" }, { "TwoHandSwords", "weapon.twosword" },
            { "양손도끼", "weapon.twoaxe" }, { "TwoHandAxes", "weapon.twoaxe" },
            { "양손철퇴", "weapon.twomace" }, { "TwoHandMaces", "weapon.twomace" },
            { "육척봉", "weapon.warstaff" }, { "Quarterstaves", "weapon.warstaff" },
            { "부적", "weapon.talisman" }, { "Talismans", "weapon.talisman" },
            { "활", "weapon.bow" }, { "Bows", "weapon.bow" },
            { "석궁", "weapon.crossbow" }, { "Crossbows", "weapon.crossbow" },
            { "마법봉", "weapon.wand" }, { "Wands", "weapon.wand" },
            { "셉터", "weapon.sceptre" }, { "Sceptres", "weapon.sceptre" },
            { "지팡이", "weapon.staff" }, { "Staves", "weapon.staff" },
            { "낚싯대", "weapon.rod" }, { "FishingRods", "weapon.rod" },
            { "덫", "weapon.trap" }, { "Traps", "weapon.trap" },
            { "투구", "armour.helmet" }, { "Helmets", "armour.helmet" },
            { "갑옷", "armour.chest" }, { "BodyArmours", "armour.chest" },
            { "장갑", "armour.gloves" }, { "Gloves", "armour.gloves" },
            { "장화", "armour.boots" }, { "Boots", "armour.boots" },
            { "화살통", "armour.quiver" }, { "Quivers", "armour.quiver" },
            { "방패", "armour.shield" }, { "Shields", "armour.shield" },
            { "거대방패", "armour.towershield" }, { "TowerShields", "armour.towershield" },
            { "타지", "armour.targe" }, { "Targes", "armour.targe" },
            { "문양방패", "armour.crestshield" }, { "CrestShields", "armour.crestshield" },
            { "집중구", "armour.focus" }, { "Foci", "armour.focus" },
            { "버클러", "armour.buckler" }, { "Bucklers", "armour.buckler" },
            { "목걸이", "accessory.amulet" }, { "Amulets", "accessory.amulet" },
            { "허리띠", "accessory.belt" }, { "Belts", "accessory.belt" },
            { "반지", "accessory.ring" }, { "Rings", "accessory.ring" }
        };
    }

    /// <summary>
    /// 저장 도중 앱이나 PC가 꺼져도 기존 파일이 깨지지 않도록, 임시 파일에 다 쓴 뒤 교체한다.
    /// </summary>
    internal static class SafeFile
    {
        private static readonly object sLock = new object();

        internal static void WriteAllText(string path, string text)
        {
            lock (sLock)
            {
                string tempPath = path + ".tmp";
                byte[] bom = System.Text.Encoding.UTF8.GetPreamble();
                byte[] body = System.Text.Encoding.UTF8.GetBytes(text);
                using (FileStream fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write))
                {
                    fs.Write(bom, 0, bom.Length);
                    fs.Write(body, 0, body.Length);
                    fs.Flush(true); // 교체 전에 디스크까지 기록
                }

                if (File.Exists(path)) File.Replace(tempPath, path, null);
                else File.Move(tempPath, path);
            }
        }
    }

    public partial class WinMain : Window
    {
        private ConfigData mConfigData;
        private ParserData mParserData;
        private ItemBaseName mItemBaseName;

        private PoeData[] mFilterData = new PoeData[2];
        private PoeData[] mItemsData = new PoeData[2];
        private PoeData[] mStaticData = new PoeData[2];

        // 옵션 줄 → 거래소 stat. 0 = 한국어, 1 = 영어. 데이터를 읽기 전에는 null.
        private StatMatcher[] mStatMatchers = new StatMatcher[2];
        // 어떤 옵션을 먼저 체크할지. 자료 파일이 없으면 null이고, 그때는 지정 목록에 있는 옵션을 체크한다.
        private readonly AutoCheck[] mAutoChecks = new AutoCheck[2];

        private bool mDisableClip = false;
        private bool mAdministrator = false;

        // 게임으로 돌아가거나 지정한 시간이 지나면 시세 창을 숨긴다 (Methods.cs의 HideTimer_Tick)
        private readonly AutoHide mAutoHide = new AutoHide();
        private readonly System.Diagnostics.Stopwatch mHideClock = System.Diagnostics.Stopwatch.StartNew();
        private System.Windows.Threading.DispatcherTimer mHideTimer;
        private int mOwnClick = -1;             // 우리 창이 마지막으로 받은 클릭의 번호 (MouseHook.LeftDownCount)
        private TimeSpan mOwnClickTime;

        private static int closeKeyCode = 0;

        private void SaveConfig()
        {
#if DEBUG
            string configPath = System.IO.Path.GetFullPath(@"..\..\") + "_POE_Data\\";
#else
            // 사용자 설정은 %APPDATA%\Poe2TradeSearch\ 에 저장 (Setting()과 동일 경로).
            string configPath = System.IO.Path.Combine(
                System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData),
                "Poe2TradeSearch") + "\\";
            System.IO.Directory.CreateDirectory(configPath);
#endif
            try
            {
                string json = Json.Serialize<ConfigData>(mConfigData);
                SafeFile.WriteAllText(configPath + "Config.txt", json);
            }
            catch (Exception ex)
            {
                MessageBox.Show(Application.Current.MainWindow, ex.Message, "설정 저장 실패");
            }
        }

        // 설정 파일이 깨졌으면 원본을 Config.bad.txt로 남기고 기본 설정으로 시작한다 (예전엔 켤 때마다 종료됐다).
        private ConfigData DeserializeConfig(string json, string configPath)
        {
            try
            {
                ConfigData config = Json.Deserialize<ConfigData>(json);
                if (config != null) return config;
            }
            catch (Exception ex) { AppLog.Write("[CONFIG] " + ex.Message + "\r\n"); }

            try { SafeFile.WriteAllText(configPath + "Config.bad.txt", json); }
            catch (Exception ex) { AppLog.Write("[CONFIG] 백업 실패: " + ex.Message + "\r\n"); }

            MessageBox.Show(Application.Current.MainWindow,
                "설정 파일이 손상되어 기본 설정으로 시작합니다.\n기존 파일은 Config.bad.txt로 보관했습니다.\n\n" + configPath, "설정 복구");
            return ConfigData.CreateDefault();
        }

        private bool Setting()
        {
#if DEBUG
            string path = System.IO.Path.GetFullPath(@"..\..\") + "_POE_Data\\";
            string configPath = path; // Debug에서는 동일 경로 사용
#else
            // 동봉 데이터(Parser/Filters 등)는 exe 옆 data\ 에서 읽는다.
            string path = System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) + "\\data\\";
            // 사용자 설정(Config.txt)은 앱 위치와 무관한 %APPDATA%\Poe2TradeSearch\ 에 둔다.
            string configPath = System.IO.Path.Combine(
                System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData),
                "Poe2TradeSearch") + "\\";
            System.IO.Directory.CreateDirectory(configPath);
#endif
            FileStream fs = null;
            try
            {
                if (!File.Exists(configPath + "Config.txt"))
                {
                    // 기존 사용자 마이그레이션: exe 옆 data\Config.txt 가 있으면 AppData로 복사.
                    if (configPath != path && File.Exists(path + "Config.txt"))
                    {
                        File.Copy(path + "Config.txt", configPath + "Config.txt", false);
                    }
                }

                if (!File.Exists(configPath + "Config.txt"))
                {
                    // 최초 실행: 완전한 기본 설정을 만들어 저장한다.
                    mConfigData = ConfigData.CreateDefault();
                    SaveConfig();
                }
                else
                {
                    fs = new FileStream(configPath + "Config.txt", FileMode.Open);
                    using (StreamReader reader = new StreamReader(fs))
                    {
                        fs = null;
                        string json = reader.ReadToEnd();
                        mConfigData = DeserializeConfig(json, configPath);
                    }
                }

                // 역직렬화 결과 방어: 핵심 멤버가 비어 있으면 기본값으로 보정.
                if (mConfigData == null) mConfigData = ConfigData.CreateDefault();
                if (mConfigData.Options == null) mConfigData.Options = ConfigData.CreateDefault().Options;
                if (mConfigData.Shortcuts == null) mConfigData.Shortcuts = ConfigData.CreateDefault().Shortcuts;
                if (mConfigData.Options.CustomCommands == null) mConfigData.Options.CustomCommands = ConfigData.CreateDefault().Options.CustomCommands;
                if (string.IsNullOrEmpty(mConfigData.Options.League)) mConfigData.Options.League = RS.DefaultLeague;

                if (mConfigData.Options.Migrate()) SaveConfig();

                if (mConfigData.Options.SearchPriceCount > 80)
                    mConfigData.Options.SearchPriceCount = 80;

                // 없어진 방식(3=항상 모두 선택)은 같은 옵션을 고르는 추천 순서로 잇는다.
                if (!Enum.IsDefined(typeof(AutoCheckMode), mConfigData.Options.AutoCheckMode))
                    mConfigData.Options.AutoCheckMode = (int)AutoCheckMode.Recommended;

                // 업데이트 오류시 Parser.txt가 지워질수 있어 존재여부 체크
                if (File.Exists(path + "Parser.txt"))
                {
                    fs = new FileStream(path + "Parser.txt", FileMode.Open);
                    using (StreamReader reader = new StreamReader(fs))
                    {
                        fs = null;
                        string json = reader.ReadToEnd();
                        mParserData = Json.Deserialize<ParserData>(json);
                    }
                }

                LoadAutoCheck(path + "AutoCheck.txt");
            }
            catch (Exception ex)
            {
                MessageBox.Show(Application.Current.MainWindow, ex.Message, "에러");
                return false;
            }
            finally
            {
                if (fs != null)
                    fs.Dispose();
            }

            return true;
        }

        private void LoadAutoCheck(string file)
        {
            try
            {
                AutoCheckData data = Json.Deserialize<AutoCheckData>(File.ReadAllText(file));
                for (int i = 0; i < mAutoChecks.Length; i++) mAutoChecks[i] = new AutoCheck(data, i);
            }
            catch (Exception ex) { AppLog.Write("[AUTOCHECK] " + ex.Message + "\r\n"); }
        }

        private bool LoadData(out string outString)
        {
#if DEBUG
            string path = System.IO.Path.GetFullPath(@"..\..\") + "_POE_Data\\";
#else
            string path = System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) + "\\data\\";
#endif
            outString = "";
            try
            {
                mFilterData = LoadDataPair(path, "Filters", FilterDataUpdate);
                mItemsData = LoadDataPair(path, "Items", ItemDataUpdate);
                mStaticData = LoadDataPair(path, "Static", StaticDataUpdate);
                BuildFilterIndex(0);
                BuildFilterIndex(1);
            }
            catch (Exception ex)
            {
                outString = ex.Message;
                AppLog.Write("[LOADDATA] " + ex + "\r\n");
                MessageBox.Show(Application.Current.MainWindow, ex.Message, "에러");
                return false;
            }
            return true;
        }

        // 파일이 없거나 깨져 있으면 함께 배포한 기본 데이터로 바로 시작한다. 최신 목록은 RefreshDataIfStale이 뒤에서 받는다.
        // 기본 데이터도 없으면 거래소에서 받을 때까지 기다린다.
        private PoeData[] LoadDataPair(string path, string prefix, Func<string, bool> download)
        {
            PoeData[] data = TryReadDataPair(path, prefix);
            if (data == null)
            {
                data = TryReadDataPair(path + "default\\", prefix);
                if (data != null) MarkDataStale(path, prefix);
            }
            if (data == null && download(path)) data = TryReadDataPair(path, prefix);
            if (data == null)
                throw new InvalidDataException("거래소 데이터(" + prefix + ")를 준비하지 못했습니다.\n네트워크 연결과 data 폴더의 쓰기 권한을 확인해주세요.");
            return data;
        }

        // 깨진 파일이 방금 받은 것이면 갱신 대상에서 빠지므로 오래된 것으로 표시한다.
        private static void MarkDataStale(string path, string prefix)
        {
            foreach (string file in new[] { path + prefix + "KO.txt", path + prefix + "EN.txt" })
            {
                try { if (File.Exists(file)) File.SetLastWriteTimeUtc(file, new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc)); }
                catch (Exception ex) { AppLog.Write("[LOADDATA] " + prefix + " 표시 실패: " + ex.Message + "\r\n"); }
            }
        }

        private PoeData[] TryReadDataPair(string path, string prefix)
        {
            if (!File.Exists(path + prefix + "KO.txt") || !File.Exists(path + prefix + "EN.txt")) return null;
            try
            {
                PoeData[] data = ReadDataPair(path, prefix);
                return Array.TrueForAll(data, x => x?.Result != null && x.Result.Length > 0) ? data : null;
            }
            catch (Exception ex)
            {
                AppLog.Write("[LOADDATA] " + prefix + " 읽기 실패: " + ex.Message + "\r\n");
                return null;
            }
        }

        // FiltersKO/EN 로드 직후 호출.
        private void BuildFilterIndex(int z)
        {
            mStatMatchers[z] = new StatMatcher(mFilterData[z]);
        }
    }
}
