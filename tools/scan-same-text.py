#!/usr/bin/env python3
"""문구가 같은 옵션 ID마다 종류별 매물 수를 조회한다 (Core/StatTables.cs의 lAbsentStat을 고칠 때 쓴다).

사용법: python3 scan-same-text.py "리그 영문 이름" ["옵션 문구" ...]
  문구를 안 주면 문구가 겹치는 일반 옵션을 모두 조회한다. 거래소 요청 제한에 맞춰 천천히 돌아 오래 걸린다.
  매물 수는 100,000에서 멈춘다. 0인 ID만 그 종류에서 뺄 수 있다.
"""
import collections, json, sys, time, urllib.error, urllib.parse, urllib.request

API = "https://poe.kakaogames.com/api/trade2/"
AGENT = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/136.0.0.0 Safari/537.36"
CATEGORIES = [None, "weapon", "armour", "armour.quiver", "accessory", "jewel"]


def call(path, body=None):
    headers = {"User-Agent": AGENT, "Accept": "application/json", "Content-Type": "application/json"}
    request = urllib.request.Request(API + path, json.dumps(body).encode() if body else None, headers)
    with urllib.request.urlopen(request, timeout=20) as response:
        return json.load(response), response.headers


def count(league, stat, category):
    filters = {"type_filters": {"filters": {"category": {"option": category}}}} if category else {}
    query = {"query": {"status": {"option": "any"}, "stats": [{"type": "and", "filters": [{"id": stat}]}], "filters": filters},
             "sort": {"price": "asc"}}
    while True:
        try:
            result, headers = call("search/poe2/" + urllib.parse.quote(league), query)
            break
        except urllib.error.HTTPError as error:
            if error.code != 429:
                raise
            time.sleep(int(error.headers.get("Retry-After") or 60) + 1)
    # 상태 형식은 "횟수:기간(초):차단(초)". 앱에서도 검색할 수 있게 한도(5분 30회, 6시간 300회)보다 여유를 둔다.
    used = {int(p.split(":")[1]): int(p.split(":")[0]) for p in headers.get("X-Rate-Limit-Ip-State", "").split(",") if p}
    if used.get(21600, 0) >= 235:
        sys.exit("6시간 요청 한도에 가까워 멈춥니다. 나머지는 몇 시간 뒤에 문구를 지정해 조회하세요.")
    time.sleep(40 if used.get(300, 0) >= 20 else 16)
    return result["total"]


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    league, wanted = sys.argv[1], set(sys.argv[2:])
    groups = collections.defaultdict(list)
    for group in call("data/stats")[0]["result"]:
        for entry in group["entries"]:
            if entry["type"] == "explicit" and entry["id"] not in groups[entry["text"]]:
                groups[entry["text"]].append(entry["id"])
    for text, ids in groups.items():
        if len(ids) < 2 or (wanted and text not in wanted):
            continue
        print(text.replace("\n", " / "), flush=True)
        for stat in ids:
            total = count(league, stat, None)
            parts = ["전체 %d" % total]
            if total:
                parts += ["%s %d" % (c, count(league, stat, c)) for c in CATEGORIES[1:]]
            print("  %s: %s" % (stat, ", ".join(parts)), flush=True)


if __name__ == "__main__":
    main()
