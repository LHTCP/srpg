# SRPG 스크립트 — 에이전트 진입점 (v2)

이 폴더는 v2 프로토타입 기준으로 유지한다. 현재 문서 기준은 `docs/srpg/README.md`에서 확인한다.

## 도메인 → 파일 맵

### 1) 전투 코어 (`srpg-battle`)

| 파일 | 설명 |
| ---- | ---- |
| `SrpGameController.cs` | 전투 입력/흐름 오케스트레이션 |
| `SrpBattleState.cs` | 시뮬레이션 상태 |
| `SrpCombatResolver.cs` | HP/PG/처단 계산 |
| `SrpPathfinder.cs` | 이동 탐색 |
| `SrpTurnOrder.cs` | 속도 기반 라운드 턴 |
| `SrpOverwatch.cs` | 명시형 ReactionShot/오버워치 예약·발동 처리 |
| `SrpEnemyAi.cs` | 적 진영 기본 AI 판단(순수 로직): 공격, 스킬(범위·태그·회복 포함)과 오버클럭, 이동, 재장전, 엄폐, 경계태세, 태세·방향 선택, 위험 판단(경로·지형 사선)과 후퇴, 맵이 켠 승리 조건과 추가 조건(조건의 AI 힌트). 런타임과 AI 시뮬레이션이 공유 |
| `SrpBattleFlow.cs` | 전투 진행 규칙(순수 로직): 라운드/활성화 시작, 이동·공격·스킬·재장전·엄폐, 기회공격·경계사격, AI 행동 실행. 런타임과 AI 시뮬레이션이 공유 |
| `SrpVictory.cs` | 승패 판정(순수 로직): 전멸, 맵이 켠 지휘관 처치/상호작용 목표, 맵의 승리 조건 목록과 패배 조건 목록(`ISrpVictoryCondition`, 내장 조건 4종), 적 AI 판단 힌트(`ISrpVictoryAiHintSource`), 라운드 종료 시 진행도 갱신 |
| `SrpLineOfSight.cs` | 시야(LOS) 판정 모듈(순수 로직): 시야 불필요/지형 차단/지형·유닛 차단. 스킬 대상 지정이 사용 |
| `SrpMoveRule.cs` | 이동 규칙 설정(순수 데이터): 기존 방식(이동력 나눠 쓰기)/짧은 이동·긴 이동, 활성화당 횟수, 긴 이동 배수, 긴 이동 뒤 종료. 전투 상태가 들고, 규칙 처리는 `SrpBattleFlow`가 한다 |
| `SrpVisibility.cs` | 전장의 안개(순수 로직, 12차): 설정(`SrpFogRule`, 기본 끔), 진영별 가시 칸·보이는 적, 마지막으로 본 위치 기억(`SrpFogMemory`, 전투 상태에 들어 Clone과 함께 복사), 적 AI용 아는 정보 복제본 |
| `SrpRewindBudget.cs` | 전투 중 되감기 횟수 한도(순수 로직): 남은 횟수, 소모, 판 시작 초기화, 로비 순환 값. 컨트롤러가 스냅숏 밖에 들고 있는다 |
| `SrpCombatTuning.cs` | 전투 반응 규칙(순수 데이터): 패링·회피·측후면 보너스 켜기/끄기와 회피 기준 성공률. 기본값은 기존 동작과 같다. 전투 상태가 들고 Clone과 함께 복사, 판정은 `SrpCombatResolver`가 한다. 실험 설정 `combat` 묶음 |
| `SrpAiTuning.cs` | 적 AI 판단 기준(순수 데이터, 13차): 위험 회피 기준(사격 역할, HP 비율, 위험 칸 감점). 11차 상수를 옮겼고 기본값이 같다. 전투 상태가 들고 Clone과 함께 복사, 판단은 `SrpEnemyAi`가 한다 |

### 2) HUD (`srpg-hud`)

| 파일 | 설명 |
| ---- | ---- |
| `SrpGameController.Hud.cs` | 전투 HUD |
| `SrpFontWarmup.cs` | TMP 글리프 워밍업 |

### 3) 렌더링/뷰 (`srpg-rendering`)

| 파일 | 설명 |
| ---- | ---- |
| `SrpGameController.Rendering.cs` | 그리드/유닛 렌더링 |
| `SrpGameController.Fog.cs` | 전장의 안개 표시(12차): 보이지 않는 칸 어둡게, 보이지 않는 적 숨김, 마지막으로 본 위치 표시, 순서 패널 "?", 보이지 않는 적 로그 |
| `SrpTileView.cs` | 타일 클릭 위임 |

### 4) 메이커 (`srpg-makers`)

| 파일 | 설명 |
| ---- | ---- |
| `SrpSkillMakerController.cs` | 스킬 메이커 |
| `SrpUnitMakerController.cs` | 유닛 메이커 |
| `SrpMapMakerController.cs` | 맵 메이커 |

### 5) 데이터/IO (`srpg-data`)

| 파일 | 설명 |
| ---- | ---- |
| `SrpSkillData.cs` | 스킬/유닛 데이터 모델 |
| `SrpSkills.cs` | 스킬 효과 실행 |
| `SrpUnitRuntime.cs` | 유닛 런타임 모델 |
| `SrpMapFile.cs` | 맵 스키마 |
| `SrpMapIO.cs` | 맵 저장/로드 |
| `SrpDataIO.cs` | 스킬/유닛 DB 저장/로드 |
| `SrpDefaultMaps.cs` | 기본 맵 데이터 |
| `SrpDefaultUnits.cs` | 기본 유닛 데이터 |
| `SrpDefaultSkills.cs` | 기본 스킬 데이터 |
| `SrpMapPreset.cs` | 프리셋 enum |
| `SrpGameSettings.cs` | 씬 간 설정 전달 |
| `SrpExperimentSettings.cs` | 실험 설정(순수 로직, 13차): 정규화된 설정 묶음, 읽힌 값(DTO), 검증·정규화(범위 경계, 모르는 키, 형식 오류, 파싱 실패 시 기본값), 기본값 템플릿, 로비 요약 문구 |
| `SrpExperimentSettingsFile.cs` | 실험 설정 파일 `srpg-settings.json`의 위치(실행 파일 옆/프로젝트 루트, 안 되면 persistentDataPath), 읽기, 템플릿 쓰기 |
| `SrpMiniJson.cs` | 설정 파일용 작은 JSON 읽기(순수 로직, 13차). 키·값 형식을 그대로 돌려줘 모르는 키와 형식 오류를 경고할 수 있다. 맵·유닛 데이터는 계속 JsonUtility |

### 6) 로비 (`srpg-lobby`)

| 파일 | 설명 |
| ---- | ---- |
| `SrpLobbyController.cs` | 로비 UI/전환 |

## 작업 가이드

1. 작업 전에 `docs/project/work-contract.md`, `docs/srpg/README.md`, `docs/srpg/SRPG_전투규칙_기준서_v2.md`를 먼저 확인한다.
2. 단일 도메인 수정 원칙을 우선한다.
3. `SrpGameController`는 partial class 3파일을 함께 확인한다.
4. 신규 파일 추가 시 본 문서와 관련 문서(TDD/백로그/코드 백로그)를 함께 갱신한다.
5. 새 규칙 구현은 `RQ-*` 또는 `TBD-*`와 연결하고, 테스트 커버는 `SRPG_GDD_TEST_TRACEABILITY.md`에 반영한다.
