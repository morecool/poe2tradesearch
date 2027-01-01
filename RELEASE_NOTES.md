원본 [cheonmux/poe2tradesearch](https://github.com/cheonmux/poe2tradesearch) v0.5.23을 바탕으로 개인이 고쳐 쓰는 포크입니다. 원본 개발자가 배포하는 버전이 아닙니다.

## 달라진 점
- 설정의 **자동 체크 방식**에서 `항상 모두 선택`을 없앴습니다. 추천 순서와 결과가 같기 때문입니다. 이 방식을 고른 경우 **추천 순서**로 이어집니다.
- **총 저항을 거래소와 똑같이 계산합니다.** `냉기 및 카오스 저항`처럼 두 저항이 한 줄이면 두 번, `모든 원소 저항`은 세 번 더하고, 고정 옵션과 룬의 저항도 더합니다. 지금까지는 실제보다 낮게 검색했습니다.
- 생명력·마나·능력치·저항을 **유사**로 검색할 때도 고정 옵션과 룬, 힘(생명력)과 지능(마나)에서 오는 값까지 더합니다.

## 설치
`Poe2TradeSearch.zip`의 압축을 풀고 `Poe2TradeSearch.exe`를 실행하세요. 쓰던 버전이 있으면 종료한 뒤 `data` 폴더까지 덮어쓰면 됩니다. 설정은 유지됩니다.

옵션 등급과 가중치 자료(`data/AutoCheck.txt`)는 [poe2db.tw](https://poe2db.tw)에서 가져왔으며 [CC BY-NC-SA 3.0](https://creativecommons.org/licenses/by-nc-sa/3.0/)을 따릅니다.

[v0.5.23.7과 비교](https://github.com/morecool/poe2tradesearch/compare/v0.5.23.7...v0.5.23.8)
