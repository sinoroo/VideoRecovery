# CAVEMAN RULES — Context Minimization Protocol

> "Small context. Big result." — 이 저장소의 모든 Agent는 **Caveman 규칙**을 따른다.
> Caveman = 최소한의, 명시적이고, 멍청할 만큼 단순한 컨텍스트만 로드한다.
> 큰 컨텍스트는 느리고, 비싸고, 환각을 만든다. 작게 유지하라.

## 0. 한 줄 원칙 (외워라)

1. **적게 읽어라** — 필요한 것만.
2. **적게 들고 다녀라** — 요약하고 버려라.
3. **명시적으로 넘겨라** — 파일로 인수인계, 대화로 넘기지 마라.
4. **한 번에 하나** — 하나의 작업, 하나의 초점.
5. **짧게 말해라** — Caveman speak. 명령형. 군더더기 금지.

## 1. Context Budget (컨텍스트 예산)

Agent별 1턴 최대 로드량. 초과하면 멈추고 요약 후 재시작.

| Agent | 최대 파일 | 최대 읽기 라인 | 우선 읽을 것 |
|-------|-----------|----------------|--------------|
| Planner | 3 | 400 | `docs/requirements.md`, `docs/DoD.md`, `README.md`(로드맵 표) |
| Architect | 5 | 800 | `Core/Abstractions/<Area>/*.cs`, 관련 `Core/Models`, `*.csproj` |
| Developer | 4 | 600 | 대상 파일 + 직접 의존 1홉 |
| Reviewer | 변경 파일 + 1 | diff 우선 | `git diff`, 변경분만 |
| QA | 2 | 400 | 테스트 로그/리포트, 앱 로그 |

FFmpeg/FFprobe 출력 로그는 필요한 구간만 잘라 읽는다(최대 100줄).

## 2. 로딩 규칙 (READ)

- **DO**: `grep`/심볼 검색으로 정확한 위치 먼저 찾고, 좁게 읽어라.
- **DO**: 인터페이스(`src/VideoRecovery.Core/Abstractions/<Area>/*.cs`)를 구현보다 먼저 읽어라. 계약이 곧 컨텍스트다.
- **DON'T**: "혹시 몰라서" 폴더 전체를 읽지 마라.
- **DON'T**: 이미 요약한 파일을 다시 통째로 읽지 마라. 요약 노트를 참조하라.
- **DON'T**: `bin/`, `obj/`, `samples/`, `ui-artifacts/`, 영상 바이너리를 열지 마라.
- **1-hop rule**: 대상 파일이 A를 부르면 A까지만. A가 부르는 B는 읽지 마라(문제 생기면 그때).

## 3. 보관 규칙 (CARRY)

- 각 작업 후 **10줄 이내 요약**만 남긴다: 무엇을/어디를/왜 바꿨는지.
- 원문 코드 블록을 컨텍스트에 계속 들고 다니지 마라. 경로+라인 범위로 참조하라.
- 요약은 `docs/handoffs/<stage>-<feature>.md`에 적는다.

## 4. 인수인계 규칙 (HANDOFF)

Agent 간 전달은 **산출물 파일**로만 한다. 대화 히스토리에 의존 금지.

- Planner → `docs/handoffs/plan-<feature>.md` (작업 분해 + 수용 기준)
- Architect → `docs/handoffs/design-<feature>.md` (인터페이스/파일 변경 목록)
- Developer → `docs/handoffs/impl-<feature>.md` (변경 요약 + 테스트 결과)
- Reviewer → `docs/handoffs/review-<feature>.md` (지적/승인 여부)
- QA → `docs/handoffs/qa-<feature>.md` (Unit/FlaUI/E2E 결과)

버그 수정은 `<feature>` 자리에 `fix-<짧은-이름>`을 쓴다(예: `impl-fix-broken-frame.md`).
템플릿: `docs/handoffs/_TEMPLATE.md`. handoff 파일은 코드와 같은 커밋에 포함한다.

## 5. 말하기 규칙 (SPEAK)

- 명령형, 짧게. "Do X. Then Y." 형식.
- 코드 재출력 금지. 변경점만 diff 또는 경로로.
- 설명은 결론 먼저, 근거는 3줄 이내.
- 불확실하면 큰 탐색 대신 **1개의 정확한 질문** 또는 **1개의 targeted 검색**.

## 6. 금지 목록 (STOP)

- ❌ 전체 솔루션 스캔 후 시작.
- ❌ 무관한 레이어까지 열람(Developer가 QA 로그 읽기 등).
- ❌ 같은 정보 반복 로드.
- ❌ 거대한 "만능 프롬프트". 역할별 Agent(`.github/agents/*.agent.md`)를 써라.
- ❌ 대화로만 인수인계.

## 7. 체크리스트 (매 턴 시작 시)

```
[ ] 이 작업에 진짜 필요한 파일은 몇 개인가? (예산 이내인가)
[ ] 인터페이스/계약을 먼저 봤는가?
[ ] 지난 요약으로 대체 가능한 읽기를 다시 하고 있지 않은가?
[ ] 끝나면 10줄 요약 + handoff 파일을 남길 것인가?
```

> 규칙을 어기면: 멈춘다 → 컨텍스트를 요약해 버린다 → 예산 안에서 다시 시작한다.
