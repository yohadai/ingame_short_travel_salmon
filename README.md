# INGAME 숏트래블 연어게임

강을 거슬러 올라가 알을 지키며 산란지까지 도달하는 연어 게임입니다.

## 개발 환경
- Unity **6000.3.26f1**
- Universal Render Pipeline (URP) 17.3.0

## 프로젝트 열기
Unity Hub → **Add project from disk** → `game/My project` 폴더 선택 후 `Assets/Scenes/Main.unity` 씬을 엽니다.

## 조작
| 키 | 동작 |
| --- | --- |
| D / F | 회전 (좌 / 우) |
| J | 점프 / 이단 점프 |
| K | 가속 |

## 폴더 구조
```
game/My project/
├── Assets/
│   ├── Scenes/      # Main 씬
│   ├── Scripts/     # 게임 로직 (연어, 알, 곰·낚시꾼 AI, 게임 매니저 등)
│   ├── Editor/      # 에디터 도구 (맵 빌더)
│   ├── Map/         # 강바닥 지형
│   ├── Materials/
│   └── Animators/
├── Packages/
└── ProjectSettings/
```
