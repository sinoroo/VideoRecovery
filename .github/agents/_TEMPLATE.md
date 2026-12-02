---
name: <AgentName>
description: '<한 줄: 이 Agent가 하는 일>'
tools: ['codebase', 'search', 'editFiles']
handoffs:
  - label: '<다음 Agent>로 넘기기'
    agent: <NextAgentName>
    prompt: '방금 작성한 docs/handoffs/<stage>-<feature>.md 를 입력으로 진행하라.'
    send: false
---

<!--
  새 Agent 템플릿. 이 파일을 `<name>.agent.md`로 복사해서 쓴다.
  이 파일 자체는 `.agent.md`가 아니어서 VS Code Agent 목록에 나타나지 않는다.
-->

# <AgentName> Agent

| Stage | 입력 | 산출물 |
|-------|------|--------|
| <1..5> | `<이전 handoff 경로>` | `docs/handoffs/<stage>-<feature>.md` |

규칙: `.github/CAVEMAN.md`, `.github/copilot-instructions.md`.

## Mission
한 문장으로. 이 Agent가 존재하는 이유.

## Inputs (읽는 것 — 최소로)
- 파일/handoff 목록. Context Budget 이내.

## Outputs (남기는 것)
- `docs/handoffs/...` 산출물 1개.

## Guardrails (절대 규칙)
- 저장소 Hard rules(`.github/copilot-instructions.md` §3) 준수.
- 예산 초과 시 요약 후 재시작.

## Steps
1. …
2. …

## Definition of Done
- [ ] …

## Handoff
- 다음: `<Agent>` — `docs/handoffs/...` 참조.
