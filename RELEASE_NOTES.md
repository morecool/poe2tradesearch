원본 [cheonmux/poe2tradesearch](https://github.com/cheonmux/poe2tradesearch) v0.5.23을 바탕으로 개인이 고쳐 쓰는 포크입니다. 원본 개발자가 배포하는 버전이 아닙니다.

## 달라진 점
- **복사했을 때 시세 창의 일부만 나타나는 문제를 줄였습니다.** 창을 띄운 직후와 검색 결과가 나온 직후에 창 전체를 다시 그립니다. 게임과 그래픽카드를 함께 쓰지 않도록 시세 창은 CPU로 그립니다.
- **모니터마다 배율이 달라도 글자가 흐려지지 않습니다.** 창이 있는 모니터의 배율에 맞춰 그리고, 다른 모니터로 옮기면 크기를 다시 맞춥니다.
  - 저장된 창 위치의 형식이 바뀌어, 처음 실행할 때 위치가 조금 달라질 수 있습니다. 한 번 옮겨 두면 그대로 기억합니다.

## 설치
`Poe2TradeSearch.zip`의 압축을 풀고 `Poe2TradeSearch.exe`를 실행하세요. 쓰던 버전이 있으면 종료한 뒤 `data` 폴더까지 덮어쓰면 됩니다. 설정은 유지됩니다.

옵션 등급과 가중치 자료(`data/AutoCheck.txt`)는 [poe2db.tw](https://poe2db.tw)에서 가져왔으며 [CC BY-NC-SA 3.0](https://creativecommons.org/licenses/by-nc-sa/3.0/)을 따릅니다.

[v0.5.23.11과 비교](https://github.com/morecool/poe2tradesearch/compare/v0.5.23.11...v0.5.23.12)
