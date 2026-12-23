# EXOD 프로젝트 — AI 작업자(Claude·Codex 등) 필독 메모

작업 중인 유니티 프로젝트: `2026-09-01-유니티통합프로젝트/` (Unity 6000.0.48f1, 씬 `Assets/Scenes/SampleScene.unity`)

## ⚠️ 아이템을 새로 추가할 때 반드시 할 일

이 게임은 **일차가 끝날 때 모든 아이템이 제자리에 있는지 점검**합니다.
하나라도 틀리면 하트(HP)가 1 줄고, 모든 아이템이 처음 자리로 초기화됩니다.

- 점검 코드: `Assets/EXOD/TeamMerge/Code/Items/ItemPositionManager.cs`
  - `CheckItemsOnDayEnd()` — 일차 종료 점검 (틀리면 `HeartManager.HPM()`으로 하트 감소)
  - `ResetItemsForNewDay()` — 틀렸을 때 모든 아이템을 처음 자리로 되돌림
  - `GetMisplacedInventoryItemIds()` — **퀵슬롯에 들고 있는 아이템도 "제자리 아님"으로 셈**
- 일차 진행: `Assets/EXOD/DayCycle/DayCycleController.cs` (3분 경과 또는 침실 침대 클릭 → `GManager.NextDay()`)

**규칙**
- 모든 아이템은 일차가 끝나면 점검 대상입니다. (맵의 처음 자리에 있어야 함, 퀵슬롯에 들고 있으면 틀림)
- **예외**: 아래 아이템은 일차 끝 점검에서 **점검하지 않습니다**.
  - 기믹을 진행해서 얻는 아이템 (예: 곰돌이 보답 `fridge_lock_note`)
  - 사용하면 사라지는 아이템 (예: 곰돌이 팔다리 `bear_left_arm` 등)
  - 청혼반지 `proposal_ring` (화장실 금고를 열면 안에 있음, 주우면 바로 청혼 엔딩)
  - 종이 `paper_a`~`paper_e` (퀵슬롯에 들고 있어도 됨, 단 틀렸을 때 초기화되면 사라지고 다시 주울 수 있게 됨)
- 단, **황금 열쇠 `golden_key`는 서랍 기믹으로 얻지만 점검·초기화 대상**입니다. (서랍에 다시 넣어야 함, 틀리면 서랍 안으로 돌아감)
- 위 예외를 뺀 **퀵슬롯에 얻을 수 있는 모든 아이템**은 점검·초기화 대상입니다. 처음 자리는 `WorldItemPickup`이 시작할 때 자동으로 저장됩니다.
  - 맵에 `WorldItemPickup`으로 놓지 않고 코드로 퀵슬롯에 바로 넣는 아이템은 처음 자리가 없어서 초기화가 안 됩니다(콘솔 경고). 이런 아이템은 화장실 선반(`RestroomGimmick`)·서랍(`PlayerSystemsSceneBridge`)처럼 처음 자리를 따로 등록해 주세요.

예외 목록 위치 (`ItemPositionManager.cs`):
- `AlwaysAllowedInInventoryItemIds` — 퀵슬롯에 들고 있어도 되는 아이템 (코드 상수)
- `ignoredItemIds` / `inventoryAllowedItemIds` — 인스펙터에서 추가하는 예외 목록
- `paperItemIdPrefix` (`paper_`) — 종이 처리

### 👉 그래서 AI 작업자는
**새 아이템(ItemData)을 추가하거나 아이템을 주는 기믹을 만들 때, 작업 전에 반드시 사용자에게 물어보세요:**

> "이 아이템은 일차 끝 점검(제자리 정리)에서 **예외**인가요?
> (기믹을 진행해서 얻는 아이템이거나, 사용하면 사라지는 아이템인가요?)"

- 예외라면 → `AlwaysAllowedInInventoryItemIds`에 아이템 ID를 추가
- 점검 대상이라면 → 맵에 `WorldItemPickup`으로 놓아서 `ItemPositionManager`에 처음 자리가 등록되게 하기

## 2스테이지(산책) 연결 구조

- 1스테이지 복도 현관문을 나서면 → 입장 컷신(지금은 테스트 문구) → 2스테이지 산책 씬 `Stage2_Walk`가 **1스테이지 씬 위에 Additive로** 열립니다.
  - 연결 코드: `Assets/EXOD/Stage2Link/Stage2HouseLink.cs` (입장/복귀, 대화창·퀵슬롯 연결)
  - 산책 코드: `Assets/EXODStage2Walk/` (2스테이지 원본 프로젝트에서 가져옴, `BedNextDay`는 삭제)
- **일차(DAY)는 1스테이지 `DayCycleController`(3분 타이머)만 올립니다.** 2스테이지에 있는 동안 1스테이지 3분 타이머는 멈추고, 산책이 끝나 돌아오면 **성공/실패 상관없이 1분을 뺍니다** (`Stage2HouseLink.WalkTimeCostSeconds`). 들켰을 때 시간은 따로 더 빼지 않고, 대신 **하트(HP)가 1 줄어듭니다** (`Stage2HouseLink.ReturnRoutine`, HP 0이면 게임 오버).
- 산책 자동 이동 속도는 `DayClock` 1분 안에 1번 왕복(`WalkGameManager.roundTripsRequired`)이 끝나도록 자동 계산됩니다 (`WalkPlayerMover.matchDayClockDuration`). 양 끝에서 2초 멈추고, 그녀가 뒤돌아보는 동안에도 멈추며, 멈춘 시간은 남은 시간에 맞춰 속도로 따라잡습니다.
- 2스테이지 시간은 `DayClock`(1분)이 따로 잽니다. 입장하자마자 시작, 멈추는 기준은 `DayCycleController`와 같음(대화·컷신·기절 중).
  - 남은 시간은 오른쪽 위 1스테이지 3분 타이머 바로 아래에 표시(2스테이지에서만 보임).
  - 1분이 다 되면 "돌아가자" 대사 후 1스테이지 복도로 돌아옵니다.

### 👉 2스테이지 관련 대사를 만들 때 (친구 작업)
**1스테이지 탈출(현관문을 나서는) 대사나 2스테이지 입장 컷신을 만들려고 하면, 2스테이지에서 1스테이지로 돌아오는 컷신도 같이 만들어 달라고 요청하세요.**
- 시간이 다 돼서 돌아올 때: 시간이 다 됐다며 돌아오라고 하는 대사
- 스스로 돌아올 때(Esc로 그만둠 등): "뭐야? 벌써 가게?" 같은 대사 후 돌아오는 대사
- 대사 위치: `Assets/EXODStage2Walk/Scenes/Stage2_Walk.unity`의 `WalkGameManager` (timeUpLines, quitLines 등)
- 입장 컷신: `Stage1Dialogues.cs`의 `Stage2EnterFirst`(처음) / `Stage2EnterAgain`(두 번째부터) — `Stage2HouseLink`가 재생
- 대사 내용은 친구 담당이므로 AI는 내용을 지어내지 말고, 만들어 달라고 전달만 합니다.

## 그 밖의 작업 규칙
- 작업이 끝날 때마다 GitHub `codex/exod-integration-2026-08-17` 브랜치에 올립니다. 올리기 전에 친구가 올린 것을 먼저 받아 합칩니다.
- 이미 있는 코드와 **내용이나 실행 결과가 겹쳐 보이면** 올리기 전에 사용자에게 보고하고 결정을 받습니다.
- 대답은 한국어로 합니다.

## 일차 끝 / 이벤트 때 창 닫기 / 이지 힌트 (2026-11-03)
- 침대로 넘기지 않고 0초가 되면 여자친구가 바로 옴 → 끝나면 다음 일차 (`DangerLevel.TryAppearAtDayEnd`). 침실 안이면 구두 소리 + `VisitBedtime`, 밖이면 방 밖에서 들킨 컷신.
- 1일차: 남은 20초부터 행동 요령에 노란 "일차가 얼마 남지 않았다면…", 5초 남을 때까지 침대를 안 눌렀으면 "침대로 들어가 있지 않으면 여자친구가 올 것이다."
- 여자친구 등장·첫 등장 이벤트·일차 끝 안내 대사가 뜰 때 열린 기믹 창·조사 화면은 `GimmickInterrupt.CloseAll()`로 닫음 (잠수 방지의 실패 판정 안 함).
- [이지] 행동 요령 노란 힌트: `Assets/EXOD/HelpTips/EasyHelpTips.cs` (산책 중·화장실 단서·물건끼리 상호작용·부스 열기·부스 수리).

## 화장실 거울 미로 → 전화부스 열쇠
- main "미로기믹 수정본"(안녕하세요) 방식: 미로를 빠져나오면 미로 화면 안 선반에 열쇠가 떨어지고 클릭해서 주우면 퀵슬롯 (`Assets/Gimmicks/MirrorMaze/MirrorMazeGimmick.cs`, `MirrorMazeReward.cs`).
- `Stage1MirrorBoothKey`(nicezzomaru): 손거울 버튼·위험도·실패 처리(벽 3번 → +10, 대사)만 함. 열쇠 주는 컷신은 뺌 (2026-11-02 사용자 결정). 미로 안 F9 바로 클리어는 삭제.

## 엔딩 연결 자리
- **청혼 엔딩**: 화장실 금고(RRSafe_block이 치워진 뒤) 안의 청혼반지를 주우면 `ProposalEnding.Trigger()`가 호출됩니다 (`Assets/EXOD/Endings/ProposalEnding.cs`).
  - 엔딩 연출은 nicezzomaru 담당: `ProposalEnding.Requested` 이벤트에 연출을 연결하세요. 연결 전에는 임시 대사만 나옵니다.
## 위험도(여자친구 등장) 시스템
- 코드: `Assets/EXOD/DangerLevel/DangerLevel.cs` (규칙 전체가 파일 맨 위 주석에 있음). 아이콘은 팀 HUD의 `Yan` 아이콘 자리를 바꿔 씀 (`Yan.cs`의 자체 로직은 안 씀).
- 오르는 양: 2초마다 40% 확률 +1 / 방 이동 +4(71 이상 +1, 침실 0) / 아이템 +5(하루 1번, 산책 중 0) / 기믹 성공 +5, 실패 +10 / UI 열림 +1 / 상호작용 없는 곳 클릭 +1(2초 안 5번이면 혼잣말). 현관 처음 푼 뒤로 이동 빼고 2배(이지 1.5배). 첫 등장 이벤트(침실 밖에 처음 나간 뒤 게임 시간 20초 → 발소리 + "방으로 들어가 있자" → 침실에서 등장) 전에는 안 오름.
- 65 이상이면 10초마다 구두 발소리. 발소리가 나는 동안 침실에 들어가면 등장. 72 이상은 오를 때마다 등장 굴림(5초 쿨다운, 기준에서 10%, 1 오를 때마다 +2%), 100이면 바로 등장.
- 경고: 방 밖에서 이동·기믹으로 82 이상이 될 상황이면 "지금 이 행동을 하면 위험할 것 같다…". 침실 안에서 72 이상이 될 상황이면 경고 대신 구두 소리(이때 침실 밖으로 나가면 방 밖에서 들킨 컷신) → 방문 벌컥 → `VisitRoomCheck` 대사 → 구두 소리, 위험도 0. 새 일차·등장 때 0, 산책 후 15초는 등장 없음. 중앙 2초 경고 화면은 없음.
- 등장: 침실이면 `VisitSafe`, 아니면 `VisitCaught` → 하트 -1 → 침실로 끌려가 방문 다시 잠김 + 황금 열쇠 서랍으로 → `VisitLockedAgain` (대사는 Stage1Dialogues, nicezzomaru 작성).
- 2스테이지(산책)에선 수치 변화 없음. 아이콘: 초록 뒤돌아 있음 / 노랑 말풍선 / 빨강 보는 중 / 검정 걸림.
- 기믹을 새로 만들면: 기믹 창 열기 전 `if (DangerLevel.WarnBeforeGimmick()) return; DangerLevel.UiOpened();`, 성공 시 `DangerLevel.GimmickSolved()`, 실패 시 `DangerLevel.GimmickFailed()`.
- 일차 끝 순서: 화면이 천천히 검어짐 → 검은 화면 위에 일차 끝 대사(DayEndReport: 물건이 제자리에 없을 때 / 다 정리했을 때, 끝에 "…정리하지 못했던 물건이 있었다." 또는 "오늘은 무사히 넘긴 것 같다.") → 'DAY-n' → 밝아짐 (`DayController`).
- 들켰을 때(1스테이지 침실 밖, 2스테이지 산책) 화면 색수차: `Assets/EXOD/ScreenFx/ScreenAberration.cs` (가운데 약하게, 가장자리 세게). 대화창은 `DialogueOnTop`으로 효과 위에 그려짐. 이때 대화창의 여자친구 초상화는 안 띄움(`DialoguePortrait.HideGirlfriend`).
  - **컷신 이미지**: `Assets/EXOD/ScreenFx/Resources/EXODScreenFx/CaughtCutscene_House.png`(1스테이지 방 밖에서 들킴, 넣음), `CaughtCutscene_Walk.png`(산책 중 들킴, 아직 없음). 천천히 나타나 다 보인 뒤 대사 시작. 대화창 빼고 모든 UI를 가림.
  - 일차 끝 정리 못 한 물건이 있을 때: 검은 화면에서 `DayEndMissing.png`가 천천히 나타나 다 보인 뒤 대사 → 이미지 사라짐 → DAY-n.
- 에디터 테스트 단축키(빌드 제외, DangerLevel): F8 일차 넘기기 / F9 방 밖에서 들킨 등장 / F10 산책 나가기 / F12 게임 화면 스크린샷.

## 탈출 엔딩 연출 (2026-12-23)
- 코드: `Assets/EXODStage1/Runtime/EscapeEndingCinematic.cs` (대사: `Stage1Dialogues.EscapeCutscene`)
- 순서: 검은 화면 대사(딩동 / "…이 시간에 누구지?") → 애니메이션 영상(`Resources/EXODStage1/EscapeEnding/EscapeEnding_Video.mp4`, "경찰입니다!"~"…네가 부른 거야?"가 영상 안에 있음) → 눈 뜨는 연출 → 마지막 컷 반복 그림(`EscapeEndingLoop_Full_0/1`, 초당 6장) + "대답 대신 눈을 질끈 감았다." 부터 대화창 → 수갑 대사에서 검게 페이드(철컥 소리) → "끌려 나가던 그녀가…" = **컷신 1**(빛번짐 전환) → 엔딩 화면 "금방 돌아올게…" = **컷신 2** → 경찰차 불빛
- **컷신 1·2 그림은 아직 없음 (추후 받음)**. 받으면 이 이름으로 넣기만 하면 됨:
  - 컷신 1: `Assets/Resources/EXODStage1/EscapeEnding/EscapeCutscene1.png`
  - 컷신 2: `Assets/Resources/EXODStage1/EndingCutscene_Escape.png`
