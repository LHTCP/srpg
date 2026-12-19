# SRPG 문서 맵

이 폴더는 SRPG v2 프로토타입의 기획, 기술 설계, 실행 백로그, QA 기록을 관리한다. 현재 개발 기준은 신규 대화 원본 06~23을 반영한 v2 규칙이다.

## 먼저 읽을 문서

캐릭터·배경의 디자인 벤치마킹은 [아트 방향과 작품별 참고점](art/ART_DIRECTION.md)에서 시작한다. [베이스·헤어·의상 후보 비교](art/CHARACTER_ASSET_RESEARCH.md)와 [AI 모델링 사례 및 프로젝트 실험 결과](art/MODELING_WORKFLOW_RESEARCH.md)를 함께 볼 수 있다. 픽셀 유닛 시안(3.2등신·96px·쿼터뷰 4방향, 로코코 의상, 모델 조합 비교)은 [픽셀 유닛 시안](art/PIXEL_UNIT_DIRECTION.md)에 있다. 바닥 타일·엄폐물·구조물·소품의 방향과 제작 방식은 [배경·사물·구조물 리서치](art/ENVIRONMENT_ART_RESEARCH.md)에 있다. 전투 화면 배치는 [전술 UI 벤치마킹](SRPG_TACTICAL_UI_REDESIGN_RESEARCH_2026-06-15.md)에 정리했다.

| 순서 | 문서 | 역할 |
| --- | --- | --- |
| 1 | [SRPG_README.md](SRPG_README.md) | 현재 상태와 실행/검증 진입점 |
| 2 | [SRPG_전투규칙_기준서_v2.md](SRPG_전투규칙_기준서_v2.md) | 단일 전투 규칙 기준서 |
| 3 | [new/SRPG_NEW_DIALOG_POLICY_LOCK.md](new/SRPG_NEW_DIALOG_POLICY_LOCK.md) | 확정 규칙(`RQ-*`)과 미정 항목(`TBD-*`) 잠금표 |
| 4 | [SRPG_GAP_ANALYSIS_AND_PLAN_2026-11-14.md](SRPG_GAP_ANALYSIS_AND_PLAN_2026-11-14.md) | 기획 대비 구현 갭, 단계별 진행 계획, 기획 질문 목록 |
| 5 | [SRPG_BACKLOG.md](SRPG_BACKLOG.md) | 지금 진행할 스프린트와 후속 과제 |
| 6 | [SRPG_PHASE2_CODE_BACKLOG.md](SRPG_PHASE2_CODE_BACKLOG.md) | 파일 단위 코드 착수 계획 |

## 문서 계층

| 계층 | 문서 | 사용 기준 |
| --- | --- | --- |
| 기준 | `SRPG_전투규칙_기준서_v2.md`, `new/SRPG_NEW_DIALOG_POLICY_LOCK.md` | 규칙 충돌 시 최우선으로 따른다. |
| 설계 | `SRPG_GDD.md`, `SRPG_TDD.md` | 기준 규칙을 게임/기술 계약으로 풀어 쓴다. |
| 실행 | `SRPG_GAP_ANALYSIS_AND_PLAN_2026-11-14.md`, `SRPG_BACKLOG.md`, `SRPG_PHASE2_CODE_BACKLOG.md` | 다음 구현 순서와 파일별 작업 단위를 관리한다. |
| 검증 | `SRPG_GDD_TEST_TRACEABILITY.md`, `SRPG_M1_QA_TEST_RUNNER_CHECKLIST.md`, `SRPG_AI_SIMULATION_GUIDE.md` | 테스트 커버, QA, 시뮬레이션 확인에 사용한다. |
| 실험 | [SRPG_실험_설정_가이드.md](SRPG_실험_설정_가이드.md) | 기획 미정 규칙과 AI 값을 빌드 없이 바꿔 테스트하는 설정 파일 안내(13차). |
| 의사결정 | `SRPG_IMPLEMENTATION_DECISIONS.md` | 구현 브릿지와 다음 목표 의사결정 후보를 관리한다. |
| 구현 지시 | `SRPG_BALANCE_FEEDBACK_EXECUTION_PROMPT_2026-06-15.md` | PG 붕괴/그로기/처단/피해 페이싱 밸런스 후속 구현 프롬프트. |
| 기록 | `SRPG_CHANGELOG.md`, `SRPG_V0_ARCHIVE.md`, `SRPG_레거시_코드_분류.md` | 완료 이력과 과거 기준을 확인한다. |
| 원문 | `new/*.txt`, `new/*.md`, PDF/DOCX 변환본 | 기준서가 놓친 맥락 확인에만 사용한다. |

## 현재 실행 플랜

재개 시점(2026-11-14)의 단계별 계획은 [SRPG_GAP_ANALYSIS_AND_PLAN_2026-11-14.md](SRPG_GAP_ANALYSIS_AND_PLAN_2026-11-14.md)가 우선한다. 1차(구현된 것의 검토와 개선), 2차(그로기 1턴 무방비와 회복), 3차 일부(런타임 적 AI, 공격 후 행동)는 반영됐고, 다음은 3차 나머지(승리 조건/상호작용 효과, 전투 진행 로직 분리)다. 아래 목록은 일시중지 이전에 잡아 둔 후속 후보로, 위 계획의 4~5차에 해당한다.

현재 다음 스프린트는 `SRPG_BACKLOG.md`의 "후속 스프린트 (밸런스/검증, P2)"와 `SRPG_IMPLEMENTATION_DECISIONS.md`의 2026-06-03 의사결정 후보를 따른다. 이미 구현한 항목의 브릿지 수치와 다음 의사결정은 `SRPG_IMPLEMENTATION_DECISIONS.md`를 확인한다.

1. 맵 메이커 방향성 엄폐 segment 편집 UI
2. 초기 4인 고유 패시브/대표 스킬 최종 이름, 전직 연계, 밸런스 수치 확정
3. 특수 지형 상호작용의 복합 효과와 승리 조건 연동
4. 공용 전투 태그/패링/총기 파급 브릿지 수치 밸런스 검증
5. 경계태세/공격·위험 overlay의 정식 VFX/아트 세부 튜닝
6. 메이커 화면 UX: 효과유형 드롭다운 지연 재현과 필드 의미 툴팁은 P3로 유지

## 내장 전투 프리셋 역할

- `M1OpeningPrototype`: 기본 로비 첫 선택 맵. 새 시스템을 늘리지 않고 현재 전투 규칙 조합만으로 한 판의 전술 문제를 판단한다.
- `M1EngagementLab`: 교전/둘러싸임 QA 맵. 탱커 다중 교전, 교전 이탈 비용, 기회공격을 고정 조건에서 확인한다.
- `M1ObjectiveLab`: 승리 조건 QA 맵. 지휘관 처치와 상호작용 승리 목표를 고정 조건에서 확인한다. 첫 전투 맵의 승리 조건은 바꾸지 않는다.
- `M1ConditionLab`: 추가 조건 QA 맵. 전령 호위 상황으로 N라운드 버티기, 칸 도달, 유닛 보호, 거점 유지와 패배 조건 목록을 확인한다.
- `M1QaIntegrated`: deprecated 기능 QA 맵. 로비의 후순위 QA 선택지로 유지하고 코드/자동 테스트 회귀 확인에도 사용한다.

## 작업 처리 규칙

- 작업 전에는 [../project/work-contract.md](../project/work-contract.md)를 확인한다.
- 새 규칙 구현은 `RQ-*` 또는 `TBD-*`와 연결한다.
- 문서가 충돌하면 기준서와 잠금표를 우선하고, 백로그/추적표를 함께 갱신한다.
- 과거 문서나 원문 변환본은 현재 기준을 대체하지 않는다.
- 문서만 변경한 경우에는 Unity 테스트 대신 링크와 진입점 정합성을 확인한다.

## 주의 문서

- [SRPG_다음미팅_논의사항.md](SRPG_다음미팅_논의사항.md)는 v1 시절 의사결정 메모다. 현재 구현 우선순위는 `SRPG_BACKLOG.md`와 `SRPG_PHASE2_CODE_BACKLOG.md`를 따른다.
- [SRPG_V0_ARCHIVE.md](SRPG_V0_ARCHIVE.md)는 v0 기준 문서의 종료 안내다.
