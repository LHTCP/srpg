# 웹 데이터 에디터 (tools/web-editor)

게임이 쓰는 JSON 데이터(실험 설정, 캐릭터·스킬 DB, 맵)를 **브라우저에서** 고치는 도구다. 기획자가 Unity 없이 규칙을 켜고 끄고, 수치를 바꾸고, 맵을 그리고, 캐릭터·스킬을 만들 수 있게 하려고 두었다. 빌드나 설치가 필요 없다.

## 1. 여는 법

1. 저장소의 `tools/web-editor/` 폴더를 통째로 받는다(저장소 zip을 받아 풀어도 된다). 필요한 파일은 `index.html`, `editor.js`, `editor.css`, `defaults.js` 네 개다.
2. `index.html`을 **Chrome이나 Edge**로 연다(더블클릭). 인터넷 연결은 필요 없다.
3. 위쪽 **"폴더 열기"**로 게임 데이터 폴더를 고르면 파일을 한 번에 읽고, 저장할 때 원래 파일에 바로 쓴다.
   - Firefox·Safari는 폴더 열기를 지원하지 않는다. 각 탭의 "파일 열기"로 하나씩 열고, "저장"을 누르면 내려받는다. 내려받은 파일을 같은 이름으로 게임 폴더에 넣는다.

## 2. 파일 위치 (Windows 빌드)

| 데이터 | 파일 | 폴더 |
| --- | --- | --- |
| 실험 설정(기능 켜기/끄기, 규칙 수치) | `srpg-settings.json` | 게임 실행 파일(`.exe`) 옆. Unity 에디터에서는 프로젝트 루트 |
| 캐릭터 DB | `SrpData\units.json` | `%USERPROFILE%\AppData\LocalLow\DefaultCompany\My project\` |
| 스킬 DB | `SrpData\skills.json` | 위와 같음 |
| 맵 | `SrpMaps\*.json` | 위와 같음 |

- 폴더 열기에서 `My project` 폴더를 고르면 `SrpData`와 `SrpMaps`를 함께 읽는다. 실행 파일 폴더를 한 번 더 고르면 설정 파일도 읽는다(두 번 열어도 앞서 읽은 것은 유지된다).
- 파일은 게임을 한 번 실행해 로비·전투·메이커를 열면 생긴다. 파일이 없어도 에디터는 내장 기본값으로 시작하고, 저장하면 연결한 폴더에 새로 만든다.
- macOS는 `~/Library/Application Support/DefaultCompany/My project/`다. WebGL 빌드는 브라우저 저장소를 써서 이 에디터로 고칠 수 없다.

## 3. 탭별 기능

| 탭 | 파일 | 할 수 있는 것 |
| --- | --- | --- |
| 기능·규칙 설정 | `srpg-settings.json` | 적 AI, 되감기 횟수·진영별, 이동 방식·배율, 안개·시야, AI 위험 회피 기준, 전투 반응 규칙(패링·회피·측후면 보너스 켜기/끄기, 회피 확률). 스위치·슬라이더, 값마다 기본값 버튼과 게임과 같은 설명 |
| 캐릭터 | `units.json` | 추가·복제·삭제·순서, 능력치, 무장·태세·방향, 차지 칸, 태그, 스킬 목록(순서, 최대 수 초과 경고). id를 바꾸면 열린 맵의 배치·조건도 같이 바뀐다 |
| 스킬 | `skills.json` | 추가·복제·삭제, 종류·발동 시점·대상·시야 규칙·사거리·범위, 재사용·충전, 오버클럭, 패링, 효과 목록. id를 바꾸면 캐릭터의 스킬 목록도 같이 바뀐다 |
| 맵 | `SrpMaps/*.json` | 프리셋 복사·빈 맵·열기, 크기 바꾸기(밖으로 나간 것 정리), 지형(이동 가능/불가) 칠하기, 엄폐물·엄폐 벽(칸 가장자리), 유닛 배치(진영·지휘관·배치별 스킬 끄기), 상호작용 지점, 승리·패배 조건(칸은 맵에서 고르기), 허용 스킬, 맵 검사 |

## 4. 알아 둘 점

- **전투는 캐릭터 값을 맵 안에 복사된 값(`templates`)으로 쓴다.** 캐릭터 DB를 고친 뒤에는 맵 탭의 "캐릭터 DB 값으로 맞추기"로 맵에도 반영한다. 스킬은 `skills.json`을 바로 쓴다.
- 내장 기본 캐릭터·스킬(id가 기본값과 같은 것)을 고친 값은 개발자가 기본 데이터 버전(`SrpDefaultSkills.Version`, `SrpDefaultUnits.Version`)을 올리면 기본값으로 돌아간다(이전 파일은 `*.backup-vN.json`으로 남는다, `SrpDataIO`). 오래 쓸 데이터는 복제해서 새 id로 만든다.
- 내장 맵 프리셋은 코드(`SrpDefaultMaps`) 안에 있다. "프리셋 복사해서 새 맵"으로 복사해 저장하면 로비의 맵 목록에 파일 이름으로 나온다.
- 설정 파일은 게임 템플릿과 같은 순서와 설명(`_키`)으로 저장한다. 게임이 모르는 키는 지우지 않고 남기며 화면에 경고로 보여 준다.
- 반영 시점: 설정은 로비의 "설정 다시 읽기"(또는 게임 재시작), 캐릭터·스킬·맵은 전투를 새로 시작할 때.

## 5. 개발자용

- 형식은 게임 코드의 JsonUtility 스키마를 그대로 따른다(enum은 숫자). 스키마: `SrpMapFile.cs`, `SrpSkillData.cs`, 설정 키: `SrpExperimentSettingsReader`.
- `defaults.js`는 C# 기본값(기본 스킬·유닛, 맵 프리셋 6개, 설정 템플릿과 범위, 승리 조건 종류)에서 만든 파일이다. 기본 데이터나 설정 키를 바꾸면 로직 테스트 `WebEditorDefaultsTests`가 실패하니 다시 만든다.

  ```bash
  bash ./scripts/export-web-editor-defaults.sh
  ```

- 설정 키를 더하면 에디터는 템플릿에서 키·기본값·설명을 읽어 자동으로 보여 준다. 한국어 이름은 `editor.js`의 `SETTINGS_LABELS`, 범위는 `WebEditorDefaultsTests`의 `settingsLimits`에 더한다.
- 확인 방법: Playwright로 `index.html`을 열어 탭 전환, 맵 도구, 폴더 열기(파일 접근 API를 흉내 낸 객체)와 저장을 돌렸고, 에디터가 쓴 설정·캐릭터·스킬·맵 파일을 로직 테스트 프로젝트에서 `SrpExperimentSettingsReader.Parse`(경고 0)와 `SrpBattleState.FromMap`으로 읽었다. Unity의 실제 JsonUtility로 읽는 확인은 하지 못했다.
