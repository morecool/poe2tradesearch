using System;
using System.IO;
using System.Linq;

namespace Poe2TradeSearch
{
    // 배포에 넣는 기본 데이터를 만든다. 시즌이 바뀌면 다시 만든다.
    // 1. 브라우저로 아래 주소 6개를 열어 {stats|items|static}.{KO|EN}.json으로 저장한다.
    //    https://poe.kakaogames.com/api/trade2/data/{stats|items|static}  (KO)
    //    https://www.pathofexile.com/api/trade2/data/{stats|items|static} (EN)
    // 2. dotnet run --project tools/default-data -- 저장한폴더 _POE_Data
    internal static class Program
    {
        private static int Main(string[] args)
        {
            if (args.Length != 2) { Console.Error.WriteLine("사용법: 저장한폴더 결과폴더"); return 1; }

            foreach (string[] kind in new[] { new[] { "stats", "Filters" }, new[] { "items", "Items" }, new[] { "static", "Static" } })
                foreach (string lang in new[] { "KO", "EN" })
                {
                    string source = Path.Combine(args[0], kind[0] + "." + lang + ".json");
                    PoeData data = Json.Deserialize<PoeData>(File.ReadAllText(source));
                    if (kind[0] == "stats") StatData.Prepare(data, lang == "KO");
                    data.Upddate = File.GetLastWriteTimeUtc(source).ToString("yyyy-MM-ddTHH:mm:ssZ");
                    File.WriteAllText(Path.Combine(args[1], kind[1] + lang + ".txt"), Json.Serialize<PoeData>(data));
                    Console.WriteLine(kind[1] + lang + ": " + data.Result.Sum(x => x.Entries?.Length ?? 0) + "개");
                }
            return 0;
        }
    }
}
