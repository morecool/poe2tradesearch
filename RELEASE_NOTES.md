원본 [cheonmux/poe2tradesearch](https://github.com/cheonmux/poe2tradesearch) v0.5.23을 바탕으로 개인이 고쳐 쓰는 포크입니다. 원본 개발자가 배포하는 버전이 아닙니다.

## 달라진 점
- 설정의 **자동 체크 방식**을 4가지로 나눴습니다. 기본값은 추천 순서입니다.
  - **추천 순서**, **희소성 순서**: 그대로입니다.
  - **지정 목록 순서**: 이전의 `모두 체크`입니다. 원본 프로그램의 목록에 있는 옵션만 체크합니다. 이제 이 방식도 마법·희귀 장비에서 100점을 넘으면 덜 중요한 것부터 뺍니다.
  - **항상 모두 선택**(새 방식): 마법·희귀 장비의 접두어와 접미어를 등급과 상관없이 모두 체크합니다. 거래소 조건 한도(100점)를 넘으면 덜 중요한 것부터 뺍니다.
- 이전에 `모두 체크`를 고른 경우 **지정 목록 순서**로 이어집니다. 접두어와 접미어를 모두 체크하려면 항상 모두 선택을 고르세요.

## 설치
`Poe2TradeSearch.zip`의 압축을 풀고 `Poe2TradeSearch.exe`를 실행하세요. 쓰던 버전이 있으면 종료한 뒤 `data` 폴더까지 덮어쓰면 됩니다. 설정은 유지됩니다.

옵션 등급과 가중치 자료(`data/AutoCheck.txt`)는 [poe2db.tw](https://poe2db.tw)에서 가져왔으며 [CC BY-NC-SA 3.0](https://creativecommons.org/licenses/by-nc-sa/3.0/)을 따릅니다.

[v0.5.23.6과 비교](https://github.com/morecool/poe2tradesearch/compare/v0.5.23.6...v0.5.23.7)
