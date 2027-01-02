원본 [cheonmux/poe2tradesearch](https://github.com/cheonmux/poe2tradesearch) v0.5.23을 바탕으로 개인이 고쳐 쓰는 포크입니다. 원본 개발자가 배포하는 버전이 아닙니다.

## 달라진 점
- **자주 검색해도 거래소에 차단되는 일을 줄였습니다.** 거래소 규칙(5분에 검색 30번 등)을 넘지 않게 요청 간격을 미리 늘립니다. 기다리는 동안에는 `요청 속도 조절 중 — 8초 대기`처럼 보여 줍니다.
  - `거래소에서 찾기` 버튼도 같은 간격을 지킵니다.
  - 거래소는 6시간에 300번까지만 검색을 받습니다. 거의 다 쓰면 몇 분에 한 번으로 느려집니다.
  - 프로그램을 다시 켜도 지금까지 보낸 횟수를 기억합니다.
  - 브라우저로 거래소를 함께 쓰면 그 횟수도 합산될 수 있어, 차단을 완전히 막지는 못합니다.

## 설치
`Poe2TradeSearch.zip`의 압축을 풀고 `Poe2TradeSearch.exe`를 실행하세요. 쓰던 버전이 있으면 종료한 뒤 `data` 폴더까지 덮어쓰면 됩니다. 설정은 유지됩니다.

옵션 등급과 가중치 자료(`data/AutoCheck.txt`)는 [poe2db.tw](https://poe2db.tw)에서 가져왔으며 [CC BY-NC-SA 3.0](https://creativecommons.org/licenses/by-nc-sa/3.0/)을 따릅니다.

[v0.5.23.9와 비교](https://github.com/morecool/poe2tradesearch/compare/v0.5.23.9...v0.5.23.10)
