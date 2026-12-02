# Agent Harness — Index & Orchestration

이 저장소는 5개 역할 Agent로 기능을 완성한다. 모든 Agent는 `.github/CAVEMAN.md`를 따른다.

## Pipeline

```
Planner ──▶ Architect ──▶ Developer ──▶ Reviewer ──▶ QA
 요구/Phase    계약/파일목록    구현/단위테스트   diff 리뷰    Unit/FlaUI/E2E
   │           │              │              │            │
   ▼           ▼              ▼              ▼            ▼
plan-*.md   design-*.md    impl-*.md      review-*.md   qa-*.md
```

- 각 Agent는 **이전 단계의 handoff 파일만** 입력으로 읽는다(대화 히스토리 X).
- 통과 못 하면 되돌린다: Reviewer 반려 → Developer, QA FAIL → Developer, 설계 결함 → Architect.

## 경로 선택

| 작업 종류 | 경로 | 진입 프롬프트 |
|-----------|------|---------------|
| 신규 기능 / Phase 진행 | Planner → Architect → Developer → Reviewer → QA | `prompts/new-feature.prompt.md` |
| 버그 수정(계약 변경 없음) | Developer → Reviewer → QA | `prompts/fix-bug.prompt.md` |
| 버그 수정(인터페이스/모델 변경 필요) | Architect → Developer → Reviewer → QA | `prompts/fix-bug.prompt.md` |

## Agents

각 파일 = VS Code custom agent 하나(frontmatter: `description`, `tools`, `handoffs` + 본문 지침).

| Stage | Agent | 파일 | 도구 | handoff 버튼 |
|-------|-------|------|------|--------------|
| 1 | Planner | `planner.agent.md` | 읽기 + 편집(plan만) | → Architect |
| 2 | Architect | `architect.agent.md` | 읽기 + 편집 | → Developer |
| 3 | Developer | `developer.agent.md` | 읽기 + 편집 + 빌드/테스트 실행 | → Reviewer |
| 4 | Reviewer | `reviewer.agent.md` | 읽기 + diff + 편집(review만) | → QA / → Developer |
| 5 | QA | `qa.agent.md` | 읽기 + 테스트 실행 + 편집(qa만) | → Developer(FAIL) |

## 사용법 (VS Code)

1. Chat 뷰의 Agent 선택기에서 해당 단계 Agent를 고른다.
2. 작업 지시 + 이전 handoff 경로를 준다.
3. Agent가 `docs/handoffs/`에 산출물을 남기면, 응답 아래의 handoff 버튼으로 다음 Agent로 넘어간다(프롬프트는 미리 채워지고 자동 전송되지 않는다 — `<feature>`를 확인 후 전송).

## 공통 규칙

- Context Budget(`CAVEMAN.md` §1) 초과 금지.
- Hard rules(`copilot-instructions.md` §3) 위반 금지.
- 새 Agent는 `_TEMPLATE.md`를 `<name>.agent.md`로 복제(템플릿은 `.agent.md`가 아니라서 Agent 목록에 안 뜬다).
