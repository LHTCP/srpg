# 문서 인덱스

프로젝트의 **마크다운 문서는 모두 `docs/` 아래 범주 폴더**에 둔다. 상세 규칙은 [project/documentation-standards.md](project/documentation-standards.md)를 본다.

## 빠른 링크

| 문서 | 설명 |
| ---- | ---- |
| [AGENTS.md](../AGENTS.md) | 사람·에이전트 공통 진입점 |
| [project/work-contract.md](project/work-contract.md) | 작업 시작·구현·문서 갱신·완료 보고 계약 |
| [project/workflow.md](project/workflow.md) | Git·브랜치·PR·첫 커밋 |
| [project/setup.md](project/setup.md) | 로컬 개발 환경·재현성 기준 |
| [project/worktrees.md](project/worktrees.md) | 멀티 브랜치·멀티 에이전트 워크트리 운영 |
| [project/development-initiative.md](project/development-initiative.md) | 로컬 에이전트 개발 중심 운영과 PC 우선 플랫폼 기준 |
| [project/issue-workflow.md](project/issue-workflow.md) | 이슈 트리·Parent-Child·Blocks 관계 운영 기준 |
| [project/github-governance.md](project/github-governance.md) | GitHub 이슈·PR·브랜치 보호 운영 기준 |
| [project/latest-play-guide.md](project/latest-play-guide.md) | 최신 Windows 데모 다운로드·실행·itch.io 확인 가이드 |
| [project/release-checklist.md](project/release-checklist.md) | 배포 전·후 검증과 rollback/known issue 판단 기준 |
| [project/release-versioning.md](project/release-versioning.md) | development/production 채널과 `a.b.c.<build>` 버전 운영 원칙, GitHub Release asset 정책 |
| [project/cicd-runbook.md](project/cicd-runbook.md) | CI/CD 테스트·빌드·배포 실패 대응 Runbook |
| [project/unity-test-suites.md](project/unity-test-suites.md) | Unity 테스트 묶음·카테고리·최소 smoke 실행 기준 |
| [project/logic-tests.md](project/logic-tests.md) | Unity 없이 .NET으로 하는 검증: 전투 로직 테스트(PR CI 포함), 어셈블리별 컴파일 확인(로컬 전용) |
| [project/web-editor.md](project/web-editor.md) | 브라우저용 게임 데이터 에디터(설정·캐릭터·스킬·맵 JSON) 사용법 |
| [project/pc-demo-packaging.md](project/pc-demo-packaging.md) | Windows PC 데모 zip 패키징 구조·파일명·smoke test 기준 |
| [project/itchio-deployment-research.md](project/itchio-deployment-research.md) | itch.io 게시·임베드 방식 조사와 채널·버전 원칙 |
| [project/itchio-manual-publishing-checklist.md](project/itchio-manual-publishing-checklist.md) | itch.io 수동 게시 체크리스트와 게시 기록 템플릿 |
| [project/butler-automation-design.md](project/butler-automation-design.md) | butler 기반 itch.io 업로드 자동화 설계·구현 상태·실패 대응 |
| [project/windows-build-runner-research.md](project/windows-build-runner-research.md) | Windows 빌드 runner 전략 조사 |
| [project/gameci-cache-research.md](project/gameci-cache-research.md) | GameCI Unity 6000.3.13f1 지원 상태와 Library cache 전략 조사 |
| [project/lfs-free-ci-research.md](project/lfs-free-ci-research.md) | LFS-free CI 가능성 조사 (실측 미완료) |
| [project/documentation-standards.md](project/documentation-standards.md) | 문서 위치·갱신 규칙 |
| [srpg/README.md](srpg/README.md) | SRPG 문서 계층·현재 실행 플랜 |

## 프로젝트 공통 (`docs/project/`)

| 문서 | 설명 |
| ---- | ---- |
| [workflow.md](project/workflow.md) | Git 워크플로 |
| [work-contract.md](project/work-contract.md) | 작업 처리 계약과 문서 갱신 기준 |
| [setup.md](project/setup.md) | 개발 환경·Git 안전 설정·클라우드 호환 원칙 |
| [worktrees.md](project/worktrees.md) | `git worktree` 운영 규칙 |
| [development-initiative.md](project/development-initiative.md) | 로컬 에이전트 개발 중심 운영과 PC 우선 플랫폼 기준 |
| [issue-workflow.md](project/issue-workflow.md) | 이슈 트리·Parent-Child·Blocks 관계 운영 기준 |
| [local-preferences.md](project/local-preferences.md) | Git 미추적 로컬 작업 취향 설정 |
| [github-governance.md](project/github-governance.md) | GitHub 이슈·PR 템플릿과 브랜치 보호 기준 |
| [latest-play-guide.md](project/latest-play-guide.md) | 최신 Windows 데모 다운로드·실행·itch.io 확인 가이드 |
| [release-checklist.md](project/release-checklist.md) | 릴리스 체크리스트와 배포 후 smoke test 기준 |
| [release-versioning.md](project/release-versioning.md) | 릴리스 버전·채널 운영 원칙, GitHub Release asset 정책 |
| [cicd-runbook.md](project/cicd-runbook.md) | LFS·Unity license·테스트·빌드·artifact/cache 실패 대응 Runbook |
| [unity-test-suites.md](project/unity-test-suites.md) | Unity 테스트 폴더·카테고리 정리, CI 후보/로컬 전용 구분, 최소 smoke 기준 |
| [pc-demo-packaging.md](project/pc-demo-packaging.md) | Windows PC 데모 zip 패키징 기준 |
| [itchio-deployment-research.md](project/itchio-deployment-research.md) | itch.io 게시·임베드 방식 조사 |
| [itchio-manual-publishing-checklist.md](project/itchio-manual-publishing-checklist.md) | itch.io 수동 게시 체크리스트 |
| [butler-automation-design.md](project/butler-automation-design.md) | butler 배포 자동화 설계와 development 업로드 workflow 실패 대응 |
| [windows-build-runner-research.md](project/windows-build-runner-research.md) | Windows 빌드 runner 전략 조사 |
| [gameci-cache-research.md](project/gameci-cache-research.md) | GameCI 6000.3.13f1 지원 근거, Library cache key·retention·Node runtime 추천안 |
| [lfs-free-ci-research.md](project/lfs-free-ci-research.md) | LFS 없이 EditMode 테스트/빌드가 가능한지 조사, 잠정 추천안과 남은 검증 |
| [documentation-standards.md](project/documentation-standards.md) | 문서 전용 폴더 구조·작성 규칙 |
| [webgl-deployment-research.md](project/webgl-deployment-research.md) | WebGL 배포 대상 비교와 추천안 |
| [web-editor.md](project/web-editor.md) | 웹 데이터 에디터(`tools/web-editor`): 여는 법, 파일 위치, 탭별 기능, 기본 데이터 갱신 |

프로젝트 스크립트:

- `scripts/bootstrap.ps1`: Windows 초기 부트스트랩
- `scripts/bootstrap.sh`: macOS/Linux 초기 부트스트랩

## SRPG (`docs/srpg/`)

| 문서 | 설명 |
| ---- | ---- |
| [README.md](srpg/README.md) | SRPG 문서 계층·현재 실행 플랜 |
| [SRPG_README.md](srpg/SRPG_README.md) | v2 프로토타입 실행/검증 가이드 |
| [SRPG_프로토타입_마스터플랜.md](srpg/SRPG_프로토타입_마스터플랜.md) | 문서 우선 개편과 코드 2차 착수 준비 기준 |
| [SRPG_전투규칙_기준서_v2.md](srpg/SRPG_전투규칙_기준서_v2.md) | 신규 대화 원본 기반 단일 전투 규칙 기준서 |
| [SRPG_GDD.md](srpg/SRPG_GDD.md) | v2 게임 디자인 문서 |
| [SRPG_TDD.md](srpg/SRPG_TDD.md) | v2 기술 설계 문서 |
| [SRPG_레거시_코드_분류.md](srpg/SRPG_레거시_코드_분류.md) | 기존 SRPG 코드 분류(Discard/Rework/Keep/New) |
| [SRPG_다음미팅_논의사항.md](srpg/SRPG_다음미팅_논의사항.md) | v1 시절 의사결정 메모 |
| [SRPG_GAP_ANALYSIS_AND_PLAN_2026-11-14.md](srpg/SRPG_GAP_ANALYSIS_AND_PLAN_2026-11-14.md) | 기획 대비 구현 갭 분석, 단계별 진행 계획, 기획 질문 목록 |
| [SRPG_BACKLOG.md](srpg/SRPG_BACKLOG.md) | v2 후속 과제 목록 |
| [SRPG_PHASE2_CODE_BACKLOG.md](srpg/SRPG_PHASE2_CODE_BACKLOG.md) | 코드 2차 착수용 파일 단위 백로그 |
| [SRPG_IMPLEMENTATION_DECISIONS.md](srpg/SRPG_IMPLEMENTATION_DECISIONS.md) | 구현 브릿지와 다음 의사결정 후보 |
| [SRPG_CHANGELOG.md](srpg/SRPG_CHANGELOG.md) | SRPG 변경 이력 |
| [SRPG_AI_SIMULATION_GUIDE.md](srpg/SRPG_AI_SIMULATION_GUIDE.md) | AI 스텁 하이브리드 시뮬레이션 실행/판정 가이드 |
| [SRPG_실험_설정_가이드.md](srpg/SRPG_실험_설정_가이드.md) | 빌드 없이 규칙·AI 값을 바꾸는 설정 파일(srpg-settings.json) 안내 |
| [SRPG_GDD_TEST_TRACEABILITY.md](srpg/SRPG_GDD_TEST_TRACEABILITY.md) | GDD 항목별 자동화 테스트 커버 매핑 |
| [SRPG_FUTURE_NETWORK.md](srpg/SRPG_FUTURE_NETWORK.md) | 향후 네트워크·AI 메모 |
| [SRPG_V0_ARCHIVE.md](srpg/SRPG_V0_ARCHIVE.md) | v0 문서 아카이브 안내 |
| [SRPG_NEW_DIALOG_POLICY_LOCK.md](srpg/new/SRPG_NEW_DIALOG_POLICY_LOCK.md) | 신규 대화(06~23) 확정/미정 잠금표 |
| [프로젝트-초기-기획서-초안-외.md](srpg/new/프로젝트-초기-기획서-초안-외.md) | 신규 기획 PDF 변환 마크다운 |

새 범주를 추가하면 `docs/<이름>/`를 만들고 이 표에 행을 추가한다.
