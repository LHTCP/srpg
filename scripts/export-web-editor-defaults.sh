#!/usr/bin/env bash
set -euo pipefail

# 웹 데이터 에디터(tools/web-editor)의 내장 기본 데이터(defaults.js)를 C# 기본값에서 다시 만든다.
# 기본 스킬·유닛·맵 프리셋이나 실험 설정 키를 바꾼 뒤 실행한다. 로직 테스트(WebEditorDefaultsTests)가 차이를 잡는다.
# 설명: docs/project/web-editor.md

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
SRPG_WRITE_WEB_EDITOR_DEFAULTS=1 bash "$repo_root/scripts/run-logic-tests.sh" --filter "FullyQualifiedName~WebEditorDefaultsTests"
echo "[srpg] tools/web-editor/defaults.js 갱신 완료"
