# Definition of Done (DoD)

기능/버그 수정이 "완료"로 간주되려면 아래 **해당 항목 전부** 충족해야 한다.

## 설계/구조
- [ ] 신규 동작에 `Core/Abstractions` 인터페이스 계약 존재, `App.xaml.cs`에 DI 등록.
- [ ] 모듈 의존 방향 준수(`App → 모듈 → Core`, 모듈 간 참조 없음).
- [ ] FFmpeg/FFprobe 호출·파싱은 Infrastructure에만.
- [ ] MVVM 준수(View 무로직, ViewModel 인터페이스 의존).

## 영상 처리
- [ ] **원본 불변**: 원본 파일에 쓰기/이동/삭제 없음. 산출물은 작업 공간에만.
- [ ] 복구 결과가 `IRecoveryValidator`로 검증되고 판정/Confidence가 UI와 로그에 남음.
- [ ] 긴 작업은 취소 가능, UI 멈춤 없음.
- [ ] ffmpeg 없음/파일 열기 실패 시 앱이 죽지 않고 결과로 보고.
- [ ] 미구현 Phase는 Phase 번호가 적힌 `NotImplementedException`.

## 품질
- [ ] `dotnet build VideoRecovery.sln` 0 error.
- [ ] 모든 Unit 테스트 통과, 신규 로직에 테스트 존재(버그 수정은 재현 테스트 포함).
- [ ] UI 변경 시 FlaUI 테스트 통과, 신규 UI 요소 `AutomationId` 존재.
- [ ] 분석/복구 로직 변경 시 `samples/` 영상으로 E2E 확인 결과 기록.
- [ ] 주요 이벤트 Serilog 로깅.
- [ ] 경로/타임아웃 하드코딩 없음(`ffmpeg_config.ini`).

## 프로세스
- [ ] Reviewer Agent APPROVED.
- [ ] QA Agent PASS(리포트 포함).
- [ ] handoff 산출물(`docs/handoffs/`)을 코드와 같은 커밋에 포함.
- [ ] `README.md` 로드맵/테스트 목록이 실제 상태와 일치.
- [ ] Caveman 컨텍스트 규칙 준수.
