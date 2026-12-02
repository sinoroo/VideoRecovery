---
agent: 'agent'
description: '버그를 재현 테스트 → 수정 → 리뷰 → QA 단축 경로로 처리한다.'
---

# 버그 수정 파이프라인

버그 이름: `${input:bug:짧은 이름 (예: broken-frame-not-removed)}`
증상/재현: `${input:symptom:무엇을 했을 때 무엇이 잘못되는지, 샘플 파일명}`

handoff 이름은 `fix-${input:bug}`를 쓴다. `.github/CAVEMAN.md` 예산을 지킨다.

0. **판단**: 수정에 인터페이스(`Core/Abstractions`)나 모델(`Core/Models`) 변경이 필요한가?
   - 필요 → **Architect** 부터 (`docs/handoffs/design-fix-${input:bug}.md`).
   - 불필요 → **Developer** 부터.
1. **Developer** (`.github/agents/developer.agent.md`)
   - 원인을 한 문단으로 적는다(증상이 아니라 원인).
   - 실패하는 단위 테스트로 먼저 재현 → 수정 → 통과.
   - → `docs/handoffs/impl-fix-${input:bug}.md`
2. **Reviewer** (`.github/agents/reviewer.agent.md`)
   → `docs/handoffs/review-fix-${input:bug}.md`
3. **QA** (`.github/agents/qa.agent.md`) — 증상을 일으킨 샘플로 E2E 재확인 필수.
   → `docs/handoffs/qa-fix-${input:bug}.md`

반려 발생 시 해당 단계로 되돌아가라. handoff 파일을 코드와 같은 커밋에 포함하라.
